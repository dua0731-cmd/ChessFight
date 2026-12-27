using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using T = ChessFight.PawnRush.RoyalMenagerieTimes;
using W = ChessFight.PawnRush.RoyalMenagerieWater;
using Object = UnityEngine.Object;

namespace ChessFight.PawnRush
{
    // R1121 12-22 · the royal menagerie's waterfall and the rocks it falls over (rm_z4_fallrocks.py: the menagerie's own
    // boulders heaped in the gap between the wall and the falling water, some ledges out through it). The user: "지금 동물원에
    // 있는 돌을 폭포수 뒤에 빈 공간에 깔아서 빈 종이 처럼 된 부분을 가리고 돌에 따라 계산 되게 하는 건?"
    // Worked out once, as the water is made, from the rocks' own mesh - move a rock in the model and the water follows:
    //  1. The rocks' face as a map: for every bearing and height the point of them nearest the pit (4 cm cells).
    //  2. Parcels of water dropped from the brink - each somewhere in the body's depth, with the brink's turbulence - flown
    //     over that map: free fall until one meets the rock (the step halved to the point it touches); there it loses its
    //     speed into the rock (a tenth of it thrown back, a fifth scattered) and keeps the speed along it, so it runs off a
    //     ledge's sides and lip and falls on from there. Dropped twice: a quarter of them first, to see where the water lies
    //     thick and where thin; then all of them, drawn from thick to thin (Close), so it shuts again under a rock.
    //  3. Each parcel held against its own twin that met nothing: how much water passes each place (1: as much as without
    //     the rocks), how far out it was pushed, how late it comes, how much of it struck a rock; and from how much passes
    //     between a place and the fall's west end, which of the brink's water it is there (the stream lines: they part round
    //     a rock and crowd at its sides, and can never cross). Where nothing was struck every one of these is exactly nought,
    //     and the fall is the free one.
    // RM_Waterfall.shader bends, parts and whitens the body by it; RM_SprayCloud.shader and the pool's churn take where the
    // water really lands; the particles (RM_Water.compute) are born where it strikes and stop at the rock. A picture only:
    // the rocks have no colliders, nothing is sent. Without the model the course is the free fall's.
    sealed class RoyalMenagerieWaterCourse
    {
        public const string Model = "RM_Z4_FallRocks (model)";
        const int RockW = 640, RockH = 256, CourseW = 256, CourseH = 128, Parcels = 16_384, Batches = 16, MostStrikes = 4096;
        const float RockY0 = -1.8f, RockY1 = 7.6f, Aside = 9.5f, Past = 2f, None = 40f;
        const float Turbulence = .22f, Bounce = .1f, Scatter = .2f, Along = .97f, Step = .0075f, Longest = 3f;
        const float Close = 6f;                                     // how hard thick water is drawn to where there is little (m/s2 for a change of 1 a metre)
        const float Clear = .07f, Shoulder = 1.5f, Heap = 2.4f;     // how far before a rock its water's front stands (m); how steeply that front rises to it from the side, from above (m a metre)
        const float RockB0 = W.FallB0 - Aside, RockB1 = W.FallB1 + Aside, B0 = W.FallB0 - Past, B1 = W.FallB1 + Past;

        public bool Found { get; private set; }
        public int StrikeCount { get; private set; }
        public float StruckShare { get; private set; }          // how much of the water strikes a rock on its way
        public float Milliseconds { get; private set; }
        public Texture2D Rocks { get; private set; }            // the rocks' face: how far before the brink it stands (m; -4 where there is none)
        public Texture2D Course { get; private set; }           // how much water (1: as without them), out (m), aside (m), late (s)
        public Texture2D Struck { get; private set; }           // how much of it struck a rock, how much water (as Course's first: these two are read at every pixel)
        public Texture2D Land { get; private set; }             // along the bearings: how much lands, how far out of the free fall's foot
        public ComputeBuffer Strikes { get; private set; }      // two float4 each: bearing (deg), height, radius, speed into the rock; the rock's normal (along, up, toward the pit), speed along it
        public static Vector4 RockSpan => new Vector4(RockB0, 1f / (RockB1 - RockB0), RockY0, 1f / (RockY1 - RockY0));
        // the course's rows stand on their heights (the first at the pool, the last at the brink), its columns between theirs
        public static Vector4 Span
        {
            get
            {
                float tall = (W.SheetTop - W.PoolLevel) * CourseH / (CourseH - 1f);
                return new Vector4(B0, 1f / (B1 - B0), W.PoolLevel - tall * .5f / CourseH, 1f / tall);
            }
        }

        readonly float[] face = new float[RockW * RockH];
        readonly float[] landShare = new float[CourseW], landOut = new float[CourseW];
        float top;          // the highest rock (m): down to it the water falls free

        public RoyalMenagerieWaterCourse(Transform frame)
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            for (int k = 0; k < face.Length; k++) face[k] = None;
            Found = ReadRocks(frame);
            if (Found) Fall();
            else Free();
            Milliseconds = (float)watch.Elapsed.TotalMilliseconds;
        }

        public void Release()
        {
            Strikes?.Release();
            Strikes = null;
            foreach (var t in new[] { Rocks, Course, Struck, Land })
                if (t != null) { if (Application.isPlaying) Object.Destroy(t); else Object.DestroyImmediate(t); }
        }

        // ------------------------------------------------------------------ the rocks' face

        bool ReadRocks(Transform frame)
        {
            Transform model = frame.Find(Model);
            if (model == null && frame.parent != null) model = frame.parent.Find(Model);
            if (model == null) return false;
            var toFrame = frame.worldToLocalMatrix;
            bool any = false;
            foreach (var f in model.GetComponentsInChildren<MeshFilter>(true))
            {
                var mesh = f.sharedMesh;
                // (not its far half, which hangs under the near one)
                if (mesh == null || f.name.Contains("_LOD") || mesh.name.Contains("_LOD") || f.transform.parent.GetComponent<MeshFilter>() != null) continue;
                if (!mesh.isReadable)
                {
                    Debug.LogWarning("[왕실 동물원 물] 폭포 돌 " + mesh.name + " 메시를 읽을 수 없음: 물은 돌 없이 떨어짐");
                    continue;
                }
                Rasterize(mesh.vertices, mesh.triangles, toFrame * f.transform.localToWorldMatrix);
                any = true;
            }
            for (int k = face.Length - 1; k >= 0 && top == 0f; k--)
                if (face[k] < None) top = RockY0 + (k / RockW + 2) * (RockY1 - RockY0) / RockH;
            return any;
        }

        void Rasterize(Vector3[] v, int[] tris, Matrix4x4 to)
        {
            var q = new Vector3[v.Length];        // column, row (cells), radius
            for (int i = 0; i < v.Length; i++)
            {
                var p = to.MultiplyPoint3x4(v[i]);
                float dz = p.z - T.CZ;
                q[i] = new Vector3((Mathf.Atan2(p.x, dz) * Mathf.Rad2Deg - RockB0) / (RockB1 - RockB0) * RockW - .5f,
                                   (p.y - RockY0) / (RockY1 - RockY0) * RockH - .5f, Mathf.Sqrt(p.x * p.x + dz * dz));
            }
            for (int t = 0; t < tris.Length; t += 3)
            {
                Vector3 a = q[tris[t]], b = q[tris[t + 1]], c = q[tris[t + 2]];
                float area = (b.x - a.x) * (c.y - a.y) - (c.x - a.x) * (b.y - a.y);
                if (Mathf.Abs(area) < 1e-6f) continue;
                int x0 = Mathf.Max(0, Mathf.CeilToInt(Mathf.Min(a.x, Mathf.Min(b.x, c.x)))), x1 = Mathf.Min(RockW - 1, Mathf.FloorToInt(Mathf.Max(a.x, Mathf.Max(b.x, c.x))));
                int y0 = Mathf.Max(0, Mathf.CeilToInt(Mathf.Min(a.y, Mathf.Min(b.y, c.y)))), y1 = Mathf.Min(RockH - 1, Mathf.FloorToInt(Mathf.Max(a.y, Mathf.Max(b.y, c.y))));
                float over = 1f / area;
                for (int y = y0; y <= y1; y++)
                    for (int x = x0; x <= x1; x++)
                    {
                        float wb = ((x - a.x) * (c.y - a.y) - (c.x - a.x) * (y - a.y)) * over;
                        float wc = ((b.x - a.x) * (y - a.y) - (x - a.x) * (b.y - a.y)) * over;
                        float wa = 1f - wb - wc;
                        if (wa < -1e-4f || wb < -1e-4f || wc < -1e-4f) continue;
                        float r = wa * a.z + wb * b.z + wc * c.z;
                        int k = y * RockW + x;
                        if (r < face[k]) face[k] = r;
                    }
            }
        }

        // the rocks' face at a bearing (degrees) and height, between the cells
        float Face(float b, float y)
        {
            float x = (b - RockB0) / (RockB1 - RockB0) * RockW - .5f, z = (y - RockY0) / (RockY1 - RockY0) * RockH - .5f;
            x = x < 0f ? 0f : x > RockW - 1.001f ? RockW - 1.001f : x;
            z = z < 0f ? 0f : z > RockH - 1.001f ? RockH - 1.001f : z;
            int i = (int)x, j = (int)z, k = j * RockW + i;
            float fx = x - i, fz = z - j;
            return (face[k] * (1f - fx) + face[k + 1] * fx) * (1f - fz) + (face[k + RockW] * (1f - fx) + face[k + RockW + 1] * fx) * fz;
        }

        // the face's normal there: along the bearings, up, toward the pit
        Vector3 Normal(float b, float y)
        {
            const float up = (RockY1 - RockY0) / RockH, deg = (RockB1 - RockB0) / RockW;
            float metres = deg * Mathf.Deg2Rad * W.BrinkR;
            float ds = Mathf.Clamp((Face(b + deg, y) - Face(b - deg, y)) / (2f * metres), -12f, 12f);
            float dy = Mathf.Clamp((Face(b, y + up) - Face(b, y - up)) / (2f * up), -12f, 12f);
            return new Vector3(ds, dy, 1f).normalized;
        }

        // where a rock stands in the pool's surface: its front there (None where there is none)
        public float RockAtWater(float b)
        {
            if (!Found || b <= RockB0 || b >= RockB1) return None;
            return Mathf.Min(Face(b, W.PoolLevel - .1f), Mathf.Min(Face(b, W.PoolLevel), Face(b, W.PoolLevel + .1f)));
        }

        // ------------------------------------------------------------------ the water over them

        sealed class Sums
        {
            public readonly float[] water = new float[CourseW * CourseH], free = new float[CourseW * CourseH], outward = new float[CourseW * CourseH];
            public readonly float[] late = new float[CourseW * CourseH], struck = new float[CourseW * CourseH];
            public readonly List<Vector4> strikes = new List<Vector4>();
            public int met, struckParcels;

            public void Add(float column, int row, float o, float l, float s)
            {
                float x = column - .5f;
                int i = (int)Mathf.Floor(x);
                float f = x - i;
                for (int e = 0; e < 2; e++, f = 1f - f)
                {
                    int c = i + e;
                    float w = 1f - f;
                    if (c < 0 || c >= CourseW) continue;
                    int k = row * CourseW + c;
                    water[k] += w; outward[k] += w * o; late[k] += w * l; struck[k] += w * s;
                }
            }

            public void AddFree(float column, int row)
            {
                float x = column - .5f;
                int i = (int)Mathf.Floor(x);
                float f = x - i;
                if (i >= 0 && i < CourseW) free[row * CourseW + i] += 1f - f;
                if (i + 1 >= 0 && i + 1 < CourseW) free[row * CourseW + i + 1] += f;
            }
        }

        // a small quick generator, one for each batch (the same numbers on every machine)
        struct Dice
        {
            uint s;
            public Dice(uint seed) { s = seed * 747796405u + 2891336453u; }
            public float Next()
            {
                s = s * 747796405u + 2891336453u;
                uint w = ((s >> (int)((s >> 28) + 4u)) ^ s) * 277803737u;
                return (((w >> 22) ^ w) & 0xFFFFFF) / 16777216f;
            }
            public float Signed() => Next() + Next() + Next() - 1.5f;         // about a normal of 0.5
        }

        void Fall()
        {
            var parts = new Sums[Batches];
            Parallel.For(0, Batches, n => parts[n] = Drop(n, Parcels / Batches / 4, null));
            var first = Added(parts);
            float[] lies = Blur(first.water, 3.5f, 3f), would = Blur(first.free, 3.5f, 3f);
            const float cell = (B1 - B0) / CourseW * Mathf.Deg2Rad * W.BrinkR, few = Parcels * .004f / CourseW;
            var drawn = new float[lies.Length];
            for (int j = 0; j < CourseH; j++)
                for (int c = 1; c < CourseW - 1; c++)
                {
                    int i = j * CourseW + c;
                    float more = (lies[i + 1] + few) / (would[i + 1] + few) - (lies[i - 1] + few) / (would[i - 1] + few);
                    // (not at the fall's two ends: there it would be drawn out to where there never is any)
                    float b = Mathf.Lerp(B0, B1, (c + .5f) / CourseW), inside = Mathf.Min(b - W.FallB0, W.FallB1 - b) * Mathf.Deg2Rad * W.BrinkR;
                    drawn[i] = -Close * Mathf.Clamp(more / (2f * cell), -1.6f, 1.6f) * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.7f, 1.6f, inside));
                }
            Parallel.For(0, Batches, n => parts[n] = Drop(n, Parcels / Batches, drawn));
            var all = Added(parts);
            StruckShare = all.struckParcels / (float)Parcels;
            Resolve(all);
            StrikeCount = all.strikes.Count / 2;
            Strikes = new ComputeBuffer(Mathf.Max(all.strikes.Count, 2), 16);
            if (all.strikes.Count > 0) Strikes.SetData(all.strikes);
            var stands = new float[face.Length];
            for (int k = 0; k < face.Length; k++) stands[k] = W.BrinkR - face[k];
            Rocks = Map("RM waterfall's rocks", RockW, RockH, TextureFormat.RHalf, stands);
        }

        static Sums Added(Sums[] parts)
        {
            var all = parts[0];
            for (int n = 1; n < Batches; n++)
            {
                var p = parts[n];
                for (int k = 0; k < all.water.Length; k++)
                {
                    all.water[k] += p.water[k]; all.free[k] += p.free[k]; all.outward[k] += p.outward[k];
                    all.late[k] += p.late[k]; all.struck[k] += p.struck[k];
                }
                all.strikes.AddRange(p.strikes);
                all.struckParcels += p.struckParcels;
            }
            return all;
        }

        // one batch of `count` parcels, drawn aside as they fall (m/s2, by the course's cells) if `drawn` says how
        Sums Drop(int batch, int count, float[] drawn)
        {
            var sums = new Sums();
            var dice = new Dice((uint)batch * 9176u + 77u);
            const int most = MostStrikes / Batches;
            float rowTall = (W.SheetTop - W.PoolLevel) / (CourseH - 1), slab = W.Slab.y - W.Slab.x;
            for (int n = 0; n < count; n++)
            {
                float b0 = Mathf.Lerp(W.FallB0, W.FallB1, (n * Batches + batch + dice.Next()) / (count * Batches)), deep = dice.Next();
                // where in the body it is: at its front the sheet's own fall, at its back the slower water of the stream's bed
                float y0 = W.SheetTop - W.Slab.x * deep, vr0 = W.BrinkSpeed - slab * deep / W.FallTime + Turbulence * .5f * dice.Signed();
                float va0 = Turbulence * dice.Signed(), vy0 = -W.BrinkDown + Turbulence * .5f * dice.Signed();
                float b = b0, y = y0, r = W.BrinkR, va = va0, vy = vy0, vr = vr0, t = 0f;
                bool struck = false;
                int row = Mathf.Min(CourseH - 1, Mathf.FloorToInt((y0 - W.PoolLevel) / rowTall));
                // the free fall down to the highest rock, in one step
                if (y0 > top)
                {
                    for (; row >= 0 && W.PoolLevel + row * rowTall > top; row--)
                    {
                        float tr = Down(vy0, y0 - W.PoolLevel - row * rowTall), rr = W.BrinkR - vr0 * tr;
                        float column = (b0 + va0 * tr / ((W.BrinkR + rr) * .5f) * Mathf.Rad2Deg - B0) / (B1 - B0) * CourseW;
                        sums.AddFree(column, row);
                        sums.Add(column, row, 0f, 0f, 0f);
                    }
                    t = Down(vy0, y0 - top);
                    y = top;
                    r = W.BrinkR - vr0 * t;
                    b = b0 + va0 * t / ((W.BrinkR + r) * .5f) * Mathf.Rad2Deg;
                    vy = vy0 - 9.81f * t;
                }
                while (row >= 0 && t < Longest)
                {
                    float before = y, bBefore = b, rBefore = r;
                    if (drawn != null)
                    {
                        int c = (int)((b - B0) / (B1 - B0) * CourseW), j = (int)((y - W.PoolLevel) / rowTall + .5f);
                        if (c >= 0 && c < CourseW && j >= 0 && j < CourseH) va += drawn[j * CourseW + c] * Step;
                    }
                    float vyAt = vy - .5f * 9.81f * Step;
                    float nb = b + va * Step / r * Mathf.Rad2Deg, ny = y + vyAt * Step, nr = r - vr * Step;
                    vy -= 9.81f * Step;
                    float part = 1f;
                    if (nr < W.BrinkR - .08f && nr > Face(nb, ny))
                    {
                        // it met the rock: back to where it touched
                        float lo = 0f, hi = 1f;
                        for (int h = 0; h < 6; h++)
                        {
                            float mid = (lo + hi) * .5f;
                            if (Mathf.Lerp(r, nr, mid) > Face(Mathf.Lerp(b, nb, mid), Mathf.Lerp(y, ny, mid))) hi = mid; else lo = mid;
                        }
                        part = lo;
                        nb = Mathf.Lerp(b, nb, lo); ny = Mathf.Lerp(y, ny, lo); nr = Mathf.Lerp(r, nr, lo);
                        var normal = Normal(nb, ny);
                        var v = new Vector3(va, vy, vr);
                        float into = -Vector3.Dot(v, normal);
                        if (into > 0f)
                        {
                            v += (1f + Bounce) * into * normal;
                            v *= Along;
                            if (into > .8f)
                            {
                                var any = new Vector3(dice.Signed(), dice.Signed(), dice.Signed());
                                float d = Vector3.Dot(any, normal);
                                if (d < 0f) any -= 2f * d * normal;
                                v += any * (Scatter * 2f * into);
                                sums.met++;
                                // some of the strikes kept, any of them as likely as another
                                int at = sums.strikes.Count / 2;
                                if (at >= most) at = (int)(dice.Next() * sums.met);
                                var first = new Vector4(nb, ny, nr, into);
                                var second = new Vector4(normal.x, normal.y, normal.z, v.magnitude);
                                if (at < most)
                                {
                                    if (at * 2 >= sums.strikes.Count) { sums.strikes.Add(first); sums.strikes.Add(second); }
                                    else { sums.strikes[at * 2] = first; sums.strikes[at * 2 + 1] = second; }
                                }
                            }
                            va = v.x; vy = v.y; vr = v.z;
                            if (!struck) sums.struckParcels++;
                            struck = true;
                        }
                        nb += normal.x * .004f / nr * Mathf.Rad2Deg; ny += normal.y * .004f; nr -= normal.z * .004f;
                    }
                    b = nb; y = ny; r = nr;
                    float tBefore = t;
                    t += Step * part;
                    // every row it passes on its way down: what became of it there, against its twin that met nothing
                    while (row >= 0)
                    {
                        float at = W.PoolLevel + row * rowTall;
                        if (y > at) break;
                        float f = before > y + 1e-6f ? Mathf.Clamp01((before - at) / (before - y)) : 1f;
                        float bAt = Mathf.Lerp(bBefore, b, f), rAt = Mathf.Lerp(rBefore, r, f), tAt = Mathf.Lerp(tBefore, t, f);
                        float tFree = Down(vy0, y0 - at);
                        float rFree = W.BrinkR - vr0 * tFree;
                        float bFree = b0 + va0 * tFree / ((W.BrinkR + rFree) * .5f) * Mathf.Rad2Deg;
                        sums.AddFree((bFree - B0) / (B1 - B0) * CourseW, row);
                        if (struck) sums.Add((bAt - B0) / (B1 - B0) * CourseW, row, rFree - rAt, tAt - tFree, 1f);
                        else sums.Add(((Mathf.Abs(bAt - bFree) > .03f ? bAt : bFree) - B0) / (B1 - B0) * CourseW, row, 0f, 0f, 0f);
                        row--;
                    }
                }
            }
            return sums;
        }

        // how long a parcel leaving with v (m/s, up) takes to fall h
        static float Down(float v, float h) => (v + Mathf.Sqrt(Mathf.Max(v * v + 2f * 9.81f * h, 0f))) / 9.81f;

        // the sums blurred a little (about 9 cm; where hardly any water passes, 40 cm: what is near it) and made into maps
        void Resolve(Sums s)
        {
            var from = new[] { s.water, s.free, s.water, s.outward, s.late, s.water, s.struck, s.outward, s.late, s.struck };
            var soft = new[] { 1.3f, 1.3f, 6f, 1.3f, 2.5f, 2.5f, 1.3f, 6f, 6f, 6f };
            var to = new float[from.Length][];
            Parallel.For(0, from.Length, n => to[n] = Blur(from[n], soft[n], soft[n] * .8f));
            float[] water = to[0], free = to[1], wide = to[2], o = to[3], l = to[4], lt = to[5], k = to[6], ow = to[7], lw = to[8], kw = to[9];
            float usual = Parcels / ((W.FallB1 - W.FallB0) / (B1 - B0) * CourseW);     // a cell's water where nothing is in its way
            const float across = (B1 - B0) / CourseW * Mathf.Deg2Rad * W.BrinkR;       // a cell (m)
            float tall = (W.SheetTop - W.PoolLevel) / (CourseH - 1);
            var course = new float[CourseW * CourseH * 4];
            var struck = new float[CourseW * CourseH * 2];
            var front = new float[CourseW * CourseH];
            var aside = new float[CourseW * CourseH];
            for (int j = 0; j < CourseH; j++)
            {
                float y = W.PoolLevel + j * tall, fall = W.SheetTop - y;
                float sheet = W.BrinkR - W.BrinkSpeed * (Mathf.Sqrt(W.BrinkDown * W.BrinkDown + 2f * 9.81f * fall) - W.BrinkDown) / 9.81f;
                double passed = 0, would = 0;        // the water between the west end and here, and without the rocks
                float begun = Mathf.Clamp01(fall / W.Slab.x);        // how much of the stream has left the lip by this height
                for (int c = 0; c < CourseW; c++)
                {
                    int i = j * CourseW + c;
                    float w = water[i] + .02f * wide[i] + 1e-6f * usual;
                    float broken = Mathf.Clamp01((k[i] + .02f * kw[i]) / w);
                    struck[i * 2] = broken;
                    // (past the fall's two ends next to none falls either way: against a third of the full stream there, or a
                    // few stray parcels would count as a heap; and at the lip, where none has begun to fall, as much as ever -
                    // taken for none, the sheet's first hand's breadth was cut to shreds there, seen from the bridge)
                    float much = Mathf.Min((water[i] + .02f * usual) / Mathf.Max(free[i] + .02f * usual, .35f * usual * begun), 3f);
                    course[i * 4] = much;
                    struck[i * 2 + 1] = much;
                    aside[i] = (float)(would + free[i] * .5f - passed - water[i] * .5f) / usual * across;
                    course[i * 4 + 3] = (l[i] + .02f * lw[i]) / (lt[i] + .02f * wide[i] + 1e-6f * usual);
                    passed += water[i];
                    would += free[i];
                    // its front: as far out as the water was thrown, and never inside the rock it runs over
                    front[i] = (o[i] + .02f * ow[i]) / w;
                    if (water[i] > .1f * usual) front[i] = Mathf.Max(front[i], (sheet + Clear - Face(Mathf.Lerp(B0, B1, (c + .5f) / CourseW), y)) * Mathf.Clamp01(broken * 5f));
                }
            }
            // that front has no steps: it rises to a ledge from its sides and from above it
            for (int j = 0; j < CourseH; j++)
            {
                for (int c = 1; c < CourseW; c++) front[j * CourseW + c] = Mathf.Max(front[j * CourseW + c], front[j * CourseW + c - 1] - Shoulder * across);
                for (int c = CourseW - 2; c >= 0; c--) front[j * CourseW + c] = Mathf.Max(front[j * CourseW + c], front[j * CourseW + c + 1] - Shoulder * across);
            }
            for (int j = 1; j < CourseH; j++)
                for (int c = 0; c < CourseW; c++) front[j * CourseW + c] = Mathf.Max(front[j * CourseW + c], front[(j - 1) * CourseW + c] - Heap * tall);
            front = Blur(front, 1.6f, 1.2f);
            // (the stream lines smoothed two thirds of a metre up and down, and taken at four fifths: falling water turns in
            // long curves, not in wriggles, and beside a lee its strands would be drawn out into smooth tubes)
            aside = Blur(aside, 1f, 10f);
            for (int i = 0; i < front.Length; i++) { course[i * 4 + 1] = front[i]; course[i * 4 + 2] = aside[i] * .8f; }
            Course = Map("RM waterfall's course", CourseW, CourseH, TextureFormat.RGBAHalf, course);
            Struck = Map("RM waterfall's struck water", CourseW, CourseH, TextureFormat.RGHalf, struck);
            // where it lands: the pool's row, blurred 25 cm along the foot
            float[] lands = Blur(s.water, 3.6f, 0f), landsOut = Blur(s.outward, 3.6f, 0f);
            for (int i = 0; i < CourseW; i++)
            {
                landShare[i] = Mathf.Min(lands[i] / usual, 2f);
                landOut[i] = landsOut[i] / Mathf.Max(lands[i], .03f * usual);
            }
            MakeLand();
        }

        void Free()
        {
            for (int i = 0; i < CourseW; i++)
            {
                float b = Mathf.Lerp(B0, B1, (i + .5f) / CourseW);
                landShare[i] = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(W.FallB0 - .4f, W.FallB0 + .4f, b)) * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(W.FallB1 + .4f, W.FallB1 - .4f, b));
                landOut[i] = 0f;
            }
            Rocks = Map("RM waterfall's rocks (none)", 1, 1, TextureFormat.RHalf, new[] { W.BrinkR - None });
            Course = Map("RM waterfall's course (free)", 1, 1, TextureFormat.RGBAHalf, new[] { 1f, 0f, 0f, 0f });
            Struck = Map("RM waterfall's struck water (none)", 1, 1, TextureFormat.RGHalf, new[] { 0f, 1f });
            Strikes = new ComputeBuffer(2, 16);
            Strikes.SetData(new Vector4[2]);
            MakeLand();
        }

        void MakeLand()
        {
            var land = new float[CourseW * 2];
            for (int i = 0; i < CourseW; i++) { land[i * 2] = landShare[i]; land[i * 2 + 1] = landOut[i]; }
            Land = Map("RM waterfall's landing", CourseW, 1, TextureFormat.RGHalf, land);
        }

        // how much of the water lands at a bearing (1: as much as falls anywhere along the free fall), and how far out of the
        // free fall's foot (m, toward the pit)
        public Vector2 LandAt(float b)
        {
            float x = (b - B0) / (B1 - B0) * CourseW - .5f;
            if (x <= 0f || x >= CourseW - 1f) return Vector2.zero;
            int i = (int)x;
            float f = x - i;
            return new Vector2(Mathf.Lerp(landShare[i], landShare[i + 1], f), Mathf.Lerp(landOut[i], landOut[i + 1], f));
        }

        static float[] Blur(float[] from, float columns, float rows)
        {
            var mid = new float[from.Length];
            var to = new float[from.Length];
            float[] kc = Kernel(columns), kr = Kernel(rows);
            int hc = kc.Length / 2, hr = kr.Length / 2;
            for (int j = 0; j < CourseH; j++)
                for (int i = 0; i < CourseW; i++)
                {
                    float sum = 0f;
                    for (int d = -hc; d <= hc; d++)
                    {
                        int c = i + d;
                        if (c >= 0 && c < CourseW) sum += kc[d + hc] * from[j * CourseW + c];
                    }
                    mid[j * CourseW + i] = sum;
                }
            for (int j = 0; j < CourseH; j++)
                for (int i = 0; i < CourseW; i++)
                {
                    float sum = 0f;
                    for (int d = -hr; d <= hr; d++) sum += kr[d + hr] * mid[Mathf.Clamp(j + d, 0, CourseH - 1) * CourseW + i];
                    to[j * CourseW + i] = sum;
                }
            return to;
        }

        static float[] Kernel(float sigma)
        {
            if (sigma <= 0f) return new[] { 1f };
            int h = Mathf.CeilToInt(sigma * 2.5f);
            var k = new float[h * 2 + 1];
            float sum = 0f;
            for (int d = -h; d <= h; d++) sum += k[d + h] = Mathf.Exp(-d * d / (2f * sigma * sigma));
            for (int d = 0; d < k.Length; d++) k[d] /= sum;
            return k;
        }

        static Texture2D Map(string name, int w, int h, TextureFormat format, float[] data)
        {
            var t = new Texture2D(w, h, format, false, true) { name = name, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var half = new ushort[data.Length];
            for (int i = 0; i < half.Length; i++) half[i] = Mathf.FloatToHalf(data[i]);
            t.SetPixelData(half, 0);
            t.Apply(false, true);
            return t;
        }
    }
}
