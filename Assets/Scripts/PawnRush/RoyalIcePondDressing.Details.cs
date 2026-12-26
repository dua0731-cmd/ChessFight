using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using T = ChessFight.PawnRush.RoyalIcePondTimes;

namespace ChessFight.PawnRush
{
    // R1120 12-25 (the user: "이 맵의 디테일한 부분 손좀 봐줘"): small faults seen in the map's pictures, put right once the
    // models hang. Pictures only: no collider, timing or rule changes.
    //  - The slide tower's flag pole stood at the frame's z 0 in its FBX (ip_z3_tower.py built it round the origin): a bar
    //    hanging in the sky over the entry, and a flag on nothing 116 m away. It goes under its knob. (The script is right
    //    now too: an FBX exported again is left where it is.)
    //  - Zone 2's gold - the carousel's handles and sockets, the mast's and the gate's balls, the windmill's fittings, the
    //    pavilion's rosettes - was exported with every face flat, so its balls and tubes showed as cut stones. Their
    //    normals are averaged over the faces that meet within SmoothWithin degrees; corners and rims stay sharp. Vertices
    //    and indices stay as they are, so zfix.txt still finds the meshes.
    //  - The festival slide west of the tower was still the grey box, a bare blue slab in the sky beside the way out. The
    //    sled hill's own candy-striped chute and gate poles, copied, run from a timber landing on the tower over the yard's
    //    west wall into the snow.
    //  - The signs read mirrored from behind and showed through what stood before them (the saved course has the font's own
    //    material again): one-sided and hidden as everywhere else since 12-13 ("네, 고쳐"). Sign 1 crossed the sled ramp's
    //    two dark-shaded piers, its ink unreadable there: it hangs over their gold balls.
    public sealed partial class RoyalIcePondDressing
    {
        public static bool DetailsOn = true;   // off: as before 12-25 (for comparing)
        const float SmoothWithin = 50f;

        static readonly string[] FlatGold =
        {
            "ip z2 carousel handles", "ip z2 carousel socket tubes", "ip z2 carousel sockets", "ip z2 mast gold", "ip z2 mast ring",
            "ip z2 gate gold", "ip z2 windmill gold", "ip z2 windmill knob", "ip z2 windmill sail gold", "ip z2 pavilion rosettes",
        };

        static readonly Action<RoyalIcePondDressing> Details = d =>
        {
            if (!DetailsOn) return;
            int pole = d.PoleUnderItsKnob(), gold = d.RoundTheGold(), slide = d.LayFestivalSlide(), signs = d.SetSigns();
            Debug.Log("[왕실 얼음 연못 입히기] 세부: 탑 깃대 " + pole + "개 제자리로 · 매끈하게 고친 금 부품 " + gold + "개 · 축제 미끄럼틀 부품 " + slide + "개 · 한쪽에서만 보이는 글씨 " + signs + "개");
        };

        // ------------------------------------------------------------------ the tower's flag pole

        int PoleUnderItsKnob()
        {
            int n = 0;
            foreach (var tower in FindAll("ip_z3_tower (model)"))
            {
                Renderer pole = null, knob = null;
                foreach (var r in tower.GetComponentsInChildren<Renderer>(true))
                    if (r.name == "ip tower flag pole") pole = r;
                    else if (r.name == "ip tower flag knob") knob = r;
                if (pole == null || knob == null) continue;
                Vector3 off = Vector3.ProjectOnPlane(knob.bounds.center - pole.bounds.center, Frame.up);
                if (off.magnitude < .5f) continue;
                pole.transform.position += off;
                n++;
            }
            return n;
        }

        // ------------------------------------------------------------------ round gold

        int RoundTheGold()
        {
            var names = new HashSet<string>(FlatGold);
            var made = new Dictionary<Mesh, Mesh>();
            int n = 0;
            foreach (var pivot in Models)
            {
                if (pivot == null || !pivot.name.StartsWith("ip_z2_", StringComparison.Ordinal)) continue;
                foreach (var mf in pivot.GetComponentsInChildren<MeshFilter>(true))
                {
                    var src = mf.sharedMesh;
                    if (src == null || !src.isReadable || !names.Contains(mf.name)) continue;
                    if (!made.TryGetValue(src, out var round)) made[src] = round = Rounded(src);
                    mf.sharedMesh = round;
                    n++;
                }
            }
            return n;
        }

        // The same mesh with each corner's normal averaged (by the faces' angles there) over the faces round that point which
        // lie within SmoothWithin degrees of its own.
        static Mesh Rounded(Mesh src)
        {
            var at = src.vertices;
            var own = src.normals;
            if (own.Length != at.Length) return src;
            var round = new Dictionary<Vector3Int, List<Vector4>>();   // a point: the faces that meet there (normal, angle)
            float unit = Mathf.Max(src.bounds.size.x, src.bounds.size.y, src.bounds.size.z) * 2e-5f;
            Vector3Int Key(Vector3 p) => Vector3Int.RoundToInt(p / unit);
            for (int s = 0; s < src.subMeshCount; s++)
            {
                var t = src.GetTriangles(s);
                for (int i = 0; i < t.Length; i += 3)
                {
                    // (not .normalized: these parts come in at a hundredth of a metre, and it takes a cross product that small for none)
                    Vector3 face = Vector3.Cross(at[t[i + 1]] - at[t[i]], at[t[i + 2]] - at[t[i]]);
                    float size = face.magnitude;
                    if (size < 1e-18f) continue;
                    face /= size;
                    for (int k = 0; k < 3; k++)
                    {
                        Vector3 p = at[t[i + k]];
                        var key = Key(p);
                        if (!round.TryGetValue(key, out var faces)) round[key] = faces = new List<Vector4>(12);
                        float angle = Vector3.Angle(at[t[i + (k + 1) % 3]] - p, at[t[i + (k + 2) % 3]] - p);
                        faces.Add(new Vector4(face.x, face.y, face.z, angle));
                    }
                }
            }
            float near = Mathf.Cos(SmoothWithin * Mathf.Deg2Rad);
            var n = new Vector3[at.Length];
            for (int i = 0; i < at.Length; i++)
            {
                Vector3 sum = Vector3.zero;
                if (round.TryGetValue(Key(at[i]), out var faces))
                    foreach (var f in faces)
                        if (Vector3.Dot(f, own[i]) > near) sum += (Vector3)f * f.w;
                n[i] = sum.sqrMagnitude > 1e-6f ? sum.normalized : own[i];
            }
            var m = Instantiate(src);
            m.name = src.name;
            m.normals = n;
            return m;
        }

        // ------------------------------------------------------------------ the signs

        int SetSigns()
        {
            foreach (var text in GetComponentsInChildren<TextMesh>(true))
            {
                Vector3 at = Frame.InverseTransformPoint(text.transform.position);
                if (Mathf.Abs(at.x) < .1f && Mathf.Abs(at.z - 3.5f) < .1f && Mathf.Abs(at.y - T.BankY - 3.2f) < .1f)
                    text.transform.position = Frame.TransformPoint(new Vector3(at.x, T.BankY + 5f, at.z));
            }
            return FlagDrillYardText.OneSided(transform);
        }

        // ------------------------------------------------------------------ the festival slide

        int LayFestivalSlide()
        {
            const string grey = "IP the festival slide (picture)";
            var sled = FindAll("ip_sled (model)");
            var wood = Library("IP | wood");
            if (sled.Count == 0 || wood == null || FindAll(grey).Count == 0) return 0;

            // where the chute leaves the landing: 2.9 m over the deck, clear of the yard's west wall (its snow to about 10.8)
            var top = new Vector3(-7.5f, 11.7f, (T.TowerZ0 + T.TowerZ1) * .5f);
            Vector3 down = T.ChuteFoot - T.Gate;
            down.y = 0f;
            var turn = Quaternion.FromToRotation(down, Vector3.left);
            var chute = Group("IP festival slide (model)");
            int n = 0;
            foreach (var r in sled[0].GetComponentsInChildren<MeshRenderer>(true))
            {
                if (!r.name.StartsWith("ip sled chute", StringComparison.Ordinal) && !r.name.StartsWith("ip sled gate pole", StringComparison.Ordinal)) continue;
                var copy = Instantiate(r.gameObject).transform;
                copy.name = r.name;
                copy.SetPositionAndRotation(r.transform.position, r.transform.rotation);
                copy.localScale = r.transform.lossyScale;
                copy.SetParent(chute, true);
                n++;
            }
            if (n == 0) return 0;
            chute.localRotation = turn;
            chute.localPosition = top - turn * T.Gate;

            // the landing: a beam between the tower's west posts, joists from it to short posts on the wall, boards, side rails
            var t = new Timbers(1120);
            float z = top.z, y = top.y, x0 = -8.5f, x1 = T.TowerX0 - .04f;
            t.Box(new Vector3(x1 - .28f, y - .64f, T.TowerZ0 + .1f), new Vector3(x1, y - .34f, T.TowerZ1 - .1f), 2);
            foreach (float side in new[] { -1f, 1f })
            {
                float zj = z + side * 2.6f, zr = z + side * 2.82f;
                t.Box(new Vector3(x0, y - .34f, zj - .1f), new Vector3(x1, y - .12f, zj + .1f), 0);                                   // joist
                t.Box(new Vector3(x0 + .05f, 10.2f, zj - .12f), new Vector3(x0 + .29f, y - .34f, zj + .12f), 1);                      // its post on the wall
                for (int i = 0; i < 3; i++)                                                                                          // the pads the gate's poles stand on
                    t.Box(new Vector3(x0 + i / 3f + .004f, y - .12f, Mathf.Min(z + side * 1.76f, z + side * 2.95f)),
                          new Vector3(x0 + (i + 1) / 3f - .004f, y, Mathf.Max(z + side * 1.76f, z + side * 2.95f)), 2);
                foreach (float x in new[] { x0 + .1f, x1 - .1f })
                    t.Box(new Vector3(x - .07f, y, zr - .07f), new Vector3(x + .07f, y + 1.02f, zr + .07f), 1);
                t.Box(new Vector3(x0 - .02f, y + 1.02f, zr - .1f), new Vector3(x1, y + 1.12f, zr + .1f), 0);
                t.Box(new Vector3(x0 + .1f, y + .48f, zr - .035f), new Vector3(x1 - .1f, y + .6f, zr + .035f), 0);
            }
            t.Box(new Vector3(-7.52f, y - .34f, z - .1f), new Vector3(x1, y - .12f, z + .1f), 0);
            const int boards = 4;
            for (int i = 0; i < boards; i++)
                t.Box(new Vector3(Mathf.Lerp(-7.5f, x1, i / (float)boards) + .004f, y - .12f, z - 2.95f), new Vector3(Mathf.Lerp(-7.5f, x1, (i + 1f) / boards) - .004f, y, z + 2.95f), 2);
            var landing = Group("IP festival slide's landing (model)").gameObject;
            landing.AddComponent<MeshFilter>().sharedMesh = t.Build("IP festival slide's landing");
            var drawn = landing.AddComponent<MeshRenderer>();
            drawn.sharedMaterial = wood;
            drawn.shadowCastingMode = ShadowCastingMode.On;

            Cover(transform, grey, false, Covered);
            return n + 1;
        }

        // An empty on the builder's frame, metres in and metres out.
        Transform Group(string name)
        {
            var g = new GameObject(name).transform;
            g.SetParent(Frame, false);
            var s = Frame.lossyScale;
            g.localScale = new Vector3(1f / Safe(s.x), 1f / Safe(s.y), 1f / Safe(s.z));
            return g;
        }

        // Boards in one mesh, the grain (U, metres) along each one's length, within one painted plank of IP_Wood across it.
        sealed class Timbers
        {
            // the tile's painted planks, metres up it (1.6 m)
            static readonly Vector2[] Planks = { new Vector2(.06f, .30f), new Vector2(.36f, .80f), new Vector2(.86f, 1.25f) };
            readonly System.Random rng;
            readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>();
            readonly List<Vector2> uv = new List<Vector2>();
            readonly List<int> t = new List<int>();

            public Timbers(int seed) { rng = new System.Random(seed); }

            public void Box(Vector3 lo, Vector3 hi, int along)
            {
                Vector3 size = hi - lo;
                var plank = Planks[rng.Next(Planks.Length)];
                float shift = (float)rng.NextDouble() * 1.6f;
                int o1 = (along + 1) % 3, o2 = (along + 2) % 3;
                float wide = Mathf.Max(size[o1], size[o2]), room = plank.y - plank.x;
                float across = Mathf.Min(1f, room / wide), from = plank.x + (room - wide * across) * (float)rng.NextDouble();
                for (int a = 0; a < 3; a++)
                    for (int s = 0; s < 2; s++)
                    {
                        int b = (a + 1) % 3, c = (a + 2) % 3, start = v.Count;
                        var normal = Vector3.zero;
                        normal[a] = s == 0 ? -1f : 1f;
                        for (int k = 0; k < 4; k++)
                        {
                            Vector3 p = lo;
                            if (s == 1) p[a] = hi[a];
                            if (k == 1 || k == 2) p[b] = hi[b];
                            if (k >= 2) p[c] = hi[c];
                            v.Add(p);
                            n.Add(normal);
                            Vector3 d = p - lo;
                            int width = a == o1 ? o2 : a == o2 ? o1 : size[o1] > size[o2] ? o1 : o2;
                            float u = a == along ? d[width == o1 ? o2 : o1] : d[along];
                            uv.Add(new Vector2(u + shift, from + d[width] * across));
                        }
                        if (s == 1) t.AddRange(new[] { start, start + 1, start + 2, start, start + 2, start + 3 });
                        else t.AddRange(new[] { start, start + 2, start + 1, start, start + 3, start + 2 });
                    }
            }

            public Mesh Build(string name)
            {
                var m = new Mesh { name = name };
                m.SetVertices(v);
                m.SetNormals(n);
                m.SetUVs(0, uv);
                m.SetTriangles(t, 0);
                m.RecalculateTangents();
                m.UploadMeshData(false);
                return m;
            }
        }
    }
}
