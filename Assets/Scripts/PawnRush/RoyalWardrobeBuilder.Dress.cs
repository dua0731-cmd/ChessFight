using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using R = ChessFight.Network.RoyalWardrobeRules;

namespace ChessFight.PawnRush
{
    // The gown on the ironing board (R1064; the user, 12-14: the three irons are good, but "그 아래에 드레스라든지 아니면
    // 예복이라든지 세 개의 다리미가 어떤 거를 다림질하고 있는지를 보여주기 위한 의상 같은 게 깔려있는 모습이 좋을 것 같은데" →
    // "네, 드레스로"). Before it the dress was five grey lines drawn on the board. Now a ball gown lies there to be pressed:
    //   its bodice     on the board's nose, as a shirt's shoulders go over a real board's narrow end: a pointed waist, buttons
    //                  down its front, a scooped neckline edged in lace, puffed sleeves spread either side;
    //   its skirt      over the whole field (the wrinkles stand in it: they are its folds, RidgeFold), gathered from the
    //                  waist in pleats, two flounces across it, an embroidered crown between them, lace at its hem, and it
    //                  hangs DrapeLong down both open sides of the board.
    // Pictures only, in the grey box's two greys: the cloth Grey, its trimmings Deep. Two meshes (Sheet). Nothing of it stands
    // higher over the board than TrimTop, under an iron's sole (IronLift): the irons pass over it, nobody's feet sink into it,
    // and a pressed wrinkle (RidgeSink) sinks under it. The course is as it was.
    public static partial class RoyalWardrobeBuilder
    {
        public static partial class Names
        {
            public const string Dress = "RW dress", DressCloth = "RW dress cloth", DressTrim = "RW dress trim", DressSeams = "RW dress seams", RidgeFold = "RW ridge fold";
        }

        // Over the board: the cloth from ClothLow to ClothTop, the trimmings up to TrimTop (lace, the waist, buttons, the crown)
        // or LineTop (seams and pleats - lower, so where a pleat crosses a flounce neither flickers through the other).
        public const float ClothLow = .002f, ClothTop = .012f, TrimLow = .008f, LineTop = .02f, TrimTop = .024f;
        // How far the skirt hangs down the board's open sides.
        public const float DrapeLong = 2.4f;

        static Mesh foldMesh;

        static void Dress(CourseBuilder b)
        {
            float y = F(R.BoardY), half = F(R.BoardHalf), nose = F(R.NoseZ0);
            var cloth = new Sheet(y + ClothLow, y + ClothTop);
            var trim = new Sheet(y + TrimLow, y + TrimTop);
            var lines = new Sheet(y + TrimLow, y + LineTop);

            // Where it lies: the hem a metre into the south strip; the skirt's top just past the last row of wrinkles at the
            // board's sides; the waist (its sides, its point at the front) and the bodice on the nose.
            float hem = F(R.FieldZ0) - 1f, skirtTop = F(R.RidgeZ(R.RidgeRows - 1) + R.RidgeThick / 2) + .1f;
            float waistSide = nose - .9f, waistPoint = nose - 1.5f, waistHalf = 3.6f, bust = nose + 1.9f, bustHalf = 4.2f;
            float WaistAt(float x) => waistPoint + (waistSide - waistPoint) * Mathf.Min(1f, Mathf.Abs(x) / waistHalf);

            // ---- the skirt: the field from side to side, up to the waist's line either side of the point.
            cloth.Flat(P(-half, hem), P(half, hem), P(half, waistPoint), P(-half, waistPoint));
            foreach (int s in Sides)
                cloth.Flat(P(s * half, waistPoint), P(0f, waistPoint), P(s * waistHalf, waistSide), P(s * half, skirtTop));
            // Gathered at the waist: pleats fanning out to the hem.
            foreach (int s in Sides)
                foreach (var (atWaist, atHem) in new[] { (.9f, 2.6f), (2.2f, 5.4f), (3.3f, 8f) })
                    lines.Line(P(s * atWaist, WaistAt(atWaist) - .05f), P(s * atHem, hem + .45f), .1f);
            // Lace at the hem, two flounces between the rows of wrinkles, the embroidered crown between them.
            trim.Flat(P(-half, hem), P(half, hem), P(half, hem + .45f), P(-half, hem + .45f));
            Scallops(trim, -half, half, hem, .42f, 20);
            foreach (int row in new[] { 0, 2 })
            {
                float z = F(R.RidgeZ(row) + R.RidgeZ(row + 1)) * .5f;
                trim.Flat(P(-half, z), P(half, z), P(half, z + .16f), P(-half, z + .16f));
                Scallops(trim, -half, half, z, .3f, 24);
            }
            Crown(trim, F(R.RidgeZ(1) + R.RidgeZ(2)) * .5f);

            // ---- the bodice: a pointed waist, then up over the nose to the shoulders and the scooped neckline.
            cloth.Flat(P(-waistHalf, waistSide), P(0f, waistPoint), P(waistHalf, waistSide), P(bustHalf, bust), P(-bustHalf, bust));
            float[] xs = { -4.4f, -2.4f, -1.7f, -.9f, 0f, .9f, 1.7f, 2.4f, 4.4f };
            float[] tops = { 2.7f, 3.1f, 2.6f, 2.25f, 2.1f, 2.25f, 2.6f, 3.1f, 2.7f };
            for (int i = 0; i + 1 < xs.Length; i++)
            {
                float x0 = xs[i], x1 = xs[i + 1];
                cloth.Flat(P(Mathf.Clamp(x0, -bustHalf, bustHalf), bust), P(Mathf.Clamp(x1, -bustHalf, bustHalf), bust), P(x1, nose + tops[i + 1]), P(x0, nose + tops[i]));
                // The lace along the neckline and the shoulders.
                trim.Flat(P(x0, nose + tops[i] - .2f), P(x1, nose + tops[i + 1] - .2f), P(x1, nose + tops[i + 1]), P(x0, nose + tops[i]));
            }
            foreach (int s in Sides)
            {
                // The waist's band along the point, the seams from it to the shoulders; piping down the bodice's sides and
                // along the skirt's top (the cloth and the board are the one grey: the edges draw the gown).
                trim.Flat(P(s * waistHalf, waistSide), P(0f, waistPoint), P(0f, waistPoint + .22f), P(s * waistHalf, waistSide + .22f));
                lines.Line(P(s * 1.9f, WaistAt(1.9f) + .25f), P(s * 3.2f, nose + 2.75f), .08f);
                Piping(trim, .14f, P(s * waistHalf, waistSide), P(s * bustHalf, bust), P(s * 4.4f, nose + 2.7f));
                Piping(trim, .14f, P(s * waistHalf, waistSide), P(s * half, skirtTop));
                // A puffed sleeve spread out beside it, piped, gathered at the shoulder, a lace cuff at its end.
                var sleeve = new[] { P(s * 4.1f, nose + 1.1f), P(s * 4.5f, nose + 2.8f), P(s * 6.2f, nose + 2.5f), P(s * 7.2f, nose + 1.5f), P(s * 7.5f, nose + .5f), P(s * 6.8f, nose - .3f), P(s * 5.3f, nose - .1f) };
                cloth.Flat(sleeve);
                var shoulder = P(s * 4.35f, nose + 1.9f);
                Piping(trim, .12f, sleeve[3], sleeve[2], sleeve[1], sleeve[0], sleeve[6], sleeve[5]);
                var along = (sleeve[1] - sleeve[0]).normalized;
                var outward = s * new Vector2(along.y, -along.x);
                foreach (float t in new[] { .2f, .4f, .6f, .8f })
                {
                    var from = Vector2.Lerp(sleeve[0], sleeve[1], t);
                    lines.Line(from + outward * .15f, from + outward * 1.05f, .07f);
                }
                for (int k = 3; k < 5; k++)
                    trim.Flat(sleeve[k], sleeve[k + 1], Vector2.Lerp(sleeve[k + 1], shoulder, .2f), Vector2.Lerp(sleeve[k], shoulder, .2f));
            }
            for (float z = waistPoint + .55f; z < nose + 2.1f - .45f; z += .6f)
                trim.Flat(Ring(P(0f, z), .15f, 8));

            // ---- the skirt hanging down the open sides: over the board's edge, down DrapeLong, lace at the bottom.
            foreach (int s in Sides)
            {
                float edge = s * half, outer = s * (half + .2f), inner = s * (half + .14f), lace = s * (half + .23f);
                cloth.Block(V(Mathf.Min(edge, outer), y - .14f, hem), V(Mathf.Max(edge, outer), y + ClothTop, skirtTop));
                cloth.Block(V(Mathf.Min(inner, outer), y - DrapeLong, hem), V(Mathf.Max(inner, outer), y - .14f, skirtTop));
                trim.Block(V(Mathf.Min(outer, lace), y - DrapeLong, hem), V(Mathf.Max(outer, lace), y - DrapeLong + .35f, skirtTop));
                for (float z = hem + 1.1f; z < skirtTop - .5f; z += 2.2f)
                    lines.Block(V(Mathf.Min(outer, lace) + .005f, y - DrapeLong + .35f, z - .04f), V(Mathf.Max(outer, lace) - .005f, y - .14f, z + .04f));
                int count = Mathf.RoundToInt((skirtTop - hem) / .9f);
                float pitch = (skirtTop - hem) / count;
                for (int k = 0; k < count; k++)
                {
                    float mid = hem + pitch * (k + .5f), r = pitch * .47f;
                    var scallop = new List<Vector3>();
                    for (int j = 0; j <= 6; j++)
                    {
                        float a = Mathf.PI * j / 6f;
                        scallop.Add(V(Mathf.Min(inner, lace), y - DrapeLong - r * Mathf.Sin(a), mid + r * Mathf.Cos(a)));
                    }
                    trim.Prism(scallop, V(Mathf.Abs(lace - inner), 0f, 0f));
                }
            }

            var dress = b.Group(Names.Dress);
            Shadowless(cloth.Emit(dress, Names.DressCloth, Grey));
            Shadowless(trim.Emit(dress, Names.DressTrim, Deep));
            Shadowless(lines.Emit(dress, Names.DressSeams, Deep));
        }

        // `count` half-round scallops of lace along x0..x1, hanging south from z (each `radius` deep).
        static void Scallops(Sheet sheet, float x0, float x1, float z, float radius, int count)
        {
            float pitch = (x1 - x0) / count, r = Mathf.Min(radius, pitch * .5f);
            for (int k = 0; k < count; k++)
            {
                float mid = x0 + pitch * (k + .5f);
                var points = new Vector2[7];
                for (int j = 0; j <= 6; j++)
                {
                    float a = Mathf.PI * j / 6f;
                    points[j] = P(mid + r * Mathf.Cos(a), z - r * Mathf.Sin(a));
                }
                sheet.Flat(points);
            }
        }

        // Piping `wide` along a cloth's edge through `points`, a round at every bend.
        static void Piping(Sheet sheet, float wide, params Vector2[] points)
        {
            for (int i = 0; i + 1 < points.Length; i++)
                sheet.Line(points[i], points[i + 1], wide);
            for (int i = 1; i + 1 < points.Length; i++)
                sheet.Flat(Ring(points[i], wide * .5f, 8));
        }

        // A round of `count` corners: a button, an orb.
        static Vector2[] Ring(Vector2 at, float radius, int count)
        {
            var points = new Vector2[count];
            for (int k = 0; k < count; k++)
            {
                float a = 2f * Mathf.PI * k / count;
                points[k] = at + radius * new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            }
            return points;
        }

        // A crown embroidered on the skirt's front, upright to whoever comes up the board (its points to the north).
        static void Crown(Sheet sheet, float z)
        {
            sheet.Flat(P(-1.3f, z - .7f), P(1.3f, z - .7f), P(1.3f, z - .38f), P(-1.3f, z - .38f));
            sheet.Flat(P(-1.15f, z - .38f), P(1.15f, z - .38f), P(1.15f, z + .08f), P(-1.15f, z + .08f));
            foreach (int s in Sides)
            {
                sheet.Flat(P(s * 1.15f, z + .08f), P(s * .45f, z + .08f), P(s * 1f, z + .66f));
                sheet.Flat(Ring(P(s * 1f, z + .74f), .1f, 8));
            }
            sheet.Flat(P(-.42f, z + .08f), P(.42f, z + .08f), P(0f, z + .78f));
            sheet.Flat(Ring(P(0f, z + .85f), .1f, 8));
        }

        // The wrinkles' look (Ridges): a fold of cloth - rounded over its top, smooth - in place of the box, in the box's own
        // unit frame (the box is a scaled cube; its BoxCollider stays as it was).
        static Mesh RidgeFoldMesh()
        {
            if (foldMesh != null) return foldMesh;
            var profile = new[] { P(-.5f, -.5f), P(.5f, -.5f), P(.5f, .02f), P(.44f, .22f), P(.32f, .38f), P(.17f, .47f), P(0f, .5f), P(-.17f, .47f), P(-.32f, .38f), P(-.44f, .22f), P(-.5f, .02f) };
            var points = new List<Vector3>();
            var triangles = new List<int>();
            int n = profile.Length;
            // The long sides, sharing their corners so the normals come out smooth round the top.
            foreach (float x in new[] { -.5f, .5f })
                foreach (var p in profile)
                    points.Add(V(x, p.y, p.x));
            for (int i = 0; i < n; i++)
            {
                int a = i, c = (i + 1) % n;
                triangles.AddRange(new[] { a, c, n + c, a, n + c, n + a });
            }
            // The two ends, flat.
            foreach (float x in new[] { -.5f, .5f })
            {
                int at = points.Count;
                foreach (var p in profile) points.Add(V(x, p.y, p.x));
                for (int i = 1; i + 1 < n; i++)
                    if (x < 0f) triangles.AddRange(new[] { at, at + i, at + i + 1 });
                    else triangles.AddRange(new[] { at, at + i + 1, at + i });
            }
            foldMesh = new Mesh { name = Names.RidgeFold };
            foldMesh.SetVertices(points);
            foldMesh.SetTriangles(triangles, 0);
            foldMesh.RecalculateNormals();
            foldMesh.RecalculateBounds();
            // Facing out: the sides wound so that their normals point away from the middle.
            var normals = foldMesh.normals;
            bool inward = false;
            for (int i = 0; i < n; i++)
                if (Vector3.Dot(normals[i], points[i] - V(points[i].x, 0f, 0f)) < 0f) inward = true;
            if (inward)
            {
                for (int t = 0; t < n * 6; t += 3)
                {
                    int swap = triangles[t + 1];
                    triangles[t + 1] = triangles[t + 2];
                    triangles[t + 2] = swap;
                }
                foldMesh.SetTriangles(triangles, 0);
                foldMesh.RecalculateNormals();
            }
            return foldMesh;
        }

        // Convex prisms gathered into one mesh: flat pieces of cloth lying from y0 to y1 (their tops and edges - nobody sees
        // under them), and boxes and upright pieces drawn whole.
        sealed class Sheet
        {
            readonly float y0, y1;
            readonly List<Vector3> points = new List<Vector3>();
            readonly List<int> triangles = new List<int>();

            public Sheet(float y0, float y1)
            {
                this.y0 = y0;
                this.y1 = y1;
            }

            // A convex piece lying flat: `outline` its (x, z) corners in order.
            public void Flat(params Vector2[] outline)
            {
                int n = outline.Length;
                Vector3 inside = Vector3.zero;
                foreach (var p in outline) inside += Corner(p, (y0 + y1) * .5f);
                inside /= n;
                for (int i = 1; i < n - 1; i++)
                    Face(points, triangles, inside, Corner(outline[0], y1), Corner(outline[i], y1), Corner(outline[i + 1], y1));
                for (int i = 0; i < n; i++)
                {
                    Vector2 a = outline[i], c = outline[(i + 1) % n];
                    Face(points, triangles, inside, Corner(a, y0), Corner(c, y0), Corner(c, y1));
                    Face(points, triangles, inside, Corner(a, y0), Corner(c, y1), Corner(a, y1));
                }
            }

            // A strip `wide` across from a to b.
            public void Line(Vector2 a, Vector2 b, float wide)
            {
                var across = new Vector2(-(b - a).y, (b - a).x).normalized * wide * .5f;
                Flat(a - across, b - across, b + across, a + across);
            }

            // A box between two corners.
            public void Block(Vector3 lo, Vector3 hi) =>
                Prism(new List<Vector3> { V(lo.x, lo.y, lo.z), V(hi.x, lo.y, lo.z), V(hi.x, lo.y, hi.z), V(lo.x, lo.y, hi.z) }, V(0f, hi.y - lo.y, 0f));

            // A convex polygon (in a plane, its corners in order) drawn out along `along`, every face drawn.
            public void Prism(List<Vector3> loop, Vector3 along)
            {
                int n = loop.Count;
                Vector3 inside = along * .5f;
                foreach (var p in loop) inside += p / n;
                for (int i = 1; i < n - 1; i++)
                {
                    Face(points, triangles, inside, loop[0], loop[i], loop[i + 1]);
                    Face(points, triangles, inside, loop[0] + along, loop[i] + along, loop[i + 1] + along);
                }
                for (int i = 0; i < n; i++)
                {
                    Vector3 a = loop[i], c = loop[(i + 1) % n];
                    Face(points, triangles, inside, a, c, c + along);
                    Face(points, triangles, inside, a, c + along, a + along);
                }
            }

            public GameObject Emit(Transform parent, string name, Material material)
            {
                var mesh = new Mesh { name = name, indexFormat = points.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
                mesh.SetVertices(points);
                mesh.SetTriangles(triangles, 0);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                var go = new GameObject(name);
                go.transform.SetParent(parent, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterial = material;
                return go;
            }
        }
    }
}
