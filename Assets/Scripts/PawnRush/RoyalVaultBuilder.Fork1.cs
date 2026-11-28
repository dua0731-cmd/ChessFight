using ChessFight.Gameplay;
using UnityEngine;
using R = ChessFight.Network.RoyalVaultRules;
using Solid = ChessFight.PawnRush.YardKit.Solid;

namespace ChessFight.PawnRush
{
    // Beat 0 and fork 1 of the royal vault (spec v3 2.1-2.4, spec v5 3.1-3.3): the forecourt (y Ground), then the risky way up
    // - two lanes of coin stacks, one TowerStep higher a row, the overlapping rest pair as row TowerRest (CP1), the rows after
    // it on pistons and the gold key swinging across the lanes between rows KeyRow and KeyRow + 1 - or the safe one: the low
    // path along the hall's west wall, its first stretch a backward belt under the three lifting gold bars, then the two
    // vault doors and stair 1. Both arrive on J1 (y Gallery, CP2), where fork 2 splits: north into the dial walkway, east onto
    // the bridge. The stacks' rims and hop lamps, the key's lane lamps, the take-off and landing lips and lamps, the bars'
    // gold lines and post lamps, the doors' floor strips and the belt's slats are the Cues partial's.
    public static partial class RoyalVaultBuilder
    {
        static void Fork1(CourseBuilder b, Transform section)
        {
            Forecourt(b);
            Coins(b);
            Key(b, section);
            LowPath(b, section);
            JunctionOne(b);
        }

        // The forecourt's coin take-off openings, |x -+ TowerLaneX| <= TowerTakeoffHalf, and J1's landings, <= J1LandingHalf.
        static float TakeoffInner => F(R.TowerLaneX - R.TowerTakeoffHalf);
        static float TakeoffOuter => F(R.TowerLaneX + R.TowerTakeoffHalf);
        static float LandingInner => F(R.TowerLaneX - R.J1LandingHalf);
        static float LandingOuter => F(R.TowerLaneX + R.J1LandingHalf);

        // ------------------------------------------------------------------ beat forecourt (CP0)

        // Its west edge is the hall wall, its east edge railed, its north edge open for the low path (x ForecourtX0..LowPathX1)
        // and the two coin take-offs, railed between them; the rails stand just outside the edges, over the pit. The king
        // carpet and the balustrade's posts and lanterns are pictures.
        static void Forecourt(CourseBuilder b)
        {
            float x0 = F(R.ForecourtX0), x1 = F(R.ForecourtX1), z0 = F(R.ForecourtZ0), z1 = F(R.ForecourtZ1), y = F(R.Ground);
            float entry = F(R.EntryHalf), rail = F(R.RailThick), inner = TakeoffInner, outer = TakeoffOuter, low = F(R.LowPathX1);
            FloorNC(b, "RV entrance sill", -entry, entry, y - SlabDeep, y, 0f, z0);
            Slab(b, Names.Forecourt, x0, x1, z0, z1, y);
            Rail(b, "RV rail forecourt E", x1, x1 + rail, z0, z1 + rail, y);
            Rail(b, "RV rail forecourt N-W", low, -outer, z1, z1 + rail, y);
            Rail(b, "RV rail forecourt N-mid", -inner, inner, z1, z1 + rail, y);
            Rail(b, "RV rail forecourt N-E", outer, x1 + rail, z1, z1 + rail, y);
            float half = F(R.CarpetHalf);
            Carpet(b, "RV forecourt carpet", -half, half, F(R.CarpetZ0), F(R.CarpetZ1), y);
            float east = x1 + rail * .5f, north = z1 + rail * .5f;
            Balusters(b, "RV forecourt baluster E", V(east, y, z0 + 1.5f), V(east, y, z1 - 1f));
            Balusters(b, "RV forecourt baluster N-W", V(low + 1f, y, north), V(-outer - .5f, y, north));
            Balusters(b, "RV forecourt baluster N-E", V(outer + .5f, y, north), V(x1 - 1f, y, north));
        }

        // Posts on a rail's top about every BalusterEvery metres from `from` to `to` (on the floor, in the rail's line), a
        // lantern on every second one: pictures.
        const float BalusterEvery = 3f;

        static void Balusters(CourseBuilder b, string name, Vector3 from, Vector3 to)
        {
            float top = F(R.RailTall);
            int count = Mathf.Max(2, Mathf.RoundToInt(Vector3.Distance(from, to) / BalusterEvery) + 1);
            for (int i = 0; i < count; i++)
            {
                var at = Vector3.Lerp(from, to, i / (float)(count - 1)) + V(0f, top, 0f);
                Picture(b, name, at + V(-.2f, 0f, -.2f), at + V(.2f, .3f, .2f));
                if (i % 2 != 0) continue;
                Picture(b, name + " lantern", at + V(-.12f, .3f, -.12f), at + V(.12f, .62f, .12f));
                YardKit.Cone(b.parent, name + " lantern", at + V(0f, .62f, 0f), .34f, .22f, RoyalVaultLook.Greybox);
            }
        }

        // ------------------------------------------------------------------ beat coins, risky (V01)

        // Two lanes (x -+TowerLaneX), rows 1..TowerCount, row TowerRest the overlapping rest pair (CP1). The fixed rows are
        // static ridged stacks: each stands up from TowerBottom (the kill volume's top: nothing solid below it), NoClimb with a
        // walkable top; its ridges (the coins' edges, the art's stacked coins) are pictures every CoinRidge metres down to
        // CoinRidgeDown under the forecourt, and a picture column carries it on down into the deep vault. No rails: a fall
        // goes to the kill volume (rows 1..3 respawn at CP0, the rest and the rows after it at CP1).
        // R927 (v5 3.1, the v4 "hydraulic coin rows"): the rows that RoyalVaultRules.TowerMoves ride pistons (Piston).
        const float CoinRidge = .5f, CoinRidgeDown = 2f;

        static void Coins(CourseBuilder b)
        {
            float lane = F(R.TowerLaneX), bottom = F(R.TowerBottom), deep = F(R.DeepFloorY), column = Ceiling(R.Ground), last = F(R.Ground) - CoinRidgeDown;
            for (int k = 1; k <= R.TowerCount; k++)
            {
                float d = F(R.TowerDiameter(k)), top = F(R.TowerTop(k)), z = F(R.TowerZ(k));
                for (int s = -1; s <= 1; s += 2)
                {
                    float x = s * lane;
                    if (R.TowerMoves(k))
                    {
                        Piston(b, k, s, V(x, top, z), d);
                        continue;
                    }
                    string name = Names.Coin(k, s);
                    b.Cylinder(name, V(x, bottom, z), d, top - bottom, RoyalVaultLook.Greybox, true, true).AddComponent<CourseFloor>();
                    for (float ridge = top - CoinRidge * .5f; ridge > last; ridge -= CoinRidge)
                        b.Cylinder(name + " ridge", V(x, ridge - .03f, z), d + .06f, .06f, RoyalVaultLook.Greybox, false);
                    b.Cylinder(name + " column", V(x, deep, z), d * .6f, column - deep, RoyalVaultLook.Greybox, false);
                }
            }
        }

        // A piston row's stack on one lane: a VaultMover root (CoinPiston) placed at the row's rest top and moved TowerPistonAmp
        // up or down by TowerTop of its row and lane (along -1..1), carrying the row's walkable top (Coin: a convex cylinder
        // TowerPistonCapTall tall under the root, CourseFloor, NoClimb), its ridges and the piston's rod (pictures). The rod
        // slides in a static sleeve picture standing up from the deep vault to just under the top's lowest pass, so the
        // piston reads whole at every pose. Nothing solid stands under a moving top: whoever misses the hop falls past it to
        // the kill volume, as off a fixed row. Its top climbs at 0.55 m/s at most; riders ride it (IMovingSurface).
        const float PistonRod = 1.2f, PistonClear = .05f;

        static void Piston(CourseBuilder b, int k, int side, Vector3 rest, float d)
        {
            int kk = k, ss = side;   // copied: the lambda keeps its own
            float cap = F(R.TowerPistonCapTall), amp = F(R.TowerPistonAmp), deep = F(R.DeepFloorY);
            string name = Names.CoinPiston(kk, ss);
            var root = Root(b, name, rest);
            root.gameObject.AddComponent<VaultMover>().Configure(V(0f, amp, 0f), t => (R.TowerTop(kk, ss, t) - R.TowerTop(kk)) / R.TowerPistonAmp);
            YardKit.Cylinder(root, Names.Coin(kk, ss), V(0f, -cap * .5f, 0f), Vector3.up, d, cap, RoyalVaultLook.Greybox, Solid.NoClimb)
                .AddComponent<CourseFloor>();
            for (float ridge = -CoinRidge * .5f; ridge > -cap; ridge -= CoinRidge)
                YardKit.Cylinder(root, name + " ridge", V(0f, ridge, 0f), Vector3.up, d + .06f, .06f, RoyalVaultLook.Greybox, Solid.None);
            YardKit.Cylinder(root, name + " rod", V(0f, -cap - PistonRod * .5f, 0f), Vector3.up, d * .32f, PistonRod, RoyalVaultLook.Greybox, Solid.None);
            float sleeve = rest.y - cap - amp - PistonClear;
            b.Cylinder(name + " sleeve", V(rest.x, deep, rest.z), d * .55f, sleeve - deep, RoyalVaultLook.Greybox, false);
        }

        // ------------------------------------------------------------------ the gold key (V14, risky fork 1)

        // R927 (v5 3.2, the v4 "gold key"): a key hangs from a gantry beam over the coin field and swings across both lanes in
        // the gap between rows KeyRow and KeyRow + 1 - a VaultMover root at its pivot turning about z by KeyAngle (positive
        // swings the bit east), 6.6 m/s at the bottom. On it the bit (KeyBitWide x KeyBitTall x KeyBitDeep, its centre KeyShaft
        // under the pivot, NoClimb, seen through while it moves) is the key's one solid, and round it the key's one YardImpact
        // shell, KeyShellBeyond past every face: judged by the bit's own box at whatever part of a body it touches (a body
        // meets a 6.6 m/s bit with its head or arms as often as its hips), pushing along the swing (alongShare 1: east or west,
        // off the stack), KeyPush flat (its cap too) and KeyLift up, every hit a knockdown of KeyKnockdown, the floored pawn let
        // through the bit while it still overlaps it (KeyCooldown at most) - so a hit throws it off its stack into the pit
        // (CP1). The bow ring round the pivot, the hub, the shaft (6.7 m up where it crosses a lane even at the swing's ends,
        // out of every pawn's reach) and the teeth along the bit's bottom (inside the shell: whatever is drawn of the bit
        // hits) ride the root as pictures; the gantry is static pictures, its posts beyond the stacks' sides. The lane lamps
        // on row KeyRow are the Cues partial's.
        const float KeyTooth = .08f, KeyBow = .6f, KeyCooldown = 1f;

        static void Key(CourseBuilder b, Transform section)
        {
            float shaft = F(R.KeyShaft), wide = F(R.KeyBitWide), tall = F(R.KeyBitTall), deep = F(R.KeyBitDeep), beyond = F(R.KeyShellBeyond);
            var pivot = V(F(R.KeyPivotX), F(R.KeyPivotY), F(R.KeyPivotZ));
            var root = Root(b, Names.Key, pivot);
            root.gameObject.AddComponent<VaultMover>().Configure(Vector3.zero, null, Vector3.forward, t => R.KeyAngle(t));
            var bit = Part(root, Names.KeyBit, V(0f, -shaft, 0f), V(wide, tall, deep), Solid.NoClimb);
            SeeThrough(bit);   // VaultMover: on while moving
            for (int n = -1; n <= 1; n++)
                Part(root, "RV key tooth", V(n * wide * .3f, -shaft - (tall + KeyTooth) * .5f, 0f), V(wide * .18f, KeyTooth, deep * .8f), Solid.None);
            YardKit.Ring(root, "RV key bow", Vector3.zero, Vector3.forward, KeyBow, .22f, .24f, 20, RoyalVaultLook.Greybox, Solid.None);
            YardKit.Cylinder(root, "RV key hub", Vector3.zero, Vector3.forward, .4f, .6f, RoyalVaultLook.Greybox, Solid.None);
            float shaftTop = -KeyBow - .11f, shaftBottom = -shaft + tall * .5f;
            YardKit.Cylinder(root, "RV key shaft", V(0f, (shaftTop + shaftBottom) * .5f, 0f), Vector3.up, .34f, shaftTop - shaftBottom,
                             RoyalVaultLook.Greybox, Solid.None);

            var impact = YardKit.Shell(root, Names.Hit(Names.Key), V(0f, -shaft, 0f), V(wide + 2f * beyond, tall + 2f * beyond, deep + 2f * beyond), F(R.KeyPush));
            impact.body = YardImpact.Body.Box;
            impact.solid = bit.GetComponent<BoxCollider>();
            impact.judgePart = true;
            impact.alongShare = 1f;
            impact.speedScale = 0f;
            impact.maxPush = F(R.KeyPush);
            impact.lift = F(R.KeyLift);
            impact.knockdownSpeed = impact.minSpeed;   // every hit knocks down
            impact.knockdownSeconds = F(R.KeyKnockdown);
            impact.replaceSpeed = true;
            impact.cooldown = KeyCooldown;   // one hit a pass: the bit crosses a lane in about 0.55 s
            impact.ghostSeconds = KeyCooldown;
            impact.course = section;
            impact.forwardShare = .6f;

            // The gantry: a beam across the coin field over the pivot, a hanger down to the hub, a post at each end standing up
            // from the deep vault clear of the stacks and of the bit's widest swing.
            float beam = pivot.y + KeyBow + .3f, z = pivot.z, reach = F(R.TowerLaneX + R.TowerDiameter(R.KeyRow) / 2) + 2.5f, floor = F(R.DeepFloorY);
            Picture(b, "RV key gantry beam", V(-reach - .3f, beam, z - .3f), V(reach + .3f, beam + .5f, z + .3f));
            Picture(b, "RV key gantry hanger", V(-.15f, pivot.y, z - .15f), V(.15f, beam, z + .15f));
            foreach (float x in new[] { -reach, reach })
                Picture(b, "RV key gantry post", V(x - .3f, floor, z - .3f), V(x + .3f, beam + .5f, z + .3f));
        }

        // ------------------------------------------------------------------ beat lowpath, safe

        // The forecourt's west part carried on between the hall wall and a rail at LowPathX1, the three bars, the two doors and
        // stair 1 up to J1's wing (wall west, rail east). No checkpoint: nothing on it can be fallen from.
        // R927 (v5 3.3, the v4 "low-path conveyor"): its first stretch, z LowBeltZ0..LowBeltZ1 under the bars, is belt BeltLow -
        // a static NoClimb slab whose VaultBeltSurface hands riders BeltSpeed(BeltLow) along +z (back toward the forecourt) -
        // ending 1.5 m before door 1, the rest of the path a still floor. Whoever stops to read a bar is carried back. The
        // spec v3 curb picture on the rail is gone: its ridge cap (S-F2) is the rail's top now.
        static void LowPath(CourseBuilder b, Transform section)
        {
            float x0 = F(R.LowPathX0), x1 = F(R.LowPathX1), z0 = F(R.LowPathZ0), z1 = F(R.LowPathZ1), y = F(R.Ground), rail = F(R.RailThick);
            float belt = F(R.LowBeltZ1);
            Slab(b, Names.LowBelt, x0, x1, F(R.LowBeltZ0), belt, y).AddComponent<VaultBeltSurface>().Configure(R.BeltLow, Vector3.forward);
            Slab(b, Names.LowPath, x0, x1, belt, z1, y);
            Rail(b, "RV rail low path E", x1, x1 + rail, z0, z1, y);
            for (int k = 0; k < R.BarZ.Length; k++) Bar(b, section, k);
            for (int d = 0; d < R.BulkheadZ.Length; d++) Door(b, section, d);
            Stair(b, Names.Stair1, x0, x1, F(R.Stair1Z0), y, F(R.Stair1Z1), F(R.Gallery), false, true);
        }

        // V02' (D7): a gold bar, Ø BarDiameter and BarLength long across the low path between its bearing posts, lifted and
        // dropped by a VaultMover on BarCentre - built at the low pose, it travels to the high one as `along` goes 0..1, so
        // BarLift 0 leaves it static and low. The bar is a round NoClimb log (a convex mesh) with a collar picture at each end;
        // the posts are static pictures (one proud of the wall, one over the rail), the gold line and the lamps the Cues'.
        // The hit (YardImpact, the bar's own box judging which face comes at a body): live only while the bar moves - a still
        // bar is a hurdle or a lintel, not a blow - and then always a knockdown (knockdownSpeed = minSpeed) of BarKnockdown;
        // the push BarPush straight back along -z (a lane turned to -z, alongShare 1: never sideways into the wall or over the
        // rail) with no lift; once per body per BarCooldown; and the floored pawn let through the log for BarLetThrough (R927,
        // v5 C-F1: 2.0 s, past the bar's low hold), so a bar coming down onto it does not pin it.
        const float BarShellBeyond = .15f;

        static void Bar(CourseBuilder b, Transform section, int k)
        {
            int kk = k;   // copied: the lambda keeps its own
            float d = F(R.BarDiameter), length = F(R.BarLength), z = F(R.BarZ[kk]), y = F(R.Ground);
            var root = Root(b, Names.Bar(kk), V(F(R.LowPathX), y + F(R.BarLowCentre), z));
            root.gameObject.AddComponent<VaultMover>().Configure(V(0f, F(R.BarHighCentre - R.BarLowCentre), 0f),
                t => (R.BarCentre(kk, t) - R.BarLowCentre) / (R.BarHighCentre - R.BarLowCentre));
            var log = YardKit.Cylinder(root, Names.BarLog, Vector3.zero, Vector3.right, d, length, RoyalVaultLook.Greybox, Solid.NoClimb);
            SeeThrough(log);   // VaultMover: on while moving
            for (int s = -1; s <= 1; s += 2)
                YardKit.Cylinder(root, "RV bar collar", V(s * (length * .5f - .2f), 0f, 0f), Vector3.right, d + .12f, .25f, RoyalVaultLook.Greybox, Solid.None);

            var impact = YardKit.Shell(root, Names.Hit(Names.Bar(kk)), Vector3.zero, V(length, d + 2f * BarShellBeyond, d + 2f * BarShellBeyond), F(R.BarPush));
            var faces = impact.gameObject.AddComponent<BoxCollider>();   // the bar's box beside the shell: only judges, collides with nothing
            faces.isTrigger = true;
            faces.size = V(length, d, d);
            impact.body = YardImpact.Body.Box;
            impact.solid = faces;
            impact.alsoSolid = new Collider[] { log.GetComponent<Collider>() };
            impact.lane = Lane(impact, 180f);
            impact.alongShare = 1f;
            impact.speedScale = 0f;
            impact.maxPush = F(R.BarPush);
            impact.lift = 0f;
            impact.knockdownSpeed = impact.minSpeed;
            impact.knockdownSeconds = F(R.BarKnockdown);
            impact.cooldown = F(R.BarCooldown);
            impact.ghostSeconds = F(R.BarLetThrough);
            impact.replaceSpeed = true;
            impact.course = section;
            impact.forwardShare = .6f;

            float x0 = F(R.LowPathX0), x1 = F(R.LowPathX1), top = BarPostTop;
            Picture(b, Names.Bar(kk) + " post W", V(x0 - .2f, y, z - .2f), V(x0 + .05f, top, z + .2f));
            Picture(b, Names.Bar(kk) + " post E", V(x1 - .05f, y - SlabDeep, z - .2f), V(x1 + F(R.RailThick) + .05f, top, z + .2f));
        }

        // The bearing posts stand a little over the bar's high pose; their lamps sit on top.
        static float BarPostTop => F(R.Ground + R.BarHighCentre + R.BarDiameter) + .25f;

        // V03' (D8): a vault door across the low path - two leaves hinged on the door's line BulkheadZ, the west one at the hall
        // wall (LowPathX0), the east one at the rail (LowPathX1) - and its castling labels (R725: queenside west, kingside east).
        static void Door(CourseBuilder b, Transform section, int door)
        {
            for (int s = -1; s <= 1; s += 2) DoorLeaf(b, section, door, s);
            float z = F(R.BulkheadZ[door]), quarter = F(R.BulkheadHalfWidth / 2), x = F(R.LowPathX), y = F(R.Ground + R.BulkheadLeafTall) + .5f;
            RoyalVaultLook.Sign(b.parent, "O-O-O", V(x - quarter, y, z - .5f), .8f);
            RoyalVaultLook.Sign(b.parent, "O-O", V(x + quarter, y, z - .5f), .8f);
        }

        // A leaf BulkheadLeafLength x BulkheadLeafTall x BulkheadLeafThick, parked open along +z against the wall or rail and
        // swinging shut over its own half: a VaultMover turning about y by BulkheadLeafAngle (the west leaf +, toward +x; the
        // east one -, toward -x). Its thickness is centred on its hinge line, as RoyalVaultRules measures a leaf (its reach
        // across from the hinge line; shut, z BulkheadZ -+ half its thickness), so a parked leaf sits half in the wall or the
        // rail's line. The art's frame round each face and round boss are pictures riding it.
        // The hit only shoves (no knockdown) at BulkheadPush. Two movers turn alike, the leaf and its shove, each with one
        // shell on one face's side of the leaf (one shell per moving part, PITFALLS #95; a body is inside one side's only):
        //   the leaf's, on its leading face while it shuts (toward the open half): along the leaf's motion - out of the quarter
        //       it sweeps, away from the wall or rail, then back along -z;
        //   the shove's, on its leading face while it reopens (toward the wall or rail by the end): straight along +z (lane:
        //       the section), out of the parking zone past the leaf's free end, never into the wedge closing on the wall or
        //       rail, and not cut by the race's forward share (no `course`): clearing the zone is the point of this push.
        // Both judge by the leaf's own box (`solid`), so the face nearest a body decides, and only a face coming at it hits:
        // the shut shell is blind while the leaf reopens, the shove's while it shuts. The shove also lets whoever it pushes
        // through the leaf's box for the rest of the stroke (YardImpact.shoveThrough, R927): the first Play check (P7) had
        // probes near the wall squeezed between the reopening leaf and the wall for up to 0.28 s - no push along +z clears a
        // body from deep in that closing wedge in time, so the leaf passes through it instead of grinding it into the wall.
        const float LeafGap = .02f, DoorReach = .25f;

        static void DoorLeaf(CourseBuilder b, Transform section, int door, int side)
        {
            int dd = door, sd = side;   // copied: the lambda keeps its own
            System.Func<double, double> turn = t => -sd * R.BulkheadLeafAngle(dd, sd, t);
            var hinge = V(F(sd < 0 ? R.LowPathX0 : R.LowPathX1), F(R.Ground), F(R.BulkheadZ[dd]));
            float length = F(R.BulkheadLeafLength), tall = F(R.BulkheadLeafTall), thick = F(R.BulkheadLeafThick), lead = -sd;
            var mid = V(0f, LeafGap + tall * .5f, length * .5f);

            var root = Root(b, Names.DoorLeaf(dd, sd), hinge);
            root.gameObject.AddComponent<VaultMover>().Configure(Vector3.zero, null, Vector3.up, turn);
            var leaf = Part(root, Names.DoorLeafBox, mid, V(thick, tall, length), Solid.NoClimb);
            SeeThrough(leaf);   // VaultMover: on while moving
            LeafLook(root, mid, thick, tall, length);
            var shut = DoorShell(root, Names.Hit(Names.DoorLeaf(dd, sd)), mid, lead, thick, tall, length, leaf);
            shut.course = section;
            shut.forwardShare = .6f;

            var shove = Root(b, Names.DoorShove(dd, sd), hinge);
            shove.gameObject.AddComponent<VaultMover>().Configure(Vector3.zero, null, Vector3.up, turn);
            var clear = DoorShell(shove, Names.Hit(Names.DoorShove(dd, sd)), mid, -lead, thick, tall, length, leaf);
            clear.lane = section;
            clear.shoveThrough = true;
            clear.ghostSeconds = F(R.BulkheadLeg);   // the longest a body can still overlap the swinging leaf
        }

        // A leaf's shell on one face's side (`side` along the leaf's local x): from its middle plane to DoorReach past that
        // face, its whole height and length.
        static YardImpact DoorShell(Transform root, string name, Vector3 mid, float side, float thick, float tall, float length, GameObject leaf)
        {
            float across = thick * .5f + DoorReach;
            var impact = YardKit.Shell(root, name, mid + V(side * across * .5f, 0f, 0f), V(across, tall + .2f, length), F(R.BulkheadPush));
            impact.body = YardImpact.Body.Box;
            impact.solid = leaf.GetComponent<BoxCollider>();
            impact.knockdownSpeed = 99f;   // a shove only
            impact.alongShare = 1f;
            impact.speedScale = 0f;
            impact.maxPush = F(R.BulkheadPush);
            impact.lift = .8f;   // R725's bulkhead
            impact.replaceSpeed = true;
            impact.cooldown = .6f;   // R725's bulkhead
            return impact;
        }

        // The art's vault-door leaf: a frame round each face, a round boss with its hub in the middle, the hinge's barrel.
        static void LeafLook(Transform root, Vector3 mid, float thick, float tall, float length)
        {
            for (int f = -1; f <= 1; f += 2)
            {
                float x = f * (thick * .5f + .02f);
                Part(root, "RV door leaf frame", mid + V(x, tall * .5f - .12f, 0f), V(.04f, .2f, length - .1f), Solid.None);
                Part(root, "RV door leaf frame", mid + V(x, -tall * .5f + .12f, 0f), V(.04f, .2f, length - .1f), Solid.None);
                Part(root, "RV door leaf frame", mid + V(x, 0f, -length * .5f + .12f), V(.04f, tall - .1f, .2f), Solid.None);
                Part(root, "RV door leaf frame", mid + V(x, 0f, length * .5f - .12f), V(.04f, tall - .1f, .2f), Solid.None);
                YardKit.Cylinder(root, "RV door leaf boss", mid + V(f * (thick * .5f + .04f), 0f, 0f), Vector3.right, 1.4f, .08f, RoyalVaultLook.Greybox, Solid.None);
                YardKit.Cylinder(root, "RV door leaf boss hub", mid + V(f * (thick * .5f + .08f), 0f, 0f), Vector3.right, .5f, .16f, RoyalVaultLook.Greybox, Solid.None);
            }
            YardKit.Cylinder(root, "RV door leaf hinge", V(0f, mid.y, 0f), Vector3.up, .3f, tall, RoyalVaultLook.Greybox, Solid.None);
        }

        // ------------------------------------------------------------------ beat j1 (CP2)

        // The main slab and the wing over stair 1's top. Openings: the coin landings on the main slab's south edge, the stair
        // on the wing's south edge, the walkway's mouth on the north edge (c4: x WalkX0..WalkX1, straight on from the coin
        // lanes), the bridge's mouth on the east edge (c4: z BridgeZ0..BridgeZ1 from the slab's south-east corner); rails just
        // outside every other edge, the hall wall the wing's west side. R927 (v5 B-G3): the main slab's west edge over stair
        // 1's top has a rail of its own, a full RailTall over J1 (the stair's east rail, a slope under it, stands 0.3 m under
        // J1's floor at its south edge and reaches J1 + 0.874 m, the jump's apex, only 3.6 m on). Where the bridge's mouth
        // starts at the slab's corner (c4) the east rail south of it has no length and is not built. The crown circle is a
        // picture; the mouths' gold edges and the landings' lamps are the Cues'.
        static void JunctionOne(CourseBuilder b)
        {
            float x0 = F(R.J1X0), x1 = F(R.J1X1), z0 = F(R.J1Z0), z1 = F(R.J1Z1), y = F(R.Gallery), rail = F(R.RailThick);
            float inner = LandingInner, outer = LandingOuter;
            Slab(b, Names.J1, x0, x1, z0, z1, y);
            Slab(b, Names.J1Wing, F(R.WingX0), F(R.WingX1), F(R.WingZ0), F(R.WingZ1), y);
            Rail(b, "RV rail J1 S-W", x0, -outer, z0 - rail, z0, y);
            Rail(b, "RV rail J1 S-mid", -inner, inner, z0 - rail, z0, y);
            Rail(b, "RV rail J1 S-E", outer, x1 + rail, z0 - rail, z0, y);
            Rail(b, "RV rail J1 W", x0, x0 + rail, z0 - rail, F(R.WingZ0), y);
            Rail(b, "RV rail J1 N-W", F(R.WingX0), F(R.WalkX0), z1, z1 + rail, y);
            Rail(b, "RV rail J1 N-E", F(R.WalkX1), x1 + rail, z1, z1 + rail, y);
            if (F(R.BridgeZ0) > z0) Rail(b, "RV rail J1 E-S", x1, x1 + rail, z0 - rail, F(R.BridgeZ0), y);
            Rail(b, "RV rail J1 E-N", x1, x1 + rail, F(R.BridgeZ1), z1 + rail, y);
            CrownCircle(b, "RV J1 crown circle", V(F(R.J1CircleX), y, F(R.J1CircleZ)), F(R.J1CircleDiameter));
        }
    }
}
