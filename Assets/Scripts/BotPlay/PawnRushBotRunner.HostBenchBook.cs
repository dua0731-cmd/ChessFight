using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using ChessFight.PawnRush;
using UnityEngine;
using PawnState = ChessFight.RagdollLab.PawnState;

namespace ChessFight.BotPlay
{
    // R1156: what a bench run was like, bot by bot and section by section, read from the pawns and the round alone (the way
    // the round itself measures a rank: PawnRushRound.TryProgress) - never from a bot's own clocks, so any two builds of the
    // bots are judged alike. bench.json in -botOut; Tools/BotBench/sum_bench.py puts runs side by side.
    public sealed partial class PawnRushBotRunner
    {
        const float StillFrom = 20f;       // s without getting further that count as stuck
        const float StillStep = .5f;       // m further than ever before that end it

        sealed class BenchVisit
        {
            public int Section;
            public float In, Out = -1f;
            public int Falls, Downs, Respawns, Backs;
        }

        sealed class BenchStill
        {
            public int Section;
            public string Beat;
            public Vector3 At;
            public float From, Seconds;
        }

        sealed class BenchBook
        {
            public readonly List<BenchVisit> Visits = new List<BenchVisit>();
            public readonly List<BenchStill> Stills = new List<BenchStill>();
            public int Best = -1, Falls, Downs, Respawns, Backs;
            public BenchVisit Visit => Visits.Count > 0 ? Visits[Visits.Count - 1] : null;

            public void Back()
            {
                Backs++;
                if (Visit != null) Visit.Backs++;
            }

            public float BestAlong = -1f, BestAt = -1f, Crown = -1f, Longest;
            public BenchStill Still;
            public PawnState State = PawnState.Active;
            // s it was about this and that on the piloted course ("*": standing), so that a slow course shows where the time goes
            public readonly Dictionary<string, float> Doing = new Dictionary<string, float>();
            public readonly Dictionary<string, float> Sprinting = new Dictionary<string, float>();
            public float DoingAt = -1f;
        }

        // One frame of one seat.
        void BenchNote(BenchSeat s, float clock, bool respawned)
        {
            var k = s.Book;
            var pawn = s.Bot.Pawn;
            Vector3 at = pawn.Hips.position;
            var visit = k.Visit;
            if (k.DoingAt >= 0f && clock > k.DoingAt && visit != null && visit.Out < 0f && (pilotIdx < 0 || visit.Section == pilotIdx))
            {
                string what = pawn.State != PawnState.Active ? pawn.Diving ? "(dive)" : "(down)" : (s.Host != null && s.Host.Smart != null ? s.Host.Smart.About : "") + (pawn.HorizontalSpeed < .4f ? "*" : "");
                k.Doing[what] = (k.Doing.TryGetValue(what, out float was) ? was : 0f) + clock - k.DoingAt;
                if (pawn.Sprinting) k.Sprinting[what] = (k.Sprinting.TryGetValue(what, out was) ? was : 0f) + clock - k.DoingAt;
            }
            k.DoingAt = clock;
            if (respawned) { k.Respawns++; if (visit != null) visit.Respawns++; }
            // (the falls are the offline runner's count: the kill volumes, the water and the drops tell it, Schedule -> NoteFall)
            if (s.Bot.Falls != k.Falls)
            {
                if (visit != null) visit.Falls += s.Bot.Falls - k.Falls;
                k.Falls = s.Bot.Falls;
            }
            if (pawn.State != k.State)
            {
                if (pawn.State == PawnState.Ragdoll) { k.Downs++; if (visit != null) visit.Downs++; }
                k.State = pawn.State;
            }
            if (k.BestAt < 0f) k.BestAt = clock;
            if (finish != null && k.Crown < 0f)
            {
                var r = finish.Find(s.Bot.Driver);
                if (r != null && r.On) k.Crown = clock;
            }
            if (round.TryProgress(at, s.Bot.Team, out int si, out float along, out bool game) && (si > k.Best || (si == k.Best && along > k.BestAlong + StillStep)))
            {
                if (si > k.Best)
                {
                    if (visit != null && visit.Out < 0f) visit.Out = clock;
                    k.Visits.Add(visit = new BenchVisit { Section = si, In = clock });
                }
                // (past the section's end, in the corridor after it: through)
                if (along >= float.MaxValue * .5f && visit != null && visit.Section == si && visit.Out < 0f) visit.Out = clock;
                k.Best = si;
                k.BestAlong = along;
                k.BestAt = clock;
                k.Still = null;
            }
            // (up on the crown, or in a mini-game's room, standing is not being stuck)
            if (k.Crown >= 0f || (k.Best >= 0 && MiniGameAt(k.Best))) { k.BestAt = clock; k.Still = null; }
            float still = clock - k.BestAt;
            k.Longest = Mathf.Max(k.Longest, still);
            if (still < StillFrom) return;
            if (k.Still == null)
            {
                var section = k.Best >= 0 && k.Best < round.Sections.Count ? round.Sections[k.Best] : null;
                k.Stills.Add(k.Still = new BenchStill
                {
                    Section = k.Best, Beat = section != null ? section.BeatAt(at) : null, From = k.BestAt,
                    At = section != null ? section.transform.InverseTransformPoint(at) : at,
                });
            }
            k.Still.Seconds = still;
        }

        // -botPilot: every bot is past the section (the last one: has been on the crown).
        internal bool BenchAllThrough()
        {
            if (pilotIdx < 0 || benchSeats.Count == 0) return false;
            bool final = pilotIdx == round.Sections.Count - 1;
            foreach (var s in benchSeats)
            {
                if (s.Bot.IsSeat) continue;
                if (final ? s.Book.Crown < 0f : !BenchThrough(s.Book, pilotIdx)) return false;
            }
            return true;
        }

        static bool BenchThrough(BenchBook k, int section)
        {
            if (k.Best > section) return true;
            foreach (var v in k.Visits) if (v.Section == section && v.Out >= 0f) return true;
            return false;
        }

        // All of them in one line of the Player.log.
        internal void BenchReport()
        {
            int n = 0, falls = 0, downs = 0, backs = 0, through = 0;
            float worst = 0f, over = 0f;
            foreach (var s in benchSeats)
            {
                if (s.Bot.IsSeat) continue;
                var k = s.Book;
                n++; falls += k.Falls; downs += k.Downs; backs += k.Backs;
                worst = Mathf.Max(worst, k.Longest);
                foreach (var st in k.Stills) over += st.Seconds;
                if (pilotIdx >= 0 ? (pilotIdx == round.Sections.Count - 1 ? k.Crown >= 0f : BenchThrough(k, pilotIdx)) : k.Crown >= 0f) through++;
            }
            Debug.Log($"[BotPlay] host bench total (R1156): {n} bots, {through} through, longest without progress {worst:0} s, stuck {over:0} bot seconds in all; "
                      + $"R {backs}; falls {falls} downs {downs}");
        }

        internal void BenchWrite(BenchFrames frames, float seconds)
        {
            if (string.IsNullOrEmpty(config.Out)) return;
            var inv = CultureInfo.InvariantCulture;
            string Num(float v) => float.IsNaN(v) || float.IsInfinity(v) ? "null" : v.ToString("0.##", inv);
            string Str(string v) => v == null ? "null" : "\"" + v.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";
            var o = new StringBuilder(1 << 15);
            o.Append("{\"ver\":1,\"tag\":").Append(Str(config.Tag)).Append(",\"seed\":").Append(seed).Append(",\"pilot\":").Append(Str(config.Pilot))
             .Append(",\"pilot_idx\":").Append(pilotIdx).Append(",\"team_size\":").Append(config.TeamSize)
             .Append(",\"real_time\":").Append(config.Realtime ? "true" : "false").Append(",\"brains\":").Append(BenchNoBrains ? "false" : "true")
             .Append(",\"asked\":").Append(Num(BenchSeconds)).Append(",\"seconds\":").Append(Num(seconds)).Append(",\"race_clock\":").Append(Num(RaceClock))
             .Append(",\"args\":").Append(Str(string.Join(" ", Array.FindAll(BotPlayConfig.Args, a => a.StartsWith("-bot", StringComparison.Ordinal)))));
            o.Append(",\n\"sections\":[");
            for (int i = 0; i < round.Sections.Count; i++)
            {
                var s = round.Sections[i];
                o.Append(i > 0 ? "," : "").Append("{\"idx\":").Append(i).Append(",\"id\":").Append(Str(s != null ? s.Id : null))
                 .Append(",\"name\":").Append(Str(sectionNames[i])).Append(",\"game\":").Append(MiniGameAt(i) ? "true" : "false").Append('}');
            }
            o.Append("],\n\"frames\":").Append(frames.Frames).Append(",\n\"bot_ms\":").Append(frames.BotWork).Append(",\n\"bots\":[");
            bool first = true;
            foreach (var s in benchSeats)
            {
                var k = s.Book;
                o.Append(first ? "\n" : ",\n");
                first = false;
                o.Append("{\"bot\":").Append(Str(s.Bot.Name)).Append(",\"team\":").Append(s.Bot.Team).Append(",\"person\":").Append(s.Bot.IsSeat ? "true" : "false")
                 .Append(",\"skill\":").Append(Str(s.Host != null && s.Host.Smart != null ? s.Host.Smart.P.Skill : null))
                 .Append(",\"best\":").Append(k.Best).Append(",\"along\":").Append(k.BestAlong > 1e6f ? "-1" : Num(k.BestAlong)).Append(",\"crown\":").Append(Num(k.Crown))
                 .Append(",\"longest\":").Append(Num(k.Longest)).Append(",\"falls\":").Append(k.Falls).Append(",\"downs\":").Append(k.Downs)
                 .Append(",\"respawns\":").Append(k.Respawns).Append(",\"backs\":").Append(k.Backs).Append(",\"visits\":[");
                for (int i = 0; i < k.Visits.Count; i++)
                {
                    var v = k.Visits[i];
                    o.Append(i > 0 ? "," : "").Append("{\"s\":").Append(v.Section).Append(",\"in\":").Append(Num(v.In)).Append(",\"out\":").Append(Num(v.Out))
                     .Append(",\"falls\":").Append(v.Falls).Append(",\"downs\":").Append(v.Downs).Append(",\"respawns\":").Append(v.Respawns)
                     .Append(",\"backs\":").Append(v.Backs).Append('}');
                }
                o.Append("],\"still\":[");
                for (int i = 0; i < k.Stills.Count; i++)
                {
                    var st = k.Stills[i];
                    o.Append(i > 0 ? "," : "").Append("{\"s\":").Append(st.Section).Append(",\"beat\":").Append(Str(st.Beat)).Append(",\"from\":").Append(Num(st.From))
                     .Append(",\"for\":").Append(Num(st.Seconds)).Append(",\"at\":[").Append(Num(st.At.x)).Append(',').Append(Num(st.At.y)).Append(',').Append(Num(st.At.z)).Append("]}");
                }
                o.Append("],\"doing\":{");
                bool any = false;
                foreach (var d in k.Doing) { o.Append(any ? "," : "").Append(Str(d.Key)).Append(':').Append(Num(d.Value)); any = true; }
                o.Append("},\"sprint\":{");
                any = false;
                foreach (var d in k.Sprinting) { o.Append(any ? "," : "").Append(Str(d.Key)).Append(':').Append(Num(d.Value)); any = true; }
                o.Append('}');
                BenchMore(s.Host, o);
                o.Append('}');
            }
            o.Append("\n]}\n");
            System.IO.File.WriteAllText(System.IO.Path.Combine(config.Out, "bench.json"), o.ToString(), new UTF8Encoding(false));
        }

        // What only these bots count (.Unstick.cs); main's have nothing to add.
        partial void BenchMore(Bot host, StringBuilder o);
    }
}
