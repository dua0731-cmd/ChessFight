using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;
using Look = ChessFight.PawnRush.RoyalClockTowerLook;
using T = ChessFight.PawnRush.KingsCabinetTimes;

namespace ChessFight.PawnRush
{
    // The King's cabinet's machines, built (their clock and what they do: KingsCabinetMovers.cs, KingsCabinetBaskets.cs).
    public static partial class KingsCabinetBuilder
    {
        // ------------------------------------------------------------------ ① the numbered belt queue

        // Each line: brass posts at odd x (so the 2 m gates are centred on the even x of the layout), a belt collider over
        // every span that never opens, one over each gate (BeltLine switches it), two velvet belts on each span and a flag
        // on each gate post.
        static void Lines(CourseBuilder b)
        {
            for (int l = 0; l < T.LinesZ.Length; l++)
            {
                float z = T.LinesZ[l];
                var line = new GameObject("KC belt line " + (l + 1));
                line.transform.SetParent(b.parent, false);
                line.transform.localPosition = V(0f, YardY, z);
                var at = line.transform;
                for (float x = T.QueueX0 + 1f; x < T.QueueX1; x += T.PostEvery)
                {
                    YardKit.Cylinder(at, "KC belt post", V(x, T.PostH * .5f, 0f), Vector3.up, T.PostD, T.PostH, Brass, YardKit.Solid.None);
                    YardKit.Ball(at, "KC belt post's knob", V(x, T.PostH + .05f, 0f), .2f, Brass, YardKit.Solid.None);
                }
                var xs = T.GatesX(l);
                var sorted = new List<float>(xs);
                sorted.Sort();
                float from = T.QueueX0;
                void Span(float x0, float x1)
                {
                    if (x1 - x0 < .05f) return;
                    var go = YardKit.Span(at, "KC belts (fixed)", V(x0, 0f, -.1f), V(x1, T.PostH, .1f), Velvet, YardKit.Solid.NoClimb);
                    go.GetComponent<Renderer>().enabled = false;
                    foreach (float y in new[] { T.BeltLow, T.BeltHigh })
                        PictureSpan(at, "KC velvet belt", V(x0, y - .05f, -.03f), V(x1, y + .05f, .03f), Velvet);
                }
                foreach (float gx in sorted)
                {
                    Span(from, gx - T.GateW * .5f);
                    from = gx + T.GateW * .5f;
                }
                Span(from, T.QueueX1);
                var gates = new BoxCollider[xs.Length];
                var belts = new Transform[xs.Length * 2];
                var flags = new Renderer[xs.Length * 2];
                for (int g = 0; g < xs.Length; g++)
                {
                    var gate = YardKit.Span(at, "KC belt gate " + (g + 1), V(xs[g] - T.GateW * .5f + .08f, 0f, -.1f), V(xs[g] + T.GateW * .5f - .08f, T.PostH, .1f),
                                            Velvet, YardKit.Solid.NoClimb);
                    gate.GetComponent<Renderer>().enabled = false;
                    gates[g] = gate.GetComponent<BoxCollider>();
                    for (int k = 0; k < 2; k++)
                    {
                        float y = k == 0 ? T.BeltLow : T.BeltHigh;
                        belts[g * 2 + k] = Picture(at, "KC gate belt", V(xs[g], y, 0f), V(T.GateW, .1f, .06f), Velvet).transform;
                        flags[g * 2 + k] = Picture(at, "KC gate flag", V(xs[g] + (k == 0 ? -1f : 1f) * T.GateW * .5f + .26f, T.PostH + .35f, 0f),
                                                   V(.48f, .32f, .03f), Look.Comb).GetComponent<Renderer>();
                    }
                }
                line.AddComponent<BeltLine>().Configure(l, gates, belts, flags, Look.Rest, Look.Comb);
            }
            // The number board over the counter (its hand ticks a click of the belt queue) and its bell.
            var board = b.Group("KC number board");
            YardKit.Cylinder(board, "KC number board's dial", V(0f, CounterH + 1.8f, CounterZ0 - .3f), Vector3.forward, 3f, .15f, Look.Dial, YardKit.Solid.None);
            var hand = new GameObject("KC number board's hand").transform;
            hand.SetParent(board, false);
            hand.localPosition = V(0f, CounterH + 1.8f, CounterZ0 - .42f);
            Picture(hand, "KC hand", V(0f, .6f, 0f), V(.14f, 1.2f, .04f), Iron);
            YardKit.Ball(board, "KC number board's bell", V(2.2f, CounterH + 3.1f, CounterZ0 - .3f), .7f, Brass, YardKit.Solid.None);
            board.gameObject.AddComponent<NumberBoard>().Configure(hand);
        }

        // ------------------------------------------------------------------ ② the counter hatches

        // Each hatch: a shutter on the yard face of the counter wall (purple: it moves), the cam on the shaft under the eave
        // and the rod between them. The shaft and the cams are pictures.
        static void Hatches(CourseBuilder b)
        {
            float camY = CounterH - .7f, camZ = CounterZ0 - .9f;
            YardKit.Cylinder(b.Group("KC cam shaft"), "KC cam shaft", V(0f, camY, camZ), Vector3.right, .3f, YardX1 - YardX0, Iron, YardKit.Solid.None);
            for (int i = 0; i < T.Hatches; i++)
            {
                float hx = T.HatchX(i);
                Vector3 hole = V(hx, T.HatchSill + T.HatchH * .5f, (CounterZ0 + CounterZ1) * .5f);
                var shutter = YardKit.Box(b.parent, "KC hatch " + (i + 1), V(hx, hole.y, CounterZ0 - .06f), V(T.HatchW + .2f, T.HatchH + .1f, .1f),
                                          Look.Mover, YardKit.Solid.NoClimb);
                var cam = new GameObject("KC cam " + (i + 1)).transform;
                cam.SetParent(b.parent, false);
                cam.localPosition = V(hx, camY, camZ);
                Picture(cam, "KC cam lobe", V(0f, -.28f, 0f), V(.12f, .5f, .32f), Iron);
                var rod = Picture(b.parent, "KC hatch rod " + (i + 1), V(hx, (hole.y + camY) * .5f, CounterZ0 - .12f), V(.06f, 1f, .06f), Iron).transform;
                shutter.AddComponent<CounterHatch>().Configure(i, cam, rod, hole, camY - .3f);
            }
        }

        // ------------------------------------------------------------------ ③ the sorting flip boards

        // Each board: the turntable (this body: a disc flush with the floor) with the sprung board on it, the board's top
        // plank (the flap, a picture that kicks up at a snap) with its arrow, and the re-sort bin behind it (orange inside:
        // climbed out of).
        // Which way each bin's label faces: to whoever comes to its board (0 read coming from -z, -90 from +x).
        // Structure B (R1126): the boards stand on the reception floor and on the fan's two steps (T.BoardAt's heights), and
        // so do their bins.
        static readonly float[] BinSignYaw = { 0f, 0f, -90f };

        static void Boards(CourseBuilder b)
        {
            for (int k = 0; k < T.BoardAt.Length; k++)
            {
                Vector3 at = T.BoardAt[k];
                var turn = Quaternion.Euler(0f, T.BoardYaw[k], 0f);
                var table = new GameObject("KC flip board " + (k + 1));
                table.transform.SetParent(b.parent, false);
                table.transform.localPosition = at;
                table.transform.localRotation = turn;
                var t = table.transform;
                YardKit.Cylinder(t, "KC turntable", V(0f, .02f, 0f), Vector3.up, T.TableD, .04f, Iron, YardKit.Solid.Solid);
                // The sprung board (wood) under its top plank; its collider reaches the plank's top (the plank is a picture
                // that kicks up at a snap).
                var sprung = YardKit.Box(t, "KC sprung board", V(0f, (T.BoardTop - .06f + .04f) * .5f, 0f), V(T.BoardW, T.BoardTop - .1f, T.BoardD), Wood, YardKit.Solid.NoClimb);
                var sprungBox = sprung.GetComponent<BoxCollider>();
                float boardH = T.BoardTop - .1f;
                sprungBox.size = V(1f, (boardH + .06f) / boardH, 1f);
                sprungBox.center = V(0f, .03f / boardH, 0f);
                var flap = new GameObject("KC board flap").transform;
                flap.SetParent(t, false);
                flap.localPosition = V(0f, T.BoardTop - .06f, -T.BoardD * .5f);
                Picture(flap, "KC board plank", V(0f, .03f, T.BoardD * .5f), V(T.BoardW, .06f, T.BoardD), Look.Mover);
                var arrows = new List<Renderer>();
                foreach (float s in new[] { -1f, 1f })
                {
                    var arm = Quaternion.Euler(0f, s * 40f, 0f);
                    arrows.Add(Picture(flap, "KC board arrow", V(0f, .07f, T.BoardD * .5f + .1f) - arm * V(0f, 0f, .35f), V(.18f, .02f, .8f), Look.Rest, arm).GetComponent<Renderer>());
                }
                // The latch's chain up to the shaft 9 m over the board (it cocks the board again while the table turns).
                Picture(t, "KC latch chain", V(0f, (T.BoardTop + 9f) * .5f, -T.BoardD * .5f), V(.05f, 9f - T.BoardTop, .05f), Iron);
                // The re-sort bin behind the board (local -z), its walls 1.5 m: it is climbed out of over its two sides, orange
                // and BinRim thick (the climb tops out where the climber's probe, 0.4 m past the face, finds the wall's top).
                // Its back and its front (2.5 cm off the turntable) are thin and grey: nothing to top out on there.
                Vector3 bin = at + turn * V(0f, 0f, -(T.BinNear + T.BinFar) * .5f);
                float half = (T.BinFar - T.BinNear) * .5f;
                var bins = new GameObject("KC re-sort bin " + (k + 1)).transform;
                bins.SetParent(b.parent, false);
                bins.localPosition = V(bin.x, at.y, bin.z);
                bins.localRotation = turn;
                float inZ = half - T.BinWall * .5f, inX = T.BinHalf - T.BinWall * .5f, outX = inX + T.BinRim, endZ = inZ + T.BinWall;
                YardKit.Span(bins, "KC bin wall (back)", V(-inX, 0f, -endZ), V(inX, T.BinH, -inZ), Look.NoClimb, YardKit.Solid.NoClimb);
                YardKit.Span(bins, "KC bin wall (front)", V(-inX, 0f, inZ), V(inX, T.BinH, endZ), Look.NoClimb, YardKit.Solid.NoClimb);
                YardKit.Span(bins, "KC bin wall (west side)", V(-outX, 0f, -endZ), V(-inX, T.BinH, endZ), Look.Climb);
                YardKit.Span(bins, "KC bin wall (east side)", V(inX, 0f, -endZ), V(outX, T.BinH, endZ), Look.Climb);
                Look.Sign(b.parent, "재분류 통", V(bin.x, at.y + T.BinH + .6f, bin.z), .6f, BinSignYaw[k]);
                table.AddComponent<FlipBoard>().Configure(k, flap, arrows.ToArray(), Look.Rest, Look.Comb, T.LandAt[k], V(bin.x, at.y, bin.z), T.FlingTop[k]);
            }
        }

        // ------------------------------------------------------------------ ④ the ink cart, the fresh ink and the loft wall

        static void Ink(CourseBuilder b)
        {
            var at = b.Group("KC ink cart rail");
            for (int i = 1; i < T.InkRail.Length; i++)
            {
                Vector2 a = T.InkRail[i - 1], c = T.InkRail[i];
                Vector3 mid = V((a.x + c.x) * .5f, T.RailY + .1f, (a.y + c.y) * .5f), d = V(c.x - a.x, 0f, c.y - a.y);
                Picture(at, "KC rail", mid, V(.2f, .2f, d.magnitude + .2f), Iron, Quaternion.LookRotation(d.normalized, Vector3.up));
            }
            // The tank at the east end of the scribes' desks, by the rail's start.
            YardKit.Cylinder(at, "KC ink tank", V(InkTankX, LoftY + 1.6f, InkTankZ), Vector3.up, 2f, 3.2f, InkWet, YardKit.Solid.NoClimb);
            // The cart: a hanger on the rail and the ink tub that tips forward at the wall end.
            var cart = new GameObject("KC ink cart").transform;
            cart.SetParent(b.parent, false);
            Picture(cart, "KC cart hanger", V(0f, -.3f, 0f), V(.12f, .6f, .5f), Iron);
            var tank = new GameObject("KC cart tub").transform;
            tank.SetParent(cart, false);
            tank.localPosition = V(0f, -.6f, .3f);
            Picture(tank, "KC cart tub", V(0f, -.5f, -.3f), V(1.4f, 1f, 1.6f), Look.Mover);
            Picture(tank, "KC cart's ink", V(0f, -.02f, -.3f), V(1.2f, .04f, 1.4f), InkWet);
            // The fresh ink: a patch per metre along the rail, shown while it is wet.
            var patches = new Renderer[Mathf.CeilToInt(T.InkLen)];
            var ink = b.Group("KC fresh ink");
            for (int k = 0; k < patches.Length; k++)
            {
                Vector2 p = T.RailPoint(Mathf.Min(k + .5f, T.InkLen), out Vector2 along);
                patches[k] = Picture(ink, "KC fresh ink", V(p.x, LoftY + .012f, p.y), V(T.InkHalf * 2f, .02f, 1.05f), InkWet,
                                     Quaternion.LookRotation(V(along.x, 0f, along.y), Vector3.up)).GetComponent<Renderer>();
            }
            var works = new GameObject("KC ink cart works");
            works.transform.SetParent(b.parent, false);
            works.AddComponent<InkCart>().Configure(cart, tank, patches, V(ScribeX0, LoftY - .2f, ScribeZ0), V(ScribeX1, LoftY + 2.2f, ScribeZ1));

            // The ink wall: six columns of boards on the east face of the wall at the floor's west end (the whole 9 m of its
            // width), held until inked. LoftWall works in its own frame - the wall's first column at its x 0, the climber's
            // side its -z - so the wall, its blotter and its works are built in a frame turned to face east: its +x is the
            // cabinet's north, its -z the cabinet's east (R1126; the wall was the scriptorium loft's south face).
            var frame = b.Group("KC ink wall (its own frame: +x north along the wall, -z east out of its face)");
            frame.localPosition = V(InkWallX, 0f, ScribeZ0);
            frame.localRotation = Quaternion.Euler(0f, 270f, 0f);
            var marks = new NoClimbSurface[T.WallCols];
            var faces = new Renderer[T.WallCols];
            for (int c = 0; c < T.WallCols; c++)
            {
                float x0 = c * T.ColW;
                var col = YardKit.Span(frame, "KC ink wall boards " + (c + 1), V(x0 + .02f, LoftY, -.15f), V(x0 + T.ColW - .02f, UpperY, 0f),
                                       Look.Climb, YardKit.Solid.Solid);
                marks[c] = col.AddComponent<NoClimbSurface>();
                marks[c].enabled = false;
                faces[c] = col.GetComponent<Renderer>();
            }
            float wide = T.WallCols * T.ColW;
            var blot = b.Group("KC blotter", frame);
            PictureSpan(blot, "KC blotter rail", V(0f, UpperY + 1.55f, -.45f), V(wide, UpperY + 1.65f, -.35f), Iron);
            var blotter = Picture(blot, "KC blotter (felt)", V(wide * .5f, UpperY + 1.2f, -.4f), V(T.ColW - .2f, .5f, .2f), Felt).transform;
            var wall = new GameObject("KC ink wall works");
            wall.transform.SetParent(frame, false);
            wall.AddComponent<LoftWall>().Configure(marks, faces, Look.Climb, InkWet, blotter, 0f, -.15f, LoftY, UpperY);
        }

        // ------------------------------------------------------------------ ⑤ the notice-scroll reels

        // Structure B (R1126): the reels stand on the partition's top (13.2 m) and let their scrolls down over the east end
        // of the ministers' gallery. They, their rods and their works are built with R1111's numbers (T.ReelX, T.ReelZ,
        // BenchZ0, T.BenchLandZ) in a frame of their own, turned so that its +z is the cabinet's east: NoticeReel throws
        // along its parent's z, and the bots stand in under a rod in the rods' parent's frame (SmartBot.Cabinet).
        static void Reels(CourseBuilder b)
        {
            var cabinet = b.parent;
            var frame = b.Group("KC reels (their own frame: +z east onto the partition's top, +x south)");
            frame.localPosition = ReelFrameAt;
            frame.localRotation = Quaternion.Euler(0f, 90f, 0f);
            b.parent = frame;
            // Each reel on an arm out from the partition's edge, over the gallery: the scroll hangs straight from its drum.
            float drumY = BenchY + 2.4f, drumZ = T.ReelZ;
            for (int i = 0; i < T.ReelX.Length; i++)
            {
                float x = T.ReelX[i];
                var deco = b.Group("KC reel " + (i + 1));
                YardKit.Cylinder(deco, "KC reel drum", V(x, drumY, drumZ), Vector3.right, .5f, 1.1f, Wood, YardKit.Solid.None);
                var ratchet = YardKit.Cylinder(deco, "KC reel ratchet", V(x + .6f, drumY, drumZ), Vector3.right, .7f, .08f, Iron, YardKit.Solid.None);
                PictureSpan(deco, "KC reel post", V(x + .62f, BenchY, BenchZ0 + .1f), V(x + .72f, drumY + .2f, BenchZ0 + .3f), Iron);
                PictureSpan(deco, "KC reel arm", V(x + .62f, drumY + .1f, drumZ - .05f), V(x + .72f, drumY + .2f, BenchZ0 + .3f), Iron);
                var scroll = Picture(b.parent, "KC notice scroll " + (i + 1), V(x, drumY - 1f, T.ReelZ), V(T.RodL - .1f, 1f, .02f), Parchment).transform;
                var rod = new GameObject("KC scroll rod " + (i + 1));
                rod.transform.SetParent(b.parent, false);
                rod.transform.localPosition = V(x, UpperY + T.ReelTop, T.ReelZ);
                YardKit.Cylinder(rod.transform, "KC scroll rod (held)", Vector3.zero, Vector3.right, T.RodD, T.RodL, Look.Climb, YardKit.Solid.GrabOnly);
                foreach (float s in new[] { -1f, 1f })
                    YardKit.Ball(rod.transform, "KC rod weight", V(s * (T.RodL * .5f + .08f), 0f, 0f), .22f, Brass, YardKit.Solid.None);
                rod.AddComponent<NoticeReel>().Configure(i, scroll, new[] { ratchet.GetComponent<Renderer>() }, Iron, Look.Comb, drumY - .25f, BenchY, T.BenchLandZ);
            }
            b.parent = cabinet;
        }

        // ------------------------------------------------------------------ ⑥ the department baskets

        public static readonly float[] LedgePlankZ = { 93.5f, 96f, 98.5f, 101f };
        public static readonly float[] SillPlankX = { 22.5f, 25f, 27.5f };
        public const float PlankW = 1.5f, PlankL = 2f, PlankT = .2f, BasketGap = .1f;
        // Where the right basket of each place ends (its floor's middle), and the wrong offices' windows.
        public static readonly Vector3[] RightWindows = { new Vector3(SillX0 - BasketGap - DepartmentBasket.Size * .5f, SillY, 95.5f), new Vector3(25f, KingY, KingZ0 - BasketGap - DepartmentBasket.Size * .5f) };
        public static readonly Vector3[] WrongFromLedge =
        {
            new Vector3(7f, SillY, WellZ0 + WellWall + BasketGap + DepartmentBasket.Size * .5f), new Vector3(16f, SillY, WellZ0 + WellWall + BasketGap + DepartmentBasket.Size * .5f),
            new Vector3(WellX1 - BasketGap - DepartmentBasket.Size * .5f, SillY, 91f),
        };
        public static readonly Vector3[] WrongFromSill =
        {
            new Vector3(WellX1 - BasketGap - DepartmentBasket.Size * .5f, KingY, 96f), new Vector3(WellX1 - BasketGap - DepartmentBasket.Size * .5f, KingY, 101f),
        };
        static readonly string[] Offices = { "재무청", "의전청", "병기청", "비서실", "국새실" };

        static void Baskets(CourseBuilder b)
        {
            var all = new List<DepartmentBasket>();
            var planks = b.Group("KC basket planks");
            for (int k = 0; k < LedgePlankZ.Length; k++)
            {
                float z = LedgePlankZ[k];
                Deck(b, "KC ledge plank " + (k + 1), LedgeX1, LedgeX1 + PlankL, z - PlankW * .5f, z + PlankW * .5f, BenchY, PlankT, Wood);
                all.Add(Basket(b, all.Count, 0, V(LedgeX1 + PlankL + BasketGap + DepartmentBasket.Size * .5f, BenchY, z), true));
            }
            for (int k = 0; k < SillPlankX.Length; k++)
            {
                float x = SillPlankX[k];
                Deck(b, "KC sill plank " + (k + 1), x - PlankW * .5f, x + PlankW * .5f, SillZ1, SillZ1 + PlankL, SillY, PlankT, Wood);
                all.Add(Basket(b, all.Count, 1, V(x, SillY, SillZ1 + PlankL + BasketGap + DepartmentBasket.Size * .5f), false));
            }
            // The wrong offices' windows (pictures) and the right ones' hatches.
            var at = b.Group("KC office windows");
            int n = 0;
            foreach (var w in WrongFromLedge) Window(at, w, Offices[n++]);
            foreach (var w in WrongFromSill) Window(at, w, Offices[n++]);
            Look.Sign(at, "결재 → 국왕의 방", V(25f, KingY + 2.6f, KingZ0 + .2f), .55f);
            var owner = new GameObject("KC department baskets");
            owner.transform.SetParent(b.parent, false);
            owner.AddComponent<DepartmentBaskets>().Configure(all.ToArray(), RightWindows, WrongFromLedge, WrongFromSill);
        }

        // An office's window in the well's wall by a basket's end (its floor's middle `at`): a dark opening and its name.
        static void Window(Transform parent, Vector3 at, string office)
        {
            bool east = at.x > WellX1 - 2f;
            Vector3 face = east ? V(WellX1 - .02f, at.y + 1.3f, at.z) : V(at.x, at.y + 1.3f, WellZ0 + WellWall + .02f);
            Picture(parent, "KC office window", face, east ? V(.04f, 2.6f, 2f) : V(2f, 2.6f, .04f), YardKit.Glass);
            Look.Sign(parent, office, face + V(0f, 1.8f, 0f) + (east ? V(-.1f, 0f, 0f) : V(0f, 0f, .1f)), .5f, east ? 90f : 180f);
        }

        // A basket at the end of its plank (its floor's middle `home`), the open sides along the way in and out: east-west
        // for the ledge's (`acrossX`), north-south for the sill's. Its pulley and flag hang over its plank.
        static DepartmentBasket Basket(CourseBuilder b, int index, int place, Vector3 home, bool acrossX)
        {
            const float S = DepartmentBasket.Size, R = DepartmentBasket.Rim, F = DepartmentBasket.Floor;
            var go = new GameObject("KC department basket " + (index + 1));
            go.transform.SetParent(b.parent, false);
            go.transform.localPosition = home;
            var t = go.transform;
            var floor = YardKit.Box(t, "KC basket floor", V(0f, -F * .5f, 0f), V(S, F, S), Wood, YardKit.Solid.NoClimb);
            floor.AddComponent<CourseFloor>();
            foreach (float s in new[] { -1f, 1f })
            {
                Vector3 c = acrossX ? V(0f, R * .5f, s * (S * .5f - .04f)) : V(s * (S * .5f - .04f), R * .5f, 0f);
                YardKit.Box(t, "KC basket side", c, acrossX ? V(S, R, .08f) : V(.08f, R, S), Look.Mover, YardKit.Solid.NoClimb);
            }
            var plate = Picture(t, "KC approval plate (gold)", acrossX ? V(0f, R * .6f, S * .5f + .02f) : V(S * .5f + .02f, R * .6f, 0f),
                                acrossX ? V(.7f, .4f, .03f) : V(.03f, .4f, .7f), Brass).GetComponent<Renderer>();
            plate.enabled = false;
            var rope = YardKit.Cylinder(b.parent, "KC basket rope " + (index + 1), home + V(0f, (DepartmentBasket.RopeTop - home.y) * .5f, 0f), Vector3.up, .05f,
                                        DepartmentBasket.RopeTop - home.y, Iron, YardKit.Solid.None).GetComponent<Renderer>();
            // The pulley over the plank and the red 'rejected' flag on it (shown once the basket has tipped someone out).
            var pulley = b.Group("KC basket pulley " + (index + 1));
            YardKit.Cylinder(pulley, "KC pulley wheel", home + V(0f, 3.2f, 0f), acrossX ? Vector3.forward : Vector3.right, .7f, .12f, Iron, YardKit.Solid.None);
            var flag = Picture(pulley, "KC rejected flag", home + V(0f, 2.6f, 0f) + (acrossX ? V(-.45f, 0f, 0f) : V(0f, 0f, -.45f)),
                               acrossX ? V(.6f, .4f, .03f) : V(.03f, .4f, .6f), Look.Comb).GetComponent<Renderer>();
            flag.enabled = false;
            Look.Sign(pulley, (index + 1).ToString(), home + V(0f, 3.9f, 0f), .6f, acrossX ? 90f : 0f);
            var basket = go.AddComponent<DepartmentBasket>();
            basket.Configure(index, place, floor.GetComponent<Collider>(), plate, flag, rope, Iron, Brass, home);
            return basket;
        }
    }
}
