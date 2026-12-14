using System.Collections.Generic;
using ChessFight.Gameplay;
using ChessFight.Network;
using ChessFight.ProtectKing;
using UnityEngine;
using SH = ChessFight.Network.StairHallEasyRules;

namespace ChessFight.PawnRush
{
    // R1058 (the user's pick of R1055, 12-12 "이대로 짓기": an easy way only where a beat stays hard once its obstacle
    // stops): the Grand Stair Hall's three such beats, given with the rest of its relief (SectionRelief) on every PC when
    // it sees the mini-game cleared - from the obstacle clock, so every screen shows the same:
    //
    //   4 the floating stones  the bobbing ones settle at their middle height (ObstacleMotion.RestAt) and a small marble
    //                          stone in a gold rim comes up into each of the nine gaps along them (HallSteppingStone) - a
    //                          stone path from the curving stair to the north landing, 0.094 m a step.
    //   5 the jump pad and     the 02 jump pad sinks level with the north landing and throws whoever steps on it to the
    //     the dive gaps        middle of dive landing 1, where a gold pad like it comes up; that one throws to landing 2's,
    //                          where another does the same to landing 3 (CP4) - HallThrowPad, from where each stands.
    //   8 the glass stones     the squares hold and turn gold (GuessBridge.Relieve, called before this) and spread over
    //                          the gaps round them till they are one floor from the dais to the balcony (HallGlassSpread).
    //
    // What R783 laid there instead - the marble deck over the stones, the ramp up from the north landing, the decks over
    // the two dive gaps and down the glass's middle - is gone (ReliefWay.Plan has nothing for the hall). The numbers are
    // StairHallEasyRules' (Core, tested); the places are read off the hall as built.
    public static class HallRelief
    {
        public const string StonesName = "Relief way (hall): stone path", GlassName = "Relief way (hall): gold glass";
        // The hall's jump pad (GrandStairHallBuilder): SectionRelief leaves it on for this to sink and aim.
        public const string JumpPadName = "02 Jump pad";

        // Returns how many ways it opened (0 where the hall's parts are not found).
        public static int Open(PawnRushSection section)
        {
            if (section == null) return 0;
            var content = section.transform.Find(GrandStairHall.ContentName);
            if (content == null) content = section.transform;
            double now = ObstacleClock.Now;
            int ways = 0;
            if (StonePath(content, now) > 0) ways++;
            if (Pads(content, now) > 0) ways++;
            if (Glass(content, now) > 0) ways++;
            return ways;
        }

        // ------------------------------------------------------------------ beat 4: the stone path

        static int StonePath(Transform content, double now)
        {
            var found = new List<KeyValuePair<int, SH.Square>>();
            foreach (var t in content.GetComponentsInChildren<Transform>(true))
            {
                if (!t.name.StartsWith("Floating stone ") || !int.TryParse(t.name.Substring("Floating stone ".Length), out int number)) continue;
                var motion = t.GetComponent<ObstacleMotion>();
                if (motion != null) motion.RestAt(now, 0f, SH.StoneRestSeconds);
                // At rest a bobbing stone is where it was built (its motion's middle).
                Vector3 world = motion != null ? motion.Origin : t.position;
                var box = t.GetComponent<BoxCollider>();
                var scale = t.lossyScale;
                // Course01v4Builder.FloatingPad: a box the size of the pad's square; the bare cylinder (no art) as its square.
                float half = box != null ? box.size.x * Mathf.Abs(scale.x) * .5f : Mathf.Abs(scale.x) * .5f;
                float halfHigh = box != null ? box.size.y * Mathf.Abs(scale.y) * .5f : Mathf.Abs(scale.y);
                float centreUp = box != null ? box.center.y * scale.y : 0f;
                var local = content.InverseTransformPoint(world);
                float yaw = (Quaternion.Inverse(content.rotation) * t.rotation).eulerAngles.y;
                found.Add(new KeyValuePair<int, SH.Square>(number,
                    new SH.Square { X = local.x, Z = local.z, Yaw = yaw, Half = half, Top = local.y + centreUp + halfHigh }));
            }
            if (found.Count == 0) return 0;
            found.Sort((a, b) => a.Key.CompareTo(b.Key));
            var squares = new SH.Square[found.Count];
            for (int i = 0; i < squares.Length; i++) squares[i] = found[i].Value;

            // The curving stair's top end and the north landing's start, where they meet the first and the last stone.
            var path = SH.StonePath(squares, SlabEnd(content, "Curving stair ", true), SlabEnd(content, "North landing ", false), SH.StoneTuck);

            var root = new GameObject(StonesName);
            root.transform.SetParent(content, false);
            var top = Loaded("PR_CalacattaOro", Arena.Lit("M_ReliefMarble", new Color(.95f, .94f, .91f), 0f, .25f));
            var rim = Arena.TrimGold;
            for (int i = 0; i < path.Count; i++)
                HallSteppingStone.Make(root.transform, "Stepping stone " + (i + 1), path[i], now, top, rim);
            return path.Count;
        }

        // The top edge across a walkway slab's end (a CourseBuilder.SlopeBetween cube: its top local y 0.5, its ends local
        // z +-0.5): the last slab named `prefix` N at its far end, or the first at its near end.
        static SH.Edge? SlabEnd(Transform content, string prefix, bool last)
        {
            Transform pick = null;
            int best = last ? int.MinValue : int.MaxValue;
            foreach (var t in content.GetComponentsInChildren<Transform>(true))
            {
                if (!t.name.StartsWith(prefix) || !int.TryParse(t.name.Substring(prefix.Length), out int k)) continue;
                if (last ? k > best : k < best) { best = k; pick = t; }
            }
            if (pick == null) return null;
            float end = last ? .5f : -.5f;
            var a = content.InverseTransformPoint(pick.TransformPoint(new Vector3(-.5f, .5f, end)));
            var b = content.InverseTransformPoint(pick.TransformPoint(new Vector3(.5f, .5f, end)));
            return SH.Ordered(a.x, a.z, b.x, b.z, (a.y + b.y) * .5);
        }

        // ------------------------------------------------------------------ beat 5: the gold jump pads

        static int Pads(Transform content, double now)
        {
            Transform first = null;
            foreach (var t in content.GetComponentsInChildren<Transform>(true))
                if (t.name == JumpPadName && t.GetComponent<ObstacleContext>() != null) { first = t; break; }
            if (first == null) return 0;

            // On the way's middle line (GrandStairHallBuilder's spiral, as built).
            Vector3 Spot(double phi, double y) =>
                GrandStairHallBuilder.HallPolar((float)phi, GrandStairHallBuilder.SpiralRadius((float)phi), (float)y);
            var a = Spot(SH.PadA, SH.LandingTop + SH.PadLift);
            var b = Spot(SH.PadB, SH.LandingTop + SH.PadLift);
            var last = Spot(SH.LastSpot, SH.LandingTop);

            // The 02 pad: the host's ObstacleSurface throw (a fixed one) gives way to one aimed from where each piece stands.
            var surface = first.GetComponentInChildren<ObstacleSurface>(true);
            if (surface != null) surface.enabled = false;
            var model = first.Find("Pad model");
            HallThrowPad.Sink(first.gameObject, content, a, (float)SH.FirstUp, now);

            HallThrowPad.Make(content, "Gold jump pad 1", a, (float)SH.HeadingYaw(SH.PadA), b, (float)SH.PadUp, now, model);
            HallThrowPad.Make(content, "Gold jump pad 2", b, (float)SH.HeadingYaw(SH.PadB), last, (float)SH.PadUp, now, model);
            return 3;
        }

        // ------------------------------------------------------------------ beat 8: the gold glass

        static int Glass(Transform content, double now)
        {
            var bridge = content.GetComponentInChildren<GuessBridge>(true);
            if (bridge == null || bridge.Rows == 0) return 0;
            int rows = bridge.Rows;
            var west = new SH.Pane[rows];
            var east = new SH.Pane[rows];
            float top = float.MinValue, bottom = float.MaxValue;
            for (int r = 0; r < rows; r++)
                if (!PaneOf(content, bridge.LeftAt(r), out west[r], ref top, ref bottom) || !PaneOf(content, bridge.RightAt(r), out east[r], ref top, ref bottom))
                    return 0;
            // The royal dais (round, at the hub) and the balcony's front, as GrandStairHallBuilder puts them (its frame is
            // the content's).
            double daisX = GrandStairHallBuilder.Hub.x, daisZ = GrandStairHallBuilder.Hub.y, radius = GrandStairHallBuilder.DaisRadius;
            double balconyZ = GrandStairHallBuilder.BalconyFront;

            var strips = SH.Spread(west, east, daisX, daisZ, radius, balconyZ);
            var root = new GameObject(GlassName);
            root.transform.SetParent(content, false);
            var gold = bridge.ReliefGlass != null ? bridge.ReliefGlass : Arena.Lit("M_ReliefGoldGlass", new Color(1f, .78f, .22f), .2f, .1f);
            foreach (var strip in strips)
                HallGlassSpread.Make(root.transform, "Gold glass " + (strip.Row + 1) + (strip.Side < 0 ? "L " : "R ") + strip.Kind, strip, top,
                                     top - bottom, now, gold);
            return strips.Count;
        }

        // A square's extent in the content frame: its box collider's corners (whether it is shown or not).
        static bool PaneOf(Transform content, GameObject square, out SH.Pane pane, ref float top, ref float bottom)
        {
            pane = default;
            var box = square != null ? square.GetComponent<BoxCollider>() : null;
            if (box == null) return false;
            float x0 = float.MaxValue, x1 = float.MinValue, z0 = float.MaxValue, z1 = float.MinValue;
            for (int i = 0; i < 8; i++)
            {
                var corner = box.center + Vector3.Scale(box.size * .5f, new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f));
                var p = content.InverseTransformPoint(square.transform.TransformPoint(corner));
                x0 = Mathf.Min(x0, p.x); x1 = Mathf.Max(x1, p.x);
                z0 = Mathf.Min(z0, p.z); z1 = Mathf.Max(z1, p.z);
                top = Mathf.Max(top, p.y); bottom = Mathf.Min(bottom, p.y);
            }
            pane = new SH.Pane { X0 = x0, X1 = x1, Z0 = z0, Z1 = z1 };
            return true;
        }

        static Material Loaded(string path, Material fallback)
        {
            var found = Resources.Load<Material>(path);
            return found != null ? found : fallback;
        }
    }
}
