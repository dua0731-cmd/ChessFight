using System;
using System.Collections.Generic;
using ChessFight.Game;
using ChessFight.Network;
using UnityEngine;
using UnityEngine.Rendering;
using Kit = ChessFight.RagdollLab.SkillInkKit;
using M = ChessFight.RagdollLab.QueenBladeFx;
using T = ChessFight.RagdollLab.QueenBladeTuning;
using Random = UnityEngine.Random;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// R1252: other clothes for the queen's first blow, to choose from (dy 12-30 21:51: "이펙트가 너무 살벌하지 않은가 싶기도 한데 … 다른 안들도 보여줬으면
    /// 좋겠어", 21:52 "그럼 아까 1번이랑 2번 그리고 지금 1번이랑 5번으로 해서 시안 뽑아줘 볼래?"). She moves alike in all of them; it stays day.
    ///   B  the red carpet: it unrolls before her; she taps its end, and it is shaken out like a rug
    ///   C  the gold arrow a chess program draws for a move; she taps, and the line is plucked like a string
    ///   D  rose petals: they whirl round her, sweep the file with her, bury whoever stands in it - and are blown off
    /// (A, the first one with less force, is in PawnRushSkillFx.QueenBladeShow.cs beside the first one.)
    /// </summary>
    public partial class PawnRushSkillFx
    {
        abstract class QbDress
        {
            protected readonly PawnRushSkillFx o;
            protected readonly QbLook a;
            protected readonly QbBoard b;
            protected readonly Color gold, light;

            protected QbDress(PawnRushSkillFx o, QbLook a)
            {
                this.o = o;
                this.a = a;
                b = a.stage.board;
                gold = o.QueenGoldOf(a.by);
                light = o.QueenLightOf(a.by);
            }

            public virtual void Wind(float t, float all, float d) { }
            public virtual void Go() { }
            public virtual void GoStep(float t, float all, float d) { }
            public virtual void Cut(SkillFxEvent e) => o.RealFlash(e.at, 0.5f);
            public virtual void Stop() { }
            public virtual void StopStep(float t, float all, float d) { }
            public virtual void Burst() { }
            public virtual void BurstStep(float t, float d) { }
            public virtual void Hit(SkillFxEvent e) { }
            /// <summary>Knocked over in the wind-up.</summary>
            public virtual void Lose() { }
            public virtual void LoseStep(float t, float d) { }
            /// <summary>All of it goes, <paramref name="left"/> of it still there.</summary>
            public virtual void Fade(float left, float d) { }
            public virtual void Destroy() { }

            /// <summary>The floor <paramref name="l"/> metres down the file, <paramref name="c"/> metres to its right.</summary>
            protected Vector3 On(float l, float c = 0f)
            {
                Vector3 p = b.foot + b.dir * l + b.right * c;
                p.y = b.Floor(Mathf.RoundToInt(l / T.Square), Mathf.RoundToInt(c / T.Square)).y;
                return p;
            }
        }

        QbDress QbDressOf(QbLook a)
        {
            EnsureQbLooks();
            switch (a.look)
            {
                case T.LookCarpet: return new QbCarpet(this, a);
                case T.LookArrow: return new QbArrow(this, a);
                case T.LookPetals: return new QbPetals(this, a);
                default: return null;
            }
        }

        Texture2D texQbPetal, texQbCarpet;
        Material matQbPaint, matQbPetal, qbCarpetMat, qbCrownMat;
        Mesh meshQbCrown, meshQbRoll;

        void EnsureQbLooks()
        {
            if (texQbPetal != null) return;
            texQbPetal = Tex(64, 64, TextureWrapMode.Clamp, (u, v) =>
            {
                float x = Mathf.Abs(u - 0.5f) * 2f, wide = 0.96f * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Mathf.PI * Mathf.Pow(v, 0.72f))), 0.62f);
                float edge = wide - x;
                if (v > 0.86f) edge = Mathf.Min(edge, x * 0.55f + (0.95f - v) * 1.6f);   // (the little notch at its end)
                byte l = (byte)(255f * Mathf.Clamp01(Mathf.Lerp(0.62f, 1f, v) * (0.90f + 0.10f * Mathf.Cos(x * 9f))));
                return new Color32(l, l, l, (byte)(255f * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(edge / 0.07f))));
            });
            texQbCarpet = Tex(384, 256, TextureWrapMode.Repeat, (u, v) =>
            {
                // Three squares wide, two long: a chessboard in two reds, a small gold crown on the dark ones, a gold border.
                float x = u * 3f, y = v * 2f, fx = x - Mathf.Floor(x), fy = y - Mathf.Floor(y);
                bool dark = (((int)x + (int)y) & 1) != 0;
                Color c = dark ? new Color(0.40f, 0.012f, 0.035f) : new Color(0.66f, 0.030f, 0.060f), au = new Color(0.98f, 0.68f, 0.20f);
                float cx = (fx - 0.5f) * 2.6f, cy = (fy - 0.5f) * 2.6f;
                if (dark)
                {
                    float top = 0.10f + 0.38f * Mathf.Abs(Mathf.Repeat((cx + 0.6f) / 0.6f, 1f) - 0.5f) * 2f;
                    bool crown = Mathf.Abs(cx) < 0.60f && cy > -0.42f && cy < top - 0.02f && Mathf.Abs(cx) < 0.44f + 0.32f * (cy + 0.42f), band = Mathf.Abs(cx) < 0.46f && cy > -0.56f && cy < -0.47f;
                    if (crown || band) c = Color.Lerp(c, au, 0.85f);
                }
                float e = Mathf.Min(u, 1f - u) * 3f;
                if (e < 0.05f || e > 0.10f && e < 0.125f) c = au;
                return (Color32)c;
            });
            matQbPaint = Glow(texQbPlain, opacity: 1f);
            matQbPetal = Glow(texQbPetal, opacity: 1f);
            qbCarpetMat = QbLit(0.18f, 0f, "Queen's carpet");
            qbCarpetMat.mainTexture = texQbCarpet;
            if (qbCarpetMat.HasProperty("_Cull")) qbCarpetMat.SetFloat("_Cull", 0f);
            qbCrownMat = LitMaterials.NewLit(new Color(0.95f, 0.50f, 0.06f), 0.62f, 0.35f);
            qbCrownMat.EnableKeyword("_EMISSION");
            qbCrownMat.SetColor("_EmissionColor", new Color(0.16f, 0.07f, 0.004f));
            qbBlockMat = LitMaterials.NewLit(new Color(0.085f, 0.070f, 0.105f), 0.62f, 0.05f);
            var crownParts = new SkillMeshes.Builder();
            crownParts.Lathe(new[] { new Vector2(0.135f, 0f), new Vector2(0.158f, 0f), new Vector2(0.158f, 0f), new Vector2(0.166f, 0.025f), new Vector2(0.158f, 0.05f), new Vector2(0.158f, 0.05f), new Vector2(0.176f, 0.085f), new Vector2(0.168f, 0.085f), new Vector2(0.135f, 0.02f), new Vector2(0.135f, 0f) }, 32);
            for (int i = 0; i < 8; i++)
            {
                Vector3 way = Quaternion.Euler(0f, i * 45f, 0f) * Vector3.forward;
                crownParts.Tube(new[] { way * 0.166f + Vector3.up * 0.06f, way * 0.178f + Vector3.up * 0.115f, way * 0.198f + Vector3.up * 0.185f }, new[] { 0.046f, 0.030f, 0.010f }, 8, false);
                crownParts.Sphere(way * 0.200f + Vector3.up * 0.198f, 0.024f, 10);
            }
            meshQbCrown = crownParts.Build("Little crown");
            var roll = new SkillMeshes.Builder();
            roll.Lathe(new[] { new Vector2(0f, -0.5f), new Vector2(1f, -0.5f), new Vector2(1f, -0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0f, 0.5f) }, 28);
            meshQbRoll = roll.Build("Carpet roll");
        }

        void DestroyQbLooks()
        {
            foreach (var x in new UnityEngine.Object[] { texQbPetal, texQbCarpet, qbCarpetMat, qbCrownMat, qbBlockMat, meshQbCrown, meshQbRoll })
                if (x != null) Destroy(x);
        }

        // ---------------------------------------------------------------- strength gathered

        /// <summary>Light drawn in to her from all round while she gathers strength, thicker and faster: whoever sees it, from anywhere, knows
        /// that something is coming and that there is still time.</summary>
        sealed class QbGather
        {
            struct Streak { public float yaw, high, born, life, far, wide; }

            readonly List<Streak> all = new List<Streak>();
            readonly QbSheet sheet;
            float due;

            public QbGather(PawnRushSkillFx o) => sheet = new QbSheet(o, o.matQbThread, "Queen's strength", 3);

            /// <summary><paramref name="power"/> 0: no new ones.</summary>
            public void Step(Vector3 to, float power, Color c, float now, float d, Camera cam)
            {
                due += power > 0.01f ? d * Mathf.Lerp(18f, 95f, power) : 0f;
                while (due >= 1f)
                {
                    due -= 1f;
                    all.Add(new Streak { yaw = Random.Range(0f, 360f), high = Random.Range(-0.45f, 1.9f), born = now, life = Random.Range(0.42f, 0.62f) * Mathf.Lerp(1f, 0.6f, power), far = Random.Range(1.9f, 3.4f), wide = Random.Range(0.012f, 0.028f) });
                }
                sheet.Begin();
                for (int i = all.Count - 1; i >= 0; i--)
                {
                    var s = all[i];
                    float u = (now - s.born) / s.life;
                    if (u >= 1f || cam == null) { all.RemoveAt(i); continue; }
                    const int Parts = 5;
                    Vector3 last = At(s, Mathf.Max(0f, u - 0.36f)), edge = Vector3.zero;
                    for (int k = 1; k <= Parts; k++)
                    {
                        float f = k / (float)Parts;
                        Vector3 p = At(s, Mathf.Max(0f, u - 0.36f * (1f - f))), side = Vector3.Cross(p - last, cam.transform.position - p).normalized * (s.wide * f);
                        sheet.Quad(last - edge, last + edge, p + side, p - side, c * (Mathf.Sin(Mathf.PI * Mathf.Min(1f, u * 1.15f)) * 2.2f * f));
                        last = p;
                        edge = side;
                    }
                }
                sheet.End();
                Vector3 At(Streak s, float u)
                {
                    float r = s.far * (1f - u * u) + 0.12f;
                    return to + Quaternion.Euler(0f, s.yaw + 75f * u, 0f) * Vector3.forward * r + Vector3.up * (s.high * (1f - u));
                }
            }

            public void Hide() { all.Clear(); sheet.Hide(); }
            public void Destroy() => sheet.Destroy();
        }

        // ---------------------------------------------------------------- petals and paper in the air

        /// <summary>Many small flat things in the air: blown, turning over, fluttering down, lying where they land. Drawn as one mesh, lit by a
        /// sun of its own. It lives on by itself until the last of them is gone.</summary>
        sealed class QbBits
        {
            struct Bit
            {
                public Vector3 p, v, axis;
                public float turn, spin, size, wide, age, life, drag, fall, floor, phase, tilt;
                public Color c;
                public bool down;
            }

            readonly List<Bit> bits = new List<Bit>(600);
            readonly QbSheet sheet;
            static readonly Vector3 Sun = new Vector3(0.35f, 0.85f, -0.4f).normalized;
            /// <summary>What blows them: where one is and how it flies, to how fast it is changed (m/s2).</summary>
            public Func<Vector3, Vector3, Vector3> wind;
            public bool closing, glint;
            public int Count => bits.Count;

            public QbBits(PawnRushSkillFx o, Material m, string name)
            {
                sheet = new QbSheet(o, m, name, 1);
                o.kit.Run(600f, (fx, d) => { Step(d); return !closing || bits.Count > 0; }).end = sheet.Destroy;
            }

            public void Add(Vector3 p, Vector3 v, Color c, float size, float life, float drag = 1.6f, float fall = 5f, float wide = 1f, float floor = -1e6f, bool down = false, float tilt = 8f) =>
                bits.Add(new Bit
                {
                    p = p, v = v, c = c, size = size, life = life, drag = drag, fall = fall, wide = wide, floor = floor, down = down, tilt = tilt,
                    axis = Random.onUnitSphere, turn = Random.Range(0f, 360f), spin = Random.Range(180f, 620f) * (Random.value < 0.5f ? -1f : 1f), phase = Random.value * 6.28f,
                });

            /// <summary>Those lying there are taken up by the wind again.</summary>
            public void Lift(Func<Vector3, Vector3> v, float share = 1f)
            {
                for (int i = 0; i < bits.Count; i++)
                {
                    var x = bits[i];
                    if (Random.value > share) continue;
                    x.v += v(x.p);
                    x.down = false;
                    x.life = Mathf.Max(x.life, x.age + Random.Range(1.0f, 1.9f));
                    bits[i] = x;
                }
            }

            void Step(float d)
            {
                sheet.Begin();
                for (int i = bits.Count - 1; i >= 0; i--)
                {
                    var x = bits[i];
                    x.age += d;
                    if (x.age >= x.life) { bits[i] = bits[bits.Count - 1]; bits.RemoveAt(bits.Count - 1); continue; }
                    if (!x.down)
                    {
                        if (wind != null) x.v += wind(x.p, x.v) * d;
                        x.v += Vector3.down * (x.fall * d);
                        x.v *= Mathf.Exp(-x.drag * d);
                        x.phase += d * 5f;
                        x.p += (x.v + new Vector3(Mathf.Sin(x.phase), 0f, Mathf.Cos(x.phase * 0.8f)) * 0.35f) * d;
                        x.turn += x.spin * d * Mathf.Clamp(x.v.magnitude * 0.22f, 0.25f, 1.6f);
                        if (x.p.y < x.floor + 0.012f && x.v.y < 0f) { x.p.y = x.floor + 0.012f + 0.02f * Random.value; x.down = true; x.tilt = 8f; }
                    }
                    bits[i] = x;
                    Quaternion rot = x.down ? Quaternion.Euler(x.tilt * Mathf.Sin(x.phase * 9f), x.turn, x.tilt * Mathf.Cos(x.phase * 7f)) : Quaternion.AngleAxis(x.turn, x.axis);
                    float size = x.size * 0.5f * Mathf.Clamp01(x.age / 0.08f) * Mathf.Clamp01((x.life - x.age) / 0.3f), n = Mathf.Abs(Vector3.Dot(rot * Vector3.up, Sun));
                    Color c = x.c * (glint ? 0.45f + 0.55f * n + 2.2f * Mathf.Pow(n, 14f) : 0.55f + 0.5f * n);
                    c.a = 1f;
                    Vector3 r = rot * Vector3.right * (size * x.wide), f = rot * Vector3.forward * size;
                    sheet.Quad(x.p - r - f, x.p - r + f, x.p + r + f, x.p + r - f, c);
                }
                sheet.End(1f, 1f);
            }
        }

        /// <summary>A little gold crown thrown up, turning over; it bounces, and is gone.</summary>
        void QbCrownToss(Vector3 at, Vector3 v, float delay, float size, float floor = float.NaN)
        {
            if (float.IsNaN(floor)) floor = at.y;
            var prop = QbPart(meshQbCrown, new Color(0.95f, 0.50f, 0.06f), "Little crown", qbCrownMat, root);
            prop.t.position = at + Vector3.down * 9f;
            Vector3 p = at, axis = Random.onUnitSphere;
            float turn = Random.Range(-1f, 1f) * 500f;
            int hits = 0;
            Quaternion rot = Random.rotation;
            var f = kit.Run(delay + 2.3f, (fx, d) =>
            {
                float t = fx.age - delay;
                if (t <= 0f) return true;
                v += Vector3.down * (11f * d);
                p += v * d;
                rot = Quaternion.AngleAxis(turn * d, axis) * rot;
                if (v.y < 0f && p.y < floor + 0.06f)
                {
                    p.y = floor + 0.06f;
                    v = new Vector3(v.x * 0.6f, -v.y * (hits < 3 ? 0.48f : 0f), v.z * 0.6f);
                    turn *= 0.5f;
                    if (hits++ == 0) QbSoundAt("QbTick", p, 0.35f, Random.Range(1.6f, 2.4f));
                }
                prop.t.SetPositionAndRotation(p, rot);
                prop.t.localScale = Vector3.one * (size * Kit.EaseOutBack(Mathf.Clamp01(t / 0.12f)) * Mathf.Clamp01((2.3f - t) / 0.2f));
                return true;
            });
            f.end = () => { if (prop.t != null) UnityEngine.Object.Destroy(prop.t.gameObject); };
        }

        // ================================================================ B: the red carpet

        sealed class QbCarpet : QbDress
        {
            const int NA = 58, NC = 8;
            const float Behind = 0.42f;
            readonly float len, wide = 3f * T.Square * 0.97f;
            readonly float[,] high = new float[NA + 1, NC + 1], cloth = new float[NA + 1, NC + 1];
            readonly GameObject go;
            readonly Mesh mesh;
            readonly Vector3[] v = new Vector3[(NA + 1) * (NC + 1)];
            readonly Vector2[] uv = new Vector2[(NA + 1) * (NC + 1)];
            readonly Kit.Prop roll;
            readonly QbBits paper;
            /// <summary>How far it is rolled out; how far it has been rolled up again from her end of the way.</summary>
            float rolled, taken, turned, shook = -1f, wake = -1f;
            bool landed;

            public QbCarpet(PawnRushSkillFx o, QbLook a) : base(o, a)
            {
                len = b.far + Behind + 0.75f;
                var raw = new float[NA + 1, NC + 1];
                for (int i = 0; i <= NA; i++)
                    for (int j = 0; j <= NC; j++)
                    {
                        Vector3 p = b.foot + b.dir * (len * i / NA - Behind) + b.right * (wide * ((float)j / NC - 0.5f));
                        raw[i, j] = QbGround(p + Vector3.up * 2.3f, 4.8f, out var at, out _) ? at.y : i > 0 ? raw[i - 1, j] : b.foot.y;
                    }
                // (Over an edge it hangs a little before it, not through it.)
                for (int i = 0; i <= NA; i++)
                    for (int j = 0; j <= NC; j++)
                    {
                        float y = raw[i, j];
                        for (int x = Mathf.Max(0, i - 1); x <= Mathf.Min(NA, i + 1); x++)
                            for (int z = Mathf.Max(0, j - 1); z <= Mathf.Min(NC, j + 1); z++) y = Mathf.Max(y, raw[x, z]);
                        high[i, j] = y;
                    }
                for (int j = 0; j <= NC; j++)
                    for (int i = 1; i <= NA; i++) cloth[i, j] = cloth[i - 1, j] + Mathf.Sqrt(Sq(len / NA) + Sq(high[i, j] - high[i - 1, j]));
                go = new GameObject("Queen's carpet", typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(o.root, false);
                mesh = new Mesh { name = "Queen's carpet", hideFlags = HideFlags.HideAndDontSave };
                mesh.MarkDynamic();
                go.GetComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.GetComponent<MeshRenderer>();
                r.sharedMaterial = o.qbCarpetMat;
                r.shadowCastingMode = ShadowCastingMode.TwoSided;
                var tri = new List<int>();
                for (int i = 0; i < NA; i++)
                    for (int j = 0; j < NC; j++)
                    {
                        int k = i * (NC + 1) + j;
                        tri.AddRange(new[] { k, k + NC + 1, k + 1, k + 1, k + NC + 1, k + NC + 2 });
                    }
                mesh.vertices = v;
                mesh.triangles = tri.ToArray();
                roll = o.QbPart(o.meshQbRoll, new Color(0.52f, 0.02f, 0.05f), "Carpet roll", o.RealPolishMaterial(), o.root);
                paper = new QbBits(o, o.matQbPaint, "Gold paper") { glint = true };
                Lay(0f);
                o.QbSound("QbFanfare", a.by, 1f);
            }

            static readonly Color[] Papers = { new Color(1f, 0.60f, 0.08f), new Color(1f, 0.70f, 0.18f), new Color(0.95f, 0.50f, 0.05f), new Color(0.98f, 0.95f, 0.86f), new Color(0.80f, 0.05f, 0.09f) };

            void Paper(Vector3 p, Vector3 way, float life, float floor) =>
                paper.Add(p, way, Papers[Random.Range(0, Papers.Length)], Random.Range(0.07f, 0.13f), life, 1.9f, 4.6f, Random.Range(0.45f, 0.8f), floor);

            public override void Wind(float t, float all, float d)
            {
                float was = rolled;
                rolled = len * QbSmooth(t, 0.22f, all * 0.66f);
                if (o.Clock >= 0f && a.stage.Beat(10, t > 0.22f)) o.QbSound("QbCarpetOut", a.by, 1f);
                turned += (rolled - was) / 0.14f * Mathf.Rad2Deg;
                if (!landed && rolled >= len * 0.995f)
                {
                    landed = true;
                    Vector3 end = On(b.far + 0.3f);
                    o.RealDustRing(end, 4, 0.9f, 0.3f);
                    o.QbSoundAt("QbTok", end, 0.8f, 0.6f);
                }
                Lay(0f);
                a.stage.glow = 0.4f + 1.4f * QbAt(t, all * 0.35f, all);
            }

            public override void Go()
            {
                o.QbSound("QbFlash", a.by, 0.8f, 1.1f);
                o.RealFlash(ChestOf(a.by), 1.4f);
                o.RealDustRing(a.point, 4, 1.2f, 0.3f);
                o.Shake(0.22f, 0.16f);
                wake = o.Clock;
                for (int i = 0; i < 90; i++)
                {
                    float l = Random.Range(0f, b.far);
                    Vector3 f = On(l, 0f);
                    Paper(f + Vector3.up * Random.Range(0.2f, 1.3f) + b.right * Random.Range(-0.4f, 0.4f), b.dir * Random.Range(2f, 7f) + b.right * Random.Range(-2.6f, 2.6f) + Vector3.up * Random.Range(0.5f, 3.4f), Random.Range(1.2f, 2f), f.y);
                }
            }

            public override void GoStep(float t, float all, float d) => Lay(0f);
            public override void StopStep(float t, float all, float d) => Lay(0f);

            public override void Stop()
            {
                o.QbCutSound(0.12f);
                o.Shake(0.12f, 0.12f);
            }

            public override void Burst()
            {
                shook = o.Clock;
                o.QbSoundAt("QbCarpetShake", b.foot + b.dir * (b.far * 0.5f), 1f);
                o.QbSoundAt("QbPopper", b.foot + b.dir * (b.far * 0.5f), 1f, 1f, 0.05f);
                o.HitStop(4f * Frame);
                o.Shake(0.5f, 0.55f);
                for (int r = 0; r <= T.RanksAhead; r++)
                {
                    // (From her end of it to the far one, as the wave runs.)
                    float wait = T.OpenRun[T.LookCarpet] * (1f - r / (float)T.RanksAhead);
                    Vector3 f = On(r * T.Square);
                    int n = r;
                    o.kit.Run(Mathf.Max(0.01f, wait), (fx, d) => true).end = () =>
                    {
                        if (o.kit == null) return;
                        for (int i = 0; i < 46; i++)
                        {
                            float side = Random.Range(-1.2f, 1.2f);
                            Paper(f + b.right * side + Vector3.up * 0.5f, Vector3.up * Random.Range(3.5f, 11.5f) + b.right * (side * 1.8f + Random.Range(-1.6f, 1.6f)) - b.dir * Random.Range(-1.5f, 2.5f), Random.Range(1.6f, 3.0f), f.y);
                        }
                        o.RealPuff(f + b.right * 1.2f, QbDust, 1, 0.7f, 0.5f, 0.6f, 0.7f, b.right * 1.4f, 1f, 0.28f);
                        o.RealPuff(f - b.right * 1.2f, QbDust, 1, 0.7f, 0.5f, 0.6f, 0.7f, -b.right * 1.4f, 1f, 0.28f);
                        if (n % 2 == 0) o.RealFlash(f + Vector3.up * 0.9f, 0.9f);
                        o.QbCrownToss(f + b.right * Random.Range(-0.8f, 0.8f) + Vector3.up * 0.3f, Vector3.up * Random.Range(6.5f, 9f) + b.right * Random.Range(-1.8f, 1.8f) + b.dir * Random.Range(-0.6f, 1.2f), 0f, Random.Range(1.1f, 1.6f));
                    };
                }
            }

            public override void BurstStep(float t, float d)
            {
                float was = taken;
                taken = len * Kit.EaseIn(QbAt(t, 0.80f, 1.25f));
                turned += (taken - was) / 0.14f * Mathf.Rad2Deg;
                Lay(1f);
            }

            public override void Hit(SkillFxEvent e) => o.RealFlash(e.at, 0.7f);

            public override void Lose() => o.QbSound("QbCarpetShake", a.by, 0.6f, 1.3f);

            public override void LoseStep(float t, float d)
            {
                // Back it goes, faster than it came.
                float was = rolled;
                rolled = Mathf.MoveTowards(rolled, 0f, len * d / 0.45f);
                turned += (rolled - was) / 0.14f * Mathf.Rad2Deg;
                Lay(0f);
            }

            public override void Fade(float left, float d)
            {
                paper.closing = true;
                if (left < 0.5f) go.SetActive(false);
                roll.Show(false);
            }

            /// <summary>The carpet as it lies now: rolled out so far, taken up so far, the wave in it.</summary>
            void Lay(float x)
            {
                float now = o.Clock, wave = shook >= 0f ? now - shook : -1f, run = T.OpenRun[T.LookCarpet], after = wake >= 0f ? now - wake : -1f;
                for (int i = 0; i <= NA; i++)
                {
                    float at = len * i / NA, l = Mathf.Clamp(at, taken, Mathf.Max(taken, rolled)), g = l / len * NA;
                    int i0 = Mathf.Min((int)g, NA - 1);
                    float lift = 0f;
                    if (wave >= 0f)
                    {
                        // Shaken out from her end: one great fold runs down it, smaller ones after it.
                        float c = len - 0.55f - wave / run * (b.far - 0.2f), off = l - c;
                        lift += 1.15f * Mathf.Exp(-off * off / 0.40f);
                        if (off > 0f) lift += 0.22f * Mathf.Exp(-off * 0.55f) * Mathf.Exp(-wave * 2.2f) * (1f - Mathf.Cos(off * 6f));
                        lift *= Mathf.Clamp01((len - l) / 0.6f);
                    }
                    else if (after >= 0f)
                    {
                        // What she left behind in it as she went.
                        lift += 0.10f * Mathf.Exp(-after * 3.2f) * (0.5f + 0.5f * Mathf.Sin(l * 7f - after * 22f));
                    }
                    for (int j = 0; j <= NC; j++)
                    {
                        float c = (float)j / NC;
                        int k = i * (NC + 1) + j;
                        Vector3 p = b.foot + b.dir * (l - Behind) + b.right * (wide * (c - 0.5f));
                        p.y = Mathf.Lerp(high[i0, j], high[i0 + 1, j], g - i0) + 0.022f + lift * (0.82f + 0.18f * Mathf.Cos((c - 0.5f) * 6f + l));
                        v[k] = p;
                        uv[k] = new Vector2(c, (Mathf.Lerp(cloth[i0, j], cloth[i0 + 1, j], g - i0) - Behind) / (2f * T.Square) + 0.25f);
                    }
                }
                mesh.vertices = v;
                mesh.uv = uv;
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                bool opening = rolled > 0.02f && rolled < len * 0.995f, closing = taken > 0.02f && taken < len * 0.98f;
                go.SetActive(rolled - taken > 0.03f);
                roll.Show(opening || closing);
                if (!opening && !closing) return;
                float edge = opening ? rolled : taken, rest = opening ? len - rolled : taken, radius = Mathf.Sqrt(0.0045f + rest * 0.0065f);
                Vector3 mid = b.foot + b.dir * (edge - Behind + (opening ? radius * 0.3f : 0f));
                float gi = Mathf.Clamp(edge / len * NA, 0f, NA - 1);
                mid.y = Mathf.Lerp(high[(int)gi, NC / 2], high[(int)gi + 1, NC / 2], gi - (int)gi) + radius + 0.02f;
                roll.t.SetPositionAndRotation(mid, Quaternion.LookRotation(b.dir) * Quaternion.Euler(turned, 0f, 0f) * Quaternion.Euler(0f, 0f, 90f));
                roll.t.localScale = new Vector3(radius, wide * 1.005f, radius);
            }

            public override void Destroy()
            {
                paper.closing = true;
                if (go != null) UnityEngine.Object.Destroy(go);
                if (mesh != null) UnityEngine.Object.Destroy(mesh);
                if (roll.t != null) UnityEngine.Object.Destroy(roll.t.gameObject);
            }
        }

        // ================================================================ C: the arrow of a move

        sealed class QbArrow : QbDress
        {
            const float Half = 0.19f, HeadHalf = 0.56f, HeadLong = 1.05f, From = 0.10f;
            readonly QbSheet paint, line, squares;
            readonly float tip;
            float drawn, plucked = -1f, still = -1f, gone;

            public QbArrow(PawnRushSkillFx o, QbLook a) : base(o, a)
            {
                squares = new QbSheet(o, o.matQbFill, "Move's squares", -5);
                paint = new QbSheet(o, o.matQbPaint, "Move's arrow", -4);
                line = new QbSheet(o, o.matQbThread, "Move's arrow light", -3);
                tip = b.far + 0.30f;
                o.QbSound("QbBoard", a.by, 0.45f, 1.5f);
            }

            public override void Wind(float t, float all, float d)
            {
                float was = drawn;
                drawn = Mathf.Lerp(0f, tip, QbSmooth(t, all * 0.16f, all * 0.82f));
                if (a.stage.Beat(10, t > all * 0.16f)) o.QbSound("QbDraw", a.by, 1f);
                for (int r = 0; r <= T.RanksAhead; r++)
                    if (was < r * T.Square && drawn >= r * T.Square) o.QbSoundAt("QbTick", On(r * T.Square), 0.4f + 0.04f * r, Mathf.Pow(2f, QbScale[r % QbScale.Length] / 12f));
                if (drawn > 0.1f && drawn < tip - 0.05f && a.stage.Every(t, 0.022f)) o.SparkBurst(On(drawn) + Vector3.up * 0.06f, 3, gold, Vector3.up - b.dir * 0.7f, 55f, 1f, 4f, 0.35f, 0.04f);
                if (a.stage.Beat(11, t > all * 0.84f)) { o.RealFlash(a.Tip, 0.9f); o.QbSound("QbGlint", a.by, 0.8f); }
                a.stage.glow = 0.4f + 1.4f * QbAt(t, all * 0.35f, all);
                Draw(QbSmooth(t, 0f, 0.3f));
            }

            public override void Go()
            {
                o.QbSound("QbFlash", a.by, 0.9f, 1.05f);
                o.RealFlash(ChestOf(a.by), 1.6f);
                o.RealDustRing(a.point, 4, 1.2f, 0.3f);
                o.Shake(0.25f, 0.16f);
                o.QbEchoes(a);
            }

            public override void GoStep(float t, float all, float d) => Draw(1f);

            public override void Stop()
            {
                still = o.Clock;
                o.QbCutSound(0.10f);
                o.QbSoundAt("QbRing", On(b.far), 0.7f, 1f, 0.1f);
                o.SparkBurst(On(b.far) + Vector3.up * 0.05f, 14, gold, b.dir + Vector3.up * 0.25f, 24f, 3f, 9f, 0.4f, 0.045f);
            }

            public override void StopStep(float t, float all, float d) => Draw(1f);

            public override void Burst()
            {
                plucked = o.Clock;
                Vector3 mid = b.foot + b.dir * (b.far * 0.5f);
                o.QbSoundAt("QbTwang", mid, 1f);
                o.HitStop(4f * Frame);
                o.Shake(0.5f, 0.6f);
                for (int r = 0; r < T.RanksAhead; r++)
                {
                    Vector3 f = On(r * T.Square) + Vector3.up * 0.6f;
                    o.SparkBurst(f, 16, r % 2 == 0 ? gold : light, Vector3.up, 60f, 4f, 13f, 0.7f, 0.055f);
                    o.MoteBurst(f, 5, gold, 0.8f, 1.6f, 1.6f, 1.2f, 0.08f);
                }
                o.RealFlash(mid + Vector3.up * 0.7f, 0.8f);
                o.RealLight(mid + Vector3.up * 1.6f, 2.2f, 0.4f, 6f, light);
                // The move, written down as a very good one is.
                var by = a.by;
                o.kit.Run(0.42f, (fx, d) => true).end = () =>
                {
                    if (by == null || o.kit == null) return;
                    o.SayBubble(by, "Qd8!!", 1.5f, 0.34f);
                    o.QbSound("QbTick", by, 0.8f, 1.5f);
                    o.QbSound("QbTick", by, 0.8f, 2f, 0.09f);
                };
            }

            public override void BurstStep(float t, float d)
            {
                gone = QbAt(t, 0.75f, 1.35f);
                if (gone > 0f && gone < 1f && a.stage.Every(t, 0.02f)) o.MoteBurst(On(tip * gone) + Vector3.up * 0.2f, 4, gold, 0.4f, 1.4f, 0.6f, 0.9f, 0.07f);
                Draw(1f);
            }

            public override void LoseStep(float t, float d)
            {
                drawn = Mathf.MoveTowards(drawn, 0f, tip * d / 0.35f);
                Draw(1f - QbAt(t, 0.2f, 0.45f));
            }

            public override void Fade(float left, float d)
            {
                paint.Hide();
                line.Hide();
                squares.Hide();
            }

            static readonly Color Top = new Color(1.35f, 0.74f, 0.06f), Side = new Color(0.62f, 0.26f, 0.01f), Rim = new Color(1.9f, 1.5f, 0.62f), Lit = new Color(1.25f, 0.92f, 0.22f);

            void Draw(float there)
            {
                float now = o.Clock, t = plucked >= 0f ? now - plucked : -1f, tight = still >= 0f ? Smooth01((now - still) / 0.3f) : 0f, start = Mathf.Lerp(From, tip, gone);
                float thick = 0.15f * Smooth01(there);
                squares.Begin();
                Square(0, QbAt(drawn, 0f, 0.3f));
                Square(T.RanksAhead, QbAt(drawn, tip - 0.6f, tip));
                squares.End(there * (1f - gone), 0.85f * there * (1f - gone));
                void Square(int r, float k)
                {
                    if (k <= 0f || !b.Has(r, 0)) return;
                    Vector3 f = b.Floor(r, 0) + Vector3.up * 0.012f, x = b.right * (T.Square * 0.5f * Mathf.Lerp(0.6f, 1f, k)), z = b.dir * (T.Square * 0.5f * Mathf.Lerp(0.6f, 1f, k));
                    squares.Quad(f - x - z, f - x + z, f + x + z, f + x - z, Lit);
                }
                paint.Begin();
                line.Begin();
                float end = Mathf.Min(drawn, tip), neck = Mathf.Max(start, end - HeadLong), flash = t >= 0f ? Mathf.Exp(-t * 4f) : 0f;
                var cam = o.ViewCamera;
                Vector3 eye = cam != null ? cam.transform.position : b.foot + Vector3.up * 5f;
                const int Parts = 36;
                if (tight < 0.98f)
                {
                    // The shaft on the floor: its two sides, its top, a bright edge.
                    float half = Mathf.Lerp(Half, 0.05f, tight);
                    for (int i = 0; i < Parts && neck > start + 0.02f; i++)
                        Slab(Mathf.Lerp(start, neck, i / (float)Parts), Mathf.Lerp(start, neck, (i + 1f) / Parts), half, half, 1f - tight);
                }
                if (tight > 0.02f)
                {
                    // Drawn tight it is a string: a cord of gold off the floor; plucked, it swings and is seen many times over.
                    float swing = t >= 0f ? 1.05f * Mathf.Exp(-t * 2.4f) : 0f;
                    int copies = t >= 0f ? 9 : 1;
                    for (int n = copies - 1; n >= 0; n--)
                    {
                        float phase = t * 44f - n * 0.36f, faint = n == 0 ? 1f : 0.55f * (1f - n / (float)copies) * Mathf.Clamp01(swing * 4f);
                        if (faint < 0.02f) continue;
                        Vector3 p0 = Cord(start, phase, swing);
                        for (int i = 1; i <= Parts; i++)
                        {
                            Vector3 p1 = Cord(Mathf.Lerp(start, tip - 0.2f, i / (float)Parts), phase, swing), side = Vector3.Cross(p1 - p0, eye - p0).normalized;
                            Color body = Color.Lerp(Top, Rim, 0.7f * flash);
                            body.a = faint * tight;
                            paint.Quad(p0 - side * 0.055f, p0 + side * 0.055f, p1 + side * 0.055f, p1 - side * 0.055f, body);
                            line.Quad(p0 - side * 0.20f, p0 + side * 0.20f, p1 + side * 0.20f, p1 - side * 0.20f, Hdr(gold, (0.35f + 1.2f * flash) * faint * tight));
                            p0 = p1;
                        }
                    }
                }
                // Its head.
                const int Slices = 8;
                for (int i = 0; i < Slices && end - neck > 0.05f && gone < 0.98f; i++)
                {
                    float u0 = i / (float)Slices, u1 = (i + 1f) / Slices;
                    Slab(Mathf.Lerp(neck, end, u0), Mathf.Lerp(neck, end, u1), HeadHalf * (1f - u0), HeadHalf * (1f - u1), 1f - gone);
                }
                paint.End(there, 0.96f * there);
                line.End(there);

                Vector3 Flat(float l) => On(Mathf.Min(l, b.far)) + b.dir * Mathf.Max(0f, l - b.far) + Vector3.up * 0.02f;
                void Slab(float l0, float l1, float h0, float h1, float k)
                {
                    if (k <= 0.02f) return;
                    Vector3 p0 = Flat(l0), p1 = Flat(l1), up = Vector3.up * thick, x0 = b.right * h0, x1 = b.right * h1, r0 = b.right * Mathf.Min(h0, 0.045f), r1 = b.right * Mathf.Min(h1, 0.045f);
                    p1.y = p0.y = Mathf.Max(p0.y, p1.y);
                    Color side = Side, top = Color.Lerp(Top, Rim, flash), rim = Rim;
                    side.a = top.a = rim.a = k;
                    paint.Quad(p0 - x0, p1 - x1, p1 - x1 + up, p0 - x0 + up, side);
                    paint.Quad(p0 + x0, p1 + x1, p1 + x1 + up, p0 + x0 + up, side);
                    paint.Quad(p0 - x0 + up, p1 - x1 + up, p1 + x1 + up, p0 + x0 + up, top);
                    paint.Quad(p0 - x0 + up, p1 - x1 + up, p1 - x1 + r1 + up, p0 - x0 + r0 + up, rim);
                    paint.Quad(p0 + x0 + up, p1 + x1 + up, p1 + x1 - r1 + up, p0 + x0 - r0 + up, rim);
                }
                Vector3 Cord(float l, float phase, float swing)
                {
                    Vector3 p = On(l);
                    float u = Mathf.Clamp01(l / tip);
                    p.y = Mathf.Lerp(p.y + 0.03f, On(0f).y * (1f - u) + On(tip - 0.4f).y * u + 0.66f, tight * Mathf.Clamp01(Mathf.Min(u, 1f - u) * 9f));
                    if (swing > 0f) p += (Vector3.up * Mathf.Cos(phase) + b.right * (0.5f * Mathf.Sin(phase * 0.83f))) * (swing * Mathf.Sin(Mathf.PI * u) * (1f + 0.35f * Mathf.Sin(Mathf.PI * 3f * u + phase * 0.2f)));
                    return p;
                }
            }

            public override void Destroy()
            {
                paint.Destroy();
                line.Destroy();
                squares.Destroy();
            }
        }

        // ================================================================ D: rose petals

        sealed class QbPetals : QbDress
        {
            readonly QbBits petals;
            readonly List<RagdollPawn> buried = new List<RagdollPawn>();
            float due;

            static readonly Color[] Reds = { new Color(0.72f, 0.03f, 0.09f), new Color(0.90f, 0.10f, 0.19f), new Color(0.98f, 0.30f, 0.40f), new Color(1f, 0.55f, 0.62f), new Color(0.50f, 0.01f, 0.06f) };

            public QbPetals(PawnRushSkillFx o, QbLook a) : base(o, a)
            {
                petals = new QbBits(o, o.matQbPetal, "Rose petals");
                o.QbSound("QbPetals", a.by, 1f);
            }

            void Petal(Vector3 p, Vector3 v, float life, float floor, bool heap = false, float drag = 2.2f, float big = 1f) =>
                petals.Add(p, v, Reds[Random.Range(0, Reds.Length)], Random.Range(0.10f, 0.17f) * big, life, drag, 3.2f, Random.Range(0.72f, 0.95f), floor, heap, heap ? 78f : 8f);

            public override void Wind(float t, float all, float d)
            {
                Vector3 mid = a.point;
                float k = QbAt(t, 0.1f, all);
                // They come from all round, and whirl about her, closer and faster.
                petals.wind = (p, v) =>
                {
                    Vector3 off = Vector3.ProjectOnPlane(p - mid, Vector3.up);
                    float r = Mathf.Max(0.2f, off.magnitude), want = Mathf.Lerp(1.5f, 0.85f, k);
                    Vector3 round = Vector3.Cross(Vector3.up, off / r) * Mathf.Lerp(3.5f, 7.5f, k), inward = -off / r * Mathf.Clamp((r - want) * 3f, -3f, 5f);
                    float high = p.y - mid.y;
                    return (round + inward + Vector3.up * (high < 2.3f ? 1.5f + 1.2f * k : -2f) - v) * 5.5f + Vector3.up * 3.2f;
                };
                due += d * Mathf.Lerp(70f, 190f, k);
                while (due >= 1f)
                {
                    due -= 1f;
                    float yaw = Random.Range(0f, 360f), far = Random.Range(1.8f, 3.6f);
                    Petal(mid + Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * far + Vector3.up * Random.Range(0f, 1.6f), Vector3.zero, Random.Range(1.6f, 2.6f), mid.y);
                }
                a.stage.glow = 0.4f + 1.2f * QbAt(t, all * 0.35f, all);
            }

            public override void Go()
            {
                o.QbSound("QbGust", a.by, 1f, 1.15f);
                o.RealFlash(ChestOf(a.by), 1.2f);
                o.RealDustRing(a.point, 4, 1.2f, 0.3f);
                o.Shake(0.2f, 0.16f);
                // The whole whirl goes with her, down the file.
                petals.wind = (p, v) =>
                {
                    float l = Vector3.Dot(p - b.foot, b.dir), c = Vector3.Dot(p - b.foot, b.right), y = p.y - b.foot.y - 0.8f;
                    Vector3 want = b.dir * Mathf.Lerp(24f, 4f, Mathf.Clamp01((l - b.far + 1f) / 2f)) + (b.right * -y + Vector3.up * c) * 5f - b.right * (c * 3f);
                    return (want - v) * 9f + Vector3.up * 3.2f;
                };
                for (int i = 0; i < 300; i++)
                {
                    float l = Random.Range(-0.4f, b.far * 0.95f), c = Random.Range(-1.15f, 1.15f);
                    Vector3 f = On(l, c);
                    Petal(f + Vector3.up * Random.Range(0.1f, 1.7f), b.dir * Random.Range(8f, 18f), Random.Range(3.2f, 4.8f), f.y);
                }
            }

            public override void Cut(SkillFxEvent e)
            {
                if (e.target != null) buried.Add(e.target);
            }

            public override void Stop()
            {
                o.QbCutSound(0.35f);
                petals.wind = null;
                foreach (var who in buried)
                {
                    if (who == null) continue;
                    // Up to the chin in them.
                    Vector3 hips = who.Hips.position, f = Kit.FloorUnder(hips + Vector3.up * 0.2f, 1.2f);
                    bool stands = hips.y - f.y < 0.75f;
                    if (!stands) f = hips + Vector3.down * 0.45f;
                    for (int i = 0; i < 150; i++)
                    {
                        float h = Mathf.Pow(Random.value, 1.5f), r = Mathf.Lerp(0.66f, 0.24f, h) * Random.Range(0.8f, 1.02f);
                        Vector3 at = f + Vector3.up * (h * 0.74f) + Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward * r;
                        Petal(at, Vector3.zero, 3.4f, f.y, true, 2.2f, 1.45f);
                    }
                }
            }

            public override void Burst()
            {
                Vector3 mid = b.foot + b.dir * (b.far * 0.5f);
                o.QbSoundAt("QbGust", mid, 1f, 0.8f);
                o.QbSoundAt("QbPopper", mid, 0.5f, 0.8f);
                o.HitStop(3f * Frame);
                o.Shake(0.4f, 0.5f);
                petals.wind = (p, v) =>
                {
                    Vector3 off = p - mid;
                    off -= b.dir * Vector3.Dot(off, b.dir);
                    return (Vector3.Cross(b.dir, off) * 1.6f + Vector3.up * 0.6f - v * 0.4f) * Mathf.Exp(-(o.Clock - a.at) * 2.5f);
                };
                petals.Lift(p =>
                {
                    float c = Vector3.Dot(p - b.foot, b.right);
                    return Vector3.up * Random.Range(2.5f, 8.5f) + b.right * (c * 3.6f + Random.Range(-1.6f, 1.6f)) + b.dir * Random.Range(-1.5f, 1.5f);
                }, 0.6f);
                for (int i = 0; i < 90; i++)
                {
                    float l = Random.Range(-0.3f, b.far), c = Random.Range(-1.2f, 1.2f);
                    Vector3 f = On(l, c);
                    Petal(f + Vector3.up * Random.Range(0.05f, 0.5f), Vector3.up * Random.Range(3f, 10f) + b.right * (c * 3f + Random.Range(-1.2f, 1.2f)) + b.dir * Random.Range(-1.2f, 1.2f), Random.Range(1.4f, 2.6f), f.y);
                }
                for (int r = 0; r <= T.RanksAhead; r += 2) o.RealPuff(On(r * T.Square) + Vector3.up * 0.2f, QbDust, 1, 0.9f, 0.5f, 0.5f, 0.7f, Vector3.zero, 1f, 0.22f);
            }

            public override void Lose()
            {
                petals.wind = null;
                petals.Lift(p => Vector3.ProjectOnPlane(p - a.point, Vector3.up) * Random.Range(1f, 3f) + Vector3.up * Random.Range(0f, 2f));
            }

            public override void Fade(float left, float d) => petals.closing = true;
            public override void Destroy() => petals.closing = true;
        }
    }
}
