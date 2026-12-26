using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using T = ChessFight.PawnRush.RoyalIcePondTimes;

namespace ChessFight.PawnRush
{
    // The ice pond's fairy lights and where its point lights stand (R1120 12-25; RoyalIcePondLighting.cs says why). Every
    // string is hung on what stands there already - the market's lamps, candy canes, stalls and trees (ip_z4_layout.txt),
    // the sleds' gate, the pavilion, the slide tower, the mast's lantern ring - and nothing is hung over a way: the ring
    // runs on the hill outside the rim (r 58, the way ends at r 54), the pavilion's leaves out the bridge.
    // A place's bulbs, sockets and cords are one mesh with one material (IP_Glow), so the whole fair is about a dozen draws.
    public sealed partial class RoyalIcePondLighting
    {
        const float RingGap = 12f;          // degrees: posts further apart than this have a gate, a bridge or a yard between them

        // Coloured glass against snow by day (paler, they all read white): warm first, then the fair's pastels. No red (the
        // traps' word) and no plain gold (the way's).
        static readonly Color Warm = new Color(1f, .66f, .34f), Cream = new Color(1f, .82f, .56f), Blush = new Color(1f, .46f, .58f),
                              MintGreen = new Color(.36f, .95f, .70f), SkyBlue = new Color(.42f, .70f, 1f), Cord = new Color(.32f, .40f, .35f);
        static readonly Color[] FairColours = { Warm, Blush, Cream, MintGreen, Warm, SkyBlue };
        static readonly Color[] StallColours = { Warm, Cream };
        static readonly Color[] PavilionColours = { Cream, SkyBlue, Cream, Blush };
        static readonly Color[] TowerColours = { Warm, Cream, Blush };

        public int Bulbs { get; private set; }
        public int BulbTriangles { get; private set; }

        void Hang(RoyalIcePondDressing dressing, Shader shader)
        {
            glow = new Material(shader) { name = "IP fairy lights", hideFlags = HideFlags.DontSave };
            glow.SetFloat("_Bulbs", 1f);
            made.Add(glow);
            Vector3 In(Vector3 world) => rig.InverseTransformPoint(world);

            // the market, a mesh for every sixth of the ring (so what is behind the camera is not drawn)
            var sixths = new Strings[6];
            Strings Sixth(Vector3 at) => sixths[Mathf.Clamp((int)(Angle(at) / 60f), 0, 5)] ??= new Strings();
            var posts = new List<Vector4>();        // where the ring is tied; its angle
            foreach (var pivot in dressing.Market)
            {
                if (pivot == null) continue;
                Vector3 foot = In(pivot.position);
                if (Is(pivot, "lamp"))
                {
                    posts.Add(Post(foot, 3.98f));
                    // on the pond's side of the glass, so the lamp's own iron is not burnt white
                    Vector3 pond = new Vector3(T.C.x - foot.x, 0f, T.C.y - foot.z).normalized;
                    AddLamp("market lamp", foot + Vector3.up * 3.05f + pond * .8f, 3.5f, 8f, 1);
                }
                else if (Is(pivot, "candy_cane")) posts.Add(Post(foot, 2.95f));
                else if (Is(pivot, "xmas_tree")) Tree(Sixth(foot), foot);
                else if (Is(pivot, "stall")) Eave(Sixth(foot), pivot, foot);
            }
            posts.Sort((a, b) => a.w.CompareTo(b.w));
            for (int i = 0; i < posts.Count; i++)
            {
                Vector4 a = posts[i], b = posts[(i + 1) % posts.Count];
                if (Mathf.Repeat(b.w - a.w, 360f) > RingGap) continue;
                Sixth(a).Hang(a, b, .7f, .09f, .56f, FairColours, .05f, i);
            }
            for (int k = 0; k < sixths.Length; k++) Make("fairy lights, market " + (k + 1), sixths[k]);

            // the sleds' gate, and the festival slide's
            var gates = new Strings();
            foreach (var host in dressing.FindAll("ip_sled (model)")) Gate(gates, host, true);
            foreach (var host in dressing.FindAll("IP festival slide (model)")) Gate(gates, host, false);
            Make("fairy lights, gates", gates);

            // the pavilion: short swags under the eave's snow, but for where the glazed bridge comes in (38 degrees)
            var pavilion = new Strings();
            for (int a = 57; a + 15 <= 378; a += 15)
                pavilion.Hang(T.P(T.RPav + .34f, a, 2.68f), T.P(T.RPav + .34f, a + 15, 2.68f), .18f, .06f, .3f, PavilionColours, .015f, a);
            Make("fairy lights, pavilion", pavilion);
            AddLamp("pavilion lamp", new Vector3(T.C.x, 2.2f, T.C.y), 6f, 7f, 1);

            // the slide tower: four swags a side under the roof's edge (ip_z3_tower.py: 7 m out from the middle, 15.16 m up)
            var tower = new Strings();
            float mid = (T.TowerZ0 + T.TowerZ1) * .5f;
            const float half = 7.14f;
            for (int side = 0; side < 4; side++)
            {
                var turn = Quaternion.Euler(0f, 90f * side, 0f);
                for (int k = 0; k < 4; k++)
                    tower.Hang(new Vector3(0f, T.TowerTop - .1f, mid) + turn * new Vector3(-half + half * .5f * k, 0f, half),
                               new Vector3(0f, T.TowerTop - .1f, mid) + turn * new Vector3(-half + half * .5f * (k + 1), 0f, half), .4f, .07f, .5f, TowerColours, .03f, side * 4 + k);
            }
            Make("fairy lights, tower", tower);
            // halfway between the deck and the roof's boards: nearer, it burnt an orange spot on them
            AddLamp("tower lamp", new Vector3(0f, (T.DeckY + T.TowerTop) * .5f + .2f, mid), 3.2f, 11f, 1);

            // the skating yard's mast: six iron lanterns under a ring at six tenths of its height (ip_z2_windmill.py, mast()), lit
            var mast = new Strings();
            Vector3 ring = T.P(RoyalIcePondBuilder.MastR, RoyalIcePondBuilder.MastA, RoyalIcePondBuilder.MastH * .6f);
            for (int d = 0; d < 6; d++)
            {
                float a = 60f * d * Mathf.Deg2Rad;
                mast.Lantern(ring + new Vector3(.58f * Mathf.Cos(a), -.25f, .58f * Mathf.Sin(a)), .076f, .075f, Warm, d * 1.3f);
            }
            Make("lit lanterns, mast", mast);
            AddLamp("mast lamp", ring + Vector3.down * .7f, 2.5f, 6f, 2);
        }

        static float Angle(Vector3 at) => Mathf.Repeat(Mathf.Atan2(at.z - T.C.y, at.x - T.C.x) * Mathf.Rad2Deg, 360f);

        static Vector4 Post(Vector3 foot, float height) => new Vector4(foot.x, foot.y + height, foot.z, Angle(foot));

        // Along a stall's front garland, a little under it and in front of it.
        void Eave(Strings into, Transform pivot, Vector3 foot)
        {
            foreach (var mf in pivot.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null || !mf.name.EndsWith(" garland", StringComparison.Ordinal)) continue;
                var box = mf.sharedMesh.bounds;
                Vector3 e = box.extents, along = e.x >= e.y && e.x >= e.z ? Vector3.right * e.x : e.y >= e.z ? Vector3.up * e.y : Vector3.forward * e.z;
                Vector3 a = rig.InverseTransformPoint(mf.transform.TransformPoint(box.center - along));
                Vector3 b = rig.InverseTransformPoint(mf.transform.TransformPoint(box.center + along));
                Vector3 line = (b - a).normalized, front = (a + b) * .5f - foot;
                front.y = 0f;
                front -= line * Vector3.Dot(front, line);
                Vector3 off = front.normalized * .2f + Vector3.down * .06f;
                into.Hang(a + off, b + off, .2f, .05f, .3f, StallColours, .012f, foot.x);
                return;
            }
        }

        // Round a decorated tree (ip_z4_market.py, xmas_tree(): 5.2 m, its lowest boughs 2.5 m out at 0.55 m): five turns just
        // outside the boughs' tips, the cord lost in the needles.
        static void Tree(Strings into, Vector3 foot)
        {
            const int n = 60;
            for (int i = 0; i < n; i++)
            {
                float t = (i + .5f) / n, h = Mathf.Lerp(.95f, 4.75f, 1f - (1f - t) * (1f - t) * .35f - .65f * (1f - t));
                float r = 2.45f * (1f - (h - .55f) / 5f) + .2f, a = 5f * 2f * Mathf.PI * t;
                into.Bulb(foot + new Vector3(r * Mathf.Cos(a), h, r * Mathf.Sin(a)), .075f, FairColours[i % FairColours.Length], i * 1.7f, 0f, 0f, false);
            }
        }

        // Between a slide's two candy poles, just under their gold collars.
        void Gate(Strings into, Transform host, bool lamp)
        {
            Vector3? first = null;
            foreach (var r in host.GetComponentsInChildren<MeshFilter>(true))
            {
                if (r.sharedMesh == null || !r.name.StartsWith("ip sled gate pole", StringComparison.Ordinal) || !r.name.EndsWith("shaft", StringComparison.Ordinal)) continue;
                // the shaft's top, whichever way the part's own axes lie
                var box = r.sharedMesh.bounds;
                Vector3 top = Vector3.negativeInfinity, middle = rig.InverseTransformPoint(r.transform.TransformPoint(box.center));
                for (int c = 0; c < 8; c++)
                {
                    Vector3 corner = box.center + Vector3.Scale(box.extents, new Vector3((c & 1) * 2 - 1, (c & 2) - 1, (c & 4) * .5f - 1));
                    top = Vector3.Max(top, rig.InverseTransformPoint(r.transform.TransformPoint(corner)));
                }
                var at = new Vector3(middle.x, top.y - .06f, middle.z);
                if (first == null) { first = at; continue; }
                if (Vector3.Distance(first.Value, at) < 1f) continue;       // the far half of the same pole
                into.Hang(first.Value, at, .22f, .06f, .36f, FairColours, .02f, at.x + at.z);
                if (lamp) AddLamp("sled gate lamp", (first.Value + at) * .5f + Vector3.down * .3f, 2f, 6f, 2);
                return;
            }
        }

        void Make(string name, Strings strings)
        {
            if (strings == null || strings.Empty) return;
            var go = new GameObject(name);
            go.transform.SetParent(rig, false);
            var mesh = strings.Mesh(name);
            made.Add(mesh);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = glow;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.BlendProbes;     // the cords take the sky's light
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            Bulbs += strings.Count;
            BulbTriangles += (int)(mesh.GetIndexCount(0) / 3);
        }

        // ------------------------------------------------------------------ one place's bulbs and cords, gathered into a mesh

        sealed class Strings
        {
            readonly List<Vector3> at = new List<Vector3>(), normal = new List<Vector3>();
            readonly List<Color> colour = new List<Color>();
            readonly List<Vector4> middle = new List<Vector4>(), size = new List<Vector4>();
            readonly List<int> tris = new List<int>();

            public int Count { get; private set; }
            public bool Empty => at.Count == 0;

            // A string from a to b, hanging `sag` lower in its middle, a bulb about every `every` metres.
            public void Hang(Vector3 a, Vector3 b, float sag, float radius, float every, Color[] colours, float swing, float when)
            {
                float length = Vector3.Distance(a, b);
                Vector3 At(float t) => Vector3.Lerp(a, b, t) + Vector3.down * (sag * 4f * t * (1f - t));
                float Swing(float t) => swing * 4f * t * (1f - t);
                int steps = Mathf.Max(4, Mathf.CeilToInt(length / .7f)), bulbs = Mathf.Max(1, Mathf.RoundToInt(length / every));
                for (int i = 0; i < steps; i++)
                {
                    float t0 = (float)i / steps, t1 = (float)(i + 1) / steps;
                    Tube(At(t0), At(t1), .014f, Swing(t0), Swing(t1), when);
                }
                for (int i = 0; i < bulbs; i++)
                {
                    float t = (i + .5f) / bulbs;
                    Bulb(At(t) + Vector3.down * (radius * 1.7f), radius, colours[i % colours.Length], when * 3f + i * 1.7f, Swing(t), when, true);
                }
            }

            public void Bulb(Vector3 c, float r, Color glass, float breath, float swing, float when, bool socket)
            {
                const int around = 8, rings = 3;
                int first = at.Count;
                var shine = glass.linear;
                shine.a = 1f;
                for (int k = 0; k <= rings + 1; k++)
                {
                    float lat = Mathf.PI * k / (rings + 1);
                    int n = k == 0 || k == rings + 1 ? 1 : around;
                    for (int i = 0; i < n; i++)
                    {
                        float a = 2f * Mathf.PI * i / around;
                        var d = new Vector3(Mathf.Sin(lat) * Mathf.Cos(a), -Mathf.Cos(lat), Mathf.Sin(lat) * Mathf.Sin(a));
                        // a little longer than round, its tip down
                        Add(c + new Vector3(d.x, d.y * (d.y < 0f ? 1.25f : 1f), d.z) * r, d, shine, c, breath, r, swing, when);
                    }
                }
                int Ring(int k, int i) => first + 1 + (k - 1) * around + i % around;
                int last = first + 1 + rings * around;
                for (int i = 0; i < around; i++)
                {
                    Face(first, Ring(1, i), Ring(1, i + 1));
                    for (int k = 1; k < rings; k++)
                    {
                        Face(Ring(k, i), Ring(k + 1, i), Ring(k + 1, i + 1));
                        Face(Ring(k, i), Ring(k + 1, i + 1), Ring(k, i + 1));
                    }
                    Face(last, Ring(rings, i + 1), Ring(rings, i));
                }
                if (socket) Tube(c + Vector3.up * (r * .8f), c + Vector3.up * (r * 1.8f), r * .42f, swing, swing, when);
                Count++;
            }

            // An iron lantern's glass: a small lit box just outside its body.
            public void Lantern(Vector3 c, float half, float tall, Color glass, float breath)
            {
                var shine = glass.linear;
                shine.a = 1f;
                for (int side = 0; side < 4; side++)
                {
                    var turn = Quaternion.Euler(0f, 90f * side, 0f);
                    Vector3 n = turn * Vector3.forward, s = turn * Vector3.right * half, u = Vector3.up * tall;
                    int i = at.Count;
                    Add(c + n * half - s - u, n, shine, c, breath, half, 0f, 0f);
                    Add(c + n * half + s - u, n, shine, c, breath, half, 0f, 0f);
                    Add(c + n * half + s + u, n, shine, c, breath, half, 0f, 0f);
                    Add(c + n * half - s + u, n, shine, c, breath, half, 0f, 0f);
                    Face(i, i + 1, i + 2);
                    Face(i, i + 2, i + 3);
                }
                Count++;
            }

            void Tube(Vector3 a, Vector3 b, float r, float swingA, float swingB, float when)
            {
                const int around = 5;
                Vector3 line = (b - a).normalized, side = Vector3.Cross(line, Mathf.Abs(line.y) > .9f ? Vector3.right : Vector3.up).normalized, up = Vector3.Cross(side, line);
                var dark = Cord.linear;
                dark.a = 0f;
                int first = at.Count;
                for (int i = 0; i < around; i++)
                {
                    float t = 2f * Mathf.PI * i / around;
                    Vector3 n = side * Mathf.Cos(t) + up * Mathf.Sin(t);
                    Add(a + n * r, n, dark, a, 0f, r, swingA, when);
                    Add(b + n * r, n, dark, b, 0f, r, swingB, when);
                }
                for (int i = 0; i < around; i++)
                {
                    int p = first + 2 * i, q = first + 2 * ((i + 1) % around);
                    Face(p, p + 1, q + 1);
                    Face(p, q + 1, q);
                }
            }

            void Add(Vector3 p, Vector3 n, Color c, Vector3 mid, float breath, float r, float swing, float when)
            {
                at.Add(p);
                normal.Add(n);
                colour.Add(c);
                middle.Add(new Vector4(mid.x, mid.y, mid.z, breath));
                size.Add(new Vector4(r, swing, when, 0f));
            }

            // Wound so that it faces the way its corners' normals do.
            void Face(int a, int b, int c)
            {
                bool turned = Vector3.Dot(Vector3.Cross(at[b] - at[a], at[c] - at[a]), normal[a] + normal[b] + normal[c]) < 0f;
                tris.Add(a);
                tris.Add(turned ? c : b);
                tris.Add(turned ? b : c);
            }

            public Mesh Mesh(string name)
            {
                var m = new Mesh { name = name, hideFlags = HideFlags.DontSave, indexFormat = at.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
                m.SetVertices(at);
                m.SetNormals(normal);
                m.SetColors(colour);
                m.SetUVs(0, middle);
                m.SetUVs(1, size);
                m.SetTriangles(tris, 0);
                m.RecalculateBounds();
                var b = m.bounds;
                b.Expand(.6f);          // the swing, and a far bulb drawn no thinner than a pixel or two
                m.bounds = b;
                m.UploadMeshData(true);
                return m;
            }
        }
    }
}
