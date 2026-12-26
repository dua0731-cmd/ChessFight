using System;
using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;
using Object = UnityEngine.Object;
using Look = ChessFight.PawnRush.RoyalClockTowerLook;
using T = ChessFight.PawnRush.RoyalMenagerieTimes;

namespace ChessFight.PawnRush
{
    // The royal menagerie (왕실 동물원, R1121: structure A, design v0.1, grey box), early obstacle section 1-7: feeding time
    // in a chess zoo under a great birdcage (radius 54 m, its middle at (0, 54)). In through the cage's south gate onto the
    // forecourt (0); west round the pit's rail along the tigers' lane under their hill (4.4); through the rail's one gate
    // (bearing 265) into the chess pit (0) and through the fenced 8 x 8 board among the hunting elephants; up the wall
    // elephant's saddle net onto the east tier (4.4); north to the kangaroos at the ha-ha, over it in a pouch to the
    // north-east tier (8.8); along a giraffe's back and down its lowered neck to the beach; through the crabs and round the
    // crocodiles' C bridge over the pond; up the orangutans' stepped chess table (8.8 .. 12.1) in their hands to the golden
    // observatory (13.2) and out over its bridge through the north bars. The user's first look (12-20) widened the tigers'
    // lane and bank, made the elephants hunt with their trunks, put whole giraffes in a wider pen, gave the kangaroos, crabs
    // and orangutans their shapes and swapped the hippos for the C bridge and its crocodiles. Heights from the forecourt's floor, which is the section's frame (the gate's threshold is the origin); x
    // east, z north (the way in); bearings from the cage's middle, 0 north, 90 east.
    // Every number is menagerie_layout.py's (ArtSource/PawnRush/RoyalMenagerie) - the animals' in RoyalMenagerieTimes - and
    // from now on these are the ones that count. Colours are meanings (RoyalClockTowerLook): orange held, slate not held,
    // purple moving and carrying, grey floor; the animals are stand-ins in their own colours. The cage's bars and the rails
    // are see-through: their colliders have no picture and are named SeeThrough (the sight measure looks through them).
    public static partial class RoyalMenagerieBuilder
    {
        public const string FrameName = "Menagerie (the forecourt's floor at section y 0)";
        public const string SeeThrough = "(see-through)";

        // ------------------------------------------------------------------ the place (menagerie_layout.py)
        public const float GroundX0 = -56f, GroundX1 = 56f, GroundZ1 = 110f;
        public const float RowR1 = T.TierR1, ObsBridgeHalf = 2f, ObsBridgeZ0 = 95.5f, RailH = 1.2f, PenBarsH = 3.2f;
        // The pit north of the paddock is the waterfall pool (closed by the paddock's north fence; its water ends a run). R1121
        // 12-21 (the user, a picture of the fence at the water: "바리게이트랑 물이랑 이어지는 부분인데 … 한칸 층을 레이어 시켜서
        // 아래로 놔서 바리게이트랑 물이랑 만나지 않게 해。 실제 건축학 상 이상이 있지 않게"): it is a basin sunk a step under the
        // pit's floor - its water 0.6 m under the walkway, 1.2 m deep - behind a marble coping (its top 6 cm up, 0.48 m wide)
        // beyond the board's frame (the fence stands on the board's edge, 0.6 m short of the coping), on round under the bank's
        // rail (r 34) and the ha-ha's rail (r 35.85); to the north the tiers' faces go on down into it. PoolFace*: the walls'
        // water side. The water's box covers the basin (its corners outside it are inside the walls or under the tiers).
        public const float WaterfallY = -.6f, NorthPoolFloor = -1.8f, PoolCopingZ = 71.4f, PoolCopingTop = .06f, PoolCopingOut = .48f;
        public const float PoolFaceZ = 71.88f, PoolFaceWest = 33.79f, PoolFaceEast = 35.79f, PoolFaceNorth = 35.905f;
        public const float NorthPoolZ0 = PoolFaceZ, NorthPoolZ1 = 90f, NorthPoolX0 = -29f, NorthPoolX1 = 31.1f;
        public const float HayStoreB = 96f, KomodoB0 = 198f, KomodoR0 = T.BankFoot;
        public const float BankEndB = 310f;   // the tigers' bank ends here (its rail's end; RoyalMenagerieDressing.HillB1)

        // Grey-box pictures (no collider unless said).
        static Material Grass => Arena.Lit("M_MenagerieGrass", Arena.Hex("#6E9A4E"), 0f, .95f);
        static Material Sand => Arena.Lit("M_MenagerieSand", Arena.Hex("#E3CF9A"), 0f, .95f);
        static Material BoardDark => Arena.Lit("M_MenagerieBoardDark", Arena.Hex("#7A5232"), 0f, .7f);
        static Material BoardLight => Arena.Lit("M_MenagerieBoardLight", Arena.Hex("#F0E2BE"), 0f, .8f);
        static Material Bars => Arena.Lit("M_MenagerieBars", Arena.Hex("#2E3138"), .6f, .5f);
        static Material Carpet => Arena.Lit("M_MenagerieCarpet", Arena.Hex("#9E2B2B"), 0f, .9f);
        static Material Arrow => Arena.Lit("M_MenagerieArrow", Arena.Hex("#FFD45A"), .7f, .5f);
        static Material Hay => Arena.Lit("M_MenagerieHay", Arena.Hex("#D9B65C"), 0f, .95f);
        static Material Meat => Arena.Lit("M_MenagerieMeat", Arena.Hex("#B5343A"), 0f, .6f);
        static Material Dust => Arena.Lit("M_MenagerieDust", Arena.Hex("#A8865A"), 0f, 1f);
        static Material Groove => Arena.Lit("M_MenagerieGroove", Arena.Hex("#3B3326"), 0f, 1f);
        static Material Rock => Arena.Lit("M_MenagerieRock", Arena.Hex("#6B6660"), 0f, .9f);
        static Material Foam => Arena.Lit("M_MenagerieFoam", Arena.Hex("#F4F8FF"), 0f, .9f);
        static Material Tiger => Arena.Lit("M_MenagerieTiger", Arena.Hex("#E08A2E"), 0f, .7f);
        static Material Stripe => Arena.Lit("M_MenagerieStripe", Arena.Hex("#2B2220"), 0f, .8f);
        static Material ElephantGrey => Arena.Lit("M_MenagerieElephantGrey", Arena.Hex("#8C8C94"), 0f, .7f);
        static Material ElephantWhite => Arena.Lit("M_MenagerieElephantWhite", Arena.Hex("#ECE8E0"), 0f, .7f);
        static Material Roo => Arena.Lit("M_MenagerieRoo", Arena.Hex("#B27A4A"), 0f, .8f);
        static Material Giraffe => Arena.Lit("M_MenagerieGiraffe", Arena.Hex("#E7B84F"), 0f, .8f);
        static Material GiraffeSpot => Arena.Lit("M_MenagerieGiraffeSpot", Arena.Hex("#8A5526"), 0f, .8f);
        static Material Crab => Arena.Lit("M_MenagerieCrab", Arena.Hex("#D2462E"), 0f, .5f);
        static Material CrabBelly => Arena.Lit("M_MenagerieCrabBelly", Arena.Hex("#EBC2A4"), 0f, .7f);
        static Material RooBelly => Arena.Lit("M_MenagerieRooBelly", Arena.Hex("#DDB98E"), 0f, .85f);
        static Material RooLining => Arena.Lit("M_MenagerieRooLining", Arena.Hex("#4A2C1C"), 0f, .95f);
        static Material Croc => Arena.Lit("M_MenagerieCroc", Arena.Hex("#566E3A"), 0f, .7f);
        static Material CrocBelly => Arena.Lit("M_MenagerieCrocBelly", Arena.Hex("#C9C08A"), 0f, .8f);
        static Material Danger => Arena.Lit("M_MenagerieDanger", Arena.Hex("#E0402E"), 0f, .5f);
        static Material Ripple => Arena.Lit("M_MenagerieRipple", Arena.Hex("#3E5E6E"), 0f, .6f);
        static Material Tusk => Arena.Lit("M_MenagerieTusk", Arena.Hex("#F6F0DC"), 0f, .4f);
        static Material Orang => Arena.Lit("M_MenagerieOrang", Arena.Hex("#B4552A"), 0f, .9f);
        static Material OrangSkin => Arena.Lit("M_MenagerieOrangSkin", Arena.Hex("#6E4A36"), 0f, .8f);
        static Material Camel => Arena.Lit("M_MenagerieCamel", Arena.Hex("#C9A16A"), 0f, .9f);
        static Material Komodo => Arena.Lit("M_MenagerieKomodo", Arena.Hex("#5F6A4A"), 0f, .9f);
        static Material Gold => YardKit.Gold;
        static Material Iron => YardKit.Iron;
        static Material Wood => YardKit.WoodDark;

        public static void Build(RoyalMenagerieSection menagerie)
        {
            var root = menagerie.transform;
            var old = root.Find(RoyalMenagerieSection.ContentName);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var content = new GameObject(RoyalMenagerieSection.ContentName);
            content.SetActive(false);
            content.transform.SetParent(root, false);
            var frame = new GameObject(FrameName).transform;
            frame.SetParent(content.transform, false);
            var b = new CourseBuilder(Look.Kit, frame);

            Grounds(b);
            Cage(b);
            Hill(b);
            Pit(b);
            Tiers(b);
            NorthTier(b);
            Observatory(b);
            Pens(b);
            Tigers(b);
            Elephants(b);
            WallElephant(b);
            Kangaroos(b);
            Giraffes(b);
            Crabs(b);
            Bridge(b);
            Crocodiles(b);
            Orangutans(b);
            TheWay(b);
            Course(b);

            menagerie.GetComponent<PawnRushSection>().Describe(RoyalMenagerieSection.Id, RoyalMenagerieSection.DisplayName,
                PawnRushSection.SlotKind.Obstacle, RoyalMenagerieSection.Entry, RoyalMenagerieSection.Exit, 0f, Beats());
            if (Application.isPlaying) content.AddComponent<RoyalMenagerieDressing>();   // R1121 (12-21): the Blender models over the graybox
            content.SetActive(true);   // the animals wake here with their pose on the clock
        }

        // ------------------------------------------------------------------ helpers

        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        // A face that cannot be held (slate), x0..x1, y0..y1, z0..z1.
        static GameObject Block(CourseBuilder b, string name, float x0, float x1, float y0, float y1, float z0, float z1) =>
            YardKit.Span(b.parent, name, V(x0, y0, z0), V(x1, y1, z1), Look.NoClimb, YardKit.Solid.NoClimb);

        // A floor walked on whose edges cannot be held: grey (or `material`), `thick` deep under `top`.
        static GameObject Deck(CourseBuilder b, string name, float x0, float x1, float z0, float z1, float top, float thick, Material material = null)
        {
            var go = YardKit.Span(b.parent, name, V(x0, top - thick, z0), V(x1, top, z1), material != null ? material : Look.Floor, YardKit.Solid.NoClimb);
            go.AddComponent<CourseFloor>();
            return go;
        }

        static GameObject Ground(CourseBuilder b, string name, float x0, float x1, float z0, float z1, float top, Material material = null)
        {
            var go = YardKit.Span(b.parent, name, V(x0, top - 1f, z0), V(x1, top, z1), material != null ? material : Look.Floor, YardKit.Solid.Solid);
            go.AddComponent<CourseFloor>();
            return go;
        }

        // The pit's floor (0) over an annular sector, in turned slices: walked on (12-21, round the sunk waterfall pool).
        static void FloorRing(CourseBuilder b, string name, float b0, float b1, float r0, float r1)
        {
            Slices(b0, b1, r0, r1, 4f, (c, along, across, turn, bm) =>
                YardKit.Box(b.parent, name, c + Vector3.up * (T.L0 - .5f), V(along, 1f, across), Look.Floor, YardKit.Solid.Solid, turn).AddComponent<CourseFloor>());
        }

        // A solid wall that cannot be held over an annular sector, y0..y1 (turned slices).
        static void WallRing(CourseBuilder b, string name, float b0, float b1, float r0, float r1, float y0, float y1)
        {
            Slices(b0, b1, r0, r1, 4f, (c, along, across, turn, bm) =>
                YardKit.Box(b.parent, name, c + Vector3.up * ((y0 + y1) * .5f), V(along, y1 - y0, across), Look.NoClimb, YardKit.Solid.NoClimb, turn));
        }

        static GameObject Picture(Transform parent, string name, Vector3 centre, Vector3 size, Material material, Quaternion? turn = null) =>
            YardKit.Box(parent, name, centre, size, material, YardKit.Solid.None, turn);

        // A thin picture bar from a to b (a rope, a rail, a bar of the dome).
        static GameObject Bar(Transform parent, string name, Vector3 a, Vector3 c, float thick, Material material)
        {
            Vector3 d = c - a;
            float length = d.magnitude;
            if (length < .01f) return null;
            return Picture(parent, name, (a + c) * .5f, V(thick, thick, length), material, Quaternion.LookRotation(d / length, Mathf.Abs(d.y) > .99f * length ? Vector3.forward : Vector3.up));
        }

        // An annular sector cut in slices of at most `maxStep` degrees, each a box turned to face the cage's middle: `make`
        // gets the slice's centre at y 0, its length along the ring (its outer chord), its depth across the ring, its turn and
        // its middle bearing.
        delegate void SliceMaker(Vector3 centre, float along, float across, Quaternion turn, float bearing);

        static void Slices(float b0, float b1, float r0, float r1, float maxStep, SliceMaker make)
        {
            if (b1 < b0) { float s = b0; b0 = b1; b1 = s; }
            int n = Mathf.Max(1, Mathf.CeilToInt((b1 - b0) / maxStep - .001f));
            float step = (b1 - b0) / n;
            for (int i = 0; i < n; i++)
            {
                float bm = b0 + step * (i + .5f);
                float along = 2f * r1 * Mathf.Sin(step * .5f * Mathf.Deg2Rad) + .04f;
                make(T.P(bm, (r0 + r1) * .5f), along, r1 - r0, Quaternion.Euler(0f, bm, 0f), bm);
            }
        }

        // A mass of the place whose top is walked on, bearings b0..b1, radii r0..r1, y0..y1: slate sides (not held), `top`
        // (grey if none) on top.
        static void Ring(CourseBuilder b, string name, float b0, float b1, float r0, float r1, float y0, float y1, Material top = null)
        {
            Slices(b0, b1, r0, r1, 4f, (c, along, across, turn, bm) =>
            {
                var go = YardKit.Box(b.parent, name, c + Vector3.up * ((y0 + y1) * .5f), V(along, y1 - y0, across), Look.NoClimb, YardKit.Solid.NoClimb, turn);
                go.AddComponent<CourseFloor>();
                YardKit.Box(b.parent, name + " top", c + Vector3.up * (y1 + .0025f), V(along, .02f, across), top != null ? top : Look.Floor, YardKit.Solid.None, turn);
            });
        }

        // A see-through collider (bars), not held and not drawn: the bars' pictures are separate.
        static GameObject Unseen(Transform parent, string name, Vector3 centre, Vector3 size, Quaternion turn)
        {
            var go = YardKit.Box(parent, name + " " + SeeThrough, centre, size, Bars, YardKit.Solid.NoClimb, turn);
            Object.DestroyImmediate(go.GetComponent<MeshRenderer>());
            Object.DestroyImmediate(go.GetComponent<MeshFilter>());
            return go;
        }

        // Bars round the ring at radius r, bearings b0..b1, y0..y0 + height: a see-through collider and iron bars every
        // `every` metres under a top rail.
        static void BarsRing(CourseBuilder b, string name, float b0, float b1, float r, float y0, float height, float every = 1.2f, bool pictures = true)
        {
            Slices(b0, b1, r - .1f, r + .1f, 4f, (c, along, across, turn, bm) =>
                Unseen(b.parent, name, c + Vector3.up * (y0 + height * .5f), V(along, height, .2f), turn));
            if (!pictures) return;
            var at = b.Group(name + " (bars)");
            float length = r * Mathf.Abs(b1 - b0) * Mathf.Deg2Rad;
            int n = Mathf.Max(1, Mathf.RoundToInt(length / every));
            for (int i = 0; i <= n; i++)
                Picture(at, name + " bar", T.P(Mathf.Lerp(b0, b1, i / (float)n), r, y0 + height * .5f), V(.07f, height, .07f), Bars);
            Slices(b0, b1, r - .05f, r + .05f, 4f, (c, along, across, turn, bm) =>
                Picture(at, name + " rail", c + Vector3.up * (y0 + height), V(along, .09f, .09f), Bars, turn));
        }

        // Bars in a straight line from `from` to `to` (their y is the foot), `height` tall.
        static void BarsLine(CourseBuilder b, string name, Vector3 from, Vector3 to, float height, float every = 1.2f)
        {
            Vector3 d = to - from;
            d.y = 0f;
            float length = d.magnitude;
            var turn = Quaternion.LookRotation(d / length, Vector3.up);
            Unseen(b.parent, name, (from + to) * .5f + Vector3.up * height * .5f, V(.2f, height, length), turn);
            var at = b.Group(name + " (bars)");
            int n = Mathf.Max(1, Mathf.RoundToInt(length / every));
            for (int i = 0; i <= n; i++)
                Picture(at, name + " bar", Vector3.Lerp(from, to, i / (float)n) + Vector3.up * height * .5f, V(.07f, height, .07f), Bars);
            Picture(at, name + " rail", (from + to) * .5f + Vector3.up * height, V(.09f, .09f, length), Bars, turn);
        }

        // ------------------------------------------------------------------ the floor (0) and the birdcage

        static void Grounds(CourseBuilder b)
        {
            // with an apron outside the gate. North of the board's frame the waterfall pool is sunk under it (12-21): the floor stops
            // at the pool's coping and goes on north of it only under the bank's foot and the ha-ha (the tiers stand on their own).
            Ground(b, "RM cage floor", GroundX0, GroundX1, -8f, PoolCopingZ, T.L0);
            FloorRing(b, "RM cage floor", 296f, BankEndB, PoolFaceWest + PoolCopingOut - .07f, T.CageR + 1.5f);
            FloorRing(b, "RM cage floor", T.HahaB0, T.HahaB1 + 2f, PoolFaceEast + PoolCopingOut - .07f, T.CageR + 1.5f);
            var at = b.Group("RM forecourt (pictures)");
            // The forecourt's flower beds either side of the gate, and a red carpet in.
            for (int side = -1; side <= 1; side += 2)
                Picture(at, "RM flower bed", V(side * 8.5f, .3f, 6f), V(5f, .6f, 2.4f), YardKit.Hedge);
            Picture(at, "RM red carpet", V(0f, .012f, 4.5f), V(3f, .02f, 9f), Carpet);
        }

        static void Cage(CourseBuilder b)
        {
            float gate = Mathf.Asin(3.2f / T.CageR) * Mathf.Rad2Deg;
            float exitB = T.Bearing(T.Exit) + 360f, exitHalf = 2.4f / T.CageR * Mathf.Rad2Deg, low = T.L3 - .8f;
            // The bars' colliders: all round but the gate up to just under the bridge, and above it but the bridge's door.
            BarsRing(b, "RM cage bars", 180f + gate, 540f - gate, T.CageR, 0f, low, 2.4f, false);
            BarsRing(b, "RM cage bars", 180f + gate, exitB - exitHalf, T.CageR, low, T.CageWall - low, 2.4f, false);
            BarsRing(b, "RM cage bars", exitB + exitHalf, 540f - gate, T.CageR, low, T.CageWall - low, 2.4f, false);
            var at = b.Group("RM the birdcage (pictures)");
            int posts = 140;
            for (int i = 0; i < posts; i++)
            {
                float bb = 180f + 360f * i / posts;
                if (Mathf.Abs(Mathf.DeltaAngle(bb, 180f)) < gate) continue;
                Picture(at, "RM cage bar", T.P(bb, T.CageR, T.CageWall * .5f), V(.1f, T.CageWall, .1f), Bars);
            }
            foreach (float y in new[] { 6f, 12f, T.CageWall })
                Slices(0f, 360f, T.CageR - .06f, T.CageR + .06f, 6f, (c, along, across, turn, bm) =>
                    Picture(at, "RM cage ring", c + Vector3.up * y, V(along, .16f, .16f), Bars, turn));
            // The dome: sixteen ribs from the wall's top to the crown.
            for (int m = 0; m < 16; m++)
            {
                float bb = m * 22.5f;
                Vector3 last = T.P(bb, T.CageR, T.CageWall);
                for (int s = 1; s <= 10; s++)
                {
                    float phi = s * 9f * Mathf.Deg2Rad;
                    Vector3 next = T.P(bb, T.CageR * Mathf.Cos(phi), T.CageWall + (T.CageTop - T.CageWall) * Mathf.Sin(phi));
                    Bar(at, "RM dome rib", last, next, .14f, Bars);
                    last = next;
                }
            }
            YardKit.Ball(at, "RM crown", T.P(0f, 0f, T.CageTop + .6f), 2.2f, Gold, YardKit.Solid.None);
            // The gate's arch and the bridge's door through the north bars.
            Picture(at, "RM gate arch", V(0f, 6.5f, 0f), V(7f, .6f, .6f), Gold);
            for (int side = -1; side <= 1; side += 2)
                Picture(at, "RM gate post", V(side * 3.3f, 3.25f, 0f), V(.4f, 6.5f, .4f), Gold);
            Picture(at, "RM north door's lintel", T.Exit + V(0f, 4.2f, 0f), V(4.8f, .4f, .5f), Gold);
        }

        // ------------------------------------------------------------------ ① the tigers' hill and bank (4.4)

        static void Hill(CourseBuilder b)
        {
            // The hill: one grass mesh from the lane (BankFoot, 0) up the bank to the top and out to the tiers' edge, its
            // foot and crest rounded and the whole a little uneven (T.Ground - the tigers run on the same heights). Not held;
            // hidden fills under it (always under the surface: the bumps only add) so nothing is hollow below.
            HillMesh(b, 214f, 310f, T.BankFoot - .2f, T.TierR1);
            Ring(b, "RM tigers' hill (fill)", 214f, 310f, T.HillR, T.TierR1, 0f, T.HillY - .03f, Look.NoClimb);
            for (int band = 0; band < 4; band++)
            {
                float r0 = T.BankFoot + (T.HillR - T.BankFoot) * band / 4f, top = T.Profile(r0) - .03f;
                if (top <= .05f) continue;
                Slices(214f, 310f, r0, T.HillR, 4f, (c, along, across, turn, bm) =>
                    YardKit.Box(b.parent, "RM tigers' bank (fill)", T.P(bm, (r0 + T.HillR) * .5f, top * .5f), V(along, top, T.HillR - r0), Look.NoClimb, YardKit.Solid.NoClimb, turn));
            }
            // Bars at the hill's south end, closing the komodo's pen from the bank (bearing 214).
            BarsLine(b, "RM komodo pen's north bars", T.P(214f, KomodoR0), T.P(214f, T.TierR1), T.HillY + PenBarsH);
        }

        static void HillMesh(CourseBuilder b, float b0, float b1, float r0, float r1)
        {
            const float stepB = .5f, stepR = .5f;
            int nb = Mathf.CeilToInt((b1 - b0) / stepB), nr = Mathf.CeilToInt((r1 - r0) / stepR);
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            for (int i = 0; i <= nb; i++)
                for (int j = 0; j <= nr; j++)
                {
                    float bb = Mathf.Lerp(b0, b1, i / (float)nb), rr = Mathf.Lerp(r0, r1, j / (float)nr);
                    var p = T.P(bb, rr, T.Ground(rr, bb));
                    verts.Add(p);
                    uvs.Add(new Vector2(p.x * .25f, p.z * .25f));
                }
            int Id(int i, int j) => i * (nr + 1) + j;
            for (int i = 0; i < nb; i++)
                for (int j = 0; j < nr; j++)
                {
                    tris.Add(Id(i, j)); tris.Add(Id(i, j + 1)); tris.Add(Id(i + 1, j + 1));
                    tris.Add(Id(i, j)); tris.Add(Id(i + 1, j + 1)); tris.Add(Id(i + 1, j));
                }
            // Face up: flip the winding if the first triangle points down.
            Vector3 n = Vector3.Cross(verts[tris[1]] - verts[tris[0]], verts[tris[2]] - verts[tris[0]]);
            if (n.y < 0f)
                for (int t = 0; t < tris.Count; t += 3) { int x = tris[t + 1]; tris[t + 1] = tris[t + 2]; tris[t + 2] = x; }
            // Skirts down to the floor at both ends and the outer edge, each side with its own corners: two faces on shared
            // corners give normals that cancel to nothing (NaN in the shader - the blinding white glare the user saw,
            // 12-20: "눈뽕 이거 뭐냐고"). None where the edge lies on the floor.
            void Skirt(Vector3 a, Vector3 c)
            {
                if (a.y < .02f && c.y < .02f) return;
                float run = new Vector2(c.x - a.x, c.z - a.z).magnitude;
                for (int side = 0; side < 2; side++)
                {
                    int k = verts.Count;
                    verts.Add(a); verts.Add(c); verts.Add(new Vector3(c.x, 0f, c.z)); verts.Add(new Vector3(a.x, 0f, a.z));
                    uvs.Add(new Vector2(0f, a.y * .25f)); uvs.Add(new Vector2(run * .25f, c.y * .25f));
                    uvs.Add(new Vector2(run * .25f, 0f)); uvs.Add(Vector2.zero);
                    if (side == 0) { tris.Add(k); tris.Add(k + 1); tris.Add(k + 2); tris.Add(k); tris.Add(k + 2); tris.Add(k + 3); }
                    else { tris.Add(k); tris.Add(k + 2); tris.Add(k + 1); tris.Add(k); tris.Add(k + 3); tris.Add(k + 2); }
                }
            }
            for (int j = 0; j < nr; j++) { Skirt(verts[Id(0, j)], verts[Id(0, j + 1)]); Skirt(verts[Id(nb, j)], verts[Id(nb, j + 1)]); }
            for (int i = 0; i < nb; i++) Skirt(verts[Id(i, nr)], verts[Id(i + 1, nr)]);
            var mesh = new Mesh { name = "RM tigers' hill" };
            mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            // Tangents too: the grass's normal map without them lit the hill in a blinding glare (the user 12-20: "눈뽕").
            mesh.RecalculateTangents();
            // Whatever is left degenerate (a sliver triangle) gets a plain up normal and tangent, never NaN.
            var normals = mesh.normals;
            var tangents = mesh.tangents;
            bool fixedAny = false;
            for (int i = 0; i < normals.Length; i++)
            {
                var nv = normals[i];
                if (float.IsNaN(nv.x) || float.IsNaN(nv.y) || float.IsNaN(nv.z) || nv.sqrMagnitude < .5f) { normals[i] = Vector3.up; fixedAny = true; }
                var t = tangents[i];
                if (float.IsNaN(t.x) || float.IsNaN(t.y) || float.IsNaN(t.z) || float.IsNaN(t.w) || new Vector3(t.x, t.y, t.z).sqrMagnitude < .5f) { tangents[i] = new Vector4(1f, 0f, 0f, 1f); fixedAny = true; }
            }
            if (fixedAny) { mesh.normals = normals; mesh.tangents = tangents; }
            mesh.RecalculateBounds();
            var go = new GameObject("RM tigers' hill");
            go.transform.SetParent(b.parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = Grass;
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
            go.AddComponent<NoClimbSurface>();
            go.AddComponent<CourseFloor>();
        }

        // ------------------------------------------------------------------ ② the chess pit (0)

        static void Pit(CourseBuilder b)
        {
            var at = b.Group("RM chess board (pictures)");
            for (int c = 0; c < 8; c++)
                for (int r = 0; r < 8; r++)
                {
                    var sq = new Vector2Int(c, r);
                    Picture(at, "RM board square", T.SquareCentre(sq) + V(0f, .012f, 0f), V(T.Sq - .04f, .02f, T.Sq - .04f), T.LightSquare(sq) ? BoardLight : BoardDark);
                }
            Picture(at, "RM board's frame", V(0f, .006f, (T.BoardZ0 + T.BoardZ1) * .5f), V(T.BoardX1 - T.BoardX0 + 1.2f, .01f, T.BoardZ1 - T.BoardZ0 + 1.2f), Wood);

            // The rail (1.2 m bars) round the pit: along the lane and the forecourt at RailR with the one gate (GateB), out
            // to the bank's foot and along it, and across the ha-ha's mouth (the giraffes' pen has a floor wall there now).
            float gateHalf = 1.5f / T.RailR * Mathf.Rad2Deg;
            BarsRing(b, "RM pit rail", 160f, T.GateB - gateHalf, T.RailR, 0f, RailH);
            BarsRing(b, "RM pit rail", T.GateB + gateHalf, 270f, T.RailR, 0f, RailH);
            BarsLine(b, "RM pit rail", T.P(270f, T.RailR), T.P(270f, T.BankFoot), RailH);
            BarsRing(b, "RM pit rail", 270f, 310f, T.BankFoot, 0f, RailH);
            BarsRing(b, "RM pit rail", T.HahaB0, T.HahaB1, T.TierR0 - .15f, 0f, RailH);
            BarsLine(b, "RM pit rail", T.P(160f, T.RailR), T.P(160f, T.TierR0), RailH);
            var gate = b.Group("RM pit gate (pictures)");
            for (int side = -1; side <= 1; side += 2)
                Picture(gate, "RM pit gate post", T.P(T.GateB + side * gateHalf, T.RailR, 1.4f), V(.3f, 2.8f, .3f), Gold);
            Picture(gate, "RM pit gate arch", T.P(T.GateB, T.RailR, 2.9f), V(.3f, .3f, 3.4f), Gold, Quaternion.Euler(0f, T.GateB - 90f, 0f));

            Paddock(b);
            NorthPool(b);
        }

        // Where the waterfall pool's south face (PoolFaceZ) meets its west face (-1, under the bank's rail) or east (+1, the ha-ha's).
        public static float PoolRimX(int side) => RingX(PoolFaceZ, side < 0 ? PoolFaceWest : PoolFaceEast, side);

        // Where the line z crosses the circle of radius r round the cage's middle, on the west (-1) or east (+1) side.
        static float RingX(float z, float r, int side) => side * Mathf.Sqrt(Mathf.Max(0f, r * r - (z - T.CZ) * (z - T.CZ)));

        // The elephants' paddock: the board fenced (1.2 m bars) with a gate mid-west (in from the pit's gate) and mid-east
        // (out to the wall elephant); its north and south fences run on to the pit's walls, so the only way east is across
        // the board. North of it the waterfall pool, south of it a yard nobody reaches.
        static void Paddock(CourseBuilder b)
        {
            float z0 = T.BoardZ0, z1 = T.BoardZ1, g0 = T.CZ - T.GateHalf, g1 = T.CZ + T.GateHalf;
            BarsLine(b, "RM paddock fence", V(RingX(z1, T.BankFoot, -1), 0f, z1), V(RingX(z1, T.TierR0, 1), 0f, z1), RailH);
            BarsLine(b, "RM paddock fence", V(RingX(z0, T.RailR, -1), 0f, z0), V(RingX(z0, T.TierR0, 1), 0f, z0), RailH);
            foreach (float x in new[] { T.BoardX0, T.BoardX1 })
            {
                BarsLine(b, "RM paddock fence", V(x, 0f, z0), V(x, 0f, g0), RailH);
                BarsLine(b, "RM paddock fence", V(x, 0f, g1), V(x, 0f, z1), RailH);
            }
            var gates = b.Group("RM paddock gates (pictures)");
            foreach (float x in new[] { T.BoardX0, T.BoardX1 })
            {
                foreach (float z in new[] { g0, g1 })
                    Picture(gates, "RM paddock gate post", V(x, 1.4f, z), V(.35f, 2.8f, .35f), Gold);
                Picture(gates, "RM paddock gate arch", V(x, 2.9f, T.CZ), V(.3f, .3f, 2f * T.GateHalf + .4f), Gold);
            }
        }

        // The waterfall pool: the pit north of the paddock, sunk a step under its floor (12-21, the constants' note): the coping
        // and walls round its south, west and east rims, the bank's end and the tiers' faces going on down into it to the north,
        // its floor (all solid: nothing falls under the pit's floor), its water (the picture here, what it does in Course), the
        // crocodiles' pond spilling over its inner lip in a sheet down to it, and a heap of rocks in each end.
        static void NorthPool(CourseBuilder b)
        {
            var pool = b.Group("RM waterfall pool");
            Block(b, "RM waterfall pool's coping", PoolRimX(-1) - .6f, PoolRimX(1) + .7f, NorthPoolFloor, PoolCopingTop, PoolCopingZ, PoolFaceZ);
            WallRing(b, "RM waterfall pool's coping", 298f, BankEndB, PoolFaceWest, PoolFaceWest + PoolCopingOut, NorthPoolFloor, PoolCopingTop);
            WallRing(b, "RM waterfall pool's coping", T.HahaB0, 62f, PoolFaceEast, PoolFaceEast + PoolCopingOut, NorthPoolFloor, PoolCopingTop);
            YardKit.Box(b.parent, "RM waterfall pool's wall", T.P(BankEndB - .5f, (PoolFaceWest + PoolFaceNorth) * .5f, (NorthPoolFloor + T.L0) * .5f),
                V(.6f, T.L0 - NorthPoolFloor, PoolFaceNorth - PoolFaceWest + .3f), Look.NoClimb, YardKit.Solid.NoClimb, Quaternion.Euler(0f, BankEndB, 0f));
            WallRing(b, "RM waterfall pool's wall", BankEndB - 360f, T.HahaB0, PoolFaceNorth, PoolFaceNorth + .5f, NorthPoolFloor, T.L0);
            Block(b, "RM waterfall pool's floor", PoolRimX(-1) - .8f, PoolRimX(1) + .9f, NorthPoolFloor - 1f, NorthPoolFloor, PoolCopingZ, NorthPoolZ1 + .6f);
            Picture(pool, "RM waterfall pool's water", V((NorthPoolX0 + NorthPoolX1) * .5f, WaterfallY - .01f, (NorthPoolZ0 + NorthPoolZ1) * .5f), V(NorthPoolX1 - NorthPoolX0, .02f, NorthPoolZ1 - NorthPoolZ0), YardKit.Water);
            // the rocks: from the pool's floor up to the walkway's height (under the coping's top)
            float rocksY = (NorthPoolFloor + T.L0) * .5f, rocksH = T.L0 - NorthPoolFloor;
            Picture(pool, "RM waterfall pool's rocks", V(-25.7f, rocksY, 75f), V(2.6f, rocksH, 2.8f), Rock, Quaternion.Euler(0f, 35f, 0f));
            Picture(pool, "RM waterfall pool's rocks", V(28.9f, rocksY, 73.6f), V(2.2f, rocksH, 2.8f), Rock, Quaternion.Euler(0f, -30f, 0f));
            Slices(T.PoolB0, T.PoolB1, T.TierR0 - .12f, T.TierR0 - .08f, 4f, (c, along, across, turn, bm) =>
                Picture(pool, "RM waterfall", c + Vector3.up * ((T.PoolWater + WaterfallY) * .5f), V(along, T.PoolWater - WaterfallY, .04f), YardKit.Waterfall, turn));
        }

        // ------------------------------------------------------------------ the east (4.4) and north-east (8.8) tiers

        static void Tiers(CourseBuilder b)
        {
            Ring(b, "RM east tier", T.HahaB1, 142f, T.TierR0, T.TierR1, 0f, T.L1);
            // The hay store closes the tier's south part, which the way does not use.
            Ring(b, "RM hay store", HayStoreB, 142f, T.TierR0, T.TierR1, T.L1, T.L1 + 2.8f, Hay);
            // The hay rack on the tier's pit wall where the wall elephant eats.
            var rack = b.Group("RM hay rack (pictures)");
            Picture(rack, "RM hay rack", T.P(82f, T.TierR0 - .25f, 3.4f), V(.5f, 1.4f, 3.2f), Wood, Quaternion.Euler(0f, 82f, 0f));
            Picture(rack, "RM hay", T.P(82f, T.TierR0 - .35f, 3.6f), V(.5f, .9f, 2.9f), Hay, Quaternion.Euler(0f, 82f, 0f));
            Ring(b, "RM north-east tier", T.PenB1, T.HahaB0, T.TierR0, T.TierR1, 0f, T.L2);
        }

        // ------------------------------------------------------------------ the north tier (8.8): beach, pool, chess table

        static void NorthTier(CourseBuilder b)
        {
            Ring(b, "RM beach", T.BeachB0, T.BeachB1, T.TierR0, T.TierR1, 0f, T.L2, Sand);
            // The giraffes' pen between the beach and the north-east tier: its floor 3.2 up (straw; it ends a run: Course),
            // its wall to the pit under it.
            Ring(b, "RM giraffe pen's floor", T.PenB0, T.PenB1, T.TierR0, T.TierR1, 0f, T.PenFloor, Hay);
            // The crocodiles' pond: its floor 3.2 m under the tier, water 1 m under it, across the tier's whole width; its
            // inner lip is under the water (nobody walks round on it) and the water spills over it. The C bridge: Bridge.
            Ring(b, "RM pond's bed", T.PoolB0, T.PoolB1, T.TierR0, T.TierR1, 0f, T.PoolFloor);
            Slices(T.PoolB0, T.PoolB1, T.TierR0, T.TierR0 + .4f, 4f, (c, along, across, turn, bm) =>
                YardKit.Box(b.parent, "RM pond's lip", c + Vector3.up * ((T.PoolFloor + T.PoolWater - .5f) * .5f), V(along, T.PoolWater - .5f - T.PoolFloor, across), Look.NoClimb, YardKit.Solid.NoClimb, turn));
            var water = b.Group("RM pond's water (pictures)");
            Slices(T.PoolB0, T.PoolB1, T.TierR0, T.TierR1, 4f, (c, along, across, turn, bm) =>
                Picture(water, "RM pond's water", c + Vector3.up * (T.PoolWater - .01f), V(along, .02f, across), YardKit.Water, turn));
            // The orangutans' chess table: the plate (8.8) and three steps 1.1 m up each (the risers are not held, over a
            // jump), across the tier's whole width; and the tier on west of it under the observatory.
            Ring(b, "RM orangutans' plate", T.StepB1[0], T.StepB0[0], T.TierR0, T.TierR1, 0f, T.StepY[0], BoardLight);
            for (int k = 1; k < T.Orangs; k++)
                Ring(b, "RM orangutans' step " + k, T.StepB1[k], T.StepB0[k], T.TierR0, T.TierR1, 0f, T.StepY[k], k % 2 == 1 ? BoardDark : BoardLight);
            Ring(b, "RM north tier (under the observatory)", -50f, T.StepB1[T.Orangs - 1], T.TierR0, T.TierR1, 0f, T.L2);
        }

        // ------------------------------------------------------------------ the golden observatory (13.2) and its bridge out

        static void Observatory(CourseBuilder b)
        {
            var o = T.Observatory;
            var baseGo = YardKit.Cylinder(b.parent, "RM observatory's base", V(o.x, T.L3 * .5f, o.z), Vector3.up, T.ObsBaseR * 2f, T.L3, Look.NoClimb, YardKit.Solid.NoClimb);
            baseGo.AddComponent<CourseFloor>();
            YardKit.Cylinder(b.parent, "RM observatory's floor", V(o.x, T.L3 + .005f, o.z), Vector3.up, T.ObsBaseR * 2f - .05f, .02f, Gold, YardKit.Solid.None);
            var at = b.Group("RM the golden pavilion (pictures)");
            for (int i = 0; i < 8; i++)
            {
                float a = i * 45f + 22.5f;
                if (Mathf.Abs(Mathf.DeltaAngle(a, 0f)) < 30f) continue;   // the north side open to the bridge
                Vector3 p = o + Quaternion.Euler(0f, a, 0f) * V(0f, 0f, T.ObsDeckR - .3f);
                Picture(at, "RM pavilion pillar", V(p.x, (T.L3 + 19.5f) * .5f, p.z), V(.35f, 19.5f - T.L3, .35f), Gold);
            }
            YardKit.Cylinder(at, "RM pavilion's ring", V(o.x, 19.7f, o.z), Vector3.up, T.ObsDeckR * 2f + .4f, .4f, Gold, YardKit.Solid.None);
            YardKit.Cone(at, "RM pavilion's dome", V(o.x, 19.9f, o.z), T.ObsDeckR * 2f + .6f, T.ObsTop - 19.9f + 1.5f, Gold);
            YardKit.Ball(at, "RM pavilion's finial", V(o.x, T.ObsTop + 2.2f, o.z), 1.2f, Gold, YardKit.Solid.None);
            Bar(at, "RM great telescope", V(o.x + 1.5f, T.L3 + 1.2f, o.z - 1.5f), V(o.x - .5f, T.L3 + 5.5f, o.z + .8f), .7f, Gold);
            // The bridge out through the north bars (railings not held).
            float x0 = T.Exit.x - ObsBridgeHalf, x1 = T.Exit.x + ObsBridgeHalf;
            Deck(b, "RM observatory bridge", x0, x1, ObsBridgeZ0, T.Exit.z + .2f, T.L3, .5f);
            Block(b, "RM observatory bridge's west railing", x0 - .15f, x0, T.L3, T.L3 + RailH, ObsBridgeZ0 + .8f, T.Exit.z + .2f);
            Block(b, "RM observatory bridge's east railing", x1, x1 + .15f, T.L3, T.L3 + RailH, ObsBridgeZ0 + .8f, T.Exit.z + .2f);
        }

        // ------------------------------------------------------------------ the spare pens (camel, komodo) behind bars

        static void Pens(CourseBuilder b)
        {
            BarsRing(b, "RM camel pen bars", 142f, 160f, T.TierR0, 0f, PenBarsH);
            BarsLine(b, "RM camel pen bars", T.P(160f, T.TierR0), T.P(160f, T.TierR1), PenBarsH);
            // Grey box: the komodo's pen 198 .. 214 from the bank's foot (the layout's 196 .. 214 from 36 clipped the way's corner in).
            BarsRing(b, "RM komodo pen bars", KomodoB0, 214f, KomodoR0, 0f, PenBarsH);
            BarsLine(b, "RM komodo pen bars", T.P(KomodoB0, KomodoR0), T.P(KomodoB0, T.TierR1), PenBarsH);
            var at = b.Group("RM spare pens' animals (pictures)");
            Vector3 camel = T.P(151f, 45f);
            Picture(at, "RM camel", camel + V(0f, 2.2f, 0f), V(1.4f, 1.6f, 3.4f), Camel, Quaternion.Euler(0f, 60f, 0f));
            Picture(at, "RM camel's hump", camel + V(0f, 3.2f, 0f), V(1.1f, .8f, 1.2f), Camel, Quaternion.Euler(0f, 60f, 0f));
            Picture(at, "RM camel's neck", camel + V(1.5f, 3.3f, .9f), V(.6f, 1.8f, .6f), Camel);
            Vector3 komodo = T.P(206f, 45f);
            Picture(at, "RM komodo", komodo + V(0f, .35f, 0f), V(.9f, .7f, 3.4f), Komodo, Quaternion.Euler(0f, 120f, 0f));
        }
    }
}
