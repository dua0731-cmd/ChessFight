using System.Collections.Generic;
using ChessFight.Gameplay;
using ChessFight.RagdollLab;
using UnityEngine;
using PawnState = ChessFight.RagdollLab.PawnState;

namespace ChessFight.BotPlay
{
    // Bots as people (JY 12-20 ~05:30, "the forest, not the leaves"; docs/play-types.md). On by default; -botNoMind turns it off.
    // Each bot is one of seven play types; over the match it has a mood (frustration, confidence) and at every moment one
    // intent, held for seconds and picked again on events. The intent shows in the body: the pace and sprint on open floor,
    // where it looks (the aim turned toward what it wants, up to 60 degrees off its walk), how readily it flees, and the
    // social layer's odds and victim (SmartBot.MindSocial / MindVictim). The way planner and pilot keep the timing of every
    // jump, deck and rope: nothing here touches a bot that is busy with one (WayPilot.Busy), except where it looks while it
    // waits on the plan (then at what it waits for). Logged: mind_type once, mind on every change, mind_summary at the end.
    public sealed partial class PawnRushBotRunner
    {
        // (the default since round 24: r23-mr34 / r21-mr27 seed 49200 33 rescues against 34, r24-mr37 / r23-mr36 seed 49300 26
        // against 32, all 48 matches to the crown. -botNoMind: off. -botMind is still taken, and does nothing more)
        static readonly bool MindOn = System.Array.IndexOf(BotPlayConfig.Args, "-botNoMind") < 0;
        // (parts off one by one, to find what costs the clearing: r21-mr26 had 53 rescues against 23 without the mind)
        static bool MArg(string a) => System.Array.IndexOf(BotPlayConfig.Args, a) >= 0;
        static readonly bool MindNoPace = MArg("-botMindNoPace"), MindNoGaze = MArg("-botMindNoGaze"), MindNoHurry = MArg("-botMindNoHurry"),
            MindNoSocial = MArg("-botMindNoSocial"), MindNoWatch = MArg("-botMindNoWatch"), MindPaceAnywhere = MArg("-botMindPaceAnywhere");
        // R1128: the pace's calm check asks the way map at the bot's own time (SmartBot.Now, the obstacles' clock), not the race
        // clock. Online that clock is Steam's server time (about 1.8 billion s), and the map's danger rows from the race's few
        // seconds up to it were walked 64 steps a turn - some 280 million turns, 0.45 s a call (JY's Steam test of 12-21: 31
        // frames of 0.46 - 1.04 s, the mind 440 - 970 ms of each). Offline the gap is only the race's start, so it was cheap
        // there - and always true (the steps before the map's now count as clear). -botMindRaceClock: as before, to compare.
        static readonly bool MindRaceClock = MArg("-botMindRaceClock");
        // (12-21, JY's Steam test after that fix: "너무 멍청해졌어" - the pace by the floor alone again, as the old call answered
        // wherever the mind was made and played: its quiet test always passed. -botMindQuiet: the quiet 1.5 s as written)
        static readonly bool MindQuiet = MArg("-botMindQuiet");

        // A play type: who it is. SkillWish is for later (skills are not in yet, JY): what it would pick.
        sealed class MindType
        {
            public string Id, Ko, SkillWish;
            public float Pace, Sprint, Social, Flee, Payback, Watch, Gaze;
        }

        static readonly MindType[] MindTypes =
        {
            new MindType { Id = "winner", Ko = "승부사", SkillWish = "speed", Pace = 1f, Sprint = .9f, Social = .4f, Flee = .25f, Payback = .35f, Watch = 0f, Gaze = .5f },
            new MindType { Id = "troll", Ko = "훼방꾼", SkillWish = "disrupt", Pace = .9f, Sprint = .5f, Social = 2.6f, Flee = .1f, Payback = .5f, Watch = 0f, Gaze = .9f },
            new MindType { Id = "safe", Ko = "안전주의자", SkillWish = "defend", Pace = .82f, Sprint = .2f, Social = .3f, Flee = .7f, Payback = .1f, Watch = .5f, Gaze = .4f },
            new MindType { Id = "newcomer", Ko = "뉴비", SkillWish = "none", Pace = .8f, Sprint = .3f, Social = .5f, Flee = .6f, Payback = .15f, Watch = 1f, Gaze = .7f },
            new MindType { Id = "goof", Ko = "장난꾸러기", SkillWish = "fun", Pace = .88f, Sprint = .4f, Social = 1.3f, Flee = .35f, Payback = .3f, Watch = .2f, Gaze = 1f },
            new MindType { Id = "hothead", Ko = "다혈질", SkillWish = "attack", Pace = .95f, Sprint = .6f, Social = .7f, Flee = .3f, Payback = 1f, Watch = 0f, Gaze = .6f },
            new MindType { Id = "follower", Ko = "따라쟁이", SkillWish = "team", Pace = .9f, Sprint = .5f, Social = .8f, Flee = .45f, Payback = .25f, Watch = .3f, Gaze = .8f },
        };

        sealed class Mind
        {
            public MindType Type;
            public string Intent = "", Why = "";
            public double Until;
            public float Frus, Conf;
            public Bot Victim, Leader;
            public int Rank, Of, LastSection = -1, Falls, SectionFalls, Changes, WatchLeft;
            public bool WasFirst, WasLast;
            public double LastHurtAt = -99;
            public Bot Gang;
            public double GangUntil;
            public int Gangs;
            public float WatchFor, StillWhy, StillNoWhy, LiveS;
            public readonly Dictionary<string, float> Secs = new Dictionary<string, float>();
            public readonly Dictionary<string, int> Whys = new Dictionary<string, int>();
            public System.Random R;
        }

        readonly Dictionary<Bot, Mind> minds = new Dictionary<Bot, Mind>();

        // For JY's own look (-botMindLabels with -botMind, off by default): each bot's type and intent over its head, in
        // Korean, so a match can be watched against what the bots mean. Never in the measured runs.
        static readonly bool MindLabels = System.Array.IndexOf(BotPlayConfig.Args, "-botMindLabels") >= 0;
        readonly Dictionary<Bot, TextMesh> mindLabels = new Dictionary<Bot, TextMesh>();
        static readonly Dictionary<string, string> IntentKo = new Dictionary<string, string>
        {
            { "race", "앞지르기" }, { "catch_up", "따라잡기" }, { "keep_lead", "1등 지키기" }, { "payback", "복수" },
            { "mess", "훼방" }, { "careful", "조심" }, { "watch", "살펴보기" }, { "follow", "따라가기" }, { "fool", "장난" },
            { "play_around", "포기하고 놀기" }, { "promote", "승급하기" },
        };

        void MindLabel(Bot b, Mind m)
        {
            if (!MindLabels || b.Pawn == null || b.Pawn.Hips == null) return;
            if (!mindLabels.TryGetValue(b, out var tm) || tm == null)
            {
                var go = new GameObject("MindLabel_" + b.Name);
                tm = go.AddComponent<TextMesh>();
                tm.characterSize = .06f;
                tm.fontSize = 40;
                tm.anchor = TextAnchor.LowerCenter;
                tm.alignment = TextAlignment.Center;
                tm.color = b.Team == 0 ? new Color(1f, .95f, .8f) : new Color(.8f, .9f, 1f);
                mindLabels[b] = tm;
            }
            IntentKo.TryGetValue(m.Intent ?? "", out string ko);
            string on = m.Intent == "payback" && m.Victim != null ? " → " + m.Victim.Name : m.Intent == "follow" && m.Leader != null ? " → " + m.Leader.Name
                      : m.Gang != null ? " → 1등 " + m.Gang.Name : "";
            tm.text = m.Type.Ko + "\n" + (ko ?? m.Intent) + on + (m.Frus > .5f ? " (짜증)" : "");
            tm.transform.position = b.Pawn.Hips.position + Vector3.up * 1.1f;
            var cam = Camera.main;
            if (cam != null) tm.transform.rotation = cam.transform.rotation;
        }


        Mind MindOf(Bot b)
        {
            if (minds.TryGetValue(b, out var m)) return m;
            var r = new System.Random(seed * 977 + b.Index * 4099 + 17);
            string style = b.Smart != null ? b.Smart.P.Style : null, skill = b.Smart != null ? b.Smart.P.Skill : null;
            // the persona leans the pick; the seed mixes the lobby
            string[] pool = style == "careful" ? new[] { "safe", "safe", "follower", "newcomer", "goof" }
                          : style == "rusher" ? new[] { "winner", "winner", "hothead", "follower", "goof" }
                          : style == "troublemaker" ? new[] { "troll", "troll", "goof", "hothead", "winner" }
                          : new[] { "winner", "safe", "troll", "goof", "hothead", "follower", "newcomer" };
            string id = skill == "novice" && r.NextDouble() < .5 ? "newcomer" : pool[r.Next(pool.Length)];
            MindType t = MindTypes[0];
            foreach (var x in MindTypes) if (x.Id == id) t = x;
            m = new Mind { Type = t, R = r, WatchLeft = 2 };
            minds[b] = m;
            log?.Line("mind_type", RaceClock).S("bot", b.Name).S("type", t.Id).S("skill", skill ?? "?").S("style", style ?? "?").End();
            return m;
        }

        // The race order: furthest section, then furthest along it. Rank 1 is first.
        void MindRank(Bot b, Mind m)
        {
            float mine = b.MaxSection * 10000f + b.Along;
            int rank = 1, of = 0;
            foreach (var o in bots)
            {
                if (o.Pawn == null) continue;
                of++;
                if (o != b && o.MaxSection * 10000f + o.Along > mine) rank++;
            }
            m.Rank = rank;
            m.Of = of;
        }

        void MindSet(Bot b, Mind m, string intent, string why, float secs, double clock)
        {
            m.Until = clock + secs;
            if (intent == m.Intent) return;
            m.Intent = intent;
            m.Why = why;
            m.Changes++;
            m.Whys.TryGetValue(why, out int n);
            m.Whys[why] = n + 1;
            log?.Line("mind", (float)clock).S("bot", b.Name).S("type", m.Type.Id).S("intent", intent).S("why", why)
                .F("frus", m.Frus, "0.##").F("conf", m.Conf, "0.##").I("rank", m.Rank).I("of", m.Of)
                .S("on", m.Victim != null && intent == "payback" ? m.Victim.Name : m.Leader != null && intent == "follow" ? m.Leader.Name : "").End();
        }

        // An intent for now, from the type, the mood and the place.
        void MindPick(Bot b, Mind m, string why, double clock)
        {
            var t = m.Type;
            bool last = m.Of >= 3 && m.Rank == m.Of, first = m.Rank == 1 && m.Of >= 2;
            if (m.Victim != null && m.Victim.Pawn != null && m.Intent == "payback" && clock < m.Until) return;
            if (m.Frus > .8f && last && t.Id != "safe" && m.R.NextDouble() < .6) { MindSet(b, m, "play_around", why, 15f + 10f * (float)m.R.NextDouble(), clock); return; }
            switch (t.Id)
            {
                case "troll": MindSet(b, m, "mess", why, 12f, clock); return;
                case "goof": MindSet(b, m, m.R.NextDouble() < .6 ? "fool" : "race", why, 8f + 6f * (float)m.R.NextDouble(), clock); return;
                case "safe": MindSet(b, m, first ? "keep_lead" : "careful", why, 12f, clock); return;
                case "newcomer": MindSet(b, m, m.Conf > .5f ? "race" : "careful", why, 10f, clock); return;
                case "follower":
                    m.Leader = MindLeader(b);
                    if (m.Leader != null) { MindSet(b, m, "follow", why, 10f + 6f * (float)m.R.NextDouble(), clock); return; }
                    break;
            }
            if (last && m.Frus < .8f) { MindSet(b, m, "catch_up", why, 10f, clock); return; }
            if (first) { MindSet(b, m, t.Id == "winner" && m.Conf < .6f ? "race" : "keep_lead", why, 10f, clock); return; }
            MindSet(b, m, "race", why, 10f, clock);
        }

        // Whom a follower sticks with: the nearest bot ahead of it within 12 m, its own team first.
        Bot MindLeader(Bot b)
        {
            Bot best = null;
            float bd = float.MaxValue, mine = b.MaxSection * 10000f + b.Along;
            foreach (var o in bots)
            {
                if (o == b || o.Pawn == null || o.Pawn.Hips == null || b.Pawn == null || b.Pawn.Hips == null) continue;
                if (o.MaxSection * 10000f + o.Along <= mine) continue;
                float d = (o.Pawn.Hips.position - b.Pawn.Hips.position).magnitude + (o.Team == b.Team ? 0f : 4f);
                if (d < 12f && d < bd) { bd = d; best = o; }
            }
            return best;
        }

        // A fall (MindFall from the runner's fall line): frustration, and a payback if a foe did it.
        void MindFall(Bot b, Bot byFoe, double clock)
        {
            if (!MindOn || b.IsSeat || b.Smart == null) return;
            var m = MindOf(b);
            m.Falls++;
            m.SectionFalls++;
            m.Frus = Mathf.Min(1f, m.Frus + (byFoe != null ? .35f : .22f) * (m.Type.Id == "goof" || m.Type.Id == "troll" ? .4f : 1f));
            m.Conf = Mathf.Max(0f, m.Conf - .2f);
            if (byFoe != null && byFoe.Smart != null && m.R.NextDouble() < m.Type.Payback * (.5f + m.Frus))
            {
                m.Victim = byFoe;
                MindSet(b, m, "payback", "put_down", 12f + 6f * (float)m.R.NextDouble(), clock);
                return;
            }
            MindPick(b, m, "fell", clock);
        }

        // Each frame, before the human touch: the mind's events, then its hand on the input.
        void MindStep(Bot b, float clock, float dt, ref PawnInput input)
        {
            if (!MindOn || b.IsSeat || b.Smart == null || b.Pawn == null || b.Pawn.Hips == null) return;
            var m = MindOf(b);
            if (padRuns.ContainsKey(b)) { if (m.Intent != "promote") MindSet(b, m, "promote", "pad", PadMost, clock); return; }
            var wp = b.Smart.WayPilotOf;
            m.Frus = Mathf.Max(0f, m.Frus - dt / 70f);
            MindRank(b, m);
            bool first = m.Rank == 1 && m.Of >= 2, last = m.Of >= 3 && m.Rank == m.Of;
            // events: knocked down by a foe (the social layer saw who) - a payback, by type and mood
            if (b.Smart.HurtAt > m.LastHurtAt + .5 && b.Smart.HurtBy != null)
            {
                m.LastHurtAt = b.Smart.HurtAt;
                m.Frus = Mathf.Min(1f, m.Frus + .12f * (m.Type.Id == "goof" || m.Type.Id == "troll" ? .4f : 1f));
                Bot by = null;
                foreach (var o in bots) if (o.Smart == b.Smart.HurtBy) by = o;
                if (by != null && m.Intent != "payback" && m.R.NextDouble() < m.Type.Payback * (.4f + m.Frus))
                {
                    m.Victim = by;
                    MindSet(b, m, "payback", "knocked", 10f + 6f * (float)m.R.NextDouble(), clock);
                }
            }
            if (b.Section != m.LastSection)
            {
                if (m.LastSection >= 0 && m.SectionFalls == 0) m.Conf = Mathf.Min(1f, m.Conf + .15f);
                m.LastSection = b.Section;
                m.SectionFalls = 0;
                m.WatchLeft = m.Type.Watch >= 1f ? 2 : m.Type.Watch > 0f ? 1 : 0;
                MindPick(b, m, "new_section", clock);
            }
            else if (first && !m.WasFirst) MindPick(b, m, "took_lead", clock);
            else if (last && !m.WasLast) MindPick(b, m, "fell_last", clock);
            else if (clock >= m.Until) MindPick(b, m, "time", clock);
            else if (m.Intent == "follow" && (m.Leader == null || m.Leader.Pawn == null)) MindPick(b, m, "lost_leader", clock);
            m.WasFirst = first;
            m.WasLast = last;
            if (!string.IsNullOrEmpty(m.Intent))
            {
                m.Secs.TryGetValue(m.Intent, out float s);
                m.Secs[m.Intent] = s + dt;
            }
            if (b.Pawn.State == PawnState.Active) m.LiveS += dt;
            MindLabel(b, m);

            // the social layer: odds and a victim
            var smart = b.Smart;
            float social = m.Type.Social * (1f + m.Frus * .8f);
            if (m.Intent == "mess" || m.Intent == "play_around") social *= 1.6f;
            if (m.Intent == "careful" || m.Intent == "keep_lead" || m.Intent == "watch") social *= .5f;
            // (r20-mr24 against r20-mr25, the same seed: with the mind 56 rescues against 23 - brawls that never ended where
            // bots wait for the garden's boats and at the wardrobe. Capped, and never in a queue: SmartBot.WsThink)
            // (r23-mr35 / mr36, seed 49300: 42 rescues against 32, the extra ones brawls at the observatory's waits - a bot
            // hit again and again. The cap down to 1.6, and a victim only on open floor between: SmartBot.WsThink)
            smart.MindSocial = MindNoSocial ? 1f : Mathf.Clamp(social, .2f, 1.6f);
            // ganging up on the leader: a troll messing about, or a winner who is not first, goes for the race's leader when it
            // is a foe within 6 m (people pick on whoever is winning)
            if (m.Gang == null && (m.Intent == "mess" || m.Intent == "play_around" || (m.Type.Id == "winner" && !first)) && m.R.NextDouble() < dt * .15)
            {
                var lead = MindLeaderOfRace();
                if (lead != null && lead != b && lead.Team != b.Team && lead.Pawn != null && lead.Pawn.Hips != null
                    && (lead.Pawn.Hips.position - b.Pawn.Hips.position).magnitude < 6f)
                {
                    m.Gang = lead;
                    m.GangUntil = clock + 6.0;
                    m.Gangs++;
                    log?.Line("mind_gang", clock).S("bot", b.Name).S("type", m.Type.Id).S("on", lead.Name).End();
                }
            }
            if (m.Gang != null && clock > m.GangUntil) m.Gang = null;
            if (MindNoSocial) smart.MindVictim = null;
            else if (m.Intent == "payback" && m.Victim != null) { smart.MindVictim = m.Victim.Smart; smart.MindVictimUntil = smart.Now + 1.0; }
            else if (m.Gang != null) { smart.MindVictim = m.Gang.Smart; smart.MindVictimUntil = smart.Now + 1.0; }
            else smart.MindVictim = null;
            if (wp == null) return;
            // hurry: frustration over a half, or catching up from last (a winner and a hothead most)
            float hurry = Mathf.Clamp01((m.Frus - .4f) * 1.6f);
            if (m.Intent == "catch_up" || m.Intent == "payback") hurry = Mathf.Max(hurry, m.Type.Id == "winner" || m.Type.Id == "hothead" ? .7f : .4f);
            if (m.Type.Id == "safe") hurry *= .4f;
            wp.MindHurry = MindNoHurry ? 0f : hurry;

            // where it looks and how it goes
            var hips = b.Pawn.Hips.position;
            Vector3 move = new Vector3(input.move.x, 0f, input.move.z);
            Bot look = null;
            switch (m.Intent)
            {
                case "payback": look = m.Victim; break;
                case "race" when m.Gang != null: look = m.Gang; break;
                case "follow": look = m.Leader; break;
                case "mess": case "play_around": look = MindNearestFoe(b, 8f); break;
                case "race": case "catch_up": look = m.R.NextDouble() < .002 ? null : MindAheadOf(b); break;
                case "careful": look = MindNearestFoe(b, 4f); break;
            }
            Vector3 gaze = Vector3.zero;
            if (look != null && look.Pawn != null && look.Pawn.Hips != null) { gaze = look.Pawn.Hips.position - hips; gaze.y = 0f; }
            bool open = b.Pawn.State == PawnState.Active && b.Pawn.Grounded && !wp.Busy && wp.EdgeHere >= 1.3f && wp.EdgeHere < 50f && !input.grab && !input.shove;
            // waiting on the plan: the newcomer and the safe player look at what they wait for, the rest at people
            if (wp.WaitsOnPlan && move.magnitude < .05f)
            {
                // (the pilot faces what it waits for, and its boarding goes by that: the mind leaves the aim alone here)
                m.StillWhy += dt;
                return;
            }
            // sizing up: a newcomer (twice a section) or a safe player (once) stops on open floor a moment before the way's
            // next hard part, looking at it
            // (on prepared ways the pieces set the pace and the stops - they have their times: only its eyes are the mind's, 12-24)
            bool ways = wp.Prepared != null;
            if (open && !ways && !MindNoWatch && m.WatchLeft > 0 && move.magnitude > .5f && !wp.Ahead(out _) && m.WatchFor <= 0f && m.R.NextDouble() < dt * 2.0)
            {
                m.WatchLeft--;
                m.WatchFor = 1f + 1.5f * (float)m.R.NextDouble();
                MindSet(b, m, "watch", "next_part", m.WatchFor + .2f, clock);
            }
            if (m.WatchFor > 0f && !ways)
            {
                m.WatchFor -= dt;
                if (open)
                {
                    input.aim = move.sqrMagnitude > .01f ? move.normalized : input.aim;
                    input.move = Vector3.zero;
                    input.sprint = false;
                    m.StillWhy += dt;
                    if (m.WatchFor <= 0f) MindPick(b, m, "seen", clock);
                    return;
                }
            }
            wp.MindPace = 1f;
            if (!open || move.magnitude < .3f) return;
            float pace = m.Type.Pace;
            bool sprint = input.sprint;
            switch (m.Intent)
            {
                case "catch_up": pace = 1f; sprint = true; break;
                case "race": pace = Mathf.Max(pace, .95f); sprint = m.R.NextDouble() < m.Type.Sprint ? true : sprint; break;
                case "keep_lead": pace = .9f; sprint = false; break;
                case "careful": pace = Mathf.Min(pace, .85f); sprint = false; break;
                case "fool": pace = m.Type.Pace * (.75f + .25f * Mathf.Sin(clock * 1.3f + b.Index)); break;
                case "follow":
                    if (m.Leader != null && m.Leader.Pawn != null && m.Leader.Pawn.Hips != null)
                    {
                        float d = (m.Leader.Pawn.Hips.position - hips).magnitude;
                        pace = d > 5f ? 1f : d < 2f ? .7f : .9f;
                        sprint = d > 6f;
                    }
                    break;
                case "payback": pace = 1f; sprint = true; break;
            }
            // frustration hurries
            if (m.Frus > .5f) { pace = Mathf.Min(1f, pace + .1f); sprint = sprint || m.R.NextDouble() < m.Frus * .02; }
            // (round 23: the pace only where nothing timed is near - WayPilot.Calm: on its floor, quiet around for 1.5 s, an
            // edge a metre off, no deck in its plan. r21-mr29 / r22-mr31 / mr32: with the body the clearing went from 34 - 36
            // rescues to 50 - 55 whatever the gaze; elsewhere it walks as the plan says)
            // (R1149: offline as it was measured, on the race's clock - cheap there)
            if (!MindNoPace && !ways && (MindPaceAnywhere || (MindRaceClock || !ObstacleClock.Shared ? wp.Calm(clock) : wp.Calm(smart.Now, MindQuiet))))
            {
                // the pace goes to the plan too (WayPilot.MindPace); the sprint stays the pilot's (its spells and the plan's
                // speed go together), except that a bot in a hurry may hold it
                input.move = new Vector3(input.move.x * pace, input.move.y, input.move.z * pace);
                wp.MindPace = pace;
                if (sprint && !input.sprint && (m.Intent == "catch_up" || m.Intent == "payback")) input.sprint = true;
            }
            if (!MindNoGaze && gaze.sqrMagnitude > .25f && m.R.NextDouble() < m.Type.Gaze)
            {
                // the eyes on what it wants, never more than 60 degrees off the walk
                var g = gaze.normalized;
                var w = move.normalized;
                float ang = Vector3.SignedAngle(w, g, Vector3.up);
                input.aim = Quaternion.AngleAxis(Mathf.Clamp(ang, -60f, 60f), Vector3.up) * w;
            }
        }

        Bot MindLeaderOfRace()
        {
            Bot best = null;
            float top = float.MinValue;
            foreach (var o in bots)
            {
                if (o.Pawn == null) continue;
                float v = o.MaxSection * 10000f + o.Along;
                if (v > top) { top = v; best = o; }
            }
            return best;
        }

        Bot MindNearestFoe(Bot b, float within)
        {
            Bot best = null;
            float bd = within;
            foreach (var o in bots)
            {
                if (o.Team == b.Team || o.Pawn == null || o.Pawn.Hips == null || o.Pawn.State != PawnState.Active) continue;
                float d = (o.Pawn.Hips.position - b.Pawn.Hips.position).magnitude;
                if (d < bd) { bd = d; best = o; }
            }
            return best;
        }

        // The nearest bot just ahead in the race, within 10 m (whom a racer has its eye on).
        Bot MindAheadOf(Bot b)
        {
            Bot best = null;
            float bd = 10f, mine = b.MaxSection * 10000f + b.Along;
            foreach (var o in bots)
            {
                if (o == b || o.Pawn == null || o.Pawn.Hips == null || o.MaxSection * 10000f + o.Along <= mine) continue;
                float d = (o.Pawn.Hips.position - b.Pawn.Hips.position).magnitude;
                if (d < bd) { bd = d; best = o; }
            }
            return best;
        }

        // Called from HumanStill when the bot stands dead still out of queues and decks: no reason (not waiting on the plan,
        // not watching, not by an edge) counts against it.
        void MindStill(Bot b, float dt, bool why)
        {
            if (!MindOn || !minds.TryGetValue(b, out var m)) return;
            if (why || m.WatchFor > 0f) return;
            m.StillNoWhy += dt;
        }

        void MindSummary(float clock)
        {
            if (!MindOn) return;
            foreach (var kv in minds)
            {
                var m = kv.Value;
                var line = log?.Line("mind_summary", clock).S("bot", kv.Key.Name).S("type", m.Type.Id)
                    .S("skill", kv.Key.Smart != null ? kv.Key.Smart.P.Skill ?? "?" : "?").I("changes", m.Changes).I("falls", m.Falls).I("gangs", m.Gangs)
                    .F("live_s", m.LiveS, "0").F("still_why", m.StillWhy, "0").F("still_nowhy", m.StillNoWhy, "0").F("frus", m.Frus, "0.##")
                    .F("conf", m.Conf, "0.##").I("rank", m.Rank)
                    .I("fumbles", kv.Key.Smart != null && kv.Key.Smart.WayPilotOf != null ? kv.Key.Smart.WayPilotOf.Fumbles : 0)
                    .I("timed_goes", kv.Key.Smart != null && kv.Key.Smart.WayPilotOf != null ? kv.Key.Smart.WayPilotOf.TimedGoes : 0);
                if (line == null) continue;
                foreach (var s in m.Secs) line = line.F("s_" + s.Key, s.Value, "0");
                foreach (var w in m.Whys) line = line.I("why_" + w.Key, w.Value);
                line.End();
            }
            minds.Clear();
            foreach (var tm in mindLabels.Values) if (tm != null) Object.Destroy(tm.gameObject);
            mindLabels.Clear();
        }
    }
}
