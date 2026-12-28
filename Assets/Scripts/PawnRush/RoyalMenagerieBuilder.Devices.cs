using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;
using Look = ChessFight.PawnRush.RoyalClockTowerLook;
using T = ChessFight.PawnRush.RoyalMenagerieTimes;

namespace ChessFight.PawnRush
{
    // The animals (왕실 동물원, R1121, grey box): stand-in shapes in their own colours, no models (models later from Tripo);
    // their colliders are what the game judges by. Movers are built at their reference pose, unturned (RampartMover). After
    // the user's first look (12-20: "캥거루 형태 캥거루 주머니 같이", "게 형태가 있어야지", "오랑우탄 모델을 형태를 갖추어")
    // most animals judge by a plain hidden box and are drawn with rounded pictures round it.
    public static partial class RoyalMenagerieBuilder
    {
        // A flat picture strip from a to c on the ground (a groove, a carpet, an arrow's shaft).
        static GameObject Strip(Transform parent, string name, Vector3 a, Vector3 c, float width, Material material)
        {
            Vector3 d = c - a;
            float length = d.magnitude;
            if (length < .01f) return null;
            return Picture(parent, name, (a + c) * .5f, V(width, .02f, length), material, Quaternion.LookRotation(d / length, Vector3.up));
        }

        static Transform Root(Transform parent, string name, Vector3 at)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at;
            return go.transform;
        }

        // A collider that cannot be held and is not drawn (an animal's body: its pictures are round it).
        static GameObject Hidden(Transform parent, string name, Vector3 centre, Vector3 size, Quaternion? turn = null)
        {
            var go = YardKit.Box(parent, name, centre, size, Look.NoClimb, YardKit.Solid.NoClimb, turn);
            Undrawn(go);
            return go;
        }

        static void Undrawn(GameObject go)
        {
            Object.DestroyImmediate(go.GetComponent<MeshRenderer>());
            Object.DestroyImmediate(go.GetComponent<MeshFilter>());
        }

        // A rounded picture: a ball stretched to `size`.
        static GameObject Egg(Transform parent, string name, Vector3 centre, Vector3 size, Material material, Quaternion? turn = null)
        {
            var go = YardKit.Ball(parent, name, centre, 1f, material, YardKit.Solid.None);
            go.transform.localScale = size;
            if (turn.HasValue) go.transform.localRotation = turn.Value;
            return go;
        }

        // A flat round picture lying on the floor (a ring on the ground), `diameter` across.
        static Transform Limb(Transform parent, string name)
        {
            var bar = Root(parent, name, Vector3.zero);
            YardKit.Cylinder(bar, name, Vector3.zero, Vector3.forward, 1f, 1f, Orang, YardKit.Solid.None);
            return bar;
        }

        static Renderer Disc(Transform parent, string name, Vector3 centre, float diameter, Material material) =>
            YardKit.Cylinder(parent, name, centre, Vector3.up, diameter, .04f, material, YardKit.Solid.None).GetComponent<Renderer>();

        // ------------------------------------------------------------------ ① tigers on the meat lines

        static void Tigers(CourseBuilder b)
        {
            var at = b.Group("RM ① tigers on the meat lines");
            for (int k = 0; k < T.LineB.Length; k++)
            {
                float lb = T.LineB[k];
                // The rope's groove over the hill top, down the bank and across the lane to the post by the rail, laid on the
                // uneven ground in half-metre pieces.
                float rTop = T.WinchR - .6f, rEnd = T.RailR + .45f;
                int pieces = Mathf.CeilToInt((rTop - rEnd) / .5f);
                for (int i = 0; i < pieces; i++)
                {
                    float r0 = Mathf.Lerp(rTop, rEnd, i / (float)pieces), r1 = Mathf.Lerp(rTop, rEnd, (i + 1) / (float)pieces);
                    Strip(at, "RM meat line's groove", T.LineGround(k, r0, .012f), T.LineGround(k, r1, .012f), .35f, Groove);
                    Strip(at, "RM meat line's rope", T.LineGround(k, r0, .03f), T.LineGround(k, r1, .03f), .05f, Iron);
                }
                Picture(at, "RM meat line's post", T.LineGround(k, T.RailR + .45f, .6f), V(.3f, 1.2f, .3f), Wood);
                float turnTo = T.LineTurn(k, T.WinchR);
                Picture(at, "RM winch post", T.LineGround(k, T.WinchR, .8f), V(.5f, 1.6f, .5f), Wood, Quaternion.Euler(0f, lb + turnTo, 0f));
                var wheel = Root(at, "RM winch wheel " + k, T.LineGround(k, T.WinchR - .45f, 1.3f));
                wheel.localRotation = Quaternion.Euler(0f, T.YawUp(lb) + turnTo, 0f);
                YardKit.Cylinder(wheel, "RM winch wheel", Vector3.zero, Vector3.forward, 1.1f, .25f, Iron, YardKit.Solid.None);
                Picture(wheel, "RM winch wheel's spoke", Vector3.zero, V(.16f, 1.15f, .3f), Wood);
                var meat = YardKit.Ball(at, "RM meat " + k, T.LineGround(k, T.HillR, .3f), .6f, Meat, YardKit.Solid.None).transform;

                // The tiger (×1.5): a box body that is what bowls pawns over, stripes, a head and a tail.
                Vector3 reference = T.LineGround(k, T.TigTop, T.TigH * .5f);
                var tiger = Root(at, "RM tiger " + k, reference);
                YardKit.Box(tiger, "RM tiger's body", Vector3.zero, V(T.TigW, T.TigH, T.TigL), Tiger, YardKit.Solid.NoClimb);
                for (int s = 0; s < 4; s++)
                    Picture(tiger, "RM tiger's stripe", V(0f, .02f, -1.3f + .85f * s), V(T.TigW + .04f, T.TigH + .04f, .2f), Stripe);
                Picture(tiger, "RM tiger's head", V(0f, .3f, T.TigL * .5f + .4f), V(1.05f, .95f, .8f), Tiger);
                Picture(tiger, "RM tiger's ears", V(0f, .85f, T.TigL * .5f + .35f), V(.9f, .25f, .2f), Stripe);
                var rump = Root(tiger, "RM tiger's tail", V(0f, .35f, -T.TigL * .5f));
                Picture(rump, "RM tiger's tail", V(0f, .25f, -.7f), V(.2f, .2f, 1.4f), Stripe, Quaternion.Euler(-20f, 0f, 0f));
                tiger.gameObject.AddComponent<MeatLineTiger>().Configure(k, meat, wheel, rump, reference);
            }
        }

        // ------------------------------------------------------------------ ② elephants hunting on the board

        // Four elephants on the board (R1121 12-22, the user: "코끼리는 4마리로 줄이고 플레이어를 따라가는 추적"), each walking
        // after whoever is nearest from its home and winding its trunk round them (HuntingElephant). Its body is a hidden box
        // the height of its back (nobody climbs it or passes under it; it walks, so it shoulders pawns aside); the trunk's ring
        // on the floor is the tell.
        static void Elephants(CourseBuilder b)
        {
            var at = b.Group("RM ② elephants hunting on the board");
            for (int e = 0; e < T.Elephants; e++)
            {
                bool white = e % 2 == 0;
                Material skin = white ? ElephantWhite : ElephantGrey;
                var elephant = Root(at, "RM elephant " + e, T.ElephantSpot(e));
                // Its local +z is the way it faces (turned by the hunt).
                Hidden(elephant, "RM elephant's body", V(0f, 2.2f, -.4f), V(T.ElephantW, 4.4f, 4.4f));
                Hidden(elephant, "RM elephant's head", V(0f, 3.3f, 2.25f), V(1.7f, 1.8f, 1.3f));
                for (int side = -1; side <= 1; side += 2)
                    for (int end = -1; end <= 1; end += 2)
                        YardKit.Cylinder(elephant, "RM elephant's leg", V(side * .85f, 1f, end * 1.3f - .3f), Vector3.up, .95f, 2f, skin, YardKit.Solid.None);
                Egg(elephant, "RM elephant's body", V(0f, 2.75f, -.35f), V(2.9f, 2.6f, 4.1f), skin);
                Egg(elephant, "RM elephant's head", V(0f, 3.35f, 2f), V(1.9f, 1.9f, 1.7f), skin);
                for (int side = -1; side <= 1; side += 2)
                {
                    Picture(elephant, "RM elephant's ear", V(side * 1.15f, 3.4f, 1.6f), V(.12f, 1.8f, 1.5f), skin, Quaternion.Euler(0f, side * 28f, 0f));
                    Bar(elephant, "RM elephant's tusk", V(side * .45f, 2.75f, 2.55f), V(side * .55f, 2.55f, 3.35f), .16f, Tusk);
                    YardKit.Ball(elephant, "RM elephant's eye", V(side * .62f, 3.65f, 2.6f), .16f, Stripe, YardKit.Solid.None);
                }
                Bar(elephant, "RM elephant's tail", V(0f, 3f, -2.35f), V(0f, 1.9f, -2.6f), .14f, skin);

                // The trunk: a pivot at the head's front, a stretch child (its z scale is the trunk's length) and three
                // segments tapering to the tip.
                var trunk = Root(elephant, "RM elephant's trunk", V(0f, 3f, 2.75f));
                var stretch = Root(trunk, "RM trunk's length", Vector3.zero);
                float[] widths = { .6f, .48f, .36f };
                for (int s = 0; s < 3; s++)
                    Picture(stretch, "RM trunk", V(0f, 0f, (s + .5f) / 3f), V(widths[s], widths[s], 1f / 3f + .02f), skin);

                // Its ring on the floor (in the frame): dust while it follows someone, red once it stops.
                var ring = Root(at, "RM elephant " + e + "'s ring", T.ElephantSpot(e));
                var dust = Disc(ring, "RM ring's dust", Vector3.zero, 2f * T.GrabR, Dust);
                var danger = Disc(ring, "RM ring's danger", Vector3.zero, 2f * T.GrabR, Danger);
                ring.gameObject.SetActive(false);

                var hunter = elephant.gameObject.AddComponent<HuntingElephant>();
                hunter.Configure(e, trunk, stretch, ring, dust, danger);
                hunter.PosePicture(0.0);
            }
        }

        // ------------------------------------------------------------------ ② the wall elephant's saddle net (static)

        // An elephant eating at the hay rack, side-on to the pit under the east tier: the net hangs down its flank from the
        // saddle (orange, held); over its back the saddle's deck (4.4) leads onto the tier.
        static void WallElephant(CourseBuilder b)
        {
            var at = b.Group("RM ② the wall elephant");
            // Its body on four legs (not held), like the board's elephants: under it only the tier's wall.
            Block(b, "RM wall elephant's body", 31.9f, 35.6f, .7f, 4f, 55.8f, 61.4f).GetComponent<MeshRenderer>().sharedMaterial = ElephantGrey;
            Deck(b, "RM wall elephant's saddle", 31.7f, 35.7f, 57f, 60.3f, T.L1, .4f, Carpet);
            // 0.5 m past the outer ropes (57.45 and 59.66; 12-28, the user: "줄을 잡으면 올라가야 하는데 판정이 매끄럽지 않아" - it ended
            // 3 cm past the one and 16 past the other, and whoever took them a hand's width to the side fell off at once),
            // and its two ends not held: a pawn going along it went round them and up inside the elephant.
            YardKit.Span(at, "RM wall elephant's saddle net (held)", V(31.55f, 0f, T.NetS), V(31.75f, T.NetH, T.NetN), Look.Climb, YardKit.Solid.Solid);
            for (int end = 0; end < 2; end++)
                YardKit.Span(at, "RM wall elephant's saddle net's end", V(31.58f, 0f, end == 0 ? T.NetS - .05f : T.NetN), V(31.9f, T.NetH, end == 0 ? T.NetS : T.NetN + .05f),
                             ElephantGrey, YardKit.Solid.NoClimb);
            Picture(at, "RM wall elephant's head", V(33.75f, 3.1f, 62.1f), V(1.6f, 1.8f, 1.4f), ElephantGrey);
            Picture(at, "RM wall elephant's trunk", V(34.6f, 3.2f, 62.6f), V(.4f, .4f, 2f), ElephantGrey, Quaternion.Euler(-30f, 40f, 0f));
            for (int i = 0; i < 4; i++)
                YardKit.Box(at, "RM wall elephant's leg", V(32.55f + (i % 2) * 2.4f, .36f, 56.45f + (i / 2) * 4.3f), V(.9f, .72f, .9f), ElephantGrey, YardKit.Solid.NoClimb);
            for (int side = 0; side < 2; side++)
                Picture(at, "RM wall elephant's ear", V(32.85f + side * 1.8f, 3.3f, 61.6f), V(.15f, 1.5f, 1.3f), ElephantGrey, Quaternion.Euler(0f, 90f, 0f));
            for (int s = 0; s < 6; s++)
                Picture(at, "RM net's rope", V(31.5f, T.NetH * .5f, 57.5f + .45f * s), V(.06f, T.NetH, .06f), Wood);
        }

        // ------------------------------------------------------------------ ③ kangaroos at the ha-ha

        // A kangaroo crouched forward over its open pouch (12-25: the judged pouch is the drawn one's own shape - a bowl and a wall
        // up to its rim, KangarooPouchShape - on a body of its own that goes with it; the body is capsules round the drawn one as
        // it sits: rm_roo_check.py's measures). The grey pictures are what is seen without the model.
        static void Kangaroos(CourseBuilder b)
        {
            var at = b.Group("RM ③ kangaroos at the ha-ha");
            for (int i = 0; i < T.RooR.Length; i++)
            {
                var roo = Root(at, "RM kangaroo " + i, T.RooHome(i));
                // Its local +z is the way it faces.
                var body = new List<Collider>
                {
                    Limbed(roo, "RM kangaroo's rump", V(0f, 1.2f, -.62f), V(0f, 1.45f, -.36f), .7f),
                    Limbed(roo, "RM kangaroo's chest", V(0f, 1.6f, -.15f), V(0f, 1.95f, .26f), .5f),
                    Limbed(roo, "RM kangaroo's neck", V(0f, 2.1f, .48f), V(0f, 2.4f, .7f), .3f),
                    Limbed(roo, "RM kangaroo's head", V(0f, 2.45f, .75f), V(0f, 2.5f, 1.15f), .38f),
                    Limbed(roo, "RM kangaroo's tail", V(0f, 1.2f, -.7f), V(0f, .72f, -1.88f), .42f),
                    Limbed(roo, "RM kangaroo's tail", V(0f, .72f, -1.88f), V(0f, .44f, -3.05f), .35f),
                    Limbed(roo, "RM kangaroo's tail", V(0f, .44f, -3.05f), V(0f, .62f, -4f), .27f),
                };
                for (int side = -1; side <= 1; side += 2)
                {
                    body.Add(Limbed(roo, "RM kangaroo's thigh", V(side * .5f, 1.35f, -.25f), V(side * 1.02f, 1.02f, .27f), .3f));
                    body.Add(Limbed(roo, "RM kangaroo's shin", V(side * 1.05f, 1f, .3f), V(side * .59f, .26f, -.24f), .17f));
                    body.Add(Limbed(roo, "RM kangaroo's foot", V(side * .6f, .16f, -.2f), V(side * .85f, .12f, 1.05f), .13f));
                }
                var core = new Collider[] { Limbed(roo, "RM kangaroo's hips (standing)", V(0f, .5f, 0f), V(0f, 2.1f, 0f), .5f) };

                Egg(roo, "RM kangaroo's pouch", V(0f, .5f, .84f), V(1.5f, .9f, 1.15f), RooBelly);
                Egg(roo, "RM kangaroo's pouch opening", V(0f, .8f, .82f), V(1.3f, .3f, .95f), RooLining);
                for (int side = -1; side <= 1; side += 2)
                {
                    Picture(roo, "RM kangaroo's foot", V(side * .8f, .11f, .35f), V(.3f, .22f, 1.5f), Roo);
                    Egg(roo, "RM kangaroo's thigh", V(side * .8f, 1.1f, 0f), V(.72f, 1f, 1.35f), Roo);
                    Bar(roo, "RM kangaroo's arm", V(side * .4f, 1.9f, .5f), V(side * .64f, 1.15f, .95f), .18f, Roo);
                    Picture(roo, "RM kangaroo's ear", V(side * .2f, 3f, .55f), V(.12f, .55f, .22f), Roo, Quaternion.Euler(0f, 0f, -side * 14f));
                }
                Egg(roo, "RM kangaroo's body", V(0f, 1.5f, -.3f), V(1.4f, 1.6f, 1.7f), Roo, Quaternion.Euler(40f, 0f, 0f));
                Egg(roo, "RM kangaroo's head", V(0f, 2.5f, .85f), V(.7f, .7f, 1f), Roo);
                Egg(roo, "RM kangaroo's tail", V(0f, .8f, -2.2f), V(.6f, .6f, 3.6f), Roo, Quaternion.Euler(-14f, 0f, 0f));

                // The pouch, a body of its own beside it.
                var sack = Root(at, "RM kangaroo " + i + "'s pouch", T.RooHome(i));
                var rim = Root(sack, "RM kangaroo's pouch rim", Vector3.zero);
                var parts = new List<Collider>();
                Hulls(sack.gameObject, KangarooPouchShape.FloorParts, parts);
                Hulls(rim.gameObject, KangarooPouchShape.RimParts, parts);
                var pouch = sack.gameObject.AddComponent<KangarooPouch>();
                var kangaroo = roo.gameObject.AddComponent<PouchKangaroo>();
                kangaroo.Configure(i, pouch, body.ToArray(), core);
                pouch.Configure(kangaroo, rim, parts.ToArray());
            }
            // The ha-ha's far side: the north-east tier's wall, and a feed trough there.
            Picture(at, "RM ha-ha's sign post", T.P(T.HahaB1 + .5f, T.TierR0 + 1f, T.L1 + 1f), V(.2f, 2f, .2f), Wood);
        }

        // A capsule from a to c that cannot be held and is not drawn (part of an animal's body).
        static Collider Limbed(Transform parent, string name, Vector3 a, Vector3 c, float radius)
        {
            var limb = Root(parent, name, (a + c) * .5f);
            limb.localRotation = Quaternion.FromToRotation(Vector3.up, c - a);
            var capsule = limb.gameObject.AddComponent<CapsuleCollider>();
            capsule.radius = radius;
            capsule.height = (c - a).magnitude + 2f * radius;
            limb.gameObject.AddComponent<NoClimbSurface>();
            return capsule;
        }

        // Convex pieces of one thing on one object, none of them to be held.
        static void Hulls(GameObject on, Mesh[] pieces, List<Collider> to)
        {
            foreach (var mesh in pieces)
            {
                var c = on.AddComponent<MeshCollider>();
                c.convex = true;
                c.sharedMesh = mesh;
                to.Add(c);
            }
            on.AddComponent<NoClimbSurface>();
        }

        // ------------------------------------------------------------------ ④ giraffes over the pen

        // Two whole giraffes in the pen between the north-east tier and the beach (12-25: made again, their solid parts cut from
        // the drawn skin - RoyalMenagerieTimes.Giraffes): the step onto the rump, the back, the lowered neck, between the horns,
        // down the face and off the nose onto the sand, or onto the second one's wooden stand; the hay racks they eat from.
        static void Giraffes(CourseBuilder b)
        {
            var at = b.Group("RM ④ giraffes in the pen");
            var held = T.GirHeld;
            for (int i = 0; i < T.NeckR.Length; i++)
            {
                // Its own frame (between its hooves, facing the beach), its back a floor that stays, and one mover a bone for
                // the neck's walked pieces and the head's solid parts (12-25, RoyalMenagerieTimes.Giraffes: hulls cut from the
                // drawn skin, held by the sums that pose it). None of it can be held: a slip off the neck is a fall.
                var stand = Root(at, "RM giraffe " + i, T.GirAt(i));
                stand.localRotation = T.GirTurn(i);
                var ridden = new Dictionary<int, Transform>();
                foreach (var part in T.GirParts)
                {
                    var host = stand;
                    if (part.Bone >= 0 && !ridden.TryGetValue(part.Bone, out host))
                    {
                        host = Root(stand, "RM giraffe " + i + "'s " + T.GirBone[part.Bone], held.At[part.Bone]);
                        host.localRotation = held.Turn[part.Bone];
                        ridden[part.Bone] = host;
                    }
                    var piece = Hull(host, "RM giraffe's " + part.Name, part.Points, part.Bone >= 0 ? T.GirRest[part.Bone] : Vector3.zero, part.Tris, part.Name == "horn" ? GiraffeSpot : Giraffe);
                    piece.AddComponent<NoClimbSurface>();
                    if (part.Floor) piece.AddComponent<CourseFloor>().sloped = true;
                    else piece.GetComponent<Collider>().sharedMaterial = SlipperyHay;      // the horns: a pawn off the middle slides in between them
                }
                foreach (var kv in ridden) kv.Value.gameObject.AddComponent<GiraffePart>().Configure(i, kv.Key);

                // The step from the tier's edge over its tail onto its rump; the wooden stand before the second one's nose
                // (the pen is a metre wider there).
                Vector3 down = T.Ahead(T.YawDown(T.PenB1)), up = T.Ahead(T.YawUp(T.PenB0));
                YardKit.Box(at, "RM giraffe's step", T.Rump(i) + down * (T.GirStep * .5f) + Vector3.down * .04f, V(T.GirStepW, .08f, T.GirStep), Wood, YardKit.Solid.NoClimb,
                            Quaternion.LookRotation(down, Vector3.up)).AddComponent<CourseFloor>();
                float deck = T.GirDeck(i);
                Vector3 edge = T.P(T.PenB0, T.NeckR[i], T.L2);
                var turn = Quaternion.LookRotation(up, Vector3.up);
                if (deck > .05f)
                {
                    YardKit.Box(at, "RM giraffe's stand", edge + up * (deck * .5f) + Vector3.down * .1f, V(T.GirStandW, .2f, deck), Wood, YardKit.Solid.NoClimb, turn).AddComponent<CourseFloor>();
                    foreach (float s in new[] { -1f, 1f })
                        Bar(at, "RM giraffe's stand post", edge + up * (deck - .15f) + turn * V(s * (T.GirStandW * .5f - .2f), -.2f, 0f), T.P(T.PenB0, T.NeckR[i], T.PenFloor) + up * (deck - .15f) + turn * V(s * (T.GirStandW * .5f - .2f), 0f, 0f), .18f, Wood);
                }
                // The hay rack it eats from, hung under that edge: its hay slopes 50 degrees down from the edge and is
                // slippery - nobody stands under the head as it comes down.
                Vector3 hook = edge + up * deck;
                var rackPoints = new List<Vector3>();
                foreach (float s in new[] { -1f, 1f })
                    foreach (var p in T.GirRack) rackPoints.Add(hook + turn * V(s * T.GirRackW * .5f, p.y, p.x));
                int n = T.GirRack.Length;
                var rackTris = new List<int>();
                for (int k = 0; k < n; k++)
                {
                    int l = (k + 1) % n;
                    rackTris.AddRange(new[] { k, n + k, l, l, n + k, n + l });
                    if (k > 0 && k + 1 < n) rackTris.AddRange(new[] { 0, k, k + 1, n, n + k + 1, n + k });
                }
                var rack = Hull(at, "RM giraffe's rack", rackPoints.ToArray(), Vector3.zero, rackTris.ToArray(), Hay);
                rack.AddComponent<NoClimbSurface>();
                rack.GetComponent<Collider>().sharedMaterial = SlipperyHay;
            }
            // The pen's back bars (outer side) - its floor ends a run (Course).
            BarsRing(b, "RM giraffe pen's back bars", T.PenB0, T.PenB1, RowR1, 0f, T.L2 + 1.2f, 1.2f, false);
        }

        static PhysicsMaterial slipperyHay;
        static PhysicsMaterial SlipperyHay => slipperyHay != null ? slipperyHay : (slipperyHay = new PhysicsMaterial("Menagerie hay rack")
        {
            dynamicFriction = 0f,
            staticFriction = 0f,
            frictionCombine = PhysicsMaterialCombine.Minimum,
            bounciness = 0f,
            bounceCombine = PhysicsMaterialCombine.Minimum
        });

        // A convex solid of the given points and triangles, flat faced, its points taken from `origin`.
        static GameObject Hull(Transform parent, string name, Vector3[] points, Vector3 origin, int[] tris, Material material)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var corners = new Vector3[tris.Length];
            var order = new int[tris.Length];
            var uvs = new Vector2[tris.Length];
            for (int k = 0; k < tris.Length; k++)
            {
                corners[k] = points[tris[k]] - origin;
                order[k] = k;
                uvs[k] = new Vector2(corners[k].x + corners[k].z, corners[k].y);
            }
            var mesh = new Mesh { name = name, vertices = corners, uv = uvs, triangles = order };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
            var hull = go.AddComponent<MeshCollider>();
            hull.convex = true;
            hull.sharedMesh = mesh;
            return go;
        }

        // ------------------------------------------------------------------ ⑤ crabs on the beach

        // Four crabs in a file across the beach, walking sideways together, their claws to whoever comes from the giraffes.
        static void Crabs(CourseBuilder b)
        {
            var at = b.Group("RM ⑤ crabs on the beach");
            var turn = Quaternion.Euler(0f, T.CrabB, 0f);
            for (int k = 0; k < 4; k++)
            {
                Vector3 reference = T.P(T.CrabB, T.CrabMiddleR(k), T.L2);
                var crab = Root(at, "RM crab " + k, reference);
                crab.localRotation = turn;   // +z out from the cage's middle: the way the file walks; +x to the giraffes
                Hidden(crab, "RM crab's body", V(0f, .5f, 0f), V(T.CrabDepth, 1f, T.CrabW - .2f));
                Egg(crab, "RM crab's shell", V(0f, .58f, 0f), V(1.45f, .6f, 2.4f), Crab);
                Egg(crab, "RM crab's underside", V(0f, .4f, 0f), V(1.15f, .3f, 2f), CrabBelly);
                Picture(crab, "RM crab's mouth", V(.66f, .45f, 0f), V(.12f, .16f, .5f), CrabBelly);
                // Four legs a side, short and stout, out to the sides and splayed (a crab walks sideways, along its z).
                for (int end = -1; end <= 1; end += 2)
                    for (int l = 0; l < 4; l++)
                    {
                        float x = -.45f + l * .28f;
                        Vector3 hip = V(x, .5f, end * .9f), knee = V(x * 1.3f, .82f, end * 1.38f), foot = V(x * 1.55f, .02f, end * 1.62f);
                        Bar(crab, "RM crab's leg", hip, knee, .19f, Crab);
                        Bar(crab, "RM crab's leg", knee, foot, .15f, Crab);
                    }
                for (int side = -1; side <= 1; side += 2)
                {
                    // A claw: a thick arm forward and a big pincer of two fingers, open toward whoever comes.
                    Vector3 shoulder = V(.5f, .5f, side * .6f), elbow = V(.72f, .62f, side * .85f), wrist = V(.92f, .62f, side * .62f);
                    Bar(crab, "RM crab's arm", shoulder, elbow, .24f, Crab);
                    Bar(crab, "RM crab's arm", elbow, wrist, .24f, Crab);
                    Egg(crab, "RM crab's claw", V(1f, .64f, side * .6f), V(.62f, .5f, .42f), Crab);
                    Picture(crab, "RM crab's pincer", V(1.24f, .8f, side * .6f), V(.42f, .13f, .2f), Crab, Quaternion.Euler(0f, 0f, 20f));
                    Picture(crab, "RM crab's pincer", V(1.24f, .5f, side * .6f), V(.42f, .13f, .2f), Crab, Quaternion.Euler(0f, 0f, -16f));
                    Bar(crab, "RM crab's eye stalk", V(.5f, .82f, side * .22f), V(.58f, 1.12f, side * .26f), .07f, Crab);
                    YardKit.Ball(crab, "RM crab's eye", V(.59f, 1.16f, side * .26f), .17f, Stripe, YardKit.Solid.None);
                }
                crab.gameObject.AddComponent<BeachCrab>().Configure(k);
            }
            // The crabs' dens at the beach's two ends (not held, 2.5 m over the beach): rocks behind the file and over it, open
            // to the front (rm_crab_den.py, 12-27, the user: "게랑 돌이 튀어나오는 것"; before, heaps the crabs walked through, the
            // inner one hanging in the air). Solid to 1 m before the file: a crab always stands in the front of each.
            void Rocks(float r0, float r1, float x0, float x1) =>
                YardKit.Box(b.parent, "RM beach's rock pile", T.P(T.CrabB, (r0 + r1) * .5f, T.L2 + 1.25f) + turn * V((x0 + x1) * .5f, 0f, 0f), V(x1 - x0, 2.5f, r1 - r0), Rock, YardKit.Solid.NoClimb, turn);
            Rocks(T.TierR0, T.RockIn, -2.2f, 1.03f);
            Rocks(T.RockOut, T.TierR1 + .05f, -2.2f, 1.03f);
            // The inner end of the file (r 32.3 with its legs) is past the tier's edge: a round tower in the waterfall's pool
            // carries it. Nobody stands up there: the den's rocks go on over the whole of it.
            const float mid = -.27f, half = 1.9f, round = 33.9f;
            float high = T.L2 - NorthPoolFloor;
            Vector3 On(float r) => T.P(T.CrabB, r, NorthPoolFloor + high * .5f) + turn * V(mid, 0f, 0f);
            YardKit.Box(b.parent, "RM crab tower", On((round + T.TierR0) * .5f), V(half * 2f, high, T.TierR0 - round), Look.NoClimb, YardKit.Solid.NoClimb, turn);
            YardKit.Cylinder(b.parent, "RM crab tower", On(round), Vector3.up, half * 2f, high, Look.NoClimb, YardKit.Solid.NoClimb);
            Rocks(round - half, T.TierR0, mid - half, mid + half);
            // Their footprints in the sand where the file walks (the tell).
            for (int s = 0; s < 8; s++)
                Picture(at, "RM crab footprints", T.P(T.CrabB + (s % 2 == 0 ? -.4f : .4f), T.RockIn + .5f + s * 1.5f, T.L2 + .012f), V(.25f, .02f, .25f), Rock);
        }

        // ------------------------------------------------------------------ ⑤ the C bridge over the pond

        // Half a circle of planks (BridgeW wide, level with the tiers) from the beach's edge in toward the cage's middle and
        // back out to the orangutans' plate; its two ends lie along the shores, stepped onto from the side. No rails: a
        // crocodile's snap throws whoever it catches into the C's bowl.
        static void Bridge(CourseBuilder b)
        {
            var at = b.Group("RM ⑤ the bridge");
            const int n = 16;
            for (int s = 0; s < n; s++)
            {
                float p0 = T.BridgeLen * s / n, p1 = T.BridgeLen * (s + 1) / n;
                Vector3 a = T.BridgeAt(p0), c = T.BridgeAt(p1), d = (c - a).normalized;
                var plank = YardKit.Slab(b.parent, "RM C bridge's deck", a - d * .2f, c + d * .2f, T.BridgeW, T.BridgeDeck, Wood, YardKit.Solid.NoClimb);
                plank.AddComponent<CourseFloor>();
            }
            for (int s = 0; s <= n; s += 2)
            {
                float phi = T.BridgeLen * s / n;
                Vector3 m = T.BridgeAt(phi), side = T.BridgeSide(phi);
                for (int e = -1; e <= 1; e += 2)
                    Picture(at, "RM C bridge's post", m + side * (e * (T.BridgeW * .5f - .1f)) + Vector3.up * .3f, V(.16f, .6f, .16f), Wood);
                if (s % 4 == 0 && s > 0 && s < n)
                {
                    float y0 = T.PoolFloor, y1 = T.L2 - T.BridgeDeck;
                    YardKit.Cylinder(at, "RM C bridge's pillar", new Vector3(m.x, (y0 + y1) * .5f, m.z), Vector3.up, .6f, y1 - y0, Rock, YardKit.Solid.None);
                }
            }
        }

        // ------------------------------------------------------------------ ⑤ crocodiles in the pond beside the bridge

        static void Crocodiles(CourseBuilder b)
        {
            var at = b.Group("RM ⑤ crocodiles beside the bridge");
            for (int k = 0; k < T.Crocs; k++)
            {
                Vector3 reference = T.Croc(k, 0.0, out _);
                var croc = Root(at, "RM crocodile " + k, reference);
                // Its local +z is the way it faces; swimming, its back and eyes over the water. No collider (never on the path).
                Egg(croc, "RM crocodile's body", V(0f, .32f, -.1f), V(1.05f, .48f, 2.2f), Croc);
                Egg(croc, "RM crocodile's belly", V(0f, .18f, -.1f), V(.9f, .2f, 1.9f), CrocBelly);
                Bar(croc, "RM crocodile's tail", V(0f, .3f, -1.1f), V(0f, .22f, -2f), .42f, Croc);
                Bar(croc, "RM crocodile's tail", V(0f, .22f, -1.95f), V(0f, .12f, -2.7f), .22f, Croc);
                for (int s = 0; s < 6; s++)
                    Picture(croc, "RM crocodile's scute", V(0f, .58f - s * .05f, .7f - s * .55f), V(.4f - s * .04f, .1f, .3f), Stripe);
                for (int side = -1; side <= 1; side += 2)
                    for (int end = -1; end <= 1; end += 2)
                        Picture(croc, "RM crocodile's leg", V(side * .62f, .12f, end * .65f - .1f), V(.5f, .22f, .25f), Croc, Quaternion.Euler(0f, side * end * 25f, 0f));
                // The head turns to whoever it aims at; the upper jaw opens.
                var head = Root(croc, "RM crocodile's head", V(0f, .3f, 1f));
                Picture(head, "RM crocodile's lower jaw", V(0f, -.06f, .55f), V(.55f, .14f, 1.1f), CrocBelly);
                var jaw = Root(head, "RM crocodile's upper jaw", V(0f, .02f, 0f));
                Picture(jaw, "RM crocodile's upper jaw", V(0f, .07f, .55f), V(.6f, .18f, 1.15f), Croc);
                for (int side = -1; side <= 1; side += 2)
                {
                    YardKit.Ball(jaw, "RM crocodile's eye", V(side * .17f, .22f, .2f), .16f, Hay, YardKit.Solid.None);
                    for (int t = 0; t < 3; t++)
                        Picture(jaw, "RM crocodile's tooth", V(side * .26f, -.04f, .5f + t * .25f), V(.05f, .1f, .05f), Tusk);
                }
                // Its ring on the deck (in the frame): ripples while it aims, red once it stops.
                var ring = Root(at, "RM crocodile " + k + "'s ring", reference);
                // as wide as the jaws take someone (T.CrocGripR, 12-22 third pass: the ring is the bite)
                var ripple = Disc(ring, "RM ring's ripple", Vector3.zero, 2f * T.CrocGripR, Ripple);
                var danger = Disc(ring, "RM ring's danger", Vector3.zero, 2f * T.CrocGripR, Danger);
                ring.gameObject.SetActive(false);
                var mover = croc.gameObject.AddComponent<BridgeCrocodile>();
                mover.Configure(k, reference, head, jaw, ring, ripple, danger);
                mover.PosePicture(0.0);
            }
        }

        // ------------------------------------------------------------------ ⑥ the orangutans and their hands

        static void Orangutans(CourseBuilder b)
        {
            var at = b.Group("RM ⑥ orangutans on the chess table");
            var hands = new List<OrangutanHand>();
            var apes = new List<OrangutanBody>();
            for (int o = 0; o < T.Orangs; o++)
            {
                // Its home at its step's outer end, facing the cage's middle (its local +z): what it does (OrangutanBody), and
                // its rigged model.
                var ape = Root(at, "RM orangutan " + o, T.P(T.LaneB[o], T.HomeR, T.StepY[o]));
                ape.localRotation = T.OrangTurn(o);
                var body = ape.gameObject.AddComponent<OrangutanBody>();
                // Its trunk, which walks: a hidden box (not held) that pushes whoever is in its way, under rounded pictures -
                // folded legs, a big belly, broad shoulders, a head with cheek pads.
                var trunk = Root(at, "RM orangutan " + o + "'s trunk", ape.localPosition);
                trunk.localRotation = ape.localRotation;
                // (12-26: the follow camera looks through it, as through its hands' walls and floor below; an orangutan that then
                // stands between the camera and its pawn is drawn see-through, OrangutanSeeThrough)
                Hidden(trunk, "RM orangutan's body", V(0f, 1.6f, -.1f), V(1.9f, 3f, 1.8f)).AddComponent<ChessFight.Game.CameraSeeThrough>();
                for (int side = -1; side <= 1; side += 2)
                {
                    Egg(trunk, "RM orangutan's leg", V(side * .75f, .35f, .35f), V(.95f, .7f, 1.5f), Orang, Quaternion.Euler(0f, -side * 25f, 0f));
                    YardKit.Ball(trunk, "RM orangutan's shoulder", V(side * 1.15f, 3.3f, .3f), .85f, Orang, YardKit.Solid.None);
                    YardKit.Ball(trunk, "RM orangutan's eye", V(side * .17f, 4.05f, .78f), .12f, Stripe, YardKit.Solid.None);
                }
                Egg(trunk, "RM orangutan's body", V(0f, 1.5f, -.2f), V(2.6f, 2.9f, 2.1f), Orang);
                Egg(trunk, "RM orangutan's shoulders", V(0f, 2.8f, -.15f), V(3f, 1.4f, 1.7f), Orang);
                for (int side = -1; side <= 1; side += 2)
                    Egg(trunk, "RM orangutan's long hair", V(side * 1.15f, 2.1f, -.25f), V(.7f, 2f, 1.4f), Orang, Quaternion.Euler(0f, 0f, side * 10f));
                Egg(trunk, "RM orangutan's throat sac", V(0f, 3.2f, .55f), V(1.05f, .75f, .6f), Orang);
                Egg(trunk, "RM orangutan's head", V(0f, 3.95f, .2f), V(1.15f, 1.15f, 1.05f), Orang);
                Egg(trunk, "RM orangutan's cheek pads", V(0f, 3.9f, .58f), V(1.8f, 1.1f, .3f), OrangSkin);
                Egg(trunk, "RM orangutan's face", V(0f, 3.9f, .72f), V(.75f, .8f, .14f), Hay);
                Picture(trunk, "RM orangutan's hair", V(0f, 4.5f, .05f), V(.6f, .2f, .5f), Orang);

                // Its two squares on the step before it (0 the farther) and the hand in under whoever stands in one: a floor that
                // is there, with low walls round it, only while it carries.
                var pair = new OrangutanHand[2];
                float half = T.Palm * .5f;
                for (int h = 0; h < 2; h++)
                {
                    var square = Root(at, "RM orangutan " + o + "'s square " + h, T.PalmHome(o, h));
                    square.localRotation = T.OrangTurn(o);
                    Picture(square, "RM square's mat", V(0f, .01f, 0f), V(T.Palm, .02f, T.Palm), Look.Mover);
                    var hand = Root(at, "RM orangutan " + o + "'s hand " + h, T.PalmHome(o, h));
                    hand.localRotation = T.OrangTurn(o);
                    var floor = YardKit.Span(hand, "RM palm's floor", V(-half, -.2f, -half), V(half, 0f, half), Look.Mover, YardKit.Solid.NoClimb);
                    floor.AddComponent<CourseFloor>();
                    floor.AddComponent<ChessFight.Game.CameraSeeThrough>();
                    var rims = new List<Collider>();
                    var grey = new List<Renderer> { floor.GetComponent<Renderer>() };
                    for (int side = 0; side < 4; side++)   // right, left, ahead, behind (OrangutanHand closes them in)
                    {
                        float sign = side % 2 == 0 ? 1f : -1f;
                        Vector3 c = side < 2 ? V(sign * (half + .06f), 0f, 0f) : V(0f, 0f, sign * (half + .06f));
                        Vector3 s = side < 2 ? V(.12f, 0f, T.Palm + .24f) : V(T.Palm + .24f, 0f, .12f);
                        Picture(square, "RM square's edge", c + V(0f, .02f, 0f), s + V(0f, .04f, 0f), Orang);
                        var finger = YardKit.Box(hand, "RM hand's finger", c + V(0f, T.HandRim * .5f, 0f), s + V(0f, T.HandRim, 0f), Orang, YardKit.Solid.NoClimb);
                        // 12-26 (the user: "오랑우탄을 타면 카메라가 in 되는 현상도 고쳐줘"): the follow camera looks through them. Not
                        // drawn, chest high and right round the rider, they stopped it at once in four views of five.
                        finger.AddComponent<ChessFight.Game.CameraSeeThrough>();
                        rims.Add(finger.GetComponent<Collider>());
                        grey.Add(finger.GetComponent<Renderer>());
                    }
                    pair[h] = hand.gameObject.AddComponent<OrangutanHand>();
                    pair[h].Configure(o, h, floor.GetComponent<Collider>(), rims.ToArray(), grey.ToArray(), square);
                    hands.Add(pair[h]);
                }
                body.Configure(o, pair[0], pair[1]);
                apes.Add(body);
                // Its arm (pictures, in the frame): upper arm and forearm from the shoulder to the hand that is out, round (a
                // unit cylinder along the bar's z, stretched from joint to joint).
                var mover = trunk.gameObject.AddComponent<OrangutanTrunk>();
                mover.Configure(body, Limb(at, "RM orangutan " + o + "'s upper arm"), Limb(at, "RM orangutan " + o + "'s forearm"));
                mover.PosePicture(0.0);
            }
            at.gameObject.AddComponent<OrangutanHands>().Configure(hands.ToArray(), apes.ToArray());
            at.gameObject.AddComponent<MenagerieNet>();   // (12-26) online: what the host's animals do
        }
    }
}
