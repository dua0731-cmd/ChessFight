using System.Collections.Generic;
using UnityEngine;

namespace ChessFight.BotPlay
{
    // What the smart bots of one match share (AI bot pilot, 2026-12-05): the garden model, every bot (to see
    // teammates and opponents), the match log, and each team's director - who is the team's raider (the one who
    // goes after opponents) and who has claimed which opponent, so two teammates do not dive at the same pawn.
    public sealed class BotWorld
    {
        public GardenModel Garden;
        public readonly List<SmartBot> Bots = new List<SmartBot>();
        public BotPlayLog Log;
        public float Clock;
        public bool Pilot;
        public BotPeople People;   // -botPeople (PEOPLE_FIT_SPEC.md); null: off
        public BotGait Gait;       // -botGait (MOVE_FIT_SPEC.md); null: off
        public BotEyes Eyes;       // -botEyes (EYES_SPEC.md); null: off
        public WayWorld Way;       // -botWay (PLANNER_SPEC.md); null: off
        // The person layer's match budgets (Stage 1): the 11-15 recording had no emote in 736 s, so a match gets about
        // two; pawn skills a few (the dash on a runner, the headbutt with water behind).
        public int TauntsLeft = 4;  // a match, over one just floored (SmartBot.Prey.cs, Taunt)
        public int EmotesLeft = 1;   // a match (people: 0 measured; one at most, in a free-hand moment)
        public readonly GangBoard Gangs = new GangBoard();   // Stage 2b-5's gang-ups (SmartBot.Gang.cs)
        public readonly WallTurns Walls = new WallTurns();   // who takes hold of a wall next (R1156)

        // Who has gone down lately other than by a dive of his own, people as well as bots: whoever has had it three times in
        // twenty seconds is left alone (SmartBot.Prey.cs). Nobody who is kept on the floor thinks of it as a clever opponent.
        sealed class Floored { public bool Down; public readonly List<double> At = new List<double>(); }
        readonly Dictionary<SmartBot, Floored> floored = new Dictionary<SmartBot, Floored>();
        int flooredFrame = -1;

        public void WatchFloors(double now)
        {
            if (flooredFrame == Time.frameCount) return;
            flooredFrame = Time.frameCount;
            foreach (var b in Bots)
            {
                if (b.Pawn == null) continue;
                if (!floored.TryGetValue(b, out var f)) floored[b] = f = new Floored();
                bool down = b.Pawn.State == ChessFight.RagdollLab.PawnState.Ragdoll && !b.Pawn.Diving;
                if (down && !f.Down) { f.At.Add(now); if (b.Pawn.Hips != null) Scrum(b.Pawn.Hips.position, now); }
                f.Down = down;
            }
        }

        // A place where four have gone down within ten seconds, and everybody still round it: who is held up there has had his
        // fight, and gets on with the race for a while (12-25: nine bots knocked one another down 50 times in a minute at the
        // foot of the kitchen's pipe, which takes one at a time, and three of them got up it).
        const int ScrumDowns = 4;
        const double ScrumIn = 10.0, LullFor = 9.0;
        const float ScrumWide = 4.5f;
        readonly List<(double At, Vector3 Where)> scrums = new List<(double, Vector3)>();
        readonly List<(double Till, Vector3 Where)> lulls = new List<(double, Vector3)>();
        public int Lulls;

        static bool Round(Vector3 a, Vector3 b, float wide)
        {
            var q = a - b;
            return q.x * q.x + q.z * q.z < wide * wide && Mathf.Abs(q.y) < 3f;
        }

        void Scrum(Vector3 at, double now)
        {
            scrums.RemoveAll(s => now - s.At > ScrumIn || s.At > now);
            scrums.Add((now, at));
            if (Lull(at, now)) return;
            int n = 0;
            foreach (var s in scrums) if (Round(s.Where, at, ScrumWide)) n++;
            if (n < ScrumDowns) return;
            Lulls++;
            lulls.RemoveAll(l => now > l.Till);
            lulls.Add((now + LullFor, at));
            scrums.RemoveAll(s => Round(s.Where, at, ScrumWide));
            Line("bot_lull")?.I("downs", n).V("pos", at).End();
        }

        public bool Lull(Vector3 at, double now)
        {
            foreach (var l in lulls) if (now < l.Till && l.Till < now + LullFor + 1.0 && Round(l.Where, at, ScrumWide + 1f)) return true;
            return false;
        }

        public int Floors(SmartBot who, double now, double secs)
        {
            if (!floored.TryGetValue(who, out var f)) return 0;
            int n = 0;
            for (int i = f.At.Count - 1; i >= 0 && now - f.At[i] <= secs; i--) n++;
            return n;
        }

        readonly Dictionary<SmartBot, (SmartBot diver, double until)> claims = new Dictionary<SmartBot, (SmartBot, double)>();
        double nextRoles;

        public BotPlayLog Line(string ev) => Log?.Line(ev, Clock);

        // A fault that was caught so the bots go on. Where there is a match log the caller writes its line into it; a real match's
        // host keeps none (Log is null), so there it goes to the Player.log: the same one every ten seconds at most.
        readonly Dictionary<string, float> faultAt = new Dictionary<string, float>();

        public void Fault(string what, System.Exception e)
        {
            if (Log != null) return;
            float now = Time.unscaledTime;
            if (faultAt.TryGetValue(what, out float next) && now < next) return;
            faultAt[what] = now + 10f;
            Debug.LogWarning("[BotPlay] host: " + what + " - " + e);
        }

        // The last go at each obstacle and whose it was: a second bot that would go in the same moment waits a beat
        // (SmartBot.Jitter).
        readonly Dictionary<string, (double at, SmartBot who)> went = new Dictionary<string, (double, SmartBot)>();

        // The bot pacing at each wait key and until when its claim holds (Stage 2b-7, flag idle: one pacer a key).
        public readonly Dictionary<string, (SmartBot who, double until)> Pacer = new Dictionary<string, (SmartBot, double)>();

        public void Went(string key, double now, SmartBot who)
        {
            if (key != null) went[key] = (now, who);
        }

        public double WentAt(string key, SmartBot not) =>
            key != null && went.TryGetValue(key, out var w) && w.who != not ? w.at : -999.0;

        // One diver per opponent at a time.
        public bool Claim(SmartBot diver, SmartBot victim, double now, double until)
        {
            if (claims.TryGetValue(victim, out var c) && c.diver != diver && c.diver.Team == diver.Team && c.until > now) return false;
            claims[victim] = (diver, until);
            return true;
        }

        // Each team's raider: the one most given to knocking others over; a second when the team is behind.
        public void Roles(double now)
        {
            if (now < nextRoles) return;
            nextRoles = now + 2.0;
            for (int team = 0; team < 2; team++)
            {
                SmartBot first = null, second = null;
                float mine = 0f, theirs = 0f;
                int nMine = 0, nTheirs = 0;
                foreach (var b in Bots)
                {
                    if (b.Team == team) { mine += (int)b.Stage; nMine++; } else { theirs += (int)b.Stage; nTheirs++; }
                    if (b.Team != team || b.Seat) continue;   // (a person's seat takes no role: -botSeat)
                    if (first == null || b.P.Aggression > first.P.Aggression) { second = first; first = b; }
                    else if (second == null || b.P.Aggression > second.P.Aggression) second = b;
                }
                bool behind = nMine > 0 && nTheirs > 0 && mine / nMine < theirs / nTheirs - .75f;
                foreach (var b in Bots)
                {
                    if (b.Team != team || b.Seat) continue;
                    bool raider = b == first || (behind && b == second);
                    if (raider != b.Raider)
                    {
                        b.Raider = raider;
                        Line("bot_role")?.S("bot", b.Name).S("role", raider ? "raider" : "runner").B("behind", behind).End();
                    }
                }
            }
        }

        // A bot fell: if an opponent knocked it over just before, that was a knock-off.
        public void NoteFall(SmartBot victim, double now)
        {
            if (victim == null || victim.TackledBy == null || now - victim.TackledAt > 4.0) return;
            var by = victim.TackledBy;
            by.Knockoffs++;
            Line("bot_knockoff")?.S("bot", by.Name).S("victim", victim.Name).S("stage", victim.Stage.ToString())
               .F("after_s", (float)(now - victim.TackledAt), "0.##").End();
            victim.TackledBy = null;
        }
    }
}
