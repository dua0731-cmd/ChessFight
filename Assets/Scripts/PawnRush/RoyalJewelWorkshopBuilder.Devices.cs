using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;
using Look = ChessFight.PawnRush.RoyalClockTowerLook;
using T = ChessFight.PawnRush.RoyalJewelWorkshopTimes;

namespace ChessFight.PawnRush
{
    // The workshop's machines (R1123 design v0.1 ① - ⑦, and after the user's first run, 12-20): the swinging sieves over
    // the first dust pit and the raw-stone claws over the causeway by the second, the three jewels and their lights (ridden:
    // LightRides; the notched pedestal, the mirrors and the chain loop parked while LightsFixed), the stone-saw carts, the
    // grindstone row in its water troughs, the polishing arms over lights 2 and 3, and the two prisms with their rings and
    // catching frames (R1123 after the first run, 12-20). What moves is
    // purple, what cannot be held slate, a warning red. Their clocks and
    // behaviour are RoyalJewelWorkshopMovers.cs, RoyalJewelWorkshopClaws.cs, RoyalJewelWorkshopRide.cs,
    // RoyalJewelWorkshopArms.cs and RoyalJewelWorkshopPrisms.cs.
    public static partial class RoyalJewelWorkshopBuilder
    {
        public const float ShaftY = 9.8f, RopeW = .07f, JewelBack = 1.6f, BeltY = 12.5f;

        // ------------------------------------------------------------------ ① the swinging sieves

        static void Sieves(CourseBuilder b)
        {
            var at = b.Group("JW sieve shafts (pictures)");
            for (int l = 0; l < T.LineStart.Length; l++)
            {
                Vector2 d = T.LineDir[l];
                Vector3 way = V(d.x, 0f, d.y), across = Vector3.Cross(Vector3.up, way);
                for (int k = 0; k < T.LineSieves[l]; k++)
                {
                    Vector2 c = T.SieveAt(l, k);
                    var sieve = new GameObject("JW sieve " + (l + 1) + "-" + (k + 1)).transform;
                    sieve.SetParent(b.parent, false);
                    sieve.localPosition = V(c.x, YardY, c.y);
                    Vector3 size = YardKit.Abs(way * T.SieveL + across * T.SieveW);
                    size.y = T.SieveThick;
                    YardKit.Box(sieve, "JW sieve bed", V(0f, -T.SieveThick * .5f, 0f), size, Look.Mover, YardKit.Solid.NoClimb);
                    // The mesh under it and the four ropes up to the shaft (pictures, carried with it).
                    Picture(sieve, "JW sieve mesh", V(0f, -T.SieveThick - .05f, 0f), YardKit.Abs(way * (T.SieveL - .3f) + across * (T.SieveW - .3f)) + Vector3.up * .06f, Heap);
                    for (int i = 0; i < 4; i++)
                    {
                        float a = (i < 2 ? -1f : 1f) * (T.SieveL * .5f - .25f), s = (i % 2 == 0 ? -1f : 1f) * (T.SieveW * .5f - .25f);
                        Picture(sieve, "JW sieve rope", way * a + across * s + Vector3.up * (ShaftY * .5f), V(RopeW, ShaftY, RopeW), Iron);
                    }
                    sieve.gameObject.AddComponent<SwingingSieve>().Configure(l, k, way);
                }
                // The shaft over the line (a crank at the start end turns it), hung from the ceiling.
                Vector2 s0 = T.LineStart[l], s1 = s0 + d * T.LineLength(l), mid = (s0 + s1) * .5f;
                YardKit.Cylinder(at, "JW sieve shaft", V(mid.x, ShaftY + .2f, mid.y), way, .35f, T.LineLength(l), Iron, YardKit.Solid.None);
                foreach (var end in new[] { s0, s1 })
                    Picture(at, "JW sieve shaft hanger", V(end.x, (ShaftY + Ceiling) * .5f, end.y), V(.2f, Ceiling - ShaftY, .2f), Iron);
                YardKit.Cylinder(at, "JW sieve crank wheel", V(s0.x, ShaftY + .2f, s0.y), way, 1.6f, .12f, Brass, YardKit.Solid.None);
            }
        }

        // ------------------------------------------------------------------ ① the raw-stone claws (the west row)

        // ① The claws that pick players (R1123, 12-22; RawStoneClaw, JewelClawRules): the gantries over the causeway (standing),
        // two runways under them along it, and a claw's bridge, trolley, rope, hub and jaws (pictures, posed by RawStoneClaw).
        // No mark on the floor: the claw's shadow and its own body warn (RoyalJewelWorkshopFx).
        static void Claws(CourseBuilder b)
        {
            var at = b.Group("JW claw gantries (pictures)");
            foreach (float z in T.ClawZ)
            {
                PictureSpan(at, "JW claw gantry", V(HallX0, T.ClawRailY, z - .2f), V(T.CauseX1 + 1f, T.ClawRailY + .4f, z + .2f), Iron);
                foreach (float x in new[] { HallX0 + .5f, T.CauseX1 + .5f })
                    Picture(at, "JW claw gantry hanger", V(x, (T.ClawRailY + .4f + Ceiling) * .5f, z), V(.2f, Ceiling - T.ClawRailY - .4f, .2f), Iron);
            }
            foreach (float x in T.ClawRunX)
                PictureSpan(b.parent, "JW claw runway", V(x - .13f, T.ClawRunTop - T.ClawRunH, T.ClawRunZ0), V(x + .13f, T.ClawRunTop, T.ClawRunZ1), Iron);
            for (int k = 0; k < T.ClawZ.Length; k++)
            {
                var claw = new GameObject("JW raw-stone claw " + (k + 1)).transform;
                claw.SetParent(b.parent, false);
                var bridge = new GameObject("JW claw bridge").transform;
                bridge.SetParent(claw, false);
                PictureSpan(bridge, "JW claw bridge (beam)", V(T.ClawRunX[0] - .35f, T.ClawBridgeY - T.ClawBridgeH * .5f, -.16f),
                            V(T.ClawRunX[1] + .2f, T.ClawBridgeY + T.ClawBridgeH * .5f, .16f), Look.Mover);
                var trolley = Picture(claw, "JW claw trolley", Vector3.zero, V(1f, .5f, .8f), Look.Mover).transform;
                var rope = Picture(claw, "JW claw rope", Vector3.zero, V(.08f, 1f, .08f), Iron).transform;
                var hub = new GameObject("JW claw hub").transform;
                hub.SetParent(claw, false);
                Picture(hub, "JW claw hub (box)", Vector3.zero, V(.9f, .5f, .9f), Look.Mover);
                var jaws = new Transform[3];
                for (int j = 0; j < jaws.Length; j++)
                {
                    jaws[j] = new GameObject("JW claw jaw").transform;
                    jaws[j].SetParent(hub, false);
                    Picture(jaws[j], "JW claw jaw (prong)", V(0f, -T.ClawJaw * .5f, .4f), V(.18f, T.ClawJaw, .14f), Look.Mover);
                    Picture(jaws[j], "JW claw jaw (tip)", V(0f, -T.ClawJaw + .05f, .28f), V(.18f, .14f, .3f), Look.Mover);
                }
                claw.gameObject.AddComponent<RawStoneClaw>().Configure(k, bridge, trolley, rope, hub, jaws);
            }
        }

        // ------------------------------------------------------------------ ② ④ ⑤end the jewels and their lights

        // The jewel stands on its plate's back edge, JewelBack behind the plate's middle from where its light goes.
        static Vector3 JewelOn(Vector3 plate, Vector3 aim)
        {
            Vector3 d = aim - plate;
            d.y = 0f;
            d = d.sqrMagnitude > 1e-4f ? d.normalized : Vector3.forward;
            return plate - d * JewelBack + Vector3.up * T.JewelUp;
        }

        static void Beams(CourseBuilder b)
        {
            b.parent.gameObject.AddComponent<LightRides>();   // the rides on every light (the prisms' too)
            Beam(b, JewelBeam.Pedestal, Plate1, Vector3.zero, Frame1, Land1);
            Beam(b, JewelBeam.Swinging, Plate2, Mirror1, Frame2, Land2);
            Beam(b, JewelBeam.Loop, Plate3, Mirror2, Frame3, Land3);
        }

        static void Beam(CourseBuilder b, int index, Vector3 plate, Vector3 mirror, Vector3 frame, Vector3 landing)
        {
            bool bent = index != JewelBeam.Pedestal;
            Vector3 end = frame + Vector3.up * T.JewelUp;
            Vector3 jewel = JewelOn(plate, bent ? mirror : end);
            var t = new GameObject("JW light " + (index + 1)).transform;
            t.SetParent(b.parent, false);

            // The plate (a picture on the floor), the jewel on its stand.
            YardKit.Cylinder(t, "JW jewel plate", plate + Vector3.up * .03f, Vector3.up, PlateR * 2f, .06f, Plate, YardKit.Solid.None);
            Transform pedestal = null;
            if (bent)
                YardKit.Cylinder(t, "JW jewel stand", V(jewel.x, plate.y + (T.JewelUp - .35f) * .5f, jewel.z), Vector3.up, .7f, T.JewelUp - .35f, Brass, YardKit.Solid.None);
            else
            {
                pedestal = new GameObject("JW notched pedestal").transform;
                pedestal.SetParent(t, false);
                pedestal.localPosition = V(jewel.x, plate.y, jewel.z);
                YardKit.Cylinder(pedestal, "JW pedestal drum", V(0f, (T.JewelUp - .35f) * .5f, 0f), Vector3.up, .9f, T.JewelUp - .35f, Brass, YardKit.Solid.None);
                for (int n = 0; n < T.Notches; n++)
                {
                    var turn = Quaternion.Euler(0f, n * 120f, 0f);
                    Picture(pedestal, "JW pedestal notch", turn * V(0f, (T.JewelUp - .35f) * .5f, .48f), V(.22f, T.JewelUp - .4f, .14f), n == T.PedRight ? Look.Comb : Iron, turn);
                }
            }
            YardKit.Ball(t, "JW jewel", jewel, .7f, Gem, YardKit.Solid.None);
            // The gold ring on the plate where one steps into the light (the mouth's middle).
            Vector3 aim = (bent ? mirror : end) - jewel;
            aim.y = 0f;
            Vector3 ring = V(jewel.x, plate.y, jewel.z) + aim.normalized * ((T.MouthFrom + T.MouthTo) * .5f);
            YardKit.Cylinder(t, "JW light's ring", ring + Vector3.up * .07f, Vector3.up, T.RingD, .04f, Brass, YardKit.Solid.None);
            YardKit.Cylinder(t, "JW light's ring (inside)", ring + Vector3.up * .08f, Vector3.up, T.RingD - .3f, .04f, Plate, YardKit.Solid.None);

            // The light: one or two lines and its bright end (posed on the clock).
            var first = Picture(t, "JW light (to the " + (bent ? "mirror" : "frame") + ")", jewel, Vector3.one * T.BeamThick, Shine).transform;
            var second = Picture(t, "JW light (to the frame)", jewel, Vector3.one * T.BeamThick, Shine).transform;
            var endBall = YardKit.Ball(t, "JW light's end", end, .35f, LightEnd, YardKit.Solid.None).transform;

            // The mirror: the swinging one on pulleys and a counterweight, the fixed one on a bracket from the ceiling.
            Transform panel = null;
            if (bent)
            {
                panel = new GameObject(index == JewelBeam.Swinging ? "JW swinging mirror" : "JW fixed mirror").transform;
                panel.SetParent(t, false);
                panel.localPosition = mirror;
                Picture(panel, "JW mirror glass", Vector3.zero, V(2.2f, 1.6f, .08f), MirrorGlass);
                Picture(panel, "JW mirror back", V(0f, 0f, -.08f), V(2.4f, 1.8f, .06f), Wood);
                foreach (float side in new[] { -1f, 1f })
                    Picture(t, "JW mirror rope", V(mirror.x + side * 1.1f, (mirror.y + 1f + Ceiling) * .5f, mirror.z), V(RopeW, Ceiling - mirror.y - 1f, RopeW), Iron);
                if (index == JewelBeam.Swinging)
                {
                    YardKit.Cylinder(t, "JW mirror pulley", V(mirror.x, Ceiling - 1.2f, mirror.z), Vector3.forward, 1.2f, .3f, Brass, YardKit.Solid.None);
                    Picture(t, "JW mirror counterweight rope", V(mirror.x + 2.2f, (Ceiling - 1.2f + 20f) * .5f, mirror.z), V(RopeW, Ceiling - 21.2f, RopeW), Iron);
                    Picture(t, "JW mirror counterweight", V(mirror.x + 2.2f, 19.4f, mirror.z), V(.9f, 1.2f, .9f), Iron);
                }
            }

            // Where the light ends (R1123, the user 12-21: "빛 끝에 이 구조물 다른 잘 어울리는 걸로 교체" - it was a gold cradle on two
            // legs, from the days a light had to be steered into it): a standing gold hoop on the floor the light goes through,
            // the start's floor ring stood up - one rides out through it and is set down just past it. The chain loop's rides
            // its loop (parked while LightsFixed).
            Transform loopFrame = null;
            Vector3 from = bent ? mirror : jewel, inward = end - from;
            inward.y = 0f;
            inward.Normalize();
            var hoop = new GameObject(index != JewelBeam.Loop ? "JW light's end hoop" : "JW chain-loop hoop").transform;
            hoop.SetParent(t, false);
            hoop.localPosition = end;
            hoop.localRotation = Quaternion.LookRotation(inward, Vector3.up);
            Hoop(hoop, end.y - frame.y);
            if (index == JewelBeam.Loop)
            {
                loopFrame = hoop;
                ChainLoop(t);
            }

            t.gameObject.AddComponent<JewelBeam>().Configure(index, jewel, mirror, end, landing, 0f, plate, first, second, endBall, pedestal, panel, loopFrame);
        }

        // ------------------------------------------------------------------ ④ ⑤end the polishing arms

        // Over each light's second leg (T.ArmLight, ArmAt of it): an iron rod from the ceiling down to a brass hub ArmHang over
        // the ridden line, the arm swinging on the hub across the light and its purple pad with a red rim (pictures, no
        // collider; PolishArm poses them on the clock).
        static void Arms(CourseBuilder b)
        {
            var beams = b.parent.GetComponentsInChildren<JewelBeam>(true);
            for (int k = 0; k < T.ArmLight.Length; k++)
            {
                JewelBeam beam = null;
                foreach (var one in beams) if (one.Index == T.ArmLight[k]) beam = one;
                if (beam == null) continue;
                var t = new GameObject("JW polishing arm " + (k + 1)).transform;
                t.SetParent(b.parent, false);
                var arm = t.gameObject.AddComponent<PolishArm>();
                arm.Configure(k, beam, null);
                Vector3 on = beam.Way.Point(arm.S, out Vector3 dir), hub = on + Vector3.up * T.ArmHang;
                Vector3 flat = new Vector3(dir.x, 0f, dir.z).normalized;
                Picture(t, "JW polishing arm's rod", V(hub.x, (hub.y + Ceiling) * .5f, hub.z), V(.14f, Ceiling - hub.y, .14f), Iron);
                var hubT = new GameObject("JW polishing arm's hub").transform;
                hubT.SetParent(t, false);
                hubT.localPosition = hub;
                hubT.localRotation = Quaternion.LookRotation(flat, Vector3.up);
                YardKit.Cylinder(hubT, "JW polishing arm's axle", Vector3.zero, Vector3.forward, .5f, .7f, Brass, YardKit.Solid.None);
                var swing = new GameObject("JW polishing arm (swings)").transform;
                swing.SetParent(hubT, false);
                float bar = T.ArmHang - T.ArmPadH * .5f;
                Picture(swing, "JW polishing arm", V(0f, -bar * .5f, 0f), V(.2f, bar, .2f), Iron);
                Picture(swing, "JW polishing pad", V(0f, -T.ArmHang, 0f), V(T.ArmPadW, T.ArmPadH, T.ArmPadD), Look.Mover);
                Picture(swing, "JW polishing pad's rim", V(0f, -T.ArmHang - T.ArmPadH * .5f - .04f, 0f), V(T.ArmPadW * .9f, .08f, T.ArmPadD * .9f), Look.Comb);
                arm.Configure(k, beam, swing);
                arm.PosePicture(0.0);
            }
        }

        // A standing gold hoop across this object's z (pictures, nothing solid: one rides through it): HoopR round the light,
        // its foot `up` under it on the floor in a brass shoe, an inner ring of the jewels' plate colour like the floor ring's.
        static void Hoop(Transform at, float up)
        {
            const int pieces = 20;
            float r = T.HoopR, centre = r - up + .05f;   // the hoop stands on the floor; the light goes through above its middle
            float piece = 2f * r * Mathf.Sin(Mathf.PI / pieces) + .03f, inner = r - .16f, pieceIn = 2f * inner * Mathf.Sin(Mathf.PI / pieces) + .02f;
            for (int k = 0; k < pieces; k++)
            {
                float a = (k + .5f) * 360f / pieces, rad = a * Mathf.Deg2Rad;
                Picture(at, "JW hoop", V(Mathf.Sin(rad) * r, centre + Mathf.Cos(rad) * r, 0f), V(piece, .16f, .2f), Brass, Quaternion.Euler(0f, 0f, -a));
                Picture(at, "JW hoop (inside)", V(Mathf.Sin(rad) * inner, centre + Mathf.Cos(rad) * inner, 0f), V(pieceIn, .06f, .12f), Plate, Quaternion.Euler(0f, 0f, -a));
            }
            Picture(at, "JW hoop's shoe", V(0f, -up + .1f, 0f), V(1.1f, .2f, .7f), Brass);
            foreach (float s in new[] { -1f, 1f })
                Picture(at, "JW hoop's knob", V(s * (r + .08f), centre, 0f), V(.22f, .22f, .22f), Brass);
        }

        // The chain loop on the polishing loft's floor (a picture): its four runs and a sprocket at each corner.
        static void ChainLoop(Transform at)
        {
            float y = PolishY + .05f;
            PictureSpan(at, "JW chain (south run)", V(T.LoopX0, PolishY, T.LoopZ0 - .08f), V(T.LoopX1, y, T.LoopZ0 + .08f), Iron);
            PictureSpan(at, "JW chain (north run)", V(T.LoopX0, PolishY, T.LoopZ1 - .08f), V(T.LoopX1, y, T.LoopZ1 + .08f), Iron);
            PictureSpan(at, "JW chain (west run)", V(T.LoopX0 - .08f, PolishY, T.LoopZ0), V(T.LoopX0 + .08f, y, T.LoopZ1), Iron);
            PictureSpan(at, "JW chain (east run)", V(T.LoopX1 - .08f, PolishY, T.LoopZ0), V(T.LoopX1 + .08f, y, T.LoopZ1), Iron);
            foreach (float x in new[] { T.LoopX0, T.LoopX1 })
                foreach (float z in new[] { T.LoopZ0, T.LoopZ1 })
                    YardKit.Cylinder(at, "JW chain sprocket", V(x, PolishY + .06f, z), Vector3.up, .5f, .12f, Brass, YardKit.Solid.None);
        }

        // ------------------------------------------------------------------ ③ the stone-saw carts

        // Pictures' measures (jw_a04.py's): half the rails' gauge (under the posts' wheels), the saw's middle before the wall.
        const float CartGauge = 1.35f, SawIn = .05f;

        static void Carts(CourseBuilder b)
        {
            var at = b.Group("JW saws and rails (pictures)");
            float hx = T.CartLen * .5f - .15f, hz = T.CartDepth * .5f - .15f, postH = T.CartTop - .2f;
            for (int c = 0; c < T.CartZ.Length; c++)
            {
                float z = T.CartZ[c];
                foreach (float s in new[] { -1f, 1f })
                    PictureSpan(at, "JW cart rail", V(StripX0, SawY, z + s * CartGauge - .06f), V(HallX1, SawY + .04f, z + s * CartGauge + .06f), Iron);
                // The round saw at the east wall, along the cart's way: it spins while its cart is in, its near half out of the wall.
                var saw = new GameObject("JW round saw " + (c + 1)).transform;
                saw.SetParent(at, false);
                saw.localPosition = V(HallX1 - SawIn, SawY + 1.7f, z);
                YardKit.Cylinder(saw, "JW saw blade", Vector3.zero, Vector3.forward, 2.6f, .08f, Iron, YardKit.Solid.None);
                for (int i = 0; i < 8; i++)
                {
                    var turn = Quaternion.Euler(0f, 0f, i * 45f);
                    Picture(saw, "JW saw tooth", turn * V(0f, 1.32f, 0f), V(.18f, .22f, .1f), Look.Comb, turn);
                }
                PictureSpan(at, "JW saw housing", V(HallX1 - .3f, SawY, z - 1.6f), V(HallX1, SawY + 3.4f, z + 1.6f), Wood);

                // The cart: four posts, the gantry over them and the raw stone slung between. What is solid is the model's own
                // shape (12-25, the user: "수레 콜라이더 상자가 판정이 너무 넓어 수레에 맞게 판정하게 해"): the posts, the wheels under them,
                // the head and the stone's chipped outline (SlungStone); the way under the stone and between the posts is open.
                var cart = new GameObject("JW saw cart " + (c + 1)).transform;
                cart.SetParent(b.parent, false);
                cart.localPosition = V(T.CartWEnd, SawY, z);
                foreach (float sx in new[] { -1f, 1f })
                    foreach (float sz in new[] { -1f, 1f })
                    {
                        YardKit.Box(cart, "JW cart post", V(sx * hx, postH * .5f, sz * hz), V(T.CartPost, postH, T.CartPost), Look.Mover, YardKit.Solid.NoClimb);
                        YardKit.Box(cart, "JW cart post", V(sx * T.CartWheelX, T.CartWheelTop * .5f, sz * hz), V(T.CartWheelLen, T.CartWheelTop, T.CartPost), Look.Mover, YardKit.Solid.NoClimb);
                    }
                foreach (float sz in new[] { -1f, 1f })
                    YardKit.Box(cart, "JW cart beam", V(0f, T.CartTop - T.CartHead * .5f, sz * hz), V(T.CartLen, T.CartHead, .24f), Look.Mover, YardKit.Solid.NoClimb);
                YardKit.Box(cart, "JW cart cross beam", V(0f, postH + .1f, 0f), V(.3f, .2f, T.CartDepth), Look.Mover, YardKit.Solid.NoClimb);
                YardKit.Box(cart, "JW raw stone (slung)", V(0f, (T.CartClear + T.CartStoneTop) * .5f, 0f),
                            V(T.CartStoneHalf * 2f, T.CartStoneTop - T.CartClear, 1.8f), Heap, YardKit.Solid.None);
                SlungStone(cart);
                foreach (float sx in new[] { -1.4f, 1.4f })
                    Picture(cart, "JW stone sling", V(sx, (T.CartStoneTop + postH) * .5f, 0f), V(.08f, postH - T.CartStoneTop, .08f), Iron);
                cart.gameObject.AddComponent<SawCart>().Configure(c, saw);
            }
            // The chain that pulls them, along the east wall (a picture).
            PictureSpan(at, "JW cart chain", V(HallX1 - .2f, SawY + .1f, T.CartZ[0] - 1.6f), V(HallX1 - .05f, SawY + .25f, T.CartZ[T.CartZ.Length - 1] + 1.6f), Iron);
        }

        // The slung stone as the model has it (JW_SawCart's "raw_aqua"): its outermost corner in 90 directions round it.
        static readonly Vector3[] StoneCorners =
        {
            V(1.94f, 2.56f, -.86f), V(-1.57f, 2.48f, .79f), V(.82f, 2.6f, -.9f), V(1.94f, 2.43f, .74f), V(-2.05f, 2.57f, -.74f), V(-1.8f, 2.46f, .65f),
            V(-.48f, 2.58f, -.89f), V(-2.07f, 2.58f, -.34f), V(.74f, 2.52f, .82f), V(-1.93f, 2.52f, -.82f), V(-2.06f, 2.15f, .61f), V(-2.11f, 2.17f, -.9f),
            V(-1.98f, 1.86f, .84f), V(1.94f, 2.12f, .84f), V(-1.75f, 1.86f, .88f), V(-2.09f, 1.43f, .89f), V(1.94f, 1.13f, -.9f), V(1.94f, 1.72f, .89f),
            V(-2.11f, 1.43f, -.9f), V(1.94f, .99f, -.9f), V(-2.02f, .74f, -.86f), V(1.94f, .75f, .85f), V(-2.09f, .85f, .48f), V(1.13f, .7f, .9f),
            V(1.94f, .7f, .62f), V(-2.02f, 1.16f, .86f), V(-1.85f, .82f, .79f), V(1.94f, .7f, -.62f), V(-1.72f, .73f, -.87f), V(-2.11f, .7f, -.07f),
            V(.77f, .75f, -.85f), V(1.94f, .7f, .08f),
        };
        static Mesh stoneHull;

        static void SlungStone(Transform cart)
        {
            if (stoneHull == null)
            {
                // a convex hull needs only the corners, but a mesh without a triangle is not taken
                var tris = new int[(StoneCorners.Length - 2) * 3];
                for (int i = 0; i < StoneCorners.Length - 2; i++) { tris[i * 3 + 1] = i + 1; tris[i * 3 + 2] = i + 2; }
                stoneHull = new Mesh { name = "JW slung stone", hideFlags = HideFlags.HideAndDontSave, vertices = StoneCorners, triangles = tris };
            }
            var stone = new GameObject("JW raw stone (solid)");
            stone.transform.SetParent(cart, false);
            var hull = stone.AddComponent<MeshCollider>();
            hull.convex = true;
            hull.sharedMesh = stoneHull;
            stone.AddComponent<NoClimbSurface>();
        }

        // A railing on a wall top (cannot be held, the camera sees through it): posts at most 2 m apart and two bars.
        static void Railing(CourseBuilder b, string name, float x0, float x1, float z0, float z1, float y, float height)
        {
            bool alongX = x1 - x0 >= z1 - z0;
            float length = alongX ? x1 - x0 : z1 - z0;
            int n = Mathf.Max(1, Mathf.CeilToInt(length / 2f));
            for (int i = 0; i <= n; i++)
            {
                float u = Mathf.Lerp(.06f, length - .06f, (float)i / n);
                if (alongX) Block(b, name + " post", x0 + u - .06f, x0 + u + .06f, y, y + height, z0, z1);
                else Block(b, name + " post", x0, x1, y, y + height, z0 + u - .06f, z0 + u + .06f);
            }
            foreach (var (lo, hi) in new[] { (.4f, .52f), (height - .12f, height) })
                Block(b, name + " bar", x0, x1, y + lo, y + hi, z0, z1);
        }

        // ------------------------------------------------------------------ ⑤ the grindstone row

        static void Grindstones(CourseBuilder b)
        {
            float stoneY = GrindY + T.StoneOver - T.StoneD * .5f, floorY = GrindY - T.TroughD, low = floorY - .5f;
            float w = TroughWall;
            // The troughs: floors (under their dead zones, Course), walls that cannot be held (a rail where the vat is behind them).
            Deck(b, "JW grinding trough 1 (floor)", StripX0 + w, HallX1, Row1Z0 + w, Row1Z1 - w, floorY, .5f);
            Deck(b, "JW grinding trough 2 (floor)", Row2X0 + w, Row2X1 - w, GrindWingZ0 + w, GrindZ1 - w, floorY, .5f);
            Block(b, "JW trough 1 west wall (railed)", StripX0, StripX0 + w, low, GrindY, Row1Z0, Row1Z1);
            Railing(b, "JW trough 1 west rail", StripX0, StripX0 + w, Row1Z0, Row1Z1, GrindY, TroughRail);
            Block(b, "JW trough 1 south wall", StripX0 + w, HallX1, low, GrindY, Row1Z0, Row1Z0 + w);
            Block(b, "JW trough 1 north wall", StripX0 + w, HallX1, low, GrindY, Row1Z1 - w, Row1Z1);
            Block(b, "JW trough 2 south wall (railed)", Row2X0, Row2X1, low, GrindY, GrindWingZ0, GrindWingZ0 + w);
            Block(b, "JW trough 2 north wall (railed)", Row2X0, Row2X1, low, GrindY, GrindZ1 - w, GrindZ1);
            Railing(b, "JW trough 2 south rail", Row2X0, Row2X1, GrindWingZ0, GrindWingZ0 + w, GrindY, TroughRail);
            Railing(b, "JW trough 2 north rail", Row2X0, Row2X1, GrindZ1 - w, GrindZ1, GrindY, TroughRail);
            Block(b, "JW trough 2 west wall", Row2X0, Row2X0 + w, low, GrindY, GrindWingZ0 + w, GrindZ1 - w);
            Block(b, "JW trough 2 east wall", Row2X1 - w, Row2X1, low, GrindY, GrindWingZ0 + w, GrindZ1 - w);
            var water = b.Group("JW trough water (pictures)");
            PictureSpan(water, "JW trough 1 water", V(StripX0 + w, TroughY - .05f, Row1Z0 + w), V(HallX1, TroughY, Row1Z1 - w), YardKit.Water);
            PictureSpan(water, "JW trough 2 water", V(Row2X0 + w, TroughY - .05f, GrindWingZ0 + w), V(Row2X1 - w, TroughY, GrindZ1 - w), YardKit.Water);
            // (No ladder out since 12-25: the water ends a run, Course.)

            // The stones, the steps between them and the belts from their shafts.
            var belts = b.Group("JW grindstone belts (pictures)");
            for (int k = 0; k < T.StoneN; k++)
            {
                Vector2 c = T.StoneAt(k), wv = T.StoneWay(k);
                Vector3 way = V(wv.x, 0f, wv.y), axis = Vector3.Cross(Vector3.up, way);
                var top = new GameObject("JW grindstone " + (k + 1)).transform;
                top.SetParent(b.parent, false);
                top.localPosition = V(c.x, stoneY, c.y);
                YardKit.Cylinder(top, "JW grindstone (stone)", Vector3.zero, axis, T.StoneD, T.StoneW, Look.Mover, YardKit.Solid.NoClimb);
                var wheel = new GameObject("JW grindstone wheel").transform;
                wheel.SetParent(top, false);
                var spokes = new GameObject("JW grindstone spokes").transform;
                spokes.SetParent(wheel, false);
                spokes.localRotation = Quaternion.FromToRotation(Vector3.right, axis);
                Material mark = T.RunsWith(k) ? Look.Rest : Look.Comb;
                foreach (float s in new[] { -1f, 1f })
                {
                    Picture(spokes, "JW spoke", V(s * (T.StoneW * .5f + .02f), 0f, 0f), V(.04f, T.StoneD * .92f, .24f), mark);
                    Picture(spokes, "JW spoke", V(s * (T.StoneW * .5f + .02f), 0f, 0f), V(.04f, .24f, T.StoneD * .92f), mark);
                }
                top.gameObject.AddComponent<GrindstoneTop>().Configure(k, way, wheel);

                // The belt: from the hub beside the stone up to the shaft, crossed where it runs with the pawn.
                Vector3 hub = V(c.x, stoneY, c.y) + axis * (T.StoneW * .5f + .25f), shaft = V(hub.x, BeltY, hub.z);
                foreach (float s in new[] { -1f, 1f })
                {
                    Vector3 a = hub + way * (s * .35f), z = shaft + way * ((T.RunsWith(k) ? -s : s) * .35f);
                    Strand(belts, "JW belt", a, z, .08f, T.RunsWith(k) ? Look.Rest : YardKit.WoodLight);
                }
            }
            for (int r = 0; r < 2; r++)
            {
                Vector2 c0 = T.StoneAt(r * T.RowSplit), c1 = T.StoneAt(r * T.RowSplit + T.RowSplit - 1), wv = T.StoneWay(r * T.RowSplit);
                Vector3 axis = Vector3.Cross(Vector3.up, V(wv.x, 0f, wv.y)) * (T.StoneW * .5f + .25f);
                Vector3 a = V(c0.x, BeltY, c0.y) + axis - V(wv.x, 0f, wv.y) * 1.5f, z = V(c1.x, BeltY, c1.y) + axis + V(wv.x, 0f, wv.y) * 1.5f;
                Strand(belts, "JW grinding shaft", a, z, .3f, Iron);
                foreach (var end in new[] { a, z })
                    Picture(belts, "JW grinding shaft hanger", V(end.x, (BeltY + Ceiling) * .5f, end.z), V(.2f, Ceiling - BeltY, .2f), Iron);
            }
            for (int j = 0; j <= T.RowSplit; j++)
            {
                float z = Row1Z0 + j * T.StonePitch, x = Row2X1 - j * T.StonePitch;
                Deck(b, "JW grindstone step (row 1)", RowX - T.StoneW * .5f, RowX + T.StoneW * .5f, z - T.StepL * .5f, z + T.StepL * .5f, GrindY + T.StepOver, T.StepDepth);
                Deck(b, "JW grindstone step (row 2)", x - T.StepL * .5f, x + T.StepL * .5f, Row2Z - T.StoneW * .5f, Row2Z + T.StoneW * .5f, GrindY + T.StepOver, T.StepDepth);
            }
        }

        // A straight bar from a to z (a picture).
        static GameObject Strand(Transform at, string name, Vector3 a, Vector3 z, float thick, Material material)
        {
            Vector3 d = z - a;
            if (d.sqrMagnitude < 1e-4f) return null;
            var turn = Quaternion.LookRotation(d.normalized, Mathf.Abs(d.normalized.y) > .99f ? Vector3.forward : Vector3.up);
            return Picture(at, name, (a + z) * .5f, V(thick, thick, d.magnitude), material, turn);
        }

        // A line of light that leaves out its stretch near the camera (LightLine: the prisms' lights are ridden too).
        static void LightStrand(Transform at, string name, Vector3 a, Vector3 z)
        {
            var go = Strand(at, name, a, z, T.BeamThick, Shine);
            if (go != null) go.AddComponent<LightLine>().Set(a, z, T.BeamThick);
        }

        // ------------------------------------------------------------------ ⑥ ⑦ the prisms

        // R1123 after the user's 12-20 shot of prism 1 ("여기 빛 세 갈래로 되어 있는 부분 명확하게 구조를 설계해줘 ... 한 보석에
        // 3갈래로 나눠져 있는데 이 구조는 유지를 해주고 ... 플레이어가 어디를 타야 할 지 이건 뭐지"): one crystal still splits
        // its light in three, and every part now points the way on, read in the order the light goes - it falls on the
        // crystal from the ceiling; three branches drop from it to the floor and run in brass channels into three gold rings
        // (the jewels' ring: step in and ride); in each ring the light rises and goes straight on - beside the other two,
        // never across - to an alike frame on the next level's lip ahead. No doorways, no posts.
        // The stone in the ceiling its light comes in by (12-25, a picture: jw_a05.light_well): its middle, its point under that.
        public const float LightStoneDrop = .95f, LightStonePoint = .67f;

        static void Prisms(CourseBuilder b)
        {
            var at = b.Group("JW prisms (pictures)");
            var mouths = new Vector3[PrismFrames.Frames];
            var floors = new Vector3[PrismFrames.Frames];
            var outward = new Vector3[PrismFrames.Frames];
            var landings = new Vector3[PrismFrames.Frames];
            var floorColliders = new Collider[PrismFrames.Frames];
            var pivots = new Transform[PrismFrames.Frames];
            var bars = new Renderer[PrismFrames.Frames * PrismFrames.BarsPerFrame];
            var lamps = new Renderer[PrismFrames.Frames];
            for (int k = 0; k < PrismFrames.PerPrism; k++)
            {
                // Prism 1: its rings across the polishing strip's north end, each frame on the north shelf's south lip due north.
                mouths[k] = V(ShelfFrameX[k], PolishY, Rings1Z);
                floors[k] = V(ShelfFrameX[k], ShelfY, ShelfZ0 - CatchOut * .5f);
                outward[k] = Vector3.back;
                landings[k] = V(ShelfFrameX[k], ShelfY, ShelfZ0 + CatchLand);
                // Prism 2: its rings down the north shelf's west part, each frame on the crown stand's east lip due west.
                int f = PrismFrames.PerPrism + k;
                mouths[f] = V(Rings2X, ShelfY, StandFrameZ[k]);
                floors[f] = V(StandX1 + CatchOut * .5f, StandY, StandFrameZ[k]);
                outward[f] = Vector3.right;
                landings[f] = V(StandX1 - CatchLand, StandY, StandFrameZ[k]);
            }

            // The catching frames: a floor, a gold frame and its tip lamp on a pivot at the floor's outer edge (all tip
            // together); the wall to the lip behind it stays.
            for (int f = 0; f < PrismFrames.Frames; f++)
            {
                Vector3 o = outward[f], side = Vector3.Cross(Vector3.up, o);
                Vector3 edge = floors[f] + o * (CatchOut * .5f);
                var pivot = new GameObject("JW catching frame " + (f / PrismFrames.PerPrism + 1) + "-" + (f % PrismFrames.PerPrism + 1)).transform;
                pivot.SetParent(b.parent, false);
                pivot.localPosition = edge;
                pivots[f] = pivot;
                var floor = YardKit.Box(pivot, "JW catching frame floor", -o * (CatchOut * .5f) - Vector3.up * .15f,
                                        YardKit.Abs(o * CatchOut + side * CatchW) + Vector3.up * .3f, Look.Floor, YardKit.Solid.NoClimb);
                floor.AddComponent<CourseFloor>();
                floorColliders[f] = floor.GetComponent<Collider>();
                float h = 1.5f, back = -.15f;   // low enough that the camera behind a landing sees over the next frame
                var parts = new[]
                {
                    YardKit.Box(pivot, "JW frame post", o * back + side * (CatchW * .5f - .1f) + Vector3.up * (h * .5f), YardKit.Abs(o * .15f + side * .15f) + Vector3.up * h, Brass, YardKit.Solid.None),
                    YardKit.Box(pivot, "JW frame post", o * back - side * (CatchW * .5f - .1f) + Vector3.up * (h * .5f), YardKit.Abs(o * .15f + side * .15f) + Vector3.up * h, Brass, YardKit.Solid.None),
                    YardKit.Box(pivot, "JW frame top", o * back + Vector3.up * h, YardKit.Abs(o * .15f + side * CatchW) + Vector3.up * .15f, Brass, YardKit.Solid.None),
                    YardKit.Box(pivot, "JW frame sill", o * back + Vector3.up * .1f, YardKit.Abs(o * .15f + side * CatchW) + Vector3.up * .12f, Brass, YardKit.Solid.None),
                };
                for (int i = 0; i < parts.Length; i++) bars[f * PrismFrames.BarsPerFrame + i] = parts[i].GetComponent<Renderer>();
                lamps[f] = YardKit.Ball(pivot, "JW frame tip lamp", o * back + Vector3.up * (h + .3f), .4f, LampOff, YardKit.Solid.None).GetComponent<Renderer>();
                // The wall between the frame and the lip (cannot be climbed over from the frame).
                Vector3 w0 = floors[f] - o * (CatchOut * .5f) - side * (CatchW * .5f), w1 = floors[f] - o * (CatchOut * .5f + .2f) + side * (CatchW * .5f);
                Block(b, "JW catching frame wall", Mathf.Min(w0.x, w1.x), Mathf.Max(w0.x, w1.x), floors[f].y, floors[f].y + CatchWallH, Mathf.Min(w0.z, w1.z), Mathf.Max(w0.z, w1.z));
            }

            // The prisms: a crystal on a brass stand (solid: walked round), the light that falls on it from the ceiling, and its
            // three branches - down to the floor, along a channel into the ring, up in the ring, straight on to the frame.
            Vector3[] prisms = { Prism1, Prism2 };
            for (int p = 0; p < 2; p++)
            {
                Vector3 foot = prisms[p], crystal = foot + Vector3.up * T.JewelUp;
                YardKit.Cylinder(b.parent, "JW prism stand", V(foot.x, foot.y + (T.JewelUp - .4f) * .5f, foot.z), Vector3.up, 1.2f, T.JewelUp - .4f, Brass, YardKit.Solid.NoClimb);
                Picture(at, "JW prism", crystal, V(.8f, .9f, .8f), Crystal, Quaternion.Euler(35f, 45f, 0f));
                LightStrand(at, "JW light (onto the prism)", V(foot.x, Ceiling - LightStoneDrop, foot.z), crystal);
                for (int k = 0; k < PrismFrames.PerPrism; k++)
                {
                    int f = p * PrismFrames.PerPrism + k;
                    Vector3 ring = mouths[f], flat = ring - foot;
                    flat.y = 0f;
                    flat.Normalize();
                    Vector3 drop = foot + flat * .9f + Vector3.up * .05f, inRing = ring + Vector3.up * .05f, rise = ring + Vector3.up * T.JewelUp;
                    LightStrand(at, "JW prism branch (down from the crystal)", crystal, drop);
                    Vector3 run = inRing - drop;
                    Picture(at, "JW prism branch's channel", (drop + inRing) * .5f - Vector3.up * .035f, V(.34f, .03f, run.magnitude), Brass, Quaternion.LookRotation(run.normalized, Vector3.up));
                    Strand(at, "JW prism branch (in its channel)", drop, inRing, .1f, Shine);
                    LightStrand(at, "JW prism branch (up in its ring)", inRing, rise);
                    LightStrand(at, "JW prism branch (on to its frame)", rise, floors[f] + Vector3.up * 1.2f);
                    // The gold ring where one steps in: the jewels' own (a ring on the floor = a light that is ridden).
                    YardKit.Cylinder(at, "JW prism ring", ring + Vector3.up * .07f, Vector3.up, T.RingD, .04f, Brass, YardKit.Solid.None);
                    YardKit.Cylinder(at, "JW prism ring (inside)", ring + Vector3.up * .08f, Vector3.up, T.RingD - .3f, .04f, Plate, YardKit.Solid.None);
                }
            }

            var frames = b.parent.gameObject.AddComponent<PrismFrames>();
            frames.Configure(mouths, new[] { 0f, -90f }, floors, outward, landings, new[] { 0f, -90f }, floorColliders, pivots, bars, lamps,
                             Brass, DarkFrame, LampOn, LampOff);
        }
    }
}
