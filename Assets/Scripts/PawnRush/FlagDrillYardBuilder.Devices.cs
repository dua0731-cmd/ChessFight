using ChessFight.Gameplay;
using UnityEngine;
using Object = UnityEngine.Object;
using Look = ChessFight.PawnRush.RoyalClockTowerLook;
using T = ChessFight.PawnRush.FlagDrillYardTimes;

namespace ChessFight.PawnRush
{
    // The drill yard's devices, built at their reference poses (FlagDrillYardMovers moves them on the clock;
    // FlagDrillYardArches keeps the stand's rows).
    public static partial class FlagDrillYardBuilder
    {
        // An unclimbable body that stands for people (a block of recruits, a guard): a collider, no picture of its own.
        static GameObject Body(Transform parent, string name, Vector3 centre, Vector3 size)
        {
            var go = YardKit.Box(parent, name, centre, size, null, YardKit.Solid.NoClimb);
            Object.DestroyImmediate(go.GetComponent<MeshRenderer>());
            return go;
        }

        // ------------------------------------------------------------------ ① the drill blocks and the instructor

        static void DrillBlocks(CourseBuilder b)
        {
            var g = b.Group("FDY drill blocks");
            for (int l = 0; l < T.LanesZ.Length; l++)
            {
                float lo = T.LaneAt[l] + Mathf.Min(0f, T.LaneDir[l] * T.Reach), hi = T.LaneAt[l] + Mathf.Max(0f, T.LaneDir[l] * T.Reach);
                for (int k = -8; k <= 8; k++)
                {
                    // Built at the column's offset 0 (DrillBlock adds the clock's offset); only the blocks that ever show.
                    float x = k * T.BlockGap;
                    if (x + hi + T.Block * .5f < -RoomX - 2f || x + lo - T.Block * .5f > RoomX + 2f) continue;
                    var root = new GameObject("FDY drill block " + (l + 1) + " / " + k).transform;
                    root.SetParent(g, false);
                    root.localPosition = V(x, 0f, T.LanesZ[l]);
                    Body(root, "FDY drill block body", V(0f, .9f, 0f), V(T.Block, 1.8f, T.Block));
                    // Nine recruits facing local +z (the block turns to its heading), packs on their backs, the right-hand
                    // man's pennant.
                    for (int i = -1; i <= 1; i++)
                        for (int j = -1; j <= 1; j++)
                        {
                            var man = Person(root, "FDY recruit", V(i * 1.2f, 0f, j * 1.2f), Figure);
                            Picture(man, "FDY recruit's pack", V(0f, 1f, -.3f), V(.4f, .5f, .2f), Wood);
                        }
                    YardKit.Cylinder(root, "FDY pennant pole", V(1.45f, 1.5f, 1.2f), Vector3.up, .05f, 2.2f, Wood, YardKit.Solid.None);
                    Picture(root, "FDY pennant", V(1.45f, 2.4f, 1.55f), V(.03f, .35f, .6f), Gold);
                    root.gameObject.AddComponent<DrillBlock>().Configure(l, x);
                }
            }
            // The drill instructor on the west wing's balcony with his two flags.
            var instructor = Person(b.parent, "FDY drill instructor", V(Instructor.x, BalconyY, Instructor.y), Coat);
            var white = new GameObject("FDY instructor's white flag").transform;
            white.SetParent(instructor, false);
            white.localPosition = V(.3f, .6f, -.45f);
            FlagCloth(white, "FDY white flag", .7f, .5f, Cloth);
            var red = new GameObject("FDY instructor's red flag").transform;
            red.SetParent(instructor, false);
            red.localPosition = V(.3f, .6f, .45f);
            FlagCloth(red, "FDY red flag", .7f, .5f, Look.Comb);
            instructor.gameObject.AddComponent<DrillInstructor>().Configure(white, red);
        }

        // ------------------------------------------------------------------ ② the halyards

        static void HalyardRows(CourseBuilder b)
        {
            var g = b.Group("FDY halyards");
            int n = MastZ.Length * 3;
            var fences = new Collider[n];
            var lines = new Vector3[n];
            var halves = new float[n];
            var taut = new GameObject[n];
            var slack = new GameObject[n];
            var ropes = new Renderer[n];
            var flags = new Transform[n * 2];
            var cloths = new Renderer[n * 2];
            // R1060 12-13: a row whose masts stand in the crossbar bridge (row 2, z 50: the crossbars' own masts; the bridge
            // spans the whole forest's width) stops its flags with their tops 1.2 m under the deck line, under the canting
            // bars' undersides at 12 degrees (about 9.65 m 1.1 m off the mast's line) and the fixed decks' beams (10.0 m);
            // the other rows climb to 14.5 m as before, clear of the safety nets (z 44 - 48, 52 - 56).
            var tops = new float[n];
            const float UnderDeck = 1.2f;
            for (int r = 0; r < MastZ.Length; r++)
                for (int a = 0; a < 3; a++)
                {
                    int k = r * 3 + a;
                    float z = MastZ[r], lowX = T.RopeLowX(r, a), highX = T.RopeHighX(r, a), dir = Mathf.Sign(highX - lowX);
                    float x0 = lowX + dir * MastR, x1 = highX - dir * MastR;
                    Vector3 from = V(x0, T.RopeLow, z), to = V(x1, T.RopeHigh, z);
                    string name = " " + (r + 1) + "." + (a + 1);
                    // The fence the taut rope makes: from the ground up to the rope (no picture: the rope is the picture).
                    var fence = YardKit.Slab(g, "FDY halyard fence" + name, from, to, .08f, 1.4f, null, YardKit.Solid.NoClimb);
                    Object.DestroyImmediate(fence.GetComponent<MeshRenderer>());
                    fences[k] = fence.GetComponent<Collider>();
                    lines[k] = V((x0 + x1) * .5f, 0f, z);
                    halves[k] = Mathf.Abs(x1 - x0) * .5f;
                    var up = new GameObject("FDY halyard taut" + name).transform;
                    up.SetParent(g, false);
                    ropes[k] = YardKit.Slab(up, "FDY halyard", from + V(0f, .03f, 0f), to + V(0f, .03f, 0f), .06f, .06f, Rope, YardKit.Solid.None).GetComponent<Renderer>();
                    up.gameObject.SetActive(false);
                    taut[k] = up.gameObject;
                    slack[k] = Picture(g, "FDY halyard slack" + name, V((x0 + x1) * .5f, .02f, z + .2f), V(Mathf.Abs(x1 - x0), .03f, .06f), Rope);
                    // The block at the low end, the low third (where it is jumped) marked on the gravel.
                    Picture(g, "FDY halyard block" + name, V(x0 + dir * .15f, T.RopeLow, z), V(.3f, .35f, .3f), Iron);
                    float third = Mathf.Abs(x1 - x0) / 3f;
                    Picture(g, "FDY halyard low third" + name, V(x0 + dir * third * .5f, .008f, z), V(third, .01f, .5f), Arrow);
                    // The two hoisters at the high end (pictures, south of the rope).
                    Person(b.parent, "FDY hoister" + name, V(x1 - dir * .8f, 0f, z - .45f), Coat);
                    Person(b.parent, "FDY hoister" + name, V(x1 - dir * 1.6f, 0f, z - .45f), Coat);
                    // The flags on the aisle's two masts, flying into the aisle (the middle aisle's are the big colours).
                    if (z > BridgeZ0 - 1.5f && z < BridgeZ1 + 1.5f) tops[k] = BridgeY - UnderDeck - (a == 1 ? 1.6f : 1f) * .5f;
                    for (int e = 0; e < 2; e++)
                    {
                        float mx = e == 0 ? lowX : highX, into = e == 0 ? dir : -dir;
                        var pivot = new GameObject("FDY flag" + name).transform;
                        pivot.SetParent(g, false);
                        pivot.localPosition = V(mx + into * MastR, 1.6f, z);
                        cloths[k * 2 + e] = FlagCloth(pivot, "FDY flag cloth", a == 1 ? 2.4f : 1.6f, a == 1 ? 1.6f : 1f, Cloth, into);
                        pivot.gameObject.SetActive(false);
                        flags[k * 2 + e] = pivot;
                    }
                }
            g.gameObject.AddComponent<Halyards>().Configure(fences, lines, halves, taut, slack, ropes, flags, cloths, Rope, Look.Comb, Cloth, Look.Comb, tops);
        }

        // ------------------------------------------------------------------ ③ the recruits on the nets

        static void NetSquads(CourseBuilder b)
        {
            var g = b.Group("FDY recruits on the nets");
            int n = 2 * T.NetCols;
            var squads = new Transform[n];
            var bands = new Renderer[n];
            float[] faceX = { TowerX1, TowerMidX }, footY = { 0f, NetY1 };
            float w = (NetZ1 - NetZ0) / T.NetCols;
            for (int net = 0; net < 2; net++)
                for (int col = 0; col < T.NetCols; col++)
                {
                    int k = net * T.NetCols + col;
                    var squad = new GameObject("FDY squad " + (net + 1) + "." + (col + 1)).transform;
                    squad.SetParent(g, false);
                    squad.localPosition = V(faceX[net] + .45f, footY[net], NetZ0 + (col + .5f) * w);
                    for (int j = -1; j <= 1; j++) Person(squad, "FDY recruit on the net", V(0f, 0f, j * .8f), Figure);
                    bands[k] = Picture(squad, "FDY squad armbands", V(0f, 1f, 0f), V(.56f, .14f, 2.1f), Cloth).GetComponent<Renderer>();
                    squad.gameObject.SetActive(false);
                    squads[k] = squad;
                }
            g.gameObject.AddComponent<RecruitNets>().Configure(squads, bands, Cloth, Look.Comb, faceX, footY, NetZ0, NetZ1);
        }

        // ------------------------------------------------------------------ ④ the colour march: the guard rows and the colours

        static void ColourMarch(CourseBuilder b)
        {
            var g = b.Group("FDY colour march");
            // Six guards a row across the walk; the two middle ones (2.6 m between them) step aside for the colours.
            float[] edges = { WalkX0, -24.55f, T.ColourX - T.GuardGap * .5f, T.ColourX, T.ColourX + T.GuardGap * .5f, -19.45f, WalkX1 };
            for (int r = 0; r < T.GuardRowsZ.Length; r++)
            {
                float z = T.GuardRowsZ[r], y = GalY(z);
                for (int i = 0; i < T.GuardsARow; i++)
                {
                    float x0 = edges[i], x1 = edges[i + 1], xm = (x0 + x1) * .5f;
                    if (i == 2 || i == 3)
                    {
                        var root = Root(b, "FDY colour guard " + (r + 1) + (i == 2 ? " W" : " E"), V(xm, y, z));
                        Body(root, "FDY colour guard body", V(0f, GuardH * .5f, 0f), V(x1 - x0 - .02f, GuardH, .6f));
                        Guard(root, "FDY colour guard", Vector3.zero);
                        root.gameObject.AddComponent<RowGuard>().Configure(r, i == 2 ? -1 : 1, T.GuardGap * .5f);
                    }
                    else
                    {
                        Body(g, "FDY colour guard line", V(xm, y + GuardH * .5f, z), V(x1 - x0, GuardH, .6f));
                        Guard(g, "FDY colour guard", V(xm, y, z));
                    }
                }
            }
            // The colour parties (pictures), reused round the clock: the bearer in front, two escorts behind.
            var parties = new Transform[4];
            for (int i = 0; i < parties.Length; i++)
            {
                var p = new GameObject("FDY colour party " + (i + 1)).transform;
                p.SetParent(g, false);
                Person(p, "FDY colour bearer", V(0f, 0f, -.6f), Coat);
                YardKit.Cylinder(p, "FDY colours' pole", V(.3f, 1.9f, -.6f), Vector3.up, .07f, 3.8f, Gold, YardKit.Solid.None);
                Picture(p, "FDY the colours", V(.3f, 3.15f, .2f), V(.04f, 1.1f, 1.6f), Colours);
                Picture(p, "FDY the colours' crest", V(.33f, 3.15f, .2f), V(.03f, .5f, .5f), Gold);
                Guard(p, "FDY colour escort", V(-.75f, 0f, .6f));
                Guard(p, "FDY colour escort", V(.75f, 0f, .6f));
                p.gameObject.SetActive(false);
                parties[i] = p;
            }
            g.gameObject.AddComponent<ColourParties>().Configure(parties, TowerRampZ, StoreZ1 - .5f, GalNY, GalSY, T.GalleryIn, NetY2);
        }

        // ------------------------------------------------------------------ ⑤ the canting crossbars

        static void Crossbars(CourseBuilder b)
        {
            float hw = (BridgeZ1 - BridgeZ0) * .5f;
            for (int i = 0; i < T.BarX0.Length; i++)
            {
                float x0 = T.BarX0[i], x1 = T.BarX1[i], mast = (x0 + x1) * .5f, hl = (x1 - x0) * .5f;
                // Its pivot: the deck's top on the mast's line. The deck round the mast (violet: it moves and carries), a hole
                // for the mast, no rails.
                var root = Root(b, "FDY crossbar " + (i + 1), V(mast, BridgeY, BridgeMastZ));
                void Strip(string name, float a0, float a1, float c0, float c1)
                {
                    var s = YardKit.Span(root, name, V(a0, -.4f, c0), V(a1, 0f, c1), Look.Mover, YardKit.Solid.NoClimb);
                    s.AddComponent<CourseFloor>();
                }
                Strip("FDY crossbar deck S", -hl, hl, -hw, -Hole);
                Strip("FDY crossbar deck N", -hl, hl, Hole, hw);
                Strip("FDY crossbar deck W of the mast", -hl, -Hole, -Hole, Hole);
                Strip("FDY crossbar deck E of the mast", Hole, hl, -Hole, Hole);
                YardKit.Cylinder(root, "FDY crossbar iron band", V(0f, -.2f, 0f), Vector3.up, 2f * Hole + .1f, .5f, Iron, YardKit.Solid.None);
                // Its edges glow red through the call on the side that will drop (the warning).
                var callN = Picture(root, "FDY crossbar call N", V(0f, .02f, hw - .15f), V(2f * hl, .03f, .3f), Look.Comb);
                var callS = Picture(root, "FDY crossbar call S", V(0f, .02f, -hw + .15f), V(2f * hl, .03f, .3f), Look.Comb);
                callN.SetActive(false);
                callS.SetActive(false);
                // The hoisters at the mast's foot either side, their lines up to the bar's ends: taut (red) from the call.
                var lineN = new GameObject[1];
                var lineS = new GameObject[1];
                foreach (float s in new[] { -1f, 1f })
                {
                    float edge = BridgeMastZ + s * hw, foot = BridgeMastZ + s * (hw + 1.4f);
                    Person(b.parent, "FDY crossbar hoister", V(mast + .6f, 0f, foot), Coat);
                    var line = YardKit.Slab(b.parent, "FDY crossbar line", V(mast, BridgeY - .4f, edge), V(mast + .6f, 1.3f, foot), .05f, .05f, Look.Comb, YardKit.Solid.None);
                    line.SetActive(false);
                    if (s > 0f) lineN[0] = line;
                    else lineS[0] = line;
                }
                root.gameObject.AddComponent<CantingBar>().Configure(i, hl, hw, callN, callS, lineN, lineS);
            }
        }

        // ------------------------------------------------------------------ ⑥ the sabre arches

        static void SabreRows(CourseBuilder b)
        {
            var g = b.Group("FDY sabre arches");
            int rows = T.ArchRowsZ.Length, n = rows * 2;
            var fronts = new Collider[n];
            var backs = new Collider[n];
            var blades = new Transform[n * 4];
            var bladePictures = new Renderer[n * 4];
            var cords = new GameObject[n];
            float deck = StandY;
            for (int r = 0; r < rows; r++)
            {
                float z = T.ArchRowsZ[r], z0 = z - T.RowD * .5f, z1 = z + T.RowD * .5f;
                // The guards between and beside the arches (not pushed, not held, 2.3 m with their bearskins).
                float edge = T.ArchX[0] - T.ArchW * .5f, mid = T.ArchX[0] + T.ArchW * .5f;   // -4, -2
                Body(g, "FDY stand guard line W", V((-AisleX + edge) * .5f, deck + GuardH * .5f, z), V(edge + AisleX, GuardH, T.RowD));
                Body(g, "FDY stand guard line", V(0f, deck + GuardH * .5f, z), V(-2f * mid, GuardH, T.RowD));
                Body(g, "FDY stand guard line E", V((AisleX - edge) * .5f, deck + GuardH * .5f, z), V(edge + AisleX, GuardH, T.RowD));
                Guard(g, "FDY stand guard", V((-AisleX + edge) * .5f, deck, z));
                Guard(g, "FDY stand guard", V((AisleX - edge) * .5f, deck, z));
                Guard(g, "FDY stand guard", V(0f, deck, z));
                for (int l = 0; l < 2; l++)
                {
                    int k = r * 2 + l;
                    SabreArches.Cell(r, l, out float x0, out float x1, out _, out _);
                    var front = Body(g, "FDY arch front gate " + (r + 1) + "." + (l + 1), V((x0 + x1) * .5f, deck + .8f, z0), V(x1 - x0, 1.6f, .1f));
                    var back = Body(g, "FDY arch back gate " + (r + 1) + "." + (l + 1), V((x0 + x1) * .5f, deck + .8f, z1), V(x1 - x0, 1.6f, .1f));
                    fronts[k] = front.GetComponent<Collider>();
                    backs[k] = back.GetComponent<Collider>();
                    // The two officers at the arch's sides, a sabre in each hand (front and back pairs, pivots at the hands).
                    foreach (float x in new[] { x0 - .3f, x1 + .3f })
                    {
                        var officer = Person(g, "FDY officer", V(x, deck, z), Coat);
                        Picture(officer, "FDY officer's hat", V(0f, 1.78f, 0f), V(.6f, .16f, .3f), Bearskin);
                        Picture(officer, "FDY officer's sash", V(0f, .95f, 0f), V(.52f, .12f, .52f), Gold);
                    }
                    for (int s = 0; s < 4; s++)
                    {
                        float px = s % 2 == 0 ? x0 + .05f : x1 - .05f, pz = s < 2 ? z0 : z1;
                        var pivot = new GameObject("FDY sabre").transform;
                        pivot.SetParent(g, false);
                        pivot.localPosition = V(px, deck + 1.3f, pz);
                        pivot.localRotation = Quaternion.Euler(0f, s % 2 == 0 ? 0f : 180f, s < 2 ? 80f : 0f);
                        bladePictures[k * 4 + s] = YardKit.Box(pivot, "FDY sabre blade", V(.48f, 0f, 0f), V(.95f, .05f, .05f), Steel, YardKit.Solid.None).GetComponent<Renderer>();
                        blades[k * 4 + s] = pivot;
                    }
                    var cord = Picture(g, "FDY inspection cord", V((x0 + x1) * .5f, deck + .9f, z0 - .08f), V(x1 - x0, .06f, .06f), Look.Comb);
                    cord.SetActive(false);
                    cords[k] = cord;
                }
            }
            g.gameObject.AddComponent<SabreArches>().Configure(fronts, backs, blades, bladePictures, cords, Steel, Gold, deck);
        }
    }
}
