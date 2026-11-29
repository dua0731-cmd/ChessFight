using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;
using R = ChessFight.Network.RoyalVaultRules;
using Solid = ChessFight.PawnRush.YardKit.Solid;

namespace ChessFight.PawnRush
{
    // Beats forecourt, coins and j1 of the royal vault (spec v6 1-2): the forecourt across the hall (y Ground, CP0); the coin
    // field - two lanes of coin stacks, one TowerStep higher a row, the overlapping rest pair as row TowerRest (CP1), the rows
    // after it on pistons, and the three gem pendulums swinging across both lanes in the gaps after rows GemRow; then J1 (y
    // Gallery, CP2), the regroup slab the coin bridge leaves from. R928 (v6): one way - R927's low path (belt, bars, vault
    // doors, stair 1) and J1's wing are gone, the lanes stand wider apart on bigger stacks and the gold key became the gems.
    // These beats' cues (CoinCues, GemCues: the stacks' rims and hop lamps, the gems' lane lamps, the take-off and landing
    // lips and lamps) stand at the end of this file; the Cues partial calls them, last. R958: the guards on the coin field's
    // side walls, their ledges and their cues are the Guards partial's.
    public static partial class RoyalVaultBuilder
    {
        static void Coins(CourseBuilder b, Transform section)
        {
            Forecourt(b);
            CoinStacks(b);
            for (int i = 0; i < R.GemCount; i++) Gem(b, section, i);
            Guards(b);   // R958: the coin field's guards on its side walls (the Guards partial)
            JunctionOne(b);
        }

        // The forecourt's coin take-off openings, |x -+ TowerLaneX| <= TowerTakeoffHalf, and J1's landings, <= J1LandingHalf.
        static float TakeoffInner => F(R.TowerLaneX - R.TowerTakeoffHalf);
        static float TakeoffOuter => F(R.TowerLaneX + R.TowerTakeoffHalf);
        static float LandingInner => F(R.TowerLaneX - R.J1LandingHalf);
        static float LandingOuter => F(R.TowerLaneX + R.J1LandingHalf);

        // ------------------------------------------------------------------ beat forecourt (CP0)

        // R928 (v6 1): the floor across the hall's whole width - the hall's walls stand on its west, east and south edges, the
        // sill carries it out under the entry - its north edge railed just outside, over the pit, but for the two coin
        // take-offs. The king carpet and the balustrade's posts and lanterns are pictures.
        static void Forecourt(CourseBuilder b)
        {
            float x0 = F(R.ForecourtX0), x1 = F(R.ForecourtX1), z0 = F(R.ForecourtZ0), z1 = F(R.ForecourtZ1), y = F(R.Ground);
            float entry = F(R.EntryHalf), rail = F(R.RailThick), inner = TakeoffInner, outer = TakeoffOuter;
            FloorNC(b, "RV entrance sill", -entry, entry, y - SlabDeep, y, 0f, z0);
            Slab(b, Names.Forecourt, x0, x1, z0, z1, y);
            Rail(b, "RV rail forecourt N-W", x0, -outer, z1, z1 + rail, y);
            Rail(b, "RV rail forecourt N-mid", -inner, inner, z1, z1 + rail, y);
            Rail(b, "RV rail forecourt N-E", outer, x1, z1, z1 + rail, y);
            float half = F(R.CarpetHalf);
            Carpet(b, "RV forecourt carpet", -half, half, F(R.CarpetZ0), F(R.CarpetZ1), y);
            float north = z1 + rail * .5f;
            Balusters(b, "RV forecourt baluster N-W", V(x0 + 1f, y, north), V(-outer - .5f, y, north));
            Balusters(b, "RV forecourt baluster N-mid", V(-inner + .5f, y, north), V(inner - .5f, y, north));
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

        // ------------------------------------------------------------------ beat coins: the stacks (V01)

        // Two lanes (x -+TowerLaneX), rows 1..TowerCount, row TowerRest the overlapping rest pair (CP1). The fixed rows are
        // static ridged stacks: each stands up from TowerBottom (the kill volume's top: nothing solid below it), NoClimb with a
        // walkable top; its ridges (the coins' edges, the art's stacked coins) are pictures every CoinRidge metres down to
        // CoinRidgeDown under the forecourt, and a picture column carries it on down into the deep vault. No rails: a fall
        // goes to the kill volume (rows 1..3 respawn at CP0, the rest and the rows after it at CP1).
        // R927 (v5 3.1, the v4 "hydraulic coin rows"): the rows that RoyalVaultRules.TowerMoves ride pistons (Piston).
        // R928 (v6 2): the lanes and every diameter are the Rules' new ones (x1.5: the rest pair two 7.5 m stacks); nothing
        // else of the stacks changed.
        const float CoinRidge = .5f, CoinRidgeDown = 2f;

        static void CoinStacks(CourseBuilder b)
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
        // TowerPistonCapTall tall under the root, CourseFloor, NoClimb; R928: its collider the picture's round, TrueRound), its
        // ridges and the piston's rod (pictures). The rod slides in a static sleeve picture standing up from the deep vault to
        // just under the top's lowest pass, so the piston reads whole at every pose. Nothing solid stands under a moving top:
        // whoever misses the hop falls past it to the kill volume, as off a fixed row. Its top climbs at 0.55 m/s at most;
        // riders ride it (IMovingSurface).
        const float PistonRod = 1.2f, PistonClear = .05f;

        static void Piston(CourseBuilder b, int k, int side, Vector3 rest, float d)
        {
            int kk = k, ss = side;   // copied: the lambda keeps its own
            float cap = F(R.TowerPistonCapTall), amp = F(R.TowerPistonAmp), deep = F(R.DeepFloorY);
            string name = Names.CoinPiston(kk, ss);
            var root = Root(b, name, rest);
            root.gameObject.AddComponent<VaultMover>().Configure(V(0f, amp, 0f), t => (R.TowerTop(kk, ss, t) - R.TowerTop(kk)) / R.TowerPistonAmp);
            TrueRound(YardKit.Cylinder(root, Names.Coin(kk, ss), V(0f, -cap * .5f, 0f), Vector3.up, d, cap, RoyalVaultLook.Greybox, Solid.NoClimb))
                .AddComponent<CourseFloor>();
            for (float ridge = -CoinRidge * .5f; ridge > -cap; ridge -= CoinRidge)
                YardKit.Cylinder(root, name + " ridge", V(0f, ridge, 0f), Vector3.up, d + .06f, .06f, RoyalVaultLook.Greybox, Solid.None);
            YardKit.Cylinder(root, name + " rod", V(0f, -cap - PistonRod * .5f, 0f), Vector3.up, d * .32f, PistonRod, RoyalVaultLook.Greybox, Solid.None);
            float sleeve = rest.y - cap - amp - PistonClear;
            b.Cylinder(name + " sleeve", V(rest.x, deep, rest.z), d * .55f, sleeve - deep, RoyalVaultLook.Greybox, false);
        }

        // ------------------------------------------------------------------ beat coins: the gem pendulums (V14')

        // R928 (v6 2; R927's gold key, three times): gem i hangs over the coin field's middle line and swings across both
        // lanes in the gap after row GemRow[i] - a VaultMover root (Names.Gem) at its pivot (GemPivotX, GemPivotY, GemPivotZ)
        // turning about z by GemAngle (positive swings the stone east), 8.8 to 10.3 m/s at the bottom. On it the stone
        // (Names.GemStone, its middle GemShaft under the pivot) is the gem's one solid: a convex NoClimb mesh inside the
        // Rules' box GemWide x GemTall x GemDeep and touching all six of its faces, seen through while it moves, its cut
        // chosen by GemName so the three read apart by silhouette alone on a one-grey map -
        //   ruby      a brilliant cut: a flat table over a crown widening to the girdle, then a pavilion down to a point;
        //   emerald   an emerald cut: a slab with its four corners cut off, stepped in to a table on each face;
        //   diamond   an octahedron: a point up, a point down, the widest in the middle.
        // The stone's picture and its collider are one mesh (GemMesh), so what is drawn is what is solid.
        // The hit, the key's (GemPush flat, its cap too, GemLift up, every hit a knockdown of GemKnockdown, along the swing -
        // alongShare 1: east or west, off the stack into the pit, CP0 or CP1 - the floored pawn let through the stone while it
        // still overlaps it, GemCooldown at most), from the gem's one YardImpact shell (Names.Hit of the root): the same
        // mesh as a trigger, grown about the stone's middle so that it stands GemShellBeyond past the Rules' box on every
        // side (a little less off the slanted facets) - a body is hit where the stone is, not where its box's empty corners
        // are. YardImpact judges a box, so the shell is given the stone's middle plane to judge by ("... (hit) side": a
        // thin trigger plate across the swing, taller and deeper than the shell, on an object of its own so it widens no
        // trigger): the face nearest whatever part of a body touches the shell (judgePart) is then the side of the stone that
        // part is on, and only the side coming at it hits - the stone's own facets slope too much for the box rule (a body
        // met by the pavilion's flank is nearer the box's underside), and a hit judged from the shell's middle (a ball)
        // would miss the same flank. The plate is also the `solid` YardImpact lets a floored pawn through with (alsoSolid:
        // the stone).
        // Pictures riding the root (no colliders): the eye round the pivot and its hub, the rigid shaft with its chain links
        // (straight over the stone: wherever it passes within a jumping pawn's reach of a lane's line the stone is still at
        // that lane, and at the swing's ends it crosses the line 4 m over the tops), the hook and the setting's cap on the
        // stone's top (inside the shell's reach). The gantry is static pictures: a beam from wall to wall over the pivot (no
        // post stands in the pit where a struck pawn flies), a corbel under each end and the hanger down to the hub. The lane
        // lamps on row GemRow[i] are GemCues'.
        const float GemCooldown = 1f, GemSideThick = .02f, GemSideOver = .5f;

        static void Gem(CourseBuilder b, Transform section, int i)
        {
            int gem = i;   // copied: the lambda keeps its own
            float shaft = F(R.GemShaft), wide = F(R.GemWide[gem]), tall = F(R.GemTall[gem]), deep = F(R.GemDeep), beyond = F(R.GemShellBeyond);
            var pivot = V(F(R.GemPivotX), F(R.GemPivotY(gem)), F(R.GemPivotZ(gem)));
            string name = Names.Gem(gem);
            var root = Root(b, name, pivot);
            root.gameObject.AddComponent<VaultMover>().Configure(Vector3.zero, null, Vector3.forward, t => R.GemAngle(gem, t));
            var mesh = GemMesh(gem);
            var middle = V(0f, -shaft, 0f);

            var stone = new GameObject(Names.GemStone);
            stone.transform.SetParent(root, false);
            stone.transform.localPosition = middle;
            stone.AddComponent<MeshFilter>().sharedMesh = mesh;
            stone.AddComponent<MeshRenderer>().sharedMaterial = RoyalVaultLook.Greybox;
            var solid = stone.AddComponent<MeshCollider>();
            solid.sharedMesh = mesh;
            solid.convex = true;
            stone.AddComponent<NoClimbSurface>();
            SeeThrough(stone);   // VaultMover: on while moving
            GemLook(root, shaft, tall);

            var shell = new GameObject(Names.Hit(name));
            shell.transform.SetParent(root, false);
            shell.transform.localPosition = middle;
            shell.transform.localScale = V((wide + 2f * beyond) / wide, (tall + 2f * beyond) / tall, (deep + 2f * beyond) / deep);
            var reach = shell.AddComponent<MeshCollider>();
            reach.sharedMesh = mesh;
            reach.convex = true;
            reach.isTrigger = true;
            var plate = new GameObject(Names.Hit(name) + " side").AddComponent<BoxCollider>();
            plate.transform.SetParent(root, false);
            plate.transform.localPosition = middle;
            plate.isTrigger = true;
            plate.size = V(GemSideThick, tall + 2f * (beyond + GemSideOver), deep + 2f * (beyond + GemSideOver));

            var impact = shell.AddComponent<YardImpact>();
            impact.knockbackForce = F(R.GemPush);
            impact.body = YardImpact.Body.Box;
            impact.solid = plate;
            impact.alsoSolid = new Collider[] { solid };
            impact.judgePart = true;
            impact.alongShare = 1f;
            impact.speedScale = 0f;
            impact.maxPush = F(R.GemPush);
            impact.lift = F(R.GemLift);
            impact.knockdownSpeed = impact.minSpeed;   // every hit knocks down
            impact.knockdownSeconds = F(R.GemKnockdown);
            impact.replaceSpeed = true;
            impact.cooldown = GemCooldown;   // one hit a pass: a stone crosses a lane in 0.4 to 0.5 s
            impact.ghostSeconds = GemCooldown;
            impact.course = section;
            impact.forwardShare = .6f;

            float beam = pivot.y + GemEye + .35f, z = pivot.z, x0 = F(R.HallX0), x1 = F(R.HallX1);
            Picture(b, name + " gantry beam", V(x0, beam, z - .3f), V(x1, beam + .5f, z + .3f));
            Picture(b, name + " gantry corbel", V(x0, beam - .9f, z - .3f), V(x0 + .7f, beam, z + .3f));
            Picture(b, name + " gantry corbel", V(x1 - .7f, beam - .9f, z - .3f), V(x1, beam, z + .3f));
            Picture(b, name + " gantry hanger", V(pivot.x - .12f, pivot.y, z - .12f), V(pivot.x + .12f, beam, z + .12f));
        }

        // What rides a gem's root besides its stone, in the root's frame (the pivot at 0, the stone's middle `shaft` under it):
        // the eye and its hub on the pivot, the setting's cap on the stone's top, the hook over it, the shaft between and a
        // chain link about every GemLinkEvery along it, turned a quarter each time. Pictures.
        const float GemEye = .45f, GemRod = .14f, GemLinkEvery = .5f, GemHook = .16f;

        static void GemLook(Transform root, float shaft, float tall)
        {
            var grey = RoyalVaultLook.Greybox;
            YardKit.Ring(root, "RV gem eye", Vector3.zero, Vector3.forward, GemEye, .18f, .2f, 16, grey, Solid.None);
            YardKit.Cylinder(root, "RV gem hub", Vector3.zero, Vector3.forward, .34f, .5f, grey, Solid.None);
            float top = -shaft + tall * .5f;
            Part(root, "RV gem setting", V(0f, top + .04f, 0f), V(.34f, .12f, .34f), Solid.None);
            YardKit.Ring(root, "RV gem hook", V(0f, top + .1f + GemHook + .035f, 0f), Vector3.forward, GemHook, .07f, .07f, 12, grey, Solid.None);
            float low = top + .1f + 2f * GemHook + .04f, high = -GemEye - .09f;
            YardKit.Cylinder(root, "RV gem shaft", V(0f, (low + high) * .5f, 0f), Vector3.up, GemRod, high - low, grey, Solid.None);
            int links = Mathf.Max(1, Mathf.FloorToInt((high - low) / GemLinkEvery));
            for (int n = 0; n < links; n++)
                Part(root, "RV gem chain link", V(0f, low + (n + .5f) * (high - low) / links, 0f), n % 2 == 0 ? V(.3f, .22f, .1f) : V(.1f, .22f, .3f), Solid.None);
        }

        // The cuts' own proportions (the stones' sizes are the Rules'). Ruby: the crown's share of the height, the table's
        // share of the girdle and the share of the width over which the girdle keeps its full depth. Emerald: how much of each
        // corner is cut off (m along each edge), how far the table steps in from the outline (m) and the share of the depth
        // the outline keeps before it steps in.
        const float RubyCrown = .28f, RubyTable = .56f, RubyFlat = .6f, EmeraldCorner = .3f, EmeraldStep = .2f, EmeraldBand = .4f;

        static readonly Mesh[] gemMeshes = new Mesh[R.GemCount];

        // Gem i's mesh about its middle: x across the swing, y along the shaft (up), z along the way. Made once and kept.
        static Mesh GemMesh(int i)
        {
            if (gemMeshes[i] != null) return gemMeshes[i];
            float hx = F(R.GemWide[i]) * .5f, hy = F(R.GemTall[i]) * .5f, hz = F(R.GemDeep) * .5f;
            List<Vector3[]> faces;
            switch (R.GemName[i])
            {
                case "ruby": faces = BrilliantFaces(hx, hy, hz); break;
                case "emerald": faces = EmeraldFaces(hx, hy, hz); break;
                default: faces = OctahedronFaces(hx, hy, hz); break;
            }
            return gemMeshes[i] = Facets("RV gem " + R.GemName[i], faces);
        }

        // A brilliant cut: the girdle a six-sided outline lying flat, its two points on the width's ends and its long sides at
        // the full depth; the table the same outline RubyTable as large on top; the culet a point at the bottom.
        static List<Vector3[]> BrilliantFaces(float hx, float hy, float hz)
        {
            float girdle = hy - RubyCrown * 2f * hy, flat = hx * RubyFlat;
            var ring = new[] { V(hx, girdle, 0f), V(flat, girdle, hz), V(-flat, girdle, hz), V(-hx, girdle, 0f), V(-flat, girdle, -hz), V(flat, girdle, -hz) };
            var table = new Vector3[ring.Length];
            for (int j = 0; j < ring.Length; j++) table[j] = V(ring[j].x * RubyTable, hy, ring[j].z * RubyTable);
            var culet = V(0f, -hy, 0f);
            var faces = new List<Vector3[]> { table };
            for (int j = 0; j < ring.Length; j++)
            {
                int next = (j + 1) % ring.Length;
                faces.Add(new[] { ring[j], ring[next], table[next], table[j] });
                faces.Add(new[] { ring[j], ring[next], culet });
            }
            return faces;
        }

        // An emerald cut: the outline (a rectangle with its corners cut off) kept over the middle EmeraldBand of the depth,
        // then stepped in by EmeraldStep to a table on the front and on the back. The tables' outline is the big one moved in
        // parallel, so every step is a flat facet.
        static List<Vector3[]> EmeraldFaces(float hx, float hy, float hz)
        {
            float band = hz * EmeraldBand, corner = EmeraldCorner - EmeraldStep * (2f - Mathf.Sqrt(2f));
            Vector3[] front = Octagon(hx - EmeraldStep, hy - EmeraldStep, corner, -hz), frontEdge = Octagon(hx, hy, EmeraldCorner, -band),
                      backEdge = Octagon(hx, hy, EmeraldCorner, band), back = Octagon(hx - EmeraldStep, hy - EmeraldStep, corner, hz);
            var faces = new List<Vector3[]> { front, back };
            for (int j = 0; j < front.Length; j++)
            {
                int next = (j + 1) % front.Length;
                faces.Add(new[] { front[j], front[next], frontEdge[next], frontEdge[j] });
                faces.Add(new[] { frontEdge[j], frontEdge[next], backEdge[next], backEdge[j] });
                faces.Add(new[] { backEdge[j], backEdge[next], back[next], back[j] });
            }
            return faces;
        }

        // A rectangle hx by hy either way of its middle with `corner` cut off each corner along both edges, at depth z.
        static Vector3[] Octagon(float hx, float hy, float corner, float z) => new[]
        {
            V(hx, -(hy - corner), z), V(hx, hy - corner, z), V(hx - corner, hy, z), V(-(hx - corner), hy, z),
            V(-hx, hy - corner, z), V(-hx, -(hy - corner), z), V(-(hx - corner), -hy, z), V(hx - corner, -hy, z),
        };

        static List<Vector3[]> OctahedronFaces(float hx, float hy, float hz)
        {
            var faces = new List<Vector3[]>();
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sy = -1; sy <= 1; sy += 2)
                    for (int sz = -1; sz <= 1; sz += 2)
                        faces.Add(new[] { V(sx * hx, 0f, 0f), V(0f, sy * hy, 0f), V(0f, 0f, sz * hz) });
            return faces;
        }

        // A convex solid's mesh from its flat faces (each a convex polygon, its corners in order either way round): every face
        // gets corners of its own, so it is shaded flat, and is wound to face away from the solid's middle (the origin, inside
        // every cut). No texture coordinates: the grey-box material has no texture.
        static Mesh Facets(string name, List<Vector3[]> faces)
        {
            var corners = new List<Vector3>();
            var triangles = new List<int>();
            foreach (var face in faces)
            {
                var middle = Vector3.zero;
                foreach (var corner in face) middle += corner;
                bool outward = Vector3.Dot(Vector3.Cross(face[1] - face[0], face[2] - face[0]), middle) > 0f;
                int first = corners.Count;
                for (int j = 0; j < face.Length; j++) corners.Add(face[outward ? j : face.Length - 1 - j]);
                for (int j = 1; j + 1 < face.Length; j++)
                {
                    triangles.Add(first);
                    triangles.Add(first + j);
                    triangles.Add(first + j + 1);
                }
            }
            var mesh = new Mesh { name = name };
            mesh.SetVertices(corners);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        // ------------------------------------------------------------------ beat j1 (CP2)

        // R928 (v6 1): the regroup slab x J1X0..J1X1 at Gallery between the coins and the bridge. Rails just outside every edge,
        // over the pit: west and east their whole length (corners too), south but for the two coin landings (|x -+ TowerLaneX|
        // <= J1LandingHalf), north but for the bridge's crossing (|x - BridgeCoinX| <= BridgeCrossHalf, as wide as a seam is
        // meant to be hopped). The crown circle is a picture; the landings' lips and lamps are CoinCues', the crossing's lip
        // BridgeCues'.
        static void JunctionOne(CourseBuilder b)
        {
            float x0 = F(R.J1X0), x1 = F(R.J1X1), z0 = F(R.J1Z0), z1 = F(R.J1Z1), y = F(R.Gallery), rail = F(R.RailThick);
            float inner = LandingInner, outer = LandingOuter, mid = F(R.BridgeCoinX), cross = F(R.BridgeCrossHalf);
            Slab(b, Names.J1, x0, x1, z0, z1, y);
            Rail(b, "RV rail J1 W", x0 - rail, x0, z0 - rail, z1 + rail, y);
            Rail(b, "RV rail J1 E", x1, x1 + rail, z0 - rail, z1 + rail, y);
            Rail(b, "RV rail J1 S-W", x0, -outer, z0 - rail, z0, y);
            Rail(b, "RV rail J1 S-mid", -inner, inner, z0 - rail, z0, y);
            Rail(b, "RV rail J1 S-E", outer, x1, z0 - rail, z0, y);
            Rail(b, "RV rail J1 N-W", x0, mid - cross, z1, z1 + rail, y);
            Rail(b, "RV rail J1 N-E", mid + cross, x1, z1, z1 + rail, y);
            CrownCircle(b, "RV J1 crown circle", V(F(R.J1CircleX), y, F(R.J1CircleZ)), F(R.J1CircleDiameter));
        }

        // ------------------------------------------------------------------ the cues of these beats

        // The coin field's cues. Static gold: a lip on each coin take-off of the forecourt's north edge and on each landing of
        // J1's south edge, and a rim round every fixed stack's top (but where it would lie on its twin's top: the rest pair's
        // stacks overlap). R927 (v5 3.1): the piston rows' hop lamps - a ring round each moving top, riding its piston
        // (TowerCue of the hop onto that row: Go while a run hop off the row before, pressed now, lands and still will
        // TowerHopWarnSeconds on; Warn in that last part of the window; Stop otherwise) - and J1's edge lamps, a strip behind
        // each landing lip (TowerCue of the hop off the last row onto J1). A player reads the lamp of the top ahead.
        const int CoinRimSegments = 32;

        static void CoinCues(CourseBuilder b)
        {
            var gold = RoyalVaultLook.CueGold;
            float ground = F(R.Ground), gallery = F(R.Gallery), lane = F(R.TowerLaneX);
            float inner = TakeoffInner, outer = TakeoffOuter, fz = F(R.ForecourtZ1);
            CuePicture(b, "Cue forecourt lip W", V(-outer, ground, fz - Lip), V(-inner, ground + LipThick, fz), gold);
            CuePicture(b, "Cue forecourt lip E", V(inner, ground, fz - Lip), V(outer, ground + LipThick, fz), gold);
            float landIn = LandingInner, landOut = LandingOuter, jz = F(R.J1Z0);
            CuePicture(b, "Cue J1 lip W", V(-landOut, gallery, jz), V(-landIn, gallery + LipThick, jz + Lip), gold);
            CuePicture(b, "Cue J1 lip E", V(landIn, gallery, jz), V(landOut, gallery + LipThick, jz + Lip), gold);

            for (int k = 1; k <= R.TowerCount; k++)
                for (int s = -1; s <= 1; s += 2)
                {
                    int kk = k, ss = s;
                    float half = F(R.TowerDiameter(kk)) * .5f;
                    string side = ss < 0 ? "W" : "E";
                    if (!R.TowerMoves(kk))
                    {
                        float z = F(R.TowerZ(kk));
                        CoinRim(b, "Cue coin rim " + side + kk, V(ss * lane, F(R.TowerTop(kk)), z), half, V(-ss * lane, F(R.TowerTop(kk)), z));
                        continue;
                    }
                    var piston = Built(b, Names.CoinPiston(kk, ss));
                    if (piston == null) continue;
                    var ring = new GameObject("Cue coin ring " + side + kk).transform;
                    ring.SetParent(piston, false);
                    ring.localPosition = V(0f, .005f, 0f);
                    YardKit.Ring(ring, ring.name + " band", Vector3.zero, Vector3.up, half - .08f, .15f, LipThick, 24, RoyalVaultLook.CueRed, Solid.None);
                    Watch(ring.gameObject, t => R.TowerCue(kk, ss, t));
                }
            for (int s = -1; s <= 1; s += 2)
            {
                int ss = s;
                float x0 = ss < 0 ? -landOut : landIn, x1 = ss < 0 ? -landIn : landOut;
                Watch(CuePicture(b, "Cue J1 lamp " + (ss < 0 ? "W" : "E"), V(x0, gallery, jz + Lip), V(x1, gallery + LipThick, jz + Lip + LampDeep), RoyalVaultLook.CueRed),
                      t => R.TowerCue(R.TowerCount + 1, ss, t));
            }
        }

        // A gold rim on a fixed stack's top (its middle `centre`, `half` its radius): CoinRimSegments pieces round it, less
        // those that would lie on the top of its twin on the other lane (the same radius round `twin`).
        static void CoinRim(CourseBuilder b, string name, Vector3 centre, float half, Vector3 twin)
        {
            const float band = .15f;
            float radius = half - .08f, step = 360f / CoinRimSegments, chord = 2f * radius * Mathf.Tan(step * .5f * Mathf.Deg2Rad) + band * .1f;
            var rim = b.Group(name);
            rim.localPosition = centre + V(0f, LipThick * .5f, 0f);
            for (int n = 0; n < CoinRimSegments; n++)
            {
                var turn = Quaternion.Euler(0f, n * step, 0f);
                var at = turn * (Vector3.forward * radius);
                if (Vector3.Distance(centre + at, twin) < half) continue;
                YardKit.Box(rim, name + " " + n, at, V(chord, LipThick, band), RoyalVaultLook.CueGold, Solid.None, turn);
            }
        }

        // R928 (v6 2; the key's lane lamps, a pair a gem): a strip on each lane's row-GemRow[i] top near its far edge - the
        // take-off for the hop through that gem's gap - inside the row's rim or ring and riding its piston where it has one
        // (GemCue: Stop while the stone is within reach of the lane's line, Go while its next pass is GemGoSeconds and more
        // away, Warn between). The lamp at your feet green, and on a piston row the ring ahead green too: hop.
        const float GemLampWide = 1.4f, GemLampDeep = .3f, GemLampIn = .45f;

        static void GemCues(CourseBuilder b)
        {
            float lane = F(R.TowerLaneX);
            var size = V(GemLampWide, LipThick, GemLampDeep);
            for (int i = 0; i < R.GemCount; i++)
            {
                int gem = i, row = R.GemRow[gem];
                float far = F(R.TowerDiameter(row)) * .5f - GemLampIn, top = F(R.TowerTop(row)), z = F(R.TowerZ(row));
                for (int s = -1; s <= 1; s += 2)
                {
                    int side = s;
                    string name = "Cue gem lamp " + R.GemName[gem] + (side < 0 ? " W" : " E");
                    GameObject lamp;
                    if (R.TowerMoves(row))
                    {
                        var piston = Built(b, Names.CoinPiston(row, side));
                        if (piston == null) continue;
                        lamp = YardKit.Box(piston, name, V(0f, .005f + LipThick * .5f, far), size, RoyalVaultLook.CueRed, Solid.None);
                    }
                    else lamp = YardKit.Box(b.parent, name, V(side * lane, top + .005f + LipThick * .5f, z + far), size, RoyalVaultLook.CueRed, Solid.None);
                    Watch(lamp, t => R.GemCue(gem, side, t));
                }
            }
        }
    }
}
