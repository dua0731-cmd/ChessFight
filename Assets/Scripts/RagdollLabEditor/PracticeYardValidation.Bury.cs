using System.Collections.Generic;
using System.Linq;
using ChessFight.Game;
using ChessFight.Gameplay;
using ChessFight.Network;
using Unity.Profiling;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ChessFight.RagdollLab.Editor
{
    /// <summary>
    /// The practice yard's automatic check, the snow as a playground (R1159 ③; user 12-25). Its feet (YardSnow.Steps.cs): whoever
    /// stands in it leaves both prints, whoever runs one a step, and the floor's dry steps are not heard there; a stop, a leap and
    /// a landing are the snow's too; out of it the soles leave a few white prints; a cap grows on whoever stands still; a
    /// handful and a ball that falls into it leave holes; and what all of it costs a frame. And its great balls (YardSnow.Bury.cs):
    /// one of 1.2 m grows on as reckoned in its roller's hands, who sees over it; whoever it meets goes into it and round with it,
    /// under it and over the top, never through the floor; a bot works itself loose, a player sooner by pressing; it holds several
    /// at once, and lets everybody out when it is gone; a diver sticks in it head first; and pushed against a much smaller one it
    /// becomes the lowest of a snowman.
    /// Online (the made-up second player of PracticeYardValidation.Net.cs): with the other PC simulating, whoever goes round in
    /// one is drawn in it from the packets.
    /// It proves the rules, not that it is fun or how it looks: that is the pictures' and the user's own play.
    /// </summary>
    public static partial class PracticeYardValidation
    {
        static void AddFeetSteps()
        {
            // Along the east drift, from its east end westwards.
            Vector3 start = new Vector3(9.7f, 0f, 7.6f), west = Vector3.left;
            Vector3 from = Vector3.zero;
            int made = 0, dry = 0, taken = 0, white = 0, stops = 0, leaps = 0, landings = 0, low = 0, mid = 0, high = 0;
            float off = 0f;
            PawnRushStepSfx Floor() => Object.FindFirstObjectByType<PawnRushStepSfx>();

            Add("feet: in fresh snow", 0.2f, () =>
            {
                Yard.Snow.ClearBigs();
                for (int i = 0; i < Yard.Bots.Count; i++) Yard.Bots.PinForTest(i, new Vector3(11f + 2f * i, 0.3f, 2f), 200f, 60f);
                Wear(PieceKind.Pawn);
                Put(start, 270f);
                Look(270f, 14f);
            });
            Add("feet: nobody has been here", 0.8f, () => { Yard.Snow.FreshSnow(); made = Yard.Snow.PrintsMade; });
            Add("feet: standing still", 0.7f, () =>
            {
                Check("SF1 whoever stands in the snow has both feet in it", Yard.Snow.PrintsMade - made == 2 && Yard.Snow.Prints == 2, (Yard.Snow.PrintsMade - made) + " prints, " + Yard.Snow.Tracks + " corners pressed");
                Picture("120_feet_standing", start + new Vector3(-1.1f, 0.75f, -1.1f), start + Vector3.up * 0.1f, 40f);
                made = Yard.Snow.PrintsMade;
                taken = Yard.Snow.StepsTaken;
                stops = Yard.Snow.Stops;
                dry = Floor() != null ? Floor().Steps : -1;
                from = Pawn.Hips.position;
            });
            Add("feet: running", 0f, () =>
            {
                float went = Flat(Pawn.Hips.position - from).magnitude;
                int steps = Yard.Snow.StepsTaken - taken;
                off = Yard.Snow.PrintsOff();
                Check("SF2 a print for every step, each beside its step's place in the snow", steps >= 6 && steps <= 16 && Yard.Snow.PrintsMade - made == steps && off < 0.02f,
                      steps + " steps over " + M(went) + " m, " + (Yard.Snow.PrintsMade - made) + " prints, the farthest " + M(off * 100f) + " cm off the snow, " + Yard.Snow.Tracks + " corners pressed");
                Check("SF3 the floor's dry steps are not heard there", Floor() != null && Floor().Steps == dry, Floor() == null ? "no step sounds in the yard" : (Floor().Steps - dry) + " dry ones");
                PlayerPicture("121_feet_running_player_view");
                Vector3 at = Pawn.Hips.position;
                Picture("121_feet_running", at + new Vector3(0.6f, 0.8f, -1.9f), at + new Vector3(0.55f, -0.15f, 0f), 46f);
            }, () => { Keys(west); return Flat(Pawn.Hips.position - from).magnitude > 3.6f; }, 5f);
            Add("feet: stopped short", 0.1f, () =>
            {
                Check("SF4 a stop out of a run sprays snow ahead", Yard.Snow.Stops == stops + 1, (Yard.Snow.Stops - stops) + " stops");
                Vector3 at = from + west * 1.9f;
                Picture("122_feet_the_way_it_came", at + new Vector3(0f, 1.5f, -1.7f), at, 50f);
                Picture("122_feet_from_above", at + new Vector3(0f, 3.4f, -0.4f), at, 46f);
            }, () => Yard.Snow.Stops > stops, 1.5f);
            Add("feet: at rest again", 0.6f, () => { leaps = Yard.Snow.Leaps; landings = Yard.Snow.Landings; made = Yard.Snow.PrintsMade; });
            Add("feet: a jump", 0f, () => Spawner.Driver.SetCommand(new CharacterCommand { Jump = true, Aim = Pawn.Facing }));
            Add("feet: down again", 0.06f, () =>
            {
                Vector3 at = Pawn.Hips.position;
                Picture("123_feet_landing", at + new Vector3(-1.2f, 0.45f, -1.9f), at + Vector3.up * 0.05f, 44f);
                Check("SF5 a jump takes snow along and comes down in it with both feet", Yard.Snow.Leaps == leaps + 1 && Yard.Snow.Landings == landings + 1 && Yard.Snow.PrintsMade == made + 2,
                      (Yard.Snow.Leaps - leaps) + " leaps, " + (Yard.Snow.Landings - landings) + " landings, " + (Yard.Snow.PrintsMade - made) + " prints");
            }, () => Yard.Snow.Landings > landings, 2f);
            Add("feet: before the edge", 0.5f, () => { Put(new Vector3(7.2f, 0f, 4.6f), 180f); Look(180f, 14f); });
            Add("feet: out of the snow", 0.7f, () => white = Yard.Snow.WhitePrintsMade);
            Add("feet: on the floor", 0f, () =>
            {
                int left = Yard.Snow.WhitePrintsMade - white;
                Check("SF6 out of the snow the soles leave some white prints on the floor, fewer than they take steps", left >= 5 && left <= 9 && Yard.Snow.WhitePrints == left, left + " white prints, the pawn at " + V(Pawn.Hips.position));
                Vector3 at = Pawn.Hips.position;
                Picture("124_feet_out_of_it", at + new Vector3(1.5f, 0.95f, -0.6f), at + new Vector3(0f, -0.1f, 1.3f), 48f);
                PlayerPicture("124_feet_out_of_it_player_view");
            }, () => { Keys(Vector3.back); return Pawn.Hips.position.z < -1.4f; }, 6f);

            // Snowed on, as if it had stood there for half a minute.
            Add("feet: to stand still", 1f, () => { Put(new Vector3(6.4f, 0f, 7f), 270f); Look(270f, 14f); });
            Add("feet: for ten seconds", 0.6f, () => Yard.Snow.SnowOnFor(Pawn, 10f));
            Add("feet: a first cap", 0f, () => { low = Yard.Snow.CapOn(Pawn); Yard.Snow.SnowOnFor(Pawn, 10f); }, () => Yard.Snow.CapOn(Pawn) == 1, 2f);
            Add("feet: a higher one", 0f, () => { mid = Yard.Snow.CapOn(Pawn); Yard.Snow.SnowOnFor(Pawn, 14f); }, () => Yard.Snow.CapOn(Pawn) == 2, 2f);
            Add("feet: all of it", 3.4f, () =>
            {
                Vector3 at = Pawn.bodies[(int)BodyId.Head].position;
                Picture("125_feet_snowed_on", at + new Vector3(-0.95f, 0.45f, -0.75f), at + Vector3.up * 0.18f, 36f);
                PlayerPicture("125_feet_snowed_on_player_view");
                high = Yard.Snow.CapOn(Pawn);
                Spawner.Driver.SetCommand(new CharacterCommand { Jump = true, Aim = Pawn.Facing });
            }, () => Yard.Snow.CapOn(Pawn) == 3, 2f);
            Add("feet: off again", 0.05f, () =>
            {
                Vector3 at = Pawn.Hips.position;
                Picture("125_feet_shaken_off", at + new Vector3(-1.1f, 0.6f, -1.5f), at + Vector3.up * 0.3f, 44f);
                Check("SF8 a cap of snow grows on whoever stands still, and comes off with a jump", low == 1 && mid == 2 && high == 3 && Yard.Snow.CapOn(Pawn) == 0, low + ", " + mid + ", " + high + ", then " + Yard.Snow.CapOn(Pawn));
            }, () => Yard.Snow.CapOn(Pawn) == 0, 2f);

            // Holes: where a handful came from, and where a ball fell into it.
            int scoops = 0, sunk = 0;
            Vector3 there = start + new Vector3(-3.6f, 0f, 0.5f);
            Add("feet: before untouched snow", 0.6f, () => { Put(start, 270f); Look(270f, 14f); Yard.Snow.FreshSnow(); });
            Pack("a handful of it");
            Add("feet: the handful in its hands", 0.1f, () => { scoops = Yard.Snow.Scoops; made = Yard.Snow.PrintsMade; }, () => Pawn.Snow.Hands.Phase == SnowPhase.Ball, 3f);
            Aim("feet: aimed at the snow", () => there, 0.2f, () => { sunk = Yard.Snow.Sunk; made = Yard.Snow.PrintsMade; });
            Add("feet: the ball in the snow", 0.5f, () => { }, () => Yard.Snow.Sunk > sunk, 3f);
            Add("feet: what is left of it", 0f, () =>
            {
                Picture("126_feet_a_ball_in_the_snow", there + new Vector3(1.1f, 0.8f, -1.2f), there, 42f);
                Picture("126_feet_a_handful_gone", start + new Vector3(-1.3f, 0.9f, -1f), start + new Vector3(-0.2f, 0f, 0f), 42f);
                Check("SF9 a handful leaves a hole where it came from, and a ball one where it falls into the snow", scoops >= 1 && Yard.Snow.Sunk == sunk + 1 && Yard.Snow.PrintsMade > made
                      && (Yard.Snow.LastEnd - there).magnitude < 0.6f, scoops + " handfuls, " + (Yard.Snow.Sunk - sunk) + " balls, the last at " + V(Yard.Snow.LastEnd) + ", aimed at " + V(there));
            });

            // What it costs: this pawn and the bots at a run in it, on the worst frame and on the middle one.
            var costs = new List<float>();
            ProfilerRecorder steps = default, look = default;
            float until = 0f;
            Add("feet: all of them in it", 0.6f, () =>
            {
                Put(start, 270f);
                Look(270f, 14f);
                for (int i = 0; i < Yard.Bots.Count; i++) Yard.Bots.PinForTest(i, new Vector3(3f + 1.6f * i, 0.3f, 8.6f), 90f, 0f);
                steps = ProfilerRecorder.StartNew(ProfilerCategory.Scripts, YardSnow.StepCosts);
                look = ProfilerRecorder.StartNew(ProfilerCategory.Scripts, YardSnow.LookCosts);
                costs.Clear();
                until = Time.time + 4f;
            });
            Add("feet: what it costs", 0f, () =>
            {
                bool measured = steps.Valid && look.Valid;
                steps.Dispose();
                look.Dispose();
                costs.Sort();
                if (costs.Count == 0) { Log("NOT RUN: SF7 what the snow costs a frame (" + (measured ? "nothing came" : "it is not measured here") + ")"); return; }
                float middle = costs[costs.Count / 2], worst = costs[(int)(costs.Count * 0.95f)];
                Check("SF7 all of the snow costs well under a millisecond a frame", middle < 1f && worst < 3f, M(middle) + " ms on the middle frame, " + M(worst) + " ms on one in twenty, over " + costs.Count + " frames, "
                      + Yard.Snow.Prints + " prints, " + Yard.Snow.Tracks + " corners pressed");
            }, () =>
            {
                Keys(Quaternion.Euler(0f, Time.time * 80f, 0f) * Vector3.forward);
                long all = steps.Valid && look.Valid ? steps.LastValue + look.LastValue : 0;
                if (all > 0) costs.Add(all / 1e6f);
                return Time.time > until;
            }, 8f);
        }

        // ------------------------------------------------------------------ rolled along

        static void AddBurySteps()
        {
            Vector3 west = Vector3.left, from = Vector3.zero;
            const float lane = 7.6f;
            float r0 = 0f, near = 9f, far = 0f, began = 0f, lowest = 0f, took = 0f, next = 0f;
            bool under = false, over = false, lost = false, floored = false, behind = false;
            int went = 0, count = 0;
            RagdollPawn Bot(int i = 0) => Yard.Bots[i];

            // How deep under the floor any part of a pawn lies (m; its joints, over 0: none does).
            float Low(RagdollPawn pawn) => pawn.bodies.Min(b => b.transform.position.y);

            void Aside()
            {
                for (int i = 0; i < Yard.Bots.Count; i++) Yard.Bots.PinForTest(i, new Vector3(11f + 2f * i, 0.3f, 2f), 200f, 300f);
            }

            Add("bury: a ball of 1.2 m", 0.5f, () =>
            {
                Yard.Snow.ClearBigs();
                Yard.Snow.FreshSnow();
                Aside();
                Wear(PieceKind.Pawn);
                Yard.Snow.MakeForTest(new Vector3(8f, 0f, lane), 0f, PieceKind.Pawn, false, 1.2f);
                Put(new Vector3(9.55f, 0f, lane), 270f);
                Look(270f, 14f);
            });
            Add("bury: taken hold of", 0f, () => { from = Rolled().at; r0 = Rolled().r0; near = 9f; far = 0f; lost = false; }, () => { YardSnow.KeyForTest = true; return Rolled().id != 0; }, 3f);
            Add("bury: rolled on", 0f, () =>
            {
                var b = Rolled();
                float gone = Flat(b.at - from).magnitude, reckoned = SnowRules.Grown(r0, gone);
                Check("SB1 one of 1.2 m grows on as it is rolled, ever more slowly", b.r0 > r0 + 0.005f && Mathf.Abs(b.r0 - reckoned) < 0.01f, M(r0 * 100f) + " -> " + M(b.r0 * 100f) + " cm over " + M(gone) + " m (" + M(reckoned * 100f) + " reckoned)");
                Check("SB2 its roller stands clear of it, on its feet, and keeps hold of it", near > 1.2f && far < 1.9f && !lost && Pawn.State == PawnState.Active, M(near) + " to " + M(far) + " m from its middle, " + Pawn.State + (lost ? ", let go of it meanwhile" : ""));
                Vector2 view = Yard.Snow.WidenView();
                Check("SB3 the view goes back behind a large one", view.y > 1f && view.x > 2f, M(view.y) + " m further back, " + M(view.x) + " degrees wider");
                PlayerPicture("130_bury_rolling_player_view");
                Vector3 at = Pawn.Hips.position;
                Picture("130_bury_rolling", at + new Vector3(-0.4f, 1.1f, -4.2f), at + new Vector3(-0.9f, 0.35f, 0f), 48f);
                went = Yard.Snow.WentIn;
                Yard.Bots.PinForTest(0, new Vector3(b.at.x - b.r0 - 1.3f, 0.3f, lane), 90f, 1.2f);
            }, () =>
            {
                Keys(west);
                var b = Rolled();
                if (b.id == 0) { lost = true; return false; }
                float apart = Flat(b.at - Pawn.Hips.position).magnitude;
                near = Mathf.Min(near, apart);
                if (Flat(b.at - from).magnitude > 0.8f) far = Mathf.Max(far, apart);
                return Flat(b.at - from).magnitude > 2f;
            }, 9f);
            Add("bury: it comes upon a bot", 0.3f, () =>
            {
                Check("SB4 whoever it comes upon goes into it", Bot().Snow.Rolled && Yard.Snow.BallRound(Bot()) == Rolled().id && Rolled().id != 0 && Yard.Snow.WentIn == went + 1 && Yard.Snow.InBalls == 1, Yard.Snow.InBalls + " in it, " + Told(Rolled()));
                Vector3 at = Bot().Hips.position;
                Picture("131_bury_taken_in", at + new Vector3(-2.2f, 0.5f, -2.8f), at + new Vector3(0.6f, 0.2f, 0f), 48f);
                PlayerPicture("131_bury_taken_in_player_view");
                began = Time.time - 0.3f;
                lowest = 9f;
                under = over = behind = false;
            }, () => { Keys(west); return Bot().Snow.Rolled; }, 6f);
            Add("bury: round with it", 0f, () =>
            {
                Check("SB5 it goes round with the ball, under it and up behind it, and never through the floor", under && behind && lowest > 0.015f, (under ? "under it" : "never under it") + (behind ? ", behind it" : "") + (over ? ", over the top" : "")
                      + ", its lowest joint " + M(lowest * 100f) + " cm over the floor");
                Check("SB6 a bot works itself loose after a while", took > 4.5f && took < 10f, "after " + M(took) + " s");
                Vector3 at = Bot().Hips.position;
                Picture("133_bury_out_again", at + new Vector3(-0.6f, 0.8f, -2.9f), at, 50f);
            }, () =>
            {
                Keys(west);
                if (!Bot().Snow.Rolled) return true;
                took = Time.time - began;
                var b = Rolled();
                if (b.id == 0) return false;
                lowest = Mathf.Min(lowest, Low(Bot()));
                Vector3 way = (Bot().Hips.position - b.at).normalized;
                if (way.y < -0.6f && !under) { under = true; Picture("132_bury_under_it", b.at + new Vector3(-0.7f, -0.3f, -3.6f), b.at + new Vector3(0f, -0.4f, 0f), 46f); }
                if (way.x > 0.5f && under && !behind) { behind = true; Picture("132_bury_behind_it", b.at + new Vector3(2.6f, 0.9f, -2.8f), b.at + new Vector3(0.3f, 0f, 0f), 46f); }
                if (way.y > 0.75f && under && !over) { over = true; Picture("132_bury_over_it", b.at + new Vector3(-0.8f, 1.3f, -3.6f), b.at + Vector3.up * 0.5f, 46f); }
                return false;
            }, 14f);
            Add("bury: on its feet again", 0f, () => Check("SB7 out of it that one is itself again", Bot().State == PawnState.Active && !Bot().NetworkPuppet && Low(Bot()) > -0.05f && Yard.Snow.InBalls == 0, Bot().State + " at " + V(Bot().Hips.position)),
                () => { YardSnow.KeyForTest = false; return Bot().State == PawnState.Active; }, 5f);

            // Three at once, sent off at them; and all of them out of it when it is gone. (The one that has just come out of the last
            // one is spared for a while: SnowHold.Spared.)
            Add("bury: three behind one another", SnowHold.Spared + 0.4f, () =>
            {
                Yard.Snow.ClearBigs();
                Put(new Vector3(12.6f, 0f, lane), 270f);
                Look(270f, 14f);
                for (int i = 0; i < 3; i++) Yard.Bots.PinForTest(i, new Vector3(6.4f - 1.1f * i, 0.3f, lane + 0.35f * (i - 1)), 90f, 60f);
            });
            Add("bury: one of 1.4 m at them", 0f, () =>
            {
                var body = Yard.Snow.MakeForTest(new Vector3(9.4f, 0f, lane), 0f, PieceKind.Pawn, false, 1.4f);
                body.linearVelocity = west * 4.5f;
                body.angularVelocity = Vector3.Cross(Vector3.up, west) * (4.5f / 1.4f);
            });
            Add("bury: all three", 0.1f, () =>
            {
                Check("SB8 one of 1.4 m takes in three, one after another", Yard.Snow.InBalls == 3 && Yard.Bots.Count >= 3 && Enumerable.Range(0, 3).All(i => Yard.Snow.BallRound(Bot(i)) == Lying().id), Yard.Snow.InBalls + " in it, " + Told(Lying()));
                Vector3 at = Lying().at;
                Picture("134_bury_three", at + new Vector3(-2.4f, 1.1f, -4f), at, 50f);
            }, () => Yard.Snow.InBalls >= 3, 4f);
            Add("bury: gone from under them", 0.25f, () =>
            {
                floored = Enumerable.Range(0, 3).All(i => !Bot(i).NetworkPuppet && !Bot(i).Snow.Rolled && Low(Bot(i)) > -0.05f);
                Check("SB9 when it is gone everybody is out of it, in one piece and over the floor", floored && Yard.Snow.InBalls == 0, string.Join(", ", Enumerable.Range(0, 3).Select(i => Bot(i).State + " at " + V(Bot(i).Hips.position))));
            }, () => { Yard.Snow.ClearBigs(); return true; }, 1f);

            // This PC's own player in one.
            Add("bury: in the way of one", 2.5f, () =>
            {
                Aside();
                Put(new Vector3(6f, 0f, lane), 90f);
                Look(90f, 14f);
            });
            Add("bury: it comes", 0.4f, () =>
            {
                var body = Yard.Snow.MakeForTest(new Vector3(10.4f, 0f, lane), 0f, PieceKind.Pawn, false, 1.1f);
                body.linearVelocity = west * 4f;
                body.angularVelocity = Vector3.Cross(Vector3.up, west) * (4f / 1.1f);
            });
            Add("bury: this pawn in it", 0.3f, () =>
            {
                Check("SB10 the player goes into one too", Pawn.Snow.Rolled && Yard.Snow.BallRound(Pawn) != 0, "in " + Yard.Snow.BallRound(Pawn));
                PlayerPicture("135_bury_the_player_in_it");
                began = Time.time;
                next = 0f;
                count = 0;
            }, () => Pawn.Snow.Rolled, 4f);
            Add("bury: worked loose", 0f, () =>
            {
                Check("SB11 pressing the jump key again and again gets it out sooner than the snow gives way", took > 1f && took < SnowHold.Lasts - 4f && !Pawn.Snow.Rolled, "out after " + M(took) + " s and " + count + " presses, by itself " + M(SnowHold.Lasts));
                PlayerPicture("136_bury_the_player_out_again");
            }, () =>
            {
                took = Time.time - began;
                if (Time.time >= next) { next = Time.time + 0.2f; count++; Spawner.Driver.SetCommand(new CharacterCommand { Jump = true, Aim = Pawn.Facing }); }
                return !Pawn.Snow.Rolled;
            }, 13f);

            // Head first.
            Add("bury: a run up at one that lies there", 2.6f, () =>
            {
                Yard.Snow.ClearBigs();
                Yard.Snow.MakeForTest(new Vector3(4.6f, 0f, lane), 0f, PieceKind.Pawn, false, 1f);
                Put(new Vector3(9.4f, 0f, lane), 270f);
                Look(270f, 14f);
            });
            Add("bury: dived into", 0.45f, () =>
            {
                Vector3 to = Lying().at - Pawn.Hips.position;
                Check("SB12 whoever dives into a great one sticks in it head first", Pawn.Snow.Rolled && Yard.Snow.Bigs == 1 && Vector3.Dot(to.normalized, Pawn.Hips.rotation * Vector3.up) > 0.9f, Pawn.Snow.Rolled + ", " + Told(Lying()));
                Vector3 at = Pawn.Hips.position;
                Picture("137_bury_head_first", at + new Vector3(1.3f, 0.5f, -2.4f), at + new Vector3(-0.4f, 0f, 0f), 46f);
                PlayerPicture("137_bury_head_first_player_view");
            }, () =>
            {
                if (Pawn.Snow.Rolled) return true;
                Keys(west, sprint: true, click: !Pawn.Diving && Flat(Lying().at - Pawn.Hips.position).magnitude < 2.6f);
                return false;
            }, 5f);

            // Pushed against one that is much smaller: that one goes up on it.
            Add("bury: a great one and a small one", 0.5f, () =>
            {
                Yard.Snow.ClearBigs();
                Yard.Snow.MakeForTest(new Vector3(8f, 0f, lane), 0f, PieceKind.Pawn, false, 0.9f);
                Yard.Snow.MakeForTest(new Vector3(5.6f, 0f, lane), 0f, PieceKind.Pawn, false, 0.4f);
                Put(new Vector3(9.3f, 0f, lane), 270f);
                Look(270f, 14f);
            });
            Add("bury: the great one taken hold of", 0f, () => { }, () => { YardSnow.KeyForTest = true; return Rolled().id != 0; }, 3f);
            Add("bury: pushed against the small one", 0.8f, () =>
            {
                YardSnow.KeyForTest = false;
                var b = Snowman();
                Check("SB13 a small one goes up on a great one that is pushed against it", Yard.Snow.Bigs == 1 && b.count == 2 && b.r0 > 0.9f && b.r0 < 0.95f && Mathf.Abs(b.r1 - 0.4f) < 0.01f, Told(b) + ", " + Yard.Snow.Bigs + " big ones");
                Picture("138_bury_a_small_one_on_a_great_one", b.at + new Vector3(2.4f, 0.9f, -3.2f), b.at + Vector3.up * 0.4f, 50f);
            }, () => { Keys(west); return Yard.Snow.Snowmen > 0; }, 6f);
            Add("bury: over", 0.3f, () =>
            {
                Yard.Snow.ClearBigs();
                for (int i = 0; i < Yard.Bots.Count; i++) Yard.Bots.PinForTest(i, PracticeYardLayout.BotHomes[i % PracticeYardLayout.BotHomes.Length] + Vector3.up * 0.1f, 0f, 0f);
            });
            Add("bury: back", 1.2f, () => { Yard.Snow.FreshSnow(); Put(new Vector3(10f, 0.5f, 9.5f), 180f); });
        }

        // ------------------------------------------------------------------ online

        // On the tape of the second player's flight (PracticeYardValidation.Net.cs), in its first seconds: a great ball sent off at a
        // practice bot, which goes round in it until the ball goes to pieces. Played back, this PC has to show that from the packets
        // alone, the bot always at its place in the ball however that turns.
        const float TapeBuries = 0.2f, TapeFrees = 4.3f, TapeSettles = 0.5f, TapeLeaves = 0.2f;
        static ushort tapeGreat;
        static int tapeWent, tapeRound;
        static float tapeIn, tapeOut, tapeSlips, tapeRolls, tapeTaken;
        static Vector3 tapeFromAt, tapePlace;
        static readonly Queue<(float at, float under, Vector3 place)> tapeSeen = new Queue<(float, float, Vector3)>();

        static BigNet Great() => Bigs().Find(b => b.r0 > 1f);

        static void PinForBuryTape(float seconds)
        {
            tapeGreat = 0;
            Yard.Bots.PinForTest(1, new Vector3(-7f, 0.3f, 10f), 270f, seconds);
        }

        static void BuryForTape(float t)
        {
            if (tapeGreat == 0 && t > TapeBuries && t < TapeFrees)
            {
                var body = Yard.Snow.MakeForTest(new Vector3(-10.6f, 0f, 10f), 0f, PieceKind.Pawn, false, 1.2f);
                body.linearVelocity = Vector3.right * 4f;
                body.angularVelocity = Vector3.Cross(Vector3.up, Vector3.right) * (4f / 1.2f);
                tapeGreat = Great().id;
            }
            if (t > TapeFrees && Great().id != 0) Yard.Snow.BurstForTest(Great().id);
        }

        static void BeginBuryReplay()
        {
            tapeWent = Yard.Snow.WentIn;
            tapeRound = 0;
            tapeIn = tapeOut = tapeSlips = tapeRolls = 0f;
            tapePlace = Vector3.zero;
            tapeSeen.Clear();
        }

        static void WatchBuryReplay()
        {
            var who = Yard.Bots[1];
            var b = Great();
            if (b.id == 0 || who.Snow == null || !who.Snow.Rolled) return;
            if (tapeRound++ == 0) { tapeTaken = Time.time; tapeFromAt = b.at; }
            tapeRolls = Mathf.Max(tapeRolls, Flat(b.at - tapeFromAt).magnitude);
            if (Time.time - tapeTaken < TapeSettles) return;   // (on its way in)
            Vector3 to = who.bodies[(int)BodyId.Hips].transform.position - b.at, place = Quaternion.Inverse(b.turn) * to.normalized;
            tapeSeen.Enqueue((Time.time, b.r0 - to.magnitude, place));
            while (Time.time - tapeSeen.Peek().at > TapeLeaves)   // (the last moment before it is out again is its way out)
            {
                var seen = tapeSeen.Dequeue();
                if (tapePlace == Vector3.zero) { tapePlace = seen.place; tapeIn = tapeOut = seen.under; }
                tapeIn = Mathf.Max(tapeIn, seen.under);
                tapeOut = Mathf.Min(tapeOut, seen.under);
                tapeSlips = Mathf.Max(tapeSlips, Vector3.Angle(seen.place, tapePlace));
            }
        }

        static void CheckBuryReplay()
        {
            Check("SNN14 with another PC simulating, whoever goes round in a great ball is shown in it from the packets alone, always at the same place of it",
                  tapeRound > 60 && Yard.Snow.WentIn == tapeWent + 1 && tapeRolls > 1.5f && tapeOut > 0.05f && tapeIn < 0.75f && tapeSlips < 6f && !Yard.Bots[1].Snow.Rolled && Great().id == 0,
                  "round in it over " + M(tapeRolls) + " m, " + M(tapeOut * 100f) + " to " + M(tapeIn * 100f) + " cm under its skin, its place slipped " + M(tapeSlips) + " degrees, went in " + (Yard.Snow.WentIn - tapeWent));
        }
    }
}
