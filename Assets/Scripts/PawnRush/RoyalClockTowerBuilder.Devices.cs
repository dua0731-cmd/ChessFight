using ChessFight.Gameplay;
using UnityEngine;
using Look = ChessFight.PawnRush.RoyalClockTowerLook;
using T = ChessFight.PawnRush.RoyalClockTowerTimes;

namespace ChessFight.PawnRush
{
    // The clock tower's devices, built at their reference poses (RoyalClockTowerMovers moves them on the clock;
    // RoyalClockTowerHammers keeps the noon chime hammers).
    public static partial class RoyalClockTowerBuilder
    {
        // ------------------------------------------------------------------ ① the pendulum

        static void Pendulum(CourseBuilder b)
        {
            var g = b.Group("CT pendulum");
            var pivot = new GameObject("CT pendulum pivot").transform;
            pivot.SetParent(g, false);
            pivot.localPosition = V(T.PivotX, T.PivotY, T.PivotZ);
            YardKit.Cylinder(pivot, "CT pendulum rod", V(0f, -T.Rod * .5f, 0f), Vector3.up, .18f, T.Rod, Brass, YardKit.Solid.None);
            // The lens: a brass disc on edge across the swing, solid and not held.
            var lens = YardKit.Cylinder(pivot, "CT pendulum lens", V(0f, -T.Rod, 0f), Vector3.forward, 2f * T.BobR, T.BobT, Brass, YardKit.Solid.NoClimb);
            YardKit.Cylinder(pivot, "CT pendulum lens boss", V(0f, -T.Rod, 0f), Vector3.forward, T.BobR, T.BobT + .2f, Gold, YardKit.Solid.None);
            pivot.gameObject.AddComponent<TowerPendulum>().Configure(lens.transform);
        }

        // ------------------------------------------------------------------ ② the winding drums, their weights and clockmakers

        static void Drums(CourseBuilder b)
        {
            var g = b.Group("CT winding drums");
            for (int i = 0; i < T.Drums; i++)
            {
                float zm = T.DrumMid(i), r = T.DrumD * .5f;
                // The crank comes off the drum's south quarter, clear of the pendulum's slot in the floor.
                float zc = T.DrumStart(i) + 2f;
                var root = new GameObject("CT winding drum " + (i + 1)).transform;
                root.SetParent(g, false);
                root.localPosition = V(T.DrumX, T.DrumY, zm);
                var body = YardKit.Cylinder(root, "CT winding drum " + (i + 1) + " body", Vector3.zero, Vector3.forward, T.DrumD, T.DrumL, Look.Mover, YardKit.Solid.NoClimb);
                body.AddComponent<CourseFloor>();
                var bands = new GameObject("CT winding drum " + (i + 1) + " staves").transform;
                bands.SetParent(root, false);
                for (int j = 0; j < 8; j++)
                {
                    var turn = Quaternion.AngleAxis(j * 45f, Vector3.forward);
                    Picture(bands, "CT drum stave", turn * V(0f, r + .02f, 0f), V(.3f, .05f, T.DrumL - .3f), Wood, turn);
                }
                foreach (float z in new[] { -T.DrumL * .5f + .1f, T.DrumL * .5f - .1f })
                    YardKit.Ring(bands, "CT drum hoop", V(0f, 0f, z), Vector3.forward, r + .03f, .08f, .2f, 20, Iron, YardKit.Solid.None);
                // The weight in the shaft (a picture): hung off the drum's west side, wound up and let down.
                var weight = new GameObject("CT weight " + (i + 1)).transform;
                weight.SetParent(g, false);
                weight.localPosition = V(T.DrumX - r, 2.4f, zm);
                YardKit.Cylinder(weight, "CT weight " + (i + 1) + " iron", Vector3.zero, Vector3.up, 1.3f, 2.4f, Iron, YardKit.Solid.None);
                Picture(weight, "CT weight " + (i + 1) + " line", V(0f, 1.2f + (T.DrumY - 3.6f) * .5f, 0f), V(.1f, T.DrumY - 3.6f, .1f), Rope);
                // The crank: a shaft from the drum's rim to the clockmakers' floor, a handle and the clockmaker at it.
                YardKit.Cylinder(g, "CT crank shaft " + (i + 1), V((T.DrumX + r + ShaftX1 + .9f) * .5f, T.DrumY, zc), Vector3.right, .2f, ShaftX1 + .9f - T.DrumX - r, Iron, YardKit.Solid.None);
                YardKit.Ring(g, "CT crank wheel " + (i + 1), V(ShaftX1 + .9f, T.DrumY, zc), Vector3.right, .55f, .1f, .1f, 12, Iron, YardKit.Solid.None);
                var handle = Picture(g, "CT crank handle " + (i + 1), V(ShaftX1 + 1.15f, T.DrumY + .55f, zc), V(.45f, .22f, .22f), Look.Mover).GetComponent<Renderer>();
                Person(g, "CT clockmaker " + (i + 1), V(ShaftX1 + 1.7f, MachineY, zc), 270f);
                root.gameObject.AddComponent<WindingDrum>().Configure(i, bands, weight, handle, Look.Mover, Look.Rest, Look.Comb);
            }
        }

        // ------------------------------------------------------------------ ②→③ the oiler

        static void Oiler(CourseBuilder b)
        {
            var g = b.Group("CT oiler");
            T.Oiler(0.0, out Vector3 feet);
            var figure = Person(g, "CT oiler's apprentice", feet, 270f, DarkWood);
            YardKit.Cylinder(figure, "CT oil can", V(.45f, .9f, .1f), Vector3.up, .3f, .4f, Brass, YardKit.Solid.None);
            g.gameObject.AddComponent<TowerOiler>().Configure(figure);
        }

        // ------------------------------------------------------------------ ③ the bell frame's walked beams and the hammer

        static void Bell(CourseBuilder b)
        {
            var g = b.Group("CT bell frame");
            var before = b.parent;
            b.parent = g;
            var tops = new Renderer[Beams.Length];
            string[] names = { "west beam (north piece)", "west beam (middle piece)", "west beam (south piece)", "south beam (west piece)", "south beam (east piece)",
                               "tie beam (west piece)", "tie beam (east piece)" };
            for (int k = 0; k < Beams.Length; k++) tops[k] = Beam(b, "CT bell frame " + names[k], Beams[k], BeamY, BeamDeep);
            b.parent = before;
            // The hammer on the east beam: its arm reaches west down to the bell's east lip (a picture). The striking train
            // lifts it a notch a tick.
            var pivot = new GameObject("CT great bell's hammer").transform;
            pivot.SetParent(g, false);
            pivot.localPosition = V(FrameX1 - BeamW * .5f, BeamY + .5f, BellZ);
            Vector2 head = new Vector2(BellX + BellD * .5f + .45f - pivot.localPosition.x, BellMouth + 1.6f - pivot.localPosition.y);
            float angle = Mathf.Atan2(head.y, head.x) * Mathf.Rad2Deg;
            Picture(pivot, "CT hammer arm", V(head.x * .5f, head.y * .5f, 0f), V(head.magnitude, .25f, .25f), DarkWood, Quaternion.Euler(0f, 0f, angle));
            var iron = Picture(pivot, "CT hammer head", V(head.x, head.y, 0f), V(.8f, .8f, 1f), Iron, Quaternion.Euler(0f, 0f, angle)).GetComponent<Renderer>();
            Picture(g, "CT striking train", V(FrameX1 - BeamW * .5f, BeamY + 2.4f, BellZ), V(1f, 1.2f, 2.4f), Iron);
            g.gameObject.AddComponent<BellRing>().Configure(Beams, tops, pivot, iron, Look.Floor, Look.Comb, Iron, Look.Comb);
        }

        // ------------------------------------------------------------------ ③→④ the louvres

        static void Louvres(CourseBuilder b)
        {
            var g = b.Group("CT louvres");
            float xm = (LouvreX0 + LouvreX1) * .5f, h = TopY - BeamY, zf = (Z0 + LouvreZ1) * .5f;
            // One unseen face the window's height, climbed facing south; over its top is the sill. Held while open; it
            // carries NoClimbSurface while shut (LouvreWindow switches it on the clock). No renderer: the slats are the picture.
            var face = new GameObject("CT louvres (held while open)");
            face.transform.SetParent(g, false);
            face.transform.localPosition = V(xm, BeamY + h * .5f, zf);
            face.AddComponent<BoxCollider>().size = V(LouvreX1 - LouvreX0, h, LouvreZ1 - Z0);
            var mark = face.AddComponent<NoClimbSurface>();
            mark.enabled = false;
            const int n = 7;
            var slats = new Transform[n];
            var skins = new Renderer[n];
            for (int k = 0; k < n; k++)
            {
                var slat = new GameObject("CT louvre slat " + (k + 1)).transform;
                slat.SetParent(g, false);
                slat.localPosition = V(xm, BeamY + .25f + k * h / n, LouvreZ1 - .04f);
                skins[k] = Picture(slat, "CT louvre slat " + (k + 1) + " board", Vector3.zero, V(LouvreX1 - LouvreX0 - .1f, h / n - .04f, .06f), Look.Climb).GetComponent<Renderer>();
                slats[k] = slat;
            }
            foreach (float x in new[] { LouvreX0 - .1f, LouvreX1 + .1f })
                Picture(g, "CT louvre jamb", V(x, BeamY + h * .5f, LouvreZ1 - .05f), V(.2f, h, .3f), DarkWood);
            // The ringer's boy on the top with the louvres' cord.
            var boy = Person(g, "CT ringer's boy", V(LouvreX1 + 1.2f, TopY, TopGapZ1 + .6f), 250f, Carpet);
            boy.localScale = Vector3.one * .8f;
            Picture(g, "CT louvre cord", V(LouvreX1 + .5f, TopY + .4f, TopGapZ1 - .2f), V(1.8f, .06f, .06f), Rope, Quaternion.Euler(0f, 30f, 20f));
            g.gameObject.AddComponent<LouvreWindow>().Configure(mark, slats, skins, Look.Climb, Look.Comb, Look.NoClimb,
                V(xm, BeamY + h * .5f, LouvreZ1 + .45f), V((LouvreX1 - LouvreX0) * .5f + .1f, h * .5f + .2f, .5f), BeamY, TopY);
        }

        // ------------------------------------------------------------------ ④ the noon chime hammers

        static void Hammers(CourseBuilder b)
        {
            var g = b.Group("CT noon chime hammers");
            int n = T.Rows * 2;
            var pivots = new Transform[n];
            var levers = new Collider[n];
            var catches = new Renderer[n];
            for (int row = 0; row < T.Rows; row++)
                for (int side = 0; side < 2; side++)
                {
                    int k = row * 2 + side;
                    float x = T.LeverX[side], z0 = T.RowStart(row), z1 = z0 + T.LeverL;
                    // The lever: its axle at its south end (on the beam behind), its hammer head over the bell by the beam ahead.
                    var pivot = new GameObject("CT chime lever " + (row + 1) + (side == 0 ? " west" : " east")).transform;
                    pivot.SetParent(g, false);
                    pivot.localPosition = V(x, TopY - T.LeverThick * .5f, z0);
                    var lever = YardKit.Box(pivot, "CT chime lever", V(0f, 0f, T.LeverL * .5f), V(T.LeverW, T.LeverThick, T.LeverL), Look.Mover, YardKit.Solid.NoClimb);
                    lever.AddComponent<CourseFloor>();
                    Picture(pivot, "CT chime hammer head", V(0f, -.6f, T.LeverL - .4f), V(.55f, .8f, .5f), Iron);
                    pivots[k] = pivot;
                    levers[k] = lever.GetComponent<Collider>();
                    catches[k] = Picture(g, "CT chime lever's catch", V(x, TopY + .1f, z0 + .2f), V(T.LeverW + .2f, .2f, .3f), Iron).GetComponent<Renderer>();
                    // Its chime bell (a picture), hung under the beam ahead.
                    YardKit.Cylinder(g, "CT chime bell", V(x, TopY - 2.25f, z1 - .4f), Vector3.up, 1.1f, 1.1f, Brass, YardKit.Solid.None);
                    YardKit.Cylinder(g, "CT chime bell's crown", V(x, TopY - 1.45f, z1 - .4f), Vector3.up, .5f, .5f, Brass, YardKit.Solid.None);
                    Picture(g, "CT chime bell's hanger", V(x, TopY - .9f, z1 + .12f), V(.12f, 1.2f, .12f), Iron);
                }
            g.gameObject.AddComponent<ChimeHammers>().Configure(pivots, levers, catches, Iron, Gold);
        }

        // ------------------------------------------------------------------ ⑤ the minute hand

        static void Hand(CourseBuilder b)
        {
            var g = b.Group("CT minute hand");
            var pivot = new GameObject("CT minute hand's arbor").transform;
            pivot.SetParent(g, false);
            pivot.localPosition = V(0f, T.DialY, DialZ0 + DialFace + .2f);
            // Built pointing up at XII; its spade lies over the numeral's ledge.
            Picture(pivot, "CT minute hand blade", V(0f, T.HandL * .5f - .3f, 0f), V(.45f, T.HandL - .6f, .1f), Ink);
            Picture(pivot, "CT minute hand tail", V(0f, -1f, 0f), V(.6f, 2f, .1f), Ink);
            var spade = Picture(pivot, "CT minute hand spade", V(0f, T.NumR + .5f, .75f), V(2f * LedgeHalf - .2f, .9f, 1.5f), Ink).GetComponent<Renderer>();
            g.gameObject.AddComponent<MinuteHand>().Configure(pivot, spade, Ink, Look.Comb, DialZ0, LedgeZ1);
        }
    }
}
