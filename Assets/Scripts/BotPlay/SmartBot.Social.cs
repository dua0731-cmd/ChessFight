using System.Collections.Generic;
using ChessFight.Network;
using ChessFight.RagdollLab;
using UnityEngine;
using PawnState = ChessFight.RagdollLab.PawnState;

namespace ChessFight.BotPlay
{
    // The person layer (Stage 1, 2026-12-05; RigWork/ai-bot-test/human_ref/STAGE1_SPEC.md, STAGE1_NOTES.md): what the
    // people of JY's 11-15 recording did to each other in the water garden, on top of the race. A bot notices people in
    // front of it a moment late, remembers who knocked it down, grabbed it or dunked it (a grudge that fades; twice in a
    // minute and that one is a nemesis), gets heated and frustrated, and now and then leaves the race for a while: it
    // chases someone (revenge, a chosen victim, an easy one by the water, the leader), grabs and hauls them to the water
    // and lunges them in, stands over a downed one and goes again, waits at a narrow spot for whoever comes, goes to free
    // a held teammate, dive-hops along flat ground and looks around while it waits. Emotes and skills are few (the
    // recording had no emote at all). Each bot has its own budget of this, so a match still gets crossed.
    public sealed partial class SmartBot
    {
        enum Act { None, Hunt, Drag, Toy, Camp, Emote }

        // What it holds against one other bot.
        sealed class Rel
        {
            public float Grudge;
            public bool Nemesis;
            public double HurtAt = -999;             // it last knocked me down, grabbed or dunked me
            public bool Answered = true;              // its last knock-down on me was paid back
            public double ViewSince = -1, Seen = -999;
            public double CloseAt = -999;             // last close to me and coming at me
            public int Emotes = -1;
            public readonly List<double> Contacts = new List<double>();   // my hits on it
            public double FeudLogged = -999;
            public double LeftUntil = -999;           // a chase or a duel with it ended: neither goes for the other before this
            public double LeftSet = -999;             // when that walk-off began (a knock-down after it may still be paid back)
            public double HardAt = -999;              // it last grabbed or tackled me on purpose (a queue bump does not count)
            public int WalkOffs;                      // walk-offs this pair has had after contact (both sides keep the same count)
            public double DownAt = -999;              // it last knocked me down (twice in 10 s: I am being worked over)
        }

        readonly Dictionary<SmartBot, Rel> rels = new Dictionary<SmartBot, Rel>();
        readonly Dictionary<SmartBot, (double since, double at, bool rolled, bool go)> rescueRolls =
            new Dictionary<SmartBot, (double, double, bool, bool)>();
        readonly List<(Act act, SmartBot who, string why, float w)> options = new List<(Act, SmartBot, string, float)>();
        float heat, frustration, boredom, budget, diveTokens, socialSinceStage;
        bool socialSet;   // budget and dive tokens set (once: "budget < 0" refilled both whenever an activity ran it dry)
        double nextThink, socialRest, coolUntil = -999, nextHop = -1, nextLook, lookUntil = -1, heldSince = -1, heldDelay = .5;
        double fleeUntil = -1, nextFleeLook;
        Vector3 lookDir;
        PawnState socLast = PawnState.Active;
        int ownFalls, coolAt = -1, camps, scuffles, campStage = -1;
        readonly List<double> fallTimes = new List<double>();
        string emoteWaitKey;
        bool scuffleRolled, scuffleWant;
        SmartBot diveNow;

        Act act;
        SmartBot target;
        string actWhy;
        double actSince, actUntil, letGoUntil, holdUntil, throwUntil;
        Vector3 throwDir;
        bool huntGrab, decided, reTackle;
        double closeSince = -1;   // a hunt: since when it has stood within arm's reach of its (standing) victim
        double closeDelay = .6;   // how long it stands there before it shoves (0.4-1.2 s an approach)
        bool closeGrab;           // that approach ends in the hands instead
        double toyPauseUntil;
        // A hunter's chase: one victim across its hunt, toy and hold acts for 9-21 s (JY's 14 chases: 9-21 s, median 13 s),
        // through its own knock-downs; when it is over or the hunt gives up, it moves on (that one is left alone 8-20 s
        // unless it pays back).
        SmartBot chaseOn;
        double chaseEnd, chaseLast = -999;
        bool KeepsChase => P.Social == "hunter" && (act == Act.Hunt || act == Act.Toy);
        int chain;
        SmartBot chainOn;
        double chainAt = -999;
        // the drag: the nearest lip (the edge of the water) from where it stands
        bool hasLip, lunging, hauling, holdThrow;
        Vector3 lipDir = Vector3.forward;
        float lipDist = 99f;
        double lipAt = -999, turnSince = -1;
        // the camp
        Vector3 campSpot, campFace;
        // the emote
        int emoteSlot, emotesBefore, wantEmote;
        bool emoteSent, emoteCounted;
        double emoteAt, wantEmoteUntil;
        Vector3 emoteFace, wantEmoteFace;
        // who holds it, who touched it last (a dunk's credit), when it came back
        SmartBot captor;
        public SmartBot TouchedBy;
        double touchedAt, respawnedAt = -999;
        string touchKind;
        // an opponent working it over (knocked it down twice in 10 s, or toying with it): a teammate may come to help
        SmartBot harassedBy;
        double harassedSince = -1;
        SmartBot rescueOf;          // the teammate its rescue is for
        double rescueAt = -999;     // its last rescue start (one in 15 s: B6 went for W5 four times in 6 s, s2_a_v3 3001)
        double actEndAt = -999;     // its last act's end (a rescue comes 1.5 s after one at the soonest)
        // its way along the course (the runner tells it each new best metre): a bot that has not got on for 10 s starts
        // nothing but a payback or a rescue, and is nobody's prey
        double progressedAt, upAt = -999;
        float leaderFrom;           // no going for the leader before this race second (6-15 s, a hunter 2-6 s)
        // a chosen victim for a while
        SmartBot feudOn;
        double feudUntil, feudCoolUntil;
        // its last attacker, and whether it goes back for it
        SmartBot lastHurtBy;
        double lastHurtAt = -999;
        bool revengeRolled, revengeWanted, revengeFar;
        // the one it goes back for: near (it stands up next to it) or far (travel, or back from the water first)
        SmartBot revengeOn;
        double revengeFrom, revengeUntil;
        // skills
        int skillsUsed;
        bool diagRolled, diagGo, diagEngaged;
        double diagSeenAt = -999, diagAt, nextDash = -1, diagNextAt, diagFrom = -1, diagHurtAt = -1, dashPressAt = -999;
        double buttAt = -999;
        SmartBot buttOn;
        bool buttLanded;
        // A skill key it pressed that the game has not taken yet. Main refuses the headbutt - no cooldown, no use counted -
        // when nobody stands on its two cells in sight and out of a respawn's guard (RagdollPawn.SetFourJY.cs
        // UpdateDiagHit, R1034), and keeps a press for 0.4 s (HandFeel's buffer). A cast is logged, credited and its gaps
        // spent only once Pawn.SkillUses went up (PressCheck); buttAt is that moment, buttPressAt the key's.
        const double PressWait = .5;
        string pressKind;
        SmartBot pressOn;
        int pressUses;
        double pressAt = -999, pressGap = -1, buttPressAt = -999;
        bool pressTurn;

        public int SocGrabs, SocDrags, SocThrows, SocDunks, SocRevenges, SocAttacked, SocFeuds, SocCamps, SocRescues, SocToys,
            SocEmotes, SocSkills, SocHops, SocHunts, SocRefused;
        public float SocialSeconds;

        // For the runner: a bot in an activity is not stuck (its progress clock is held), up to 40 s a stretch of course.
        public bool SocialHold => act != Act.None && socialSinceStage < 40f;

        int MaxTokens => Mathf.Max(1, P.Tokens);
        int ToyChain => P.Social == "hunter" ? 5 : 3;
        float TokenEvery => Mathf.Max(1f, P.TokenEvery);
        // Hunts and camps it starts a stage (its best one; revenge and rescue are free): keeps a crowd by the water, where
        // the fallen come back, from turning into an endless brawl.
        int stageStarts;
        int MaxStarts => P.Social == "hunter" ? 5 : P.Social == "returner" || P.Social == "joker" ? 4 : P.Social == "answerer" ? 3
            : P.Social == "racer" ? 2 : 1;
        const float GrudgeMax = 2.5f;
        // A duel runs a few exchanges, then one walks off (persona_calibration.md 4.1 "duel exchanges": hunter 2-5, joker
        // 4-6, answerer / returner 1-3, racer 0-1), counted as the pair's hits both ways in the last 30 s. Without an end two
        // bots by the water grabbed and knocked each other for 30 s (s2_a_v1 seed 4002, B1 and W5, 17-44 s: 5 grabs); with
        // only its own hits counted, two hunters hitting once in 3-7 s never reached 6 and went on for 69 s, 22 contacts
        // (s2_a_v2 seed 3001, B5 and W5).
        // (a racer 3: at 2, one earlier contact and the knock-down itself left it no payback - 23 % against s1_b's 42 %)
        int DuelMax => P.Social == "hunter" || P.Social == "joker" ? 6 : P.Social == "returner" ? 4
            : P.Social == "answerer" || P.Social == "racer" ? 3 : 2;

        // (slack: hits left out of the count - a payback leaves out the knock-down it answers; counted, it spent 44 of
        // s2_a_v3's 159 answerer rolls before they were rolled, and paybacks fell from 38 % to 27 %)
        bool DuelSpent(SmartBot o, int slack = 0)
        {
            if (DuelRun(o) >= DuelRunMax) return true;
            int n = 0;
            foreach (var t in RelOf(o).Contacts) if (T - t <= 30.0) n++;
            foreach (var t in o.RelOf(this).Contacts) if (T - t <= 30.0) n++;
            return n - slack >= DuelMax;
        }

        // How long the pair's present run of contacts (both ways, no gap over 8 s) has gone on; 0 when the last is over 8 s
        // ago. At 18 s the pair is spent whatever the count (paybacks too): a hunter's feud with a racer, its toys and
        // paybacks both ways stayed under the 30 s count and ran 34 s, 8 contacts (s2_a_v4b 2000, B1 and W3).
        const double DuelRunMax = 18.0;
        static readonly List<double> runScratch = new List<double>();
        double DuelRun(SmartBot o)
        {
            runScratch.Clear();
            runScratch.AddRange(RelOf(o).Contacts);
            runScratch.AddRange(o.RelOf(this).Contacts);
            if (runScratch.Count == 0) return 0.0;
            runScratch.Sort();
            double first = runScratch[runScratch.Count - 1];
            if (T - first > 8.0) return 0.0;
            for (int i = runScratch.Count - 2; i >= 0 && first - runScratch[i] <= 8.0; i--) first = runScratch[i];
            return T - first;
        }

        // A payback leaves out the knock-down it answers; an answerer, whose part is answering, one more (23 of its 29 near
        // rolls that said no in s2_a_v4b had a pair of three or more contacts; paybacks answered 27 % in 10 s, 30-40 % wanted).
        int PaySlack => P.Social == "answerer" ? 2 : 1;

        // It walked off from that one (or that one from it), and that one has not come at it since.
        bool LeftAlone(SmartBot o)
        {
            var r = RelOf(o);
            return T < r.LeftUntil && r.HardAt <= r.LeftSet;
        }

        // The runner: a new best metre along its way.
        public void Progressed() => progressedAt = T;

        Rel RelOf(SmartBot o)
        {
            if (!rels.TryGetValue(o, out var r)) rels[o] = r = new Rel();
            return r;
        }

        public void SocialSummary(BotPlayLog l) => SocialCounts(l);

        BotPlayLog SocialCounts(BotPlayLog l) =>
            l?.S("social", P.Social).I("s_hunts", SocHunts).I("s_grabs", SocGrabs).I("s_drags", SocDrags).I("s_throws", SocThrows)
              .I("s_dunks", SocDunks).I("s_revenges", SocRevenges).I("s_attacked", SocAttacked).I("s_feuds", SocFeuds)
              .I("s_camps", SocCamps).I("s_rescues", SocRescues).I("s_toys", SocToys).I("s_emotes", SocEmotes)
              .I("s_skills", SocSkills).I("s_refused", SocRefused).I("s_hops", SocHops).F("social_s", SocialSeconds, "0.#");

        // ------------------------------------------------------------------ senses and memory (every frame)

        void Sense(float dt)
        {
            if (dt <= 0f || dt > .5f) dt = .02f;
            if (!socialSet)
            {
                socialSet = true;
                budget = P.Budget;
                diveTokens = MaxTokens;
                // (its first look round comes 1-4 s in, and the leader is nobody's target before 6-15 s, a hunter's before
                // 2-6 s: in 7 of 8 s2_a_v2 matches a hunter went for seat 1 within 1.1 s, and with 6-15 s for every kind the
                // hunters' plaza starts in the first 6 s fell from 20 to 4, s2_a_v3)
                nextThink = T + 1.0 + 3.0 * rng.NextDouble();
                leaderFrom = P.Social == "hunter" ? 2f + 4f * (float)rng.NextDouble() : 6f + 9f * (float)rng.NextDouble();
                progressedAt = T;
            }
            heat = Mathf.Max(0f, heat - .03f * dt);
            frustration = Mathf.Max(0f, frustration - .01f * dt);
            budget = Mathf.Min(P.Budget, budget + P.BudgetRefill * dt);
            diveTokens = Mathf.Min(MaxTokens, diveTokens + dt / TokenEvery);
            // (grudges halve in 40 s; a nemesis in 120 s, a hunter's in 300 s: JY and his rival over 345 s)
            float fade = Mathf.Exp(-dt * .693f / 40f), fadeNemesis = Mathf.Exp(-dt * .693f / (P.Social == "hunter" ? 300f : 120f));
            var face = Flat(g.LDir(Pawn.Facing));
            face = face.sqrMagnitude > 1e-4f ? face.normalized : Vector3.forward;
            // (flag look: the view is the camera's, not the body's)
            if (H.Look) face = Quaternion.AngleAxis(camYaw, Vector3.up) * Vector3.forward;
            foreach (var o in world.Bots)
            {
                if (o == this || o.Pawn == null) continue;
                var r = RelOf(o);
                r.Grudge *= r.Nemesis ? fadeNemesis : fade;
                var rel = Flat(o.Local - pL);
                float d = rel.magnitude;
                // In view: 140 degrees in front within 9 m, or touching close; noticed a moment later.
                bool view = d < 2f || (d < 9f && Mathf.Abs(o.Local.y - pL.y) < 3f && Vector3.Dot(face, rel / d) > .34f);
                if (view)
                {
                    if (r.ViewSince < 0) r.ViewSince = T;
                    if (T - r.ViewSince >= P.Notice) r.Seen = T;
                }
                else r.ViewSince = -1;
                if (o.Team != Team && d < 1.8f)
                {
                    var v = Flat(o.LocalVel);
                    if (v.magnitude > 1.5f && Vector3.Dot(v, -rel) > .5f * v.magnitude * Mathf.Max(d, .01f)) r.CloseAt = T;
                }
                int e = o.Pawn.EmotesPlayed;
                if (r.Emotes >= 0 && e > r.Emotes && d < 8f && T - r.Seen < .6) SawEmote(o, r);
                r.Emotes = e;
            }
            // Knocked down, not by its own dive: who did it.
            var state = Pawn.State;
            if (state == PawnState.Ragdoll && socLast == PawnState.Active && !ownDive) KnockedDown();
            if (state == PawnState.Active && socLast != PawnState.Active) upAt = T;
            socLast = state;
            // Held: by whom (R1006: the first hand wins, GripAgeOn says whose).
            if (Pawn.BeingHeld)
            {
                if (heldSince < 0) { heldSince = T; heldDelay = .6 + 1.2 * rng.NextDouble(); }
                var c = CaptorOf(this);
                if (c != null && c != captor)
                {
                    captor = c;
                    if (c.Team != Team) { Hurt(c, "grab", .6f); RelOf(c).HardAt = T; }
                }
            }
            else { heldSince = -1; captor = null; }
            PressCheck();
            // Its headbutt landed.
            if (buttOn != null && !buttLanded && T - buttAt < 1.2 && buttOn.Pawn != null && buttOn.Pawn.State == PawnState.Ragdoll)
            {
                buttLanded = true;
                Contact(buttOn, "headbutt");
            }
            // (the social clock that SocialHold reads runs during any act, in the garden or not; NoteSection restarts it)
            if (act != Act.None) socialSinceStage += dt;
            if (act != Act.None && GardenIn >= 0f && GardenOut < 0f)
            {
                SocialSeconds += dt;
                if (act != Act.Drag) budget -= dt;
            }
            if (act != Act.None) boredom = 0f;
            else if (waitKey != null) boredom = Mathf.Min(2f, boredom + .05f * dt);
            else boredom = Mathf.Max(0f, boredom - .1f * dt);   // (a wait's boredom fades within ~20 s of racing)
        }

        void KnockedDown()
        {
            // (a kept hunt stands up with its arm's-reach clock started again: it used to shove the moment it was up)
            closeSince = -1;
            SmartBot by = null;
            if (TackledBy != null && T - TackledAt < .8) by = TackledBy;
            if (by == null)
                foreach (var o in world.Bots)
                    if (o.Team != Team && ((o.diveAt == this && T - o.divedAt < .8) || (o.buttOn == this && T - o.buttAt < 1.2))) { by = o; break; }
            bool aimed = by != null;
            if (by == null)
            {
                float best = 3f;
                foreach (var o in world.Bots)
                {
                    if (o.Team == Team || o.Pawn == null) continue;
                    float d = Flat(o.Local - pL).magnitude;
                    if (d < best && ((o.Pawn.Diving && d < 3f) || RelOf(o).CloseAt > T - .6)) { best = d; by = o; }
                }
            }
            // (a hunter gets up and goes on after its victim when the victim itself or nothing it saw knocked it down, and half
            // the time when someone else did - JY kept his victim and ignored the new attacker twice, 4.3 #3; the other half
            // it stops, and the payback roll as it stands up decides)
            bool keep = (KeepsChase && (by == null || by == target || rng.NextDouble() < .5)) || GangHunt;
            // (a hold ends here too: a body that goes limp lets go, RagdollPawn.cs:800-801; the act used to stay open until it
            // stood up and logged "lost_grip", so 0.4-1.2 s holds read as 2.6-3 s)
            if (act != Act.None && !keep) EndAct("knocked_down");
            // (a teammate's dive that knocked it over: friendly fire, logged)
            if (by == null)
                foreach (var o in world.Bots)
                    if (o != this && o.Team == Team && o.ownDive && T - o.divedAt < .8 && o.Pawn != null && Flat(o.Local - pL).magnitude < 1.8f)
                    {
                        world.Line("soc_ff")?.S("bot", o.Name).S("victim", Name).S("on", o.diveAt?.Name).B("gang", o.gang != null).End();
                        break;
                    }
            if (by == null) { frustration += .05f; return; }
            SocAttacked++;
            Hurt(by, "down", 1f);
            if (aimed) RelOf(by).HardAt = T;
            TouchedNow(by, "down");
        }

        void Hurt(SmartBot by, string kind, float amount)
        {
            var r = RelOf(by);
            if (H.Gang)
            {
                world.Gangs.NoteHurt(this, by, T);
                if (gang != null && by == gang.Victim) gang.ThirdOk = true;
            }
            if (T - r.HurtAt < 60.0 && !r.Nemesis)
            {
                r.Nemesis = true;
                world.Line("soc_nemesis")?.S("bot", Name).S("of", by.Name).End();
            }
            r.Grudge = Mathf.Min(GrudgeMax, r.Grudge + amount * (r.Nemesis ? 1.5f : 1f));
            r.HurtAt = T;
            if (kind == "down")
            {
                r.Answered = false;
                // (a second knock-down by the same one within 10 s: it is being worked over, a teammate may come)
                if (T - r.DownAt < 10.0 && (harassedBy != by || T - harassedSince > 12.0)) { harassedBy = by; harassedSince = T; }
                r.DownAt = T;
            }
            heat = Mathf.Min(2f, heat + .35f);
            lastHurtBy = by;
            lastHurtAt = T;
            revengeRolled = false;
            world.Line("soc_hurt")?.S("bot", Name).S("by", by.Name).S("kind", kind).F("grudge", r.Grudge, "0.##").B("nemesis", r.Nemesis)
                 .S("social", P.Social).End();
        }

        public void TouchedNow(SmartBot by, string kind)
        {
            TouchedBy = by;
            touchedAt = T;
            touchKind = kind;
        }

        // Its own hit on x (a tackle, a grab, a headbutt): heat, a revenge paid, a feud counted.
        void Contact(SmartBot x, string kind)
        {
            if (x == null || x.Team == Team) return;
            var r = RelOf(x);
            r.Contacts.Add(T);
            r.Contacts.RemoveAll(t => T - t > 30.0);
            heat = Mathf.Min(2f, heat + .2f);
            if (x == revengeOn) revengeOn = null;
            // (paid back before its roll came - a kept hunt rolls only when it ends - is paid: no roll for it then; 15
            // stale rolls in s2_a_v2 started 10 revenge hunts)
            if (x == lastHurtBy) revengeRolled = true;
            x.TouchedNow(this, kind);
            if (!r.Answered && T - r.HurtAt <= 10.0)
            {
                r.Answered = true;
                SocRevenges++;
                world.Line("soc_revenge")?.S("bot", Name).S("on", x.Name).S("kind", kind).F("after_s", (float)(T - r.HurtAt), "0.#")
                     .S("social", P.Social).End();
            }
            if (r.Contacts.Count >= 3 && T - r.FeudLogged > 30.0)
            {
                r.FeudLogged = T;
                SocFeuds++;
                world.Line("soc_feud")?.S("bot", Name).S("on", x.Name).I("contacts", r.Contacts.Count).End();
            }
            if (feudOn == null && T >= feudCoolUntil && rng.NextDouble() < P.Feud * .5)
            {
                feudOn = x;
                // (focus: a hunter 15-20 s an episode, a returner ~15 s, a joker 5-10 s, an answerer 5 s)
                feudUntil = T + (P.Social == "hunter" ? 15.0 + 5.0 * rng.NextDouble() : P.Social == "returner" ? 15.0
                    : P.Social == "joker" ? 5.0 + 5.0 * rng.NextDouble() : 5.0);
                world.Line("soc_feud_on")?.S("bot", Name).S("on", x.Name).End();
            }
        }

        // Its dive knocked x over (WatchBody): stand over it and go again now and then.
        void Tackled(SmartBot x)
        {
            Contact(x, "tackle");
            if (chainOn != x || T - chainAt > 12.0) { chainOn = x; chain = 0; }
            chain++;
            chainAt = T;
            if (H.Gang && GangHunt && gang.Victim == x) return;
            bool mine = (act == Act.Hunt || act == Act.Toy) && target == x;
            if (!mine && act != Act.None) return;
            // (not where play is not allowed - the drums, the lock, the dyke, the boats: those toys ended at once as
            // "not_here" - nor once a hunter's chase on that one is over)
            // (that chase itself, or its walk-off after it: a later tackle on the same one may be a toy again)
            bool chaseOver = x == chaseOn && T > chaseEnd && (mine || T < RelOf(x).LeftUntil);
            // (a toy chain is hits too: at the pair's cap it walks off)
            bool spent = DuelSpent(x);
            // (nor one queued for a boat: that queue is the race - 17 toys began on the quay in s2_a_v4, 4 in s2_a_v3)
            bool queued = x.Stage == GardenStage.Quay && x.waitKey != null;
            // (nor one it is walking off from: a dive with no act of its own still knocks it over - 2001 B5/W5 in s2_a_v6b)
            bool walkingOff = !mine && T < RelOf(x).LeftUntil;
            if (chain < ToyChain && budget > 2f && !chaseOver && !spent && !queued && !walkingOff && Allowed(false)
                && MayAttack(x, "toy") && rng.NextDouble() < P.Toy * (.6f + .4f * heat))
            {
                if (H.Sync) DeferToy(x);   // (flag sync: a moment later)
                else StartToy(x);
            }
            else if (mine) EndAct(chaseOver ? "chase_over" : spent ? "duel_over" : "hit");
        }

        // Someone it dunked (by its hands or a knock): a taunt now and then.
        void Dunked(SmartBot victim, string kind)
        {
            bool byHand = kind == "throw" || kind == "drag" || kind == "release" || kind == "grab";
            if (byHand) SocDunks++;
            heat = Mathf.Min(2f, heat + .3f);
            world.Line("soc_dunk")?.S("bot", Name).S("victim", victim.Name).S("kind", kind).S("social", P.Social).End();
            if (rng.NextDouble() < P.EmoteRate * (byHand ? .7f : .3f)) Want(2, 6.0, Flat(victim.Local - pL));
        }

        void SawEmote(SmartBot o, Rel r)
        {
            if (o.Team != Team) r.Grudge = Mathf.Min(GrudgeMax, r.Grudge + .3f);
            world.Line("soc_saw_emote")?.S("bot", Name).S("of", o.Name).End();
            if (rng.NextDouble() < P.EmoteRate * .2f) Want(o.Team != Team ? 2 : 3, 4.0, Flat(o.Local - pL));
        }

        void Want(int slot, double within, Vector3 face)
        {
            if (world.EmotesLeft <= 0) return;
            wantEmote = slot;
            wantEmoteUntil = T + within;
            wantEmoteFace = face;
        }

        void SocialFall(string cause)
        {
            if (g == null) return;
            ownFalls++;
            frustration += .25f;
            if (act != Act.None) EndAct("fell");
            var by = TouchedBy;
            if (by != null && by.Team != Team && T - touchedAt < 4.0)
            {
                by.Dunked(this, touchKind);
                Hurt(by, "dunk", 2f);
                if (RelOf(by).Nemesis && rng.NextDouble() < P.EmoteRate) Want(5, 9.0, Vector3.zero);
            }
            else if (ownFalls >= 3 && rng.NextDouble() < P.EmoteRate * .3f) Want(4, 9.0, Vector3.zero);
            TouchedBy = null;
            // Two or three falls within 60 s: no attacks for 8-15 s or until that obstacle is behind it (a joker only when
            // it is being chased); a tilter heats instead.
            fallTimes.Add(T);
            fallTimes.RemoveAll(t => T - t > 60.0);
            if (coolAt < 0) coolAt = 2 + rng.Next(2);
            if (fallTimes.Count >= coolAt)
            {
                fallTimes.Clear();
                coolAt = 2 + rng.Next(2);
                if (P.Tilt < 0f && (P.Social != "joker" || ChasedNow()))
                {
                    coolUntil = T + 8.0 + 7.0 * rng.NextDouble();
                    world.Line("soc_cool")?.S("bot", Name).I("falls", ownFalls).F("for_s", (float)(coolUntil - T), "0").End();
                }
                else if (P.Tilt > 0f)
                {
                    heat = Mathf.Min(2f, heat + .6f);
                    world.Line("soc_tilt")?.S("bot", Name).I("falls", ownFalls).End();
                }
            }
        }

        // How many of its team this one hurt in the last 30 s (two or more: a third may join the chase).
        int HurtOfTeam(SmartBot o)
        {
            int n = 0;
            foreach (var m in world.Bots)
                if (m.Team == Team && m.rels.TryGetValue(o, out var r) && T - r.HurtAt < 30.0) n++;
            return n;
        }

        bool ChasedNow()
        {
            foreach (var o in world.Bots)
                if (o.Team != Team && o.act == Act.Hunt && o.target == this && Flat(o.Local - pL).magnitude < 6f) return true;
            return false;
        }

        // A new best stage: the stage's start count again, and a cool-down ends with the obstacle crossed.
        void SocialNewStage()
        {
            stageStarts = 0;
            if (coolUntil > T) coolUntil = T;
        }

        // A free-hand moment (people emote only then): waiting at an obstacle with an opponent in view, not just hit,
        // nobody at arm's length.
        bool FreeHand()
        {
            if (waitKey == null || Waited < 1f || T - lastHurtAt < 6.0 || !Pawn.Grounded || OpponentNear(2.5f) || !Allowed(false)) return false;
            foreach (var o in world.Bots)
                if (o.Team != Team && o.Pawn != null && T - RelOf(o).Seen < 1.0 && Flat(o.Local - pL).magnitude < 12f) return true;
            return false;
        }

        void SocialRespawn()
        {
            respawnedAt = T;
            heldSince = -1;
            captor = null;
            throwUntil = -1;
            if (act != Act.None) EndAct("respawn");
        }

        // ------------------------------------------------------------------ the activity (after Dodge, before Dive)

        bool Social(out PawnInput input)
        {
            input = default;
            // A throw's lunge: the hands stay closed until it lets go.
            if (T < throwUntil)
            {
                input.grab = true;
                FaceTo(throwDir, 360f);
                Intent = "물에 던지기";
                return true;
            }
            // Someone in its hands: haul it to the water, or let go.
            if (Pawn.HoldingPawn(out _))
            {
                var held = HeldVictim();
                if (held != null)
                {
                    if (act != Act.Drag || target != held) StartDrag(held);
                    return Drag(out input);
                }
            }
            else if (act == Act.Drag) EndAct("lost_grip");
            // A hand on the floor or a boat (a hand takes the nearest thing while the key is down): let go a moment.
            if (Pawn.Grabbing && !Pawn.HoldingPawn(out _)) letGoUntil = T + .25;
            if (act != Act.None && !Allowed(false)) EndAct("not_here");
            // (flag gang, M3: an act ends the moment its target starts a maneuver - a committed hop, a drum run-up, a gate
            // or robot run, a bar jump, a bar's carry)
            if (H.Gang && act != Act.None && act != Act.Drag && target != null && target.Maneuvering(false)) EndAct("target_busy");
            if (H.Sync) ToyTick();
            if (T >= nextThink)
            {
                // Its own clock, a little uneven: two bots do not decide (or grab) in the same frame.
                nextThink = T + .17 + rng.NextDouble() * .16;
                if (wantEmote != 0 && (T > wantEmoteUntil || world.EmotesLeft <= 0)) wantEmote = 0;
                if (wantEmote != 0 && act == Act.None && FreeHand()) StartEmote();
                else Think();
            }
            if (diveNow != null)
            {
                var x = diveNow;
                diveNow = null;
                var rel = Flat(x.Local - pL);
                if (Pawn.Grounded && T >= diveCooldown && rel.sqrMagnitude > .01f)
                {
                    input = SocialDive(x, rel.normalized, "scuffle");
                    return true;
                }
            }
            switch (act)
            {
                case Act.Hunt: return Hunt(out input);
                case Act.Toy: return Toy(out input);
                case Act.Camp: return Camp(out input);
                case Act.Emote: return EmoteStep(out input);
            }
            return DiveHop(out input);
        }

        // Where it may leave the race: not on the drums or the boats, not in the sluice lock or among the robot arms (a
        // chase there ignores their timing), not committed to a jump, a drum, a gate or a robot crossing, near the race
        // line; to start one, also rested, cool and with budget left.
        bool Allowed(bool start, bool rescue = false)
        {
            switch (Stage)
            {
                case GardenStage.Plaza: case GardenStage.Canal: case GardenStage.Ramp: case GardenStage.WestLanding:
                case GardenStage.EastLanding: case GardenStage.Quay: case GardenStage.GateYard:
                    break;
                default:
                    return false;
            }
            if (Riding != null || (hop != null && hop.Committed) || drumPhase >= 2 || gateGoing >= 0 || robotGoing >= 0) return false;
            if (Flat(pL - g.L(RouteTarget)).magnitude > 17.5f) return false;
            if (gaitDrumHeld && world.Gait != null && world.Gait["drum_held_nosocial"] > 0f) return false;   // (-botGait section 10 step 7)
            if (start && GaitCrossBlock()) return false;   // (-botGait build 21 cross_block)
            if (!start) return true;
            // (not from the boat queue, and not straight after coming back from the water)
            // (a hunter does: the quay was ~40 s of nothing for the two hunters under 10 %, s2_a_v4b 1000 W5 and 4002 W6)
            if (Stage == GardenStage.Quay && waitKey != null && P.Social != "hunter") return false;
            // (a held or worked-over teammate near: the budget does not hold it back, and of the rest after its last act only
            // 1.5 s does - 13 of s2_a_v2's 20 holds over 2 s had a free teammate within 9 m, and 1 was rescued; with no rest
            // at all, rescues re-started 2-4 times on one teammate in s2_a_v3) - nor does a low budget hold back a payback
            // (answerers, the smallest budget among the fighters, paid back 21 % of their knock-downs in s2_a_v4)
            return Pawn.Grounded && (T >= socialRest || RevengeOpen || (rescue && T - actEndAt >= 1.5)) && T >= coolUntil
                && T - respawnedAt > 5.0 && (budget > 4f || rescue || RevengeOpen) && socialSinceStage < 40f && !Pawn.Exhausted
                && GardenOut < 0f;
        }

        // It got up wanting to pay back the one who knocked it down, and still may.
        bool RevengeOpen => revengeOn != null && T >= revengeFrom && T < revengeUntil;

        // ... or will in a moment: from its roll to the end of that window it starts no other chase or camp.
        bool Paying => revengeOn != null && T < revengeUntil;

        void Think()
        {
            if (feudOn != null && T > feudUntil) { feudOn = null; feudCoolUntil = T + 20.0; }
            if (H.Gang && gang != null) GangTick();
            if (world.Gait != null && world.Gait["revenge_log"] > 0f) GaitRevengeWatch();   // (-botGait section 10: lost go rolls)
            if (act == Act.Hunt) { CheckHunt(); return; }
            if (act == Act.Camp) { CampLook(); return; }
            if (act != Act.None) return;
            // The start line: a shove at whoever stands near, for fun (the recording's 9-15 s), once.
            if (clock < 10f && Stage == GardenStage.Plaza && scuffles == 0 && Pawn.Grounded)
            {
                if (!scuffleRolled)
                {
                    scuffleRolled = true;
                    scuffleWant = rng.NextDouble() < P.Scuffle;
                }
                if (scuffleWant)
                    foreach (var o in world.Bots)
                    {
                        if (o.Team == Team || o.Pawn == null || o.Pawn.State != PawnState.Active) continue;
                        var rel = Flat(o.Local - pL);
                        float d = rel.magnitude;
                        if (d < 1.2f || d > 3f || T - RelOf(o).Seen > .5 || !SlideOk(rel / d)) continue;
                        if ((H.Gang && !MayAttack(o, "scuffle")) || !DiveOk(rel / d, o)) continue;
                        scuffles++;
                        diveNow = o;
                        return;
                    }
            }
            float hot = heat + (P.Tilt > 0f ? frustration * .5f : 0f);
            // Its last attacker: decided once a knock-down, as it gets up (and then it may go at once, rested or not).
            // Near: the attacker within ~3.5 m as it stands up; it goes 0.3-1.5 s later, within 8 s of the hit. Far: farther,
            // or back from the water first; 4-15 s after the hit, up to 20 m.
            if (H.Sync && lastHurtBy != null && T - lastHurtAt < 15.0 && !revengeRolled && Pawn.State == PawnState.Active && Pawn.Grounded
                && RevengeWait()) return;   // (flag sync: the roll comes a moment later)
            if (lastHurtBy != null && T - lastHurtAt < 15.0 && !revengeRolled && Pawn.State == PawnState.Active && Pawn.Grounded)
            {
                revengeRolled = true;
                float dd = Flat(lastHurtBy.Local - pL).magnitude;
                revengeFar = dd > 3.5f || respawnedAt > lastHurtAt || T - lastHurtAt > 8.0;
                // (cold x0.85: at x0.7 a quarter of the answerers' near rolls said no, s2_a_v4)
                float chance = revengeFar ? P.RevengeFar : P.Revenge * (.85f + .3f * hot);
                // (it has had its exchanges with that one - the knock-down it answers left out - or walked off from it: it
                // lets it go)
                if (DuelSpent(lastHurtBy, PaySlack) || LeftAlone(lastHurtBy)) chance = 0f;
                revengeWanted = rng.NextDouble() < Mathf.Clamp01(chance);
                // (-botGait section 11 revenge_newest: a no clears the older roll's target)
                if (!revengeWanted && world.Gait != null && world.Gait["revenge_newest"] > 0f) revengeOn = null;
                if (revengeWanted)
                {
                    revengeOn = lastHurtBy;
                    revengeFrom = revengeFar ? System.Math.Max(T + .3, lastHurtAt + 4.0) : T + .3 + 1.2 * rng.NextDouble();
                    revengeUntil = lastHurtAt + (revengeFar ? 15.0 : 8.0);
                }
                world.Line("soc_revenge_roll")?.S("bot", Name).S("on", lastHurtBy.Name).B("go", revengeWanted).B("far", revengeFar)
                     .F("d", dd, "0.#").End();
            }
            // (-botGait revenge_keep: a person keeps the grudge where no act is allowed - on the drums, at a gate, in a crossing -
            // and pays it back at the next place it can, within revenge_keep s of the hit; at most twice at one victim in
            // 30 s. Under the switch the race is ~20 s quicker and half the paybacks that went ran out on such stretches.)
            if (revengeOn != null && T < revengeUntil && world.Gait != null && world.Gait["revenge_keep"] > 0f && !Allowed(true)
                && !(divesAt.TryGetValue(revengeOn, out var paid) && T - paid.since < 30.0 && paid.n >= 2))
                // (section 10: the grudge is kept revenge_keep s from the hit - build 15's T + 3 cap left it at 3 s)
                revengeUntil = System.Math.Max(revengeUntil, lastHurtAt + world.Gait["revenge_keep"]);
            bool free = Allowed(true);
            // (a rescue: rested 1.5 s since its last act, and its last rescue 15 s ago or more)
            bool helper = T - rescueAt >= 15.0 && Allowed(true, true);
            if (!free && !helper) return;
            // (flag gang: join a teammate's gang, or call one, before the hunt choice)
            if (H.Gang && free && !Paying && GangThink()) return;
            options.Clear();
            // A teammate within 9 m held, toyed with or knocked down twice in 10 s by an opponent: go for that one. One roll
            // an episode and one act a roll (the roll stayed "go" and every act brought the option back: 74 rescue starts in
            // s2_a_v3, ten groups re-started 2-4 times). A hold's roll comes 0.4-1 s after the grab, if it is still held: at
            // 1-2 s (s2_a_v4) 5 of 54 holds drew a rescue and 2 of 29 holds over 2 s were broken up by a teammate, as holds
            // end at 2.1 s (median) and the rescuer needs ~0.9 s to reach the captor. A worked-over one's comes 4-10 s in
            // (4.3 #1: 4-25 s late). Not for a captor over 11 m away (9 m for a hold: the run would outlast it) or one it has
            // had its exchanges with.
            foreach (var m in world.Bots)
            {
                if (!helper) break;
                if (m.Team != Team || m == this || m.Pawn == null) continue;
                var c = Tormentor(m);
                if (c == null || Flat(m.Local - pL).magnitude > 9f) continue;
                bool held = m.Pawn.BeingHeld;
                double since = held ? m.heldSince : m.harassedSince;
                if (since < 0) continue;   // (held this frame, not yet felt by the held one)
                if (!rescueRolls.TryGetValue(m, out var rr) || rr.since != since)
                    // (a hold's roll 0.25-0.7 s in: at 0.4-1.0 s strict credit was 19 % then 3 %, s2_a_v4b and s2_a_v5)
                    rescueRolls[m] = rr = (since, since + (held ? .25 + .45 * rng.NextDouble() : 4.0 + 6.0 * rng.NextDouble()), false, false);
                if (T < rr.at) continue;
                if (!rr.rolled)
                {
                    rr.rolled = true;
                    rr.go = rng.NextDouble() < P.Rescue;
                    rescueRolls[m] = rr;
                }
                if (!rr.go || RescuersOn(c) >= 1 || !Reachable(c, true) || Flat(c.Local - pL).magnitude > (held ? 9f : 11f)
                    || DuelSpent(c) || LeftAlone(c))
                    continue;
                options.Add((Act.Hunt, c, "rescue", 3f));
            }
            // (the leader: the best stage, and among equals the one nearest the way ahead - not the first of the list, which
            // made W1 / B1 everyone's leader on the start line)
            SmartBot leader = null;
            float leadGap = 0f;
            var ahead = g.L(RouteTarget);
            foreach (var o in world.Bots)
            {
                if (o.Team == Team) continue;
                float gap = Flat(o.Local - ahead).magnitude;
                if (leader == null || o.bestStage > leader.bestStage || (o.bestStage == leader.bestStage && gap < leadGap)) { leader = o; leadGap = gap; }
            }
            bool capped = stageStarts >= MaxStarts;
            // (a bot that has not got on along its way for 10 s - stuck, or held back by its own fights - starts nothing but
            // a payback or a rescue: two bots hauled and hunted each other in a pocket at the plaza's canal end for 114 s,
            // s2_a_v2 seed 2001)
            // (one queued at an obstacle is waiting its turn, not stuck, and a hunter keeps hunting: held to this, hunters'
            // social time fell from 25 % to 19 %, s2_a_v3)
            bool idle = T - progressedAt > 10.0 && waitKey == null && P.Social != "hunter";
            foreach (var o in world.Bots)
            {
                if (!free) break;
                if (o.Team == Team || o.Pawn == null || o.Pawn.Floating || !Reachable(o, true)) continue;
                var r = RelOf(o);
                float d = Flat(o.Local - pL).magnitude;
                bool revenge = o == revengeOn && T >= revengeFrom && T < revengeUntil;
                if ((capped || idle) && !revenge) continue;
                // (a payback it means to make comes first - and not early under another name: 64 of s2_a_v4's 215 rolls
                // that said go were followed by another act first, half of them on someone else; 14 of 197 in s2_a_v4b)
                if (Paying && !revenge) continue;
                // (a chase or a duel it walked off from: it moved on from that one for a while - a payback too, unless that
                // one came at it again after; a payback skipped this and started a new chase 0.3 s after "chase_over")
                if (T < r.LeftUntil && !(revenge && r.HardAt > r.LeftSet)) continue;
                // (nor one it has had its exchanges with)
                if (!revenge && DuelSpent(o)) continue;
                // (one queued for a boat is left alone: that queue is the race)
                // (a hunter on the quay pushes in the queue - a shove, no toy - but not at one already on its run-up to a boat)
                if (o.Stage == GardenStage.Quay && o.waitKey != null && !revenge
                    && !(P.Social == "hunter" && Stage == GardenStage.Quay && (o.hop == null || !o.hop.Committed))) continue;
                // (who just knocked it down it knows without seeing: it looks round for that one)
                float reach = revenge && revengeFar ? 20f : 11f;
                if (T - r.Seen > 2.5 && !(revenge && d < (revengeFar ? 20f : 8f))) continue;
                if (d > reach || Mathf.Abs(o.Local.y - pL.y) > 1.4f
                    || (H.Gang ? !MayAttack(o, revenge ? "revenge" : "hunt") : HuntersOn(o) >= (HurtOfTeam(o) >= 2 ? 3 : 2))) continue;
                float w = P.Revenge * r.Grudge * (r.Nemesis ? 1.5f : 1f) * .6f;
                if (o == feudOn) w += P.Feud * 1.2f;
                float prey = (o.Pawn.State != PawnState.Active ? .3f : 0f) + Mathf.Min(o.Fails, 4) * .05f;
                if (d < 7f && NearWater(o)) prey += Stage == GardenStage.Quay ? .2f : .45f;   // (all of the quay is by the water)
                if (T - o.progressedAt > 10.0 && o.waitKey == null) prey = 0f;   // (one stuck where it is is nobody's prey; one queued is)
                w += prey;
                if (o == leader && o.bestStage >= bestStage && clock >= leaderFrom) w += .4f * (P.Feud + .3f);
                w += boredom * .3f;
                w *= Mathf.Max(0f, 1f - d / 13f) * (.8f + hot);
                w -= P.RaceCost;
                // (a hunter after its chosen victim gives a new attacker less: JY kept his victim twice)
                if (revenge) w += P.Social == "hunter" && feudOn != null && feudOn != o ? 1f : 3f;
                // (the others go after people far less than the hunter does, unless paying back)
                // (x0.6 left answerers at 6 % of their time, jokers 10 %, racers 0 %: 10-20, 15-25, 3-8 % wanted)
                if (!revenge && P.Social != "hunter") w *= .8f;
                if (w > .02f) options.Add((Act.Hunt, o, revenge ? "revenge" : o == feudOn ? "feud" : prey > .4f ? "prey"
                    : o == leader && clock >= leaderFrom ? "leader" : "chance", w));
            }
            // (a hunter may camp once a section, the rest once a match)
            if (free && !capped && !idle && !Paying && P.Camp > .1f && (camps == 0 || (P.Social == "hunter" && campStage != bestStage)) && CampSpot(out _, out _))
                options.Add((Act.Camp, null, "camp", P.Camp * .4f));
            if (options.Count == 0) return;
            // A weighted draw, not always the top one; and often nothing this time.
            float total = 0f;
            foreach (var op in options) total += op.w;
            // (a hunter more often: at x0.5 hunters spent 17.5 % of their garden time on people, 4 of 8 matches in 20-30 %,
            // s2_a_v4)
            // (x0.85: payback-first took hunters' own hunts from 67 to 48 at x0.7, 3 of 8 matches in range, s2_a_v4b)
            if (rng.NextDouble() > Mathf.Clamp01(total * (P.Social == "hunter" ? .85f : .5f))) return;
            double pick = rng.NextDouble() * total;
            foreach (var op in options)
            {
                pick -= op.w;
                if (pick > 0) continue;
                if (op.act == Act.Camp) StartCamp();
                else StartHunt(op.who, op.why);
                break;
            }
        }

        // (nor one on the west landing's last 3 m before the drums, their start: a knock there costs the drum, and s2_a_v2
        // had 79 knock-downs on the landing against s1_b's 38; to start something, its last 3.8 m - with one line for both,
        // two bots by drum 1 started and dropped six hunts on each other in 5 s, s2_a_v3 4002)
        bool Reachable(SmartBot o, bool start = false) =>
            o.Pawn != null && !o.Pawn.Floating && o.Stage != GardenStage.None && o.Stage != GardenStage.Drums && o.Stage != GardenStage.Boats
            && o.Stage != GardenStage.Lock && o.Stage != GardenStage.Dyke && o.Stage != GardenStage.Exit && o.Riding == null
            && !(o.Stage == GardenStage.WestLanding && o.Local.x > (start ? -29.0f : -28.2f)) && T - o.respawnedAt > 1.0;

        void Begin(Act a, SmartBot x, string why)
        {
            // (an activity that starts over an open one - a hunt that grabs or tackles into a toy - ends that one in the log)
            if (act != Act.None)
                world.Line("soc_end")?.S("bot", Name).S("act", act.ToString()).S("on", target?.Name).S("why", "then_" + a.ToString().ToLowerInvariant())
                     .F("s", (float)(T - actSince), "0.#").End();
            // (a new chase unless it goes on with the same one: still at it, or back within 4 s, and not over)
            if (P.Social == "hunter" && x != null && (a == Act.Hunt || a == Act.Toy || a == Act.Drag)
                && !(x == chaseOn && T <= chaseEnd && ((act != Act.None && target == x) || T - chaseLast <= 4.0)))
            {
                chaseOn = x;
                chaseEnd = T + 9.0 + 12.0 * rng.NextDouble();
            }
            act = a;
            target = x;
            actWhy = why;
            actSince = T;
            decided = false;
            lunging = false;
            turnSince = -1;
            emoteSent = emoteCounted = false;
            EndWait();
            world.Line("soc_start")?.S("bot", Name).S("act", a.ToString()).S("on", x?.Name).S("why", why).S("social", P.Social)
                 .F("heat", heat, "0.##").F("budget", budget, "0.#").S("stage", Stage.ToString()).End();
        }

        void EndAct(string why)
        {
            if (act == Act.None) return;
            world.Line("soc_end")?.S("bot", Name).S("act", act.ToString()).S("on", target?.Name).S("why", why)
                 .F("s", (float)(T - actSince), "0.#").End();
            if (target != null && target == chaseOn) chaseLast = T;
            if (target != null && actWhy != "rescue" && (why == "chase_over" || why == "duel_over" || why == "give_up"))
            {
                // (it walks off, and so does the other: neither goes for the other for 8-20 s unless that one grabs or
                // tackles it again after, and a payback wanted from before is dropped - B5 and W5 went on for 69 s, s2_a_v2
                // seed 3001)
                // (a pair that has fought walks off for longer each time: 8-20 s, then 40-60 s, then the rest of the garden -
                // the 8-20 s walk-off reset the duel cap, and B5/W5 fought six times in 2001, 19 contacts, s2_a_v5b)
                var mine = RelOf(target);
                var theirs = target.RelOf(this);
                bool fought = mine.Contacts.Count + theirs.Contacts.Count > 0;
                if (fought && T - System.Math.Max(mine.LeftSet, theirs.LeftSet) > 3.0)
                    mine.WalkOffs = theirs.WalkOffs = System.Math.Max(mine.WalkOffs, theirs.WalkOffs) + 1;
                int walks = System.Math.Max(mine.WalkOffs, theirs.WalkOffs);
                double until = walks >= 3 ? T + 9999.0 : walks == 2 ? T + 40.0 + 20.0 * rng.NextDouble() : T + 8.0 + 12.0 * rng.NextDouble();
                world.Line("soc_walkoff")?.S("bot", Name).S("on", target.Name).I("n", walks).F("s", (float)(until - T), "0.#").End();
                mine.LeftUntil = System.Math.Max(mine.LeftUntil, until);
                mine.LeftSet = T;
                theirs.LeftUntil = System.Math.Max(theirs.LeftUntil, until);
                theirs.LeftSet = T;
                if (revengeOn == target) { revengeOn = null; revengeWanted = false; }
                if (target.revengeOn == this) { target.revengeOn = null; target.revengeWanted = false; }
            }
            // (out of reach - at the drums' start, say - it leaves that one be for 4 s; a payback may still come)
            if (target != null && why == "out_of_reach")
            {
                var left = RelOf(target);
                left.LeftUntil = System.Math.Max(left.LeftUntil, T + 4.0);
            }
            var was = act;
            act = Act.None;
            target = null;
            lunging = false;
            actEndAt = T;
            socialRest = T + (was == Act.Emote ? 1.0 : 2.0 + rng.NextDouble() * (P.Social == "hunter" ? 3.0 : 6.0));
            if (gang != null) GangAfterAct(why, was);
        }

        // ---- 1. hunt: chase with a lead, sprint when far, a dive at 2-3 m or a grab at arm's length

        void StartHunt(SmartBot x, string why)
        {
            if (x == null || x.Pawn == null) return;
            if (Flat(x.Local - pL).magnitude > 1.5f && !ClearPath(x.Local)) return;
            if (!MayAttack(x, why)) return;
            Begin(Act.Hunt, x, why);
            closeSince = -1;
            // (a third of people's contacts were grabs, mostly by the water; the rest pushes and dives; a rescue goes in with a
            // shove - hands on the captor do not free the teammate, and s2_a_v3's rescue hunts fed its canal grab storms)
            huntGrab = why != "rescue" && rng.NextDouble() < P.GrabLove * (NearWater(x) ? 1f : .75f);   // (x0.5 left 4 of 8 s2_a_v2 matches under 8 grabs)
            // (a payback chases 8 s at the least: an answerer's 5 s gave up on 5 of its paybacks, s2_a_v4)
            actUntil = T + (why == "rescue" ? 5.0 : why == "camp" ? 6.0
                : why == "revenge" ? Mathf.Max(P.ChaseGiveUp, 8f) : P.ChaseGiveUp);
            SocHunts++;
            if (why != "revenge" && why != "rescue" && why != "camp") stageStarts++;
            if (why == "rescue")
            {
                // (the teammate it is for: the nearest one that one is working over)
                rescueOf = null;
                float near = 99f;
                foreach (var m in world.Bots)
                {
                    if (m.Team != Team || m == this || m.Pawn == null || Tormentor(m) != x) continue;
                    // (one act a roll)
                    if (rescueRolls.TryGetValue(m, out var rr)) rescueRolls[m] = (rr.since, rr.at, true, false);
                    float dm = Flat(m.Local - pL).magnitude;
                    if (dm < near) { near = dm; rescueOf = m; }
                }
                rescueAt = T;
                SocRescues++;
                world.Line("soc_rescue")?.S("bot", Name).S("captor", x.Name).S("mate", rescueOf?.Name)
                     .S("kind", rescueOf != null && rescueOf.Pawn.BeingHeld ? "hold" : "harass").End();
            }
            // (flag gang: a rescue or a payback that makes a second attacker opens a gang, or joins the team's)
            if (H.Gang && (why == "rescue" || why == "revenge")) GangExempt(x, why == "rescue" ? "rescue" : "payback");
        }

        void CheckHunt()
        {
            if (actWhy == "gang") { if (gang == null) EndAct("gang_gone"); return; }   // (GangTick ends it)
            var x = target;
            string why = null;
            if (x == null || x.Pawn == null) why = "gone";
            else if (T > actUntil) why = "give_up";
            else if (x == chaseOn && T > chaseEnd && actWhy != "rescue") why = "chase_over";
            else if (budget <= 0f && actWhy != "rescue" && actWhy != "revenge") why = "budget";   // (as its start)
            else if (x.Pawn.Floating || x.respawnedAt > actSince) why = "water";
            else if (!Reachable(x)) why = "out_of_reach";
            else if (actWhy != "rescue" && DuelSpent(x, actWhy == "revenge" ? PaySlack : 0)) why = "duel_over";   // (a payback: as its roll)
            else
            {
                float d = Flat(x.Local - pL).magnitude;
                if (d > (actWhy == "revenge" && revengeFar ? 22f : 12f)) why = "far";
                else if (Mathf.Abs(x.Local.y - pL.y) > 1.6f) why = "height";
                else if (d > 1.5f && !ClearPath(x.Local)) why = "water_between";
                else if (actWhy == "rescue" && (rescueOf == null || Tormentor(rescueOf) != x)) why = "rescued";
            }
            if (why != null) EndAct(why);
        }

        bool Hunt(out PawnInput input)
        {
            input = default;
            var x = target;
            if (x == null || x.Pawn == null) { EndAct("gone"); return false; }
            if (actWhy == "gang" && gang != null) return GangStep(out input);
            var xp = x.Pawn;
            var rel = Flat(x.Local - pL);
            float d = rel.magnitude;
            var dir = d > .01f ? rel / d : Flat(g.LDir(Pawn.Facing)).normalized;
            bool down = xp.State != PawnState.Active;
            string label = actWhy == "revenge" ? "복수하러 가기" : actWhy == "rescue" ? "동료 구하기" : "쫓아가기";

            // The headbutt only with water behind it (the one basic skill that can dunk): turn so it sits on a front
            // diagonal (25-65 degrees off the facing), then the key.
            // (one press, then a second for the skill to take - a refused press was pressed again every frame, 9 logged casts
            // in 0.3 s; and not on one standing at an obstacle - a drum's edge, a queue - unless it is paying it back; a
            // rescue presses it on the captor wherever it stands: the knock-down frees the teammate)
            if (!down && d > .7f && d < 2.4f && T - buttPressAt > 1.0 && (x.waitKey == null || actWhy == "revenge")
                && SkillReady(1, PawnRushSkillIds.DiagHit) && (WaterBehind(x, dir) || actWhy == "rescue") && MayAttack(x, actWhy)
                && ButtTakes(x))
            {
                float side = Vector3.SignedAngle(Flat(g.LDir(Pawn.Facing)), dir, Vector3.up);
                float s = side >= 0f ? 1f : -1f;
                FaceTo(Quaternion.AngleAxis(-s * 45f, Vector3.up) * dir, 540f);
                float a = Mathf.Abs(side);
                Intent = "스킬: 박치기";
                if (a >= 28f && a <= 62f)
                {
                    input.ability = true;
                    Press("headbutt", x);
                }
                closeSince = -1;
                return true;
            }
            // The dash: the last metres to a runner that gets away.
            var xv = Flat(x.LocalVel);
            bool fleeing = xv.magnitude > 1.6f && Vector3.Dot(xv.normalized, dir) > .5f;
            if (!down && fleeing && d > 3f && d < 5f && T - dashPressAt > 1.0 && SkillReady(0, PawnRushSkillIds.StepsDiag)
                && Solid(pL + dir * 1.5f, feetY) && Solid(pL + dir * 3f, feetY) && Solid(pL + dir * 3.6f, feetY))
            {
                var w = g.WDir(dir);
                w.y = 0f;
                input.move = w.normalized;
                input.skill = true;
                Intent = "스킬: 돌진";
                dashPressAt = T;
                Press("dash", x);
                closeSince = -1;
                return true;
            }
            // The dive at 2-3 m, running; or a shove from close by once it has stood at arm's length of its standing victim a
            // moment (inside 1.8 m a chaser that caught up had no move left and followed its victim until its give-up time:
            // 74 give-ups, 435 s, in s2_a_v1).
            if (d < 1.8f && !down)
            {
                if (closeSince < 0)
                {
                    // (a person's moment first, 0.4-1.2 s an approach - a fixed 0.4 s ended every catch-up the same way -
                    // and now and then the hands instead of the shove)
                    closeSince = T;
                    // (a rescue shoves at once, 0.1-0.3 s: the hold is over in a second or two)
                    closeDelay = actWhy == "rescue" ? .1 + .2 * rng.NextDouble() : .4 + .8 * rng.NextDouble();
                    closeGrab = actWhy != "rescue" && rng.NextDouble() < P.GrabLove * .5f;
                }
            }
            else closeSince = -1;
            // (the hunter and the joker, a payback or a rescue: every kind shoved from close by in s2_a_v2, 193 close dives
            // against 16 before; and, as the headbutt, not at one waiting at an obstacle unless paying it back - 18 dives hit
            // bots waiting at a drum, a geyser or the boats)
            bool waitOk = x.waitKey == null || actWhy == "revenge" || actWhy == "rescue";
            // (-botGait hunt_close: from .4 m - the follow stops at .45 m, so at .6 the two stood face to face 9-11 s)
            float closeMin = world.Gait != null && world.Gait["hunt_close"] > 0f ? .4f : .6f;
            bool closeIn = d >= closeMin && d < 1.8f && closeSince >= 0 && T - closeSince > closeDelay && waitOk
                && (P.Social == "hunter" || P.Social == "joker" || actWhy == "revenge" || actWhy == "rescue");
            if (closeIn && closeGrab) huntGrab = true;
            bool closeShove = closeIn && !closeGrab;
            if (!huntGrab && !down && !GaitDrumNoDive() && ((d >= 1.8f && d <= 3.1f && Flat(vL).magnitude > 2.3f && waitOk) || closeShove) && Pawn.Grounded && T >= diveCooldown
                && (diveTokens >= 1f || actWhy == "rescue") && Pawn.Stamina > .1f && !Pawn.Exhausted && MayAttack(x, actWhy)
                && (actWhy == "rescue" || world.Claim(this, x, T, T + 1.5)))
            {
                var aim = Flat(x.Local + x.LocalVel * (d / 6f) - pL);
                var ad = aim.sqrMagnitude > .01f ? aim.normalized : dir;
                // In heat a hunter skips its own slide's check now and then (JY's overshoot falls).
                bool reckless = heat > .8f && P.Social == "hunter" && rng.NextDouble() < .25;
                if ((reckless || SlideOk(ad)) && EdgeOk(ad) && DiveOk(ad, x) && KeysFacing(ad))
                {
                    input = SocialDive(x, ad, actWhy);
                    return true;
                }
            }
            // A downed one by the water is taken there (it cannot struggle); else it stands over it.
            bool wantGrab = huntGrab || (down && NearWater(x));
            var lead = Vector3.ClampMagnitude(xv * .35f, 1.5f);
            var c = new Cmd { Goal = x.Local + (d > 1.5f && !down ? lead : Vector3.zero), Speed = RunSpeed, Stop = wantGrab ? .1f : .45f, Intent = label };
            if (d > 3f && Pawn.Stamina > P.SprintReserve + .1f) { c.Speed = SprintSpeed; c.Sprint = true; }
            if (down && !wantGrab) { c.Goal = x.Local - dir * 1.2f; c.Stop = .3f; c.Speed = RunSpeed; c.Sprint = false; c.Intent = "놀리기"; }
            if (d >= 3f) KeysKind(ref c, Stage);   // (flag keys)
            input = d < 1.6f ? HandsFacing(c, dir, 360f) : Hands(c);
            if (wantGrab && d < .95f && T >= letGoUntil && !xp.GrabImmune && !Pawn.Grabbing) input.grab = true;
            return true;
        }

        PawnInput SocialDive(SmartBot x, Vector3 dir, string why)
        {
            var input = default(PawnInput);
            var w = g.WDir(dir);
            w.y = 0f;
            input.move = w.normalized;
            // (-botGait section 11: the gate, the pile and the queue at READY before anything is booked - only the step)
            if (GaitAimedNo(x, dir, 3.4f)) return input;
            x.gaitDivedOnT = T;
            input.sprint = true;
            input.shove = true;
            ownDive = true;
            tapUp = rng.NextDouble() < Mathf.Max(P.GetUpEarly, .5f);
            divedAt = T;
            diveAt = x;
            diveCooldown = T + 1.4 + rng.NextDouble() * 1.2;
            divesAt[x] = divesAt.TryGetValue(x, out var had) && T - had.since < 30.0 ? (had.n + 1, had.since) : (1, T);
            Dives++;
            diveTokens = Mathf.Max(0f, diveTokens - 1f);   // (a rescue dives without a token)
            Intent = why == "rescue" ? "동료 구하기" : why == "revenge" ? "복수하러 가기" : "쫓아가서 밀치기";
            world.Line("bot_dive")?.S("bot", Name).S("victim", x.Name).S("stage", Stage.ToString()).F("value", 0f).B("water", WaterBehind(x, dir))
                 .F("d", Flat(x.Local - pL).magnitude, "0.##").S("why", why).B("busy", x.Maneuvering()).End();
            return input;
        }

        // ---- 2. drag: haul the held one to the nearest lip, turn the water ahead, the lunge (a throw lets go)

        void StartDrag(SmartBot x)
        {
            Begin(Act.Drag, x, "grabbed");
            // People held 1-5 s (median ~2.5 s; 4.1: the hunter 1.5-5 s, an answerer or a joker 1-3 s, a returner ~2 s, a
            // racer ~1 s) and hauled toward the water only from close by, in 1-2.7 s: a haul only with a lip within 3 m, its
            // throw no sooner than 1-2.5 s after the grab; else hold for its kind's time, then throw it or let it go. (A haul
            // used to throw at the lip at once, median 0.6 s, and no hold lived to the 2 s a teammate's rescue waits for.)
            holdThrow = rng.NextDouble() < .6;
            SocGrabs++;
            Contact(x, "grab");
            FindLip();
            hauling = hasLip && lipDist < 3f;
            float lo = P.Social == "hunter" || P.Social == "returner" ? 1.5f : P.Social == "answerer" || P.Social == "joker" ? 1f : .8f;
            float hi = P.Social == "hunter" ? 4.5f : P.Social == "returner" ? 2.5f : P.Social == "answerer" || P.Social == "joker" ? 3f : 1.3f;
            holdUntil = T + (hauling ? 1.0 + 1.5 * rng.NextDouble() : lo + (hi - lo) * rng.NextDouble());
            actUntil = holdUntil + 1.5;
            // (flag gang: a called gang's holder holds 1.5-3.5 s, and its grab is a turn)
            if (gang != null && gang.Victim == x && gang.Called)
            {
                holdUntil = T + 1.5 + 2.0 * mrng.NextDouble();
                actUntil = holdUntil + 1.5;
                GangTurn("grab");
            }
            if (hauling)
            {
                SocDrags++;
                world.Line("soc_drag")?.S("bot", Name).S("victim", x.Name).F("lip_d", lipDist, "0.##").S("stage", Stage.ToString()).End();
            }
            world.Line("soc_grab")?.S("bot", Name).S("victim", x.Name).B("down", x.Pawn != null && x.Pawn.State != PawnState.Active)
                 .B("busy", x.Maneuvering()).End();
        }

        bool Drag(out PawnInput input)
        {
            input = default;
            var x = target;
            if (x == null || x.Pawn == null) { EndAct("gone"); return false; }
            input.grab = true;
            var rel = Flat(x.Local - pL);
            var toX = rel.sqrMagnitude > 1e-4f ? rel.normalized : Flat(g.LDir(Pawn.Facing)).normalized;
            if (x.Pawn.EscapeProgress > .7f || T > actUntil)
            {
                // Let go before it breaks free (the captor reels back), or when it takes too long.
                input.grab = false;
                x.TouchedNow(this, "release");
                EndAct(x.Pawn.EscapeProgress > .7f ? "escaping" : "time");
                return true;
            }
            if (T - lipAt > .25) FindLip();
            if (!hauling || !hasLip || lipDist > 3.5f)
            {
                // No water close: hold it a moment, then throw it or let it go.
                FaceTo(toX, 360f);
                Intent = "잡고 있기";
                if (T > holdUntil)
                {
                    if (holdThrow) Throw(x, toX, out input);
                    else
                    {
                        input.grab = false;
                        x.TouchedNow(this, "release");
                        EndAct("let_go");
                    }
                }
                return true;
            }
            if (lipDist > .85f && !lunging)
            {
                // Haul toward the lip, facing the held one. No edge guard here (it would stop every step toward the
                // water): it stops by its own distance to the lip.
                var w = g.WDir(lipDir);
                w.y = 0f;
                input.move = w.normalized * .75f;
                FaceTo(toX, 360f);
                Intent = "잡아서 끌고 가기";
                return true;
            }
            // At the lip: turn the water ahead (the held one swings round in front), then the lunge.
            if (!lunging) { lunging = true; turnSince = T; }
            FaceTo(lipDir, 360f);
            Intent = T >= holdUntil ? "물에 던지기" : "물가에서 붙잡고 있기";
            float off = Vector3.Angle(Flat(g.LDir(Pawn.Facing)), lipDir);
            // (the lunge only once it has held it a person's while)
            if ((off < 35f || T - turnSince > .7) && T >= holdUntil) Throw(x, lipDir, out input);
            return true;
        }

        // The left click while holding: a 0.6 m lunge along the facing, then both hands let go (RagdollPawn.cs:1625-1640).
        void Throw(SmartBot x, Vector3 dir, out PawnInput input)
        {
            input = default;
            input.grab = true;
            input.shove = true;
            throwDir = dir;
            throwUntil = T + .35;
            SocThrows++;
            x.TouchedNow(this, hasLip && lipDist < 1.2f ? "throw" : "release");
            world.Line("soc_throw")?.S("bot", Name).S("victim", x.Name).B("lip", hasLip).F("lip_d", hasLip ? lipDist : -1f, "0.##").End();
            EndAct("thrown");
            letGoUntil = T + .6;
            if (hasLip) wantEmoteFace = dir;
        }

        // The nearest edge of the water: eight ways, the first probe with no floor.
        void FindLip()
        {
            lipAt = T;
            hasLip = false;
            float best = 99f;
            // (the plaza's kerb keeps everyone out of its moat; its only open edges are the corners by the canal opening, a
            // pocket the route did not walk out of: two bots hauled there stood 114 s, s2_a_v2 seed 2001; the canal and the
            // ramp are railed: see Railed)
            if (Railed(Stage)) { lipDist = best; return; }
            for (int k = 0; k < 8; k++)
            {
                var dir = Quaternion.AngleAxis(k * 45f, Vector3.up) * Vector3.forward;
                for (float s = .6f; s <= 3.61f && s < best; s += .3f)
                {
                    if (Solid(pL + dir * s, feetY)) continue;
                    float lip = s - .15f;
                    if (lip < best) { best = lip; lipDir = dir; hasLip = true; }
                    break;
                }
            }
            lipDist = best;
        }

        // ---- 3. toy: stand over the downed one, let it get up, go again (three at most) or walk off

        void StartToy(SmartBot x)
        {
            // (a re-tackle in the same toy keeps its end: the whole chain is 9-12 s, 6-8 s for the others)
            bool again = act == Act.Toy && target == x;
            double until = actUntil;
            Begin(Act.Toy, x, "toy");
            // (a teammate of the one toyed with may come to help it: 4.3 #1's rescues came 4-25 s into the trouble)
            if (x.harassedBy != this || T - x.harassedSince > 12.0) { x.harassedBy = this; x.harassedSince = T; }
            actUntil = again ? until : T + (P.Social == "hunter" ? 9.0 + 3.0 * rng.NextDouble() : 6.0 + 2.0 * rng.NextDouble());
            reTackle = false;
            SocToys++;
            world.Line("soc_toy")?.S("bot", Name).S("victim", x.Name).I("chain", chain).End();
        }

        bool Toy(out PawnInput input)
        {
            input = default;
            var x = target;
            bool chaseOver = x != null && x == chaseOn && T > chaseEnd;
            if (x == null || x.Pawn == null || x.Pawn.Floating || x.respawnedAt > actSince || T > actUntil || !Reachable(x) || chaseOver)
            {
                EndAct(chaseOver ? "chase_over" : "toy_over");
                return false;
            }
            var rel = Flat(x.Local - pL);
            float d = rel.magnitude;
            var dir = d > .01f ? rel / d : Vector3.forward;
            if (x.Pawn.State != PawnState.Active)
            {
                // Over it, facing it, a step off; one by the water may be taken there.
                if (!decided)
                {
                    decided = true;
                    huntGrab = NearWater(x) && rng.NextDouble() < P.GrabLove;
                }
                Cmd c;
                if (huntGrab)
                {
                    c = new Cmd { Goal = x.Local, Speed = RunSpeed, Stop = .1f, Intent = "놀리기" };
                    input = HandsFacing(c, dir, 300f);
                    if (d < .95f && T >= letGoUntil && !Pawn.Grabbing && !x.Pawn.GrabImmune) input.grab = true;
                }
                else
                {
                    c = Hold(x.Local - dir * 1.25f, "놀리기");
                    c.Precise = false;
                    input = HandsFacing(c, dir, 300f);
                }
                return true;
            }
            // It is up: again, or walk off.
            if (!reTackle && T - actSince > .3)
            {
                reTackle = chain < ToyChain && rng.NextDouble() < .6;
                // (it lets it stand a moment first: 0.3-2 s, a joker 1-3 s)
                toyPauseUntil = T + (P.Social == "joker" ? 1.0 + 2.0 * rng.NextDouble() : .3 + 1.7 * rng.NextDouble());
                if (!reTackle) { EndAct("walk_off"); return false; }
            }
            if (T >= toyPauseUntil && d >= 1.3f && d <= 3.1f && Pawn.Grounded && T >= diveCooldown && diveTokens >= 1f && Pawn.Stamina > .1f
                && !Pawn.Exhausted && SlideOk(dir) && EdgeOk(dir) && MayAttack(x, "toy") && DiveOk(dir, x))
            {
                input = SocialDive(x, dir, "toy");
                return true;
            }
            var go = new Cmd { Goal = x.Local - dir * (d < 1.3f ? 2.2f : 0f), Speed = RunSpeed, Stop = .3f, Intent = "놀리기" };
            input = HandsFacing(go, dir, 300f);
            return true;
        }

        // ---- 4. camp: at a narrow spot when ahead, facing where people come from

        bool CampSpot(out Vector3 spot, out Vector3 face)
        {
            spot = face = Vector3.zero;
            int behind = 0;
            switch (Stage)
            {
                case GardenStage.EastLanding:
                    foreach (var o in world.Bots) if (o.Team != Team && o.Stage >= GardenStage.Plaza && o.Stage <= GardenStage.Drums) behind++;
                    float z = g.Drums.Length > 7 && g.Drums[7] != null ? g.Drums[7].Centre.z : pL.z;
                    // (off the last drum's landing spot at x 26.8: a returner camped on it 29 s and two bots waited 27 s on
                    // drum 8 for it to clear, s2_a_v3 3000)
                    spot = new Vector3(28.8f, pL.y, z + lane * .4f);
                    face = Vector3.left;
                    break;
                case GardenStage.Quay:
                    foreach (var o in world.Bots) if (o.Team != Team && (o.Stage == GardenStage.Lock || o.Stage == GardenStage.Dyke)) behind++;
                    spot = new Vector3(7.2f, pL.y, 30.5f);
                    face = Vector3.right;
                    break;
                case GardenStage.GateYard:
                    foreach (var o in world.Bots) if (o.Team != Team && (o.Stage == GardenStage.Quay || o.Stage == GardenStage.Boats)) behind++;
                    spot = new Vector3(Mathf.Clamp(pL.x, -6f, 6f), pL.y, GardenModel.YardZ + 1.4f);
                    face = Vector3.back;
                    break;
                default:
                    return false;
            }
            return behind >= 2 && Solid(spot, feetY) && ClearPath(spot);
        }

        void StartCamp()
        {
            if (!CampSpot(out campSpot, out campFace)) return;
            Begin(Act.Camp, null, "camp");
            // (a hunter 3-15 s, a returner 6-15 s - 10-30 s held the drum queue - an answerer or a joker 2-8 s)
            actUntil = T + (P.Social == "hunter" ? 3.0 + 12.0 * rng.NextDouble() : P.Social == "returner" ? 6.0 + 9.0 * rng.NextDouble()
                : 2.0 + 6.0 * rng.NextDouble());
            campStage = bestStage;
            camps++;
            SocCamps++;
            stageStarts++;
            world.Line("soc_camp")?.S("bot", Name).S("stage", Stage.ToString()).V("spot", campSpot).F("for_s", (float)(actUntil - T), "0").End();
        }

        bool Camp(out PawnInput input)
        {
            input = default;
            if (T > actUntil || budget <= 0f) { EndAct("camp_over"); return false; }
            // (on the east landing, a bot that has waited 5 s on the last drum for the landing to clear ends it)
            if (Stage == GardenStage.EastLanding && DrumExitWaits()) { EndAct("in_the_way"); return false; }
            var hold = Hold(campSpot, "길목 지키기");
            input = Flat(campSpot - pL).magnitude < .7f ? HandsFacing(hold, campFace, 200f) : Hands(hold);
            return true;
        }

        bool DrumExitWaits()
        {
            foreach (var o in world.Bots) if (o != this && o.waitKey == "drum:east" && o.Waited >= 5f) return true;
            return false;
        }

        // Whoever comes within 3 m of the spot: go for it.
        void CampLook()
        {
            if (T > actUntil) { EndAct("camp_over"); return; }
            foreach (var o in world.Bots)
            {
                if (o.Team == Team || o.Pawn == null || o.Pawn.State != PawnState.Active || !Reachable(o, true)) continue;
                if (T - RelOf(o).Seen > 1.0 || (H.Gang ? !MayAttack(o, "camp") : HuntersOn(o) >= 2) || T < RelOf(o).LeftUntil || DuelSpent(o)) continue;
                if (Flat(o.Local - campSpot).magnitude < 3f && Mathf.Abs(o.Local.y - pL.y) < 1f)
                {
                    EndAct("camp_target");
                    socialRest = T;
                    StartHunt(o, "camp");
                    return;
                }
            }
        }

        // ---- 5. emotes: few (about two a match): a taunt after a dunk, dismay after a bad fall, rage at a nemesis

        void StartEmote()
        {
            emoteSlot = wantEmote;
            emoteFace = wantEmoteFace;
            wantEmote = 0;
            Begin(Act.Emote, null, "emote_" + emoteSlot);
            actUntil = T + 3.5;
        }

        bool EmoteStep(out PawnInput input)
        {
            input = default;
            Intent = emoteSlot == 2 ? "놀리기(감정표현)" : emoteSlot == 4 ? "실망(감정표현)" : emoteSlot == 5 ? "화남(감정표현)" : "춤(감정표현)";
            if (emoteFace.sqrMagnitude > .01f) FaceTo(emoteFace, 300f);
            if (!emoteCounted && emoteSent && Pawn.EmotesPlayed > emotesBefore)
            {
                emoteCounted = true;
                SocEmotes++;
                world.EmotesLeft--;
                world.Line("soc_emote")?.S("bot", Name).I("slot", emoteSlot).S("social", P.Social).End();
            }
            if (!emoteSent || (!emoteCounted && T - emoteAt > .15 && T - actSince < 1.2))
            {
                // Standing still a moment first (an emote needs no key and no move that frame).
                if (T - actSince < .25 || !Pawn.Grounded) return true;
                if (world.EmotesLeft <= 0) { EndAct("no_budget"); return true; }
                emotesBefore = Pawn.EmotesPlayed;
                input.emote = (byte)emoteSlot;
                emoteSent = true;
                emoteAt = T;
                return true;
            }
            if (T > actUntil || (!emoteCounted && T - actSince > 1.2)) EndAct(emoteCounted ? "emote_done" : "emote_failed");
            return true;
        }

        // ---- 6. play: dive-hops on flat ground, looking around while it waits

        bool DiveHop(out PawnInput input)
        {
            input = default;
            // (flag hops: hunters, jokers, returners, answerers and racers hop in chains - SmartBot.Motor.cs, 2b-10)
            bool chain = H.Hops && ChainKind > 0;
            if (chain)
            {
                // (every frame a chain's dive does not go is counted by its cause: HopNote, smart_summary's hop_no)
                if (!ChainDue(out var due)) { HopNote(due); return false; }
                if (!HopGround()) { HopNote(HopNo.Ground); return false; }
            }
            else
            {
                if (nextHop < 0) { nextHop = T + HopGap(); return false; }
                if (T < nextHop || !HopGround()) return false;
            }
            var v = Flat(vL);
            if (v.magnitude < 2.3f || !Pawn.Grounded || T < diveCooldown || Pawn.Exhausted || Pawn.Grabbing)
            {
                if (chain) HopNote(T < diveCooldown ? HopNo.Rhythm : HopNo.Slow);
                return false;
            }
            // (hunters and jokers hop on an empty bar too)
            if (Pawn.Stamina < .35f && P.Social != "hunter" && P.Social != "joker" && (chain ? mrng : rng).NextDouble() > .15)
            {
                if (chain) { ChainHold(HopNo.Breath, .5); HopNote(HopNo.Breath); } else nextHop = T + .5;
                return false;
            }
            var dir = v.normalized;
            if (chain)
            {
                // (the same tests as below, one by one for the counters; and a chain's slide ends 2 m short of the next
                // spot it will stand and wait at - asked of every dive instead of "no chain starts within 10 m")
                var no = !SlideOk(dir) || !Solid(pL + dir * 3.4f, feetY) ? HopNo.Edge
                    : OpponentNear(1.2f) || !DiveLaneClear(dir, 3.4f, null) ? HopNo.Lane
                    : !HopSlide(dir) ? HopNo.Hazard
                    : HoldWithin(5.4f) ? HopNo.Hold
                    : !KeysFacing(dir) ? HopNo.Facing : HopNo.Count;
                if (no != HopNo.Count) { ChainHold(no, .4); HopNote(no); return false; }
            }
            else if (!SlideOk(dir) || !Solid(pL + dir * 3.4f, feetY) || OpponentNear(1.2f) || ((H.Lane || H.Hops) && !DiveLaneClear(dir, 3.4f, null))
                || (H.Hops && !HopSlide(dir)) || !KeysFacing(dir))
            {
                nextHop = T + .4;
                return false;
            }
            // (-botGait section 11 gate_pre: the gate before anything is booked)
            if (world.Gait != null && world.Gait["gate_pre"] > 0f && !GaitGateSafe(dir, 3.4f))
            {
                if (chain) ChainHold(HopNo.Hazard, .4); else nextHop = T + .4;
                return false;
            }
            var w = g.WDir(dir);
            w.y = 0f;
            input.move = w.normalized;
            input.sprint = true;
            input.shove = true;
            ownDive = true;
            tapUp = true;
            divedAt = T;
            diveAt = null;
            diveCooldown = T + 1.2;
            SocHops++;
            if (chain)
            {
                int n = ChainDived();
                Intent = "다이빙으로 연달아 뛰기";
                world.Line("soc_divehop")?.S("bot", Name).S("stage", Stage.ToString()).F("stamina", Pawn.Stamina, "0.##").S("why", "chain").I("left", n).End();
                return true;
            }
            nextHop = T + HopGap();
            Intent = "다이빙으로 뛰어다니기";
            world.Line("soc_divehop")?.S("bot", Name).S("stage", Stage.ToString()).F("stamina", Pawn.Stamina, "0.##").End();
            return true;
        }

        double HopGap() => (2.0 + 2.0 * rng.NextDouble()) / Mathf.Max(.08f, P.Play);

        bool HopGround()
        {
            if ((hop != null && hop.Committed) || drumPhase >= 2 || gateGoing >= 0 || robotGoing >= 0 || Riding != null) return false;
            switch (Stage)
            {
                case GardenStage.Plaza:
                    foreach (var bar in g.Bars) if (Flat(pL - bar.Pivot).magnitude < bar.Reach + 3.5f) return false;
                    return true;
                case GardenStage.Quay: return pL.z < GardenModel.QuayEdgeZ - 3f && waitKey == null;
                case GardenStage.GateYard: return pL.z > GardenModel.YardZ + 1.5f;
                // (flag hops: the canal walk, the ramp and the drums' two landings too; never the drums, the lock, the dyke
                // or the boats. What depends on the slide's line is in HopSlide.)
                case GardenStage.Canal: return H.Hops && !Locked() && waitKey == null && Intent != "분수 피하기";
                case GardenStage.Ramp: return H.Hops && !Locked() && waitKey == null;
                case GardenStage.WestLanding:
                case GardenStage.EastLanding: return H.Hops && !Locked() && waitKey == null && !WaterWithin(3f);
                default: return false;
            }
        }

        // Skills at people's rates (persona_calibration.md 4.1; no caps): the diagonal headbutt when an opponent stands on
        // a front diagonal and it is ready (one roll a chance, pressed 0-1 s later), and a dash now and then on open
        // floor to travel when nobody is near.
        PawnInput Skills(PawnInput input)
        {
            if (Pawn == null || g == null || input.shove || input.grab || input.jump || input.skill || input.ability) return input;
            if (Pawn.BeingHeld || Riding != null || (hop != null && hop.Committed) || drumPhase >= 2 || gateGoing >= 0 || robotGoing >= 0)
                return input;
            // The headbutt only where social play is (not on the drums, the lock, the dyke, the boats or the exit: a knock-down
            // there costs a drum, a gate or a boat), not from a drum's ready spot or the boat queue, never at one out of
            // reach, and mostly in an exchange: people pressed it on the one they were after, the one that had just hit them
            // or the one coming for them, and a crowd of bots passes far more people than the 2 v 2 lobby did (s2_a_v1: 397
            // headbutts, 57 % on passers-by, 69 on the drums / lock / dyke / exit, 55 from the boat queue, 5-9 in a match's
            // first 6 s; half of all knock-downs). A passer-by gets a fifth of the chance; nothing unprovoked before 4-12 s
            // into the match or inside the gap after the last one; one waiting at an obstacle is left alone unless it is in
            // the exchange (and by the water even then), and a waiting bot presses only in one. An answer to an unanswered
            // knock-down (10 s) skips the gap and the start and gets its own roll; a duel that has had its exchanges is none.
            if (diagFrom < 0) diagFrom = T + 4.0 + 8.0 * rng.NextDouble();
            bool queued = waitKey != null, free = T >= diagNextAt && T >= diagFrom;
            SmartBot onDiag = null;
            int rank = -1;   // 2 an answer, 1 an exchange, 0 a passer-by
            if (Allowed(false) && drumPhase == 0 && !(queued && Stage == GardenStage.Quay))
            {
                var face = Flat(g.LDir(Pawn.Facing)).normalized;
                foreach (var o in world.Bots)
                {
                    if (o.Team == Team || o.Pawn == null || o.Pawn.State != PawnState.Active || o.Pawn.Floating || !Reachable(o, true)) continue;
                    var rel = Flat(o.Local - pL);
                    float d = rel.magnitude;
                    if (d < .6f || d > 2.4f || Mathf.Abs(o.Local.y - pL.y) > 1f) continue;
                    float a = Vector3.Angle(face, rel);
                    if (a < 28f || a > 62f) continue;
                    if (!ButtTakes(o)) continue;
                    var ro = RelOf(o);
                    // (an answer leaves out the knock-down it answers, as the payback roll does)
                    bool answer = !ro.Answered && T - ro.HurtAt <= 10.0;
                    bool spent = DuelSpent(o, answer ? PaySlack : 0) || LeftAlone(o);
                    int k = !spent && answer ? 2
                        : !spent && ((act != Act.None && target == o) || T - ro.HurtAt <= 10.0 || (o.target == this && o.act != Act.None)) ? 1 : 0;
                    if (H.Gang && !MayAttack(o, k == 2 ? "revenge" : "butt")) continue;
                    if (k < 2 && !free) continue;
                    if (k == 0 && (queued || o.waitKey != null)) continue;
                    if (k == 1 && o.waitKey != null && (o.Stage == GardenStage.Quay || o.Stage == GardenStage.WestLanding)) continue;
                    if (k > rank) { onDiag = o; rank = k; }
                    if (rank == 2) break;
                }
            }
            if (onDiag == null)
            {
                if (T - diagSeenAt > 3.0 && T >= diagNextAt) diagRolled = false;
            }
            else
            {
                diagSeenAt = T;
                // (one roll a chance; an exchange that turns up after a roll for a passer-by gets its own roll, and so does
                // each knock-down to answer)
                double hurtAt = rank == 2 ? RelOf(onDiag).HurtAt : -1.0;
                if (!diagRolled || (rank >= 1 && !diagEngaged) || (rank == 2 && hurtAt != diagHurtAt))
                {
                    diagRolled = true;
                    diagEngaged = rank >= 1;
                    if (rank == 2) diagHurtAt = hurtAt;
                    diagGo = rng.NextDouble() < P.SkillPress * (rank >= 1 ? 1f : .2f);
                    diagAt = T + rng.NextDouble();
                }
                // (a roll for an exchange is not spent on a passer-by)
                if (diagGo && T >= diagAt && (rank >= 1 || !diagEngaged) && SkillReady(1, PawnRushSkillIds.DiagHit))
                {
                    diagGo = false;
                    // (an exchange may go again in 8-14 s, a passer-by not for 20-30 s: bots crowd far more than people did,
                    // so chances come much more often; the gap is spent when the game takes the press)
                    input.ability = true;
                    Press("headbutt", onDiag, diagEngaged ? 8.0 + 6.0 * rng.NextDouble() : 20.0 + 10.0 * rng.NextDouble());
                    return input;
                }
            }
            if (P.DashEvery <= 0f) return input;
            if (nextDash < 0) nextDash = T + P.DashEvery * (.3 + .7 * rng.NextDouble());
            if (T < nextDash || act != Act.None || waitKey != null || input.move.sqrMagnitude < .5f || !Pawn.Grounded || Pawn.Exhausted
                || !Allowed(false) || !SkillReady(0, PawnRushSkillIds.StepsDiag) || OpponentNear(4f) || GaitNoDash())
                return input;
            var dir = Flat(g.LDir(input.move));
            if (dir.sqrMagnitude < .01f) return input;
            dir.Normalize();
            if (!Solid(pL + dir * 1.5f, feetY) || !Solid(pL + dir * 3f, feetY) || !Solid(pL + dir * 3.8f, feetY) || !SlideOk(dir)) return input;
            nextDash = T + P.DashEvery * (.85 + .3 * rng.NextDouble());
            input.skill = true;
            Intent = "스킬: 돌진(이동)";
            Press("dash_travel", null);
            return input;
        }

        // Waiting with nothing to do: turns to look at someone near, or to a side or back, now and then. And a racer or a
        // timid one that sees a hunter coming for it runs (sprints on along its way) for a moment.
        PawnInput Look(PawnInput input)
        {
            if (T >= fleeUntil && T >= nextFleeLook && (P.Social == "bystander" || P.Social == "novice" || P.Social == "racer"))
            {
                nextFleeLook = T + .3;
                foreach (var o in world.Bots)
                {
                    if (o.Team == Team || o.act != Act.Hunt || o.target != this || Flat(o.Local - pL).magnitude > 4.5f || T - RelOf(o).Seen > 1.0) continue;
                    if (rng.NextDouble() < .5)
                    {
                        fleeUntil = T + 2.0 + rng.NextDouble();
                        world.Line("soc_flee")?.S("bot", Name).S("from", o.Name).End();
                    }
                    else nextFleeLook = T + 3.0;
                    break;
                }
            }
            if (T < fleeUntil && input.move.sqrMagnitude > .25f && Pawn.Stamina > .15f && !Pawn.Exhausted && waitKey == null) input.sprint = true;
            if (waitKey == null || Waited < 1.2f || (input.move.sqrMagnitude > .1f && !(H.Look && tapPhase != 0)) || input.jump || input.shove
                || !Pawn.Grounded)
            {
                lookUntil = -1;
                return input;
            }
            // (a wave or a taunt now and then while it waits: the match has one at most)
            if (waitKey != emoteWaitKey)
            {
                emoteWaitKey = waitKey;
                if (world.EmotesLeft > 0 && rng.NextDouble() < P.EmoteRate * 2f) Want(rng.NextDouble() < .5 ? 1 : 2, 8.0, Vector3.zero);
            }
            if (T >= lookUntil && T >= nextLook)
            {
                var lr = H.Look ? mrng : rng;   // (flag look: its own stream)
                SmartBot near = null;
                float best = 6f;
                foreach (var o in world.Bots)
                {
                    if (o == this || o.Pawn == null || T - RelOf(o).Seen > 1.0) continue;
                    float d = Flat(o.Local - pL).magnitude;
                    if (d < best) { best = d; near = o; }
                }
                var face = Flat(g.LDir(Pawn.Facing)).normalized;
                lookDir = near != null && lr.NextDouble() < .6
                    ? Flat(near.Local - pL).normalized
                    : Quaternion.AngleAxis((lr.NextDouble() < .5 ? -1f : 1f) * (60f + 100f * (float)lr.NextDouble()), Vector3.up) * face;
                lookUntil = T + .6 + .6 * lr.NextDouble();
                nextLook = lookUntil + (1.5 + 3.0 * lr.NextDouble()) / (.5f + P.Play);
                if (H.Look) LookStart(face);
            }
            if (T < lookUntil)
            {
                // (flag look: the camera turns, not the body; MotorWatch moves camYaw)
                if (!H.Look) FaceTo(lookDir, 220f);
                Intent = "두리번거리기";
            }
            return input;
        }

        // ------------------------------------------------------------------ helpers

        void FaceTo(Vector3 localDir, float rate)
        {
            var w = g.WDir(localDir);
            w.y = 0f;
            if (w.sqrMagnitude < 1e-4f) return;
            Pawn.FaceHold = w.normalized;
            Pawn.FaceHoldRate = rate;
        }

        bool SkillReady(int slot, int id) =>
            Pawn.SlotSkill(slot) == id && !Pawn.SlotLocked(slot) && Pawn.SlotCooldown(slot) <= 0f
            && !Pawn.SkillRunning && Pawn.Grounded && !Pawn.Grabbing && !Pawn.BeingHeld;

        void UseSkill(string kind, SmartBot x)
        {
            skillsUsed++;
            SocSkills++;
            world.Line("soc_skill")?.S("bot", Name).S("skill", kind).S("on", x?.Name).F("d", x != null ? Flat(x.Local - pL).magnitude : 0f, "0.##")
                 .B("busy", x != null && x.Maneuvering()).End();
        }

        // A skill key goes down this frame (the caller sets the input): the cast counts when the game takes it.
        // gap: a headbutt's wait until the next unprovoked one (Skills), spent on a cast only; turn: a gang's turn.
        void Press(string kind, SmartBot x, double gap = -1, bool turn = false)
        {
            PressCheck(true);
            pressKind = kind;
            pressOn = x;
            pressUses = Pawn.SkillUses;
            pressAt = T;
            pressGap = gap;
            pressTurn = turn;
            if (kind == "headbutt") buttPressAt = T;
        }

        // Whether the game took the key: its use counter went up (a cast), or half a second passed without (refused: a
        // soc_skill_refused line, no gap spent, nobody credited). closing: a new press ends the wait for the old one.
        void PressCheck(bool closing = false)
        {
            if (pressKind == null || Pawn == null) return;
            bool took = Pawn.SkillUses > pressUses;
            if (!took && !closing && T - pressAt < PressWait) return;
            string kind = pressKind;
            var x = pressOn;
            pressKind = null;
            pressOn = null;
            if (!took)
            {
                SocRefused++;
                world.Line("soc_skill_refused")?.S("bot", Name).S("skill", kind).S("on", x?.Name)
                     .F("after", (float)(T - pressAt), "0.##").End();
                return;
            }
            if (kind == "headbutt")
            {
                buttOn = x;
                buttAt = T;
                buttLanded = false;
                if (pressGap >= 0) diagNextAt = T + pressGap;
            }
            UseSkill(kind, x);
            if (pressTurn) GangTurn("butt");
        }

        // What main asks of a headbutt's target beyond standing on a front diagonal cell (R1034): out of its respawn
        // guard (2 s, RagdollPawn.RespawnGuard: the key is refused), up for a second (one just risen only staggers for
        // 0.3 s and is not thrown, yet the 6 s cooldown is spent: getUpGuard, SetFourJY.cs JyLungeStep), and in sight.
        bool ButtTakes(SmartBot o) => o != null && o.Pawn != null && !o.Pawn.SkillUntargetable && T - o.upAt > 1.0 && InSight(o);

        static readonly RaycastHit[] sightHits = new RaycastHit[16];

        // The game's wall rule for an aimed skill (RagdollPawn.SkillPriority.cs InSight4 over SolidRay): nothing solid
        // between the two chests - a wall, a rail, the ground, a device that is moved (kinematic). A body is no wall, nor
        // is a loose thing.
        bool InSight(SmartBot o)
        {
            var mine = Pawn.bodies[(int)BodyId.Chest];
            var theirs = o.Pawn.bodies[(int)BodyId.Chest];
            if (mine == null || theirs == null) return false;
            Vector3 from = mine.position, to = theirs.position - from;
            float d = to.magnitude;
            if (d < .05f) return true;
            int n = Physics.RaycastNonAlloc(new Ray(from, to / d), sightHits, Mathf.Max(0f, d - .2f), ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var c = sightHits[i].collider;
                if (c == null || c.GetComponentInParent<RagdollPawn>() != null) continue;
                var rb = c.attachedRigidbody;
                if (rb != null && !rb.isKinematic) continue;
                return false;
            }
            return true;
        }

        // Floor under a garden point within 1.2 m below the given feet level (no: water or a drop).
        bool Solid(Vector3 at, float feet)
        {
            var w = g.W(new Vector3(at.x, feet + HipHeight, at.z));
            return g.Floor(w, 1.2f, 1.6f, out float y) && y > w.y - HipHeight - 1.2f;
        }

        bool SlideOk(Vector3 dir) => Solid(pL + dir * 1.2f, feetY) && Solid(pL + dir * 2.4f, feetY);

        // On the west landing a dive's slide stays on it: one toward the drums ended on their edge, no drum under it, and the
        // bot stood still there until the safety net (s2_a_v2 2000 B3, 3000 B3: ~58 s each).
        bool EdgeOk(Vector3 dir) => Stage != GardenStage.WestLanding || g.StageAt(pL + dir * 2.4f) == GardenStage.WestLanding;

        // The water out of reach behind a kerb or a rail: the plaza's kerb, the canal's and the ramp's 1.1 m rails (no bot
        // has fallen in there, s1_b to s2_a_v3). Hauls, lip throws and "by the water" there aimed at a rail: s2_a_v3's canal
        // took 51 of the 68 hauls, 27 of the 47 prey hunts and two lobby-wide brawls (33 and 29 grabs).
        static bool Railed(GardenStage s) => s == GardenStage.Plaza || s == GardenStage.Canal || s == GardenStage.Ramp;

        bool WaterBehind(SmartBot x, Vector3 dir)
        {
            if (Railed(x.Stage)) return false;
            float feet = x.Local.y - HipHeight;
            return !Solid(x.Local + dir * 1.3f, feet) || !Solid(x.Local + dir * 2.1f, feet);
        }

        bool NearWater(SmartBot x)
        {
            if (Railed(x.Stage)) return false;
            float feet = x.Local.y - HipHeight;
            for (int k = 0; k < 4; k++)
                if (!Solid(x.Local + Quaternion.AngleAxis(k * 90f, Vector3.up) * Vector3.forward * 1.8f, feet)) return true;
            return false;
        }

        // Never a chase across water: floor every metre on the straight line.
        bool ClearPath(Vector3 to)
        {
            var rel = Flat(to - pL);
            float d = rel.magnitude;
            if (d < 1f) return true;
            var dir = rel / d;
            for (float s = 1f; s < d; s += 1f) if (!Solid(pL + dir * s, feetY)) return false;
            return true;
        }

        int HuntersOn(SmartBot x)
        {
            int n = 0;
            foreach (var o in world.Bots)
                if (o != this && o.target == x && (o.act == Act.Hunt || o.act == Act.Toy || o.act == Act.Drag)) n++;
            return n;
        }

        int RescuersOn(SmartBot captorBot)
        {
            int n = 0;
            foreach (var o in world.Bots)
                if (o != this && o.Team == Team && o.act == Act.Hunt && o.target == captorBot && o.actWhy == "rescue") n++;
            return n;
        }

        bool OpponentNear(float r)
        {
            foreach (var o in world.Bots)
                if (o.Team != Team && o.Pawn != null && o.Pawn.State == PawnState.Active && Flat(o.Local - pL).magnitude < r) return true;
            return false;
        }

        SmartBot CaptorOf(SmartBot who)
        {
            if (who.Pawn == null) return null;
            foreach (var o in world.Bots)
                if (o != who && o.Pawn != null && o.Pawn.GripAgeOn(who.Pawn) >= 0f) return o;
            return null;
        }

        // An opponent working a teammate over: holding it, or toying with or hunting it after two knock-downs in 10 s (that
        // episode 12 s at most).
        SmartBot Tormentor(SmartBot m)
        {
            if (m.Pawn == null) return null;
            if (m.Pawn.BeingHeld)
            {
                var c = CaptorOf(m);
                if (c != null && c.Team != m.Team) return c;
            }
            var h = m.harassedBy;
            if (h == null || h.Pawn == null || h.Team == m.Team || T - m.harassedSince > 12.0) return null;
            if (h.target != m || (h.act != Act.Toy && h.act != Act.Hunt && h.act != Act.Drag)) return null;
            // (a fight both ways is a duel, not harassment: the teammate going for that one too, or having hit it in the last
            // 8 s - 20 of s2_a_v3's 35 harassment rescues joined a duel)
            if (m.target == h && (m.act == Act.Hunt || m.act == Act.Toy || m.act == Act.Drag)) return null;
            foreach (var t in m.RelOf(h).Contacts) if (T - t <= 8.0) return null;
            return h;
        }

        SmartBot HeldVictim()
        {
            foreach (var o in world.Bots)
                if (o != this && o.Pawn != null && Pawn.GripAgeOn(o.Pawn) >= 0f) return o;
            return null;
        }
    }
}
