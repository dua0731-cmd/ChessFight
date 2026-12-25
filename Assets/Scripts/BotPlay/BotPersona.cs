using System;
using System.Linq;
using UnityEngine;

namespace ChessFight.BotPlay
{
    // Who a smart bot is (AI bot pilot, 2026-12-05): how quickly and how exactly it reacts, how much risk it takes and
    // how much it likes to knock others over. The numbers are guesses to be fitted to human logs later (TECH_NOTES 6);
    // every one sits here so a batch can sweep them.
    [Serializable]
    public struct BotPersona
    {
        public string Skill;          // novice / average / good
        public string Style;          // careful / rusher / troublemaker
        public float Reaction;        // s from something new happening to acting on it
        public float TimingNoise;     // s, the spread of a timed press (a jump onto a boat, a run through a gate)
        public float AimNoise;        // degrees, the spread of a jump's or a dive's direction
        public float Wobble;          // degrees of slow weave while running
        public float Margin;          // s of safety kept on timed obstacles (more = waits longer for a clean window)
        public float HeightMargin;    // m kept under the highest drum step a sprint jump can make
        public float Fumble;          // chance a timed press goes badly wrong (late or early by a lot)
        public float Lookahead;       // s ahead a boat or a drum is planned
        public float Patience;        // s waiting at one obstacle before it takes a riskier window
        public float Aggression;      // 0..1: how much it values knocking an opponent over
        public float Dodge;           // chance it notices and dodges a dive coming at it
        public float SprintReserve;   // stamina (0..1) kept for jumps and windows; below it, it walks
        public float FirstLook;       // s spent watching an obstacle the first time it meets one
        public float LookAgain;       // chance it stops to look again at a jump, ride or rope it has seen before (doubled on
                                      // the first one after it fell or missed: people stand and watch where it went wrong)
        public float WindowMargin;    // s more (or less, below 0) a timed place must stay clear after it gets there, in the way
                                      // planner's window choice (WayMap.LateAdd): good/careful later and safer, novice/rusher tighter
        public float SprintUse;       // 0..1, the share of its open-floor spells it holds the sprint key in (WayPilot sprint spells)
        public float HopMean;         // s, the mean gap between its travel dives on open floor (SmartBot.WaySocial WsHopGap;
                                      // round 5, mr8: 4.5 / 2.6 / 1.8 gave 4.1 / 5.1 / 6.2 dives a minute, people 8 - 12.5)
        public float TapEvery;        // s between struggle taps when held
        public float GetUpEarly;      // chance it taps to get up early after its own dive
        public float Wary;            // chance it steps back from the water's edge when an opponent comes near while it waits

        // The social axis (Stage 1, person layer; SmartBot.Social.cs): what it does to people besides racing. Separate
        // from skill and style, the same mix on both teams: one hunter, two racers, a returner, a joker and a timid one.
        public string Social;         // hunter / answerer / returner / racer / joker / novice / bystander
        public float RevengeFar;      // chance it goes back for an attacker it has to travel to (or after a respawn)
        public float SkillPress;      // chance it presses a ready attack skill on an opponent standing on its diagonal
        public float DashEvery;       // s between travel dashes with no opponent near (0: never)
        public float Scuffle;         // chance of a shove at a near opponent at the start line
        public int Tokens;            // social dives in hand at most
        public float TokenEvery;      // s for one social dive back
        public float Feud;            // how much it sticks to one chosen victim
        public float Revenge;         // how much a knock-down by someone makes it go after that one
        public float Toy;             // chance it stands over a downed victim and goes again
        public float Camp;            // how much it likes to wait at a narrow spot for people
        public float Play;            // dive-hops and looking around for no reason
        public float GrabLove;        // chance an approach ends in a grab rather than a dive
        public float Tilt;            // -1 calms down after many falls (stops fighting a while), +1 heats up
        public float EmoteRate;       // chance it shows a feeling when the moment comes (the match's emotes are few)
        public float ChaseGiveUp;     // s a chase lasts at most
        public float RaceCost;        // what leaving the race weighs against a target (racers: a lot)
        public float Budget;          // s of social play it has in hand (spent while in an activity, refills)
        public float BudgetRefill;    // s of budget back a second
        public float Rescue;          // chance it goes to free a held teammate
        public float Notice;          // s before it notices someone who came into view
        public float GangJoin;        // chance it joins a teammate's gang-up (Stage 2b-5; drawn from its own hashed stream)

        // Stage 2b motion numbers (STAGE2B_SPEC.md 2.1), drawn by WithMotion; each one is read only by its own -botHuman item.
        public float StartReact;      // s from the start signal to the first step (start)
        public float LateStart;       // s more for the one in ten that starts late (start)
        public float CamRate;         // deg/s of a camera turn (look)
        public float TapCool;         // s between camera taps, used as TapCool / (.5 + Play) (look, idle)
        public float LaneHabit;       // -1..1: which side of a lane it keeps to (lane)
        public float DriftTau;        // s of its slow drift across a lane (lane)
        public float RouteLook;       // m it looks ahead along its route (lane)
        public int RoundBias;         // -1 rounds things on the left, +1 on the right, 0 the shorter way (lane)
        public float QueueGap;        // m it keeps behind the one ahead in a queue (idle)
        public float FirstLookBot;    // its first-look time against the persona's (idle)
        public int SprintHabit;       // 0 holds the sprint, 1 sprints in bursts, 2 saves stamina (sync)
        public float LateLean;        // how much it leans toward a late go (sync)
        public float FlickPace, FlickAt, PursuitTau, CamNoise, KeyHold, StrafeUse, StopSlop, GlanceRate;   // (look, keys)
        public string Jitter;         // the skill jitter factors drawn (applied only under sync), for bot_info

        // What matches have made of the numbers its judgement goes by (BotGenes): a factor each.
        [NonSerialized] public float[] Genes;
        public float G(Gene g) => Genes != null ? Genes[(int)g] : 1f;

        public override string ToString() => Skill + "/" + Style + "/" + Social;

        public static BotPersona Make(string skill, string style)
        {
            var p = new BotPersona { Skill = skill, Style = style };
            switch (skill)
            {
                case "novice":
                    p.Reaction = .34f; p.TimingNoise = .12f; p.AimNoise = 9f; p.Wobble = 9f; p.Margin = .3f;
                    p.HeightMargin = .14f; p.Fumble = .07f; p.Lookahead = 2.2f; p.FirstLook = 2.5f; p.TapEvery = .3f;
                    p.LookAgain = .55f; p.WindowMargin = -.1f; p.HopMean = 3.5f; p.SprintUse = .7f; p.GetUpEarly = .2f; p.Dodge = .1f; p.Wary = .3f;
                    break;
                case "good":
                    p.Reaction = .2f; p.TimingNoise = .045f; p.AimNoise = 3f; p.Wobble = 4f; p.Margin = .1f;
                    p.HeightMargin = .05f; p.Fumble = .012f; p.Lookahead = 4.5f; p.FirstLook = .8f; p.TapEvery = .17f;
                    p.LookAgain = .05f; p.WindowMargin = 0f; p.HopMean = 1.2f; p.SprintUse = 1f; p.GetUpEarly = .95f; p.Dodge = .45f; p.Wary = .65f;
                    break;
                default:
                    p.Skill = "average";
                    p.Reaction = .26f; p.TimingNoise = .08f; p.AimNoise = 6f; p.Wobble = 6f; p.Margin = .18f;
                    p.HeightMargin = .09f; p.Fumble = .03f; p.Lookahead = 3.2f; p.FirstLook = 1.5f; p.TapEvery = .23f;
                    p.LookAgain = .3f; p.WindowMargin = 0f; p.HopMean = 1.7f; p.SprintUse = .9f; p.GetUpEarly = .5f; p.Dodge = .25f; p.Wary = .5f;
                    break;
            }
            switch (style)
            {
                case "careful":
                    p.Patience = 7f; p.Aggression = .12f; p.SprintReserve = .45f; p.Margin += .08f; p.LookAgain = Mathf.Min(.9f, p.LookAgain * 1.3f); p.WindowMargin += .1f; p.HopMean *= 1.3f; p.Wary = Mathf.Min(1f, p.Wary + .3f);
                    break;
                case "troublemaker":
                    p.Patience = 4f; p.Aggression = .85f; p.SprintReserve = .3f; p.HopMean *= .8f;
                    break;
                default:
                    p.Style = "rusher";
                    p.Patience = 2.5f; p.Aggression = .35f; p.SprintReserve = .15f; p.Margin -= .04f; p.FirstLook *= .5f; p.LookAgain *= .7f; p.WindowMargin -= .1f; p.Wary *= .6f;
                    break;
            }
            return p;
        }

        // A team's six: the same mix on both sides so neither team is stronger (one novice, three average, two good;
        // two of each style), shuffled by the match seed. slot 0..5.
        public static BotPersona ForSlot(int seed, int team, int slot, string mix)
        {
            BotPersona p;
            if (mix == "novice" || mix == "average" || mix == "good") p = Make(mix, StyleFor(seed, slot));
            else
            {
                string[] skills = { "novice", "average", "average", "average", "good", "good" };
                var order = Shuffle(seed * 7 + 11, skills.Length);
                p = Make(skills[order[slot % skills.Length]], StyleFor(seed, slot));
            }
            WithSocial(ref p, SocialFor(seed, slot, mix), new System.Random(seed * 101 + team * 7919 + slot * 13 + 1));
            return p;
        }

        // A team's social mix (the same on both sides; persona_calibration.md 4.4): a hunter (about 0.75 of JY, the most
        // aggressive player of the 11-15 recording), two answerers, a returner, a racer, and one seat drawn per match
        // from the seed: racer 35 %, novice 25 %, joker 25 %, bystander 15 %. The hunter goes to a troublemaker most of
        // the time, a novice or bystander to the novice-skill bot.
        static string SocialFor(int seed, int slot, string mix)
        {
            var styles = new string[6];
            var skillOf = new string[6];
            string[] skills = { "novice", "average", "average", "average", "good", "good" };
            var order = Shuffle(seed * 7 + 11, skills.Length);
            for (int s = 0; s < 6; s++)
            {
                styles[s] = StyleFor(seed, s);
                skillOf[s] = mix == "novice" || mix == "average" || mix == "good" ? mix : skills[order[s]];
            }
            double f = new System.Random(seed * 31 + 7).NextDouble();
            string flex = f < .35 ? "racer" : f < .60 ? "novice" : f < .85 ? "joker" : "bystander";
            string[] kinds = { "hunter", flex, "returner", "racer", "answerer", "answerer" };
            var taken = new string[6];
            var rng = new System.Random(seed * 17 + 3);
            foreach (var kind in kinds)
            {
                float total = 0f;
                var w = new float[6];
                for (int s = 0; s < 6; s++)
                {
                    if (taken[s] != null) continue;
                    w[s] = Affinity(kind, styles[s], skillOf[s]);
                    total += w[s];
                }
                double pick = rng.NextDouble() * total;
                bool placed = false;
                for (int s = 0; s < 6 && !placed; s++)
                {
                    if (taken[s] != null) continue;
                    pick -= w[s];
                    if (pick <= 0) { taken[s] = kind; placed = true; }
                }
                // (a rounding miss at the end: the last free slot)
                for (int s = 5; s >= 0 && !placed; s--) if (taken[s] == null) { taken[s] = kind; placed = true; }
            }
            return taken[slot % 6] ?? "racer";
        }

        static float Affinity(string kind, string style, string skill)
        {
            switch (kind)
            {
                case "hunter": return (style == "troublemaker" ? 6f : style == "rusher" ? 1f : .3f) * (skill == "novice" ? .2f : 1f);
                case "novice": case "bystander": return skill == "novice" ? 20f : style == "careful" ? 1f : .3f;
                case "answerer": return style == "troublemaker" ? 1f : 3f;
                case "returner": return (style == "troublemaker" ? 3f : style == "rusher" ? 2f : 1f) * (skill == "good" ? 2f : 1f);
                case "racer": return (style == "rusher" ? 3f : 1f) * (skill == "good" ? 2f : 1f);
                case "joker": return style == "rusher" ? 3f : style == "troublemaker" ? 2f : 1f;
                default: return 1f;
            }
        }

        // The social numbers of a kind (persona_calibration.md 4.1 / 4.2), each one off by up to a quarter for this bot
        // (no two bots alike). Aggression (the old opportunistic dive) comes from the kind too; the style keeps the risk.
        public static void WithSocial(ref BotPersona p, string social, System.Random rng)
        {
            p.Social = social;
            float tilt;
            switch (social)
            {
                case "hunter":
                    p.Aggression = .85f; p.Revenge = 1f; p.RevengeFar = .5f; p.Feud = 1.4f; p.Toy = .7f; p.Camp = .6f; p.Play = 2f;
                    p.GrabLove = .35f; tilt = .2f; p.EmoteRate = .03f; p.ChaseGiveUp = 14f; p.RaceCost = .05f; p.Budget = 35f;
                    p.BudgetRefill = .22f; p.Rescue = .5f; p.Notice = .25f; p.Tokens = 4; p.TokenEvery = 6f; p.Scuffle = .6f;
                    p.SkillPress = .9f; p.DashEvery = 24f;
                    break;
                case "answerer":
                    p.Aggression = .4f; p.Revenge = .9f; p.RevengeFar = .3f; p.Feud = .3f; p.Toy = .2f; p.Camp = .1f; p.Play = .4f;
                    p.GrabLove = .45f; tilt = .2f; p.EmoteRate = .01f; p.ChaseGiveUp = 5f; p.RaceCost = .35f; p.Budget = 18f;
                    p.BudgetRefill = .10f; p.Rescue = .6f; p.Notice = .25f; p.Tokens = 3; p.TokenEvery = 12f; p.Scuffle = .2f;
                    p.SkillPress = .8f; p.DashEvery = 80f;
                    break;
                case "returner":
                    p.Aggression = .55f; p.Revenge = .9f; p.RevengeFar = .5f; p.Feud = .6f; p.Toy = .4f; p.Camp = .9f; p.Play = .6f;
                    p.GrabLove = .5f; tilt = .2f; p.EmoteRate = .03f; p.ChaseGiveUp = 10f; p.RaceCost = .2f; p.Budget = 25f;
                    p.BudgetRefill = .12f; p.Rescue = .5f; p.Notice = .25f; p.Tokens = 3; p.TokenEvery = 12f; p.Scuffle = .3f;
                    p.SkillPress = .8f; p.DashEvery = 60f;
                    break;
                case "joker":
                    p.Aggression = .6f; p.Revenge = .85f; p.RevengeFar = .2f; p.Feud = .4f; p.Toy = .55f; p.Camp = .15f; p.Play = 1.5f;
                    p.GrabLove = .4f; tilt = .3f; p.EmoteRate = .05f; p.ChaseGiveUp = 8f; p.RaceCost = .25f; p.Budget = 22f;
                    p.BudgetRefill = .14f; p.Rescue = .4f; p.Notice = .25f; p.Tokens = 3; p.TokenEvery = 10f; p.Scuffle = .5f;
                    p.SkillPress = .8f; p.DashEvery = 40f;
                    break;
                case "novice":
                    p.Aggression = .15f; p.Revenge = .3f; p.RevengeFar = 0f; p.Feud = 0f; p.Toy = 0f; p.Camp = 0f; p.Play = .15f;
                    p.GrabLove = .2f; tilt = 0f; p.EmoteRate = 0f; p.ChaseGiveUp = 2f; p.RaceCost = .6f; p.Budget = 6f;
                    p.BudgetRefill = .03f; p.Rescue = .1f; p.Notice = .4f; p.Tokens = 1; p.TokenEvery = 30f; p.Scuffle = .05f;
                    p.SkillPress = .2f; p.DashEvery = 200f;
                    break;
                case "bystander":
                    p.Aggression = .05f; p.Revenge = .05f; p.RevengeFar = 0f; p.Feud = 0f; p.Toy = 0f; p.Camp = 0f; p.Play = .08f;
                    p.GrabLove = .1f; tilt = 0f; p.EmoteRate = 0f; p.ChaseGiveUp = 1f; p.RaceCost = .8f; p.Budget = 3f;
                    p.BudgetRefill = .01f; p.Rescue = 0f; p.Notice = .5f; p.Tokens = 1; p.TokenEvery = 30f; p.Scuffle = 0f;
                    p.SkillPress = 0f; p.DashEvery = 0f;
                    break;
                default:
                    p.Social = "racer";
                    p.Aggression = .2f; p.Revenge = .4f; p.RevengeFar = .05f; p.Feud = 0f; p.Toy = .07f; p.Camp = 0f; p.Play = .3f;
                    p.GrabLove = .3f; tilt = .1f; p.EmoteRate = .01f; p.ChaseGiveUp = 3f; p.RaceCost = .6f; p.Budget = 8f;
                    p.BudgetRefill = .04f; p.Rescue = .15f; p.Notice = .3f; p.Tokens = 2; p.TokenEvery = 20f; p.Scuffle = .1f;
                    p.SkillPress = .4f; p.DashEvery = 60f;
                    break;
            }
            p.Tilt = rng.NextDouble() < tilt ? 1f : -1f;
            float N() => (float)(.75 + .5 * rng.NextDouble());
            p.Aggression = Mathf.Clamp01(p.Aggression * N());
            p.Feud *= N(); p.Revenge *= N(); p.RevengeFar = Mathf.Clamp01(p.RevengeFar * N()); p.Toy *= N(); p.Camp *= N();
            p.Play *= N(); p.GrabLove = Mathf.Clamp01(p.GrabLove * N());
            p.EmoteRate *= N(); p.ChaseGiveUp *= N(); p.RaceCost *= N(); p.Budget *= N(); p.BudgetRefill *= N();
            p.Rescue = Mathf.Clamp01(p.Rescue * N()); p.SkillPress = Mathf.Clamp01(p.SkillPress * N()); p.DashEvery *= N();
            // (noticed after .25-.4 s; a racer .3-.45, a novice .4-.6, a bystander .5-.8)
            float spread = social == "bystander" ? .3f : social == "novice" ? .2f : .15f;
            p.Notice += spread * (float)rng.NextDouble();
        }

        static string StyleFor(int seed, int slot)
        {
            string[] styles = { "careful", "careful", "rusher", "rusher", "troublemaker", "troublemaker" };
            var order = Shuffle(seed * 13 + 5, styles.Length);
            return styles[order[slot % styles.Length]];
        }

        static int[] Shuffle(int seed, int n)
        {
            var rng = new System.Random(seed);
            var a = new int[n];
            for (int i = 0; i < n; i++) a[i] = i;
            for (int i = n - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (a[i], a[j]) = (a[j], a[i]);
            }
            return a;
        }

        // A normal draw (Box-Muller) for the human errors.
        public static float Gauss(System.Random rng, float sigma)
        {
            double u1 = 1.0 - rng.NextDouble(), u2 = rng.NextDouble();
            return (float)(Math.Sqrt(-2.0 * Math.Log(u1)) * Math.Sin(2.0 * Math.PI * u2)) * sigma;
        }

        public static float Clamp(float v, float lo, float hi) => Mathf.Clamp(v, lo, hi);

        // The murmur3 finalizer. Stage 2b's random streams are seeded through it: System.Random's output is affine in a
        // linear seed, so seeds a fixed step apart (slot by slot, bot by bot) gave every match the same spread of draws
        // (STAGE2B_SPEC.md skeptic correction M1).
        public static uint Fmix32(uint h)
        {
            unchecked
            {
                h ^= h >> 16;
                h *= 0x85EBCA6Bu;
                h ^= h >> 13;
                h *= 0xC2B2AE35u;
                h ^= h >> 16;
                return h;
            }
        }

        // A random stream of its own for (seed, team, slot), one salt per stream.
        public static System.Random Hashed(int seed, int team, int slot, uint salt)
        {
            unchecked
            {
                uint h = Fmix32((uint)seed * 0x9E3779B1u + (uint)team * 0x85EBCA6Bu + (uint)slot * 0xC2B2AE35u + salt * 0x27D4EB2Fu);
                return new System.Random((int)(h & 0x7FFFFFFF));
            }
        }

        static float U(System.Random r, float lo, float hi) => lo + (hi - lo) * (float)r.NextDouble();

        // Stage 2b's per-bot motion numbers (STAGE2B_SPEC.md 2.1), called by the runner after ForSlot. Every value is drawn,
        // always in this order, so the stream never depends on the flags; the skill jitter is applied only under sync.
        // The other numbers are read only by their own items, so with every flag off the persona plays as in 2a.
        public static void WithMotion(ref BotPersona p, int seed, int team, int slot, BotHuman flags)
        {
            var r = Hashed(seed, team, slot, 1u);
            p.StartReact = Clamp(.17f + Gauss(r, .04f) + -.17f * (float)Math.Log(1.0 - r.NextDouble()), .12f, 1.2f);
            double late = r.NextDouble(), lateBy = r.NextDouble();
            p.LateStart = late < .10 ? .8f + 1.2f * (float)lateBy : 0f;
            if (p.Skill == "good") { p.StartReact *= .6f; p.LateStart = 0f; }   // (somebody good has the key down when it goes)
            p.CamRate = U(r, 250f, 450f);
            p.TapCool = U(r, 3f, 8f);
            p.LaneHabit = Clamp(Gauss(r, .45f), -.85f, .85f);
            p.DriftTau = U(r, 4f, 9f);
            p.RouteLook = U(r, 3f, 4.5f);
            double round = r.NextDouble();
            p.RoundBias = round < .35 ? -1 : round < .70 ? 1 : 0;
            p.QueueGap = U(r, .7f, 1.3f);
            p.FirstLookBot = U(r, .75f, 1.35f) / 1.05f;
            double habit = r.NextDouble();
            p.SprintHabit = habit < .45 ? 0 : habit < .80 ? 1 : 2;
            p.LateLean = U(r, .6f, 1.4f);
            // The skill jitter. Margin and HeightMargin only ever grow (skeptic correction S4: a cut margin costs the
            // keys that must stay at 100 %); a negative margin (a rusher's) grows toward safety too.
            float jReaction = U(r, .85f, 1.2f), jTiming = U(r, .85f, 1.2f), jAim = U(r, .85f, 1.2f), jPatience = U(r, .75f, 1.3f);
            float jReserve = U(r, -.08f, .08f), jWary = U(r, -.1f, .1f), jMargin = U(r, 1f, 1.15f), jHeight = U(r, 1f, 1.15f);
            float jFumble = U(r, .85f, 1.15f), jLook = U(r, .9f, 1.1f), jTap = U(r, .8f, 1.25f);
            p.FlickPace = U(r, .8f, 1.15f);
            p.FlickAt = U(r, 30f, 50f);
            p.PursuitTau = U(r, .10f, .25f);
            p.CamNoise = U(r, 2f, 4f);
            p.KeyHold = U(r, .10f, .20f);
            p.StrafeUse = U(r, .2f, .6f);
            p.StopSlop = U(r, .03f, .12f);
            p.GlanceRate = U(r, .8f, 2f);
            p.Jitter = string.Join(",", new[] { jReaction, jTiming, jAim, jPatience, jReserve, jWary, jMargin, jHeight, jFumble, jLook, jTap }
                .Select(v => v.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture)));
            if (flags.Sync)
            {
                p.Reaction *= jReaction; p.TimingNoise *= jTiming; p.AimNoise *= jAim; p.Patience *= jPatience;
                p.SprintReserve = Mathf.Clamp01(p.SprintReserve + jReserve); p.Wary = Mathf.Clamp01(p.Wary + jWary);
                p.Margin += Mathf.Abs(p.Margin) * (jMargin - 1f); p.HeightMargin += Mathf.Abs(p.HeightMargin) * (jHeight - 1f);
                p.Fumble *= jFumble; p.Lookahead *= jLook; p.TapEvery *= jTap;
            }
            // GangJoin is a social number (2b-5) but comes from a hashed stream of its own, so WithSocial's draws stay as
            // in 2a: hunter .8, returner and joker .6, answerer .25 (2b-5 doubles it after a recent hurt), racer .15.
            float join;
            switch (p.Social)
            {
                case "hunter": join = .8f; break;
                case "returner":
                case "joker": join = .6f; break;
                case "answerer": join = .25f; break;
                case "racer": join = .15f; break;
                default: join = 0f; break;
            }
            p.GangJoin = Mathf.Clamp01(join * U(Hashed(seed, team, slot, 3u), .75f, 1.25f));
        }
    }
}
