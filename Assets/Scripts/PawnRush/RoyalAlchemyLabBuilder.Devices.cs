using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;
using Look = ChessFight.PawnRush.RoyalClockTowerLook;
using T = ChessFight.PawnRush.RoyalAlchemyLabTimes;

namespace ChessFight.PawnRush
{
    // The Royal Alchemy Lab's devices (the components are in RoyalAlchemyLabMovers.cs and RoyalAlchemyLabForkPipes.cs): ① the
    // bellows, ② the pipe joints, ③ ⑤ the steam jumps and their valve boards, ④ the cooling worm and its beam pump, ⑤ the
    // pot stills, ⑥ the helmet's lid and its steam ring, ⑦ the pressure fork's circles. All in the section's frame.
    public static partial class RoyalAlchemyLabBuilder
    {
        // ⑦ where the circles stand and where a strong one throws (the gold rings); a weak one throws WeakShare of the way: the arc
        // comes back to 17.6 m in the air past its floor's edge and short of the next floor, and on down into the store.
        // Grey box v0.4, 12-28: the landing's four in a row across the line, all as far from the tank; the lid's three before
        // whoever comes down on it, small enough that a crowd has to push for the one that has the pressure.
        const float RowStep = 16.76f * Mathf.Deg2Rad;   // round the tank between two of the landing's circles (3.6 m)
        static Vector3 InRow(float k) => OnAxis(ForkRow * Mathf.Sin(k * RowStep), -ForkRow * Mathf.Cos(k * RowStep), L4);
        public static readonly Vector3[] Row1 = { InRow(-1.5f), InRow(-.5f), InRow(.5f), InRow(1.5f) };
        public static readonly Vector3[] Row2 = { OnAxis(-2.5f, .9f, L4), OnAxis(0f, 2.2f, L4), OnAxis(2.5f, .9f, L4) };
        public const float WeakShare = .42f, RingD = 2f;
        public static readonly Vector3 TankLanding = OnAxis(0f, TankIn, L4), FlaskLanding = new Vector3(0f, L4, FlaskIn);

        // ③ the steam jumps on the west pier's head and where they land on the neck ring; ⑤ on the east pier's head and on
        // the top deck. Grey box, 12-20 (the beat circles' teleports became throws): the landings moved in from the floors'
        // ends (the neck ring's west end at 95 degrees, the deck's at 262) so that a throw from anywhere on a circle (its
        // spot +- JumpSpread x 1.7 m) comes down on the floor with 0.5 m to spare.
        public static Vector3[] Hop3From => new[] { WestPierB + V(0f, 0f, -CircleSide), WestPierB + V(0f, 0f, CircleSide) };
        public static Vector3[] Hop3To => new[] { Polar(StillC, 10f, 84f, L2), Polar(StillC, 12f, 84f, L2) };
        public static Vector3[] Hop5From => new[] { EastPierB + V(0f, 0f, -CircleSide), EastPierB + V(0f, 0f, CircleSide) };
        // (East: 247 and 232.5 degrees, so the throws from the east pier pass the still's neck, 4 m out, by half a metre and more.)
        public static Vector3[] Hop5To => new[] { Polar(StillC, 6f, 247f, L4), Polar(StillC, 6.55f, 232.5f, L4) };

        // Fork circle k (0 - 3 the landing's, 4 - 6 the lid's): its spot and where it throws when weak.
        public static Vector3 ForkCircle(int k) => k < Row1.Length ? Row1[k] : Row2[k - Row1.Length];
        public static Vector3 ForkTo(int k) => k < Row1.Length ? TankLanding : FlaskLanding;
        public static Vector3 ShortTo(int k) => Vector3.Lerp(ForkCircle(k), ForkTo(k), WeakShare);

        // Where a throw comes down: a ring on the floor with a light standing on it, seen from the circle over whatever is
        // between (v0.4, 12-28: the floor itself is over the eye at ③ ⑤ and 10 m off at ⑦); and the balls that run there. The
        // same at every throw of the lab, so what it means is learnt at ③.
        static void LandingMark(Transform at, string name, Vector3 to)
        {
            // (a ring, not a disc: on the lid a gold disc is the circle that throws next)
            YardKit.Ring(at, name + " landing ring", to + V(0f, .05f, 0f), Vector3.up, RingD * .5f, .2f, .04f, 16, GoldRim, YardKit.Solid.None);
            YardKit.Cylinder(at, name + " landing light", to + V(0f, 2.6f, 0f), Vector3.up, RingD, 5f, Beacon, YardKit.Solid.None).AddComponent<LandingLight>();
        }

        static void Guide(Transform at, string name, Vector3 from, Vector3 to, float clearance)
        {
            float g = -Physics.gravity.y, seconds = LaunchPad.ArcSeconds(to.y - from.y, clearance, g);
            var go = new GameObject(name + " throw guide");
            go.transform.SetParent(at, false);
            var balls = new Transform[8];
            for (int i = 0; i < balls.Length; i++) balls[i] = YardKit.Ball(go.transform, "AL throw ball", from, ThrowGuide.Size, GoldRim, YardKit.Solid.None).transform;
            go.AddComponent<ThrowGuide>().Configure(balls, from, LaunchPad.ArcVelocity(from, to, clearance, g), seconds);
        }

        // ------------------------------------------------------------------ ① the bellows

        static void Bellows(CourseBuilder b)
        {
            var at = b.Group("AL bellows");
            Pipe(at, "AL bellows cam shaft", V(7f, Gantry - 1.2f, StemZ0), V(7f, Gantry - 1.2f, StemZ1 + 1f), .6f, Iron);
            for (int k = 0; k < BellowsZ.Length; k++)
            {
                float z = BellowsZ[k], y = StemY(z);
                // The board the leather is nailed to (not held, too tall to stand on), its nozzle at the walk, the rod to the cam.
                YardKit.Span(at, "AL bellows board", V(BellowsX0, y - 1f, z - 2.5f), V(BellowsX1, y + 4f, z + 2.5f), Look.NoClimb, YardKit.Solid.NoClimb);
                Pipe(at, "AL bellows nozzle", V(BellowsX0 - .1f, y + 1f, z), V(StemX1 + .4f, y + .9f, z), .7f, Brass);
                Pipe(at, "AL bellows rod", V(7f, y + 4f, z), V(7f, Gantry - 1.2f, z), .25f, Iron);
                var pivot = new GameObject("AL bellows leather " + (k + 1)).transform;
                pivot.SetParent(at, false);
                pivot.localPosition = V(BellowsX0, y + 1.5f, z);
                Picture(pivot, "AL bellows leather", V(-.55f, 0f, 0f), V(1.1f, 3f, 4.4f), Leather);
                // The streaks over the walk while it blows (pictures).
                var streaks = new GameObject("AL wind streaks " + (k + 1));
                streaks.transform.SetParent(at, false);
                var zone = Zones[k];
                for (int i = 0; i < 6; i++)
                {
                    float sz = Mathf.Lerp(zone.x + 1f, zone.y - 1f, i / 5f), sy = StemY(sz) + .7f + (i % 3) * .5f;
                    Picture(streaks.transform, "AL wind streak", V(-.5f + (i % 2) * 1.2f, sy, sz), V(4.5f, .06f, .06f), Steam);
                }
                var wind = new GameObject("AL bellows wind " + (k + 1)).AddComponent<BellowsWind>();
                wind.transform.SetParent(at, false);
                wind.Configure(k, b.parent, pivot, streaks, V(StemX0 - .6f, StemY(zone.x) - 1f, zone.x), V(BellowsX1 + .5f, StemY(zone.y) + 3f, zone.y),
                               PostsZ, LeeX0, ShieldX0, ShieldHalf);
            }
        }

        // ------------------------------------------------------------------ ② the pipe joints

        static void Joints(CourseBuilder b)
        {
            var at = b.Group("AL pipe joints");
            var dir = (BridgeB - BridgeA).normalized;
            var turn = Quaternion.LookRotation(dir, Vector3.up);
            for (int k = 0; k < JointsAt.Length; k++)
            {
                Vector3 c = BridgeA + dir * JointsAt[k] + Vector3.down * (BridgeThick * .5f);
                var piece = YardKit.Box(at, "AL pipe joint " + (k + 1), c, V(BridgeW, BridgeThick, JointGap), Look.Mover, YardKit.Solid.NoClimb, turn);
                piece.AddComponent<CourseFloor>();
                // The brass collar under it (goes with it: sizes in the piece's scaled frame, 2.0 x 0.4 x 1.6 m) and the piston
                // rod under that (pictures).
                Picture(piece.transform, "AL joint collar", V(0f, -(BridgeThick * .5f + .2f) / BridgeThick, 0f),
                        V(2f / BridgeW, .4f / BridgeThick, 1.6f / JointGap), Brass);
                YardKit.Cylinder(at, "AL joint piston rod", c + V(0f, -3.2f, 0f), Vector3.up, .25f, 4f, Iron, YardKit.Solid.None);
                piece.AddComponent<PipeJoint>().Configure(k, c, dir, piece.GetComponent<Collider>());
            }
        }

        // ------------------------------------------------------------------ ③ ⑤ the steam jumps and their valve boards

        static void BeatCircles(CourseBuilder b)
        {
            // A gauge on the valve board at `x`, readable from the side `side` (-1 west, +1 east) at height `y`.
            void Gauge(Transform at, float x, float side, float y, float z, float phase)
            {
                // The gauge's frame looks away from the reader (local -z towards them, as a quad faces), so the needle turns
                // clockwise as they see it.
                var face = new GameObject("AL valve gauge").transform;
                face.SetParent(at, false);
                face.localPosition = V(x + side * .12f, y, z);
                face.localRotation = Quaternion.LookRotation(V(-side, 0f, 0f), Vector3.up);
                YardKit.Cylinder(face, "AL gauge dial", V(0f, 0f, -.02f), Vector3.forward, 1.1f, .04f, Dial, YardKit.Solid.None);
                float red = -135f * Mathf.Deg2Rad;
                Picture(face, "AL gauge red mark", V(-Mathf.Sin(red) * .42f, Mathf.Cos(red) * .42f, -.05f), V(.16f, .16f, .02f), Look.Comb);
                var needle = new GameObject("AL gauge needle").transform;
                needle.SetParent(face, false);
                needle.localPosition = V(0f, 0f, -.06f);
                Picture(needle, "AL gauge needle bar", V(0f, .22f, 0f), V(.06f, .45f, .02f), Look.Comb);
                var wheel = new GameObject("AL valve wheel").transform;
                wheel.SetParent(face, false);
                wheel.localPosition = V(0f, -1.1f, -.05f);
                YardKit.Ring(wheel, "AL valve wheel rim", Vector3.zero, Vector3.forward, .45f, .08f, .08f, 12, Iron, YardKit.Solid.None);
                Picture(wheel, "AL valve wheel spoke", Vector3.zero, V(.9f, .06f, .06f), Iron);
                face.gameObject.AddComponent<ValveGauge>().Configure(needle, wheel, (float)T.Beat, phase);
            }

            void Place(string name, Vector3[] from, Vector3[] to, float phase, float boardX)
            {
                var at = b.Group("AL " + name);
                for (int i = 0; i < from.Length; i++)
                {
                    var circle = CircleLook(at, "AL " + name + " circle " + (i + 1), from[i], CircleD, GoldRim, out _, out _);
                    // The steam pipe's grate in the disc (soot bars) and the column of steam it throws with (a picture whose
                    // height and width SteamJump sets: a 1 m tall, 2.4 m wide cylinder standing on the circle).
                    for (int k = -1; k <= 1; k++)
                        Picture(circle.transform, "AL steam grate bar", from[i] + V(k * .7f, .05f, 0f), V(.16f, .02f, CircleD * .7f), Soot);
                    var column = new GameObject("AL " + name + " steam " + (i + 1)).transform;
                    column.SetParent(at, false);
                    column.localPosition = from[i];
                    YardKit.Cylinder(column, "AL steam column", V(0f, .5f, 0f), Vector3.up, CircleD * .7f, 1f, Plume, YardKit.Solid.None);
                    column.gameObject.SetActive(false);
                    circle.AddComponent<SteamJump>().Configure(b.parent, from[i], CircleD * .5f, (float)T.Beat, phase, to[i], column);
                    LandingMark(at, "AL " + name, to[i]);
                    Guide(at, "AL " + name + " " + (i + 1), from[i], to[i], T.JumpClearance);
                }
                // The valve board hangs over the pier's arrival, on a gantry at the pier head's back edge: out of every
                // throw (they leave the other way), BoardUp over the floor (a jumping pawn's head is 2.6 m up), a gauge on
                // each face - for whoever comes along the pier and whoever waits on the circles. The needle reaches the red
                // mark at the throw.
                Vector3 mid = (from[0] + from[1]) * .5f;
                float y0 = mid.y + BoardUp, side = CircleSide + 1.65f;
                YardKit.Span(at, "AL valve board", V(boardX - .1f, y0, mid.z - 1.1f), V(boardX + .1f, y0 + 2.4f, mid.z + 1.1f), Look.NoClimb, YardKit.Solid.NoClimb);
                foreach (float s in new[] { -1f, 1f })
                    YardKit.Span(at, "AL valve gantry post", V(boardX - .15f, mid.y, mid.z + s * side - .15f), V(boardX + .15f, y0 + 2.65f, mid.z + s * side + .15f), Look.NoClimb, YardKit.Solid.NoClimb);
                YardKit.Span(at, "AL valve gantry beam", V(boardX - .12f, y0 + 2.4f, mid.z - side - .15f), V(boardX + .12f, y0 + 2.65f, mid.z + side + .15f), Look.NoClimb, YardKit.Solid.NoClimb);
                Gauge(at, boardX, -1f, y0 + 1.6f, mid.z, phase);
                Gauge(at, boardX, 1f, y0 + 1.6f, mid.z, phase);
            }
            Place("steam jumps (west)", Hop3From, Hop3To, (float)T.BeatPhase3, WestPierB.x - 1.8f);
            Place("steam jumps (east)", Hop5From, Hop5To, (float)T.BeatPhase5, EastPierB.x + 1.75f);
        }

        // A circle on a floor: its disc (purple: it throws) in a rim (gold: over there); `rim` and `disc` for the pressure fork's.
        static GameObject CircleLook(Transform parent, string name, Vector3 at, float diameter, Material rimLook, out Renderer rim, out Renderer disc)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = Vector3.zero;
            rim = YardKit.Cylinder(go.transform, name + " rim", at + V(0f, .012f, 0f), Vector3.up, diameter + .35f, .024f, rimLook, YardKit.Solid.None).GetComponent<Renderer>();
            disc = YardKit.Cylinder(go.transform, name + " disc", at + V(0f, .03f, 0f), Vector3.up, diameter, .03f, Look.Mover, YardKit.Solid.None).GetComponent<Renderer>();
            return go;
        }

        // ------------------------------------------------------------------ ④ the cooling worm and the beam pump

        static void Worm(CourseBuilder b)
        {
            var at = b.Group("AL cooling worm");
            var turn = Out(WormDeg);
            var outward = turn * Vector3.forward;
            // The worm's face on the athanor's north-west: the only face of the athanor that is held (orange).
            Vector3 foot = Polar(EastT, TowerR + WormDepth, WormDeg, L2);
            YardKit.Box(at, "AL east athanor cooling worm", Polar(EastT, TowerR + WormDepth * .5f, WormDeg, (L2 + L3) * .5f), V(WormW, L3 - L2, WormDepth), Look.Climb, YardKit.Solid.Solid, turn);
            // The coil's turns on it (copper pictures, a little proud of the face).
            for (float y = L2 + .55f; y < L3; y += 1.1f)
                Picture(at, "AL cooling worm coil", Polar(EastT, TowerR + WormDepth + .06f, WormDeg, y), V(WormW + .2f, .22f, .14f), Copper, turn);
            // The slug of hot metal (red: the signal) and the beam pump on the bridge.
            var slug = Picture(at, "AL cooling worm slug", foot, V(WormW - .2f, (float)T.SlugLen, .3f), Look.Comb, turn).transform;
            var side = new Vector3(-EastDir.y, 0f, EastDir.x);
            var along = new Vector3(EastDir.x, 0f, EastDir.y);
            Vector3 post = WormFoot - along * 3.5f + side * 1.5f;
            YardKit.Cylinder(at, "AL beam pump post", post + V(0f, 1.6f, 0f), Vector3.up, .35f, 3.2f, Iron, YardKit.Solid.None);
            Picture(at, "AL beam pump bracket", post + side * -.2f + V(0f, -.2f, 0f), V(.5f, .4f, .5f), Iron, Quaternion.LookRotation(side, Vector3.up));
            // The pivot lies across the bridge; the rocker in it tips the beam (along the bridge) up and down.
            var pivot = new GameObject("AL beam pump pivot").transform;
            pivot.SetParent(at, false);
            pivot.localPosition = post + V(0f, 3.2f, 0f);
            pivot.localRotation = Quaternion.LookRotation(side, Vector3.up);
            var rocker = new GameObject("AL beam pump rocker").transform;
            rocker.SetParent(pivot, false);
            Picture(rocker, "AL beam pump beam", V(-.8f, 0f, 0f), V(5f, .35f, .35f), Iron);
            var worm = new GameObject("AL cooling worm pump").AddComponent<CoolingWorm>();
            worm.transform.SetParent(at, false);
            worm.Configure(b.parent, foot, outward, WormW, slug, rocker);
        }

        // ------------------------------------------------------------------ ⑤ the pot stills

        static void Pots(CourseBuilder b)
        {
            var at = b.Group("AL pot stills");
            Vector3 tower = V(EastT.x, L3, EastT.y);
            for (int k = 0; k < PotsDeg.Length; k++)
            {
                Vector3 c = Polar(EastT, PotR, PotsDeg[k], L3);
                YardKit.Cylinder(at, "AL pot still " + (k + 1), c + V(0f, PotH * .5f, 0f), Vector3.up, PotD, PotH, Copper, YardKit.Solid.NoClimb);
                YardKit.Cylinder(at, "AL pot still spout", c + V(0f, PotH + .5f, 0f), Vector3.up, .5f, 1f, Copper, YardKit.Solid.None);
                var lidPivot = new GameObject("AL pot lid " + (k + 1)).transform;
                lidPivot.SetParent(at, false);
                lidPivot.localPosition = c + V(0f, PotH, 0f);
                var lid = new GameObject("AL pot lid rattle").transform;
                lid.SetParent(lidPivot, false);
                YardKit.Cylinder(lid, "AL pot lid", V(0f, .1f, 0f), Vector3.up, PotD - .4f, .2f, Copper, YardKit.Solid.None);
                var foam = YardKit.Cylinder(at, "AL pot foam " + (k + 1), c + V(0f, .6f, 0f), Vector3.up, 1f, 2f, Foam, YardKit.Solid.None).transform;
                foam.gameObject.SetActive(false);
                var pot = new GameObject("AL pot still boil " + (k + 1)).AddComponent<PotStill>();
                pot.transform.SetParent(at, false);
                pot.Configure(k, b.parent, c, tower, L3, lid, foam);
            }
        }

        // ------------------------------------------------------------------ ⑥ the helmet's lid and its steam ring

        static void Lid(CourseBuilder b)
        {
            var at = b.Group("AL helmet lid");
            var pivot = new GameObject("AL lid pivot").transform;
            pivot.SetParent(at, false);
            pivot.localPosition = V(StillC.x, HeadTop, StillC.y);
            var lid = new GameObject("AL lid rattle").transform;
            lid.SetParent(pivot, false);
            YardKit.Cylinder(lid, "AL helmet lid", V(0f, .4f, 0f), Vector3.up, 6f, .8f, Copper, YardKit.Solid.None);
            YardKit.Ball(lid, "AL helmet lid knob", V(0f, 1.1f, 0f), .9f, Brass, YardKit.Solid.None);
            // The ring of steam (white puffs that HelmetLid spreads) and the soot ring that shows first.
            var ring = new GameObject("AL steam ring").transform;
            ring.SetParent(at, false);
            var puffs = new List<Transform>();
            for (int i = 0; i < 24; i++) puffs.Add(Picture(ring, "AL steam puff", Vector3.zero, V(.7f, .5f, .7f), Steam).transform);
            ring.gameObject.SetActive(false);
            var soot = new GameObject("AL soot ring").transform;
            soot.SetParent(at, false);
            Sector(soot, "AL soot ring", StillC, DeckR0 + .3f, DeckR0 + 1.1f, SteamFrom, QuietFrom, L4 + .03f, .02f, Soot, YardKit.Solid.None, false);
            Sector(soot, "AL soot ring", StillC, DeckR0 + .3f, DeckR0 + 1.1f, QuietTo, DeckHi, L4 + .03f, .02f, Soot, YardKit.Solid.None, false);
            soot.gameObject.SetActive(false);
            at.gameObject.AddComponent<HelmetLid>().Configure(b.parent, V(StillC.x, L4, StillC.y), SteamFrom, DeckHi, QuietFrom, QuietTo, lid, ring, puffs.ToArray(), soot);
        }

        // ------------------------------------------------------------------ ⑦ the pressure fork

        // Grey box v0.3 (12-20, the user picked "A 압력 갈래로"): the forked circles are steam jumps like ③ ⑤'s, each on a
        // branch of the forked pipe that comes from the still's neck under the landing (and up inside the tank); ForkPipes
        // draws which one of the landing's is strong and moves the lid's from throw to throw (v0.4). The gold rings and the
        // lights on them are where the strong ones throw to.
        static void Forks(CourseBuilder b)
        {
            var at = b.Group("AL pressure fork");
            int n = Row1.Length + Row2.Length;
            var circles = new SteamJump[n];
            var rims = new Renderer[n];
            var discs = new Renderer[n];
            var branches = new Renderer[n];
            var leaks = new GameObject[n];
            var shortTo = new Vector3[n];
            for (int k = 0; k < n; k++)
            {
                bool first = k < Row1.Length;
                Vector3 c = ForkCircle(k);
                float d = first ? CircleD : Row2D;
                // (the lid's over the 4 cm board that is its floor)
                Vector3 shown = c + V(0f, first ? k % 2 * .005f : .03f, 0f);   // (neighbours' rims meet: one a little over the other)
                var circle = CircleLook(at, "AL fork circle " + (k + 1), shown, d, PlainRim, out rims[k], out discs[k]);
                for (int i = -1; i <= 1; i++)
                    Picture(circle.transform, "AL steam grate bar", shown + V(i * d * .2f, .05f, 0f), V(.16f, .02f, d * .7f), Soot);
                var column = new GameObject("AL fork steam " + (k + 1)).transform;
                column.SetParent(at, false);
                column.localPosition = c;
                YardKit.Cylinder(column, "AL steam column", V(0f, .5f, 0f), Vector3.up, d * .7f, 1f, Plume, YardKit.Solid.None);
                column.gameObject.SetActive(false);
                circles[k] = circle.AddComponent<SteamJump>();
                circles[k].Configure(b.parent, c, d * .5f, (float)T.Pulse, (float)(first ? T.RowPhase1 : T.RowPhase2),
                                     ForkTo(k), column, first ? T.ForkClearance : T.TankClearance, first ? 0f : (float)T.TankTell);
                shortTo[k] = ShortTo(k);
                // Its branch of the forked pipe, up into the circle from under the floor (scorched once it has burst), and
                // the steam that leaks from a burst one (grey; hidden until then).
                branches[k] = Pipe(at, "AL fork branch", c + V(0f, -2.4f, 0f), c + V(0f, -.05f, 0f), .8f, Copper).GetComponent<Renderer>();
                leaks[k] = YardKit.Ball(at, "AL fork leak", c + V(0f, 1.4f, 0f), 1.4f, Smoke, YardKit.Solid.None);
                leaks[k].SetActive(false);
            }
            // The forked pipe under the landing: from the still's neck to under its neck, and from there a branch to each circle.
            float under = L4 - 2.4f;
            Vector3 hub = OnAxis(0f, -ForkR1 - 1f, under);
            Pipe(at, "AL fork trunk", Polar(StillC, NeckR, 135f, under), hub, 1.1f, Copper);
            foreach (var c in Row1) Pipe(at, "AL fork trunk", hub, V(c.x, under, c.z), .8f, Copper);
            // Where the strong circles throw to, and the way there: from between the landing's two middle circles (it names
            // none of them) and from the lid's middle.
            LandingMark(at, "AL fork (lid)", TankLanding);
            LandingMark(at, "AL fork (flask)", FlaskLanding);
            Guide(at, "AL fork (lid)", OnAxis(0f, -ForkRow, L4), TankLanding, T.ForkClearance);
            Guide(at, "AL fork (flask)", OnAxis(0f, .6f, L4), FlaskLanding, T.TankClearance);
            var forks = at.gameObject.AddComponent<ForkPipes>();
            forks.Configure(circles, shortTo, rims, discs, branches, leaks, PlainRim, Copper, ScorchedRim, GoldRim, Look.Mover);
            forks.Draw(1);
            Spout(b, circles);
        }

        // ------------------------------------------------------------------ ⑦ the exit's spout

        // The charges' way up the still's neck and along the beak pipe (its north side, a little out of the metal), and the blast
        // under the pipe's mouth (12-29).
        static void Spout(CourseBuilder b, SteamJump[] throwers)
        {
            var at = b.Group("AL exit spout");
            var pipe = BeakPipe;
            var way = new List<Vector3> { V(StillC.x, 4.6f, StillC.y + NeckR), V(StillC.x, NeckTop, StillC.y + NeckR) };
            foreach (var (from, _, _) in pipe) way.Add(from);
            Vector3 mouth = pipe[pipe.Length - 1].to;
            way.Add(mouth);
            var charges = new Transform[2];
            for (int i = 0; i < charges.Length; i++) charges[i] = YardKit.Ball(at, "AL spout charge", way[0], 2.5f, GoldRim, YardKit.Solid.None).transform;
            for (int i = 0; i < charges.Length; i++)
            {
                var host = new GameObject("AL spout charge " + (i + 1)).transform;
                host.SetParent(at, false);
                charges[i].SetParent(host, false);
                charges[i].localPosition = Vector3.zero;
                charges[i] = host;
                host.gameObject.SetActive(false);
            }
            var jet = new GameObject("AL spout jet").transform;
            jet.SetParent(at, false);
            jet.localPosition = FlaskLanding;
            float high = mouth.y - FlaskLanding.y;
            YardKit.Cylinder(jet, "AL spout blast", V(0f, high * .5f, 0f), Vector3.up, 2f, high, Plume, YardKit.Solid.None);
            YardKit.Cylinder(jet, "AL spout splash", V(0f, .15f, 0f), Vector3.up, 2f * SpoutBlast.Radius, .3f, Plume, YardKit.Solid.None);
            jet.gameObject.SetActive(false);
            at.gameObject.AddComponent<SpoutBlast>().Configure(b.parent, FlaskLanding, way.ToArray(), jet, charges, throwers);
        }
    }
}
