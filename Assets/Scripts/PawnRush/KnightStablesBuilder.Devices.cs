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
                // It sweeps across the aisle: the follow camera looks through it (12-17 5th, the user: "말 근처에 가면 카메라가
                // 흔들려"); dressed, the horse's own colliders take its place (StallNeck.UseHorse).
                neck.AddComponent<ChessFight.Game.CameraSeeThrough>();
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
            var shadows = new Transform[n];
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
                    // R1072 (12-16, the user: "연출을 자연스럽게"): the warning is the bale's shadow on the spot it will land on
                    // (soft, darkening as it comes), not a red bale held over it. On the spot's floor: the column is gone then.
                    var shade = GameObject.CreatePrimitive(PrimitiveType.Quad);
                    shade.name = "KS thrown bale shadow";
                    Object.DestroyImmediate(shade.GetComponent<Collider>());
                    shade.transform.SetParent(g, false);
                    shade.transform.localPosition = V(centres[k].x, y0 + .02f, centres[k].z);
                    shade.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                    shade.transform.localScale = V(InX1 - InX0, T.BaleD, 1f);
                    shade.GetComponent<Renderer>().sharedMaterial = SoftShadow;
                    shade.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    shade.SetActive(false);
                    shadows[k] = shade.transform;
                }
            var piles = g.gameObject.AddComponent<HayPiles>();
            piles.Configure(columns, pictures, bales, centres, sizes, Straw, Look.Comb);
            piles.Throwers(shadows, HandLower, HandUpper);
            // The hands who take the bales and throw them back (pictures, by the east wall).
            Person(b.parent, "KS hand (the lower pile)", HandLower, Figure);
            Person(b.parent, "KS hand (the upper pile)", HandUpper, Figure);
        }

        // Where the hay stair's two hands stand (their feet): on the landing behind the lower pile, on the loft's edge behind
        // the upper one. HayPiles throws the bales from in front of them.
        public static readonly Vector3 HandLower = new Vector3(-31.2f, LandingY, 20f), HandUpper = new Vector3(-31.2f, LoftY, 30.6f);

        // A soft dark patch (unlit, see-through): a rounded rectangle fading out to its edges. Named M_StablesShadow... so the
        // dressing never covers it (a warning).
        static Material softShadow;
        static Material SoftShadow
        {
            get
            {
                if (softShadow != null) return softShadow;
                const int w = 64, h = 32;
                var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { name = "KS soft shadow", wrapMode = TextureWrapMode.Clamp };
                var px = new Color32[w * h];
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        // distance into the rectangle from its nearest edge, 0 at the edge .. 1 a quarter of the short side in
                        float ex = Mathf.Min(x + .5f, w - x - .5f) / (h * .25f), ey = Mathf.Min(y + .5f, h - y - .5f) / (h * .25f);
                        float a = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(Mathf.Min(ex, ey)));
                        px[y * w + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                    }
                tex.SetPixels32(px);
                tex.Apply(false, true);
                var shader = Shader.Find("Sprites/Default");
                softShadow = new Material(shader != null ? shader : Shader.Find("Unlit/Transparent"))
                {
                    name = "M_StablesShadow soft", mainTexture = tex, color = new Color(.1f, .07f, .04f, .62f),
                    renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent - 10,
                };
                return softShadow;
            }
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
                ChessKnight(root);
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
                // R1072 12-19 (the user, with a picture of the chimney model's iron vent: "여기 네모에 예고를 만들어줘"): the
                // plate is the vent's dark inner square on Z2_A02_forge_chimney (0.52 x 0.57 m, 1 cm in front of the model's
                // face, which stands 6 cm west of this box's), so the warning red fills the square inside the iron frame. It
                // was 0.8 m square behind the model's face, so with the dressing on nothing showed. At rest the model covers it.
                vents[i] = YardKit.Span(g, "KS forge chimney vent " + (i + 1), V(face - .08f, RoofY + 1.41f, z - .26f), V(face - .07f, RoofY + 1.98f, z + .26f),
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
            // R1072 12-19 (the user, a picture of the straps: "여기 판정이 옆으로는 못가는데 옆으로 이동도 할 수 있게 해"): the
            // climb moves sideways only where it finds a hold 0.32 m ahead of the chest, so the 13 cm of plaster between two
            // columns' straps (it cannot be climbed) stopped a climber at the strap's edge for good. An unseen hold fills each
            // gap at the straps' depth, 2 cm into both straps: the row is one face across. TackWall switches it off while
            // either strap beside it is lifted away, so an empty hook is still no way across.
            var fills = new Collider[(T.TackCols - 1) * T.TackRows];
            for (int c = 0; c + 1 < T.TackCols; c++)
                for (int r = 0; r < T.TackRows; r++)
                {
                    float x0 = TackX0 + pitch * (c + .5f) + .6f - .02f, x1 = TackX0 + pitch * (c + 1.5f) - .6f + .02f;
                    float y0 = RoofY + r * RowH + .02f, y1 = RoofY + (r + 1) * RowH - .02f;
                    var fill = YardKit.Span(g, "KS harness gap hold " + (c + 1) + "-" + (r + 1), V(x0, y0, TowerZ0 - Strap), V(x1, y1, TowerZ0),
                                            Look.Climb, YardKit.Solid.Solid);
                    fill.GetComponent<Renderer>().enabled = false;
                    fills[c * T.TackRows + r] = fill.GetComponent<Collider>();
                }
            // The groom's pole: its hook goes to the harness he works (TackWall); he stands on the tower, east of the top-out.
            var pole = new GameObject("KS groom's pole").transform;
            pole.SetParent(g, false);
            pole.localPosition = hooks[0] + V(0f, .1f, -.35f);
            Picture(pole, "KS groom's pole hook", Vector3.zero, V(.08f, .3f, .08f), Iron);
            YardKit.Slab(pole, "KS groom's pole shaft", V(0f, .15f, 0f), V(0f, 3.4f, 1.8f), .07f, .07f, Wood, YardKit.Solid.None);
            Person(b.parent, "KS groom", V(37.9f, TowerY, 83.2f), Figure);
            var wall = g.gameObject.AddComponent<TackWall>();
            wall.Configure(straps, pictures, Look.Climb, Look.Comb, pole, hooks);
            wall.Gaps(fills);
        }

        // ------------------------------------------------------------------ ⑥ the bucking knights on the bridge

        // The middle of a bucking row, as in the concept sheet (the user, 12-10: "가운데도 시트 처럼 쇠 창살로"): an unseen
        // wall the width of the gap between the rumps (KnWire), not held, and its pictures - a wooden post-board at each
        // side and iron bars between them with spear tips, along x from x0 to x1 at z.
        static void IronBars(CourseBuilder b, float x0, float x1, float z)
        {
            float deck = TowerY + KnFloorH, length = x1 - x0, mid = (x0 + x1) * .5f, h = BoardH;
            var wall = YardKit.Box(b.parent, "KS bucking row iron bars", V(mid, deck + (h + .4f) * .5f, z), V(length, h + .4f, KnWire), Shadow, YardKit.Solid.NoClimb);
            wall.GetComponent<Renderer>().enabled = false;
            foreach (float side in new[] { -1f, 1f })
                Picture(b.parent, "KS bucking row middle post", V(mid, deck + h * .5f, z + side * (KnWire * .5f - .07f)), V(length, h, .14f), Wood);
            for (float t = .15f; t < length; t += .3f)
            {
                Picture(b.parent, "KS iron bar", V(x0 + t, deck + (h + .4f) * .5f, z), V(.05f, h + .4f, .05f), Iron);
                Picture(b.parent, "KS iron bar tip", V(x0 + t, deck + h + .45f, z), V(.1f, .1f, .1f), Iron, Quaternion.Euler(45f, 0f, 45f));
            }
            foreach (float y in new[] { .9f, h - .2f })
                Picture(b.parent, "KS iron bar rail", V(mid, deck + y, z), V(length, .08f, .08f), Iron);
        }

        // The middle fence the bridge's length, as in the concept sheet (the user, 12-10: "가운데 창살도 시트처럼 해주고"): from
        // the stalls' east stone step to their west one, on a stone curb; in a row the iron bars (IronBars, closed - nobody
        // slips between the rumps); between the rows and at both ends spear-tipped iron posts (not held) about KnPostGap
        // apart, a wooden post at each end - so between two rows anyone crosses to the other lane: the calm knight is drawn
        // row by row (KnightStablesTimes).
        static void MiddleFence(CourseBuilder b)
        {
            float z = (T.LanesZ[0] + T.LanesZ[1]) * .5f, floor = TowerY + KnFloorH, h = BoardH + .4f;
            float east = KnStrawX1 + KnStoneD - .15f, west = KnStrawX0 - KnStoneD + .15f;
            Picture(b.parent, "KS middle fence curb", V((KnStrawX0 + KnStrawX1) * .5f, floor + .015f, z), V(KnStrawX1 - KnStrawX0, .03f, KnWire + .3f), FloorPic("Z3StepSlab"));
            foreach (float x in new[] { east, west })
            {
                YardKit.Box(b.parent, "KS middle fence end post", V(x, (TowerY + floor + h) * .5f, z), V(.3f, floor + h - TowerY, .3f), Wood, YardKit.Solid.NoClimb);
                Picture(b.parent, "KS middle fence end post cap", V(x, floor + h + .1f, z), V(.4f, .2f, .4f), Iron);
            }
            int rows = T.RowsX.Length;
            for (int k = 0; k <= rows; k++)
            {
                float a = k == rows ? west : T.RowsX[k] + KnBlockX, c = k == 0 ? east : T.RowsX[k - 1] + KnBackX0;
                int n = Mathf.Max(1, Mathf.RoundToInt((c - a) / KnPostGap));
                for (int i = 1; i < n; i++)
                {
                    float x = a + (c - a) * i / n;
                    YardKit.Box(b.parent, "KS middle fence post", V(x, (TowerY + floor + h) * .5f, z), V(.14f, floor + h - TowerY, .14f), Iron, YardKit.Solid.NoClimb);
                    Picture(b.parent, "KS middle fence post tip", V(x, floor + h + .08f, z), V(.16f, .16f, .16f), Iron, Quaternion.Euler(45f, 0f, 45f));
                    Picture(b.parent, "KS middle fence post collar", V(x, floor + .9f, z), V(.22f, .08f, .22f), Iron);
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
            float deck = TowerY, floor = TowerY + KnFloorH, length = KnLength;
            // The stalls' straw under all five rows, a stone step up at its east end and down at its west end, and the
            // planks lining the walls (pictures).
            var straw = YardKit.Span(b.parent, "KS bucking stalls straw", V(KnStrawX0, deck, BridgeZ0 + .2f), V(KnStrawX1, floor, BridgeZ1 - .2f), Straw, YardKit.Solid.NoClimb);
            straw.AddComponent<CourseFloor>();
            foreach (float sx0 in new[] { KnStrawX1, KnStrawX0 - KnStoneD })
            {
                var stone = YardKit.Span(b.parent, "KS bucking stalls stone step", V(sx0, deck, BridgeZ0 + .2f), V(sx0 + KnStoneD, deck + KnStoneH, BridgeZ1 - .2f), FloorPic("Z3StepSlab"), YardKit.Solid.NoClimb);
                stone.AddComponent<CourseFloor>();
            }
            foreach (float z in new[] { BridgeZ0 + .2f + KnLining * .5f, BridgeZ1 - .2f - KnLining * .5f })
            {
                Picture(b.parent, "KS bucking stalls wall planks", V((KnStrawX0 + KnStrawX1) * .5f, floor + .8f, z), V(KnStrawX1 - KnStrawX0, 1.6f, KnLining), Wood);
                for (float bx = KnStrawX0 + .6f; bx < KnStrawX1; bx += 2.1f)
                    Picture(b.parent, "KS bucking stalls plank bracket", V(bx, floor + .8f, z), V(.12f, 1.7f, KnLining + .04f), Iron);
            }
            for (int r = 0; r < rows; r++)
            {
                float x = T.RowsX[r], x0 = x + KnBackX0, x1 = x + KnBlockX;
                // The iron bars between the two rumps, the length of the row.
                IronBars(b, x0, x1, (T.LanesZ[0] + T.LanesZ[1]) * .5f);
                for (int l = 0; l < 2; l++)
                {
                    float mid = T.LanesZ[l], z0 = mid - KnBackHalfZ, z1 = mid + KnBackHalfZ, side = l == 0 ? -1f : 1f;
                    float chest = mid + side * KnBackHalfZ, wall = chest + side * KnNook;
                    // The stall divider at its west flank from its chest to the wall: the straw before its chest, under its
                    // head, is a dead end.
                    Block(b, "KS bucking stall divider", x0 - .1f, x0, floor, floor + KnDividerH, Mathf.Min(chest, wall), Mathf.Max(chest, wall));
                    // The small wooden block of two steps on the straw before its saddle (the riders come from the east),
                    // its top at the knight's belly.
                    var low = YardKit.Span(b.parent, "KS bucking knight mounting block 1", V(x + KnWoodMidX, floor, mid - KnWoodHalfZ), V(x + KnWoodX, floor + KnWoodH, mid + KnWoodHalfZ), Wood, YardKit.Solid.NoClimb);
                    low.AddComponent<CourseFloor>();
                    var high = YardKit.Span(b.parent, "KS bucking knight mounting block 2", V(x + KnBackX1, floor, mid - KnWoodHalfZ), V(x + KnWoodMidX, floor + KnWoodTop, mid + KnWoodHalfZ), Wood, YardKit.Solid.NoClimb);
                    high.AddComponent<CourseFloor>();
                    // The horse on the straw: pivot at its front feet (its chest), turned so its own x runs from rump to
                    // head across the bridge (BuckingKnights.Turn), kinematic - bucking, the body itself lifts its rump. Its
                    // collider is the whole body down to the straw (nobody slips under its belly), unseen; the barrel, legs,
                    // neck and head are pictures.
                    var fig = new GameObject("KS bucking knight " + (r + 1) + (l == 0 ? " S" : " N")).transform;
                    fig.SetParent(g, false);
                    fig.localPosition = V(x, floor, chest);
                    fig.localRotation = BuckingKnights.Turn(l, 0f);
                    var rb = fig.gameObject.AddComponent<Rigidbody>();
                    rb.isKinematic = true;
                    rb.useGravity = false;
                    var body = YardKit.Span(fig, "KS bucking knight body", V(-length, 0f, -KnHalfW), V(0f, KnBackH, KnHalfW), KnightWood, YardKit.Solid.NoClimb);
                    body.AddComponent<CourseFloor>();
                    body.GetComponent<Renderer>().enabled = false;
                    Picture(fig, "KS bucking knight barrel", V(-length * .5f, (KnBellyY + KnBackH) * .5f, 0f), V(length, KnBackH - KnBellyY, 2f * KnHalfW), KnightWood);
                    Picture(fig, "KS bucking knight rump", V(-length + .3f, KnBackH - .05f, 0f), V(.6f, .24f, 2f * KnHalfW - .1f), KnightWood);
                    for (int leg = 0; leg < 4; leg++)
                    {
                        float lx = leg < 2 ? -.3f : -length + .35f, lz = (leg % 2 == 0 ? -1f : 1f) * (KnHalfW - .18f);
                        Picture(fig, "KS bucking knight leg", V(lx, KnBellyY * .5f, lz), V(.32f, KnBellyY, .32f), KnightWood);
                        Picture(fig, "KS bucking knight hoof", V(lx, .07f, lz), V(.36f, .16f, .36f), Shadow);
                    }
                    Picture(fig, "KS bucking knight tail", V(-length - .09f, KnBackH - .65f, 0f), V(.18f, 1.2f, .16f), Mane, Quaternion.Euler(0f, 0f, -15f));
                    // The saddle in the middle of its back: the cloth, the seat, a pommel before and a cantle behind
                    // (pictures - nothing to trip on), and the stirrups hanging at its sides.
                    float sx = -length * .5f;
                    Picture(fig, "KS bucking knight saddle cloth", V(sx, KnBackH + .01f, 0f), V(1.4f, .03f, 2f * KnHalfW + .1f), Look.Comb);
                    Picture(fig, "KS bucking knight saddle cloth S", V(sx, KnBackH - .25f, -KnHalfW - .03f), V(1.3f, .52f, .04f), Look.Comb);
                    Picture(fig, "KS bucking knight saddle cloth N", V(sx, KnBackH - .25f, KnHalfW + .03f), V(1.3f, .52f, .04f), Look.Comb);
                    Picture(fig, "KS bucking knight saddle seat", V(sx, KnBackH + .04f, 0f), V(1.1f, .05f, 2f * KnHalfW - .15f), Gold);
                    Picture(fig, "KS bucking knight saddle pommel", V(sx + .55f, KnBackH + .12f, 0f), V(.16f, .22f, 2f * KnHalfW - .3f), Gold);
                    Picture(fig, "KS bucking knight saddle cantle", V(sx - .55f, KnBackH + .17f, 0f), V(.16f, .3f, 2f * KnHalfW - .2f), Gold);
                    for (int sd = -1; sd <= 1; sd += 2)
                    {
                        Picture(fig, "KS bucking knight stirrup leather", V(sx + .1f, KnBackH - .42f, sd * (KnHalfW + .06f)), V(.06f, .7f, .02f), Shadow);
                        Picture(fig, "KS bucking knight stirrup", V(sx + .1f, KnBackH - .82f, sd * (KnHalfW + .06f)), V(.18f, .12f, .07f), Gold);
                    }
                    // Neck and head rise from its chest and look out over the straw before it (the sheet's knights hold their
                    // heads high), clear of the wall's planks; a crossed calm horse bows them.
                    var head = new GameObject("KS bucking knight head pivot").transform;
                    head.SetParent(fig, false);
                    head.localPosition = V(-.35f, KnBackH - .1f, 0f);
                    Picture(head, "KS bucking knight neck", V(.15f, .75f, 0f), V(.6f, 1.5f, .5f), KnightWood, Quaternion.Euler(0f, 0f, -15f));
                    Picture(head, "KS bucking knight mane", V(-.12f, .8f, 0f), V(.14f, 1.45f, .12f), Mane, Quaternion.Euler(0f, 0f, -15f));
                    Picture(head, "KS bucking knight head", V(.5f, 1.55f, 0f), V(.9f, .45f, .42f), KnightWood, Quaternion.Euler(0f, 0f, -25f));
                    Picture(head, "KS bucking knight muzzle", V(.9f, 1.36f, 0f), V(.22f, .28f, .36f), Shadow, Quaternion.Euler(0f, 0f, -25f));
                    var ear = Picture(head, "KS bucking knight ears", V(.12f, 1.85f, 0f), V(.13f, .3f, .36f), Mane);
                    figures[r * 2 + l] = fig;
                    heads[r * 2 + l] = head;
                    ears[r * 2 + l] = ear.GetComponent<Renderer>();
                }
            }
            MiddleFence(b);
            g.gameObject.AddComponent<BuckingKnights>().Configure(figures, heads, ears, Mane, Look.Comb, deck, KnFloorH, KnBackH, KnBackX0, KnBackX1, KnBlockX, KnStrawX1, BridgeX1 - 1.4f);
            // The bridge's horse masters at the gatehouse end (pictures).
            Person(b.parent, "KS horse master", V(6.9f, deck, GatePostZ0 + .5f), Figure);
            Person(b.parent, "KS horse master", V(6.9f, deck, GatePostZ1 - .5f), Figure);
        }
    }
}
