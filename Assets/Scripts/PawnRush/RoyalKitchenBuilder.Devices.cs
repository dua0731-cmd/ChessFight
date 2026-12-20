using ChessFight.Gameplay;
using UnityEngine;
using Look = ChessFight.PawnRush.RoyalClockTowerLook;
using T = ChessFight.PawnRush.RoyalKitchenTimes;

namespace ChessFight.PawnRush
{
    // The kitchen's devices, built at their reference poses (RoyalKitchenMovers moves them on the clock; RoyalKitchenRoasts
    // keeps the mantel's roasts).
    public static partial class RoyalKitchenBuilder
    {
        // ------------------------------------------------------------------ ① the plate racks

        static void Racks(CourseBuilder b)
        {
            var g = b.Group("RK plate racks");
            int n = 3 * 2;
            var colliders = new Collider[n];
            var pictures = new Transform[n];
            var plates = new Renderer[n * T.HandfulPlates];
            var falls = new Transform[n];
            var fallen = new Renderer[n * T.HandfulPlates];
            var shards = new Renderer[n * T.HandfulPlates * T.Shards];
            var baskets = new Transform[n];
            var ropes = new Transform[n];
            var hooks = new Transform[n];
            var sheaves = new Transform[n];
            for (int r = 0; r < 3; r++)
            {
                float top = TierY[r], z1 = T.RackZ[r], z0 = z1 - T.Plate, zm = (z0 + z1) * .5f;
                Picture(g, "RK rack base " + (r + 1), V((LaneX0 + LaneX1) * .5f, top + .08f, zm), V(LaneX1 - LaneX0, .16f, T.Plate + .1f), Wood);
                // R1076: the shelf between the two rows (left open over the gap places: the washer takes both rows) and the rack's
                // top rail; pictures, the rack's colliders hold.
                float[] solid = { LaneX0, T.GapX[0] - T.GapW * .5f, T.GapX[0] + T.GapW * .5f, T.GapX[1] - T.GapW * .5f, T.GapX[1] + T.GapW * .5f, LaneX1 };
                for (int s = 0; s < solid.Length; s += 2)
                    Picture(g, "RK rack shelf " + (r + 1), V((solid[s] + solid[s + 1]) * .5f, top + T.Plate + T.RackShelf * .5f, zm), V(solid[s + 1] - solid[s], T.RackShelf, T.Plate + .1f), Wood);
                Picture(g, "RK rack top rail " + (r + 1), V((LaneX0 + LaneX1) * .5f, top + T.RackH + .06f, zm), V(LaneX1 - LaneX0, .12f, .12f), Wood);
                // R1077: over rows 2 and 3, the dresser's front board up to the rack above's top - the tier a cubby, its gap the only
                // way through. (A lower rack's top was under the tier above, so a dive from the gallery flew over every row below.)
                if (r > 0)
                {
                    var board = Block(b, "RK dresser cubby front " + (r + 1), LaneX0, LaneX1, top + T.RackH, TierY[r - 1] + T.RackH, z0, z1);
                    board.GetComponent<Renderer>().sharedMaterial = Wood;
                    for (float x = LaneX0 + .75f; x < LaneX1; x += 1.5f)
                        YardKit.Cylinder(g, "RK hanging cup", V(x, top + T.RackH + .6f, z0 - .25f), Vector3.up, .45f, .5f, PlateWhite, YardKit.Solid.None);
                }
                float[] edges =
                {
                    LaneX0, T.GapX[0] - T.GapW * .5f, T.GapX[0] + T.GapW * .5f, T.GapX[1] - T.GapW * .5f, T.GapX[1] + T.GapW * .5f, LaneX1
                };
                // The plates that stay: a slate collider each span (unseen), the plates themselves as pictures.
                for (int s = 0; s < edges.Length; s += 2)
                {
                    var span = YardKit.Span(g, "RK rack " + (r + 1) + " plates", V(edges[s], top, z0), V(edges[s + 1], top + T.RackH, z1), Look.NoClimb, YardKit.Solid.NoClimb);
                    span.GetComponent<Renderer>().enabled = false;
                    for (int row = 0; row < T.RackRows; row++)
                        for (float x = edges[s] + T.Slot * .5f; x < edges[s + 1]; x += T.Slot)
                            YardKit.Cylinder(g, "RK plate", V(x, top + T.Plate * .5f + row * (T.Plate + T.RackShelf), zm), Vector3.right, T.Plate, .06f, PlateWhite, YardKit.Solid.None);
                }
                // The two handfuls the plate washer takes in turn. R1097 12-19 (the user: "접시 꽂이는 연출 애니메이션 부터 다시
                // 만들어야 해 지금 너무 부자연스러워"): every plate its own picture ("RK moving plate", PlateRacks poses each),
                // two sets a place - the plates in the gap or in the basket, and the dry ones that fell and go on down the
                // dresser - and the wire basket that brings the wet ones on its pulley's rope ("도르래 바구니", after the
                // washer's long arm: "아니 뭔 고무고무냐? ㅋㅋ"), row 1's with a hook that pulls the dry ones out (pictures:
                // no collider).
                for (int gap = 0; gap < 2; gap++)
                {
                    int k = r * 2 + gap;
                    float gx = T.GapX[gap];
                    var handful = YardKit.Span(g, "RK rack " + (r + 1) + " handful " + (gap + 1), V(gx - T.GapW * .5f, top, z0), V(gx + T.GapW * .5f, top + T.RackH, z1),
                                               Look.NoClimb, YardKit.Solid.NoClimb);
                    handful.GetComponent<Renderer>().enabled = false;
                    colliders[k] = handful.GetComponent<Collider>();
                    pictures[k] = PlateSet(g, "RK rack " + (r + 1) + " handful " + (gap + 1) + " plates", V(gx, top, zm), plates, k);
                    falls[k] = PlateSet(g, "RK rack " + (r + 1) + " handful " + (gap + 1) + " falling", V(gx, top, zm), fallen, k, shards);
                    baskets[k] = PlateBasket(g, "RK rack " + (r + 1) + " basket " + (gap + 1), V(gx, T.ParkY, zm + T.HoverZ),
                                             r == 0 ? "RK rack 1 hook " + (gap + 1) : null, out hooks[k]);
                    ropes[k] = BasketRope(g, "RK rack " + (r + 1) + " rope " + (gap + 1), V(gx, T.PulleyY, zm + T.HoverZ));
                    sheaves[k] = new GameObject("RK rack " + (r + 1) + " sheave " + (gap + 1)).transform;   // 12-20: rk_k1_sheave, turned by PlateRacks
                    sheaves[k].SetParent(g, false);
                    sheaves[k].localPosition = V(gx + (gap == 0 ? -1f : 1f) * T.SheaveR, T.PulleyY, zm + T.HoverZ);
                }
                Hoist(g, r, zm + T.HoverZ);
            }
            g.gameObject.AddComponent<PlateRacks>().Configure(colliders, pictures, plates, falls, fallen, shards, baskets, ropes, hooks, PlateWhite, Look.Comb, sheaves);
        }

        // A handful's ten plates (two rows of five, as they stand in the gap), each a "RK moving plate" holder (no turn, no
        // scale: the plate model hangs on it) with its grey disc "RK plate" in it; their renderers into `into` from k * 10.
        // With `shardsInto` (the falling set's: the plates break on the scullery's flagstones, 12-19) each plate's five pieces
        // too (the break RoyalKitchenTimes.ShardSet gives it), "RK plate shard <set> <piece>" in the set (rk_k1_shard_<set>_<piece>
        // hangs on each) with its grey chip "RK shard", their renderers into `shardsInto` from (k * 10 + plate) * Shards.
        static Transform PlateSet(Transform parent, string name, Vector3 foot, Renderer[] into, int k, Renderer[] shardsInto = null)
        {
            var set = new GameObject(name).transform;
            set.SetParent(parent, false);
            set.localPosition = foot;
            for (int p = 0; p < T.HandfulPlates; p++)
            {
                var holder = new GameObject("RK moving plate").transform;
                holder.SetParent(set, false);
                holder.localPosition = T.HandfulRest(p);
                into[k * T.HandfulPlates + p] = YardKit.Cylinder(holder, "RK plate", Vector3.zero, Vector3.right, T.Plate, .06f, PlateWhite, YardKit.Solid.None)
                                                     .GetComponent<Renderer>();
                if (shardsInto == null) continue;
                for (int j = 0; j < T.Shards; j++)
                {
                    var shard = new GameObject("RK plate shard " + (T.ShardSet(k * T.HandfulPlates + p) + 1) + " " + (j + 1)).transform;
                    shard.SetParent(set, false);
                    shard.localPosition = T.HandfulRest(p);
                    var chip = Picture(shard, "RK shard", Vector3.zero, V(.3f, .05f, .3f), PlateWhite).GetComponent<Renderer>();
                    chip.enabled = false;
                    shardsInto[(k * T.HandfulPlates + p) * T.Shards + j] = chip;
                }
            }
            return set;
        }

        // A wire plate basket (rk_k1_basket covers it): its origin on the plates' foot middle, x east, y up, z north, open to
        // the south (RoyalKitchenTimes: BasketTop, BasketFront, BasketRing). With a hook name (row 1), its hook hinged on the
        // front top edge (rk_k1_hook covers it), hanging down as it pulls (PlateRacks folds it up).
        static Transform PlateBasket(Transform parent, string name, Vector3 at, string hookName, out Transform hook)
        {
            var basket = new GameObject(name).transform;
            basket.SetParent(parent, false);
            basket.localPosition = at;
            const float w = 1.64f, back = .8f, d = .8f - T.BasketFront, h = T.BasketTop;
            float zc = (back + T.BasketFront) * .5f;
            Picture(basket, "RK basket tray", V(0f, -.055f, zc), V(w, .09f, d), Wood);
            Picture(basket, "RK basket shelf", V(0f, T.Plate + T.RackShelf - .045f, zc), V(w, .08f, d), Wood);
            Picture(basket, "RK basket back", V(0f, h * .5f, back), V(w, h, .04f), Iron);
            Picture(basket, "RK basket west side", V(-w * .5f, h * .5f, zc), V(.04f, h, d), Iron);
            Picture(basket, "RK basket east side", V(w * .5f, h * .5f, zc), V(.04f, h, d), Iron);
            Picture(basket, "RK basket bail", V(0f, (h + T.BasketRing) * .5f, zc), V(.06f, T.BasketRing - h, .06f), Iron);
            hook = null;
            if (hookName != null)
            {
                hook = new GameObject(hookName).transform;
                hook.SetParent(basket, false);
                hook.localPosition = V(0f, T.BasketTop, T.BasketFront);
                Picture(hook, "RK hook bar", V(0f, -.3f, -.55f), V(1.34f, .09f, .09f), Iron);
                foreach (float x in new[] { -.64f, .64f })
                    Picture(hook, "RK hook arm", V(x, -.1f, -.28f), V(.08f, .08f, .62f), Iron);
            }
            return basket;
        }

        // A basket's rope (rk_k1_rope covers it): from the pulley at `at`, a metre down -y; PlateRacks turns it to the basket's
        // ring and stretches its children to the length.
        static Transform BasketRope(Transform parent, string name, Vector3 at)
        {
            var rope = new GameObject(name).transform;
            rope.SetParent(parent, false);
            rope.localPosition = at;
            var line = new GameObject("RK rope line").transform;
            line.SetParent(rope, false);
            YardKit.Cylinder(line, "RK rope line (grey)", V(0f, -.5f, 0f), Vector3.up, .07f, 1f, Wood, YardKit.Solid.None);
            return rope;
        }

        // Row r's hoist (rk_k1_hoist_<r+1> covers it, a picture: nothing holds a pawn up there): a beam from the west wall
        // out over the dresser at 21 m, on the row's hover line `z`, resting on a post on the east board (row 3: on the
        // scullery's tiled screen), the two gaps' pulley blocks under it.
        static void Hoist(Transform parent, int r, float z)
        {
            var hoist = new GameObject("RK rack " + (r + 1) + " hoist").transform;
            hoist.SetParent(parent, false);
            hoist.localPosition = V(0f, 0f, z);
            float x1 = LaneX1 + .65f, post = LaneX1 + Wall * .5f, foot = r < 2 ? TierY[r + 1] + 4f : TableY;
            Picture(hoist, "RK hoist beam", V((RoomX0 + x1) * .5f, 21.3f, 0f), V(x1 - RoomX0, .6f, .5f), Wood);
            Picture(hoist, "RK hoist post", V(post, (foot + 21f) * .5f, 0f), V(.4f, 21f - foot, .4f), Wood);
            for (int gap = 0; gap < 2; gap++)
                Picture(hoist, "RK hoist pulley " + (gap + 1), V(T.GapX[gap], T.PulleyY + .3f, 0f), V(.4f, .64f, .32f), Wood);
        }

        // ------------------------------------------------------------------ ② the pot drums and the brushes

        static void DrumTunnel(CourseBuilder b)
        {
            var g = b.Group("RK pot drums");
            // The scrubber's crank wheel beyond the screen (a picture; its handle goes red when he changes hands).
            float zc = T.DrumStart(2) + T.DrumL * .5f;
            YardKit.Cylinder(g, "RK crank wheel", V(-25.6f, T.DrumY, zc), Vector3.right, 3.2f, .3f, Wood, YardKit.Solid.None);
            var crank = YardKit.Box(g, "RK crank handle", V(-25.2f, T.DrumY + 1.2f, zc), V(.5f, .5f, 1.4f), Wood, YardKit.Solid.None).GetComponent<Renderer>();
            Picture(g, "RK crank shaft over the screen", V(-28.5f, T.DrumY + 2.8f, zc), V(6f, .25f, .25f), Iron);
            for (int i = 0; i < T.Drums; i++)
            {
                var root = new GameObject("RK pot drum " + (i + 1)).transform;
                root.SetParent(g, false);
                root.localPosition = V(T.DrumX, T.DrumY, T.DrumStart(i) + T.DrumL * .5f);
                YardKit.Ring(root, "RK pot drum " + (i + 1) + " shell", Vector3.zero, Vector3.forward, T.DrumD * .5f + T.Shell * .5f, T.Shell, T.DrumL, 24,
                             Look.Mover, YardKit.Solid.NoClimb);
                var bands = new GameObject("RK pot drum " + (i + 1) + " bands").transform;
                bands.SetParent(root, false);
                for (int j = 0; j < 6; j++)
                {
                    var turn = Quaternion.AngleAxis(j * 60f, Vector3.forward);
                    Picture(bands, "RK drum band", turn * V(0f, T.DrumD * .5f + T.Shell + .03f, 0f), V(.5f, .06f, T.DrumL - .2f), Copper, turn);
                    Picture(bands, "RK drum band (inside)", turn * V(0f, T.DrumD * .5f - .02f, 0f), V(.35f, .04f, T.DrumL - .2f), Copper, turn);
                }
                root.gameObject.AddComponent<KitchenDrum>().Configure(bands, crank, Wood, Look.Comb);
            }
            for (int k = 0; k + 1 < T.Drums; k++)
            {
                var root = new GameObject("RK scrubbing brush (gap " + (k + 1) + ")").transform;
                root.SetParent(g, false);
                root.localPosition = V(T.DrumX, T.DrumFloor + T.BrushH * .5f, T.GapZ(k));
                var head = YardKit.Box(root, "RK brush head", Vector3.zero, V(T.BrushW, T.BrushH, .6f), Look.Mover, YardKit.Solid.NoClimb);
                Picture(root, "RK brush bristles", V(0f, -.1f, -.4f), V(T.BrushW - .2f, .3f, .3f), Apron);
                float angle = Mathf.Atan2(5.2f, 5f) * Mathf.Rad2Deg;
                Picture(root, "RK brush stick", V(2.9f, 2.8f, 0f), V(7.2f, .22f, .22f), Wood, Quaternion.Euler(0f, 0f, angle));
                root.gameObject.AddComponent<DrumBrush>().Configure(k, head.GetComponent<Collider>());
            }
        }

        // ------------------------------------------------------------------ ②→③ the pump

        static void Pump(CourseBuilder b)
        {
            var g = b.Group("RK pump");
            Vector3 p = T.PumpPivot;
            // The pump on the sink: its column (not held), spout and the axle reaching out over the lane (pictures).
            Block(b, "RK pump column", -36.7f, -35.3f, TableY, p.y + .6f, p.z - .7f, p.z + .7f);
            Picture(g, "RK pump spout", V(-36f, TableY + 1.6f, p.z + 1.1f), V(.4f, .4f, 1.6f), Iron);
            YardKit.Cylinder(g, "RK pump axle", V((-36f + p.x) * .5f, p.y, p.z), Vector3.right, .35f, p.x + 36f, Iron, YardKit.Solid.None);
            var root = new GameObject("RK pump handle").transform;
            root.SetParent(g, false);
            root.localPosition = p;
            Picture(root, "RK pump handle beam", V(0f, 0f, T.HandleL * .5f), V(.4f, .4f, T.HandleL), Wood);
            var ring = YardKit.Cylinder(root, "RK pump ring (held)", V(0f, -.2f, T.HandleL), Vector3.right, .3f, T.RingW, Look.Climb, YardKit.Solid.GrabOnly);
            foreach (float x in new[] { -T.RingW * .5f, T.RingW * .5f })
                Picture(root, "RK pump ring's strap", V(x, -.1f, T.HandleL), V(.12f, .3f, .12f), Iron);
            // The pump hand's two hands on the pivot's lever (east of it): red while the ring comes down to the lane.
            var hands = new[]
            {
                YardKit.Ball(g, "RK pump hand's hand", V(p.x + 1.6f, p.y + .4f, p.z - .3f), .9f, Figure, YardKit.Solid.None).GetComponent<Renderer>(),
                YardKit.Ball(g, "RK pump hand's hand", V(p.x + 2.6f, p.y + .1f, p.z + .2f), .9f, Figure, YardKit.Solid.None).GetComponent<Renderer>(),
            };
            Picture(g, "RK pump hand's arm", V(p.x + 4.8f, p.y + .3f, p.z), V(4.8f, .6f, .6f), Figure);
            root.gameObject.AddComponent<PumpHandle>().Configure(ring.transform, hands, Figure, Look.Comb);
        }

        // ------------------------------------------------------------------ ③ the choppers' knives

        static void Choppers(CourseBuilder b)
        {
            var g = b.Group("RK choppers");
            for (int i = 0; i < T.ChopX0.Length; i++)
            {
                var root = new GameObject("RK chopper " + (i + 1) + " knife").transform;
                root.SetParent(g, false);
                root.localPosition = V(T.ChopX0[i], TableY, LaneZ);
                YardKit.Box(root, "RK knife blade", V(0f, T.BladeH * .5f, 0f), V(.12f, T.BladeH, T.ChopBlade), Look.Mover, YardKit.Solid.NoClimb);
                var handle = YardKit.Box(root, "RK knife handle", V(0f, T.BladeH * .75f, T.ChopBlade * .5f + .7f), V(.3f, .45f, 1.4f), Wood, YardKit.Solid.None);
                var arm = YardKit.Box(root, "RK chopper's arm", V(0f, T.BladeH + 1.2f, T.ChopBlade * .5f + 2.6f), V(.7f, .7f, 3.6f), Figure, YardKit.Solid.None,
                                      Quaternion.Euler(-28f, 0f, 0f));
                root.gameObject.AddComponent<ChopperKnife>().Configure(i, new[] { handle.GetComponent<Renderer>(), arm.GetComponent<Renderer>() }, Wood, Look.Comb);
                // The leek he slices (a picture along the lane's north side, where his strokes fall).
                YardKit.Cylinder(b.parent, "RK leek", V(T.ChopX0[i] - 1f, TableY + .18f, LaneZ + .75f), Vector3.right, .35f, 2.6f, Leek, YardKit.Solid.None);
            }
        }

        // ------------------------------------------------------------------ ③→④ the boards carried to the pots

        static void Boards(CourseBuilder b)
        {
            var g = b.Group("RK carried boards");
            for (int i = 0; i < T.BoardZ.Length; i++)
            {
                var root = new GameObject("RK carried board " + (i + 1)).transform;
                root.SetParent(g, false);
                root.localPosition = V(T.BoardX, TableY, T.BoardZ[i]);
                var board = YardKit.Box(root, "RK board", V(0f, T.BoardThick * .5f, 0f), V(T.BoardW, T.BoardThick, T.BoardDepth), Look.Mover, YardKit.Solid.NoClimb);
                board.AddComponent<CourseFloor>();
                Picture(root, "RK board's leek rings (the far half)", V(1.2f, T.BoardThick + .15f, 0f), V(1.4f, .3f, 2.4f), Leek);
                Picture(root, "RK board's knife", V(1.9f, T.BoardThick + .5f, 0f), V(.08f, .8f, 2.2f), Iron);
                var hands = new[]
                {
                    YardKit.Ball(root, "RK board chopper's hand", V(-1.7f, T.BoardThick + .25f, T.BoardDepth * .5f + .3f), .8f, Figure, YardKit.Solid.None).GetComponent<Renderer>(),
                    YardKit.Ball(root, "RK board chopper's hand", V(1.7f, T.BoardThick + .25f, T.BoardDepth * .5f + .3f), .8f, Figure, YardKit.Solid.None).GetComponent<Renderer>(),
                };
                root.gameObject.AddComponent<CarryBoard>().Configure(i, hands, Figure, Look.Comb);
            }
            // Where the boards rest (a picture on the table).
            Picture(b.parent, "RK boards' place", V(T.BoardX, TableY + .01f, (T.BoardZ[0] + T.BoardZ[1]) * .5f), V(T.BoardW + .4f, .02f, T.BoardZ[1] - T.BoardZ[0] + T.BoardDepth + .4f), Soot);
        }

        // ------------------------------------------------------------------ ④ the pans

        static void Pans(CourseBuilder b)
        {
            var g = b.Group("RK pans");
            for (int i = 0; i < T.PanZ.Length; i++)
            {
                var root = new GameObject("RK pan " + (i + 1)).transform;
                root.SetParent(g, false);
                root.localPosition = V(T.PanX, HobY, T.PanZ[i]);
                var bottom = YardKit.Cylinder(root, "RK pan bottom", V(0f, .05f, 0f), Vector3.up, T.PanD, .1f, Iron, YardKit.Solid.NoClimb);
                bottom.AddComponent<CourseFloor>();
                YardKit.Ring(root, "RK pan rim", V(0f, T.PanRim * .5f, 0f), Vector3.up, T.PanD * .5f, .12f, T.PanRim, 24, Look.Mover, YardKit.Solid.NoClimb);
                var rim = root.Find("RK pan rim").GetComponentsInChildren<Renderer>();
                Picture(root, "RK pan handle", V(-T.PanD * .5f - 2.3f, .5f, 0f), V(4.6f, .25f, .35f), Wood);
                root.gameObject.AddComponent<FlipPan>().Configure(i, rim, Look.Mover, Look.Comb);
                YardKit.Cylinder(b.parent, "RK pan " + (i + 1) + " burner", V(T.PanX, HobY + .005f, T.PanZ[i]), Vector3.up, T.PanD - .4f, .01f, Fire, YardKit.Solid.None);
            }
        }

        // ------------------------------------------------------------------ ⑤ the loose roasts

        static void Roasts(CourseBuilder b)
        {
            var g = b.Group("RK roasts");
            int n = T.RoastGapX0.Length * 2;
            var spits = new Transform[n];
            var meat = new Collider[n];
            var skins = new Renderer[n];
            for (int gap = 0; gap < T.RoastGapX0.Length; gap++)
                for (int lane = 0; lane < 2; lane++)
                {
                    int k = gap * 2 + lane;
                    var pivot = new GameObject("RK roast " + (gap + 1) + (lane == 0 ? " front" : " back")).transform;
                    pivot.SetParent(g, false);
                    pivot.localPosition = V(T.RoastX(gap), T.SpitY, T.RoastLaneZ[lane]);
                    var body = YardKit.Cylinder(pivot, "RK roast", Vector3.zero, Vector3.right, T.RoastD, T.RoastL, Roast, YardKit.Solid.NoClimb);
                    body.AddComponent<CourseFloor>();
                    Picture(pivot, "RK roast's pale side", V(0f, -T.RoastD * .5f + .06f, 0f), V(T.RoastL - .4f, .1f, 1.3f), Pale);
                    YardKit.Cylinder(pivot, "RK spit", Vector3.zero, Vector3.right, .14f, T.RoastGap + .3f, Iron, YardKit.Solid.None);
                    spits[k] = pivot;
                    meat[k] = body.GetComponent<Collider>();
                    skins[k] = body.GetComponent<Renderer>();
                }
            g.gameObject.AddComponent<LooseRoasts>().Configure(spits, meat, skins, Roast, RoastBasted);
        }
    }
}
