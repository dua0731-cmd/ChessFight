using System;
using ChessFight.Gameplay;
using UnityEngine;
using UnityEngine.Rendering;
using R = ChessFight.Network.RoyalWardrobeRules;

namespace ChessFight.PawnRush
{
    // The king's robe laid over the royal wardrobe's ironing board (2026-12-26; the map's maker asked that the floor which rises
    // and sinks under the irons reads as ONE garment being ironed; the user, 12-25: "다리미의 옷은 왕의 예복으로 하고"). A picture
    // only: the folds one hops over stay the grey box's ridges (RidgeTop), their colliders and their times; this draws one
    // cloth whose long folds are those rows. A fold stands where its ridge stands, lies flat under an iron and comes back after
    // it; small wrinkles between the folds go where an iron has just passed and come back a little later. So that this is seen from
    // far away and from behind the folds, too, every point also says how it lies (dye): the foot of a fold is darker, its crest has the
    // velvet's sheen, and where an iron has just passed the pile lies flat and shines like satin (RoyalWardrobeLit.shader, _RwCloth).
    //
    // Everything is a function of the course's clock (ObstacleClock, taken once round IronPeriod as a double before it becomes
    // a float), so every PC sees the same cloth and nothing is sent.
    //
    // The sheet comes from ArtSource/PawnRush/RoyalWardrobe/join/robe.py (Resources/RoyalWardrobe/robe.bytes, little endian):
    //     "ROBE", int nx, nz; float x0, z0, dx, dz       the grid its heights are reckoned on (metres of the section, z north)
    //     float[RidgeRows][3]                            how each fold waves
    //     ushort[nz * nx]                                how much a point may move (0 .. 1): less near the hem
    //     ushort[nz * nx]                                its small wrinkle (0 .. 1 m)
    //     twice (claret velvet; the hem with its gold):  int points, int indices; float4 x, z, u, v each; ushort[indices]
    // heights() in that file is this reckoning once more, for the previews: change both.
    //
    // Weight: 9,900 grid points and 10,700 corners, about a millisecond of one core, and only while the board is on the screen
    // and nearer than SeenWithin.
    public sealed class RoyalWardrobeRobe : MonoBehaviour
    {
        const string File = "RoyalWardrobe/robe";
        // How high the pressed cloth lies over the board, a fold's half width, and how much higher than its ridge it is drawn (the
        // ridge's edges must not come through the round fold).
        const float Lies = .05f, Crest = .43f, Over = 1.14f;
        // Pressed cloth has no small wrinkles for Keep seconds; they are back after Gone.
        const float Keep = 1.1f, Gone = 3f;
        const float SeenWithin = 75f;
        // What a point is measured against lies so many grid steps along the folds and across them (.6 m); so much lower than that is a pit, so much higher a crest.
        const int Beside = 2, Before = 4;
        const float Pit = .16f, Top = .24f;
        static readonly int ClothId = Shader.PropertyToID("_DetailNormalMapScale"); // a number of Lit's own that this shader has no other use for
        // The table of where an iron has just passed: metres and seconds from point to point.
        const float Cell = .6f, Tick = .1f;

        Mesh mesh;
        MeshRenderer view;
        int nx, nz;
        float x0, z0, dx, dz;
        float[] calm, small, high;          // per grid point
        float[] tallA, tallB, offA, offB;   // its two nearest folds: how high they stand there, how far off their crest it lies
        byte[] rowA, rowB;
        int[] column;                       // per grid column: the ridge cell to its west, and how far it is into the next one
        float[] into;
        int[] node;                         // per corner: its grid cell and its place in it
        float[] fx, fz;
        Vector3[] at, up;
        Color32[] dye;                      // per corner: how it lies to what is round it (128: level with it, over: a crest), how freshly it is ironed
        float[] lie, satin;                 // the same per grid point
        Material[] own;
        readonly float[] stand = new float[R.RidgeRows * R.RidgeCols];
        byte[] pressed;                     // [tick][point of the coarse table]
        int px, pz, ticks;
        float[] now;                        // the coarse table at this moment
        int[] cell;
        float[] cu, cv;
        static float[] bell;                // exp(-a^1.7) for a = 0 .. BellEnd
        const int BellSteps = 512;
        const float BellEnd = 4f;

        /// <summary>Lays the robe over the board in the section's frame. Null when its sheet is missing.</summary>
        public static RoyalWardrobeRobe Lay(Transform section, Material velvet, Material hem)
        {
            var sheet = Resources.Load<TextAsset>(File);
            if (sheet == null || velvet == null || hem == null) return null;
            var o = new GameObject("RW king's robe (model)");
            o.transform.SetParent(section, false);
            var robe = o.AddComponent<RoyalWardrobeRobe>();
            if (!robe.Read(sheet.bytes)) { Destroy(o); return null; }
            o.AddComponent<MeshFilter>().sharedMesh = robe.mesh;
            robe.view = o.AddComponent<MeshRenderer>();
            robe.own = new[] { new Material(velvet) { name = "RW robe claret" }, new Material(hem) { name = "RW robe hem" } };
            foreach (var m in robe.own) m.SetFloat(ClothId, 1f);
            robe.view.sharedMaterials = robe.own;
            robe.view.shadowCastingMode = ShadowCastingMode.Off;
            robe.Fold(ObstacleClock.Now);
            return robe;
        }

        public Renderer View => view;

        bool Read(byte[] b)
        {
            if (b.Length < 28 || b[0] != 'R' || b[1] != 'O' || b[2] != 'B' || b[3] != 'E') return false;
            int k = 4;
            nx = BitConverter.ToInt32(b, k);
            nz = BitConverter.ToInt32(b, k + 4);
            x0 = BitConverter.ToSingle(b, k + 8);
            z0 = BitConverter.ToSingle(b, k + 12);
            dx = BitConverter.ToSingle(b, k + 16);
            dz = BitConverter.ToSingle(b, k + 20);
            k += 24;
            int n = nx * nz;
            var waves = new float[R.RidgeRows * 3];
            Buffer.BlockCopy(b, k, waves, 0, waves.Length * 4);
            k += waves.Length * 4;
            calm = Shares(b, ref k, n);
            small = Shares(b, ref k, n);
            high = new float[n];
            lie = new float[n];
            satin = new float[n];
            Folds(waves);
            Table();

            int corners = 0, first = 0;
            for (int part = 0, q = k; part < 2; part++)
            {
                int v = BitConverter.ToInt32(b, q), i = BitConverter.ToInt32(b, q + 4);
                corners += v;
                q += 8 + v * 16 + i * 2;
            }
            at = new Vector3[corners];
            up = new Vector3[corners];
            dye = new Color32[corners];
            node = new int[corners];
            fx = new float[corners];
            fz = new float[corners];
            var uv = new Vector2[corners];
            var faces = new int[2][];
            for (int part = 0; part < 2; part++)
            {
                int v = BitConverter.ToInt32(b, k), count = BitConverter.ToInt32(b, k + 4);
                k += 8;
                for (int i = 0; i < v; i++, k += 16)
                {
                    float x = BitConverter.ToSingle(b, k), z = BitConverter.ToSingle(b, k + 4);
                    uv[first + i] = new Vector2(BitConverter.ToSingle(b, k + 8), BitConverter.ToSingle(b, k + 12));
                    at[first + i] = new Vector3(x, F(R.BoardY) + Lies, z);
                    up[first + i] = Vector3.up;
                    float gx = Mathf.Clamp((x - x0) / dx, 0f, nx - 1.001f), gz = Mathf.Clamp((z - z0) / dz, 0f, nz - 1.001f);
                    node[first + i] = (int)gz * nx + (int)gx;
                    fx[first + i] = gx - (int)gx;
                    fz[first + i] = gz - (int)gz;
                }
                faces[part] = new int[count];
                for (int i = 0; i < count; i++, k += 2) faces[part][i] = first + BitConverter.ToUInt16(b, k);
                first += v;
            }
            mesh = new Mesh { name = "RW king's robe", subMeshCount = 2 };
            mesh.MarkDynamic();
            mesh.SetVertices(at);
            mesh.SetNormals(up);
            mesh.SetColors(dye);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(faces[0], 0, false);
            mesh.SetTriangles(faces[1], 1, false);
            mesh.RecalculateTangents();     // on the flat cloth, once: a fold tilts them too little to matter
            float wide = 2f * F(R.BoardHalf) + 1f, deep = F(R.BoardDeep);
            mesh.bounds = new Bounds(new Vector3(0f, F(R.BoardY) + .4f, F(R.BoardZ0) + deep * .5f), new Vector3(wide, 1.2f, deep));
            return true;
        }

        static float F(double v) => (float)v;

        static float[] Shares(byte[] b, ref int k, int n)
        {
            var a = new float[n];
            for (int i = 0; i < n; i++, k += 2) a[i] = BitConverter.ToUInt16(b, k) / 65535f;
            return a;
        }

        // What does not change with the clock: every grid point's two nearest folds.
        void Folds(float[] waves)
        {
            if (bell == null)
            {
                bell = new float[BellSteps + 2];
                for (int i = 0; i < bell.Length; i++) bell[i] = Mathf.Exp(-Mathf.Pow(i * BellEnd / BellSteps, 1.7f));
            }
            int n = nx * nz;
            tallA = new float[n]; tallB = new float[n]; offA = new float[n]; offB = new float[n];
            rowA = new byte[n]; rowB = new byte[n];
            column = new int[nx];
            into = new float[nx];
            for (int i = 0; i < nx; i++)
            {
                float x = x0 + dx * i;
                int c = Mathf.Clamp(Mathf.FloorToInt((x + F(R.BoardHalf)) / F(R.RidgeCell) - .5f), 0, R.RidgeCols - 2);
                // between two cells the fold runs down within a metre
                float u = Mathf.Clamp01(x - (-F(R.BoardHalf) + F(R.RidgeCell) * (c + 1)) + .5f);
                column[i] = c;
                into[i] = u * u * (3f - 2f * u);
            }
            for (int j = 0; j < nz; j++)
                for (int i = 0; i < nx; i++)
                {
                    int p = j * nx + i;
                    float x = x0 + dx * i, z = z0 + dz * j;
                    int near = Mathf.Clamp(Mathf.FloorToInt((z - F(R.RidgeZ0)) / F(R.RidgePitch)), 0, R.RidgeRows - 2);
                    rowA[p] = (byte)near;
                    rowB[p] = (byte)(near + 1);
                    Off(waves, near, x, z, out tallA[p], out offA[p]);
                    Off(waves, near + 1, x, z, out tallB[p], out offB[p]);
                }
        }

        // How high a fold stands at x and how far a point lies off its crest, in its own half widths: steeper to the north.
        static void Off(float[] waves, int row, float x, float z, out float tall, out float off)
        {
            float a = waves[row * 3], b = waves[row * 3 + 1], c = waves[row * 3 + 2];
            float d = z - (F(R.RidgeZ(row)) + .17f * Mathf.Sin(.42f * x + a) + .09f * Mathf.Sin(1.1f * x + b));
            tall = Over * F(R.RidgeTall) * (.93f + .10f * Mathf.Sin(.7f * x + c));
            off = Mathf.Abs(d) / (Crest * (d < 0f ? 1.25f : .8f));
        }

        // Where an iron stands or has just passed, for every Tick of the irons' period on a coarse grid (once, while loading).
        void Table()
        {
            ticks = Mathf.RoundToInt(F(R.IronPeriod) / Tick);
            px = Mathf.CeilToInt((nx - 1) * dx / Cell) + 1;
            pz = Mathf.CeilToInt((nz - 1) * dz / Cell) + 1;
            int n = px * pz, back = Mathf.RoundToInt(Gone / Tick);
            var fresh = new byte[ticks * n];
            for (int s = 0; s < ticks; s++)
                for (int i = 0; i < R.IronCount; i++)
                {
                    double t = s * (double)Tick;
                    float cx = F(R.IronXAt(i, t)), cz = F(R.IronZAt(i, t)), yaw = F(R.IronYaw(i, t)) * Mathf.Deg2Rad, sin = Mathf.Sin(yaw), cos = Mathf.Cos(yaw);
                    for (int q = 0; q < n; q++)
                    {
                        float ex = x0 + Cell * (q % px) - cx, ez = z0 + Cell * (q / px) - cz;
                        float e = Mathf.Max(Mathf.Abs(ex * sin + ez * cos) / (F(R.IronLong) * .5f), Mathf.Abs(ex * cos - ez * sin) / (F(R.IronWide) * .5f));
                        if (e >= 1.25f) continue;
                        byte k = (byte)(255f * Mathf.Clamp01((1.25f - e) / .25f));
                        if (k > fresh[s * n + q]) fresh[s * n + q] = k;
                    }
                }
            pressed = new byte[ticks * n];
            for (int d = 0; d < back; d++)
            {
                float u = 1f - Mathf.Clamp01((d * Tick - Keep) / (Gone - Keep));
                int share = Mathf.RoundToInt(256f * u * u * (3f - 2f * u));
                if (share == 0) continue;
                for (int s = 0; s < ticks; s++)
                {
                    int from = ((s - d + ticks) % ticks) * n, to = s * n;
                    for (int q = 0; q < n; q++)
                    {
                        int f = fresh[from + q];
                        if (f == 0) continue;
                        f = f * share >> 8;
                        if (f > pressed[to + q]) pressed[to + q] = (byte)f;
                    }
                }
            }
            now = new float[n];
            int points = nx * nz;
            cell = new int[points];
            cu = new float[points];
            cv = new float[points];
            for (int p = 0; p < points; p++)
            {
                float gx = Mathf.Min(p % nx * dx / Cell, px - 1.001f), gz = Mathf.Min(p / nx * dz / Cell, pz - 1.001f);
                cell[p] = (int)gz * px + (int)gx;
                cu[p] = gx - (int)gx;
                cv[p] = gz - (int)gz;
            }
        }

        void LateUpdate()
        {
            if (view == null || !view.isVisible) return;
            var eye = Camera.main;
            if (eye != null)
            {
                Vector3 e = transform.InverseTransformPoint(eye.transform.position);
                if ((e - mesh.bounds.ClosestPoint(e)).sqrMagnitude > SeenWithin * SeenWithin) return;
            }
            Fold(ObstacleClock.Now);
        }

        void OnDestroy()
        {
            if (mesh != null) Destroy(mesh);
            if (own != null)
                foreach (var m in own) Destroy(m);
        }

        // The cloth at a second of the clock.
        void Fold(double time)
        {
            double t = time % R.IronPeriod;
            if (t < 0) t += R.IronPeriod;
            for (int row = 0; row < R.RidgeRows; row++)
                for (int c = 0; c < R.RidgeCols; c++)
                    stand[row * R.RidgeCols + c] = 1f - F(R.RidgeFlat(row, c, t));
            float tick = F(t) / Tick;
            int s0 = (int)tick % ticks, s1 = (s0 + 1) % ticks, n = px * pz;
            float between = tick - (int)tick;
            for (int q = 0; q < n; q++)
            {
                float a = pressed[s0 * n + q];
                now[q] = 1f - (a + (pressed[s1 * n + q] - a) * between) / 255f;
            }

            const float step = BellSteps / BellEnd;
            for (int j = 0, p = 0; j < nz; j++)
                for (int i = 0; i < nx; i++, p++)
                {
                    int c = column[i];
                    float u = into[i], h = 0f;
                    int r = rowA[p] * R.RidgeCols + c;
                    float s = stand[r] + (stand[r + 1] - stand[r]) * u;
                    if (s > .002f)
                    {
                        float a = offA[p] / (1f + .8f * (1f - s)) * step;
                        if (a < BellSteps) { int k = (int)a; h = tallA[p] * s * (bell[k] + (bell[k + 1] - bell[k]) * (a - k)); }
                    }
                    r = rowB[p] * R.RidgeCols + c;
                    s = stand[r] + (stand[r + 1] - stand[r]) * u;
                    if (s > .002f)
                    {
                        float a = offB[p] / (1f + .8f * (1f - s)) * step;
                        if (a < BellSteps) { int k = (int)a; h = Mathf.Max(h, tallB[p] * s * (bell[k] + (bell[k + 1] - bell[k]) * (a - k))); }
                    }
                    int q = cell[p];
                    float north = now[q + px] + (now[q + px + 1] - now[q + px]) * cu[p], south = now[q] + (now[q + 1] - now[q]) * cu[p];
                    float rough = south + (north - south) * cv[p], w = small[p] * rough;
                    satin[p] = (1f - rough) * calm[p];
                    // the long folds and the small wrinkles melt into each other
                    if (w > .003f) h = h < .003f ? w : (float)Math.Pow(h * h * h + w * w * w, 1.0 / 3.0);
                    high[p] = h * calm[p];
                }

            for (int j = 0, p = 0; j < nz; j++)
            {
                int s = Mathf.Max(j - Before, 0) * nx, n0 = Mathf.Min(j + Before, nz - 1) * nx;
                for (int i = 0; i < nx; i++, p++)
                {
                    float round = .25f * (high[s + i] + high[n0 + i] + high[p - i + Mathf.Max(i - Beside, 0)] + high[p - i + Mathf.Min(i + Beside, nx - 1)]) - high[p];
                    lie[p] = .5f - .5f * round / (round > 0f ? Pit : Top);
                }
            }

            float floor = F(R.BoardY) + Lies, ax = .5f / dx, az = .5f / dz;
            for (int i = 0; i < at.Length; i++)
            {
                int p = node[i];
                float u = fx[i], v = fz[i];
                float h00 = high[p], h10 = high[p + 1], h01 = high[p + nx], h11 = high[p + nx + 1];
                at[i].y = floor + (h00 + (h10 - h00) * u) * (1f - v) + (h01 + (h11 - h01) * u) * v;
                dye[i].r = Between(lie, p, u, v);
                dye[i].g = Between(satin, p, u, v);
                // its slope from the points on either side of the nearest grid point
                int g = p + (u > .5f ? 1 : 0) + (v > .5f ? nx : 0), gi = g % nx, gj = g / nx;
                float sx = high[gi < nx - 1 ? g + 1 : g] - high[gi > 0 ? g - 1 : g], sz = high[gj < nz - 1 ? g + nx : g] - high[gj > 0 ? g - nx : g];
                float a = -sx * ax, b = -sz * az, l = 1f / Mathf.Sqrt(a * a + b * b + 1f);
                up[i].x = a * l;
                up[i].y = l;
                up[i].z = b * l;
            }
            mesh.SetVertices(at, 0, at.Length, MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices);
            mesh.SetNormals(up, 0, up.Length, MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices);
            mesh.SetColors(dye, 0, dye.Length, MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices);
        }

        // A share kept on the grid at a corner of the mesh, as a byte.
        byte Between(float[] a, int p, float u, float v)
        {
            float south = a[p] + (a[p + 1] - a[p]) * u, north = a[p + nx] + (a[p + nx + 1] - a[p + nx]) * u;
            return (byte)(255f * Mathf.Clamp01(south + (north - south) * v) + .5f);
        }
    }
}
