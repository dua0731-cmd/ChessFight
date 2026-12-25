using System.Collections.Generic;
using UnityEngine;
using B = ChessFight.PawnRush.FlagDrillYardBuilder;
using T = ChessFight.PawnRush.FlagDrillYardTimes;

namespace ChessFight.PawnRush
{
    // R1080 (12-18, the user: "깃발이 올라가는 장면이 부자연 스러워 연출을 넣고 실제로 줄을 잡아 당길 때 올라갈 수 있게 줄을
    // 넣고 실사처럼 올라가게 해 · 줄 잡아 당기는 기물 애니메이션을 손 위치 애니메이션을 실사로 넣어주고 줄을 실제 줄 같이
    // 바꿔"). How a halyard's flags go up, as a pure function of the shared clock (rule 7: nothing integrated, nothing sent).
    // The halyard's judgement - the fence, its 0.6 s heave, its 2.2 / 4.4 s haul, the trip - stays T.Rope's; only the
    // pictures follow this:
    //  - the flags rise by the rope the crew takes in, hand over hand: Speed a second on average, faster while a hand pulls
    //    and slower as it changes grip (Pulse), so a flag climbs in surges. Rope taken in = how far the flag is above its
    //    rest; it stops where the mast's top block (the builder's flag top) stops it, and the crew holds it there.
    //  - before they haul, the flags hang furled at the top of the masts' iron feet (RestY), clipped to the halyard; the
    //    heave takes up the slack (Snatch) and the flag breaks out in the wind as it starts up.
    //  - when the crew lets go, the flag's weight runs the halyard back out: it drops, faster and faster, thumps onto the
    //    foot block, bounces and is furled again.
    // A realistic crew cannot pull 13 m of rope in 2.2 s, so a flag no longer reaches the mast's top on every haul: on the
    // side aisles it climbs about 2.5 m, in the middle aisle about 5 m (Speed sets it).
    // 12-18 later (the user, at the crew close up: "너무 정신없이 잡아당겨"): the hands regripped every 0.36 s (1.9 m/s over
    // 0.34 m), surging +-30 %, the two men in step - now 1.1 m/s over 0.40 m strokes (0.73 s a hand), +-15 %, the two men
    // half a grip apart, the body's rock and the chest's turn halved.
    public static class FlagDrillYardHoist
    {
        public enum Stage { Rest, Heave, Haul, Fall }

        public static float Speed = 1.1f;          // metres of rope a second, hand over hand (two men, steady; was 1.9)
        public const float Pulse = .15f;           // +- of Speed through each hand's stroke (was .3)
        public const float Grip = .40f;            // rope between one hand's grip and the other's (was .34)
        public const float Stroke = .46f;          // how far one hand pulls before it lets go (the hands overlap .06; was .40)
        public const float Reach = .28f;           // where a hand takes the rope, metres ahead of the man's feet
        public const float Back = Reach - Stroke;  // where it lets go (by the hip)
        public const float Snatch = .12f;          // the slack the heave takes up
        public const float LetGo = .25f;           // after the haul: the rope runs out of the opened hands
        public const float FootTop = 2.1f;         // top of the mast foot model (Z1_A08_mast_foot: iron to 0.96 m, its cleat to 1.79 m)
        public static readonly float[] FlagH = { 1f, 1.6f, 1f };   // the flags' heights by aisle (FlagDrillYardBuilder.Devices)

        public static float Ease(float k) { k = Mathf.Clamp01(k); return k * k * (3f - 2f * k); }

        // The truck sheaves sit under the masts' finials (Z1_A09 from 15.1 m): no higher than this (a flag at its top -
        // only reached if Speed is raised - would hang its top corner level with the truck).
        public const float TruckMax = 14.95f;

        // A flag's middle at rest: furled just over the mast's iron foot.
        public static float RestY(int aisle) => FootTop + FlagH[aisle] * .5f + .06f;

        // Seconds since this halyard's heave began (within its 10.6 s round) and how long its heave and haul last.
        static float Since(int row, int aisle, double t, out float span)
        {
            float u = (float)T.Mod(t - T.RowAt[row], T.RopeCycle), start = 0f;
            for (int k = 0; k < 3; k++)
            {
                int a = row % 2 == 0 ? k : 2 - k;
                if (a == aisle) break;
                start += T.Heave + T.Haul[a];
            }
            span = T.Heave + T.Haul[aisle];
            return (float)T.Mod(u - start, T.RopeCycle);
        }

        // Rope taken in `tau` seconds into the haul (before the top block stops it).
        public static float Hauled(float tau)
        {
            float p = 2f * Grip / Speed, phi = 2f * Mathf.PI * .33f;
            return Snatch + Speed * tau + Pulse * Speed * p / (2f * Mathf.PI) * (Mathf.Sin(2f * Mathf.PI * tau / p - phi) + Mathf.Sin(phi));
        }

        // How far the aisle's flags are above RestY at `t` (the rope taken in), `rise` the most the top block allows; the
        // stage and the seconds into it. `peak` is where this haul took them (the fall starts there).
        public static float Taken(int row, int aisle, double t, float rise, out Stage stage, out float local, out float peak)
        {
            float since = Since(row, aisle, t, out float span);
            peak = Mathf.Min(rise, Hauled(T.Haul[aisle]));
            if (since < T.Heave)
            {
                stage = Stage.Heave;
                local = since;
                return Mathf.Min(rise, Snatch * Ease(since / T.Heave));
            }
            if (since < span)
            {
                stage = Stage.Haul;
                local = since - T.Heave;
                return Mathf.Min(rise, Hauled(local));
            }
            local = since - span;
            float x = local - LetGo, drop = Drop(peak);
            stage = Stage.Fall;
            if (x < 0f) return peak;
            if (x < drop) { float k = x / drop; return peak * (1f - k * k); }
            float y = x - drop;
            if (y < Settle) return Mathf.Min(.16f, .04f + .05f * peak) * Mathf.Exp(-5f * y) * Mathf.Abs(Mathf.Sin(Mathf.PI * y / .22f));
            stage = Stage.Rest;
            return 0f;
        }

        public static float Taken(int row, int aisle, double t, float rise) => Taken(row, aisle, t, rise, out _, out _, out _);

        public const float Settle = .9f;           // the bounce and the furling after the drop
        // The drop: a little slower than a free fall (the halyard runs through two blocks).
        public static float Drop(float peak) => .2f + .55f * Mathf.Sqrt(Mathf.Max(peak, .01f));

        // How far a flag is broken out (its fly, 0.18 furled .. 1 flying).
        public static float Unfurl(Stage stage, float local, float peak)
        {
            const float Furled = .18f;
            switch (stage)
            {
                case Stage.Haul: return Furled + (1f - Furled) * Ease(local / .9f);
                case Stage.Fall:
                    float y = local - LetGo - Drop(peak);
                    return y < 0f ? 1f : 1f - (1f - Furled) * Ease(y / .8f);
                default: return Furled;
            }
        }

        // Where hand `hand` (0 or 1) of a hauler is along his front (metres ahead of his feet) when `s` of rope is in;
        // gripped: on the rope and moving with it; otherwise on its way forward to take a new grip (`arc` 0..1..0).
        public static float Hand(float s, int hand, out bool gripped, out float arc)
        {
            float c = (s / Grip - hand) * .5f;
            float f = c - Mathf.Floor(c), pull = Stroke / (2f * Grip);
            if (f < pull)
            {
                gripped = true;
                arc = 0f;
                return Reach - f * 2f * Grip;
            }
            float p = (f - pull) / (1f - pull);
            gripped = false;
            arc = Mathf.Sin(Mathf.PI * p);
            return Mathf.Lerp(Back, Reach, Ease(p));
        }
    }

    // A rope drawn as a tube along a line of points, its picture a laid three-strand rope whose twist rides on the rope
    // (each point's `m`, metres along the rope itself: moving rope moves its twist). Pictures only: no collider.
    public sealed class RopeTube
    {
        const int Sides = 6;
        public const float Lay = .12f;              // metres for one turn of the strands

        readonly Transform tr;
        readonly MeshRenderer renderer;
        readonly Mesh mesh;
        readonly float radius;
        readonly List<Vector3> at = new List<Vector3>();
        readonly List<float> along = new List<float>();
        Vector3[] verts = new Vector3[0], normals = new Vector3[0];
        Vector2[] uvs = new Vector2[0];
        int[] tris = new int[0];
        int rings = -1, capacity;
        static readonly float[] ringCos = new float[Sides + 1], ringSin = new float[Sides + 1];

        static RopeTube()
        {
            for (int j = 0; j <= Sides; j++)
            {
                float a = j * (2f * Mathf.PI / Sides);
                ringCos[j] = Mathf.Cos(a);
                ringSin[j] = Mathf.Sin(a);
            }
        }

        public MeshRenderer Renderer => renderer;

        public RopeTube(Transform parent, string name, float radius, Material material)
        {
            this.radius = radius;
            var go = new GameObject(name);   // " (model)" in the name: a picture of the dressing, never covered as grey box
            tr = go.transform;
            tr.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh = new Mesh { name = name };
            mesh.MarkDynamic();
            renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
        }

        // Lays the rope along `points` (world), `m` metres along the rope at each.
        public void Set(List<Vector3> points, List<float> m, Material material)
        {
            if (renderer.sharedMaterial != material) renderer.sharedMaterial = material;
            at.Clear();
            along.Clear();
            for (int i = 0; i < points.Count; i++)
            {
                if (at.Count > 0 && (points[i] - at[at.Count - 1]).sqrMagnitude < 1e-5f) continue;
                at.Add(points[i]);
                along.Add(m[i]);
            }
            int n = at.Count;
            renderer.enabled = n >= 2;
            if (n < 2) return;
            int perRing = Sides + 1;
            if (n > capacity)
            {
                // room for more rings than asked (the coil grows as rope comes in): no new arrays every frame
                capacity = Mathf.NextPowerOfTwo(n);
                verts = new Vector3[capacity * perRing];
                normals = new Vector3[capacity * perRing];
                uvs = new Vector2[capacity * perRing];
                tris = new int[(capacity - 1) * Sides * 6];
                int t = 0;
                for (int i = 0; i < capacity - 1; i++)
                    for (int j = 0; j < Sides; j++)
                    {
                        int a = i * perRing + j, b = a + perRing;
                        tris[t++] = a; tris[t++] = b; tris[t++] = a + 1;
                        tris[t++] = a + 1; tris[t++] = b; tris[t++] = b + 1;
                    }
            }
            Vector3 normal = Vector3.zero;
            for (int i = 0; i < n; i++)
            {
                Vector3 tangent = (at[Mathf.Min(i + 1, n - 1)] - at[Mathf.Max(i - 1, 0)]).normalized;
                if (i == 0)
                {
                    normal = Vector3.Cross(tangent, Mathf.Abs(tangent.y) < .9f ? Vector3.up : Vector3.right).normalized;
                }
                else
                {
                    normal = (normal - tangent * Vector3.Dot(normal, tangent)).normalized;   // carried along, no twist
                    if (normal.sqrMagnitude < .5f) normal = Vector3.Cross(tangent, Vector3.up).normalized;
                }
                // (12-23: the ring's two directions turned into the tube's frame once, not each of its corners. The engine was asked
                // for every corner, some 70,000 a frame for the yard's 18 halyards: 8 - 14 ms of every PC's frame)
                Vector3 p = tr.InverseTransformPoint(at[i]), across = tr.InverseTransformDirection(normal),
                        over = tr.InverseTransformDirection(Vector3.Cross(tangent, normal));
                float v = along[i] / Lay;
                for (int j = 0, k = i * perRing; j <= Sides; j++, k++)
                {
                    float c = ringCos[j], s = ringSin[j];
                    float dx = across.x * c + over.x * s, dy = across.y * c + over.y * s, dz = across.z * c + over.z * s;
                    verts[k].x = p.x + dx * radius;
                    verts[k].y = p.y + dy * radius;
                    verts[k].z = p.z + dz * radius;
                    normals[k].x = dx;
                    normals[k].y = dy;
                    normals[k].z = dz;
                    uvs[k].x = (float)j / Sides;
                    uvs[k].y = v;
                }
            }
            if (n != rings) mesh.Clear();
            mesh.SetVertices(verts, 0, n * perRing);
            mesh.SetNormals(normals, 0, n * perRing);
            mesh.SetUVs(0, uvs, 0, n * perRing);
            if (n != rings) mesh.SetTriangles(tris, 0, (n - 1) * Sides * 6, 0);
            rings = n;
            mesh.RecalculateBounds();
        }
    }

    // The halyards' rope: a hemp three-strand rope's picture (made here, so it needs no asset) and the materials.
    public static class FlagDrillYardRope
    {
        static Texture2D picture;

        public static Texture2D Picture()
        {
            if (picture != null) return picture;
            const int U = 64, V = 128;   // u round the rope, v along one lay
            var t = new Texture2D(U, V, TextureFormat.RGBA32, true) { name = "FDY halyard rope", wrapMode = TextureWrapMode.Repeat, anisoLevel = 4 };
            var px = new Color32[U * V];
            var hemp = new Color(.74f, .58f, .37f);
            var rnd = new System.Random(1218);
            var fibre = new float[97];
            for (int i = 0; i < fibre.Length; i++) fibre[i] = (float)rnd.NextDouble();
            for (int y = 0; y < V; y++)
                for (int x = 0; x < U; x++)
                {
                    float u = (x + .5f) / U, v = (y + .5f) / V;
                    float a = 3f * (u + v);                        // three strands laid right-handed
                    float across = a - Mathf.Floor(a);             // 0 .. 1 across a strand
                    float round = Mathf.Pow(Mathf.Sin(Mathf.PI * across), .55f);
                    // the yarns of a strand, laid the other way at a shallow angle
                    int strand = ((int)Mathf.Floor(a) % 3 + 3) % 3;
                    float f = fibre[(strand * 9 + (int)Mathf.Floor(across * 9f)) % fibre.Length];
                    float grain = .9f + .1f * f + .05f * (float)(rnd.NextDouble() - .5);
                    float shade = (.42f + .58f * round) * grain;
                    var c = hemp * shade;
                    px[y * U + x] = new Color32((byte)(Mathf.Clamp01(c.r) * 255f), (byte)(Mathf.Clamp01(c.g) * 255f), (byte)(Mathf.Clamp01(c.b) * 255f), 255);
                }
            t.SetPixels32(px);
            t.Apply(true, false);
            return picture = t;
        }

        // The rope, or (warning) the rope dyed the warning red the heave shows (the builder's warning colour, Look.Comb).
        public static Material Make(bool warning)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) return null;
            var m = new Material(shader) { name = warning ? "FDY halyard rope (heave)" : "FDY halyard rope", enableInstancing = true };
            m.SetTexture("_BaseMap", Picture());
            m.SetColor("_BaseColor", warning ? new Color(1f, .42f, .34f) : Color.white);
            m.SetFloat("_Smoothness", .16f);
            m.SetFloat("_Metallic", 0f);
            AfterOpaque(m);
            if (warning)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", new Color(.55f, .1f, .07f));
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            return m;
        }

        // Drawn after the opaque pass, solid all the same (One / Zero, depth written): the screen-space ambient occlusion
        // (PC_Renderer, radius 0.25 m) darkens a 3.6 cm rope lying on the gravel or along a mast to a black line, and it
        // does not reach this queue (KnightStablesDressing's hay wisps, R1095).
        static void AfterOpaque(Material m)
        {
            m.SetFloat("_Surface", 1f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.One);
            m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.Zero);
            m.SetFloat("_ZWrite", 1f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent - 20;
        }

        // A plain lit colour (the blocks' wood and pins when the kit's block model is missing).
        public static Material Plain(string name, Color colour, float metallic, float smoothness)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) return null;
            var m = new Material(shader) { name = name, enableInstancing = true };
            m.SetColor("_BaseColor", colour);
            m.SetFloat("_Metallic", metallic);
            m.SetFloat("_Smoothness", smoothness);
            return m;
        }

        // The sheaves at the mast tops and the fairlead block by the hands: dark iron.
        public static Material Iron()
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) return null;
            var m = new Material(shader) { name = "FDY halyard sheave", enableInstancing = true };
            m.SetColor("_BaseColor", new Color(.16f, .16f, .17f));
            m.SetFloat("_Metallic", .6f);
            m.SetFloat("_Smoothness", .35f);
            return m;
        }
    }

    // ② One halyard's two hoisters, its rope and the halyards up its two masts (moved here from FlagDrillYardPeople,
    // R1080 12-18). The crew hauls hand over hand: the man nearer the block faces it and hauls the block's mast's line,
    // the man by the other mast turns to it and hauls that one, and the rope they take in falls into a coil between them
    // - so both flags go up as the rope comes in, and run down as it runs out. Each frame (after the Animation has posed
    // the body from the clip):
    //  - each hand is put on the rope by a two-bone arm IK (upper arm, forearm), takes a grip ahead, pulls it back to the
    //    hip moving with the rope, lets go and reaches forward over the other hand for the next grip (FlagDrillYardHoist.Hand);
    //    the chest turns a little with each pull; the body holds the haul clip's sat-back pose.
    //  - one rope, drawn as one tube: from the clip on the block's mast's flag up over the truck sheave under the finial,
    //    down the mast and over the iron foot, round the foot block's sheave, across the gravel through the fists into
    //    the coil, out of it through the other man's fists, round the far mast's foot sheave and up over its truck to its
    //    flag. Slack it lies on the gravel from the foot blocks, the heave lifts it. The four sheaves turn with the rope
    //    (the rope taken in over their groove's radius), their wood and rivets showing it.
    //  - R1080 12-18 (the user: "이런 부분 줄이 끊어져 보여 상호작용 하게 만들어"): the kit's foot block (Z1_A10: a box round a
    //    sheave turned to the mast, its top closed) could not take the rope, so it ended at the box. The foot blocks are
    //    made here instead - a grooved wooden sheave between two iron straps on a pin, bolted to the mast's foot - the
    //    kit's block and the builder's grey one stay, unseen.
    //  - each flag's lower part (the downhaul) runs down to the cleat on its side of the mast (the foot model's own on the
    //    -x face, one like it made here on the +x face), figure-eights round its two pegs and hangs on it in a coil, the
    //    coil paying out as the flag climbs and taking it back as it runs down.
    // The fence (the judgement) stays the builder's straight line; near the men the drawn rope leaves it by about 0.25 m.
    public sealed class HalyardCrew : PersonClock
    {
        const float Spacing = 1.1f, RopeR = .017f, Lat = .03f, FistOff = .065f, CoilR0 = .05f, CoilR1 = .26f, CoilBase = 1.2f;
        // Where the rope runs (rope centres): on the mast `LegX` from its axis (between the mast and the flag's hoist), the
        // flag's part `FlagSide` and the free part `FreeSide` off the rope's line in z (the free part clear of the cleat's
        // 0.05 m and of the flag's cloth), over the truck from one to the other; up from the foot sheave `UpRun` out (clear
        // of the iron sleeve's 0.41 m bands), round the foot sheave at `FootR`.
        const float LegX = .385f, UpRun = .45f, FootR = .085f, FlagSide = -.04f, FreeSide = .09f, TruckR = (FreeSide - FlagSide) * .5f;
        // The mast foot's cleat (Z1_A08_mast_foot, on the mast's -x face of every foot; measured 12-18): a bar on the mast
        // (0.345 - 0.395 m out, 1.43 - 1.77 m, 0.1 m wide) and two pegs out of it to 0.455 m, centred 1.44 and 1.76 m,
        // 0.05 m high. The downhaul figure-eights round the pegs at `PegR` (between the bar and the pegs' ends).
        const float PegLow = 1.44f, PegHigh = 1.76f, PegR = .425f, PegA = .067f, PegB = .042f;

        // A sheave turning on its pin: degrees a metre of rope (signed), from its rest.
        sealed class Sheave
        {
            public Transform wheel;
            public Quaternion rest;
            public float perMetre;
        }

        sealed class Man
        {
            public Transform pivot, chest;
            public Transform[] upper = new Transform[2], fore = new Transform[2], hand = new Transform[2];   // 0 right, 1 left
            public Vector3[] handAxis = new Vector3[2];   // the hand bone's direction in its own frame
            public string side;
            public float facing;                          // +1 hauls toward +x (content), -1 toward -x
            public Vector3[] fist = new Vector3[2];
            public bool[] holds = new bool[2];
            public float[] q = new float[2];
            public float lag;                             // rope metres added to this man's hand cycle: the two are not in step
        }

        Transform content;
        Halyards halyards;
        int row, aisle;
        float dir, lowX, highX;
        Man[] men = new Man[0];
        RopeTube cross;
        readonly RopeTube[] downhauls = new RopeTube[2];   // per mast: the flag's lower part down to the cleat
        readonly Sheave[] sheaves = new Sheave[4];         // the foot blocks (block's mast, far mast), the trucks (the same)
        float spare;                                       // the downhaul's coil at rest: the most this haul takes, and some
        [SerializeField] Material rope, heave, iron;  // fields, so the yard's lighting points them at its twins
        double now;
        bool ready;
        FlagDrillYardHoist.Stage lastStage = (FlagDrillYardHoist.Stage)(-1);

        readonly List<Vector3> pts = new List<Vector3>(256);
        readonly List<Vector3> ground = new List<Vector3>(256);
        readonly List<float> ms = new List<float>(256);
        readonly List<int> sideOf = new List<int>(256);   // 0 the block's side, 1 the coil, 2 the far mast's side
        readonly List<Vector3> anchorsA = new List<Vector3>(2), groundA = new List<Vector3>(2), anchorsB = new List<Vector3>(2), groundB = new List<Vector3>(2);
        readonly List<Vector3> path = new List<Vector3>(48);

        public void Configure(FlagDrillYardDressing d, Transform contentRoot, int rowIndex, int aisleIndex, List<Transform> crew,
                              Material ropeMaterial, Material heaveMaterial, Material ironMaterial)
        {
            content = contentRoot;
            row = rowIndex;
            aisle = aisleIndex;
            rope = ropeMaterial;
            heave = heaveMaterial;
            iron = ironMaterial;
            halyards = content.GetComponentInChildren<Halyards>(true);
            lowX = T.RopeLowX(row, aisle);
            highX = T.RopeHighX(row, aisle);
            dir = Mathf.Sign(highX - lowX);
            float z = B.MastZ[row];
            // the man farther from the far mast first (he hauls the block's line), the one by the far mast last
            crew.Sort((p, q) => Mathf.Abs(q.localPosition.x - highX).CompareTo(Mathf.Abs(p.localPosition.x - highX)));
            men = new Man[crew.Count];
            if (crew.Count == 2)
            {
                // back to back and sitting back on the rope, 0.8 m apart their bearskins met: the man hauling the block's
                // line steps 0.3 m further toward it (the man by the far mast stays where he was placed; further, the middle
                // aisle's man stands on the route's arrow)
                var lp0 = crew[0].localPosition;
                crew[0].localPosition = new Vector3(crew[1].localPosition.x - dir * Spacing, lp0.y, lp0.z);
            }
            for (int i = 0; i < crew.Count; i++)
            {
                var m = men[i] = new Man { pivot = crew[i], lag = i * FlagDrillYardHoist.Grip * .5f };
                bool last = i == crew.Count - 1 && crew.Count > 1;
                m.facing = last ? dir : -dir;
                // closer to the rope (0.45 -> 0.3 m off its line) so the hands reach it; the last turns to his own mast
                var lp = m.pivot.localPosition;
                m.pivot.localPosition = new Vector3(lp.x, lp.y, z - .30f);
                if (last) m.pivot.localRotation = Quaternion.AngleAxis(180f, Vector3.up) * m.pivot.localRotation;
                // the rope (+z) on his right when he faces -x
                m.side = m.facing < 0f ? "_R" : "_L";
                m.chest = Bone(m.pivot, "chest");
                string[] s = { ".R", ".L" };
                for (int h = 0; h < 2; h++)
                {
                    m.upper[h] = Bone(m.pivot, "upper_arm" + s[h]);
                    m.fore[h] = Bone(m.pivot, "forearm" + s[h]);
                    m.hand[h] = Bone(m.pivot, "hand" + s[h]);
                    if (m.hand[h] != null && m.fore[h] != null)
                        m.handAxis[h] = m.hand[h].InverseTransformDirection((m.hand[h].position - m.fore[h].position).normalized);
                }
            }
            // the builder's straight rope, its slack line and its grey block, and the kit's foot block on the block's mast
            // (its sheave cannot take the rope), give way to the drawn rope and the blocks made below
            string name = " " + (row + 1) + "." + (aisle + 1);
            var kitA = new Vector3(lowX + dir * (B.MastR + .17f), .225f, z);
            Renderer kit = null;
            foreach (var t in content.GetComponentsInChildren<Transform>(true))
            {
                bool isKit = t.parent == content && t.name.StartsWith("Z1_A10_halyard_block", System.StringComparison.Ordinal)
                             && (t.localPosition - kitA).sqrMagnitude < .09f;
                if (!isKit && t.name != "FDY halyard taut" + name && t.name != "FDY halyard slack" + name && t.name != "FDY halyard block" + name)
                    continue;
                foreach (var r in t.GetComponentsInChildren<Renderer>(true))
                {
                    if (isKit && kit == null) kit = r;
                    r.enabled = false;
                }
            }
            // the kit's own iron, wood and brass for the blocks (the yard's lighting twins them with the rest)
            Material ironM = iron, woodM = null, brassM = null;
            if (kit != null)
                foreach (var mt in kit.sharedMaterials)
                {
                    if (mt == null) continue;
                    string n = mt.name.ToLowerInvariant();
                    if (n.Contains("iron")) ironM = mt;
                    else if (n.Contains("wood")) woodM = mt;
                    else if (n.Contains("gold")) brassM = mt;
                }
            if (woodM == null) woodM = FlagDrillYardRope.Plain("FDY halyard sheave wood", new Color(.55f, .36f, .2f), 0f, .3f);
            if (brassM == null) brassM = FlagDrillYardRope.Plain("FDY halyard pin", new Color(.85f, .66f, .25f), .9f, .55f);
            cross = new RopeTube(transform, "FDY halyard rope (model)", RopeR, rope);
            for (int e = 0; e < 2; e++)
            {
                downhauls[e] = new RopeTube(transform, "FDY halyard downhaul (model)", RopeR, rope);
                sheaves[e] = FootBlock(e, ironM, woodM, brassM);
                sheaves[e + 2] = TruckBlock(e, ironM, woodM, brassM);
                Cleat(e, ironM);
            }
            spare = Mathf.Min(Rise(), FlagDrillYardHoist.Hauled(T.Haul[aisle])) + .6f;
            ready = true;
        }

        static Transform Bone(Transform man, string name)
        {
            foreach (var t in man.GetComponentsInChildren<Transform>(true))
                if (t.name == name) return t;
            return null;
        }

        float Top() => halyards != null ? halyards.FlagTop(row * 3 + aisle) : 14.5f;
        float Rise() => Top() - FlagDrillYardHoist.RestY(aisle);
        float Truck() => Mathf.Min(Top() + FlagDrillYardHoist.FlagH[aisle] * .5f + .14f, FlagDrillYardHoist.TruckMax);

        public override void PosePicture(double time)
        {
            now = time;
            if (!ready) return;
            float s = FlagDrillYardHoist.Taken(row, aisle, time, Rise(), out var stage, out float local, out float peak);
            foreach (var m in men)
            {
                if (m.pivot == null) continue;
                switch (stage)
                {
                    case FlagDrillYardHoist.Stage.Heave: Show(m.pivot, "heave" + m.side, local); break;
                    case FlagDrillYardHoist.Stage.Haul:
                        // the haul clip's pose part way back (its deepest lean put the two bearskins together), a little deeper
                        // with each pull (the arms do the hauling)
                        float c = (s + m.lag) / (2f * FlagDrillYardHoist.Grip);
                        Show(m.pivot, "haul" + m.side, .31f + .02f * Mathf.Sin(2f * Mathf.PI * c));
                        break;
                    case FlagDrillYardHoist.Stage.Fall when local < .6f: Show(m.pivot, "release" + m.side, local); break;
                    default:
                        int i = System.Array.IndexOf(men, m);
                        Show(m.pivot, "slack_idle", (float)T.Mod(time + 1.7 * i + .9 * aisle, 4.0));
                        break;
                }
            }
            if (!Application.isPlaying) Finish();
        }

        // 12-23: from farther than this the ropes (3.4 cm: under a pixel from 45 m) and the hands on them are left as they were - a
        // round has every section in at once, and they were laid every frame wherever the camera was. The first frame back within
        // it lays them as they are then (a pure function of the clock). A batch check sees everything, as in the banquet hall.
        const float DrawnTo = 60f;

        bool Near()
        {
            if (BanquetShowKit.SeeEverything) return true;
            var viewer = BanquetShowKit.Viewer();
            if (viewer == null) return true;
            Vector3 p = content.InverseTransformPoint(viewer.transform.position);
            float dx = Mathf.Max(0f, Mathf.Max(Mathf.Min(lowX, highX) - p.x, p.x - Mathf.Max(lowX, highX))), dz = p.z - B.MastZ[row];
            return dx * dx + dz * dz < DrawnTo * DrawnTo;
        }

        void LateUpdate()
        {
            if (!Application.isPlaying) return;
            if (ready && content != null && !Near()) { lastStage = (FlagDrillYardHoist.Stage)(-1); return; }
            Finish();   // after the Animation has posed the bodies
        }

        void Finish()
        {
            if (!ready || content == null) return;
            float s = FlagDrillYardHoist.Taken(row, aisle, now, Rise(), out var stage, out float local, out float peak);
            float w = stage == FlagDrillYardHoist.Stage.Heave ? FlagDrillYardHoist.Ease(local / .3f)
                    : stage == FlagDrillYardHoist.Stage.Haul ? 1f
                    : stage == FlagDrillYardHoist.Stage.Fall ? 1f - FlagDrillYardHoist.Ease(local / .3f) : 0f;
            // the rope off the ground: the heave lifts it, letting go drops it
            float lift = stage == FlagDrillYardHoist.Stage.Heave ? FlagDrillYardHoist.Ease(local / .35f)
                       : stage == FlagDrillYardHoist.Stage.Haul ? 1f
                       : stage == FlagDrillYardHoist.Stage.Fall ? 1f - Mathf.Pow(Mathf.Clamp01((local - FlagDrillYardHoist.LetGo) / .35f), 2f) : 0f;
            float hands = stage == FlagDrillYardHoist.Stage.Fall ? peak : s;
            bool moving = stage != FlagDrillYardHoist.Stage.Rest || lastStage != FlagDrillYardHoist.Stage.Rest;
            lastStage = stage;
            if (w > 0f) foreach (var m in men) Arms(m, hands, stage, local, w);
            else foreach (var m in men) { m.holds[0] = m.holds[1] = false; }
            if (moving || !Application.isPlaying || cross.Renderer.enabled == false)
            {
                float fly = FlagDrillYardHoist.Unfurl(stage, local, peak), flagY = FlagDrillYardHoist.RestY(aisle) + s;
                Ropes(s, lift, stage, flagY, fly);
                for (int e = 0; e < 2; e++) Downhaul(e, s, flagY, fly);
                foreach (var sh in sheaves)
                    if (sh != null && sh.wheel != null) sh.wheel.localRotation = sh.rest * Quaternion.AngleAxis(sh.perMetre * s, Vector3.forward);
            }
        }

        Vector3 Up => content.up;
        Vector3 Toward => content.forward;   // +z: the rope's side of the men

        // The point `q` metres ahead of the man's feet where his hands work the rope (height by where on the stroke).
        Vector3 Grip(Man m, float q, float height, float lateral)
        {
            float sc = m.pivot.lossyScale.y;
            Vector3 f = content.right * m.facing;
            return m.pivot.position + f * (q * sc) + Up * (height * sc) + Toward * (lateral * sc);
        }

        // in front of the belly, a little higher where the hand reaches forward (the figure's arms are short: 0.47 m)
        float HandHeight(float q) => Mathf.Lerp(.84f, .95f, (q - FlagDrillYardHoist.Back) / FlagDrillYardHoist.Stroke);

        void Arms(Man m, float s, FlagDrillYardHoist.Stage stage, float local, float w)
        {
            if (m.pivot == null) return;
            float sc = m.pivot.lossyScale.y;
            Vector3 f = content.right * m.facing, up = Up, right = Vector3.Cross(up, f);
            float k = stage == FlagDrillYardHoist.Stage.Heave ? FlagDrillYardHoist.Ease(local / T.Heave) : 1f;
            // the chest turns a few degrees toward the hand that pulls
            if (m.chest != null && stage == FlagDrillYardHoist.Stage.Haul)
            {
                float c = (s + m.lag) / (2f * FlagDrillYardHoist.Grip);
                m.chest.rotation = Quaternion.AngleAxis(3f * Mathf.Sin(2f * Mathf.PI * c) * w, up) * m.chest.rotation;
            }
            for (int h = 0; h < 2; h++)
            {
                if (m.upper[h] == null || m.fore[h] == null || m.hand[h] == null) continue;
                float q = FlagDrillYardHoist.Hand(s + m.lag, h, out bool gripped, out float arc);
                float height = Mathf.Lerp(.62f, HandHeight(q), k), lateral = Mathf.Lerp(.25f, Lat, k);
                Vector3 target = Grip(m, q, height, lateral) + up * (.11f * arc * sc) - Toward * (.05f * arc * sc);
                // a fist round the rope: the hand points down and a little forward
                Vector3 axis = (f * .35f - up * .85f).normalized;
                Vector3 out_ = h == 0 ? right : -right;
                Vector3 pole = m.upper[h].position + (out_ * .6f - up * .55f - f * .35f) * sc;
                TwoBone(m.upper[h], m.fore[h], m.hand[h], target - axis * (FistOff * sc), pole, w);
                Vector3 now_ = m.hand[h].TransformDirection(m.handAxis[h]);
                if (now_.sqrMagnitude > 1e-6f)
                    m.hand[h].rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(now_, axis), w) * m.hand[h].rotation;
                m.fist[h] = m.hand[h].position + m.hand[h].TransformDirection(m.handAxis[h]) * (FistOff * sc);
                m.holds[h] = gripped && w > .5f;
                m.q[h] = q;
            }
        }

        // Upper arm and forearm turned so the wrist reaches `target`, the elbow bent toward `pole`; `w` of the way from the
        // clip's pose.
        static void TwoBone(Transform upper, Transform fore, Transform hand, Vector3 target, Vector3 pole, float w)
        {
            Vector3 a = upper.position, b = fore.position, c = hand.position;
            float l1 = (b - a).magnitude, l2 = (c - b).magnitude;
            if (l1 < 1e-4f || l2 < 1e-4f) return;
            Vector3 to = target - a;
            float d = Mathf.Clamp(to.magnitude, Mathf.Abs(l1 - l2) + 1e-3f, l1 + l2 - 1e-3f);
            Vector3 dirT = to.sqrMagnitude > 1e-8f ? to.normalized : (c - a).normalized;
            Vector3 pd = pole - a, bend = pd - dirT * Vector3.Dot(pd, dirT);
            if (bend.sqrMagnitude < 1e-8f) bend = (b - a) - dirT * Vector3.Dot(b - a, dirT);
            bend.Normalize();
            float cosA = Mathf.Clamp((l1 * l1 + d * d - l2 * l2) / (2f * l1 * d), -1f, 1f);
            Vector3 elbow = a + dirT * (l1 * cosA) + bend * (l1 * Mathf.Sqrt(1f - cosA * cosA));
            var q1 = Quaternion.FromToRotation(b - a, elbow - a) * upper.rotation;
            upper.rotation = Quaternion.Slerp(upper.rotation, q1, w);
            b = fore.position;
            c = hand.position;
            Vector3 wrist = Vector3.Lerp(c, a + dirT * d, w);
            fore.rotation = Quaternion.FromToRotation(c - b, wrist - b) * fore.rotation;
        }

        Vector3 P(float x, float y, float z) => content.TransformPoint(new Vector3(x, y, z));

        // The whole hauled rope: the block's mast's flag -> its truck -> its foot sheave -> (men's hands) -> coil -> (other
        // man's hands) -> the far mast's foot sheave -> its truck -> its flag; across the aisle lifted `lift` of the way from
        // where it lies on the gravel.
        void Ropes(float s, float lift, FlagDrillYardHoist.Stage stage, float flagY, float fly)
        {
            float z = B.MastZ[row], y0 = RopeR + .005f;
            Vector3 fa = FootC(0), fb = FootC(1);
            Vector3 a = P(fa.x, fa.y - FootR, z);
            Vector3 bEnd = P(fb.x, fb.y - FootR, z);
            pts.Clear();
            ground.Clear();
            sideOf.Clear();
            if (men.Length == 0) return;
            // the block's mast, from its flag's clip down to the bottom of its foot sheave (that last point is `a`)
            path.Clear();
            MastPath(0, flagY, fly, path);
            for (int i = 0; i < path.Count - 1; i++)
            {
                var p = content.TransformPoint(path[i]);
                pts.Add(p); ground.Add(p); sideOf.Add(0);
            }
            float cx = 0f;
            foreach (var m in men) cx += content.InverseTransformPoint(m.pivot.position).x;
            cx /= men.Length;
            Vector3 coil = P(cx, 0f, z - .02f);
            Vector3 G(float x, float zz) => P(x, y0, zz + .06f * Mathf.Sin(x * 1.9f + row * 1.3f + aisle));   // lying on the gravel, not ruler straight

            // the hands' points on the rope: each man's gripping fists, front to back (on the ground where they would be)
            var first = men[0];
            var last = men[men.Length - 1];
            float fs = stage == FlagDrillYardHoist.Stage.Fall ? 1f : 0f;   // letting go: the rope keeps the grips' line, not the opening hands
            void Anchors(Man m, List<Vector3> into, List<Vector3> onGround, bool frontFirst)
            {
                int i0 = m.q[0] >= m.q[1] ? 0 : 1;
                for (int n = 0; n < 2; n++)
                {
                    int h = (n == 0) == frontFirst ? i0 : 1 - i0;
                    // a hand that is not on the rope: the rope runs through the other one
                    int g = m.holds[h] || !m.holds[1 - h] ? h : 1 - h;
                    bool held = m.holds[g] && fs < .5f;
                    Vector3 hand = held ? m.fist[g] : Grip(m, m.q[g], HandHeight(m.q[g]), Lat);
                    into.Add(hand);
                    var l = content.InverseTransformPoint(hand);
                    onGround.Add(held ? hand : G(l.x, z - .1f));   // in a fist the rope is where the fist is, lifted or not
                }
            }

            // block -> first man's hands: a taut rope with a little sag; on the ground it drops off the block and lies
            anchorsA.Clear();
            groundA.Clear();
            Anchors(first, anchorsA, groundA, true);
            const int Span = 14;
            Vector3 aTo = anchorsA[0];
            float sag = .012f * (aTo - a).magnitude;
            for (int i = 0; i <= Span; i++)
            {
                float u = (float)i / Span;
                pts.Add(Vector3.Lerp(a, aTo, u) - Up * (sag * 4f * u * (1f - u)));
                var la = content.InverseTransformPoint(a);
                var lb = content.InverseTransformPoint(groundA[0]);
                float x = Mathf.Lerp(la.x, lb.x, u);
                ground.Add(i == 0 ? a : i == 1 ? Vector3.Lerp(a, G(x, z), .7f) : G(x, Mathf.Lerp(z, z - .1f, u)));
                sideOf.Add(0);
            }
            pts.Add(anchorsA[1]); ground.Add(groundA[1]); sideOf.Add(0);
            // down from the back hand to the coil
            Tail(anchorsA[1], groundA[1], coil, 0);
            // the coil: the rope taken in, flaked down in rings
            Coil(coil, CoilBase + s);
            // up from the coil to the other man's back hand, through his hands, to the far mast's fairlead
            anchorsB.Clear();
            groundB.Clear();
            if (men.Length > 1) Anchors(last, anchorsB, groundB, false);
            else { anchorsB.Add(bEnd); groundB.Add(bEnd); anchorsB.Add(bEnd); groundB.Add(bEnd); }
            TailUp(coil, anchorsB[0], groundB[0]);
            pts.Add(anchorsB[1]); ground.Add(groundB[1]); sideOf.Add(2);
            Vector3 bFrom = anchorsB[1];
            const int SpanB = 6;
            float sagB = .012f * (bEnd - bFrom).magnitude;
            for (int i = 1; i <= SpanB; i++)
            {
                float u = (float)i / SpanB;
                pts.Add(Vector3.Lerp(bFrom, bEnd, u) - Up * (sagB * 4f * u * (1f - u)));
                var la = content.InverseTransformPoint(groundB[1]);
                var lb = content.InverseTransformPoint(bEnd);
                float x = Mathf.Lerp(la.x, lb.x, u);
                // the last stretch hangs from the fairlead down to the gravel
                ground.Add(i >= SpanB - 1 ? Vector3.Lerp(G(x, z), bEnd, i == SpanB ? 1f : .45f) : G(x, Mathf.Lerp(z - .1f, z, u)));
                sideOf.Add(2);
            }
            // round the far mast's foot sheave and up to its flag
            path.Clear();
            MastPath(1, flagY, fly, path);
            for (int i = path.Count - 2; i >= 0; i--)
            {
                var p = content.TransformPoint(path[i]);
                pts.Add(p); ground.Add(p); sideOf.Add(2);
            }

            // lift, then the twist's place on the rope. Its two ends are made fast to the flags, so measured from them the
            // rope is the same rope wherever the flags are: as a flag climbs, the part from it to its truck shortens and
            // everything below moves toward the men. The coil lies still (it only grows at its outer end).
            ms.Clear();
            float run = 0f;
            for (int i = 0; i < pts.Count; i++)
            {
                if (sideOf[i] != 1) pts[i] = Vector3.Lerp(ground[i], pts[i], lift);
                if (i > 0) run += (pts[i] - pts[i - 1]).magnitude;
                ms.Add(run);
            }
            float total = run;
            for (int i = 0; i < pts.Count; i++)
                ms[i] = sideOf[i] == 0 ? ms[i] : sideOf[i] == 2 ? 1000f - (total - ms[i]) : ms[i] + s;
            cross.Set(pts, ms, stage == FlagDrillYardHoist.Stage.Heave && FlagDrillYardFx.ColourCues ? heave : rope);
        }

        // From a hand down to the coil's middle: hanging, the last of it on the pile.
        void Tail(Vector3 from, Vector3 fromGround, Vector3 coil, int side)
        {
            const int N = 6;
            Vector3 top = coil + Up * (RopeR + .04f);
            Vector3 mid = new Vector3(Mathf.Lerp(from.x, top.x, .7f), top.y + .05f, Mathf.Lerp(from.z, top.z, .7f));
            for (int i = 1; i <= N; i++)
            {
                float u = (float)i / N;
                Vector3 p = (1 - u) * (1 - u) * from + 2f * (1 - u) * u * mid + u * u * top;
                pts.Add(p);
                ground.Add(Vector3.Lerp(fromGround, top, u));
                sideOf.Add(side);
            }
        }

        // From the coil's outside up to a hand.
        void TailUp(Vector3 coil, Vector3 to, Vector3 toGround)
        {
            const int N = 6;
            Vector3 from = pts[pts.Count - 1];
            Vector3 mid = new Vector3(Mathf.Lerp(from.x, to.x, .35f), from.y + .03f, Mathf.Lerp(from.z, to.z, .35f));
            for (int i = 1; i <= N; i++)
            {
                float u = (float)i / N;
                pts.Add((1 - u) * (1 - u) * from + 2f * (1 - u) * u * mid + u * u * to);
                ground.Add(Vector3.Lerp(from, toGround, u));
                sideOf.Add(2);
            }
        }

        // A flat coil of `length` metres round `c`, in layers from the middle out and back in.
        void Coil(Vector3 c, float length)
        {
            float pitch = 2f * RopeR, cap = Mathf.PI * (CoilR1 * CoilR1 - CoilR0 * CoilR0) / pitch;
            Vector3 ux = content.right, uz = content.forward, up = Up;
            float l = 0f, theta = row * 1.1f + aisle;
            while (l <= length)
            {
                int layer = (int)(l / cap);
                float inLayer = l - layer * cap;
                float r = layer % 2 == 0 ? Mathf.Sqrt(CoilR0 * CoilR0 + inLayer * pitch / Mathf.PI)
                                         : Mathf.Sqrt(Mathf.Max(CoilR0 * CoilR0, CoilR1 * CoilR1 - inLayer * pitch / Mathf.PI));
                Vector3 p = c + (ux * Mathf.Cos(theta) + uz * Mathf.Sin(theta)) * r + up * (RopeR + layer * pitch * .85f);
                pts.Add(p);
                ground.Add(p);
                sideOf.Add(1);
                float dl = Mathf.Min(.07f, .45f * r);
                theta += dl / r;
                l += dl;
            }
        }

        float MastX(int e) => e == 0 ? lowX : highX;
        float Into(int e) => e == 0 ? dir : -dir;   // from the mast into the aisle
        // The foot sheave's centre (content frame): the rope comes off it level at the fence's end height + 3 cm.
        Vector3 FootC(int e) => new Vector3(MastX(e) + Into(e) * (UpRun + FootR), (e == 0 ? T.RopeLow : T.RopeHigh) + .03f + FootR, B.MastZ[row]);
        Vector3 TruckC(int e) => new Vector3(MastX(e) + Into(e) * LegX, Truck(), B.MastZ[row] + (FlagSide + FreeSide) * .5f);
        // Z1_A08_mast_foot's radius by height (measured 12-18): the base flange, an iron band, the iron sleeve (0.395 m),
        // another band to its shoulder at 0.96 m, then the wooden mast (0.35 m) - the model goes on to 2.1 m.
        static float FootRadius(float y) => y < .07f ? .55f : y < .2f ? .43f : y < .86f ? .395f : y < .96f ? .41f : B.MastR;

        // One mast's part of the hauled rope (content frame), from the clip on its flag's top corner up its flag side,
        // over the truck (half a turn, the flag's side to the free side), down the mast beside the cleat, out over the iron
        // sleeve's shoulder, down to the foot sheave and a quarter round it underneath, to where it leaves level for the hands.
        void MastPath(int e, float flagY, float fly, List<Vector3> into)
        {
            float mx = MastX(e), o = Into(e), z = B.MastZ[row], xl = mx + o * LegX;
            float top = flagY + FlagDrillYardHoist.FlagH[aisle] * .5f;
            Vector3 tc = TruckC(e), fc = FootC(e);
            into.Add(new Vector3(mx + o * (B.MastR + .05f * fly), top - .03f, z));
            into.Add(new Vector3(xl, top + .08f, z + FlagSide));
            for (int i = 0; i <= 8; i++)
            {
                float a = Mathf.PI * i / 8f;
                into.Add(new Vector3(xl, tc.y + TruckR * Mathf.Sin(a), tc.z - TruckR * Mathf.Cos(a)));
            }
            // out from the mast above the shoulder (and below the cleat's lower peg) to run down clear of the iron
            float y0 = Mathf.Max(fc.y + .3f, 1.08f), y1 = Mathf.Max(fc.y + .08f, .99f);
            into.Add(new Vector3(xl, y0, z + FreeSide));
            into.Add(new Vector3(mx + o * UpRun, y1, z + .01f));
            for (int i = 0; i <= 6; i++)
            {
                float a = Mathf.PI * (1f + .5f * i / 6f);
                into.Add(new Vector3(fc.x + o * FootR * Mathf.Cos(a), fc.y + FootR * Mathf.Sin(a), z));
            }
        }

        // The flag's lower part (the downhaul): from the clip on its bottom corner down the mast to the cleat on its side,
        // past the upper peg, under the lower one and twice in a figure of eight over the pegs, then coiled and hung on
        // the upper peg - as many loops as the rope the flag has not yet taken up (they pay out as it climbs).
        void Downhaul(int e, float s, float flagY, float fly)
        {
            var tube = downhauls[e];
            if (tube == null) return;
            float mx = MastX(e), o = Into(e), z = B.MastZ[row], xl = mx + o * LegX;
            float bottom = flagY - FlagDrillYardHoist.FlagH[aisle] * .5f;
            // the cleat's frame: out from the mast (`o` in x), across it (z), up
            Vector3 At(float r, float t, float y) => new Vector3(mx + o * r, y, z + t);
            path.Clear();
            path.Add(new Vector3(mx + o * (B.MastR + .05f * fly), bottom + .03f, z));
            path.Add(new Vector3(xl, bottom - .08f, z + FlagSide));
            path.Add(At(LegX, FlagSide, PegHigh + .2f));
            path.Add(At(PegR, -PegA, PegHigh + .06f));
            path.Add(At(PegR, -PegA, PegLow + .03f));
            const int Arc = 6;
            void Under(float rr)   // under the lower peg, -t to +t
            {
                for (int i = 1; i <= Arc; i++)
                {
                    float a = Mathf.PI * (1f + (float)i / Arc);
                    path.Add(At(rr, PegA * Mathf.Cos(a), PegLow + PegB * Mathf.Sin(a)));
                }
            }
            void Over(float rr)    // over the upper peg, -t to +t
            {
                for (int i = 0; i <= Arc; i++)
                {
                    float a = Mathf.PI * (1f - (float)i / Arc);
                    path.Add(At(rr, PegA * Mathf.Cos(a), PegHigh + PegB * Mathf.Sin(a)));
                }
            }
            // the crossing parts lie on one another: up the front, down over them
            Under(PegR);
            Over(PegR + .01f);
            path.Add(At(PegR + .04f, 0f, (PegLow + PegHigh) * .5f));
            Under(PegR + .005f);
            Over(PegR + .015f);
            path.Add(At(PegR + .045f, .01f, (PegLow + PegHigh) * .5f));
            Under(PegR + .01f);
            Over(PegR + .02f);
            // the coil hung on the upper peg: loops down in front of the cleat, each a little out from the last
            float left = Mathf.Max(.3f, spare - s);
            const int Steps = 16;
            for (int k = 0; k < 40 && left > 0f; k++)
                for (int j = 1; j <= Steps && left > 0f; j++)
                {
                    float phi = 2f * Mathf.PI * j / Steps, dip = .5f * (1f - Mathf.Cos(phi));
                    var p = At(PegR + .015f + .065f * dip + .004f * k, .03f - .006f * k - .06f * Mathf.Sin(phi), PegHigh + PegB - .34f * dip);
                    left -= (p - path[path.Count - 1]).magnitude;
                    path.Add(p);
                }
            pts.Clear();
            ms.Clear();
            float run = 0f;
            for (int i = 0; i < path.Count; i++)
            {
                var p = content.TransformPoint(path[i]);
                if (i > 0) run += (p - pts[pts.Count - 1]).magnitude;
                pts.Add(p);
                ms.Add(run + s);   // the rope runs up with the flag
            }
            tube.Set(pts, ms, rope);
        }

        // A part of a block: a primitive without its collider (pictures only).
        Transform Part(PrimitiveType kind, string partName, Transform parent, Vector3 at, Quaternion turn, Vector3 size, Material m)
        {
            var go = GameObject.CreatePrimitive(kind);
            go.name = partName;
            var col = go.GetComponent<Collider>();
            if (Application.isPlaying) Destroy(col); else DestroyImmediate(col);
            go.GetComponent<Renderer>().sharedMaterial = m;
            var tr = go.transform;
            tr.SetParent(parent, false);
            tr.localPosition = at;
            tr.localRotation = turn;
            tr.localScale = size;
            return tr;
        }

        Transform Holder(string holderName, Vector3 at, Quaternion turn)
        {
            var tr = new GameObject(holderName).transform;
            tr.SetParent(transform, false);
            tr.SetPositionAndRotation(content.TransformPoint(at), content.rotation * turn);   // `at`, `turn`: the content's frame
            return tr;
        }

        // The wheel: the lathe mesh, three rivets on each face (they show it turning), on its pin.
        Sheave Wheel(Transform holder, float groove, float flange, float half, Material wood, Material ironM, Vector3 contact, Vector3 travel)
        {
            var go = new GameObject("FDY halyard sheave (model)");
            var tr = go.transform;
            tr.SetParent(holder, false);
            go.AddComponent<MeshFilter>().sharedMesh = SheaveMesh(groove, flange, half);
            go.AddComponent<MeshRenderer>().sharedMaterial = wood;
            float rr = flange * .2f;
            for (int i = 0; i < 3; i++)
            {
                float a = Mathf.PI * 2f * i / 3f;
                var at = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * (flange * .6f);
                foreach (float f in new[] { -1f, 1f })
                    Part(PrimitiveType.Sphere, "FDY halyard sheave rivet (model)", tr, at + Vector3.forward * (f * half), Quaternion.identity, Vector3.one * rr, ironM);
            }
            // which way it turns as the rope comes in: the rope's place on the groove moves with the rope
            Vector3 d = Quaternion.AngleAxis(1f, Vector3.forward) * contact - contact;
            float sign = Vector3.Dot(d, travel) >= 0f ? 1f : -1f;
            return new Sheave { wheel = tr, rest = tr.localRotation, perMetre = sign * Mathf.Rad2Deg / Mathf.Max(groove, .01f) };
        }

        // The foot block (its frame: x out from the mast, y up, z the pin): the sheave between two iron straps bolted to
        // the foot, a brass pin through them.
        Sheave FootBlock(int e, Material ironM, Material wood, Material brass)
        {
            Vector3 c = FootC(e);
            var holder = Holder("FDY halyard foot block (model)", c, Quaternion.LookRotation(new Vector3(0f, 0f, Into(e)), Vector3.up));
            const float Half = .025f;
            var sh = Wheel(holder, FootR - RopeR, FootR + .012f, Half, wood, ironM, Vector3.down, Vector3.right);
            float back = FootRadius(c.y) - (UpRun + FootR) - .01f;   // the mast's (or its iron sleeve's) face, in the block's frame
            float len = .035f - back;
            foreach (float f in new[] { -1f, 1f })
                Part(PrimitiveType.Cube, "FDY halyard block strap (model)", holder, new Vector3(back + len * .5f, 0f, f * (Half + .012f)),
                     Quaternion.identity, new Vector3(len, .05f, .012f), ironM);
            Part(PrimitiveType.Cube, "FDY halyard block plate (model)", holder, new Vector3(back + .01f, 0f, 0f), Quaternion.identity,
                 new Vector3(.02f, .17f, .12f), ironM);
            foreach (float y in new[] { -.06f, .06f })
                Part(PrimitiveType.Sphere, "FDY halyard block bolt (model)", holder, new Vector3(back + .022f, y, 0f), Quaternion.identity,
                     new Vector3(.012f, .022f, .022f), ironM);
            Part(PrimitiveType.Cylinder, "FDY halyard block pin (model)", holder, Vector3.zero, Quaternion.AngleAxis(90f, Vector3.right),
                 new Vector3(.024f, Half + .03f, .024f), brass);
            return sh;
        }

        // The truck under the finial (its frame: z out along the pin from the mast, y up): a small sheave on a brass pin
        // standing out of the mast, the flag's part going up one side of it and the free part down the other.
        Sheave TruckBlock(int e, Material ironM, Material wood, Material brass)
        {
            Vector3 c = TruckC(e);
            float o = Into(e);
            var holder = Holder("FDY halyard truck (model)", c, Quaternion.LookRotation(new Vector3(o, 0f, 0f), Vector3.up));
            const float Half = .013f;
            // over its top the rope runs from the flag's side (-z) to the free side (+z): in this frame that is +x * o
            var sh = Wheel(holder, TruckR - RopeR, TruckR + .01f, Half, wood, ironM, Vector3.up, new Vector3(-o, 0f, 0f));
            float inner = B.MastR - LegX;   // the mast's face along the pin
            Part(PrimitiveType.Cylinder, "FDY halyard truck pin (model)", holder, new Vector3(0f, 0f, (inner + .03f) * .5f),
                 Quaternion.AngleAxis(90f, Vector3.right), new Vector3(.016f, (.03f - inner) * .5f, .016f), brass);
            Part(PrimitiveType.Cylinder, "FDY halyard truck collar (model)", holder, new Vector3(0f, 0f, inner + .006f),
                 Quaternion.AngleAxis(90f, Vector3.right), new Vector3(.05f, .006f, .05f), ironM);
            return sh;
        }

        // The cleat on the aisle's face of the mast: the foot's own on its -x face; on the +x face (no cleat there) one
        // like it - a bar on the mast and two pegs (its frame: z out from the mast, y up).
        void Cleat(int e, Material ironM)
        {
            float o = Into(e);
            if (o < 0f) return;
            var holder = Holder("FDY halyard cleat (model)", new Vector3(MastX(e) + o * B.MastR, 0f, B.MastZ[row]),
                                Quaternion.LookRotation(new Vector3(o, 0f, 0f), Vector3.up));
            float bar = .37f - B.MastR, peg = .41f - B.MastR;
            Part(PrimitiveType.Cube, "FDY halyard cleat bar (model)", holder, new Vector3(0f, (PegLow + PegHigh) * .5f, bar), Quaternion.identity,
                 new Vector3(.1f, PegHigh - PegLow + .02f, .05f), ironM);
            foreach (float y in new[] { PegLow, PegHigh })
                Part(PrimitiveType.Cube, "FDY halyard cleat peg (model)", holder, new Vector3(0f, y, peg), Quaternion.identity, new Vector3(.1f, .05f, .09f), ironM);
        }

        // A sheave turned on a lathe, its pin along z: flat faces out to the flange, a round-bottomed groove for the rope.
        // Each step of the profile has its own ring (sharp where the faces meet the rim, smooth round the pin).
        static Mesh SheaveMesh(float groove, float flange, float half)
        {
            const int N = 28;
            var prof = new List<Vector2> { new Vector2(0f, -half), new Vector2(flange, -half), new Vector2(flange, -half * .55f) };
            for (int i = 1; i <= 8; i++)
            {
                float a = Mathf.PI * i / 8f;
                prof.Add(new Vector2(flange - (flange - groove) * Mathf.Sin(a), -half * .55f * Mathf.Cos(a)));
            }
            prof.Add(new Vector2(flange, half));
            prof.Add(new Vector2(0f, half));
            var verts = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            float v = 0f;
            for (int k = 0; k < prof.Count - 1; k++)
            {
                Vector2 p0 = prof[k], p1 = prof[k + 1], d = p1 - p0;
                var n = new Vector2(d.y, -d.x).normalized;   // (radius, z): out of the solid
                int b0 = verts.Count;
                float v1 = v + d.magnitude * 6f;
                for (int end = 0; end < 2; end++)
                {
                    Vector2 q = end == 0 ? p0 : p1;
                    for (int j = 0; j <= N; j++)
                    {
                        float a = 2f * Mathf.PI * j / N, cs = Mathf.Cos(a), sn = Mathf.Sin(a);
                        verts.Add(new Vector3(q.x * cs, q.x * sn, q.y));
                        normals.Add(new Vector3(n.x * cs, n.x * sn, n.y));
                        uvs.Add(new Vector2(2f * j / N, end == 0 ? v : v1));
                    }
                }
                for (int j = 0; j < N; j++)
                {
                    int a0 = b0 + j, a1 = a0 + 1, c0 = a0 + N + 1, c1 = c0 + 1;
                    tris.Add(a0); tris.Add(c0); tris.Add(a1);
                    tris.Add(a1); tris.Add(c0); tris.Add(c1);
                }
                v = v1;
            }
            // the winding the way Unity faces it: check on the rim (index 1's segment) and turn every triangle if need be
            int rim = 6 * N;   // the second segment's first triangle
            Vector3 t0 = verts[tris[rim]], t1 = verts[tris[rim + 1]], t2 = verts[tris[rim + 2]];
            if (Vector3.Dot(Vector3.Cross(t1 - t0, t2 - t0), normals[tris[rim]]) < 0f)
                for (int i = 0; i < tris.Count; i += 3) { int tmp = tris[i + 1]; tris[i + 1] = tris[i + 2]; tris[i + 2] = tmp; }
            var mesh = new Mesh { name = "FDY halyard sheave" };
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
