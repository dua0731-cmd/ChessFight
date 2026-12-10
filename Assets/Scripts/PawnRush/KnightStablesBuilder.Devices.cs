using ChessFight.Gameplay;
using UnityEngine;
using Object = UnityEngine.Object;
using Look = ChessFight.PawnRush.RoyalClockTowerLook;
using T = ChessFight.PawnRush.KnightStablesTimes;

namespace ChessFight.PawnRush
{
    // The stables' devices, built at their reference poses (KnightStablesMovers moves them on the clock; KnightStablesBucking
    // keeps the bridge's rows).
    public static partial class KnightStablesBuilder
    {
        // ------------------------------------------------------------------ ① the stretching knights

        static void Necks(CourseBuilder b)
        {
            for (int i = 0; i < T.NeckX.Length; i++)
            {
                float x = T.NeckX[i];
                int side = T.NeckSide[i];
                // Built pulled in: its tip at the half-door's line, the neck back into the stall (StallNeck slides it out).
                float door = side > 0 ? AisleZ1 : AisleZ0;
                var root = Root(b, "KS stretching knight " + (i + 1), V(x, 0f, door));
                var neck = YardKit.Box(root, "KS stretching knight neck", V(0f, (T.NeckLow + T.NeckHigh) * .5f, side * T.NeckReach * .5f),
                                       V(T.NeckWide, T.NeckHigh - T.NeckLow, T.NeckReach), KnightWood, YardKit.Solid.NoClimb);
                // The head (a picture) rides on the neck's tip, low with it (the user, 12-10).
                var head = YardKit.Box(root, "KS stretching knight head", V(0f, T.NeckHigh + .15f, side * .45f), V(.8f, .6f, .9f), KnightWood, YardKit.Solid.None);
                var ears = YardKit.Box(root, "KS stretching knight ears", V(0f, T.NeckHigh + .6f, side * .75f), V(.5f, .3f, .15f), KnightWood, YardKit.Solid.None);
                root.gameObject.AddComponent<StallNeck>().Configure(i, neck.GetComponent<Collider>(),
                    new[] { head.GetComponent<Renderer>(), ears.GetComponent<Renderer>() }, KnightWood, Look.Comb);
                StallKnight(b.parent, "KS stretching knight", V(x, 0f, door + side * 2.6f), -side, false);
            }
        }

        // ------------------------------------------------------------------ ①→② the hay bale stair's loose columns

        static void HayStair(CourseBuilder b)
        {
            var g = b.Group("KS hay piles");
            int n = 2 * T.HayLoose;
            var columns = new Collider[n];
            var pictures = new Renderer[n];
            var bales = new Transform[n];
            var centres = new Vector3[n];
            var sizes = new Vector3[n];
            for (int p = 0; p < 2; p++)
                for (int c = 0; c < T.HayLoose; c++)
                {
                    int k = p * T.HayLoose + c;
                    float z0 = (p == 0 ? Pile1Z : Pile2Z) + c * T.BaleD, y0 = p == 0 ? 0f : LandingY, y1 = y0 + (c + 1) * T.BaleH;
                    var column = YardKit.Span(g, "KS hay pile " + (p + 1) + " column " + (c + 1), V(InX0, y0, z0), V(InX1, y1, z0 + T.BaleD), Look.Climb, YardKit.Solid.Solid);
                    column.AddComponent<CourseFloor>();
                    columns[k] = column.GetComponent<Collider>();
                    pictures[k] = column.GetComponent<Renderer>();
                    centres[k] = V((InX0 + InX1) * .5f, (y0 + y1) * .5f, z0 + T.BaleD * .5f);
                    sizes[k] = V(InX1 - InX0, y1 - y0, T.BaleD);
                    // The bale the hands throw back onto it (a picture; HayPiles holds it up red, then drops it).
                    var bale = YardKit.Box(g, "KS thrown bale", V(centres[k].x, y1 + 2.4f, centres[k].z), V(InX1 - InX0 - .2f, T.BaleH, T.BaleD - .05f), Straw, YardKit.Solid.None);
                    bale.SetActive(false);
                    bales[k] = bale.transform;
                }
            g.gameObject.AddComponent<HayPiles>().Configure(columns, pictures, bales, centres, sizes, Straw, Look.Comb);
            // The hands who take the bales and throw them back (pictures, by the east wall).
            Person(b.parent, "KS hand (the lower pile)", V(-31.2f, LandingY, 20f), Figure);
            Person(b.parent, "KS hand (the upper pile)", V(-31.2f, LoftY, 30.6f), Figure);
        }

        // ------------------------------------------------------------------ ② the loft's hay hatches

        static void Hatches(CourseBuilder b)
        {
            var g = b.Group("KS hay hatches");
            int n = T.HatchZ.Length;
            var lids = new Collider[n];
            var hinges = new Transform[n];
            var rims = new GameObject[n];
            var brooms = new Transform[n];
            float w = WalkX1 - WalkX0, mid = (WalkX0 + WalkX1) * .5f;
            for (int i = 0; i < n; i++)
            {
                float h0 = T.HatchZ[i] - T.HatchL * .5f, h1 = T.HatchZ[i] + T.HatchL * .5f;
                // The lid's floor (no picture: the plank below is the picture).
                var lid = YardKit.Span(g, "KS hatch lid floor " + (i + 1), V(WalkX0, LoftY - LoftFloor, h0), V(WalkX1, LoftY, h1), null, YardKit.Solid.Solid);
                Object.DestroyImmediate(lid.GetComponent<MeshRenderer>());
                lid.AddComponent<CourseFloor>();
                lids[i] = lid.GetComponent<Collider>();
                // The plank, hinged at the hatch's south edge: open, it hangs down into the stall.
                var hinge = new GameObject("KS hatch lid " + (i + 1)).transform;
                hinge.SetParent(g, false);
                hinge.localPosition = V(mid, LoftY - .03f, h0 + .02f);
                YardKit.Box(hinge, "KS hatch lid plank", V(0f, 0f, T.HatchL * .5f - .02f), V(w - .06f, .05f, T.HatchL - .06f), Wood, YardKit.Solid.None);
                hinges[i] = hinge;
                // The red rim while it creaks (the warning).
                var rim = new GameObject("KS hatch creak " + (i + 1)).transform;
                rim.SetParent(g, false);
                rim.localPosition = V(mid, LoftY + .015f, T.HatchZ[i]);
                foreach (float s in new[] { -1f, 1f })
                {
                    YardKit.Box(rim, "KS hatch creak rim", V(s * (w * .5f - .06f), 0f, 0f), V(.12f, .03f, T.HatchL), Look.Comb, YardKit.Solid.None);
                    YardKit.Box(rim, "KS hatch creak rim", V(0f, 0f, s * (T.HatchL * .5f - .06f)), V(w, .03f, .12f), Look.Comb, YardKit.Solid.None);
                }
                rim.gameObject.SetActive(false);
                rims[i] = rim.gameObject;
                // The hand's broom: its head across the walkway south of the hatch, swept north to the hole; the hand on the
                // west stack.
                var broom = new GameObject("KS hand's broom " + (i + 1)).transform;
                broom.SetParent(g, false);
                broom.localPosition = V(mid, LoftY + .12f, h0 - T.SweepL - .3f);
                YardKit.Box(broom, "KS broom head", Vector3.zero, V(w - .4f, .2f, .25f), Straw, YardKit.Solid.None);
                YardKit.Slab(broom, "KS broom handle", V(0f, .12f, 0f), V(-w * .5f - 1.65f, WingTop - LoftY + .9f, -.9f), .08f, .08f, Wood, YardKit.Solid.None);
                brooms[i] = broom;
                Person(b.parent, "KS hand with a broom", V(-38.75f, WingTop, h0 - T.SweepL - 1.2f), Figure);
            }
            g.gameObject.AddComponent<HayHatches>().Configure(lids, hinges, rims, brooms, WalkX0, WalkX1, LoftY);
        }

        // ------------------------------------------------------------------ ③ the training knights

        static void TrainingKnights(CourseBuilder b)
        {
            for (int k = 0; k < T.PadNorth.Length; k++)
            {
                Vector2 n = T.PadNorth[k], s = T.PadSouth[k];
                Picture(b.parent, "KS knight pad N " + (k + 1), V(n.x, .005f, n.y), V(Pad, .01f, Pad), PadStone);
                Picture(b.parent, "KS knight pad S " + (k + 1), V(s.x, .005f, s.y), V(Pad, .01f, Pad), PadStone);
                // Its shadow on the pad it is about to land on (the stomp's warning).
                var shadowN = YardKit.Cylinder(b.parent, "KS knight shadow N " + (k + 1), V(n.x, .014f, n.y), Vector3.up, KnStepD, .01f, Shadow, YardKit.Solid.None);
                var shadowS = YardKit.Cylinder(b.parent, "KS knight shadow S " + (k + 1), V(s.x, .014f, s.y), Vector3.up, KnStepD, .01f, Shadow, YardKit.Solid.None);
                shadowN.SetActive(false);
                shadowS.SetActive(false);
                // Its shadows on the stray spots (the knight that strays this cycle lands there).
                var strayShadows = new GameObject[T.Stray.Length];
                for (int sp = 0; sp < T.Stray.Length; sp++)
                {
                    strayShadows[sp] = YardKit.Cylinder(b.parent, "KS knight shadow stray " + (sp + 1) + " knight " + (k + 1), V(T.Stray[sp].x, .016f + .002f * k, T.Stray[sp].y), Vector3.up, KnStepD, .01f, Shadow, YardKit.Solid.None);
                    strayShadows[sp].SetActive(false);
                }
                // The trainer's flags by each pad: up and red for the 0.8 s before it leaps from there.
                var flagN = Flag(b, "KS trainer's flag N " + (k + 1), V(n.x - Pad * .5f - .4f, 0f, n.y + 1.5f), out var clothN);
                var flagS = Flag(b, "KS trainer's flag S " + (k + 1), V(s.x + Pad * .5f + .4f, 0f, s.y - 1.5f), out var clothS);
                // The knight on its plinth: a 0.5 m step, the 1.0 m top round its neck (violet: it carries); neck and head
                // not held. It faces south, the way it leaps.
                var root = Root(b, "KS training knight " + (k + 1), V(n.x, 0f, n.y));
                var step = YardKit.Cylinder(root, "KS training knight step", V(0f, KnStep * .5f, 0f), Vector3.up, KnStepD, KnStep, Look.Mover, YardKit.Solid.Solid);
                step.AddComponent<CourseFloor>();
                var top = YardKit.Cylinder(root, "KS training knight top", V(0f, (KnStep + KnTop) * .5f, 0f), Vector3.up, KnTopD, KnTop - KnStep, Look.Mover, YardKit.Solid.Solid);
                top.AddComponent<CourseFloor>();
                YardKit.Cylinder(root, "KS training knight neck", V(0f, KnTop + 1f, 0f), Vector3.up, KnNeckD, 2f, KnightWood, YardKit.Solid.NoClimb);
                YardKit.Box(root, "KS training knight head", V(0f, KnTop + 2.05f, -.45f), V(.6f, .7f, 1.3f), KnightWood, YardKit.Solid.NoClimb);
                Picture(root, "KS training knight mane", V(0f, KnTop + 1.4f, .32f), V(.14f, 1.6f, .25f), Mane);
                Picture(root, "KS training knight ears", V(0f, KnTop + 2.55f, -.1f), V(.45f, .35f, .12f), KnightWood);
                root.gameObject.AddComponent<TrainingKnight>().Configure(k, shadowN, shadowS, strayShadows, flagN, flagS, new[] { clothN, clothS }, Cloth, Look.Comb);
            }
        }

        // A flag on a pole (TrainingKnight raises it 1.2 -> 3.2 m).
        static Transform Flag(CourseBuilder b, string name, Vector3 foot, out Renderer cloth)
        {
            YardKit.Cylinder(b.parent, name + " pole", foot + V(0f, 1.9f, 0f), Vector3.up, .1f, 3.8f, Wood, YardKit.Solid.None);
            var flag = new GameObject(name).transform;
            flag.SetParent(b.parent, false);
            flag.localPosition = foot + V(0f, 1.2f, 0f);
            cloth = YardKit.Box(flag, name + " cloth", V(.45f, 0f, 0f), V(.8f, .5f, .04f), Cloth, YardKit.Solid.None).GetComponent<Renderer>();
            return flag;
        }

        // ------------------------------------------------------------------ ④ the forge chimneys and the sweep's ladders

        static void Chimneys(CourseBuilder b)
        {
            var g = b.Group("KS forge chimneys");
            int n = T.ChimneyZ.Length;
            var vents = new Renderer[n];
            var sparks = new GameObject[n];
            float face = ChimX - ChimW * .5f;
            for (int i = 0; i < n; i++)
            {
                float z = T.ChimneyZ[i];
                Block(b, "KS forge chimney " + (i + 1), face, ChimX + ChimW * .5f, EaveY, ChimTop, z - ChimW * .5f, z + ChimW * .5f);
                // The vent on its west face, over the catwalk's rail: soot, red while the bellows wheeze (the warning).
                vents[i] = YardKit.Span(g, "KS forge chimney vent " + (i + 1), V(face - .04f, RoofY + 1.3f, z - .4f), V(face + .01f, RoofY + 2.1f, z + .4f),
                                        Soot, YardKit.Solid.None).GetComponent<Renderer>();
                // The sparks over the 3 m of catwalk in front of it, blown west down the roof.
                var spark = new GameObject("KS forge sparks " + (i + 1)).transform;
                spark.SetParent(g, false);
                spark.localPosition = V((CatX0 + CatX1) * .5f, RoofY, z);
                for (int s = 0; s < 14; s++)
                    YardKit.Box(spark, "KS forge spark", V(1.1f - .3f * s, .3f + (s * 37 % 11) * .12f, -1.4f + (s * 53 % 13) * .23f), Vector3.one * .14f,
                                YardKit.Warning, YardKit.Solid.None);
                spark.gameObject.SetActive(false);
                sparks[i] = spark.gameObject;
                // The sweep's ladder at this chimney, lying on the 60 degree roof from the gutter up to the catwalk (held).
                b.SlopeX("KS sweep's ladder " + (i + 1), z - .5f, z + .5f, GutterX1, CatX0, EaveY, RoofY, 0f, .1f, Look.Climb);
            }
            g.gameObject.AddComponent<ForgeChimneys>().Configure(vents, sparks, Soot, Look.Comb, CatX0, CatX1, RoofY);
        }

        // ------------------------------------------------------------------ ⑤ the tack wall

        static void Tack(CourseBuilder b)
        {
            var g = b.Group("KS tack wall");
            int n = T.TackCols * T.TackRows;
            var straps = new Collider[n];
            var pictures = new Renderer[n];
            var hooks = new Vector3[n];
            float pitch = (TackX1 - TackX0) / T.TackCols;
            for (int c = 0; c < T.TackCols; c++)
                for (int r = 0; r < T.TackRows; r++)
                {
                    int k = c * T.TackRows + r;
                    float x = TackX0 + pitch * (c + .5f), y0 = RoofY + r * RowH + .02f, y1 = RoofY + (r + 1) * RowH - .02f;
                    var strap = YardKit.Span(g, "KS harness strap " + (c + 1) + "-" + (r + 1), V(x - .6f, y0, TowerZ0 - Strap), V(x + .6f, y1, TowerZ0),
                                             Look.Climb, YardKit.Solid.Solid);
                    straps[k] = strap.GetComponent<Collider>();
                    pictures[k] = strap.GetComponent<Renderer>();
                    hooks[k] = V(x, y1 + .05f, TowerZ0 - .1f);
                    Picture(g, "KS harness hook", V(x, y1 + .04f, TowerZ0 - .05f), V(.12f, .1f, .1f), Iron);
                }
            // The groom's pole: its hook goes to the harness he works (TackWall); he stands on the tower, east of the top-out.
            var pole = new GameObject("KS groom's pole").transform;
            pole.SetParent(g, false);
            pole.localPosition = hooks[0] + V(0f, .1f, -.35f);
            Picture(pole, "KS groom's pole hook", Vector3.zero, V(.08f, .3f, .08f), Iron);
            YardKit.Slab(pole, "KS groom's pole shaft", V(0f, .15f, 0f), V(0f, 3.4f, 1.8f), .07f, .07f, Wood, YardKit.Solid.None);
            Person(b.parent, "KS groom", V(37.9f, TowerY, 83.2f), Figure);
            g.gameObject.AddComponent<TackWall>().Configure(straps, pictures, Look.Climb, Look.Comb, pole, hooks);
        }

        // ------------------------------------------------------------------ ⑥ the bucking knights on the bridge

        // A bucking row's thin stall wall (0.2 m, 2.6 m, not held) from z0 to z1 at the lane's outer side: straight, no
        // notch (the user, 12-10: "사이드 벽을 일자로").
        static void StallWall(CourseBuilder b, float x, float z0, float z1) =>
            Block(b, "KS bucking row stall wall", x + KnBackX0, x + KnBlockX, TowerY, TowerY + BoardH, z0, z1);

        // A barbed-wire fence (the user, 12-10: "가운데 벽은 철조망으로"): an unseen 2.6 m wall, not held, and its
        // pictures - posts, five strands, barbs on the top three. Along x (from a to b at z) or across (along z at x).
        static void WireFence(CourseBuilder b, Vector3 from, Vector3 to)
        {
            float deck = TowerY, top = deck + BoardH;
            Vector3 d = to - from, n = d.normalized;
            float length = d.magnitude;
            bool alongX = Mathf.Abs(n.x) > .5f;
            Vector3 size = alongX ? V(length, BoardH, .06f) : V(.06f, BoardH, length), mid = (from + to) * .5f;
            var wall = YardKit.Box(b.parent, "KS bucking row barbed wire", V(mid.x, deck + BoardH * .5f, mid.z), size, Shadow, YardKit.Solid.NoClimb);
            wall.GetComponent<Renderer>().enabled = false;
            int posts = Mathf.Max(2, Mathf.CeilToInt(length / 1.5f) + 1);
            for (int k = 0; k < posts; k++)
            {
                Vector3 at = from + d * (k / (posts - 1f));
                Picture(b.parent, "KS barbed wire post", V(at.x, deck + BoardH * .5f, at.z), V(.12f, BoardH, .12f), KnightWood);
            }
            for (int w = 0; w < 5; w++)
            {
                float y = deck + .45f + w * .5f;
                Picture(b.parent, "KS barbed wire strand", V(mid.x, y, mid.z), alongX ? V(length, .025f, .025f) : V(.025f, .025f, length), Shadow);
                if (w < 2) continue;
                for (float t = .25f; t < length - .1f; t += .35f)
                {
                    Vector3 at = from + n * t;
                    Picture(b.parent, "KS barbed wire barb", V(at.x, y, at.z), V(.09f, .09f, .09f), Shadow, Quaternion.Euler(45f, 45f, 0f));
                }
            }
        }

        static void BuckingRows(CourseBuilder b)
        {
            var g = b.Group("KS bucking knights");
            int rows = T.RowsX.Length;
            var figures = new Transform[rows * 2];
            var heads = new Transform[rows * 2];
            var ears = new Renderer[rows * 2];
            float deck = TowerY, length = KnBackX1 - KnBackX0, tread = (KnBlockX - KnBackX1) / KnBlockSteps;
            for (int r = 0; r < rows; r++)
            {
                float x = T.RowsX[r], x0 = x + KnBackX0, x1 = x + KnBlockX;
                // Each lane 1.2 m about its horse - the way is over a horse (the user, 12-10): thin stall walls at the
                // outer sides, a barbed-wire fence at each inner side (the user: thin walls, room for the horses, wire in
                // the middle). The room behind them is closed at both ends: nobody gets in.
                float s1 = T.LanesZ[0] - KnLaneHalfZ, m0 = T.LanesZ[0] + KnLaneHalfZ, m1 = T.LanesZ[1] - KnLaneHalfZ, n0 = T.LanesZ[1] + KnLaneHalfZ;
                StallWall(b, x, s1 - .2f, s1);
                StallWall(b, x, n0, n0 + .2f);
                WireFence(b, V(x0, 0f, m0 + .03f), V(x1, 0f, m0 + .03f));
                WireFence(b, V(x0, 0f, m1 - .03f), V(x1, 0f, m1 - .03f));
                foreach (float ex in new[] { x0 + .1f, x1 - .1f })
                {
                    Block(b, "KS bucking row end wall", ex - .1f, ex + .1f, deck, deck + BoardH, BridgeZ0, s1 - .2f);
                    Block(b, "KS bucking row end wall", ex - .1f, ex + .1f, deck, deck + BoardH, n0 + .2f, BridgeZ1);
                    WireFence(b, V(ex, 0f, m0 + .06f), V(ex, 0f, m1 - .06f));
                }
                for (int l = 0; l < 2; l++)
                {
                    float mid = T.LanesZ[l], z0 = mid - KnLaneHalfZ, z1 = mid + KnLaneHalfZ;
                    // The mounting block before the horse's chest (the riders come from the east): steps of a quarter of
                    // its back's height each, the highest against its chest.
                    for (int k = 0; k < KnBlockSteps; k++)
                    {
                        var stepUp = YardKit.Span(b.parent, "KS bucking knight mounting block " + (k + 1), V(x + KnBlockX - (k + 1) * tread, deck, z0),
                                                  V(x + KnBlockX - k * tread, deck + KnBackH * (k + 1) / (KnBlockSteps + 1f), z1), Look.Floor, YardKit.Solid.NoClimb);
                        stepUp.AddComponent<CourseFloor>();
                    }
                    // The horse: pivot at its front feet (east, on the deck), kinematic - bucking, the body itself lifts
                    // its rump. Its collider is the whole body down to the deck (nobody slips under its belly), unseen; the
                    // barrel, legs, neck and head are pictures.
                    var fig = new GameObject("KS bucking knight " + (r + 1) + (l == 0 ? " S" : " N")).transform;
                    fig.SetParent(g, false);
                    fig.localPosition = V(x + KnBackX1, deck, mid);
                    var rb = fig.gameObject.AddComponent<Rigidbody>();
                    rb.isKinematic = true;
                    rb.useGravity = false;
                    var body = YardKit.Span(fig, "KS bucking knight body", V(-length, 0f, -KnBackHalfZ), V(0f, KnBackH, KnBackHalfZ), KnightWood, YardKit.Solid.NoClimb);
                    body.AddComponent<CourseFloor>();
                    body.GetComponent<Renderer>().enabled = false;
                    Picture(fig, "KS bucking knight barrel", V(-length * .5f, (KnBellyY + KnBackH) * .5f, 0f), V(length, KnBackH - KnBellyY, 2f * KnBackHalfZ), KnightWood);
                    Picture(fig, "KS bucking knight rump", V(-length + .3f, KnBackH - .05f, 0f), V(.6f, .24f, 2f * KnBackHalfZ - .1f), KnightWood);
                    for (int leg = 0; leg < 4; leg++)
                    {
                        float lx = leg < 2 ? -.3f : -length + .35f, lz = (leg % 2 == 0 ? -1f : 1f) * (KnBackHalfZ - .18f);
                        Picture(fig, "KS bucking knight leg", V(lx, KnBellyY * .5f, lz), V(.32f, KnBellyY, .32f), KnightWood);
                        Picture(fig, "KS bucking knight hoof", V(lx, .07f, lz), V(.36f, .16f, .36f), Shadow);
                    }
                    Picture(fig, "KS bucking knight tail", V(-length - .09f, KnBackH - .65f, 0f), V(.18f, 1.2f, .16f), Mane, Quaternion.Euler(0f, 0f, -15f));
                    // The saddle in the middle of its back: the cloth, the seat, a pommel before and a cantle behind
                    // (pictures - nothing to trip on), and the stirrups hanging at its sides.
                    float sx = -length * .5f;
                    Picture(fig, "KS bucking knight saddle cloth", V(sx, KnBackH + .01f, 0f), V(1.4f, .03f, 2f * KnBackHalfZ + .1f), Look.Comb);
                    Picture(fig, "KS bucking knight saddle cloth S", V(sx, KnBackH - .25f, -KnBackHalfZ - .03f), V(1.3f, .52f, .04f), Look.Comb);
                    Picture(fig, "KS bucking knight saddle cloth N", V(sx, KnBackH - .25f, KnBackHalfZ + .03f), V(1.3f, .52f, .04f), Look.Comb);
                    Picture(fig, "KS bucking knight saddle seat", V(sx, KnBackH + .04f, 0f), V(1.1f, .05f, 1f), Gold);
                    Picture(fig, "KS bucking knight saddle pommel", V(sx + .55f, KnBackH + .12f, 0f), V(.16f, .22f, .8f), Gold);
                    Picture(fig, "KS bucking knight saddle cantle", V(sx - .55f, KnBackH + .17f, 0f), V(.16f, .3f, .9f), Gold);
                    for (int side = -1; side <= 1; side += 2)
                    {
                        Picture(fig, "KS bucking knight stirrup leather", V(sx + .1f, KnBackH - .42f, side * (KnBackHalfZ + .06f)), V(.06f, .7f, .02f), Shadow);
                        Picture(fig, "KS bucking knight stirrup", V(sx + .1f, KnBackH - .82f, side * (KnBackHalfZ + .06f)), V(.18f, .12f, .07f), Gold);
                    }
                    // Neck and head rise from the middle of its chest and look ahead (east) over the mounting block, the
                    // head's underside about 3.6 m up - over a pawn on the block's top step - and well clear of the stall walls
                    // (the user, 12-10: "벽이랑 말 얼굴이 닿지 않게"); a crossed calm horse bows them.
                    var head = new GameObject("KS bucking knight head pivot").transform;
                    head.SetParent(fig, false);
                    head.localPosition = V(-.2f, KnBackH - .1f, 0f);
                    Picture(head, "KS bucking knight neck", V(.22f, 1.05f, 0f), V(.65f, 2.15f, .55f), KnightWood, Quaternion.Euler(0f, 0f, -12f));
                    Picture(head, "KS bucking knight mane", V(-.12f, 1.1f, 0f), V(.16f, 2f, .14f), Mane, Quaternion.Euler(0f, 0f, -12f));
                    Picture(head, "KS bucking knight head", V(.8f, 2.15f, 0f), V(1.1f, .48f, .46f), KnightWood, Quaternion.Euler(0f, 0f, -20f));
                    Picture(head, "KS bucking knight muzzle", V(1.3f, 1.95f, 0f), V(.24f, .3f, .4f), Shadow, Quaternion.Euler(0f, 0f, -20f));
                    var ear = Picture(head, "KS bucking knight ears", V(.42f, 2.5f, 0f), V(.14f, .32f, .4f), Mane);
                    figures[r * 2 + l] = fig;
                    heads[r * 2 + l] = head;
                    ears[r * 2 + l] = ear.GetComponent<Renderer>();
                }
            }
            g.gameObject.AddComponent<BuckingKnights>().Configure(figures, heads, ears, Mane, Look.Comb, deck, KnBackH, KnBackX0, KnBackX1, KnBackHalfZ);
            // The bridge's horse masters at the gatehouse end (pictures).
            Person(b.parent, "KS horse master", V(9.2f, deck, 94.6f), Figure);
            Person(b.parent, "KS horse master", V(9.2f, deck, 99.4f), Figure);
        }
    }
}
