using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;
using R = ChessFight.Network.RoyalWardrobeRules;

namespace ChessFight.PawnRush
{
    // What stops a pawn at the trimmings of the king's robe on the ironing board (R1154, 12-27; the user, who had walked into
    // them at the board's end: "그럼 그 부분에도 충돌 판정 넣어줘"). The model robe_trim (ArtSource/PawnRush/RoyalWardrobe/join/
    // robe.py: the ermine collar, the two sleeves over the board's sides, the gold buttons, the roll of fur along the edge)
    // stands up to 1.35 m over the board, and stands out over its narrowing nose; it had no collider at all. Three unseen solids:
    //   the bulk   collar, sleeves, cuffs and buttons: a surface over BulkRows, the model's own heights read off it every
    //              BulkStep; down to the board, or a sleeve's thickness where there is no board under it
    //   the fur    a low roll along the garment's edge (robe.py's outline and its roll, a hop high)
    //   the cloth  the floor under the robe's round corners, where they lie past the nose's slanting sides
    // The slot between the sleeves and the fur is filled (BulkHeights): a pawn got stuck in it.
    // Left out: the button in the north iron's lane (the iron's sole goes over it: a pawn would be crushed between them). The
    // neck of the collar is filled BulkNeck high, so that nobody drops into a hole they can hardly jump out of.
    // If robe.py's shapes change, these change with them.
    public static partial class RoyalWardrobeBuilder
    {
        public static partial class Names
        {
            public const string RobeBulk = "RW robe trim (collar and sleeves)", RobeFur = "RW robe trim (fur)", RobeCloth = "RW robe trim (cloth past the board)";
        }

        // Row 0 lies at BulkZ0, a column's x is BulkStep * (column - half the columns); a character is a height over the board,
        // BulkLow and BulkUnit a step in BulkCode ('.': nothing there).
        const float BulkStep = .3f, BulkZ0 = 156.3f, BulkLow = -1.12f, BulkUnit = .04f, SleeveThick = .85f;
        const string BulkCode = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz+-";
        static readonly string[] BulkRows =
        {
            "..45654.................................................................45654..",   // 156.3
            ".2578753...............................................................3578752.",   // 156.6
            "01245322...............................................................22354210",   // 156.9
            ".0000000...............................................................0000000.",   // 157.2
            ".6AB3BD9...............................................................9DB3BA6.",   // 157.5
            ".BGIKLKH...............................................................HKLKIGB.",   // 157.8
            "..KOQQPM...........................jlommk..............................MPQQOK..",   // 158.1
            "..PSUUUR...........................jlpomk..............................RUUUSP..",   // 158.4
            "..RWYYYW...........................jnplnk..............................WYYYWR..",   // 158.7
            "..VaccbZ.........................dehkmnkjfd............................ZbccaV..",   // 159.0
            "..Zdghfd.......................defhijmkkihged..........................dfhgdZ..",   // 159.3
            "..bfjkjh......................degijjkjkjkjjhfd.........................hjkjfb..",   // 159.6
            "...imoolj....................cehjkkkjnnjjkkjigd.......................jloomi...",   // 159.9
            "...loqrqnn...................dgjllkhijiigjlljheb.....................nnqrqol...",   // 160.2
            "...nqsuusrr................Zaehkllifbbbbchllkjfc.YYZ................rrsuusqn...",   // 160.5
            "....quwwwuuts...........cdcccehklkgbaaaaaejlljgdZZbccdc...........stuuwwwuq....",   // 160.8
            "....quxyyxxwus.......effffffdefklkgbaaaaacjlljhdcbdffffffe.......suwxxyyxuq....",   // 161.1
            ".....swyzzzywurpnlkjihiiijhfffgkmlicaaaabgkmljgefeffhjiiihijklnpruwyzzzyws.....",   // 161.4
            ".....rtyzzzzxvtrpnmlmmmlkjihighjlmkhebbcgjmmkighgiihijklmmmlmnprtvxzzzzytr.....",   // 161.7
            "......suxyyyxvusrqppoonmlkklljijkmmljihjkmmljgeiikllkklmnooppqrsuvxyyyxus......",   // 162.0
            ".......tuvwwwvvutsrqponnnmmlkjggiklmllllmlkjhfdehkllmmnnnopqrstuvvwwwvut.......",   // 162.3
            ".........stuuuuttsrqpoonmlkjhf.efhjjkkkkkjigec...fhjklmnoopqrsttuuuuts.........",   // 162.6
            "..........qrrrrrqqpnnmllkig.....defghhhhgffd........gikllmnnpqqrrrrrq..........",   // 162.9
            ".............nnnoonlkji...........cddeeedc..............ijklnoonnn.............",   // 163.2
            "...............................................................................",   // 163.5
        };

        // robe.py's garment: its half width, its near and far edge, its corners' radii.
        const float RobeHalf = 8.95f, RobeZ0 = 140.75f, RobeZ1 = 163.6f, RobeNear = 3.4f, RobeFar = 4.6f;
        // Across the roll of fur, from outside the garment inward (x) and up (y): drawn .46 either side and .56 high, but walked
        // over on a gentler slope, or whoever comes up to it without a jump stands before it. FurSteep: its outer side where
        // there is no board to lay a slope on.
        static readonly Vector2[] FurProfile = { new Vector2(.95f, -.04f), new Vector2(.5f, .27f), new Vector2(.2f, .47f), new Vector2(0f, .53f), new Vector2(-.2f, .47f), new Vector2(-.5f, .27f), new Vector2(-.95f, -.04f) };
        static readonly Vector2[] FurSteep = { new Vector2(.46f, -.04f), new Vector2(.42f, .24f) };
        const float FurStep = .5f;

        static void RobeTrim(CourseBuilder b)
        {
            RobeBulk(b);
            RobeFur(b);
        }

        static void RobeBulk(CourseBuilder b)
        {
            int rows = BulkRows.Length, cols = BulkRows[0].Length;
            float y = F(R.BoardY);
            var top = new List<Vector3>();
            var foot = new List<Vector3>();
            var at = new int[rows, cols];
            var high = BulkHeights(rows, cols);
            for (int r = 0; r < rows; r++)
                for (int c = 0; c < cols; c++)
                {
                    float h = high[r, c], x = BulkStep * (c - cols / 2), z = BulkZ0 + BulkStep * r;
                    at[r, c] = float.IsNaN(h) ? -1 : top.Count;
                    if (float.IsNaN(h)) continue;
                    bool board = Mathf.Abs(x) < R.BoardHalfAt(z);
                    top.Add(V(x, y + h, z));
                    foot.Add(V(x, y + (board ? Mathf.Min(-.02f, h - .02f) : h - SleeveThick), z));
                }
            var faces = new List<int>();
            for (int r = 0; r + 1 < rows; r++)
                for (int c = 0; c + 1 < cols; c++)
                {
                    // The square's corners in turn, clockwise from above; three of them make a corner of the shape's edge.
                    var q = new List<int>();
                    foreach (int i in new[] { at[r, c], at[r + 1, c], at[r + 1, c + 1], at[r, c + 1] })
                        if (i >= 0) q.Add(i);
                    for (int i = 1; i + 1 < q.Count; i++) faces.AddRange(new[] { q[0], q[i], q[i + 1] });
                }
            Closed(b, Names.RobeBulk, top, foot, faces);
        }

        // The heights of BulkRows over the board (NaN: nothing there), with a slope laid before the rims that stand on it: the
        // collar's is a lip of half a metre, which stopped whoever walked up to it without a jump (the bots stood there for up
        // to 40 s). RampRings rings of points round it, each RampDrop lower - not in the north iron's lane, nor past the
        // elbows (within them since 12-27: the slope ended there in a step nobody saw, which stopped whoever only walked).
        static float[,] BulkHeights(int rows, int cols)
        {
            var high = new float[rows, cols];
            for (int r = 0; r < rows; r++)
                for (int c = 0; c < cols; c++)
                {
                    int code = BulkCode.IndexOf(BulkRows[r][c]);
                    high[r, c] = code < 0 ? float.NaN : BulkLow + BulkUnit * code;
                }
            for (int ring = 0; ring < RampRings; ring++)
            {
                var was = (float[,])high.Clone();
                for (int r = 0; r < rows; r++)
                    for (int c = 0; c < cols; c++)
                    {
                        float x = BulkStep * (c - cols / 2), z = BulkZ0 + BulkStep * r, best = 0f;
                        if (!float.IsNaN(was[r, c]) || Mathf.Abs(x) > RampHalf || z < RampZ0) continue;
                        for (int i = Mathf.Max(0, r - 1); i <= Mathf.Min(rows - 1, r + 1); i++)
                            for (int j = Mathf.Max(0, c - 1); j <= Mathf.Min(cols - 1, c + 1); j++)
                                if (!float.IsNaN(was[i, j])) best = Mathf.Max(best, was[i, j] - RampDrop * (i != r && j != c ? 1.4f : 1f));
                        if (best > .02f) high[r, c] = best;
                    }
            }
            // The slot between either sleeve and the fur on the board's edge, a hand to two feet wide (12-27): whoever pushed
            // back to the board from the sleeve stood in it before the fur, or dropped through it beside the cuff. It is filled
            // up to the fur's top. The cuff hangs a metre under the board, more than a jump: a slope of SlotRise a metre
            // begins on the cuff itself there. At 1.6 the feet found no hold on it, and whoever pushed straight at the board
            // slid back for good; at .8 one walks up.
            for (int r = 0; r < rows; r++)
                for (int side = -1; side <= 1; side += 2)
                {
                    float z = BulkZ0 + BulkStep * r, edge = RobeHalfAt(z);
                    int c = side < 0 ? 0 : cols - 1;
                    while (c != cols / 2 && float.IsNaN(high[r, c])) c -= side;
                    while (c != cols / 2 && !float.IsNaN(high[r, c - side])) c -= side;
                    float from = BulkStep * Mathf.Abs(c - cols / 2), low = high[r, c];
                    if (from < edge) continue;
                    for (c -= side; BulkStep * Mathf.Abs(c - cols / 2) > edge - .1f; c -= side)
                        high[r, c] = Mathf.Lerp(low, SlotTop, (from - BulkStep * Mathf.Abs(c - cols / 2)) / (from - edge - .05f));
                    for (c += side; c >= 0 && c < cols && !float.IsNaN(high[r, c]); c += side)
                        high[r, c] = Mathf.Max(high[r, c], SlotTop - SlotRise * (BulkStep * Mathf.Abs(c - cols / 2) - edge - .05f));
                }
            return high;
        }

        const float SlotTop = .47f, SlotRise = .8f;

        // How far the garment reaches either side of the middle line at z, its long sides' waves left out (RobeEdge).
        static float RobeHalfAt(float z)
        {
            float past = z - (RobeZ1 - RobeFar);
            return past <= 0f ? RobeHalf : RobeHalf - RobeFar + Mathf.Sqrt(Mathf.Max(0f, RobeFar * RobeFar - past * past));
        }

        const int RampRings = 3;
        const float RampDrop = .2f, RampHalf = 8.8f, RampZ0 = 158f;

        // The garment's edge as robe.py lays it out, from the middle of its near side to the east and once round: points (x, z).
        // `inward`: which way the garment lies.
        static List<Vector2> RobeEdge(out List<Vector2> inward)
        {
            var q = new List<Vector2> { new Vector2(0f, RobeZ0) };
            void Turn(float cx, float cz, float r, float from)
            {
                for (int i = 0; i <= 24; i++)
                {
                    float a = from + Mathf.PI * .5f * i / 24f;
                    q.Add(new Vector2(cx + r * Mathf.Cos(a), cz + r * Mathf.Sin(a)));
                }
            }
            Turn(RobeHalf - RobeNear, RobeZ0 + RobeNear, RobeNear, -Mathf.PI * .5f);
            Turn(RobeHalf - RobeFar, RobeZ1 - RobeFar, RobeFar, 0f);
            Turn(-RobeHalf + RobeFar, RobeZ1 - RobeFar, RobeFar, Mathf.PI * .5f);
            Turn(-RobeHalf + RobeNear, RobeZ0 + RobeNear, RobeNear, Mathf.PI);
            q.Add(q[0]);
            float whole = 0f;
            for (int i = 1; i < q.Count; i++) whole += (q[i] - q[i - 1]).magnitude;
            int n = Mathf.RoundToInt(whole / FurStep), leg = 1;
            float step = whole / n, gone = 0f, k = 2f * Mathf.PI / whole;
            var edge = new List<Vector2>();
            inward = new List<Vector2>();
            for (int i = 0; i < n; i++)
            {
                float s = step * i;
                while (leg < q.Count - 1 && gone + (q[leg] - q[leg - 1]).magnitude < s) { gone += (q[leg] - q[leg - 1]).magnitude; leg++; }
                Vector2 along = (q[leg] - q[leg - 1]).normalized, inside = new Vector2(-along.y, along.x);
                // Its long sides wave a little.
                edge.Add(q[leg - 1] + along * (s - gone) + inside * (.10f * Mathf.Sin(9f * k * s + .7f) + .07f * Mathf.Sin(16f * k * s + 2.1f)));
            }
            for (int i = 0; i < n; i++)
            {
                var along = (edge[(i + 1) % n] - edge[(i + n - 1) % n]).normalized;
                inward.Add(new Vector2(-along.y, along.x));
            }
            return edge;
        }

        static void RobeFur(CourseBuilder b)
        {
            float y = F(R.BoardY);
            var edge = RobeEdge(out var inward);
            int n = edge.Count, m = FurProfile.Length;
            var points = new List<Vector3>();
            var faces = new List<int>();
            for (int i = 0; i < n; i++)
            {
                var rim = edge[i] - inward[i] * FurProfile[0].x;
                bool board = Mathf.Abs(rim.x) < R.BoardHalfAt(rim.y) && rim.y > R.BoardZ0 && rim.y < R.BoardZ1;
                for (int j = 0; j < m; j++)
                {
                    var p = !board && j < FurSteep.Length ? FurSteep[j] : FurProfile[j];
                    var at = edge[i] - inward[i] * p.x;
                    points.Add(V(at.x, y + p.y, at.y));
                }
            }
            // Round the roll, its flat foot too.
            for (int i = 0; i < n; i++)
                for (int j = 0; j < m; j++)
                {
                    int a = i * m + j, c = i * m + (j + 1) % m, d = (i + 1) % n * m + j, e = (i + 1) % n * m + (j + 1) % m;
                    faces.AddRange(new[] { a, c, e, a, e, d });
                }
            Unseen(b, Names.RobeFur, points, faces, false);

            // The cloth past the nose's sides: the far end of the garment as one flat slab, level with the board.
            var outline = new List<Vector2>();
            for (int i = 0; i < n; i++)
                if (edge[i].y > R.NoseZ0 - 1) outline.Add(edge[i]);
            points = new List<Vector3>();
            faces = new List<int>();
            foreach (var p in outline)
            {
                points.Add(V(p.x, y - .005f, p.y));
                points.Add(V(p.x, y - .25f, p.y));
            }
            for (int i = 1; i + 1 < outline.Count; i++) faces.AddRange(new[] { 0, 2 * i + 2, 2 * i });
            Unseen(b, Names.RobeCloth, points, faces, true);
        }

        // A solid between a surface seen from above and what lies under each of its points, with walls round its edge.
        static void Closed(CourseBuilder b, string name, List<Vector3> top, List<Vector3> foot, List<int> faces)
        {
            int n = top.Count;
            var points = new List<Vector3>(top);
            points.AddRange(foot);
            var all = new List<int>(faces);
            var sides = new HashSet<(int, int)>();
            for (int i = 0; i < faces.Count; i += 3)
            {
                all.AddRange(new[] { faces[i] + n, faces[i + 2] + n, faces[i + 1] + n });
                for (int k = 0; k < 3; k++) sides.Add((faces[i + k], faces[i + (k + 1) % 3]));
            }
            foreach (var (a, c) in sides)
                if (!sides.Contains((c, a))) all.AddRange(new[] { a, a + n, c + n, a, c + n, c });
            Unseen(b, name, points, all, false);
        }

        // A mesh pawns meet and nobody sees: the robe's model is what is drawn there.
        static void Unseen(CourseBuilder b, string name, List<Vector3> points, List<int> faces, bool convex)
        {
            var mesh = new Mesh { name = name };
            mesh.SetVertices(points);
            mesh.SetTriangles(faces, 0);
            mesh.RecalculateBounds();
            var go = Root(b, name, Vector3.zero).gameObject;
            var collider = go.AddComponent<MeshCollider>();
            collider.convex = convex;
            collider.sharedMesh = mesh;
            Walkable(go, true);
        }
    }
}
