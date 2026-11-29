using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// What happens when: the preview's effects replayed from the manifest, the glass and silk sounds, a few things the
    /// manifest does not hold (the fury's dark pool, the blush, the roses of the waltz's fourth round), and what the
    /// eyes do. Times are seconds into the performance (EMOTE_SCRIPTS_QUEEN §7).
    /// </summary>
    public sealed partial class QueenEmotePlayer
    {
        struct Cue { public float at; public System.Action act; }

        readonly List<Cue> cues = new List<Cue>();
        readonly HashSet<string> sounds = new HashSet<string>();
        int round;          // which round of the dance a repeated cue fires in
        float firing;       // the exact time of the cue being fired

        /// <summary>Every sound this emote's cues ask for (names in Resources/Emotes/Sfx).</summary>
        public IEnumerable<string> CueSounds => sounds;

        void At(float t, System.Action act) => cues.Add(new Cue { at = t, act = act });

        void Play(float t, string name, float level = 1f, float pitch = 1f)
        {
            sounds.Add("queen_" + name);
            At(t, () => Sound?.Invoke("queen_" + name, level * Loudness, pitch, HeadCentre));
        }

        /// <summary>After three rounds the dance quietens, so the neighbours do not tire of it.</summary>
        float Loudness => Info.loop && round >= 3 ? 0.5f : 1f;

        /// <summary>One-off emotes fire each cue once. The dance repeats the cues of its second round
        /// [open + round, open + 2 round) every round after it.</summary>
        void RunCues(float from, float to)
        {
            if (!Info.loop)
            {
                foreach (var c in cues)
                    if (c.at > from && c.at <= to) { firing = c.at; c.act(); }
                return;
            }
            float second = Info.open + Info.length, third = second + Info.length;
            foreach (var c in cues)
            {
                if (c.at < second)
                {
                    if (c.at > from && c.at <= to) { round = 0; firing = c.at; c.act(); }
                }
                else if (c.at < third)
                {
                    for (int r = 0; c.at + r * Info.length <= to; r++)
                        if (c.at + r * Info.length > from) { round = r + 1; firing = c.at + r * Info.length; c.act(); }
                }
            }
        }

        void BuildCues()
        {
            foreach (var e in data.Effects)
            {
                QueenEmoteData.Fx line = e;
                At(Moment(line.first), () => Replay(line));
            }
            foreach (var p in data.Paths)
            {
                QueenEmoteData.Path path = p;
                At(Moment(path.first), () => Petal(path));
            }
            switch (Id)
            {
                case QueenEmoteId.Spin: SpinCues(); break;
                case QueenEmoteId.Taunt: TauntCues(); break;
                case QueenEmoteId.Waltz: WaltzCues(); break;
                case QueenEmoteId.Fluster: FlusterCues(); break;
                case QueenEmoteId.Fury: FuryCues(); break;
            }
            cues.Sort((a, b) => a.at.CompareTo(b.at));
        }

        /// <summary>The emote time of a manifest frame; the very first frame still fires.</summary>
        static float Moment(int frame) => Mathf.Max(0.001f, (frame - 1) / 30f - QueenEmoteCatalog.ClipLead);

        // ------------------------------------------------------------------ the preview's effects, drawn again

        static readonly Regex
            StrokeKind = new Regex("^(Snap|Tik|Pong|CatchR|CatchL|Startle|Chak|Bump|Pok|Catch|Slam|TokL|TokR|CrashRays|Flinch|SnapRay|Breath)\\d+$|^Shiver\\d+_\\d+$|^Hot-?\\d+_\\d+$"),
            PowderKind = new Regex("^(Cloud|Trail|PokBurst)\\d+$"),
            PuffKind = new Regex("^(Mist|BreathPuff|SlamDust)\\d+$"),
            SliverKind = new Regex("^(Splinter|Shard)\\d+$"),
            SweatKind = new Regex("^Sweat(Drop|A|B)$"),
            ShineKind = new Regex("^Sweat(A|B)?Shine$"),
            HazeKind = new Regex("^Haze-?\\d+$"),
            SilentKind = new Regex("^(Sweat(A|B)?Rim|ExclDot|ExclEdge.*|Blush.*)$");     // drawn by another line or by code

        void Replay(in QueenEmoteData.Fx e)
        {
            string name = e.name;
            float life = Mathf.Max(2, e.last - e.first + 1) / 30f;
            Vector3 p0 = At(e.from), p1 = At(e.middle), p2 = At(e.to);
            float s0 = e.sizeFrom * W, s1 = e.sizeMiddle * W, s2 = e.sizeTo * W;
            Color c = e.color;
            c.a = 1f;
            if (SilentKind.IsMatch(name)) return;
            if (StrokeKind.IsMatch(name))
                Stroke(name, c, life, p0, p1, p2, s0, s1, s2);
            else if (PowderKind.IsMatch(name))
            {
                c.a = 0.88f;
                Follow(PawnEmoteFx.Shape.Ball, c, false, life, p0, p1, p2, s0, s1, s2, 0.65f);
            }
            else if (PuffKind.IsMatch(name))
                Follow(PawnEmoteFx.Shape.Ball, new Color(c.r, c.g, c.b, 0.85f), false, life, p0, p1, p2, s0, s1, s2, 0.6f);
            else if (SliverKind.IsMatch(name))
                Sliver(c, life, p0, p1, p2, Mathf.Max(s1, 0.025f * W));
            else if (SweatKind.IsMatch(name))
            {
                // a drop: a heart upside down is round below and pointed above
                var b = Follow(PawnEmoteFx.Shape.Heart, c, false, life, p0, p1, p2, s0 * 0.95f, s1 * 0.95f, s2 * 0.7f, 0.85f);
                b.billboard = true;
                b.roll = 180f;
                b.stretch = new Vector3(0.8f, 1.15f, 1f);
            }
            else if (ShineKind.IsMatch(name))
                Follow(PawnEmoteFx.Shape.Ball, new Color(1f, 1f, 1f, 0.9f), false, life, p0, p1, p2, s0 * 0.7f, s1 * 0.7f, s2 * 0.6f, 0.85f);
            else if (HazeKind.IsMatch(name))
                Follow(PawnEmoteFx.Shape.Disc, new Color(c.r, c.g, c.b, 0.45f), false, life, p0, p1, p2, s0, s1, s2, 0.85f).update += Upright;
            else if (name == "ExclBar")
            {
                var b = Follow(PawnEmoteFx.Shape.Bang, c, false, life, p0, p1, p2, s0 * 2.1f, s1 * 2.1f, s2 * 2.1f, 0.85f);
                b.billboard = true;
            }
            else if (name == "DustRing")
                DustCloud(p0);
            else
            {
                // everything else is a glint: a four-point star that pops, turns and goes out
                var b = Follow(PawnEmoteFx.Shape.Spark, c, true, life, p0, p1, p2, s0 * 1.08f, s1 * 1.08f, s2 * 1.08f, 0.8f);
                b.billboard = true;
                b.roll = -14f;
                b.spin = 52f / life;
            }
        }

        /// <summary>Turns a flat disc (it lies in its XZ plane) to stand facing the camera.</summary>
        void Upright(PawnEmoteFx.Bit b, float age)
        {
            if (eye != null) b.t.rotation = eye.transform.rotation * Quaternion.Euler(-90f, 0f, 0f);
        }

        /// <summary>A shape that goes through the preview piece's start, middle and end, at its sizes.</summary>
        PawnEmoteFx.Bit Follow(PawnEmoteFx.Shape shape, Color color, bool additive, float life, Vector3 p0, Vector3 p1, Vector3 p2,
                               float s0, float s1, float s2, float fadeFrom)
        {
            var b = fx.Spawn(shape, firing, p0, color, life, Mathf.Max(0.001f, s0), additive);
            b.fadeFrom = fadeFrom;
            b.popIn = 0f;
            Vector3 control = p1 * 2f - (p0 + p2) * 0.5f;      // a curve through the middle point
            b.update = (bit, age) =>
            {
                float k = Mathf.Clamp01(age / bit.life), m = 1f - k;
                bit.t.position = p0 * (m * m) + control * (2f * m * k) + p2 * (k * k);
                float size = k < 0.5f ? Mathf.Lerp(s0, s1, k * 2f) : Mathf.Lerp(s1, s2, k * 2f - 1f);
                bit.t.localScale = bit.stretch * Mathf.Max(0f, size);
            };
            return b;
        }

        /// <summary>A short line that runs out from where it burst, lying along the way it goes.</summary>
        void Stroke(string name, Color color, float life, Vector3 p0, Vector3 p1, Vector3 p2, float s0, float s1, float s2)
        {
            Vector3 away = p2 - p0;
            float fixedRoll = 0f;
            bool still = away.magnitude < 0.03f * W || name.StartsWith("Shiver", System.StringComparison.Ordinal)
                         || name.StartsWith("Hot", System.StringComparison.Ordinal);
            if (name.StartsWith("Hot", System.StringComparison.Ordinal)) fixedRoll = -28f;
            var b = Follow(PawnEmoteFx.Shape.Quad, color, false, life, p0, p1, p2, s0, s1, s2, 0.75f);
            b.billboard = false;
            float width = name.StartsWith("SnapRay", System.StringComparison.Ordinal) ? 0.11f : 0.16f;
            b.stretch = new Vector3(width, 1f, 1f);
            var follow = b.update;
            b.update = (bit, age) =>
            {
                follow(bit, age);
                if (eye == null) return;
                Transform cam = eye.transform;
                float roll = fixedRoll;
                if (!still)
                {
                    float x = Vector3.Dot(away, cam.right), y = Vector3.Dot(away, cam.up);
                    if (x * x + y * y > 1e-8f) roll = -Mathf.Atan2(x, y) * Mathf.Rad2Deg;
                }
                bit.t.rotation = cam.rotation * Quaternion.Euler(0f, 0f, roll);
            };
        }

        void Sliver(Color color, float life, Vector3 p0, Vector3 p1, Vector3 p2, float size)
        {
            var b = fx.Spawn(PawnEmoteFx.Shape.Cube, firing, p0, color, life, size, false);
            b.fadeFrom = 0.75f;
            b.popIn = 0f;
            Vector3 control = p1 * 2f - (p0 + p2) * 0.5f;
            Vector3 axis = new Vector3(fx.Range(-1f, 1f), fx.Range(-1f, 1f), fx.Range(-1f, 1f)).normalized;
            float spin = fx.Range(500f, 1100f), phase = fx.Range(0f, 360f);
            b.update = (bit, age) =>
            {
                float k = Mathf.Clamp01(age / bit.life), m = 1f - k;
                bit.t.position = p0 * (m * m) + control * (2f * m * k) + p2 * (k * k);
                bit.t.rotation = Quaternion.AngleAxis(phase + spin * age, axis);
                bit.t.localScale = new Vector3(0.3f, 1f, 0.18f) * size;
            };
        }

        /// <summary>One rose petal along its whole flight in the preview.</summary>
        void Petal(QueenEmoteData.Path path)
        {
            int n = path.at.Length;
            var at = new Vector3[n];
            var turn = new Quaternion[n];
            for (int i = 0; i < n; i++)
            {
                at[i] = At(path.at[i]);
                Vector3 normal = Direction(path.normal[i]);
                turn[i] = Quaternion.FromToRotation(Vector3.back, normal);
            }
            float life = Mathf.Max(2, path.last - path.first + 1) / 30f;
            var b = fx.Spawn(PawnEmoteFx.Shape.Heart, firing, at[0], path.color, life, path.size[0] * W, false);
            b.fadeFrom = 0.92f;
            b.popIn = 0f;
            b.billboard = false;
            b.update = (bit, age) =>
            {
                float k = Mathf.Clamp(age * 15f, 0f, n - 1);      // a sample every second frame
                int i = Mathf.Min((int)k, n - 2 < 0 ? 0 : n - 2), j = Mathf.Min(i + 1, n - 1);
                float w = k - i;
                bit.t.position = Vector3.Lerp(at[i], at[j], w);
                bit.t.rotation = Quaternion.Slerp(turn[i], turn[j], w);
                bit.t.localScale = new Vector3(1.1f, 1.4f, 1f) * (Mathf.Lerp(path.size[i], path.size[j], w) * W);
            };
        }

        /// <summary>The sceptre's dust: specks spreading out (never a drawn ring - the skill's warning is a ring).</summary>
        void DustCloud(Vector3 centre)
        {
            centre.y = Ground.y + 0.05f * W;
            for (int i = 0; i < 34; i++)
            {
                float a = (i + fx.Range(-0.3f, 0.3f)) * Mathf.PI * 2f / 34f;
                Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                float reach = fx.Range(0.7f, 1.4f) * W, size = fx.Range(0.035f, 0.1f) * W, high = fx.Range(0.02f, 0.2f) * W;
                float from = fx.Range(0.15f, 0.45f) * W;
                Vector3 start = centre + dir * from;
                var b = fx.Spawn(PawnEmoteFx.Shape.Ball, firing, start, new Color(0.8f, 0.76f, 0.67f, 0.38f), 0.55f, size, false);
                b.popIn = 0f;
                b.fadeFrom = 0.15f;
                b.update = (bit, age) =>
                {
                    float u = Mathf.Clamp01(age / bit.life), e = 1f - (1f - u) * (1f - u) * (1f - u);
                    bit.t.position = start + dir * ((reach - from) * e) + Vector3.up * (high * e);
                    bit.t.localScale = Vector3.one * (size * (0.7f + 0.6f * e));
                };
            }
        }

        void Twinkles(Vector3 at, int count, Color color, float size, float spread, float life = 0.45f)
        {
            for (int i = 0; i < count; i++)
            {
                Vector3 off = new Vector3(fx.Range(-1f, 1f), fx.Range(-1f, 1f), fx.Range(-1f, 1f)) * (spread * W);
                var b = fx.Spawn(PawnEmoteFx.Shape.Spark, firing, at + off, color, life * fx.Range(0.7f, 1.2f), size * W * fx.Range(0.6f, 1.2f), true);
                b.velocity = off * 0.8f;
                b.drag = 3f;
                b.spin = fx.Range(-120f, 120f);
                b.size1 = size * W * 0.2f;
                b.fadeFrom = 0.4f;
            }
        }

        static readonly Color Gold = new Color(1f, 0.82f, 0.25f), Ice = new Color(0.78f, 0.9f, 1f),
            RoseRed = new Color(0.82f, 0.06f, 0.2f), RoseDeep = new Color(0.55f, 0f, 0.1f), RosePink = new Color(1f, 0.4f, 0.55f),
            Leaf = new Color(0.12f, 0.5f, 0.24f);

        // ------------------------------------------------------------------ the dark pool under the fury

        Transform pool;
        Renderer poolRenderer;
        Mesh poolMesh;
        const int PoolSteps = 36;

        /// <summary>"Only around the queen gets dark": a soft disc on the floor, fading in and out in place.</summary>
        void TickPool(bool on)
        {
            if (Id != QueenEmoteId.Fury || alphaShader == null) return;
            float amount = on ? 0.8f * Ramp(time, 1.02f, 1.40f) * (1f - Ramp(time, 4.10f, 4.56f)) : 0f;
            if (pool == null)
            {
                if (amount <= 0f) return;
                pool = new GameObject("Queen emote dark pool").transform;
                pool.SetParent(root, false);
                pool.position = Ground + Vector3.up * (0.0035f * W);
                poolMesh = BandedDisc(64, PoolSteps, 0.8f * unit, 1.7f * unit);
                pool.gameObject.AddComponent<MeshFilter>().sharedMesh = poolMesh;
                poolRenderer = pool.gameObject.AddComponent<MeshRenderer>();
                poolRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                var mats = new Material[PoolSteps];
                for (int i = 0; i < PoolSteps; i++) mats[i] = alphaShader;
                poolRenderer.sharedMaterials = mats;
                poolRenderer.sortingOrder = -200;
            }
            poolRenderer.enabled = amount > 0.001f;
            for (int i = 0; i < PoolSteps; i++)
            {
                // the middle band is darkest, fading smoothly to nothing at the rim
                float k = i == 0 ? 1f : 1f - Mathf.SmoothStep(0f, 1f, (i - 0.5f) / (PoolSteps - 1f));
                block.Clear();
                block.SetColor(BaseColor, new Color(0.07f, 0.07f, 0.15f, amount * k));
                poolRenderer.SetPropertyBlock(block, i);
            }
        }

        static float Ramp(float t, float a, float b) => Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - a) / (b - a)));

        /// <summary>A flat disc: sub mesh 0 is the middle up to <paramref name="core"/>, the others are bands out to
        /// <paramref name="rim"/>.</summary>
        static Mesh BandedDisc(int sides, int bands, float core, float rim)
        {
            var v = new List<Vector3> { Vector3.zero };
            for (int band = 0; band < bands; band++)
            {
                float radius = Mathf.Lerp(core, rim, band / (bands - 1f));
                for (int i = 0; i < sides; i++)
                {
                    float a = i * Mathf.PI * 2f / sides;
                    v.Add(new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius));
                }
            }
            var mesh = new Mesh { name = "Queen emote disc", hideFlags = HideFlags.HideAndDontSave, subMeshCount = bands };
            mesh.SetVertices(v);
            for (int band = 0; band < bands; band++)
            {
                var t = new List<int>();
                for (int i = 0; i < sides; i++)
                {
                    int next = (i + 1) % sides, outer = 1 + band * sides;
                    if (band == 0) { t.Add(0); t.Add(outer + next); t.Add(outer + i); continue; }
                    int inner = outer - sides;
                    t.Add(inner + i); t.Add(outer + next); t.Add(outer + i);
                    t.Add(inner + i); t.Add(inner + next); t.Add(outer + next);
                }
                mesh.SetTriangles(t, band);
            }
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        void DisposePool()
        {
            if (poolMesh != null) Destroy(poolMesh);
            poolMesh = null;
        }

        // ------------------------------------------------------------------ the blush

        /// <summary>Two rosy ovals on the cheeks that ride on her head from <c>firing</c> for <paramref name="life"/>.</summary>
        void Blush(float life)
        {
            for (int s = -1; s <= 1; s += 2)
            {
                // on the goblet's surface at height 1.112 (radius about 0.163 there), from the standing pose
                const float x = 0.118f, z = 1.094f, radius = 0.168f;
                float y = -Mathf.Sqrt(radius * radius - x * x);
                Pose(1);
                Vector3 local = head.InverseTransformPoint(At(x * s, y, z));
                Vector3 normal = head.InverseTransformDirection(Direction(new Vector3(x * s, y, 0f)));
                clip.SampleAnimation(model, QueenEmoteCatalog.ClipTime(Info, time));
                PoseFace(FaceAt(time));
                var b = fx.Spawn(PawnEmoteFx.Shape.Disc, firing, head.TransformPoint(local), new Color(1f, 0.42f, 0.5f, 0.75f), life, 0.1f * W, false);
                b.popIn = 0.1f;
                b.fadeFrom = 0.85f;
                b.update = (bit, age) =>
                {
                    bit.t.position = head.TransformPoint(local);
                    bit.t.rotation = Quaternion.FromToRotation(Vector3.up, head.TransformDirection(normal));
                    bit.t.localScale = new Vector3(1f, 1f, 0.62f) * (0.1f * W * Mathf.Clamp01(age / 0.1f));
                    bit.t.gameObject.SetActive(model.activeSelf && (data.ShownAt("Queen", Mathf.RoundToInt(QueenEmoteCatalog.ClipTime(Info, time) * 30f + 1f))));
                };
            }
        }

        // ------------------------------------------------------------------ the roses of the waltz's fourth round

        /// <summary>The invisible guests throw roses, and the petals pour down much thicker.</summary>
        void RoseShower()
        {
            Vector3 side = Side, front = Fwd;
            for (int i = 0; i < 18; i++)
            {
                float s = i % 2 == 0 ? -1f : 1f;
                Vector3 from = Ground + (side * (s * fx.Range(1.3f, 1.7f)) + front * fx.Range(-0.5f, 0.6f) + Vector3.up * 0.5f) * W;
                Vector3 to = Ground + (side * (s * fx.Range(0.3f, 0.9f)) + front * fx.Range(-0.4f, 0.5f) + Vector3.up * 0.06f) * W;
                ThrownRose(from, to, fx.Range(0.65f, 0.95f) * W, fx.Range(0.55f, 0.85f), fx.Range(0f, 0.2f));
            }
            for (int i = 0; i < 200; i++)
            {
                float a = fx.Range(0f, Mathf.PI * 2f), r = fx.Range(0.5f, 1.35f);
                Vector3 start = Ground + new Vector3(Mathf.Cos(a) * r, fx.Range(1.2f, 2.5f), Mathf.Sin(a) * r) * W;
                Color c = i % 3 == 0 ? RoseRed : i % 3 == 1 ? RoseDeep : RosePink;
                var b = fx.Spawn(PawnEmoteFx.Shape.Heart, firing, start, c, fx.Range(1.1f, 1.9f), fx.Range(0.07f, 0.11f) * W, false);
                b.billboard = false;
                b.fadeFrom = 0.75f;
                float fall = fx.Range(0.7f, 1.6f) * W, phase = fx.Range(0f, 6.3f), size = b.size0;
                float floor = Ground.y + 0.02f * W;
                b.update = (bit, age) =>
                {
                    Vector3 p = start + new Vector3(Mathf.Sin(age * 3f + phase) * 0.09f * W, -fall * age, Mathf.Cos(age * 2.3f + phase) * 0.09f * W);
                    bool landed = p.y <= floor;
                    if (landed) p.y = floor;
                    bit.t.position = p;
                    bit.t.rotation = landed ? Quaternion.Euler(90f, phase * 57f, 0f) : Quaternion.Euler(age * 190f + phase * 57f, age * 140f, phase * 30f);
                    bit.t.localScale = Vector3.one * size;
                };
            }
        }

        /// <summary>A rose in the air: a deep bud, petals round it and a stem, tumbling along a high arc.</summary>
        void ThrownRose(Vector3 from, Vector3 to, float arc, float flight, float wait)
        {
            float size = 0.14f * W;
            float roll = fx.Range(0f, 360f), spin = fx.Range(200f, 460f);
            for (int k = 0; k < 7; k++)
            {
                bool stem = k == 6, bud = k == 0;
                var shape = stem ? PawnEmoteFx.Shape.Quad : bud ? PawnEmoteFx.Shape.Ball : PawnEmoteFx.Shape.Heart;
                Color c = stem ? Leaf : bud ? RoseDeep : RoseRed;
                var b = fx.Spawn(shape, firing + wait, from, c, flight + 0.75f, size, false);
                b.billboard = false;
                b.popIn = 0f;
                b.fadeFrom = 0.8f;
                float around = (k - 1) * 72f * Mathf.Deg2Rad;
                Vector3 offset = stem ? new Vector3(0f, -0.95f, 0f) : bud ? Vector3.zero
                    : new Vector3(Mathf.Cos(around) * 0.42f, Mathf.Sin(around) * 0.42f, 0.02f);
                b.update = (bit, age) =>
                {
                    float u = Mathf.Clamp01(age / flight);
                    Vector3 p = Vector3.Lerp(from, to, u) + Vector3.up * (arc * Mathf.Sin(Mathf.PI * u));
                    Quaternion look = eye != null ? eye.transform.rotation : Quaternion.identity;
                    Quaternion q = look * Quaternion.Euler(0f, 0f, roll + spin * flight * u);
                    bit.t.position = p + q * offset * size;
                    bit.t.rotation = q;
                    bit.t.localScale = stem ? new Vector3(0.13f, 1.3f, 1f) * size : Vector3.one * (size * (bud ? 0.6f : 0.72f));
                };
            }
        }

        // ------------------------------------------------------------------ the sounds, per emote

        void SpinCues()
        {
            Play(0.46f, "bell_ding", 0.8f);
            Play(0.80f, "silk", 0.7f);
            Play(2.05f, "silk", 0.5f, 0.85f);
            // the eight directions climb a scale
            float[] at = { 0.80f, 1.27f, 1.55f, 1.83f, 2.11f, 2.39f, 2.68f, 2.96f };
            int[] semitone = { 0, 2, 4, 5, 7, 9, 11, 12 };
            for (int i = 0; i < at.Length; i++) Play(at[i], "bell_note", 0.6f, Mathf.Pow(2f, semitone[i] / 12f));
            Play(3.66f, "heel", 0.7f);
            Play(4.65f, "harp", 0.85f);
            At(4.65f, () => Twinkles(At(0f, -0.35f, 0.18f), 8, Gold, 0.09f, 0.35f, 0.7f));
        }

        void TauntCues()
        {
            Play(0.36f, "snap", 0.9f);
            Play(0.36f, "spot", 0.75f);
            Play(0.40f, "carpet_out", 0.85f);
            Play(1.14f, "fan_open", 0.85f);
            Play(1.58f, "silk", 0.65f);
            Play(2.32f, "fan_close", 0.85f);
            Play(2.66f, "fan_close", 0.35f, 1.35f);
            Play(2.88f, "fan_close", 0.4f, 1.35f);
            Play(2.88f, "pong", 0.8f);
            Play(3.02f, "bell_triple", 0.7f);
            Play(3.45f, "tick", 0.6f);
            Play(3.63f, "tick", 0.65f, 1.1f);
            Play(3.81f, "silk", 0.6f, 1.15f);
            Play(4.08f, "trip", 0.9f);
            At(4.08f, () => Blush(1.15f));
            Play(4.46f, "fan_open", 0.8f);
            Play(4.52f, "fan_flutter", 0.6f);
            Play(5.22f, "carpet_in", 0.7f);
            Play(5.40f, "fan_close", 0.5f);
            Play(5.76f, "spot", 0.5f, 0.85f);
        }

        void WaltzCues()
        {
            float snap = 16f / 30f;
            Play(snap, "snap", 0.85f);
            Play(snap, "spot", 0.55f, 1.2f);
            Play(snap + 0.04f, "harp", 0.5f);
            // two rounds are listed: the first plays once, the second repeats for as long as the dance goes on
            for (int k = 0; k < 2; k++)
            {
                float u = Info.open + k * Info.length;
                for (int bar = 0; bar < 2; bar++)
                {
                    float b = u + bar * 1.2f;
                    Play(b, "heel", 0.55f);
                    Play(b + 0.4f, "silk", 0.32f);
                    Play(b + 0.8f, "silk", 0.32f, 1.1f);
                }
                Play(u + 2.4f, "silk_swirl", 0.65f);
                Play(u + 2.5f, "harp_up", 0.6f);
                Play(u + 3.6f, "heel", 0.85f);
                Play(u + 3.66f, "bell_triple", 0.65f);
                float shower = u + 3.75f;
                At(shower, () => { if (round % 4 == 3) RoseShower(); });
                // the extra sound of the roses: only in the fourth, eighth... round, not quietened away
                sounds.Add("queen_whoosh");
                At(shower, () => { if (round % 4 == 3) Sound?.Invoke("queen_whoosh", 0.5f, 0.9f, HeadCentre); });
            }
        }

        void FlusterCues()
        {
            Play(0.12f, "glass_crack", 0.85f);
            Play(0.16f, "boing", 0.7f);
            At(0.14f, () => Blush(1.80f));
            Play(0.56f, "fan_open", 0.9f);
            Play(0.70f, "fan_tremble", 0.55f);
            Play(1.50f, "snap", 0.9f);
            Play(1.62f, "screen_open", 0.9f);
            Play(1.98f, "puff", 0.85f);
            Play(2.20f, "silk", 0.6f, 1.2f);
            Play(2.50f, "brush", 0.7f);
            Play(2.68f, "puff", 0.8f, 1.1f);
            Play(3.04f, "bell_ding", 0.4f, 1.25f);
            Play(3.27f, "spray", 0.6f);
            Play(3.30f, "puff", 0.85f, 0.85f);
            Play(3.66f, "screen_shut", 0.9f);
            Play(3.84f, "spot", 0.8f);
            Play(3.88f, "harp", 0.8f);
            Play(5.02f, "whoosh", 0.45f, 1.2f);
            Play(5.17f, "puff", 0.85f, 1.2f);
            Play(5.17f, "fan_close", 0.85f);
            Play(5.66f, "spot", 0.4f, 0.85f);
        }

        void FuryCues()
        {
            Play(0.22f, "creak", 0.8f);
            Play(0.68f, "wood_snap", 1f);
            Play(1.14f, "drop", 0.7f);
            Play(0.98f, "hum", 0.6f);
            Play(1.867f - 0.70f, "bell_reverse", 0.7f);        // it swells: its end lands with the sceptre in her hand
            Play(1.867f, "bell_ding", 0.6f, 0.8f);
            Play(2.27f, "whoosh", 0.85f, 0.9f);
            Play(2.533f, "boom", 1f);
            Play(2.56f, "ground_crack", 0.85f);
            At(2.533f, () => Twinkles(At(-0.3f, -0.35f, 0.1f), 10, Ice, 0.12f, 0.2f));
            Play(2.78f, "vines", 0.85f);
            Play(2.92f, "wind", 0.6f);
            Play(4.80f, "blow", 0.75f);
            Play(5.16f, "whoosh", 0.65f, 1.1f);
            Play(5.48f, "far_shatter", 0.75f);
            Play(5.70f, "heel", 0.65f);
        }

        // ------------------------------------------------------------------ the eyes over time

        /// <summary>Key poses (seconds, face); each blends in over 0.09 s from its time.</summary>
        static FacePose Keys(float t, params (float at, FacePose pose)[] keys)
        {
            FacePose p = keys[0].pose;
            foreach (var k in keys)
            {
                float w = Mathf.Clamp01((t - k.at) / 0.09f);
                if (w <= 0f) break;
                p = FacePose.Lerp(p, k.pose, w);
            }
            return p;
        }

        static FacePose E(float open = 1f, float size = 1f, float slant = 0f, float lookX = 0f, float lookY = 0f,
                          float openR = -1f, float cross = 0f, float star = 1f) =>
            new FacePose
            {
                openL = open, openR = openR < 0f ? open : openR, size = size, slant = slant,
                look = new Vector2(lookX, lookY), cross = cross, star = star,
            };

        FacePose FaceAt(float t)
        {
            switch (Id)
            {
                case QueenEmoteId.Spin:     // composed: eyes lowered as she turns, opens on the front, a wink in the bow
                    return Keys(t,
                        (0f, E()), (0.46f, E(0.6f, 1f, 6f, 0f, -0.006f)), (0.85f, E(0.12f, 1f, -6f)),
                        (3.55f, E(1f, 1.12f, 0f, 0f, 0f, star: 1.25f)), (4.25f, E(0.45f, 1f, -6f, 0f, -0.01f)),
                        (4.65f, E(1f, 1.12f, -6f, openR: 0.08f, star: 1.5f)), (5.15f, E(0.7f, 1f, 4f)), (5.65f, E()));

                case QueenEmoteId.Taunt:    // looks down her nose, winks over the fan, a jolt at her own carpet
                    return Keys(t,
                        (0f, E(0.8f, 1f, 6f)), (0.30f, E(1f, 1.08f, 0f, -0.016f, 0.01f)), (0.95f, E(0.65f, 1f, 8f)),
                        (1.28f, E(0.55f, 1.03f, 10f, 0f, 0.018f)),
                        (1.62f, E(0.75f, 1.08f, 6f, 0f, 0.014f, openR: 0.08f, star: 1.6f)), (1.95f, E(0.55f, 1.03f, 10f, 0f, -0.004f)),
                        (2.12f, E(0.5f, 1.03f, 12f, 0f, -0.022f)), (2.36f, E(0.7f, 1f, 14f, 0f, -0.018f)), (2.95f, E(0.45f, 1f, 10f)),
                        (3.36f, E(0.75f, 1f, 6f, -0.018f, -0.006f)), (3.72f, E(0.1f, 1f, 12f)),
                        (4.08f, E(1f, 1.38f, -8f, 0f, -0.012f, star: 0.6f)), (4.30f, E(1f, 1.28f, -10f, 0.016f, 0f)),
                        (4.50f, E(0.12f, 1f, -4f)), (4.88f, E(0.5f, 1f, 8f, -0.02f, 0.006f)), (5.45f, E(0.75f, 1f, 6f)), (5.85f, E()));

                case QueenEmoteId.Waltz:    // eyes closed in the dance, open for the spin, a wink with the offered hand
                {
                    var soft = E(0.14f, 1.05f, -9f);
                    if (t < Info.open) return Keys(t, (0f, E()), (0.45f, E(0.7f, 1.05f, -4f, 0f, 0.008f)), (16f / 30f, E(1f, 1.15f, star: 1.4f)), (0.95f, soft));
                    float u = (t - Info.open) % Info.length;
                    bool roses = ((int)((t - Info.open) / Info.length)) % 4 == 3;
                    var p = Keys(u,
                        (0f, soft), (1.15f, E(0.55f, 1.05f, -6f, -0.012f, 0f)), (1.6f, soft), (2.4f, E(1f, 1.14f, -4f, star: 1.3f)),
                        (3.55f, E(0.6f, 1.05f, -8f, 0f, -0.012f)), (3.98f, E(1f, 1.1f, -8f, -0.008f, 0.004f, openR: 0.09f, star: 1.5f)),
                        (4.45f, soft));
                    // the rose shower: both eyes open wide to watch it fall
                    if (roses && u > 3.75f) p = E(1f, 1.3f, -8f, 0f, 0.018f, star: 1.6f);
                    return p;
                }

                case QueenEmoteId.Fluster:  // wide, darting left and right, composed again, then sneaks a look up
                    return Keys(t,
                        (0f, E()), (0.12f, E(1f, 1.45f, -10f, star: 0.55f)), (0.66f, E(1f, 1.25f, -8f)),
                        (0.92f, E(1f, 1.2f, -6f, -0.026f, 0f)), (1.20f, E(1f, 1.2f, -6f, 0.026f, 0f)), (1.42f, E(1f, 1.1f)),
                        (1.52f, E(0.1f, 1f, 10f)), (3.66f, E(0.6f, 1f, 6f)), (3.92f, E(0.12f, 1f, -10f)),
                        (4.56f, E(1f, 1.3f, -6f, 0f, 0.03f)), (5.02f, E(1f, 1.2f, 0f, 0.014f, 0.026f)),
                        (5.18f, E(0.1f, 1f, 8f)), (5.44f, E(0.35f, 1f, 6f, -0.02f, -0.004f)), (5.80f, E()));

                case QueenEmoteId.Fury:     // cold slits, wide at the slam, cross-eyed at the petal, then looks elsewhere
                    return Keys(t,
                        (0f, E(0.6f, 1f, 16f)), (0.22f, E(0.42f, 1.02f, 22f)), (0.68f, E(0.85f, 1.12f, 24f, 0f, -0.022f)),
                        (0.98f, E(0.5f, 1.02f, 20f, 0.014f, 0.02f)), (1.88f, E(0.45f, 1.05f, 22f, star: 1.4f)),
                        (2.34f, E(1f, 1.2f, 26f, -0.012f, -0.012f, star: 0.6f)), (2.76f, E(0.42f, 1.02f, 22f)),
                        (3.25f, E(0.45f, 1.02f, 22f, -0.022f, 0f)), (3.60f, E(0.45f, 1.02f, 20f, 0.022f, 0f)),
                        (4.14f, E(1f, 1.22f, -6f, cross: 1f, star: 0.6f)), (4.62f, E(0.75f, 1.15f, 0f, cross: 1f, star: 0.6f)), (4.80f, E(0.1f, 1f, 8f)),
                        (5.02f, E(0.6f, 1f, 18f)), (5.48f, E(1f, 1.45f, -10f, star: 0.5f)), (5.70f, E(0.55f, 1f, 4f, 0.026f, 0.012f)),
                        (5.90f, E(0.8f, 1f, 6f)));
            }
            return E();
        }
    }
}
