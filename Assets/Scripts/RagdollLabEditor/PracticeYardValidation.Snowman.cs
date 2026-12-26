using System.Collections.Generic;
using System.Linq;
using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab.Editor
{
    /// <summary>
    /// The practice yard's automatic check, the big snowballs and the snowmen (R1159 2, YardSnow.Big.cs). Offline: the right button
    /// held on heaps up a big ball, which is rolled and grows, is let go of, and goes up on another one: a snowman that looks at its
    /// maker, a third ball on it; hit, it throws one back, a stone takes its head off and that is rolled back onto it; a dive goes
    /// through it, a ball sent off with a click floors three bots in a row, and a pawn hit again and again is a snowman itself until it
    /// has shaken that off; one pushed against a wall stays down before it, a dive into the snow raises a cloud and leaves its
    /// print; one rolled over the big keyboard plays it; and a bot builds a snowman by itself, and minds when its head is knocked
    /// off. Online (the made-up second player of PracticeYardValidation.Net.cs): its ball is rolled here and told to it; with the
    /// other PC simulating, a ball and a snowman are shown from the packets alone, and stand there still when this PC takes the
    /// yard over again.
    /// It proves the rules, not that it is fun or how it looks: that is the pictures' and the user's own play.
    /// </summary>
    public static partial class PracticeYardValidation
    {
        // Everything big that lies or stands in the yard, as the packets tell it, and of those the one somebody rolls, one that lies
        // about, and the snowman (its id 0: there is none).
        static List<BigNet> Bigs()
        {
            var all = new List<BigNet>();
            Yard.Snow.CaptureBigs(all);
            return all;
        }

        static BigNet Rolled() => Bigs().Find(b => b.held);
        static BigNet Lying() => Bigs().Find(b => b.count == 1 && !b.held);
        static BigNet Snowman() => Bigs().Find(b => b.count >= SnowRules.SnowmanFrom);

        // The middle of a snowman's second ball, and of its top one.
        static Vector3 Belly(BigNet b) => b.at + Vector3.up * SnowRules.Rise(b.r0, b.r1);
        static Vector3 TopOf(BigNet b) => b.count > 2 ? Belly(b) + Vector3.up * SnowRules.Rise(b.r1, b.r2) : Belly(b);

        static string Told(BigNet b) => b.id == 0 ? "none" : b.count + " (" + string.Join(", ", new[] { b.r0, b.r1, b.r2 }.Take(b.count).Select(r => M(r * 100f))) + " cm) at " + V(b.at);

        // This PC's keys through this frame's physics steps.
        static void Keys(Vector3 way, bool sprint = false, bool click = false) =>
            Spawner.Driver.SetCommand(new CharacterCommand { Move = way, Sprint = sprint, Shove = click, ShoveHeld = click, Aim = way.sqrMagnitude > 0.01f ? way : Pawn.Facing });

        static float Yaw(Vector3 way) => Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg;

        static void AddSnowmanSteps()
        {
            // Along the east drift, from its east end westwards.
            Vector3 start = new Vector3(9.7f, 0f, 7.6f), west = Vector3.left;
            Vector3 from = Vector3.zero, was = Vector3.zero;
            float gap = 0f, began = 0f, next = 0f, took = 0f, high = 0f, top = 0f, large = 0f;   // large: of the ball it rolls, as it was last seen
            int threw = 0, hits = 0, landed = 0, bursts = 0, heads = 0, count = 0, notes = 0, built = 0, hats = 0, dressed = 0;
            ushort first = 0;
            RagdollPawn Bot() => Yard.Bots[0];

            // One more from the start, rolled against what lies or stands there until it is of so many.
            void Another(string name, int of)
            {
                Add("snowman: at the start for " + name, 0.6f, () => { YardSnow.KeyForTest = false; Put(start, 270f); Look(270f, 14f); });
                Add("snowman: " + name, 0.5f, () => YardSnow.KeyForTest = true);
                Add("snowman: " + name + " goes up", 0f, () =>
                {
                    Vector3 at = Snowman().at;
                    Picture("103_snowman_hop_" + of, at + new Vector3(0.7f, 0.75f, -2.2f), at + Vector3.up * 0.35f, 44f);
                }, () =>
                {
                    if (Pawn.Snow.Hands.Phase == SnowPhase.Rolling) Keys(west);
                    var b = Rolled();
                    if (b.id != 0) large = b.r0;
                    return Snowman().count == of;
                }, 14f);
            }

            Add("snowman: in the snow", 1.2f, () =>
            {
                Yard.Snow.ClearBigs();
                for (int i = 0; i < Yard.Bots.Count; i++) Yard.Bots.PinForTest(i, new Vector3(11f + 2f * i, 0.3f, 2f), 200f, 300f);
                Wear(PieceKind.Pawn);
                Put(start, 270f);
                Look(270f, 14f);
            });
            Add("snowman: the right button held on", 1f, () => YardSnow.KeyForTest = true);
            Add("snowman: more of it", 0f, () =>
            {
                Check("SM1 the right button held on past the ball gathers more snow round it", Pawn.Snow.Hands.Phase == SnowPhase.Heaping && Yard.Snow.Bigs == 0, Pawn.Snow.Hands.Phase + ", " + Yard.Snow.Bigs + " big ones");
                Vector3 at = Pawn.Hips.position;
                Picture("100_snowman_heaping", at + new Vector3(-1.5f, 0.45f, -1.7f), at + Vector3.up * 0.1f, 42f);
            }, () => Pawn.Snow.Hands.Phase == SnowPhase.Heaping && Pawn.Snow.Hands.Since > 0.35f, 4f);
            Add("snowman: a big one", 0f, () =>
            {
                var b = Rolled();
                Vector3 to = Flat(b.at - Pawn.Hips.position);
                Check("SM2 a big one lies on the ground right before it, in its hands", Yard.Snow.Bigs == 1 && b.count == 1 && Mathf.Abs(b.r0 - SnowRules.HeapRadius) < 0.012f && Mathf.Abs(b.at.y - b.r0) < 0.06f
                      && Mathf.Abs(to.magnitude - b.r0 - 0.34f) < 0.12f && Vector3.Dot(to.normalized, Pawn.Facing) > 0.95f, Told(b) + ", " + M(to.magnitude) + " m from the pawn's middle");
                Vector3 at = Pawn.Hips.position;
                Picture("101_snowman_a_big_one", at + new Vector3(-1.2f, 0.45f, -1.9f), at + new Vector3(-0.3f, 0f, 0f), 42f);
                from = b.at;
                gap = 0f;
                began = Time.time;
            }, () => Pawn.Snow.Hands.Phase == SnowPhase.Rolling && Pawn.Snow.Hands.Since > 0.4f, 4f);
            Add("snowman: rolled along", 0f, () =>
            {
                var b = Rolled();
                float went = Flat(b.at - from).magnitude, grown = SnowRules.Grown(SnowRules.HeapRadius, went), fast = went / Mathf.Max(0.1f, Time.time - began);
                Check("SM3 rolled along it grows by the snow it goes over, stays before its pawn, and leaves a track", went > 3.9f && Mathf.Abs(b.r0 - grown) < 0.03f && gap < 0.17f && Yard.Snow.Tracks > 30,
                      M(went) + " m, radius " + M(b.r0 * 100f) + " cm (" + M(grown * 100f) + " reckoned), never more than " + M(gap * 100f) + " cm out of its place, " + Yard.Snow.Tracks + " corners pressed");
                Check("SM3b behind it a pawn walks slower than it runs, and stays on its feet", fast > 1f && fast < 2.3f && Pawn.State == PawnState.Active, M(fast) + " m/s, " + Pawn.State);
                PlayerPicture("102_snowman_rolling_player_view");
                Vector3 at = Pawn.Hips.position;
                Picture("102_snowman_rolling", at + new Vector3(-1.1f, 0.55f, -2.4f), at + new Vector3(-0.35f, 0f, 0f), 44f);
                first = b.id;
                YardSnow.KeyForTest = false;
            }, () =>
            {
                Keys(west);
                var b = Rolled();
                if (b.id == 0) return false;
                if (Time.time - began > 0.3f) gap = Mathf.Max(gap, Mathf.Abs(Flat(b.at - Pawn.Hips.position).magnitude - b.r0 - 0.34f));
                return Flat(b.at - from).magnitude > 4f;
            }, 8f);
            Add("snowman: let go of", 0.7f, () => was = Lying().at);
            Add("snowman: it lies there", 0.6f, () =>
            {
                var b = Lying();
                Check("SM4 the button up it is let go of, and lies there", Pawn.Snow.Hands.Phase == SnowPhase.Empty && Yard.Snow.Bigs == 1 && b.id == first && Flat(b.at - was).magnitude < 0.2f,
                      Pawn.Snow.Hands.Phase + ", " + Told(b) + ", moved " + M(Flat(b.at - was).magnitude) + " m in half a second");
            });

            Another("a second one", 2);
            Add("snowman: one on the other", 0.9f, () =>
            {
                var b = Snowman();
                Vector3 face = b.turn * Vector3.forward;
                Check("SM5 a second one rolled against the first goes up on it as large as it was rolled: a snowman, which looks at its maker", Yard.Snow.Bigs == 1 && Yard.Snow.Snowmen == 1 && b.count == 2 && Mathf.Abs(b.r1 - large) < 0.012f && b.r1 > SnowRules.HeapRadius + 0.05f
                      && Vector3.Dot(face, Flat(Pawn.Hips.position - b.at).normalized) > 0.85f && !b.black && b.piece == PieceKind.Pawn, Told(b) + ", " + Yard.Snow.Bigs + " big ones, the second one " + M(large * 100f) + " cm as it was rolled");
                Check("SM5b its maker's hands are empty, though the button is still down", Pawn.Snow.Hands.Phase == SnowPhase.Empty && Pawn.State == PawnState.Active, Pawn.Snow.Hands.Phase.ToString());
                hats = Yard.Snow.HatsOver;
                Picture("104_snowman_of_two", b.at + face * 1.5f + new Vector3(0f, 0.55f, -1.3f), b.at + Vector3.up * 0.32f, 40f);
                PlayerPicture("104_snowman_of_two_player_view");
            });
            Another("a third one", 3);
            Add("snowman: three on each other", 0.9f, () =>
            {
                var b = Snowman();
                Vector3 face = b.turn * Vector3.forward;
                Check("SM6 a third one goes on top, as large as it was rolled", Yard.Snow.Bigs == 1 && b.count == 3 && Mathf.Abs(b.r2 - large) < 0.012f && b.r2 > SnowRules.HeapRadius + 0.05f, Told(b) + ", " + M(large * 100f) + " cm as it was rolled, " + M(TopOf(b).y + b.r2) + " m tall");
                Check("SM6b its hat has jumped over onto the new head", Yard.Snow.HatsOver == hats + 1 && Yard.Snow.SnowmenDressed == 1, (Yard.Snow.HatsOver - hats) + " hats, " + Yard.Snow.SnowmenDressed + " dressed");
                Picture("105_snowman_of_three", b.at + face * 2.4f + new Vector3(0f, 0.8f, -2.1f), b.at + Vector3.up * 0.75f, 44f);
                PlayerPicture("105_snowman_of_three_player_view");
                YardSnow.KeyForTest = false;
                Put(new Vector3(b.at.x + 4.2f, 0f, b.at.z), 270f);
                Look(270f, 14f);
            });

            // Under fire.
            Add("snowman: before it", 0.8f, () => { });
            Pack("a ball for the snowman");
            Aim("snow: aimed at the snowman", () => Belly(Snowman()), 0.3f, () => { landed = Yard.Snow.Landed; threw = Yard.Snow.SnowmenThrew; hits = Yard.Snow.HitsShown; });
            Add("snowman: it throws one back", 0f, () =>
            {
                var b = Snowman();
                Check("SM7 a snowman that is hit throws one back, at whoever threw it", Yard.Snow.Landed > landed && Yard.Snow.SnowmenThrew == threw + 1 && b.hits == 1 && b.count == 3 && Yard.Snow.LastHit == Pawn,
                      (Yard.Snow.Landed - landed) + " landed on it, " + b.hits + " counted, " + (Yard.Snow.SnowmenThrew - threw) + " thrown back, hit " + (Yard.Snow.LastHit == Pawn ? "the thrower" : "somebody else"));
                Picture("106_snowman_throws_back", b.at + new Vector3(1.9f, 0.9f, -2.3f), b.at + new Vector3(0.5f, 0.5f, 0f), 48f);
                high = b.r2;
            }, () => Yard.Snow.HitsShown > hits, 6f);
            Add("snowman: on its feet", 0.8f, () => { });
            Pack("another ball for the snowman");
            Add("snow: a stone into it", 0.2f, () => YardSnow.KeyForTest = true, () => Pawn.Snow.Hands.Phase == SnowPhase.Ball, 3f);
            Add("snow: the stone is in it", 0.1f, () => YardSnow.KeyForTest = false, () => Pawn.Snow.Hands.Phase == SnowPhase.Ball && Pawn.Snow.Hands.Stone, 3f);
            Aim("snow: aimed at its head", () => TopOf(Snowman()), 0.3f, () => heads = Yard.Snow.HeadsOff);
            Add("snowman: its head comes off", 0.12f, () =>
            {
                Vector3 at = Snowman().at;
                Picture("107_snowman_head_off", at + new Vector3(0.9f, 0.9f, -2.6f), at + new Vector3(-0.3f, 0.6f, 0f), 48f);
                dressed = Yard.Snow.SnowmenDressed;
            }, () => Yard.Snow.HeadsOff > heads, 4f);
            Add("snowman: what is left of it", 1.8f, () =>
            {
                BigNet b = Snowman(), head = Lying();
                Check("SM8 a stone in the next one takes its head off: that is a loose ball again, and the rest still stands", Yard.Snow.HeadsOff == heads + 1 && Yard.Snow.Bigs == 2 && b.count == 2 && b.hits == 0 && b.id == first
                      && head.id != 0 && head.last == b.id && Mathf.Abs(head.r0 - high) < 0.05f, Told(b) + ", its head " + Told(head));
                Check("SM8b for a moment what is left has no face, then a new one", dressed == 0 && Yard.Snow.SnowmenDressed == 1, dressed + " dressed at first, " + Yard.Snow.SnowmenDressed + " now");
                // Behind it, the snowman beyond.
                Vector3 way = Flat(b.at - head.at).normalized;
                Put(new Vector3(head.at.x, 0f, head.at.z) - way * (head.r0 + 0.45f), Yaw(way));
                Look(Yaw(way), 14f);
            });
            Add("snowman: its head taken hold of", 0.6f, () => YardSnow.KeyForTest = true);
            Add("snowman: its head put back", 0f, () => { }, () =>
            {
                if (Pawn.Snow.Hands.Phase == SnowPhase.Rolling) Keys(Flat(Snowman().at - Pawn.Hips.position).normalized);
                return Snowman().count == 3;
            }, 8f);
            Add("snowman: whole again", 0.9f, () =>
            {
                var b = Snowman();
                Check("SM9 a loose ball is taken hold of with the right button, and its head goes back on", Yard.Snow.Bigs == 1 && b.count == 3 && b.id == first && Pawn.Snow.Hands.Phase == SnowPhase.Empty, Told(b));
                YardSnow.KeyForTest = false;
                Vector3 face = b.turn * Vector3.forward;
                Picture("108_snowman_whole_again", b.at + face * 2.4f + new Vector3(0f, 0.8f, -2.1f), b.at + Vector3.up * 0.75f, 44f);
                Put(new Vector3(b.at.x + 3.6f, 0f, b.at.z), 270f);
                Look(270f, 14f);
            });
            Add("snowman: run at", 0.7f, () => bursts = Yard.Snow.BigsBurst);
            Add("snowman: dived into", 0.1f, () =>
            {
                Check("SM10 a dive goes right through a snowman", Yard.Snow.BigsBurst == bursts + 1 && Yard.Snow.Bigs == 0, (Yard.Snow.BigsBurst - bursts) + " burst, " + Yard.Snow.Bigs + " left, the pawn " + Pawn.State + " at " + M(Flat(Pawn.Hips.linearVelocity).magnitude) + " m/s");
                Vector3 at = Pawn.Hips.position;
                Picture("109_snowman_dived_through", at + new Vector3(0.6f, 0.9f, -2.8f), at + Vector3.up * 0.15f, 50f);
            }, () =>
            {
                if (Yard.Snow.BigsBurst > bursts) return true;
                Keys(west, sprint: true, click: !Pawn.Diving && Flat(Snowman().at - Pawn.Hips.position).magnitude < 2f);
                return false;
            }, 5f);

            // One sent off at the bots, who stand one behind the other.
            Add("snowman: one more from the start", 2.2f, () =>
            {
                Put(start, 270f);
                Look(270f, 14f);
                for (int i = 0; i < Yard.Bots.Count; i++) Yard.Bots.PinForTest(i, new Vector3(4.4f - i, 0.3f, i == 0 ? 7.6f : i == 1 ? 7.75f : 7.45f), 90f, 120f);
            });
            Add("snowman: one to send off", 0.6f, () => YardSnow.KeyForTest = true);
            Add("snowman: rolled up to speed", 0f, () => { }, () =>
            {
                if (Pawn.Snow.Hands.Phase == SnowPhase.Rolling) Keys(west);
                return Rolled().id != 0 && start.x - Rolled().at.x > 1.7f;
            }, 7f);
            Add("snowman: sent off", 0f, () => { YardSnow.KeyForTest = false; was = Pawn.Hips.position; }, () =>
            {
                if (Pawn.Snow.Hands.Phase != SnowPhase.Rolling) return true;
                Keys(west, click: true);
                return false;
            }, 1f);
            Add("snowman: it runs into the bot", 0.1f, () =>
            {
                Check("SM11 a click sends it off the way its player looks, and whoever it runs into goes over", Bot().State != PawnState.Active && !Pawn.Diving && Pawn.State == PawnState.Active && Pawn.Snow.Hands.Phase == SnowPhase.Empty,
                      "the bot " + Bot().State + ", the ball at up to " + M(top) + " m/s, the pawn " + Pawn.State + " " + M(Flat(Pawn.Hips.position - was).magnitude) + " m further");
                Vector3 at = Bot().Hips.position;
                Picture("110_snowman_bowled_over", at + new Vector3(1.4f, 0.9f, -2.5f), at + new Vector3(0.2f, 0f, 0f), 48f);
            }, () =>
            {
                Vector3 now = Lying().at;
                if (Time.time > next) { if (next > 0f) top = Mathf.Max(top, Flat(now - from).magnitude / (Time.time - next + 0.05f)); from = now; next = Time.time + 0.05f; }
                return Bot().State != PawnState.Active;
            }, 4f);
            Add("snowman: it goes on", 0.1f, () =>
            {
                Check("SM19 it goes on through whoever it floors, as through skittles: three behind one another", Yard.Snow.MostFloored >= 3 && Lying().at.x < 2.7f, Yard.Snow.MostFloored + " in one go, the ball at " + V(Lying().at));
                Picture("110_snowman_strike", new Vector3(3f, 1.5f, 3.4f), new Vector3(3f, 0.2f, 7.6f), 54f);
                for (int i = 1; i < Yard.Bots.Count; i++) Yard.Bots.PinForTest(i, new Vector3(11f + 2f * i, 0.3f, 2f), 200f, 300f);
            }, () => Yard.Snow.MostFloored >= 3, 3f);

            // So much of it that the pawn is one itself.
            Add("snowman: in the open", 1.4f, () =>
            {
                Yard.Snow.ClearBigs();
                Put(new Vector3(8.2f, 0f, 7.6f), 270f);
                Look(270f, 14f);
                count = 0;
                next = 0f;
            });
            Add("snowman: hit again and again", 0.45f, () =>
            {
                Check("SM12 four snowballs one after another and the pawn is a snowman itself", Pawn.Snow.Buried && count == 4 && Pawn.State == PawnState.Active, count + " balls, " + Pawn.State);
                began = Time.time;
                next = 0f;
            }, () =>
            {
                if (Time.time >= next) { next = Time.time + 0.3f; Yard.Snow.HitForTest(Pawn, Bot()); count++; }
                return Pawn.Snow.Buried;
            }, 4f);
            Add("snowman: stuck in it", 0f, () =>
            {
                Vector3 at = Pawn.Hips.position;
                Picture("111_snowman_itself", at + new Vector3(-1.9f, 0.55f, -1.4f), at + Vector3.up * 0.25f, 42f);
                PlayerPicture("111_snowman_itself_player_view");
            });
            Add("snowman: shaken off", 0f, () =>
            {
                Check("SM13 pressing the buttons shakes it off sooner than it goes by itself", !Pawn.Snow.Buried && took < SnowCoat.Lasts - 1.2f, "out of it after " + M(took) + " s more, by itself " + M(SnowCoat.Lasts));
                count = 0;
                next = Time.time + 0.4f;
            }, () =>
            {
                took = Time.time - began;
                if (Time.time >= next) { next = Time.time + 0.12f; Spawner.Driver.SetCommand(new CharacterCommand { Jump = true, Aim = Pawn.Facing }); }
                return !Pawn.Snow.Buried;
            }, 5f);
            Add("snowman: spared for a while", 0.2f, () => Check("SM14 and for a while it does not happen again", !Pawn.Snow.Buried, count + " more balls"), () =>
            {
                if (Time.time >= next) { next = Time.time + 0.25f; Yard.Snow.HitForTest(Pawn, Bot()); count++; }
                return count >= 5 || Pawn.Snow.Buried;
            }, 4f);

            // A hat after every piece, a scarf after either side.
            Add("snowman: one after every piece", 0.4f, () =>
            {
                Yard.Snow.ClearBigs();
                Put(new Vector3(7.2f, 0f, 1.6f), 0f);
                var kinds = new[] { PieceKind.Pawn, PieceKind.Knight, PieceKind.Bishop, PieceKind.Rook, PieceKind.Queen, PieceKind.King };
                for (int i = 0; i < kinds.Length; i++) Yard.Snow.MakeForTest(new Vector3(4.2f + 1.2f * i, 0f, 8.2f), 180f, kinds[i], i % 2 == 1, 0.34f, 0.275f, 0.22f);
            });
            Add("snowman: their hats", 1f, () =>
            {
                Check("SM15 there is one after each piece", Yard.Snow.Snowmen == 6 && Yard.Snow.Bigs == 6, Yard.Snow.Snowmen + " snowmen");
                Picture("112_snowmen_row", new Vector3(7.2f, 1.25f, 3.6f), new Vector3(7.2f, 0.52f, 8.2f), 46f);
                Picture("112_snowmen_left", new Vector3(5.2f, 1.15f, 4.9f), new Vector3(5.4f, 0.8f, 8.2f), 44f);
                Picture("112_snowmen_right", new Vector3(9.2f, 1.15f, 4.9f), new Vector3(9f, 0.8f, 8.2f), 44f);
                Yard.Snow.ClearBigs();
            });

            // A larger one rolled against a smaller goes under it, and comes to stand on the floor, however it climbed on that.
            Add("snowman: a small one in the way", 0.6f, () =>
            {
                Yard.Snow.MakeForTest(new Vector3(5.6f, 0f, 7.6f), 0f, PieceKind.Pawn, false, 0.25f);
                Put(start, 270f);
                Look(270f, 14f);
            });
            Add("snowman: a larger one on its way to it", 0.5f, () => YardSnow.KeyForTest = true);
            Add("snowman: a larger one against it", 0f, () => { }, () =>
            {
                if (Pawn.Snow.Hands.Phase == SnowPhase.Rolling) Keys(west);
                return Snowman().count == 2;
            }, 14f);
            Add("snowman: the smaller one on top", 0.7f, () =>
            {
                var b = Snowman();
                Check("SM20 a larger one rolled against a smaller goes under it, and stands on the floor", Yard.Snow.Bigs == 1 && b.count == 2 && b.r0 > 0.3f && b.r1 < 0.28f && Mathf.Abs(b.at.y - b.r0) < 0.015f, Told(b));
                YardSnow.KeyForTest = false;
                Yard.Snow.ClearBigs();
                // Before the middle one of the climbing walls, one to push against it.
                Yard.Snow.MakeForTest(new Vector3(LabLayout.WallFrontX - 0.9f, 0f, LabLayout.WallZ[1]), 0f, PieceKind.Pawn, false, 0.36f);
                Put(new Vector3(LabLayout.WallFrontX - 1.8f, 0f, LabLayout.WallZ[1]), 90f);
                Look(90f, 14f);
            });
            Add("snowman: one pushed against a wall", 0.6f, () => { YardSnow.KeyForTest = true; high = 0f; began = 0f; });
            Add("snowman: it stays down there", 0f, () =>
            {
                var b = Rolled();
                Check("SM21 pushed against a wall it does not climb it, and stays in the hands", high < 0.03f && b.id != 0 && b.at.x + b.r0 > LabLayout.WallFrontX - 0.05f && Pawn.State == PawnState.Active,
                      Told(b) + ", at most " + M(high * 100f) + " cm off the floor, the pawn " + Pawn.State + " at " + V(Pawn.Hips.position));
                YardSnow.KeyForTest = false;
                Yard.Snow.ClearBigs();
            }, () =>
            {
                if (Pawn.Snow.Hands.Phase == SnowPhase.Rolling) { Keys(Vector3.right); if (began == 0f) began = Time.time; }
                var b = Rolled();
                if (b.id != 0) high = Mathf.Max(high, b.at.y - b.r0);
                return began > 0f && Time.time - began > 1.8f;
            }, 6f);

            // One of two whose head is knocked off and put back by the same pawn.
            Add("snowman: one of two", 0.5f, () =>
            {
                Yard.Snow.MakeForTest(new Vector3(6f, 0f, 7.6f), 90f, PieceKind.Pawn, false, 0.34f, 0.27f);
                Put(new Vector3(9.4f, 0f, 7.6f), 270f);
                Look(270f, 14f);
                heads = Yard.Snow.HeadsOff;
                threw = Yard.Snow.SnowmenThrew;
                next = Time.time + 0.4f;
            });
            Add("snowman: its head knocked off that one", 0f, () => { }, () =>
            {
                var man = Snowman();
                if (Yard.Snow.HeadsOff > heads || man.count < 2) return Yard.Snow.HeadsOff > heads;
                Vector3 head = TopOf(man);
                if (Time.time >= next) { next = Time.time + 0.3f; Yard.Snow.ThrowForTest(Pawn, head + new Vector3(2f, 0.3f, 0.3f), head); }
                return false;
            }, 5f);
            Add("snowman: two loose ones", 1.8f, () =>
            {
                // The one that came off is the smaller.
                var both = Bigs().OrderBy(one => one.r0).ToList();
                BigNet a = both.FirstOrDefault(), b = both.LastOrDefault();
                Check("SM23 what is left of one of two is a ball, and throws nothing", Yard.Snow.Bigs == 2 && Yard.Snow.Snowmen == 0 && a.id != b.id && Yard.Snow.SnowmenThrew == threw,
                      Told(a) + " and " + Told(b) + ", " + (Yard.Snow.SnowmenThrew - threw) + " thrown");
                Vector3 way = Flat(b.at - a.at).normalized;
                Put(new Vector3(a.at.x, 0f, a.at.z) - way * (a.r0 + 0.45f), Yaw(way));
                Look(Yaw(way), 14f);
                from = b.at;
            });
            Add("snowman: that head taken hold of", 0.6f, () => YardSnow.KeyForTest = true);
            Add("snowman: that head put back", 0f, () => { began = Time.time; threw = Yard.Snow.SnowmenThrew; }, () =>
            {
                if (Pawn.Snow.Hands.Phase == SnowPhase.Rolling) Keys(Flat(from - Pawn.Hips.position).normalized);
                return Snowman().count == 2;
            }, 8f);
            Add("snowman: it has not forgotten", 0f, () =>
            {
                took = Time.time - began;
                Check("SM23b put together again it throws one at whoever knocked its head off, not before it has a face", Yard.Snow.SnowmenThrew == threw + 1 && took > 0.8f && Yard.Snow.SnowmenDressed == 1,
                      (Yard.Snow.SnowmenThrew - threw) + " thrown after " + M(took) + " s, " + Yard.Snow.SnowmenDressed + " dressed");
                YardSnow.KeyForTest = false;
            }, () => Yard.Snow.SnowmenThrew > threw, 4f);
            Add("snowman: that one gone", 0.8f, () => Yard.Snow.ClearBigs());

            // Head first into the snow, where nobody has been yet.
            Add("snowman: at a drift nobody has trodden", 0.2f, () => { Put(new Vector3(9.7f, 0f, 9.5f), 270f); Look(270f, 14f); });
            Add("snowman: a run up", 0.8f, () => { count = Yard.Snow.Flopped; notes = Yard.Snow.Tracks; hits = Yard.Snow.MarksOn(Pawn.skin); });
            Add("snowman: down in the snow", 0.1f, () =>
            {
                Vector3 at = Pawn.Hips.position;
                Picture("115_snow_flop", at + new Vector3(-0.5f, 0.6f, -2.3f), at + Vector3.up * 0.1f, 46f);
            }, () =>
            {
                if (Yard.Snow.Flopped > count) return true;
                Keys(west, sprint: true, click: !Pawn.Diving && Pawn.Hips.position.x < 8.4f);
                return false;
            }, 5f);
            Add("snowman: up again", 0.5f, () =>
            {
                Check("SM22 whoever dives into the snow goes into it: a cloud, once, some of it on its head, and a hollow where it lay", Yard.Snow.Flopped == count + 1 && Yard.Snow.MarksOn(Pawn.skin) > hits && Yard.Snow.Tracks > notes + 20,
                      (Yard.Snow.Flopped - count) + " clouds, " + (Yard.Snow.MarksOn(Pawn.skin) - hits) + " splashes on it, " + (Yard.Snow.Tracks - notes) + " corners pressed, the pawn " + Pawn.State + " at " + V(Pawn.Hips.position));
                Vector3 at = Pawn.Hips.position;
                Picture("116_snow_flop_print", at + new Vector3(-1.5f, 0.85f, -1.5f), at + new Vector3(0.2f, 0.1f, 0f), 46f);
            }, () => Pawn.State == PawnState.Active && !Pawn.Diving, 5f);

            // Along the big keyboard.
            Add("snowman: one rolls along the big keyboard", 0f, () =>
            {
                notes = Yard.Piano.NotesPlayed;
                Vector3 low = Yard.Piano.KeyCentre(0), way = (Yard.Piano.KeyCentre(24) - low).normalized;
                var body = Yard.Snow.MakeForTest(low, 0f, PieceKind.Pawn, false, 0.3f);
                body.linearVelocity = way * 5f;
                body.angularVelocity = Vector3.Cross(Vector3.up, way) * (5f / 0.3f);
            });
            Add("snowman: half way along it", 0f, () =>
            {
                Check("SM16 one rolled over the big keyboard plays it, key by key", Yard.Piano.NotesPlayed - notes >= 5 && Yard.Piano.NotesPlayed - notes <= 8 && Yard.Piano.LastKey >= 9,
                      (Yard.Piano.NotesPlayed - notes) + " notes, the last key " + Yard.Piano.LastKey);
                Vector3 at = Lying().at;
                Picture("113_snowman_on_the_keys", at + new Vector3(-3f, 1.5f, -1.8f), at + new Vector3(0f, -0.1f, -0.9f), 50f);
                Yard.Snow.ClearBigs();
            }, () => Yard.Piano.NotesPlayed > notes && Yard.Piano.LastKey >= 9, 3f);

            // A bot does it all by itself, and minds if somebody spoils it.
            Add("snowman: a bot set to it", 0f, () =>
            {
                Put(new Vector3(12.4f, 0f, 3.4f), 300f);
                built = Yard.Bots.Built;
                began = Time.time;
                Yard.Bots.PinForTest(0, new Vector3(8f, 0.3f, 5.2f), 300f, 0f);
                Yard.Bots.BuildForTest(0, 3);
            });
            Add("snowman: the bot rolls one", 0f, () =>
            {
                Vector3 at = Bot().Hips.position;
                Picture("114_snowman_bot_rolls", at + new Vector3(1.7f, 0.9f, -2.2f), at + Bot().Facing * 0.3f, 46f);
            }, () => Yard.Snow.RolledBy(Bot()) != 0 && Rolled().r0 > 0.32f, 20f);
            Add("snowman: the bot is done", 1f, () =>
            {
                Check("SM17 a bot builds one of three by itself, on the floor", Yard.Bots.Built == built + 1 && Yard.Snow.Snowmen == 1 && Yard.Snow.Bigs == 1 && Snowman().count == 3 && Mathf.Abs(Snowman().at.y - Snowman().r0) < 0.015f,
                      Yard.Snow.Bigs + " big ones, the snowman " + Told(Snowman()) + " after " + M(Time.time - began) + " s, the bot " + Bot().Snow.Hands.Phase + " at " + V(Bot().Hips.position));
            }, () => Yard.Bots.Built > built, 50f);
            Add("snowman: the bot before it", 1f, () =>
            {
                Vector3 man = Snowman().at, to = Flat(Bot().Hips.position - man).normalized;
                Picture("114_snowman_bot_done", man + to * 1.6f + Vector3.Cross(Vector3.up, to) * 3.2f + Vector3.up * 1f, man + to * 0.5f + Vector3.up * 0.55f, 48f);
                heads = Yard.Snow.HeadsOff;
                next = 0f;
            });
            Add("snowman: its head knocked off", 0.1f, () =>
                Check("SM18 whoever knocks the head off a bot's snowman has the bot to deal with", Yard.Snow.HeadsOff == heads + 1 && Yard.Bots.OwesForTest(0) >= 2, (Yard.Snow.HeadsOff - heads) + " heads, " + Yard.Bots.OwesForTest(0) + " balls owed"), () =>
            {
                var man = Snowman();
                if (Yard.Snow.HeadsOff > heads || man.count < 3) return Yard.Snow.HeadsOff > heads;
                Vector3 head = TopOf(man), side = Vector3.Cross(Vector3.up, Flat(Bot().Hips.position - man.at).normalized);
                if (Time.time >= next) { next = Time.time + 0.3f; Yard.Snow.ThrowForTest(Pawn, head + side * 2.2f + Vector3.up * 0.3f, head); }
                return false;
            }, 5f);
            Add("snowman: over", 0.4f, () =>
            {
                Yard.Bots.BuildForTest(0, 0);   // (it would mend the one it lost, in the middle of the online steps)
                Yard.Snow.ClearBigs();
                for (int i = 0; i < Yard.Bots.Count; i++) Yard.Bots.PinForTest(i, PracticeYardLayout.BotHomes[i % PracticeYardLayout.BotHomes.Length] + Vector3.up * 0.1f, 0f, 0f);
                Put(new Vector3(10f, 0.5f, 9.5f), 180f);
            });
        }

        // ------------------------------------------------------------------ online

        static void AddSnowmanPacketSteps()
        {
            Add("the online yard: the packets of the big snowballs", 0f, () =>
            {
                var sent = new List<BigNet>
                {
                    new BigNet { id = 7, count = 1, held = true, r0 = 0.31f, at = new Vector3(4.25f, 0.31f, 7.6f), turn = Quaternion.Euler(20f, 130f, -40f) },
                    new BigNet { id = 65000, last = 8, count = 3, hits = 2, black = true, piece = PieceKind.Knight, r0 = 0.4f, r1 = 0.32f, r2 = 0.25f, at = new Vector3(-22.5f, 0.4f, 8.1f), turn = Quaternion.Euler(0f, 215f, 0f) },
                };
                var got = new List<BigNet>();
                byte[] bytes = (byte[])YardWire.Big(42, 555, sent).Clone();
                bool read = YardWire.ReadBig(bytes, 42, out uint at, got) && got.Count == 2;
                bool same = read && at == 555 && got[0].id == 7 && got[0].count == 1 && got[0].held && !got[0].black && got[1].id == 65000 && got[1].last == 8 && got[1].count == 3 && got[1].hits == 2 && got[1].black && !got[1].held
                            && got[1].piece == PieceKind.Knight;
                for (int i = 0; same && i < 2; i++)
                    same = (got[i].at - sent[i].at).magnitude < 0.003f && Quaternion.Angle(got[i].turn, sent[i].turn) < 1.5f && Mathf.Abs(got[i].r0 - sent[i].r0) < 0.003f && Mathf.Abs(got[i].r2 - sent[i].r2) < 0.003f;
                Check("SNN10 the big balls and the snowmen come out as they went in, for this room only", same && !YardWire.ReadBig(bytes, 43, out _, got), read ? bytes.Length + " bytes for two" : "not read");
            });
        }

        // The second player heaps up a ball here and rolls it (it is a black queen at the time); it stays there for the tape.
        static void AddNetSnowmanSteps()
        {
            int from = 0;
            float since = 0f, letGo = 0f;
            Vector3 began = Vector3.zero;
            Add("the online yard: the second player at the snow", 0.8f, () => { from = fake.Sent.Count; since = Time.time; letGo = 0f; began = Vector3.zero; },
                () => { Feed(Vector2.zero, 270f, piece: PieceKind.Queen, black: true); return OtherPawn.Snow.Hands.Phase == SnowPhase.Empty; }, 4f);
            Add("the online yard: the second player's big ball", 0f, () =>
            {
                int told = 0;
                float small = 9f, large = 0f;
                bool hands = false;
                var into = new List<BigNet>();
                var people = new List<PersonNet>();
                for (int n = from; n < fake.Sent.Count; n++)
                {
                    var p = fake.Sent[n];
                    if (p.peer != Other) continue;
                    if (YardWire.ReadBig(p.bytes, fake.Match, out _, into))
                    {
                        foreach (var b in into) if (b.held) { told++; small = Mathf.Min(small, b.r0); large = Mathf.Max(large, b.r0); }
                    }
                    else if (YardWire.ReadPeople(p.bytes, fake.Match, out _, people)) foreach (var who in people) hands |= who.id == Other && who.snow == SnowPhase.Rolling;
                }
                var lies = Lying();
                Check("SNN11 its right button held on heaps up a big ball here, which it rolls; and it is told of it all the way", Yard.Snow.Bigs == 1 && lies.id != 0 && told > 10 && hands && large > small + 0.02f && OtherPawn.Snow.Hands.Phase == SnowPhase.Empty,
                      Told(lies) + ", told " + told + " times while it rolled, " + M(small * 100f) + " -> " + M(large * 100f) + " cm");
            }, () =>
            {
                bool rolls = OtherPawn.Snow.Hands.Phase == SnowPhase.Rolling;
                var b = Rolled();
                if (b.id != 0 && began == Vector3.zero) began = b.at;
                bool far = b.id != 0 && Flat(b.at - began).magnitude > 1.6f;
                if (far && letGo == 0f) letGo = Time.time;
                Feed(rolls ? new Vector2(0f, 1f) : Vector2.zero, 270f, piece: PieceKind.Queen, black: true, snow: Time.time - since > 0.3f && letGo == 0f);
                return letGo > 0f && Time.time - letGo > 0.6f;
            }, 10f);
        }

        // On the tape of the second player's flight (PracticeYardValidation.Net.cs), from this second on: this PC's pawn heaps up a
        // ball of its own and rolls it against the one that lies there. How long the tape is (s).
        const float TapeRolls = 4.7f, TapeSeconds = 9.8f;
        static ushort tapeBall;
        static Vector3 tapeBallAt;
        static float tapeRolled;
        static bool tapeMan;

        static void SnowmanForTape(float t)
        {
            if (t < TapeRolls) return;
            var lies = Lying();
            if (t < TapeRolls + 0.1f && lies.id != 0)
            {
                Put(new Vector3(lies.at.x + 3.1f, 0f, lies.at.z), 270f);
                Look(270f, 14f);
            }
            YardSnow.KeyForTest = t > TapeRolls + 0.5f && t < TapeSeconds - 0.8f;
            if (Pawn.Snow.Hands.Phase == SnowPhase.Rolling && lies.id != 0) Keys(Flat(lies.at - Pawn.Hips.position).normalized);
        }

        static void BeginSnowmanReplay()
        {
            tapeBall = 0;
            tapeRolled = 0f;
            tapeMan = Yard.Snow.Snowmen == 1;   // made while the tape ran
        }

        static void WatchSnowmanReplay()
        {
            var b = Rolled();
            if (b.id == 0) return;
            if (b.id != tapeBall) { tapeBall = b.id; tapeBallAt = b.at; }
            tapeRolled = Mathf.Max(tapeRolled, Flat(b.at - tapeBallAt).magnitude);
        }

        static void CheckSnowmanReplay()
        {
            // The newest word on the tape.
            var into = new List<BigNet>();
            var newest = new BigNet();
            foreach (var p in tape) if (YardWire.ReadBig(p.bytes, fake.Match, out _, into)) foreach (var one in into) if (one.count > 1) newest = one;
            var b = Snowman();
            Check("SNN12 with another PC simulating, a ball rolled up onto another one is shown from the packets alone: the ball on its way, and the snowman", tapeMan && tapeRolled > 1f && Yard.Snow.Bigs == 1 && b.count == 2 && b.id == newest.id
                  && (b.at - newest.at).magnitude < 0.02f, "rolled " + M(tapeRolled) + " m before this screen, then " + Told(b) + ", the packets' newest " + Told(newest));
            Picture("113_snowman_online", b.at + new Vector3(1.8f, 0.7f, -1.4f), b.at + Vector3.up * 0.32f, 42f);
        }

        static void CheckSnowmanKept()
        {
            var b = Snowman();
            Check("SNN13 taking over, the snowman still stands where it was drawn", Yard.Snow.Bigs == 1 && b.count == 2, Told(b));
            Yard.Snow.ClearBigs();
        }
    }
}
