using ChessFight.Game;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Random = UnityEngine.Random;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// R1028 (2027-01-01, the user's plan, 킹 워크): the king's walk in Sword Fight drawn as 왕명 is, on the broken board of
    /// PawnRushSkillFx.UltBreak.cs:
    /// <list type="number">
    /// <item>no hologram: his own ivory body grows, gold only in the seams between its turned parts and in his crown; his sword
    /// grows with him, held low behind him, its point scratching the board;</item>
    /// <item>no band of motes for the carpet: each step splits the board, and the steps join into a golden road as wide as the
    /// carpet was (kwHalfWidth);</item>
    /// <item>a split of the road runs out to a teammate's feet as he is pulled in;</item>
    /// <item>the wave gathering (kwWarn): the splits run out inside the very fan it will strike, its outline first, and heat;</item>
    /// <item>the wave: he sweeps the sword wide, a thick crescent goes out and 왕명's crown in relief behind it, over the same
    /// fan in the same 0.32 s; whoever it hits breaks a piece out of the crown.</item>
    /// </list>
    /// He never rises and drives the sword down (the user turned that down for him: "킹은 전이 낫다").
    /// </summary>
    public partial class PawnRushSkillFx
    {
        // ---------------------------------------------------------------- his body: the seams' light

        /// <summary>Where a piece's seams are: each vertex's height and distance from its axis (parts of its height; an arm: -1), and
        /// the piece's own outline read down its height.</summary>
        sealed class BreakSeamSet { public Vector2[] at; public Texture2D outline; }

        readonly Dictionary<Mesh, BreakSeamSet> breakSeams = new Dictionary<Mesh, BreakSeamSet>();
        MaterialPropertyBlock breakSeamBlock;

        /// <summary>This frame <paramref name="p"/>'s skin carries the seams' light over itself: <paramref name="heat"/> everywhere,
        /// and a band of it climbing him (<paramref name="climb"/> 0..1 of his height, <paramref name="glow"/> how bright);
        /// <paramref name="ink"/> another piece's light, <paramref name="crown"/> only its crown.</summary>
        void WantSeams(RagdollPawn p, float heat, float climb, float glow, BreakInk ink = null, bool crown = false)
        {
            if (p == null || p.skin == null) return;
            if (!giants.TryGetValue(p, out var g)) giants[p] = g = new Giant { p = p };
            g.seams = true;
            g.seamHeat = heat;
            g.seamClimb = climb;
            g.seamGlow = glow;
            g.seamInk = ink;
            g.seamCrown = crown;
        }

        /// <summary>The blade's own light (<see cref="KwArm.glow"/>) laid over the sword in the drawn hand, and a gleam running up it.</summary>
        void BreakBlade(KwArm a, Bounds bounds)
        {
            BreakBuild();
            if (matBreakSeams == null || a.sword == null) return;
            var ink = a.ink ?? BreakKing;
            var block = breakSeamBlock ??= new MaterialPropertyBlock();
            block.Clear();
            Vector3 way = a.tip - a.grip;
            float longs = Mathf.Max(0.05f, way.magnitude);
            way /= longs;
            block.SetColor(BreakEdgeId, SwordSide(a.by, ink.edge));
            block.SetColor(BreakLipId, SwordSide(a.by, ink.lip));
            block.SetFloat(BreakHeatId, a.glow);
            block.SetFloat(BreakClockId, RealClock % 600f);
            block.SetVector(BreakBladeAtId, new Vector4(a.grip.x, a.grip.y, a.grip.z, longs));
            block.SetVector(BreakBladeWayId, new Vector4(way.x, way.y, way.z, a.gleam));
            foreach (var f in a.sword.GetComponentsInChildren<MeshFilter>())
            {
                if (f.sharedMesh == null) continue;
                var rp = new RenderParams(matBreakSeams) { matProps = block, shadowCastingMode = ShadowCastingMode.Off, receiveShadows = false, layer = f.gameObject.layer, worldBounds = bounds };
                for (int i = 0; i < f.sharedMesh.subMeshCount; i++) Graphics.RenderMesh(rp, f.sharedMesh, i, f.transform.localToWorldMatrix);
            }
        }

        static readonly int BreakBladeAtId = Shader.PropertyToID("_BladeAt"), BreakBladeWayId = Shader.PropertyToID("_BladeWay"), BreakCrownId = Shader.PropertyToID("_CrownOnly");

        /// <summary>The seams' light drawn over the giant just drawn (UltGiants), with the same mesh at the same place.</summary>
        void BreakSeams(Giant g, Matrix4x4 big, Vector3 feet, float drawn, Bounds bounds)
        {
            BreakBuild();
            if (matBreakSeams == null) return;
            var source = g.p.skin.sharedMesh;
            if (source == null) return;
            if (!breakSeams.TryGetValue(source, out var set)) breakSeams[source] = set = BreakSeamsOf(g.p.skin);
            if (set == null || set.at.Length != g.baked.vertexCount) return;
            g.baked.SetUVs(2, set.at);
            float tall = Mathf.Max(1f, GiantBaseHeight(g.p)) * drawn;
            var block = breakSeamBlock ??= new MaterialPropertyBlock();
            block.Clear();
            block.SetColor(BreakEdgeId, SwordSide(g.p, g.seamInk != null ? g.seamInk.edge : BreakEdgeColor));
            block.SetColor(BreakLipId, SwordSide(g.p, g.seamInk != null ? g.seamInk.lip : BreakLipColor));
            block.SetFloat(BreakCrownId, g.seamCrown ? 1f : 0f);
            block.SetFloat(BreakHeatId, g.seamHeat);
            block.SetVector(BreakClimbId, new Vector4(g.seamClimb * tall, 0.16f * tall, g.seamGlow, 0f));
            block.SetFloat(BreakFeetId, feet.y);
            block.SetFloat(BreakClockId, RealClock % 600f);
            block.SetTexture(BreakOutlineId, set.outline);
            var rp = new RenderParams(matBreakSeams)
            {
                matProps = block, shadowCastingMode = ShadowCastingMode.Off, receiveShadows = false, layer = g.p.skin.gameObject.layer, worldBounds = bounds,
            };
            for (int i = 0; i < g.baked.subMeshCount; i++) Graphics.RenderMesh(rp, g.baked, i, big);
        }

        static readonly int BreakClimbId = Shader.PropertyToID("_Climb"), BreakFeetId = Shader.PropertyToID("_Feet"), BreakOutlineId = Shader.PropertyToID("_Outline");

        /// <summary>A piece's seams from its shape alone: a turned piece is discs one on another, so a seam is where its outline is
        /// narrower than it is both just above and just below. Null for a model that cannot be read.</summary>
        static BreakSeamSet BreakSeamsOf(SkinnedMeshRenderer skin)
        {
            var mesh = skin.sharedMesh;
            if (mesh == null || !mesh.isReadable) return null;
            var v = mesh.vertices;
            var tri = mesh.triangles;
            var weights = mesh.boneWeights;
            var bones = skin.bones;
            var limb = new bool[v.Length];
            for (int i = 0; i < v.Length && i < weights.Length; i++)
            {
                int k = weights[i].boneIndex0;
                string name = k >= 0 && k < bones.Length && bones[k] != null ? bones[k].name : "";
                limb[i] = name.Contains("Arm") || name.Contains("Hand");
            }
            // As it was modelled it stands along its longest side, its foot the wider end.
            Vector3 size = mesh.bounds.size;
            int up = size.y >= size.x && size.y >= size.z ? 1 : size.z >= size.x ? 2 : 0, a = (up + 1) % 3, b = (up + 2) % 3;
            float low = float.MaxValue, high = float.MinValue, ma = 0f, mb = 0f;
            int n = 0;
            for (int i = 0; i < v.Length; i++)
            {
                if (limb[i]) continue;
                low = Mathf.Min(low, v[i][up]); high = Mathf.Max(high, v[i][up]);
                ma += v[i][a]; mb += v[i][b]; n++;
            }
            float tall = high - low;
            if (n == 0 || tall < 1e-4f) return null;
            ma /= n; mb /= n;
            const int N = 256;
            var wide = new float[N];
            var at = new Vector2[v.Length];
            for (int i = 0; i < v.Length; i++)
            {
                float r = Mathf.Sqrt((v[i][a] - ma) * (v[i][a] - ma) + (v[i][b] - mb) * (v[i][b] - mb)) / tall;
                at[i] = new Vector2((v[i][up] - low) / tall, r);
            }
            for (int i = 0; i < tri.Length; i += 3)
            {
                if (limb[tri[i]] || limb[tri[i + 1]] || limb[tri[i + 2]]) continue;
                for (int e = 0; e < 3; e++)
                {
                    Vector2 p = at[tri[i + e]], q = at[tri[i + (e + 1) % 3]];
                    int from = Mathf.Clamp(Mathf.RoundToInt(Mathf.Min(p.x, q.x) * (N - 1)), 0, N - 1), to = Mathf.Clamp(Mathf.RoundToInt(Mathf.Max(p.x, q.x) * (N - 1)), 0, N - 1);
                    for (int k = from; k <= to; k++)
                    {
                        float f = Mathf.Abs(q.x - p.x) > 1e-5f ? Mathf.Clamp01((k / (N - 1f) - p.x) / (q.x - p.x)) : 0.5f;
                        wide[k] = Mathf.Max(wide[k], Mathf.Lerp(p.y, q.y, f));
                    }
                }
            }
            if (wide[4] + wide[12] + wide[20] < wide[N - 5] + wide[N - 13] + wide[N - 21])
            {
                System.Array.Reverse(wide);
                for (int i = 0; i < at.Length; i++) at[i].x = 1f - at[i].x;
            }
            for (int i = 0; i < at.Length; i++) if (limb[i]) at[i].y = -1f;
            var deep = new float[N];
            const int Near = 8;   // (3 % of its height: about 5 cm)
            for (int k = 0; k < N; k++)
            {
                float over = 0f, under = 0f;
                for (int j = 1; j <= Near; j++)
                {
                    over = Mathf.Max(over, wide[Mathf.Min(N - 1, k + j)]);
                    under = Mathf.Max(under, wide[Mathf.Max(0, k - j)]);
                }
                deep[k] = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.003f, 0.012f, Mathf.Min(over, under) - wide[k]));
            }
            var px = new Color32[N];
            for (int k = 0; k < N; k++)
            {
                float line = (deep[Mathf.Max(0, k - 1)] + deep[k] * 2f + deep[Mathf.Min(N - 1, k + 1)]) * 0.25f, lies = 0f;
                for (int j = -7; j <= 7; j++) lies += deep[Mathf.Clamp(k + j, 0, N - 1)] * (8 - Mathf.Abs(j)) / 64f;
                px[k] = new Color32((byte)(line * 255f), (byte)(Mathf.Clamp01(wide[k]) * 255f), (byte)(Mathf.Clamp01(lies) * 255f), 255);
            }
            var outline = new Texture2D(N, 1, TextureFormat.RGBA32, false, true)
            {
                name = "Ult break outline", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave,
            };
            outline.SetPixels32(px);
            outline.Apply(false, true);
            return new BreakSeamSet { at = at, outline = outline };
        }

        void BreakSeamsFree()
        {
            foreach (var h in kwHurts.Values) if (h.baked != null) Destroy(h.baked);
            kwHurts.Clear();
            kwRest.Clear();
            foreach (var s in breakSeams.Values) if (s != null && s.outline != null) Destroy(s.outline);
            breakSeams.Clear();
        }

        // ---------------------------------------------------------------- his sword arm

        /// <summary>
        /// The sword he carries while he walks, and the arm that swings it. His own sword is put away for an ultimate
        /// (SwordFightPawn.SwordAway), so this is a copy of the one he wears, drawn as big as he is. Only the picture moves: the drawn
        /// arm's bones are turned just before his skin is taken for the giant and put back after (his bodies, his physical arm and
        /// what the host reads never change).
        /// </summary>
        sealed class KwArm
        {
            public RagdollPawn by;
            public SwordFightPawn fighter;
            public Transform arm, hand, sword;
            /// <summary>The blade's length from the grip (m, his own size).</summary>
            public float blade = 1.1f;
            /// <summary>Where the hand and the blade point: degrees round him from his front to his right, and up. Dragged, the
            /// blade's own pitch is what puts its point on the board.</summary>
            public float handYaw = 120f, handPitch = -40f, bladeYaw = 160f, bladePitch;
            public float drag = 1f, on;
            public Vector3 tip, grip;
            public bool drawn;
            /// <summary>The light on the blade (0 none), a gleam running up it (0..1, below 0 none), and whose light it is.</summary>
            public float glow, gleam = -1f;
            public BreakInk ink;

            Vector3 armAt, handAt, armSize, held;
            Quaternion armTurn, handTurn;
            bool posed;

            public static Vector3 Way(Vector3 front, float yaw, float pitch)
            {
                var side = new Vector3(front.z, 0f, -front.x);
                float y = yaw * Mathf.Deg2Rad, p = pitch * Mathf.Deg2Rad;
                return (front * Mathf.Cos(y) + side * Mathf.Sin(y)) * Mathf.Cos(p) + Vector3.up * Mathf.Sin(p);
            }

            public Vector3 Front
            {
                get
                {
                    Vector3 f = by.Facing;
                    f.y = 0f;
                    return f.sqrMagnitude > 1e-4f ? f.normalized : Vector3.forward;
                }
            }

            public void Pose()
            {
                posed = false;
                if (arm == null || hand == null) return;
                armAt = arm.position; armTurn = arm.rotation; armSize = arm.localScale;
                handAt = hand.position; handTurn = hand.rotation;
                Vector3 mitten = fighter != null ? fighter.SwordHand(0) : handAt;
                Vector3 rest = mitten - armAt;
                if (rest.sqrMagnitude < 1e-5f) return;
                posed = true;
                // (a little further than the stub reaches, so the sword clears his robe)
                const float Reach = 1.22f;
                Vector3 want = Vector3.Slerp(rest.normalized, Way(Front, handYaw, handPitch), on);
                var turn = Quaternion.FromToRotation(rest, want);
                arm.rotation = turn * armTurn;
                arm.localScale = new Vector3(armSize.x * Mathf.Lerp(1f, Reach, on), armSize.y, armSize.z);
                hand.SetPositionAndRotation(armAt + turn * (handAt - armAt) * Mathf.Lerp(1f, Reach, on), turn * handTurn);
                held = armAt + want * (rest.magnitude * Mathf.Lerp(1f, Reach, on));
            }

            public void Restore()
            {
                if (!posed) return;
                arm.SetPositionAndRotation(armAt, armTurn);
                arm.localScale = armSize;
                hand.SetPositionAndRotation(handAt, handTurn);
            }

            /// <summary>The sword put in the hand as it is drawn: <paramref name="grow"/> what the giant does to him.</summary>
            public void Place(Matrix4x4 grow, float size, float floor)
            {
                drawn = false;
                if (!posed || sword == null) return;
                bool away = fighter == null || fighter.SwordAway;
                if (sword.gameObject.activeSelf != away) sword.gameObject.SetActive(away);
                if (!away) return;
                grip = grow.MultiplyPoint3x4(held);
                float reach = blade * size, down = Mathf.Clamp((grip.y - floor - 0.012f) / Mathf.Max(0.1f, reach), -0.2f, 0.97f);
                float pitch = Mathf.Lerp(bladePitch, -Mathf.Asin(down) * Mathf.Rad2Deg, drag);
                Vector3 way = (grow.rotation * Way(Front, bladeYaw, pitch)).normalized;
                // (its flat turned with the sweep: the edge leads)
                sword.SetPositionAndRotation(grip, Quaternion.LookRotation(way, Vector3.Slerp(Vector3.up, Vector3.Cross(way, Vector3.up).normalized, 0.15f)));
                sword.localScale = Vector3.one * size;
                tip = grip + way * reach;
                drawn = true;
            }

            public void Free()
            {
                Restore();
                posed = false;
                if (sword != null) Object.Destroy(sword.gameObject);
                sword = null;
            }
        }

        /// <summary>His arm and a copy of the sword he wears, or null where he has none (no Sword Fight piece).</summary>
        KwArm KwArmMake(RagdollPawn by)
        {
            var fighter = by.GetComponent<SwordFightPawn>();
            var skin = by.skin;
            if (skin == null) return null;
            var a = new KwArm { by = by, fighter = fighter };
            foreach (var bone in skin.bones)
            {
                if (bone == null) continue;
                if (bone.name.EndsWith("RightHand")) a.hand = bone;
                // (the bone hangs off the helper the drawn arm is turned by: RagdollVisualSync.Setup)
                else if (bone.name.EndsWith("RightArm")) a.arm = bone.parent != null && bone.parent.name.EndsWith(" Stretch") ? bone.parent : bone;
            }
            var model = fighter != null ? fighter.SwordModel : null;
            if (model != null)
            {
                var holder = new GameObject("Ult break sword").transform;
                holder.SetParent(root, false);
                SwordSelfSided(holder);   // (his own steel, whoever looks)
                var copy = Object.Instantiate(model.gameObject, holder, false);
                copy.name = "Sword model (walk)";
                foreach (var c in copy.GetComponentsInChildren<Collider>(true)) Destroy(c);
                foreach (var r in copy.GetComponentsInChildren<Renderer>(true)) r.forceRenderingOff = false;
                copy.SetActive(true);
                a.sword = holder;
                var shape = copy.GetComponentInChildren<MeshFilter>(true);
                if (shape != null && shape.sharedMesh != null)
                {
                    Bounds b = shape.sharedMesh.bounds;
                    a.blade = Mathf.Max(0.4f, holder.InverseTransformPoint(shape.transform.TransformPoint(new Vector3(b.center.x, b.max.y, b.center.z))).z);
                }
                holder.gameObject.SetActive(false);
            }
            return a;
        }

        /// <summary>This frame <paramref name="p"/>'s sword arm goes where <paramref name="arm"/> says.</summary>
        void WantArm(RagdollPawn p, KwArm arm)
        {
            if (p == null || p.skin == null || arm == null) return;
            if (!giants.TryGetValue(p, out var g)) giants[p] = g = new Giant { p = p };
            g.arm = arm;
            g.armed = true;
        }

        /// <summary>The sweep: when he began to draw the sword back and when it went (Clock; below 0 not).</summary>
        const float KwSweepLead = 0.06f, KwSweepTime = 0.20f, KwSweepHold = 0.14f, KwSweepBack = 0.60f;

        /// <summary>His arm, his sword and the turn of his body at this moment, and what the sword's point leaves on the board.</summary>
        void KwArmStep(UltShow u, KwFx f, float dt)
        {
            var by = u.by;
            if (f.arm == null)
            {
                if (f.armLooked) return;
                f.armLooked = true;
                f.arm = KwArmMake(by);
                if (f.arm == null) return;
            }
            var a = f.arm;
            a.on = Mathf.MoveTowards(a.on, 1f, dt / 0.22f);
            float walk = f.stride;
            // Dragged behind him to his right.
            float handYaw = 118f + 5f * Mathf.Sin(walk * Mathf.PI), handPitch = -42f, bladeYaw = 158f + 7f * Mathf.Sin(walk * Mathf.PI + 0.6f), bladePitch = 0f, drag = 1f, twist = 3f * Mathf.Sin(walk * Mathf.PI);
            float warn = Params != null ? Params.kwWarn : 0.4f;
            if (f.warnAt >= 0f)
            {
                float t = Clock - f.warnAt, go = warn - KwSweepLead;
                if (t < go)
                {
                    // Drawn back behind him, off the board, his whole body turning away from the blow.
                    float k = Smooth01(t / go);
                    handYaw = Mathf.Lerp(handYaw, 142f, k); handPitch = Mathf.Lerp(handPitch, -4f, k);
                    bladeYaw = Mathf.Lerp(bladeYaw, 214f, k); bladePitch = Mathf.Lerp(-30f, 14f, k); drag = 1f - Smooth01(t / 0.12f);
                    twist = Mathf.Lerp(twist, 26f, k);
                }
                else
                {
                    float s = t - go;
                    float k = Mathf.Clamp01(s / KwSweepTime), e = 1f - Mathf.Pow(1f - k, 2.6f);
                    float back = Smooth01((s - KwSweepTime - KwSweepHold) / KwSweepBack);
                    float hy = Mathf.Lerp(142f, -18f, e), hp = Mathf.Lerp(-4f, -10f, e), by0 = Mathf.Lerp(214f, -112f, e), bp = Mathf.Lerp(14f, -5f, e), tw = Mathf.Lerp(26f, -40f, e);
                    handYaw = Mathf.Lerp(hy, handYaw, back); handPitch = Mathf.Lerp(hp, handPitch, back);
                    bladeYaw = Mathf.Lerp(by0, bladeYaw, back); bladePitch = bp; drag = Smooth01((back - 0.55f) / 0.45f);
                    twist = Mathf.Lerp(tw, twist, back);
                    if (back >= 1f) f.warnAt = -1f;
                }
            }
            a.handYaw = handYaw; a.handPitch = handPitch; a.bladeYaw = bladeYaw; a.bladePitch = bladePitch; a.drag = drag;
            WantPose(by, Quaternion.AngleAxis(twist * a.on, Vector3.up), false);
            WantArm(by, a);
            KwScratch(u, f, a, drag > 0.85f && a.on > 0.6f && a.drawn, dt);
        }

        /// <summary>What the point leaves behind it on the board: a torn groove, hot where it has only just been, and its sparks.</summary>
        void KwScratch(UltShow u, KwFx f, KwArm a, bool down, float dt)
        {
            var b = BreakOf(u);
            if (b == null) return;
            if (f.groove == null)
            {
                f.grooveMesh = new Mesh { name = "Ult break groove", hideFlags = HideFlags.HideAndDontSave };
                f.grooveMesh.MarkDynamic();
                f.groove = BreakMake("groove", f.grooveMesh, matBreakGroove);
                // (Once his walk is over it closes by itself, and goes, whatever became of the show.)
                float y = b.y + 0.026f;
                anims.Add(new Ongoing((age, dt2) =>
                {
                    if (f.groove == null) return false;
                    if (u.Playing && f.endAt < 0f) return true;
                    KwGrooveBuild(f, y, KwGrooveLife);
                    return f.scratch.Count > 0;
                }, () => KwBreakFree(f)));
            }
            var line = f.scratch;
            Vector3 p = new Vector3(a.tip.x, b.y + 0.026f, a.tip.z);
            if (down)
            {
                bool fresh = line.Count == 0 || line[line.Count - 1].z < 0f;
                Vector3 last = fresh ? p : new Vector3(line[line.Count - 1].x, p.y, line[line.Count - 1].y);
                float moved = (p - last).magnitude;
                if (fresh || moved > 0.05f)
                {
                    if (!fresh && moved > 0.8f) { line.Add(new Vector4(p.x, p.z, -1f, Clock)); }
                    f.scratchLong += moved;
                    line.Add(new Vector4(p.x, p.z, f.scratchLong, Clock));
                    if (Random.value < 0.75f)
                        sparks.Emit(p + Vector3.up * 0.02f, (last - p).normalized * Random.Range(0.6f, 2.4f) + Vector3.up * Random.Range(0.8f, 2.6f) + Random.insideUnitSphere * 0.8f,
                            Random.Range(0.02f, 0.04f), Random.Range(0.2f, 0.45f), Tint(BreakSpark(u), 0.3f));
                    if (Random.value < 0.10f) BreakChips(b, p, 1, Vector3.zero, 1.8f);
                }
            }
            else if (line.Count > 0 && line[line.Count - 1].z >= 0f) line.Add(new Vector4(p.x, p.z, -1f, Clock));   // (lifted: the groove stops)
            KwGrooveBuild(f, b.y + 0.026f, KwGrooveLife);
        }

        /// <summary>How long the sword's scratch stays on the board (s).</summary>
        const float KwGrooveLife = 3.4f;

        readonly List<Vector3> grooveV = new List<Vector3>(), grooveN = new List<Vector3>();
        readonly List<Vector2> grooveUv = new List<Vector2>();
        readonly List<Color> grooveC = new List<Color>();
        readonly List<int> grooveT = new List<int>();

        void KwGrooveBuild(KwFx f, float y, float life)
        {
            var line = f.scratch;
            int old = 0;
            while (old < line.Count && Clock - line[old].w > life) old++;
            if (old > 0) line.RemoveRange(0, old);
            grooveV.Clear(); grooveN.Clear(); grooveUv.Clear(); grooveC.Clear(); grooveT.Clear();
            const float Half = 0.055f;
            for (int i = 0; i < line.Count; i++)
            {
                if (line[i].z < 0f) continue;
                Vector3 at = new Vector3(line[i].x, y, line[i].y);
                bool next = i + 1 < line.Count && line[i + 1].z >= 0f, before = i > 0 && line[i - 1].z >= 0f;
                Vector3 to = next ? new Vector3(line[i + 1].x, y, line[i + 1].y) : at, from = before ? new Vector3(line[i - 1].x, y, line[i - 1].y) : at;
                Vector3 way = to - from;
                if (way.sqrMagnitude < 1e-8f) way = Vector3.forward;
                way.Normalize();
                var side = new Vector3(way.z, 0f, -way.x) * Half;
                float age = Clock - line[i].w;
                var c = new Color(Mathf.Clamp01((life - age) / 1.1f), 0.75f * Mathf.Exp(-age / 0.45f), 0f, 1f);
                int k = grooveV.Count;
                grooveV.Add(at - side); grooveV.Add(at + side);
                grooveN.Add(Vector3.up); grooveN.Add(Vector3.up);
                grooveUv.Add(new Vector2(0f, line[i].z)); grooveUv.Add(new Vector2(1f, line[i].z));
                grooveC.Add(c); grooveC.Add(c);
                if (before && k >= 2) grooveT.AddRange(new[] { k - 2, k, k - 1, k - 1, k, k + 1 });
            }
            f.grooveMesh.Clear();
            bool any = grooveT.Count > 0;
            if (any)
            {
                f.grooveMesh.SetVertices(grooveV); f.grooveMesh.SetNormals(grooveN); f.grooveMesh.SetUVs(0, grooveUv); f.grooveMesh.SetColors(grooveC);
                f.grooveMesh.SetTriangles(grooveT, 0);
                f.grooveMesh.RecalculateBounds();
            }
            f.groove.Show(any);
            if (!any) return;
            BreakPaint(f.groove.block, 1f);
            f.groove.Apply();
        }

        // ---------------------------------------------------------------- the walk

        /// <summary>How far he goes between two steps (m).</summary>
        const float KwStepLong = 0.70f;

        /// <summary>Each frame of his walk: he grows and glows, the sword drags, and every step splits the board (the road).</summary>
        void KwBreakWalk(UltShow u, KwFx f, PawnRushSkillParams s, float want, float dt)
        {
            var by = u.by;
            // Grown in half a second, by his own weight: quickly at first, then settling.
            float since = Clock - f.grewAt, k = Mathf.Clamp01(since / 0.62f);
            float from = f.grewFrom, size = Mathf.LerpUnclamped(from, want, 1f - Mathf.Pow(1f - k, 3f) + 0.05f * Mathf.Sin(k * Mathf.PI) * k);
            WantGiant(by, size, 60f);
            float climb = Mathf.Clamp01(since / 0.75f);
            WantSeams(by, Mathf.Lerp(0.15f, 0.62f, Smooth01(since / 0.9f)) + f.heat, climb * 1.15f, 2.2f * (1f - Smooth01((since - 0.55f) / 0.5f)));
            f.heat = Mathf.MoveTowards(f.heat, 0f, dt * 0.9f);
            KwArmStep(u, f, dt);
            if (!f.thud && since > 0.40f)
            {
                // His weight comes onto the board.
                f.thud = true;
                Vector3 feet = FloorUnder(by);
                var bb = BreakOf(u);
                BreakStrike(bb, feet, 1.9f, 0.95f, 0.9f, 2.5f, 2f);
                BreakDust(feet, 14, 0.5f, 3.2f, Vector3.zero, 0.9f);
                BreakChips(bb, feet, 7, Vector3.zero, 2.6f);
                Shake(Viewer == by ? 0.1f : 0.05f, 0.25f);
                KwSound(KwSnd.Land, UltAudience(u, feet));
            }
            var b = BreakOf(u);
            if (b == null) return;
            f.stride = b.walked / KwStepLong;
            int step = Mathf.FloorToInt(f.stride);
            if (step == f.step) return;
            f.step = step;
            KwBreakStep(u, b, f, s, by, Mathf.Max(1f, GiantScaleOf(by)), step);
        }

        /// <summary>One step: the board splits under it, half the road's width to each side, so that the steps join into the road;
        /// a little low dust and a crumb of wood.</summary>
        void KwBreakStep(UltShow u, BreakBoard b, KwFx f, PawnRushSkillParams s, RagdollPawn by, float g, int step)
        {
            Vector3 feet = FloorUnder(by), front = Flat(by.Facing).sqrMagnitude > 1e-4f ? Flat(by.Facing).normalized : Vector3.forward;
            var side = new Vector3(front.z, 0f, -front.x) * ((step & 1) == 0 ? 1f : -1f);
            float half = Mathf.Abs(s != null ? s.kwHalfWidth : 1f);
            Vector3 foot = feet + side * (0.24f * g) + front * 0.1f;
            var road = BreakStrike(b, feet, half * 1.04f, 0.80f, 0.86f, 0.2f, 1.2f);
            if (road != null) road.walked = b.walked;
            BreakStrike(b, foot, 0.45f * g, 1f, 1f, 0.5f, 1.2f);
            BreakDust(foot, 5, 0.25f * g, 1.5f, -front * 0.4f, 0.42f * g);
            SparkBurst(foot + Vector3.up * 0.04f, 2, BreakSpark(u, true), Vector3.up, 60f, 0.8f, 2.2f, 0.35f, 0.025f);
            if ((step & 1) == 0) BreakChips(b, foot, 1, Vector3.zero, 1.9f);
            KwFootSound(u, f, foot);
        }

        /// <summary>A teammate pulled in: a split runs from the road to his feet, and stays under him while he comes.</summary>
        void KwBreakPull(UltShow u, KwFx f, RagdollPawn mate)
        {
            var b = BreakOf(u);
            if (b == null || mate == null || f == null) return;
            Vector3 feet = FloorUnder(mate), near = FloorUnder(u.by);
            float best = float.MaxValue;
            for (int i = 0; i < f.carpet.Count; i++)
            {
                float d = Flat(f.carpet[i] - feet).sqrMagnitude;
                if (d < best) { best = d; near = f.carpet[i]; }
            }
            // It runs there in a tenth of a second, a crooked line.
            Vector3 mid = Vector3.Lerp(near, feet, 0.55f) + new Vector3(Random.Range(-0.25f, 0.25f), 0f, Random.Range(-0.25f, 0.25f));
            BreakStrike(b, near, 0.42f, 0.9f, 1f, 1.4f, 0.8f, mid);
            anims.Add(new Ongoing((age, dt) =>
            {
                if (age < 0.07f) return true;
                if (mate == null) return false;
                BreakStrike(b, mid, 0.42f, 0.9f, 1f, 1.4f, 0.8f, feet);
                BreakStrike(b, feet, 0.7f, 1f, 1f, 1.4f, 0.8f);
                BreakChips(b, feet, 3, Vector3.zero, 2f);
                BreakDust(feet, 6, 0.3f, 1.6f, Vector3.zero, 0.5f);
                return false;
            }) { tick = UltTick.Show });
        }

        // ---------------------------------------------------------------- the wave

        /// <summary>The wave gathering (kwWarn, 0.4 s): inside the fan it will strike - the very one the rule uses - the board
        /// splits, its outline first (a tenth of a second), then the splits run out to the full reach and heat; dust and light are
        /// drawn back to him, the board trembles.</summary>
        void KwBreakWarn(UltShow u, SkillFxEvent e)
        {
            float reach = Mathf.Max(5f, e.size), warn = Params != null ? Params.kwWarn : 0.4f, half = KwHalf;
            Vector3 dir = Flat(e.dir).sqrMagnitude > 1e-4f ? Flat(e.dir).normalized : Vector3.forward, at = Ground(e.at);
            var by = u.by;
            var f = u.state as KwFx;
            if (f != null) f.warnAt = Clock;
            float g = by != null ? Mathf.Max(1f, GiantScaleOf(by)) : 1f;
            var b = BreakOf(u);
            if (b != null)
            {
                int turn = ++b.fanTurn;
                b.fanAt = at; b.fanWay = dir; b.fanReach = reach; b.fanHalf = half;
                b.fanFront = b.fanEdgeFront = 0f; b.fanHard = 1f; b.fanHeat = 0.2f; b.fanEdge = 0.8f; b.fanFlare = 0f; b.fanFlash = 0f;
                float grit = 0f;
                anims.Add(new Ongoing((age, dt) =>
                {
                    if (b.fanTurn != turn || b.over) return false;
                    float c = Mathf.Clamp01(age / warn);
                    b.fanEdgeFront = (reach + 1f) * Mathf.Clamp01(age / 0.10f);
                    b.fanFront = (reach + 0.8f) * Mathf.Pow(c, 0.7f);
                    b.fanFlash = b.fanFront;
                    b.fanFlare = 0.9f * (1f - c);
                    b.fanHeat = 0.25f + 1.55f * c * c;
                    b.fanEdge = 0.9f + 1.3f * c;
                    if (age > warn + 0.3f)
                    {
                        // (The blow never came: it cools.)
                        KwFanCool(u, b, turn, 0.6f, 0.3f);
                        return false;
                    }
                    // Grit jumping off the board all over the fan as it trembles.
                    grit += dt * 60f * c;
                    while (grit >= 1f)
                    {
                        grit -= 1f;
                        float a = Random.Range(-half, half), r = Mathf.Sqrt(Random.value) * b.fanFront;
                        Vector3 p = at + Quaternion.AngleAxis(a * Mathf.Rad2Deg, Vector3.up) * dir * Mathf.Min(r, reach);
                        sparks.Emit(p + Vector3.up * 0.03f, Vector3.up * Random.Range(0.6f, 1.8f) + Random.insideUnitSphere * 0.3f, Random.Range(0.018f, 0.034f), Random.Range(0.2f, 0.4f), Tint(BreakSpark(u), 0.2f));
                    }
                    return true;
                }) { tick = UltTick.Show });
            }
            float dust = 0f, glints = 0f;
            Color gold = SwordSide(by, SwordKingGold), pale = SwordSide(by, SwordKingPale);
            anims.Add(new Ongoing((age, dt) =>
            {
                if (age >= warn) return false;
                float c = age / warn;
                if (f != null) f.heat = Mathf.Max(f.heat, 0.9f * c);
                Vector3 feet = by != null ? FloorUnder(by) : at;
                dust += dt * 34f * g;
                while (dust >= 1f)
                {
                    dust -= 1f;
                    float a = Random.Range(-half, half);
                    Vector3 p = feet + Quaternion.AngleAxis(a * Mathf.Rad2Deg, Vector3.up) * dir * (Random.Range(0.3f, 0.9f) * reach);
                    Vector3 back = Flat(feet - p).normalized;
                    smoke.Emit(p + Vector3.up * 0.08f, back * Random.Range(2.5f, 5f) * (0.6f + c) + Vector3.up * 0.12f, Random.Range(0.3f, 0.6f) * g,
                        Random.Range(0.35f, 0.55f), (Color32)Color.Lerp(SwordDust * 0.7f, SwordDust, Random.value), Random.Range(-40f, 40f));
                }
                // Gold dust drawn to the blade.
                glints += dt * 90f;
                while (glints >= 1f)
                {
                    glints -= 1f;
                    Vector3 to = f != null && f.arm != null && f.arm.drawn ? Vector3.Lerp(f.arm.grip, f.arm.tip, Random.Range(0.35f, 1f)) : HeadOf(by != null ? by : null);
                    Vector3 off = Random.onUnitSphere * Random.Range(0.6f, 1.5f) * g;
                    motes.Emit(to + off, -off * Random.Range(3.5f, 5f), Random.Range(0.025f, 0.055f) * g, Random.Range(0.18f, 0.26f), Tint(Random.value < 0.5f ? pale : gold, Random.value * 0.3f));
                }
                return true;
            }) { tick = UltTick.Show });
            Shake(Viewer == by ? 0.06f : 0.04f, warn);
        }

        /// <summary>The fan cools: hot to nothing over <paramref name="cool"/> s, then its splits close from their finest.</summary>
        void KwFanCool(UltShow u, BreakBoard b, int turn, float cool, float stay)
        {
            float heat = b.fanHeat, edge = b.fanEdge;
            anims.Add(new Ongoing((age, dt) =>
            {
                if (b.fanTurn != turn || b.over) return false;
                // (After the last blow it stays until the board closes with the night.)
                bool last = !u.Playing;
                float k = Mathf.Exp(-age / cool);
                b.fanHeat = Mathf.Lerp(0.16f, heat, k);
                b.fanEdge = Mathf.Lerp(0.14f, edge, k);
                if (!last) b.fanHard = 1f - Mathf.Clamp01((age - stay) / 1.3f);
                return last || b.fanHard > 0f;
            }) { tick = UltTick.Show });
        }

        sealed class KwCrown
        {
            public float born, reach, half;
            public Vector3 at, dir;
            public Quaternion turn;
            public readonly Vector4[] broken = new Vector4[3];
            public readonly float[] brokenAt = { -1f, -1f, -1f };
            public int breaks;
        }

        const float KwRun = 0.32f;
        /// <summary>Where the wave's front is <paramref name="age"/> s into it: as before (0.32 s to the reach).</summary>
        static float KwFront(float age, float reach) => reach * (1f - Mathf.Pow(1f - Mathf.Clamp01(age / KwRun), 2.2f));

        /// <summary>The blow: the sword comes round, a thick crescent leaves it and 왕명's crown stands up behind it, both going out
        /// over the fan as the old front did; the splits flash as it runs over them; wood, dust and sparks with it.</summary>
        void KwBreakWave(UltShow u, SkillFxEvent e)
        {
            float reach = Mathf.Max(5f, e.size), half = KwHalf;
            Vector3 dir = Flat(e.dir).sqrMagnitude > 1e-4f ? Flat(e.dir).normalized : Vector3.forward, at = Ground(e.at);
            var rot = Quaternion.LookRotation(dir, Vector3.up);
            var by = u.by;
            var f = u.state as KwFx;
            float g = by != null ? Mathf.Max(1f, GiantScaleOf(by)) : 1f, warn = Params != null ? Params.kwWarn : 0.4f;
            Color gold = SwordSide(by, SwordKingGold), pale = SwordSide(by, SwordKingPale);
            var b = BreakOf(u);
            var crown = new KwCrown { born = Clock, reach = reach, half = half, at = at, dir = dir, turn = rot };
            if (f != null)
            {
                f.crown = crown;
                f.heat = 1.3f;
                // (The sweep is under way already when the blow came as it was told; else now.)
                if (f.warnAt < 0f || Mathf.Abs(Clock - f.warnAt - warn) > 0.12f) f.warnAt = Clock - warn;
            }
            if (b != null)
            {
                int turn = ++b.fanTurn;
                b.fanAt = at; b.fanWay = dir; b.fanReach = reach; b.fanHalf = half;
                b.fanFront = b.fanEdgeFront = reach + 1f; b.fanHard = 1f;
                b.cutA = at + rot * new Vector3(-Mathf.Sin(half), 0f, Mathf.Cos(half)) * reach + Vector3.up * 0.25f;
                b.cutB = at + rot * new Vector3(Mathf.Sin(half), 0f, Mathf.Cos(half)) * reach + Vector3.up * 2.6f;
                b.cutSet = true;
                anims.Add(new Ongoing((age, dt) =>
                {
                    if (b.fanTurn != turn || b.over) return false;
                    b.fanFlash = KwFront(age, reach);
                    b.fanFlare = 3.4f * (1f - Smooth01((age - 0.22f) / 0.25f));
                    b.fanHeat = 1.9f; b.fanEdge = 2.3f;
                    if (age < 0.42f) return true;
                    b.fanFlare = 0f;
                    KwFanCool(u, b, turn, 0.55f, 1.0f);
                    return false;
                }) { tick = UltTick.Show });
            }

            // The crescent, off his sword.
            var moon = BreakMake("crescent", meshBreakMoon, matBreakMoon);
            moon.tf.SetPositionAndRotation(at, rot);
            float seed = Random.value * 60f;
            anims.Add(new Ongoing((age, dt) =>
            {
                float a = age + 0.02f;
                if (a >= KwRun + 0.20f) return false;
                float r = KwFront(a, reach), k = Mathf.Clamp01(a / KwRun);
                BreakPaint(moon.block, 1f);
                moon.block.SetFloat(BreakFrontId, Mathf.Max(0.7f * g, r));
                moon.block.SetFloat(BreakHalfId, half * Mathf.Lerp(1.12f, 1f, k));
                moon.block.SetVector(BreakThickId, new Vector4(Mathf.Lerp(0.55f, 1.05f, k) * g * 0.8f, Mathf.Lerp(0.26f, 0.46f, k) * g * 0.7f, Mathf.Lerp(1.05f, 0.92f, k) * g * 0.8f, Mathf.Lerp(0.30f, 0.9f, k)));
                moon.block.SetFloat(BreakFlareId, (1f - k) * GameSettings.FlashScale);
                moon.block.SetFloat(BreakBurstId, Mathf.Clamp01((a - KwRun * 0.80f) / (0.20f + KwRun * 0.20f)));
                moon.block.SetFloat(BreakClockId, seed + age);
                moon.Show(true);
                moon.Apply();
                return true;
            }, moon.Free) { tick = UltTick.Show });

            // The crown behind it, growing as it goes out: a point is as wide as 왕명's once it is there.
            var wall = BreakMake("crown", meshBreakCrown, matBreakCrown);
            wall.tf.SetPositionAndRotation(at, rot);
            float far = BreakCrownFar(half);
            const float CrownLag = 0.035f, CrownStand = 0.16f, CrownGo = 0.42f;
            anims.Add(new Ongoing((age, dt) =>
            {
                float a = age - CrownLag;
                if (a <= 0f) return true;
                if (a >= KwRun + CrownStand + CrownGo) return false;
                float r = Mathf.Max(0.5f, KwFront(a, reach) - 0.35f), k = r / far;
                float up = 1.75f * Smooth01(a / 0.12f) * Mathf.Lerp(0.75f, 1f, k);
                wall.tf.localScale = new Vector3(k, up, k);
                BreakPaint(wall.block, 1f);
                wall.block.SetVector(BreakThickId, new Vector4(0f, 0f, 0f, BreakPoints));
                wall.block.SetFloat(BreakHeatId, 1.1f);
                wall.block.SetFloat(BreakFlareId, GameSettings.FlashScale * 0.9f * Mathf.Exp(-a / 0.12f));
                wall.block.SetFloat(BreakBurstId, Smooth01((a - KwRun - CrownStand) / CrownGo));
                for (int i = 0; i < 3; i++)
                {
                    float since = crown.brokenAt[i] >= 0f ? Clock - crown.brokenAt[i] : -1f;
                    var v = crown.broken[i];
                    v.y = since < 0f ? 0f : Mathf.Clamp01(since / 0.16f + 0.05f);
                    wall.block.SetVector(BreakBrokenIds[i], v);
                }
                wall.Show(true);
                wall.Apply();
                return true;
            }, wall.Free) { tick = UltTick.Show });

            float puffs = 0f, skim = 0f, wood = 0f, front = 0f;
            anims.Add(new Ongoing((age, dt) =>
            {
                if (age >= KwRun + 0.05f) return false;
                front = KwFront(age, reach);
                float width = 2f * half * front;
                puffs += dt * (70f + 26f * width);
                while (puffs >= 1f)
                {
                    puffs -= 1f;
                    float a = Random.Range(-half, half) * 0.95f;
                    Vector3 d = rot * new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                    smoke.Emit(at + d * Mathf.Max(0.3f, front - 0.4f) + Vector3.up * Random.Range(0.06f, 0.25f), d * Random.Range(2.5f, 7f) + Vector3.up * Random.Range(0.1f, 0.8f),
                        Random.Range(0.7f, 1.6f) * g * Mathf.Lerp(0.6f, 1.1f, front / reach), Random.Range(0.8f, 1.9f), (Color32)Color.Lerp(SwordDust * 0.8f, SwordDust, Random.value), Random.Range(-60f, 60f));
                }
                skim += dt * (24f + 5f * width);
                while (skim >= 1f)
                {
                    skim -= 1f;
                    float a = Random.Range(-half, half) * 0.95f;
                    Vector3 d = rot * new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                    sparks.Emit(at + d * front + Vector3.up * 0.08f, d * Random.Range(6f, 13f) + Vector3.up * Random.Range(0.8f, 3.5f), Random.Range(0.03f, 0.055f) * g, Random.Range(0.25f, 0.55f),
                        Tint(Random.value < 0.5f ? pale : gold, Random.value * 0.4f));
                }
                wood += dt * 70f;
                while (wood >= 1f)
                {
                    wood -= 1f;
                    float a = Random.Range(-half, half) * 0.95f;
                    Vector3 d = rot * new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                    BreakChips(b, at + d * front, 1, d * Random.Range(2f, 5f), 3.2f);
                }
                return true;
            }) { tick = UltTick.Show });
            Flare(at + dir + Vector3.up * 1.2f, pale, 4.5f, Mathf.Max(10f, reach * 0.8f), KwRun + 0.15f, () => at + dir * Mathf.Max(1f, front) + Vector3.up * 1.2f);
            BreakStrike(b, at + dir * 0.3f, 1.7f, 1f, 1f, 1.2f, 1.5f);
            BreakDust(at, 22, 0.6f, 6f, dir * 0.8f, 1f);
            var cam = ViewCamera;
            float near = cam != null ? Mathf.Clamp01(1f - Vector3.Distance(cam.transform.position, at) / 35f) : 0.5f;
            Shake(Viewer == by ? 0.32f : 0.24f * near, 0.55f);
        }

        static readonly int[] BreakBrokenIds = { Shader.PropertyToID("_Broken0"), Shader.PropertyToID("_Broken1"), Shader.PropertyToID("_Broken2") };

        /// <summary>Whoever he walks into (KwSwordShove, every 0.2 s while he ploughs on): the board gives under the one he drives
        /// before him, a split running out the way he is pushed, its chips and dust thrown on that way; the first of a meeting is
        /// the big one, the ones after it the push going on. No ring, no ribbon.</summary>
        void KwBreakShove(UltShow u, RagdollPawn t, Vector3 push, Vector3 contact, float g, bool first)
        {
            var b = BreakOf(u);
            Vector3 feet = FloorUnder(t), from = feet - push * 0.35f * g;
            BreakStrike(b, from, (first ? 0.75f : 0.40f) * g, 0.95f, 0.95f, 0.8f, 1.1f, from + push * (first ? 1.5f : 0.8f) * g);
            BreakChips(b, feet, first ? 10 : 3, push * (first ? 3.2f : 2f), first ? 3.4f : 2.2f);
            BreakDust(feet, first ? 13 : 5, 0.35f * g, first ? 5.5f : 3.2f, push, (first ? 0.75f : 0.5f) * g);
            SparkBurst(contact, first ? 24 : 8, BreakSpark(u), push + Vector3.up * 0.25f, 38f, 5f, 14f, 0.35f, 0.035f);
            KwHurtBlow(u, t, push, g, first, b != null ? b.y : feet.y);
        }

        // ---------------------------------------------------------------- the blow landing on whoever he walks into

        /// <summary>One body he struck: where on it (the model at rest), and how far its cracks go.</summary>
        sealed class KwHurt
        {
            public Vector3 at;
            public float born, struck, reach, from;
            public Mesh baked;
            public Color edge, lip;
        }

        readonly Dictionary<RagdollPawn, KwHurt> kwHurts = new Dictionary<RagdollPawn, KwHurt>();
        readonly Dictionary<Mesh, List<Vector3>> kwRest = new Dictionary<Mesh, List<Vector3>>();
        const float KwHurtStay = 0.95f;

        /// <summary>2027-01-01 (사용자: "킹워크 할 때 상대한테 갈 때 데미지 들어 가는 거 이펙트도 넣어줘"): the damage is seen on the
        /// one he walks into. Where the king meets him his body cracks, white-hot, and gold splinters break off there towards this
        /// view; every push after it runs the cracks further over him and heats them again. They cool to a charred line and
        /// close in under a second. Only the picture: no push, reach or count changes.</summary>
        void KwHurtBlow(UltShow u, RagdollPawn t, Vector3 push, float g, bool first, float floor)
        {
            BreakBuild();
            Vector3 chest = ChestOf(t), to = Flat(u.by.Hips.position - t.Hips.position);
            to = to.sqrMagnitude > 1e-4f ? to.normalized : -push;
            Vector3 at = chest + to * 0.32f * g + Vector3.up * 0.32f * g;
            var side = new Vector3(to.z, 0f, -to.x);
            for (int i = 0; i < (first ? 9 : 3); i++)
                BreakFling("splinter", meshBreakShards[i < 2 && first ? 1 : Random.Range(3, 5)], matBreakMetal, at + Random.insideUnitSphere * 0.12f * g,
                    push * Random.Range(1.5f, 5.5f) + side * Random.Range(-2.2f, 2.2f) + Vector3.up * Random.Range(2f, 5f), Random.Range(0.55f, 1f), Random.Range(0.7f, 1.2f), floor, false);
            KwHurtEdge(u, at, -to, g, floor);
            SparkBurst(at, first ? 26 : 10, BreakSpark(u), push * 0.8f - to * 0.3f + Vector3.up * 0.5f, 55f, 3f, 10f, 0.5f, 0.075f);
            if (first) SparkBurst(at, 16, SwordSide(u.by, SwordKingPale), push + Vector3.up * 0.5f, 70f, 3f, 9f, 0.45f, 0.05f);

            var skin = t.skin;
            if (matBreakSeams == null || skin == null || g > 1.05f) return;
            var rest = KwRestOf(skin.sharedMesh);
            if (rest == null) return;
            if (!kwHurts.TryGetValue(t, out var h))
            {
                kwHurts[t] = h = new KwHurt { born = Clock, baked = new Mesh { name = "Kw struck body", hideFlags = HideFlags.HideAndDontSave } };
                first = true;
                var mine = h;
                anims.Add(new Ongoing((age, dt) => KwHurtDraw(t, mine), () =>
                {
                    Destroy(mine.baked);
                    if (kwHurts.TryGetValue(t, out var now) && now == mine) kwHurts.Remove(t);
                }) { tick = UltTick.Show });
            }
            if (first)
            {
                BakeSkin(skin, h.baked);
                Vector3 want = Quaternion.Inverse(skin.transform.rotation) * (at - skin.transform.position);
                var v = h.baked.vertices;
                float best = float.MaxValue;
                for (int i = 0; i < v.Length && i < rest.Count; i++)
                {
                    float d = (v[i] - want).sqrMagnitude;
                    if (d < best) { best = d; h.at = rest[i]; }
                }
                h.from = 0f;
                h.reach = 0.42f;
            }
            else
            {
                h.from = h.reach;
                h.reach = Mathf.Min(0.95f, h.reach + 0.16f);
            }
            h.struck = Clock;
            h.edge = SwordSide(u.by, BreakEdgeColor);
            h.lip = SwordSide(u.by, BreakLipColor);
        }

        /// <summary>The blow's edge: a short thick crescent of his wave's gold, between the two of them, going through the one struck.</summary>
        void KwHurtEdge(UltShow u, Vector3 at, Vector3 way, float g, float floor)
        {
            var moon = BreakMake("blow", meshBreakMoon, matBreakMoon);
            Vector3 from = new Vector3(at.x, floor, at.z) - way * (1.15f * g);
            moon.tf.SetPositionAndRotation(from, Quaternion.LookRotation(way, Vector3.up) * Quaternion.Euler(0f, 0f, Random.Range(-16f, 16f)));
            float seed = Random.value * 60f;
            const float Life = 0.26f;
            anims.Add(new Ongoing((age, dt) =>
            {
                if (age >= Life) return false;
                float k = Mathf.Clamp01((age + 0.02f) / 0.12f);
                BreakPaint(moon.block, 1f);
                moon.block.SetFloat(BreakFrontId, Mathf.Lerp(0.75f, 1.55f, 1f - (1f - k) * (1f - k)) * g);
                moon.block.SetFloat(BreakHalfId, 0.95f);
                moon.block.SetVector(BreakThickId, new Vector4(0.42f * g, 0.2f * g, 0.5f * g, 0.7f));
                moon.block.SetFloat(BreakFlareId, (1f - k) * GameSettings.FlashScale);
                moon.block.SetFloat(BreakBurstId, Mathf.Clamp01((age - 0.09f) / (Life - 0.09f)));
                moon.block.SetFloat(BreakClockId, seed + age);
                moon.Show(true);
                moon.Apply();
                return true;
            }, moon.Free) { tick = UltTick.Show });
        }

        bool KwHurtDraw(RagdollPawn t, KwHurt h)
        {
            float age = Clock - h.struck;
            if (t == null || t.skin == null || age >= KwHurtStay) return false;
            var skin = t.skin;
            if (!skin.enabled || !skin.gameObject.activeInHierarchy || GiantScaleOf(t) > 1.05f || GiantScaleOf(t) < 0.95f) return true;
            var rest = KwRestOf(skin.sharedMesh);
            if (rest == null) return false;
            BakeSkin(skin, h.baked);
            if (h.baked.vertexCount != rest.Count) return false;
            h.baked.SetUVs(3, rest);
            float run = 1f - Mathf.Pow(1f - Mathf.Clamp01((age + 0.02f) / 0.11f), 2f), gone = Smooth01((age - 0.55f) / (KwHurtStay - 0.55f));
            var block = breakSeamBlock ??= new MaterialPropertyBlock();
            block.Clear();
            block.SetColor(BreakEdgeId, h.edge);
            block.SetColor(BreakLipId, h.lip);
            block.SetVector(KwHurtId, new Vector4(h.at.x, h.at.y, h.at.z, Mathf.Max(0.02f, Mathf.Lerp(h.from, h.reach, run) * (1f - 0.35f * gone))));
            block.SetFloat(KwCharId, 0.9f * (1f - gone));
            block.SetFloat(BreakHeatId, (0.35f + 1.25f * Mathf.Exp(-age / 0.16f)) * (1f - Smooth01((age - 0.25f) / 0.5f)) * Mathf.Lerp(0.6f, 1f, GameSettings.FlashScale));
            var world = Matrix4x4.TRS(skin.transform.position, skin.transform.rotation, Vector3.one);
            var rp = new RenderParams(matBreakSeams) { matProps = block, shadowCastingMode = ShadowCastingMode.Off, receiveShadows = false, layer = skin.gameObject.layer, worldBounds = skin.bounds };
            for (int i = 0; i < h.baked.subMeshCount; i++) Graphics.RenderMesh(rp, h.baked, i, world);
            return true;
        }

        static readonly int KwHurtId = Shader.PropertyToID("_Hurt"), KwCharId = Shader.PropertyToID("_Char");

        /// <summary>A model's vertices as it was made, its longest side 1 (null where it cannot be read).</summary>
        List<Vector3> KwRestOf(Mesh mesh)
        {
            if (mesh == null) return null;
            if (kwRest.TryGetValue(mesh, out var l)) return l;
            if (mesh.isReadable)
            {
                l = new List<Vector3>(mesh.vertexCount);
                mesh.GetVertices(l);
                Vector3 s = mesh.bounds.size;
                float k = 1f / Mathf.Max(1e-5f, Mathf.Max(s.x, Mathf.Max(s.y, s.z)));
                for (int i = 0; i < l.Count; i++) l[i] *= k;
            }
            kwRest[mesh] = l;
            return l;
        }

        /// <summary>Whoever the wave throws: as the crown reaches where he stood a piece of it breaks out on him and flies as gold
        /// shards; he takes the blow (a flash, sparks and dust the wave's way) and trails smoke and embers while he flies.</summary>
        void KwBreakImpact(UltShow u, SkillFxEvent e)
        {
            var t = e.target;
            Vector3 at = ChestOf(t), stood = FloorUnder(t);
            Vector3 dir = Flat(e.dir).sqrMagnitude > 1e-4f ? Flat(e.dir).normalized : Vector3.forward;
            Color gold = SwordSide(u.by, SwordKingGold), pale = SwordSide(u.by, SwordKingPale);
            float g = Mathf.Max(1f, GiantScaleOf(t));
            var b = BreakOf(u);
            var f = u.state as KwFx;
            Flare(at, pale, 4f, 8f, 0.2f);
            SparkBurst(at, 30, pale, dir + Vector3.up * 0.25f, 45f, 7f, 18f, 0.5f, 0.045f);
            BreakDust(at, 10, 0.3f * g, 5f, dir, 0.7f * g);
            BreakRim(u, Cell(stood), 0.75f);

            // The crown gets there a moment after the blow counts (it runs out from him): then it breaks.
            // (Whoever it threw is told before the wave itself is: its crown is looked for a frame later.)
            float wait = -1f, told = Clock;
            KwCrown crown = null;
            anims.Add(new Ongoing((age, dt) =>
            {
                if (wait < 0f)
                {
                    crown = f?.crown;
                    bool mine = crown != null && Mathf.Abs(crown.born - told) < 0.1f;
                    if (!mine && age < 0.06f) return true;
                    if (!mine) crown = null;
                    float x = crown != null ? Mathf.Clamp01((Flat(stood - crown.at).magnitude + 0.1f) / Mathf.Max(1f, crown.reach)) : 0f;
                    wait = crown != null ? age + Mathf.Max(0f, KwRun * (1f - Mathf.Pow(1f - x, 1f / 2.2f)) + 0.035f - (Clock - crown.born)) : 0f;
                }
                if (age < wait) return true;
                Vector3 where = stood + Vector3.up * 0.75f * g;
                if (crown != null)
                {
                    float a = Vector3.SignedAngle(crown.dir, Flat(stood - crown.at), Vector3.up) * Mathf.Deg2Rad;
                    float place = Mathf.Clamp01(a / (2f * crown.half) + 0.5f) * BreakPoints;
                    int slot = crown.breaks++ % 3;
                    crown.broken[slot] = new Vector4(place, 0f, 0.95f, 0f);
                    crown.brokenAt[slot] = Clock;
                }
                BreakBuild();
                for (int i = 0; i < 15; i++)
                {
                    var mesh = meshBreakShards[i < 3 ? 0 : i < 6 ? 1 : i < 9 ? 2 : Random.Range(3, 5)];
                    var side = new Vector3(dir.z, 0f, -dir.x) * Random.Range(-0.7f, 0.7f);
                    BreakFling("shard", mesh, matBreakMetal, where + side + Vector3.up * Random.Range(-0.5f, 0.6f),
                        dir * Random.Range(2.5f, 8.5f) + side * 2.2f + Vector3.up * Random.Range(1.5f, 5.5f), Random.Range(0.42f, 0.85f), Random.Range(1.0f, 1.8f), b != null ? b.y : stood.y, false);
                }
                SparkBurst(where, 26, gold, dir + Vector3.up * 0.4f, 60f, 4f, 13f, 0.55f, 0.04f);
                BreakStrike(b, stood, 1.15f, 1f, 1f, 1.1f, 1.2f);
                BreakChips(b, stood, 6, dir * 2.5f, 3f);
                return false;
            }) { tick = UltTick.Show });

            float puffs = 0f, embers = 0f;
            anims.Add(new Ongoing((age, dt) =>
            {
                if (t == null || age >= 1.1f) return false;
                var body = t.bodies[0];
                Vector3 v = body != null ? body.linearVelocity : Vector3.zero;
                float speed = v.magnitude;
                if (age > 0.25f && speed < 2.5f) return false;
                Vector3 c = ChestOf(t);
                float k = Mathf.Clamp01(speed / 10f) * (1f - age / 1.1f);
                puffs += dt * 40f * k;
                while (puffs >= 1f)
                {
                    puffs -= 1f;
                    smoke.Emit(c + Random.insideUnitSphere * 0.25f * g, -v * 0.05f + Vector3.up * 0.3f, Random.Range(0.3f, 0.6f) * g, Random.Range(0.5f, 0.9f),
                        (Color32)Color.Lerp(SwordDust * 0.8f, SwordDust, Random.value), Random.Range(-60f, 60f));
                }
                embers += dt * 40f * k;
                while (embers >= 1f)
                {
                    embers -= 1f;
                    motes.Emit(c + Random.insideUnitSphere * 0.35f * g, Random.insideUnitSphere * 0.8f + Vector3.up * 0.5f, Random.Range(0.025f, 0.05f) * g,
                        Random.Range(0.4f, 0.8f), Tint(Random.value < 0.4f ? pale : SwordSide(u.by, SwordEmber), Random.value * 0.3f));
                }
                return true;
            }) { tick = UltTick.Show });
        }

        /// <summary>What his walk made for itself, given back.</summary>
        void KwBreakFree(KwFx f)
        {
            if (f == null) return;
            f.arm?.Free();
            f.groove?.Free();
            if (f.grooveMesh != null) Destroy(f.grooveMesh);
            f.groove = null;
            f.grooveMesh = null;
        }
    }
}
