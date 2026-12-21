using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;
using Object = UnityEngine.Object;
using Look = ChessFight.PawnRush.RoyalClockTowerLook;
using T = ChessFight.PawnRush.PortraitGalleryTimes;

namespace ChessFight.PawnRush
{
    // The gallery's devices, built at their reference poses (PortraitGalleryMovers moves the clocked ones; PortraitGalleryState
    // keeps the door, the seesaw and the rooms).
    public static partial class PortraitGalleryBuilder
    {
        // A crossing over the gallery from `from` to `to`: a group at its middle, local +z along the way.
        static Transform Crossing(CourseBuilder b, string name, Vector3 from, Vector3 to, out float length)
        {
            var d = to - from;
            length = new Vector2(d.x, d.z).magnitude;
            return Root(b, name, (from + to) * .5f, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg);
        }

        // ------------------------------------------------------------------ ① the carried frames

        static void CarriedFrames(CourseBuilder b)
        {
            for (int l = 0; l < T.LaneZ0.Length; l++)
            {
                float mid = (T.LaneZ0[l] + T.LaneZ1[l]) * .5f, lane = (T.LaneZ1[l] - T.LaneZ0[l]) * .5f, half = T.FrameW * .5f, bar = T.FrameBar;
                for (int j = 0; j < T.FramesPerLane; j++)
                {
                    // Built in the west wall's store door (FrameX0); CarriedFrame carries it east across the lane.
                    var root = Root(b, "PG carried frame " + (l + 1) + "-" + (j + 1), V(T.FrameX0, 0f, mid));
                    var solids = new List<GameObject>();
                    solids.Add(YardKit.Box(root, "PG frame bottom bar", V(0f, T.FrameLow + bar * .5f, 0f), V(bar, bar, T.FrameW), Look.Mover, YardKit.Solid.NoClimb));
                    solids.Add(YardKit.Box(root, "PG frame top bar", V(0f, T.FrameLow + T.FrameH - bar * .5f, 0f), V(bar, bar, T.FrameW), Look.Mover, YardKit.Solid.NoClimb));
                    foreach (float s in new[] { -1f, 1f })
                    {
                        solids.Add(YardKit.Box(root, "PG frame post", V(0f, T.FrameLow + T.FrameH * .5f, s * (half - bar * .5f)), V(bar, T.FrameH, bar), Look.Mover, YardKit.Solid.NoClimb));
                        // The worker at this end fills the rest of the lane: a body that pushes, a head (a picture).
                        float wz = s * (half + (lane - half) * .5f);
                        solids.Add(YardKit.Box(root, "PG frame worker", V(0f, .85f, wz), V(.5f, 1.7f, lane - half), Figure, YardKit.Solid.NoClimb));
                        YardKit.Ball(root, "PG frame worker head", V(0f, 1.95f, wz), .4f, Figure, YardKit.Solid.None);
                        Picture(root, "PG frame carving", V(0f, T.FrameLow + T.FrameH, s * (half - .3f)), V(.2f, .25f, .5f), Gilt);
                    }
                    // R1127 (the user 12-20, a frame being carried between the camera and the piece: "카메라가 플레이어 캐릭터에게
                    // 급격히 가까워졌다 멀어졌다"): the camera looks through a frame and its two workers as they cross (R287's
                    // rule for a part that only sweeps past) - the workers' boxes fill the lane, far wider than the men drawn.
                    foreach (var solid in solids) solid.AddComponent<ChessFight.Game.CameraSeeThrough>();
                    root.gameObject.AddComponent<ChessFight.Game.CameraSeeThrough>();   // (and no camera shell for the model hung under it: CameraShells)
                    root.gameObject.AddComponent<CarriedFrame>().Configure(l, j);
                }
                // The hanging places in the east wall (pictures: brackets) and the store doors' curtains.
                Picture(b.parent, "PG hanging place bracket", V(HallX + NicheD - .1f, 1.8f, mid), V(.15f, .2f, 3f), Iron);
                Picture(b.parent, "PG store door lintel", V(-HallX - .05f, NicheH + .1f, mid), V(.1f, .2f, lane * 2f), Gilt);
                Picture(b.parent, "PG hanging place lintel", V(HallX + .05f, NicheH + .1f, mid), V(.1f, .2f, lane * 2f), Gilt);
            }
        }

        // ------------------------------------------------------------------ ①→② the revolving portrait door

        static void PortraitDoor(CourseBuilder b)
        {
            var door = Root(b, "PG revolving portrait door", DoorC);
            var rotorGo = new GameObject("PG door rotor");
            rotorGo.transform.SetParent(door, false);
            var body = rotorGo.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            var rotor = rotorGo.transform;
            YardKit.Cylinder(rotor, "PG door hub", V(0f, T.DoorH * .5f, 0f), Vector3.up, .3f, T.DoorH, Gilt, YardKit.Solid.NoClimb);
            for (int k = 0; k < 4; k++)
            {
                // Four back to back portraits: held (right mouse) and pushed, never climbed.
                var turn = Quaternion.Euler(0f, 45f + 90f * k, 0f);
                float r0 = .15f, r1 = 2.45f, mid = (r0 + r1) * .5f;
                YardKit.Box(rotor, "PG door wing " + (k + 1), turn * V(0f, T.DoorH * .5f, mid), V(.15f, T.DoorH, r1 - r0), Look.Mover, YardKit.Solid.GrabOnly, turn);
                foreach (float s in new[] { -1f, 1f })
                    Picture(rotor, "PG door wing portrait", turn * V(s * .09f, 1.75f, mid + .05f), V(.02f, 2.5f, 1.8f), Canvas(2 * k + (s > 0f ? 1 : 0)), turn);
            }
            // The bell on the frame over the gallery's side (rings a second before the servant pushes, and while he does).
            var bell = YardKit.Box(door, "PG door bell", V(HallX - DoorC.x - .25f, DoorLid + .55f, 0f), V(.3f, .35f, .3f), Gilt, YardKit.Solid.None);
            var servant = Person(door, "PG servant pushing the door back", V(0f, 0f, 1.5f), Figure);
            servant.gameObject.SetActive(false);
            door.gameObject.AddComponent<RevolvingDoor>().Configure(body, bell.GetComponent<Renderer>(), servant, Gilt, Look.Comb);
            Picture(b.parent, "PG door arch", V(HallX - .06f, DoorLid + .2f, DoorC.z), V(.12f, .25f, 4.2f), Gilt);
        }

        // ------------------------------------------------------------------ ② the keepers' eye holes

        static void EyeHoleKeepers(CourseBuilder b)
        {
            var g = b.Group("PG eye holes");
            int n = T.EyeZ.Length;
            var glows = new Renderer[n * 4];
            var beams = new GameObject[n];
            var servants = new GameObject[n];
            var centres = new Vector3[n];
            var sizes = new Vector3[n];
            var backs = new Vector3[n];
            Vector3 stairFoot = V(12.5f, 0f, 47.5f), ladderFoot = V(12.5f, StairTop, 68.2f);
            float mx = (PassX0 + PassX1) * .5f;
            for (int i = 0; i < n; i++)
            {
                bool ladder = i == n - 1;   // the last eye watches the ladder to the bridge
                float z = ladder ? LadderZ - .4f : T.EyeZ[i], eyeY = ladder ? BridgeY - .4f : StairY(z) + 1.9f;
                if (ladder)
                {
                    // The climbers' bodies on the ladder, above the heads of those waiting on the landing.
                    centres[i] = V(mx, 8.95f, LadderZ - .4f);
                    sizes[i] = V(2.6f, 1.9f, 1.2f);
                    backs[i] = ladderFoot;
                }
                else
                {
                    centres[i] = V(mx, StairY(z) + 1f, z);
                    sizes[i] = V(PassX1 - PassX0, 3.4f, T.EyeZone);
                    backs[i] = stairFoot;
                }
                // The portrait on the gallery's side (its eyes glow) and its two holes on the passage's side.
                Portrait(g, "PG keeper's portrait", V(HallX, eyeY - .4f, z), 1.8f, 2.4f, Vector3.left, i + 1);
                for (int e = 0; e < 2; e++)
                {
                    float ez = z + (e == 0 ? -.22f : .22f);
                    glows[i * 4 + e] = YardKit.Ball(g, "PG portrait eye", V(HallX - .08f, eyeY, ez), .16f, Dark, YardKit.Solid.None).GetComponent<Renderer>();
                    glows[i * 4 + 2 + e] = YardKit.Ball(g, "PG eye hole", V(PassX0 + .03f, eyeY, ez), .16f, Dark, YardKit.Solid.None).GetComponent<Renderer>();
                }
                // While lit: two red beams fanning across the way, and the lit stretch of it.
                var beam = new GameObject("PG eye beams " + (i + 1)).transform;
                beam.SetParent(g, false);
                float reach = ladder ? .5f : T.EyeZone * .5f, drop = ladder ? .9f : 1.4f;
                foreach (float s in new[] { -1f, 1f })
                    YardKit.Slab(beam, "PG eye beam", V(PassX0 + .05f, eyeY, z + s * .22f), V(PassX1, eyeY - drop, z + s * reach), .06f, .06f, Look.Comb, YardKit.Solid.None);
                // (R1127: on the leaning ladder's face)
                if (ladder) Picture(beam, "PG lit stretch", OnLadder(V(mx, 8.95f, LadderFace - .03f)), V(2.2f, 1.9f, .02f), Look.Comb, LadderTurn);
                else YardKit.Slab(beam, "PG lit stretch", V(mx, StairY(z - reach) + .04f, z - reach), V(mx, StairY(z + reach) + .04f, z + reach),
                                  PassX1 - PassX0 - .1f, .02f, Look.Comb, YardKit.Solid.None);
                beam.gameObject.SetActive(false);
                beams[i] = beam.gameObject;
                var setter = Person(g, "PG servant setting a caught pawn down", backs[i] + V(1.3f, 0f, -.3f), Figure);
                setter.gameObject.SetActive(false);
                servants[i] = setter.gameObject;
                // The keeper with his lamp on a stepladder, on the gallery's side.
                float stand = Mathf.Max(0f, eyeY - 1.55f);
                Picture(g, "PG keeper's stepladder", V(HallX - 1f, stand * .5f, z + 1f), V(.8f, Mathf.Max(.05f, stand), .6f), Wood);
                Person(g, "PG gallery keeper", V(HallX - 1f, stand, z + 1f), Figure, -90f);
                YardKit.Ball(g, "PG keeper's lamp", V(HallX - .6f, stand + 1f, z + 1.4f), .25f, YardKit.Lamp, YardKit.Solid.None);
            }
            g.gameObject.AddComponent<EyeHoles>().Configure(glows, beams, servants, centres, sizes, backs, Dark, YardKit.Lamp, Look.Comb);
        }

        // ------------------------------------------------------------------ ③ the restorer's seesaw scaffold

        static void ScaffoldBridge(CourseBuilder b)
        {
            var bridge = Crossing(b, "PG scaffold bridge", BridgeE, BridgeW, out float length);
            float half = length * .5f, w = T.SeeWide;
            // The fixed boards at both ends (into the doorsteps' ledges).
            foreach (float s in new[] { -1f, 1f })
            {
                float a = s * FixedFrom, c = s * (half + .3f);
                var board = YardKit.Box(bridge, "PG scaffold boards", V(0f, -.125f, (a + c) * .5f), V(w, .25f, Mathf.Abs(c - a)), Look.Floor, YardKit.Solid.NoClimb);
                board.AddComponent<CourseFloor>();
                Picture(bridge, "PG scaffold pole", V(0f, -BridgeY * .5f, s * (FixedFrom + 2.6f)), V(.15f, BridgeY - .3f, .15f), Wood);
            }
            // The seesaw: the plank turns about the trestle's top (SeesawPlank), the restorer walks it with his buckets.
            var pivot = new GameObject("PG restorer's seesaw").transform;
            pivot.SetParent(bridge, false);
            var plankGo = new GameObject("PG seesaw plank");
            plankGo.transform.SetParent(pivot, false);
            var body = plankGo.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            var plank = YardKit.Box(plankGo.transform, "PG seesaw plank board", V(0f, -.1f, 0f), V(w, .2f, T.SeeL), Look.Mover, YardKit.Solid.NoClimb);
            plank.AddComponent<CourseFloor>();
            for (int i = 0; i < 5; i++)
                Picture(plankGo.transform, "PG paint drip", V(-.6f + .3f * i, .005f, -4f + 2f * i), V(.25f, .01f, .35f), Canvas(i));
            var restorer = new GameObject("PG restorer").transform;
            restorer.SetParent(plankGo.transform, false);
            restorer.localPosition = V(.55f, 0f, -T.SeeHalf);
            YardKit.Box(restorer, "PG restorer body", V(0f, .85f, 0f), V(.55f, 1.7f, .45f), Figure, YardKit.Solid.NoClimb);
            YardKit.Ball(restorer, "PG restorer head", V(0f, 1.95f, 0f), .4f, Figure, YardKit.Solid.None);
            // R1083 12-16 (the user: "응, 빼줘"): the buckets are pictures only - their models now stand at the plank's ends
            // (PortraitGalleryDressing.BucketsToEnds), so boxes going along with her would be walls nobody can see
            foreach (float x in new[] { -.45f, .45f })
                YardKit.Box(restorer, "PG paint bucket", V(x, .35f, 0f), V(.32f, .36f, .32f), Canvas(x < 0f ? 0 : 3), YardKit.Solid.None);
            var brush = new GameObject("PG restorer's brush").transform;
            brush.SetParent(restorer, false);
            YardKit.Slab(brush, "PG long brush", V(.4f, 1.2f, 0f), V(.9f, -3.2f, .3f), .06f, .06f, Wood, YardKit.Solid.None);
            pivot.gameObject.AddComponent<SeesawPlank>().Configure(body, restorer, brush, w);
            // The trestle under the pivot and the portrait being restored, hung under the bridge (pictures).
            foreach (float x in new[] { -.5f, .5f })
                foreach (float z in new[] { -.5f, .5f })
                    Picture(bridge, "PG trestle pole", V(x, -BridgeY * .5f - .2f, z), V(.15f, BridgeY - .4f, .15f), Wood);
            YardKit.Cylinder(bridge, "PG trestle axle", V(0f, -.32f, 0f), Vector3.right, .25f, w + .4f, Iron, YardKit.Solid.None);
            Portrait(bridge, "PG portrait being restored", V(-.6f, -4.2f, 3.5f), 6f, 4.6f, Vector3.left, 4);
        }

        // ------------------------------------------------------------------ ④ the picture store's hanging racks

        static void RackStore(CourseBuilder b)
        {
            for (int i = 0; i < T.GateZ.Length; i++)
            {
                float z = T.GateZ[i], floor = StoreFloor(z);
                // Built in the bay, its east edge 0.6 m behind the passage's wall line; it slides out 4.5 m.
                var root = Root(b, "PG hanging rack (gate " + (i + 1) + ")", V(StoreX0 - .6f, floor, z));
                YardKit.Box(root, "PG rack mesh", V(-T.PanelSlide * .5f, .05f + T.PanelH * .5f, 0f), V(T.PanelSlide, T.PanelH, .1f), Look.Climb, YardKit.Solid.Solid);
                // The carriage on top reaches north only: a climber from the south tops out onto it (not into its edge).
                var top = YardKit.Box(root, "PG rack carriage top", V(-T.PanelSlide * .5f, .05f + T.PanelH + .1f, .325f), V(T.PanelSlide, .2f, .75f), Look.Mover, YardKit.Solid.NoClimb);
                top.AddComponent<CourseFloor>();
                foreach (float s in new[] { -1f, 1f })
                    Portrait(root, "PG picture on the rack", V(-1.6f - .9f * (s + 1f), 1.9f, s * .06f), 1.3f, 1.6f, s > 0f ? Vector3.forward : Vector3.back, i + (s > 0f ? 2 : 0));
                root.gameObject.AddComponent<HangingRack>().Configure(i, b.parent, floor, StoreX0, StoreX1);
                Picture(b.parent, "PG rack rail", V((BayX0 + StoreX1) * .5f, LoftY - .15f, z), V(StoreX1 - BayX0, .12f, .12f), Iron);
            }
            // The climbing rack against the step's face (out 8 s of 14: the only way up).
            var climb = Root(b, "PG hanging rack (the climb)", V(StoreX0 - .6f, StoreY, T.ClimbZ));
            YardKit.Box(climb, "PG climbing rack mesh", V(-T.PanelSlide * .5f, (BeamY - StoreY) * .5f, 0f), V(T.PanelSlide, BeamY - StoreY, .2f), Look.Climb, YardKit.Solid.Solid);
            for (float y = .4f; y < BeamY - StoreY; y += .5f)
                Picture(climb, "PG climbing rack bar", V(-T.PanelSlide * .5f, y, -.12f), V(T.PanelSlide - .1f, .05f, .05f), Iron);
            climb.gameObject.AddComponent<HangingRack>().Configure(-1, b.parent, StoreY, StoreX0, StoreX1);
            Picture(b.parent, "PG rack rail", V((BayX0 + StoreX1) * .5f, LoftY - .15f, T.ClimbZ), V(StoreX1 - BayX0, .12f, .12f), Iron);
            // The other racks hung close in the bay (pictures) and the store keeper with his hook.
            for (float z = BayZ0 + .6f; z < BayZ1 - .4f; z += .7f)
            {
                bool moving = Mathf.Abs(z - T.GateZ[0]) < .5f || Mathf.Abs(z - T.GateZ[1]) < .5f || Mathf.Abs(z - T.ClimbZ) < .5f;
                if (!moving) Picture(b.parent, "PG stored rack", V(BayX0 + 2.6f, StoreFloor(z) + 2f, z), V(4.4f, 3.4f, .05f), Iron);
            }
            Person(b.parent, "PG store keeper", V(BayX0 + .4f, BridgeY, 88.5f), Figure, 90f);
        }

        // ------------------------------------------------------------------ ⑤ the frame beam's boards

        static void FrameBeam(CourseBuilder b)
        {
            var beam = Crossing(b, "PG frame beam", BeamW, BeamE, out float length);
            float l = length / T.Slots;
            var colliders = new Collider[T.Slots];
            var pictures = new Renderer[T.Slots];
            for (int j = 0; j < T.Slots; j++)
            {
                // A missing board leaves a gap of one slot (1.5 m, the running jump's). Its top 5 mm under the beam's
                // level, so the end boards do not flicker with the doorsteps they lie on.
                var board = YardKit.Box(beam, "PG beam board " + (j + 1), V(0f, T.BoardY, BeamBoards.SlotZ(j)), V(BoardWide, .12f, l - .01f), Wood, YardKit.Solid.NoClimb);
                board.AddComponent<CourseFloor>();
                // 12-19: a body that jolts and rises with its picture (BeamBoard), told its slot before it wakes
                board.SetActive(false);
                board.AddComponent<BeamBoard>().Configure(j);
                board.SetActive(true);
                colliders[j] = board.GetComponent<Collider>();
                pictures[j] = board.GetComponent<Renderer>();
            }
            // The iron beam itself is a picture: a lifted board leaves a real gap.
            Picture(beam, "PG frame beam iron", V(0f, -.5f, 0f), V(.45f, .76f, length + .8f), Iron);
            Picture(beam, "PG crews' rail", V(BoardWide * .5f + .25f, -.75f, 0f), V(.08f, .08f, length), Iron);
            var crews = new Transform[T.Crews];
            var carried = new Transform[T.Crews];
            for (int c = 0; c < T.Crews; c++)
            {
                var crew = new GameObject("PG hanging crew " + (c + 1)).transform;
                crew.SetParent(beam, false);
                crew.localPosition = V(BoardWide * .5f + .5f, -2.05f, BeamBoards.SlotZ(T.Slots - 1));
                Person(crew, "PG hanging worker", V(0f, 0f, -.45f), Figure, -90f);
                Person(crew, "PG hanging worker", V(0f, 0f, .45f), Figure, -90f);
                crews[c] = crew;
                var lifted = Picture(beam, "PG lifted board " + (c + 1), Vector3.zero, V(BoardWide, .12f, l - .03f), Wood);
                lifted.SetActive(false);
                carried[c] = lifted.transform;
            }
            beam.gameObject.AddComponent<BeamBoards>().Configure(colliders, pictures, carried, crews, Wood, Look.Comb, BoardWide);
            // The new king's portrait hanging under the beam on its chains, and the spare boards' stacks at both ends.
            Portrait(beam, "PG the new king's portrait", V(0f, -5.4f, 0f), 8f, 6f, Vector3.right, 0);
            Portrait(beam, "PG the new king's portrait", V(-.1f, -5.4f, 0f), 8f, 6f, Vector3.left, 0);
            foreach (float z in new[] { -3.5f, 3.5f })
                YardKit.Cylinder(beam, "PG portrait chain", V(0f, -1.6f, z), Vector3.up, .06f, 2f, Iron, YardKit.Solid.None);
            Picture(b.parent, "PG spare boards (west)", V(-14f, BeamY + .3f, StoreZ1 - .8f), V(.9f, .6f, 1.4f), Wood);
            Picture(b.parent, "PG spare boards (east)", V(14f, BeamY + .3f, UpZ0 + .8f), V(.9f, .6f, 1.4f), Wood);
        }

        // ------------------------------------------------------------------ ⑥ the skylight's louvers

        static void LouverWalk(CourseBuilder b)
        {
            var walk = Crossing(b, "PG skylight walk", SkyE, SkyW, out float length);
            float l = length / T.SlatCount;
            var floors = new Collider[T.SlatCount];
            var pictures = new Transform[T.SlatCount];
            for (int i = 0; i < T.SlatCount; i++)
            {
                // The floor while the slat lies flat (no picture), and the slat that turns on its long axis.
                var floor = YardKit.Box(walk, "PG louver floor " + (i + 1), V(0f, -.05f, Louvers.SlatZ(i)), V(T.SkyWide, .1f, l - .02f), Look.Floor, YardKit.Solid.NoClimb);
                Object.DestroyImmediate(floor.GetComponent<MeshRenderer>());
                floor.AddComponent<CourseFloor>();
                floors[i] = floor.GetComponent<Collider>();
                var hinge = new GameObject("PG louver " + (i + 1)).transform;
                hinge.SetParent(walk, false);
                hinge.localPosition = V(0f, -.05f, Louvers.SlatZ(i));
                Picture(hinge, "PG louver slat", Vector3.zero, V(T.SkyWide - .04f, .06f, l - .06f), Wood);
                pictures[i] = hinge;
            }
            foreach (float s in new[] { -1f, 1f })
                Picture(walk, "PG louver stringer", V(s * (T.SkyWide * .5f + .06f), -.35f, 0f), V(.1f, .3f, length + .6f), Iron);
            walk.gameObject.AddComponent<Louvers>().Configure(floors, pictures);
            // The servant at the crank by the east doorstep.
            Person(b.parent, "PG servant at the louvers' crank", V(13.8f, SkyY, SkyOpenZ1 - .4f), Figure, -90f);
            YardKit.Cylinder(b.parent, "PG louver crank", V(13.2f, SkyY + 1f, SkyOpenZ1 - .4f), Vector3.right, .7f, .1f, Iron, YardKit.Solid.None);
        }

        // ------------------------------------------------------------------ ⑦ the portrait rooms

        static void RoomPortraits(CourseBuilder b)
        {
            var g = b.Group("PG portrait rooms");
            int n = T.PartitionZ.Length;
            var floors = new Collider[2 * n];
            var canvases = new GameObject[2 * n];
            var torn = new GameObject[2 * n];
            var backs = new GameObject[2 * n];
            var lights = new GameObject[2 * n];
            var leaves = new Transform[2 * n];
            for (int p = 0; p < n; p++)
                for (int d = 0; d < 2; d++)
                {
                    int k = 2 * p + d;
                    float x = T.DoorX(p, d), z = T.PartitionZ[p], cy = SkyY + T.DoorTall * .5f;
                    // The box behind the canvas: its floor (lets go under a chute's tearer), its back (only a chute's).
                    var floor = YardKit.Box(g, "PG portrait box floor", V(x, SkyY - .15f, z + T.PartT * .5f), V(T.DoorW, .3f, T.PartT), Look.Floor, YardKit.Solid.NoClimb);
                    floor.AddComponent<CourseFloor>();
                    floors[k] = floor.GetComponent<Collider>();
                    backs[k] = YardKit.Box(g, "PG chute's back", V(x, cy, z + T.PartT - .075f), V(T.DoorW, T.DoorTall, .15f), Look.NoClimb, YardKit.Solid.NoClimb);
                    // The canvas (both alike), the gilt frame round it, the torn canvas, the door's light and its leaf.
                    canvases[k] = Picture(g, "PG portrait canvas", V(x, cy, z + .06f), V(T.DoorW - .04f, T.DoorTall - .04f, .04f), Canvas(p + 2 * d));
                    Picture(g, "PG portrait frame", V(x, SkyY + T.DoorTall + .08f, z - .03f), V(T.DoorW + .32f, .16f, .06f), Gilt);
                    foreach (float s in new[] { -1f, 1f })
                        Picture(g, "PG portrait frame", V(x + s * (T.DoorW * .5f + .08f), cy, z - .03f), V(.16f, T.DoorTall + .16f, .06f), Gilt);
                    var rip = new GameObject("PG torn canvas").transform;
                    rip.SetParent(g, false);
                    Picture(rip, "PG torn canvas hole", V(x, cy - .2f, z + .9f), V(T.DoorW - .1f, T.DoorTall - .3f, .02f), Dark);
                    foreach (float s in new[] { -1f, 1f })
                        Picture(rip, "PG torn canvas shred", V(x + s * (T.DoorW * .5f - .25f), cy + .1f, z + .07f), V(.45f, T.DoorTall - .5f, .03f), Canvas(p + 2 * d));
                    Picture(rip, "PG torn canvas shred", V(x, SkyY + T.DoorTall - .3f, z + .07f), V(T.DoorW - .1f, .5f, .03f), Canvas(p + 2 * d));
                    rip.gameObject.SetActive(false);
                    torn[k] = rip.gameObject;
                    lights[k] = Picture(g, "PG door light", V(x, SkyY + .02f, z + T.PartT * .5f), V(T.DoorW - .2f, .02f, T.PartT - .1f), YardKit.Lamp);
                    var hinge = new GameObject("PG hidden door leaf").transform;
                    hinge.SetParent(g, false);
                    hinge.localPosition = V(x - T.DoorW * .5f, SkyY, z + T.PartT);
                    hinge.localRotation = Quaternion.Euler(0f, -100f, 0f);   // shown only once opened: swung into the next room
                    Picture(hinge, "PG hidden door leaf", V(T.DoorW * .5f, T.DoorTall * .5f, .03f), V(T.DoorW - .04f, T.DoorTall - .04f, .06f), Canvas(p + 2 * d));
                    leaves[k] = hinge;
                }
            var rooms = g.gameObject.AddComponent<PortraitRooms>();
            rooms.Configure(floors, canvases, torn, backs, lights, leaves, SkyY);
            rooms.Draw(1);   // the edit-mode build's answer; a round draws its own (OnSection)
        }

        // ------------------------------------------------------------------ pictures on the walls

        static void WallPictures(CourseBuilder b)
        {
            int c = 0;
            // The workshop's walls over the frames' doors, the store's wall, the far stretches.
            foreach (float z in new[] { 11f, 21f, 29f, 37f })
            {
                Portrait(b.parent, "PG gallery portrait", V(-HallX, 5.2f, z), 2.4f, 3f, Vector3.right, c++);
                if (z < 36f) Portrait(b.parent, "PG gallery portrait", V(HallX, 5.2f, z), 2.4f, 3f, Vector3.left, c++);
            }
            foreach (float z in new[] { 54f, 64f, 92f, 120f, 150f })
                Portrait(b.parent, "PG gallery portrait", V(-HallX, 6f, z), 4f, 5f, Vector3.right, c++);
            foreach (float z in new[] { 86f, 96f, 140f, 152f })
                Portrait(b.parent, "PG gallery portrait", V(HallX, 6f, z), 4f, 5f, Vector3.left, c++);
            // The equestrian portrait on the north wall under the balcony, and its crest over the exit.
            Portrait(b.parent, "PG equestrian portrait", V(0f, 7.5f, NorthZ0), 14f, 10f, Vector3.back, 1);
            Portrait(b.parent, "PG equestrian crest", V(0f, SkyY + ExitTall + .95f, NorthZ0), 4f, .9f, Vector3.back, 2);
        }
    }
}
