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
    /// R1252: what the blows of the queen's greatsword do to the board (PawnRushSkillFx.QueenBlade.cs has the sword and her poses).
    /// dy 12-30: "쾅! 쾅! 쾅! 쾅! 쾅!!!!" and "몬스터 헌터 느낌으로 가지 말자": no light behind the blade at all; the BOARD answers instead -
    /// its squares, ivory and dark, are knocked up out of the floor, and those who stood on them with it. The name of each step is called,
    /// in English, over the whole arena (QueenBladeSfx/QbName1..5). A draft: the effects are finished last.
    /// </summary>
    public partial class PawnRushSkillFx
    {
        Texture2D texQbLane, texQbEdge;
        Material matQbLane;

        void EnsureQbShow()
        {
            if (texQbLane != null) return;
            // The tower's lane: soft shadow, its two long sides lined.
            texQbLane = Tex(64, 128, TextureWrapMode.Clamp, (u, v) =>
            {
                float side = Mathf.Min(u, 1f - u), end = Mathf.Min(v, 1f - v) * 4f;
                float line = Mathf.Exp(-Sq((Mathf.Min(side, end) - 0.045f) / 0.018f));
                return White(Mathf.Clamp01(Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(Mathf.Min(side, end) / 0.05f)) * 0.78f + line * 0.3f));
            });
            // The light along the blade's edges: keen at the steel, licking off it.
            texQbEdge = Tex(64, 32, TextureWrapMode.Clamp, (u, v) => White(Mathf.Clamp01(0.75f * Mathf.Exp(-v * 7f) + 0.5f * Mathf.Pow(1f - v, 1.6f) * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(v / 0.08f)))
                                                                              * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(u / 0.12f))));
            matQbLane = Glow(texQbLane, opacity: 1f);
        }

        void DestroyQbShow()
        {
            foreach (var t in new[] { texQbLane, texQbEdge })
                if (t != null) Destroy(t);
        }

        /// <summary>A four-cornered sheet on the floor (Skill Glow), made anew each frame: the tower's lane.</summary>
        sealed class QbLight
        {
            readonly GameObject go;
            readonly Mesh mesh;
            readonly MeshRenderer r;
            readonly MaterialPropertyBlock b = new MaterialPropertyBlock();
            readonly List<Vector3> v = new List<Vector3>();
            readonly List<Vector2> uv = new List<Vector2>();
            readonly List<Color> tint = new List<Color>();
            readonly List<int> tri = new List<int>();

            public QbLight(PawnRushSkillFx o, Material m, string name, int order = 0)
            {
                go = new GameObject(name);
                go.transform.SetParent(o.root, false);
                mesh = new Mesh { name = name, hideFlags = HideFlags.HideAndDontSave };
                mesh.MarkDynamic();
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = m;
                r.sortingOrder = order;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                r.enabled = false;
            }

            public void Hide() => r.enabled = false;

            /// <summary>A four-cornered sheet (left and right at its near end, then at its far one).</summary>
            public void Sheet(Vector3 a, Vector3 b2, Vector3 c, Vector3 d)
            {
                v.Clear();
                uv.Clear();
                tint.Clear();
                tri.Clear();
                // (u across, v along: the lane's picture)
                v.Add(a); v.Add(b2); v.Add(c); v.Add(d);
                uv.Add(new Vector2(0f, 0f)); uv.Add(new Vector2(1f, 0f)); uv.Add(new Vector2(0f, 1f)); uv.Add(new Vector2(1f, 1f));
                for (int i = 0; i < 4; i++) tint.Add(Color.white);
                tri.AddRange(new[] { 0, 2, 1, 1, 2, 3 });
                mesh.Clear();
                mesh.SetVertices(v);
                mesh.SetUVs(0, uv);
                mesh.SetColors(tint);
                mesh.SetTriangles(tri, 0);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
            }

            public void Paint(Color c, float bright, float cover, float dissolve = 0f)
            {
                bool on = bright > 0.004f || cover > 0.004f;
                r.enabled = on && v.Count >= 4;
                if (!r.enabled) return;
                b.SetColor("_Color", Hdr(c, bright));
                b.SetFloat("_Opacity", Mathf.Clamp01(cover));
                b.SetFloat("_Dissolve", Mathf.Clamp01(dissolve));
                r.SetPropertyBlock(b);
            }

            public void Destroy()
            {
                if (go != null) UnityEngine.Object.Destroy(go);
                if (mesh != null) UnityEngine.Object.Destroy(mesh);
            }
        }

        // ---------------------------------------------------------------- what one queen's combo keeps going

        /// <summary>The parts that last: the light at the sword, the tower's lane, and which beats of the moment under way have been.</summary>
        sealed class QbStage
        {
            readonly PawnRushSkillFx o;
            readonly QbLook a;
            public float began, seen, glow;
            int told;
            float next, nextB, nextC;
            /// <summary>How many cries there have been.</summary>
            public int cries;
            /// <summary>Whom the tower has come down on (the same step as its fall).</summary>
            public readonly List<RagdollPawn> under = new List<RagdollPawn>();
            public readonly QbLight lane, laneLine;
            public readonly Light lamp;
            Vector3 foot, fall;
            bool footed;
            float left = 1f;

            public QbStage(PawnRushSkillFx o, QbLook a)
            {
                this.o = o;
                this.a = a;
                o.EnsureQbShow();
                began = seen = o.Clock;
                lane = new QbLight(o, o.matQbLane, "Greatsword lane", -3);
                laneLine = new QbLight(o, o.matQbLane, "Greatsword lane line", -2);
                var go = new GameObject("Greatsword light");
                go.transform.SetParent(o.root, false);
                lamp = go.AddComponent<Light>();
                lamp.type = LightType.Point;
                lamp.shadows = LightShadows.None;
                lamp.intensity = 0f;
                lamp.range = 5f;
            }

            /// <summary>A new moment: its beats are all to come.</summary>
            public void Turn()
            {
                told = 0;
                next = nextB = nextC = 0f;
                began = Mathf.Min(began, o.Clock);
                if (a.what != M.MateRaise && a.what != M.MateFall) footed = false;
            }

            public bool Beat(int n, bool now)
            {
                if (!now || (told & (1 << n)) != 0) return false;
                told |= 1 << n;
                return true;
            }

            /// <summary>Every <paramref name="gap"/> seconds of <paramref name="t"/>.</summary>
            public bool Every(float t, float gap) => Due(ref next, t, gap);
            public bool EveryB(float t, float gap) => Due(ref nextB, t, gap);
            public bool EveryC(float t, float gap) => Due(ref nextC, t, gap);

            static bool Due(ref float at, float t, float gap)
            {
                if (t < at) return false;
                at = Mathf.Max(at + gap, t);
                return true;
            }

            public Vector3 Foot(Vector3 to) => foot = !footed || (foot - to).sqrMagnitude > 4f ? to : Vector3.Lerp(foot, to, 1f - Mathf.Exp(-18f * o.Dt));

            public Vector3 Fall(Vector3 to)
            {
                to = FlatDirOr(Flat(to));
                fall = !footed ? to : FlatDirOr(Vector3.Slerp(fall, to, 1f - Mathf.Exp(-14f * o.Dt)));
                footed = true;
                return fall;
            }

            public void Lamp(Vector3 at, float intensity, float range)
            {
                lamp.transform.position = at;
                lamp.color = o.QueenLightOf(a.by);
                lamp.range = range;
                lamp.intensity = intensity * GameSettings.FlashScale;
            }

            /// <summary>All that lasts goes out. False: gone.</summary>
            public bool Fade(float d)
            {
                left -= d * 4f;
                lane.Hide();
                laneLine.Hide();
                lamp.intensity *= Mathf.Exp(-9f * d);
                glow = 0f;
                return left > 0f;
            }

            public void Destroy()
            {
                lane.Destroy();
                laneLine.Destroy();
                if (lamp != null) UnityEngine.Object.Destroy(lamp.gameObject);
            }
        }

        // ---------------------------------------------------------------- the board answers

        /// <summary>A square of the board knocked up out of the floor, leaning away by <paramref name="tip"/> degrees towards
        /// <paramref name="way"/>, and sinking back.</summary>
        void QbSquare(Vector3 floor, Vector3 way, bool black, float wide, float high, float delay, float life, float tip = 6f)
        {
            BuildUltParts();
            if (meshCube == null || kit == null || hush) return;
            var prop = QbPart(meshCube, black ? new Color(0.17f, 0.11f, 0.09f) : new Color(0.92f, 0.86f, 0.74f), "Board square", RealPolishMaterial(), root);
            float deep = high + 0.25f, yaw = Random.Range(-5f, 5f);
            Vector3 axis = Vector3.Cross(Vector3.up, FlatDirOr(way));
            prop.t.localScale = new Vector3(wide * 0.96f, deep, wide * 0.96f);
            prop.t.position = floor + Vector3.down * 5f;
            Quaternion square = Quaternion.LookRotation(FlatDirOr(way));
            bool out_ = false;
            var f = kit.Run(delay + life, (fx, d) =>
            {
                float k = (fx.age - delay) / life;
                if (k <= 0f) return true;
                if (!out_)
                {
                    out_ = true;
                    RealPuff(floor + Vector3.up * 0.1f, ToneDust, 2, wide * 0.45f, 0.4f, 0.55f, 0.7f);
                    QbRubble(floor, Vector3.up, 2, 5f, 1.6f, 0.7f);
                }
                // Up in a flash, there for a breath, and slowly down.
                float up = k < 0.12f ? Kit.EaseOut(k / 0.12f) : k < 0.4f ? 1f - 0.06f * Mathf.Abs(Mathf.Sin((k - 0.12f) * 34f)) : 1f - Smooth01((k - 0.4f) / 0.6f);
                prop.t.SetPositionAndRotation(floor + Vector3.up * (high * up - deep * 0.5f - 0.01f), Quaternion.AngleAxis(tip * up, axis) * square * Quaternion.Euler(0f, yaw * up, 0f));
                return true;
            });
            f.end = () => { if (prop.t != null) UnityEngine.Object.Destroy(prop.t.gameObject); };
        }

        /// <summary>쾅: what every blow has, by its weight (0..1).</summary>
        Vector3 QbBang(QbLook a, Vector3 at, float power)
        {
            Color gold = QueenGoldOf(a.by), light = QueenLightOf(a.by);
            at = Kit.FloorUnder(at + Vector3.up * 0.4f, 1.4f);
            QbCrack(at, 1.2f + 1.3f * power, 3.2f, gold, 2.2f);
            QbShock(at, 2.6f + 3f * power, light, 0.5f, 0.7f + 0.6f * power);
            RealThud(at, 1.4f + 1.2f * power, 5, 0.42f, 18);
            QbRubble(at, Vector3.up, 14 + Mathf.RoundToInt(16f * power), 6f + 3f * power, 2.2f, 0.9f);
            RealFlash(at + Vector3.up * 0.4f, 1.1f + 1.1f * power);
            RealLight(at + Vector3.up * 0.8f, 6f + 5f * power, 0.4f, 6f + 3f * power, light);
            HitStop((4f + 4f * power) * Frame);
            Shake(0.26f + 0.34f * power, 0.32f + 0.3f * power);
            QbSoundAt("QbBang", at, 0.85f + 0.25f * power, 1.12f - 0.28f * power);
            return at;
        }

        /// <summary>A word popping up in the world: "체크메이트!"</summary>
        /// <param name="height">at 7 m from the eye; farther off it grows with the distance, nearer it shrinks: the same on every screen</param>
        void QbWord(string word, Vector3 at, float height, Color c, float life, float rise, float over = 1.5f, float roll = 0f)
        {
            if (font == null || kit == null || hush) return;
            var text = new Text3D(root, font, word, c, height);
            var f = kit.Run(life, (fx, d) =>
            {
                var cam = ViewCamera;
                if (cam == null) return true;
                float pop = Mathf.Lerp(over, 1f, Kit.EaseOut(fx.age / 0.13f)) * Mathf.Clamp01(fx.age / 0.03f), out_ = Mathf.Clamp01((fx.age - (life - 0.16f)) / 0.16f);
                Vector3 p = at + Vector3.up * (rise * Kit.EaseOut(fx.age / life));
                float size = Mathf.Clamp(Vector3.Dot(p - cam.transform.position, cam.transform.forward) / 7f, 0.35f, 2.4f);
                text.Place(p - cam.transform.forward * 0.35f, cam, Mathf.Max(0.01f, size * pop * (1f - 0.6f * out_)), 1f - out_);
                text.root.rotation = cam.transform.rotation * Quaternion.Euler(0f, 0f, roll + 3f * Mathf.Sin(fx.age * 38f) * Mathf.Exp(-fx.age * 9f));
                return true;
            });
            f.end = () => text.Destroy();
        }

        /// <summary>A thin ring of light snapping open at <paramref name="at"/>, facing the eye.</summary>
        void QbPing(Vector3 at, Color c, float size, float life = 0.24f, float bright = 2.4f)
        {
            Add(new Shape(root, "Greatsword ping", meshQuad, matRing)
            {
                life = life, at = at, billboard = true, color = c, paint = 0.45f,
                animate = (s, k) =>
                {
                    s.scale = Vector3.one * (size * Mathf.Lerp(0.25f, 1f, Kit.EaseOut(k)));
                    s.bright = bright * (1f - k) * (1f - k);
                },
            });
        }

        /// <summary>The floor broken at <paramref name="at"/>: cracks running out hot, going black, gone.</summary>
        void QbCrack(Vector3 at, float radius, float life, Color hot, float bright = 3.2f)
        {
            if (matCrack == null || hush) return;
            anims.Add(new Crack(root, meshQuad, matCrack)
            {
                at = at, radius = radius, life = life, hot = Hdr(hot, bright), paint = 0.6f,
                animate = (x, k) =>
                {
                    x.reveal = 1.05f * Kit.EaseOut(x.Age / 0.13f);
                    x.cool = Mathf.Clamp01((x.Age - 0.12f) / 0.8f);
                    x.fade = 1f - Mathf.Clamp01((k - 0.72f) / 0.28f);
                },
            });
        }

        /// <summary>A shock over the floor: a ring of bent air with a bright front, dust before it.</summary>
        void QbShock(Vector3 floor, float radius, Color front, float seconds, float strength = 1f)
        {
            if (matShockRing == null || hush) return;
            var ring = new Air(this, true, "Greatsword shock").Under();
            var f = kit.Run(seconds, (fx, d) =>
            {
                float k = Kit.EaseOut(fx.age / (seconds * 0.7f)), gone = Mathf.Clamp01((fx.age / seconds - 0.4f) / 0.6f);
                ring.Ring(floor + Vector3.up * 0.02f, Mathf.Lerp(0.2f, radius, k), Mathf.Lerp(0.2f, 0.34f * radius, k), 0.11f * strength, Kit.A(front * (1.7f * strength * (1f - 0.6f * k)), 1f), 1f - gone, 0.22f);
                return true;
            });
            f.end = ring.Destroy;
        }

        /// <summary>Floor broken up and thrown.</summary>
        void QbRubble(Vector3 floor, Vector3 way, int n, float speed, float big, float spread = 0.6f) =>
            RealChips(floor + Vector3.up * 0.05f, way, FloorColor(floor), n, speed, big, null, spread);

        // ---------------------------------------------------------------- the wind-ups

        /// <summary>A step begins: its name goes over the arena, and the weight comes up.</summary>
        void QbWindShow(QbLook a, int step)
        {
            if (step < 5) QbSay(step);   // (the last one's as the tower begins to lean: QbMateFallShow)
            Vector3 feet = FloorUnder(a.by);
            if (step == 1)
            {
                RealFlash(HeadOf(a.by) + Vector3.up * 0.5f, 1.2f);
                RealDustRing(feet, 3, 1.4f, 0.26f);
                QbSound("QbDraw", a.by, 1f);
            }
            if (step == 5)
            {
                RealFlash(HeadOf(a.by) + Vector3.up * 0.9f, 1.4f);
                QbSound("QbRise", a.by, 1f);
            }
            else QbSound("QbLift", a.by, 0.6f + 0.1f * step, 1.15f - 0.08f * step);
        }

        /// <summary>Each frame of a wind-up: the floor's grit is drawn to her, the sword brightens, the ground begins to tremble.</summary>
        void QbWindStep(QbLook a, float t, int step)
        {
            var s = a.stage;
            float all = Mathf.Max(0.3f, a.size), k = QbAt(t, 0f, all);
            Vector3 feet = FloorUnder(a.by);
            s.glow = 0.2f + (0.7f + 0.3f * step) * k * k;
            if (s.Every(t, 0.05f))
            {
                Vector3 round = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward * Random.Range(0.8f, 1.4f + 0.3f * step);
                GritIn(feet + round + Vector3.up * 0.03f, a.by, FloorColor(feet), 0.35f);
            }
            if (k > 0.45f && s.EveryB(t, 0.12f)) Shake((0.02f + 0.018f * step) * k, 0.14f);
            if (s.Beat(0, t >= all - T.Strike - 0.05f) && step == 2) QbSound("QbSwing", a.by, 1f, 0.9f);
            s.Lamp(ChestOf(a.by) + Vector3.up * 0.6f, (1f + 0.6f * step) * k, 3f + 0.5f * step);
        }

        // ---------------------------------------------------------------- the hits

        /// <summary>One struck: a flash, chips, a streak after it as it flies; and now and then one of them says what it thinks of it.</summary>
        void QbHitShow(QbLook a, SkillFxEvent e, int step, float strength)
        {
            if (e.target == null) return;
            Vector3 at = e.at, way = e.dir.sqrMagnitude > 1e-4f ? e.dir.normalized : Vector3.up;
            Color gold = QueenGoldOf(a.by), light = QueenLightOf(a.by);
            RealFlash(at - way * 0.1f, 0.9f * strength);
            QbPing(at, gold, 1.4f * strength);
            RealChips(at, way + Vector3.up * 0.6f, BodyColor(e.target), 8, 4.5f);
            RealStreak(e.target, gold, light, 0.5f, 0.3f, 0.2f, 0.6f, true);
            HitStop(2f * strength * Frame);
            SkSay("FeelHit", 0.8f * S3Heard(at), 0.9f + 0.04f * (a.stage.cries % 5));
            QbCry(e.target, step, a.stage.cries++, 0.15f);
        }

        // ---------------------------------------------------------------- 1 오픈 파일

        void QbFileGoShow(QbLook a)
        {
            Vector3 feet = FloorUnder(a.by);
            QbShock(feet, 2.2f, QueenLightOf(a.by), 0.35f, 0.8f);
            RealThud(feet, 1.5f, 5, 0.4f, 14);
            Shake(0.2f, 0.3f);
            QbSound("QbLeap", a.by, 0.9f, 0.85f);
        }

        /// <summary>On her way: the file's squares knocked up on both sides behind the blade, dust rolling before it.</summary>
        void QbFileGoStep(QbLook a, float t, Vector3 feet)
        {
            var s = a.stage;
            Vector3 right = Vector3.Cross(Vector3.up, a.dir), blade = feet + a.dir * 0.75f;
            s.glow = 1f;
            s.Lamp(blade + Vector3.up * 0.6f, 3f, 4f);
            if (s.Every(t, 0.11f))
            {
                int n = s.cries++;
                for (int side = -1; side <= 1; side += 2)
                    QbSquare(Kit.FloorUnder(feet + right * side * 1.55f + Vector3.up * 0.4f, 1f), right * side, (n + (side > 0 ? 1 : 0)) % 2 == 0, 0.8f, 0.36f, 0f, 0.5f, 14f);
                RealThud(feet, 1f, 3, 0.35f, 6);
                Shake(0.1f, 0.12f);
            }
            if (s.EveryB(t, 0.04f))
            {
                RealPuff(blade + right * Random.Range(-1.1f, 1.1f), ToneDust, 1, 0.6f, 0.45f, 0.5f, 0.4f, a.dir * 2f, 0.75f, 0.4f);
                SparkBurst(blade + right * Random.Range(-1.1f, 1.1f) + Vector3.up * 0.05f, 2, QueenGoldOf(a.by), a.dir + Vector3.up * 0.5f, 40f, 2f, 6f, 0.35f, 0.05f);
            }
        }

        void QbFileEndShow(QbLook a) => QbBang(a, a.point, 0.4f);

        // ---------------------------------------------------------------- 2 캡처

        /// <summary>깡: the flat of the blade on all of them at once, and off they go.</summary>
        void QbCaptureShow(QbLook a)
        {
            Vector3 at = FloorUnder(a.by) + a.dir * 1.15f + Vector3.up * 0.6f;
            Color gold = QueenGoldOf(a.by), light = QueenLightOf(a.by);
            RealFlash(at, 2f);
            RealLight(at, 11f, 0.35f, 8f, light);
            QbPing(at, light, 3.4f, 0.3f, 3f);
            QbShock(Kit.FloorUnder(at, 1.4f), 3.6f, light, 0.45f);
            RealThud(Kit.FloorUnder(at, 1.4f), 1.8f, 5, 0.42f, 18);
            QbRubble(Kit.FloorUnder(at, 1.4f), a.dir + Vector3.up * 1.6f, 20, 8f, 2.2f, 0.5f);
            SparkBurst(at, 34, gold, a.dir + Vector3.up * 1.4f, 34f, 6f, 16f, 0.6f, 0.06f);
            HitStop(8f * Frame);
            Shake(0.5f, 0.45f);
            QbSoundAt("QbBat", at, 1f);
        }

        // ---------------------------------------------------------------- 3 퍼페추얼 체크

        void QbLeapShow(QbLook a)
        {
            Vector3 feet = Kit.FloorUnder(a.by.Hips.position, 1.5f);
            RealThud(feet, 1.5f, 5, 0.4f, 14);
            Shake(0.16f, 0.2f);
            QbSound("QbLeap", a.by, 1f);
        }

        void QbDrumShow(QbLook a)
        {
            Vector3 feet = FloorUnder(a.by), at = QbBang(a, a.point, 0.75f);
            QbSoundAt("QbDrum", at, 1f, 0.7f);
            // The board like a drum's skin: a ring of squares running out.
            const float Wide = 1.1f;
            Quaternion square = Quaternion.LookRotation(a.dir);
            for (int x = -2; x <= 2; x++)
                for (int z = -2; z <= 2; z++)
                {
                    float r = Mathf.Sqrt(x * x + z * z) * Wide;
                    if ((x + z) % 2 != 0 || r < 1f || r > T.DrumReach) continue;
                    Vector3 off = square * new Vector3(x * Wide, 0f, z * Wide);
                    QbSquare(Kit.FloorUnder(feet + off + Vector3.up * 0.4f, 1f), off, (x & 1) == 0, Wide, 0.24f + 0.03f * r, r / 24f, 0.5f, 6f);
                }
        }

        /// <summary>통: up it goes again, off a square of the board like off a trampoline.</summary>
        void QbBoingShow(QbLook a, SkillFxEvent e)
        {
            if (e.target == null) return;
            int n = Mathf.RoundToInt(e.normal.y);
            Vector3 floor = Kit.FloorUnder(e.target.Hips.position + Vector3.up * 0.2f, 1.5f);
            if (n > 0) QbSquare(floor, a.dir, (n & 1) == 0, 1.05f, 0.42f, 0f, 0.4f, 4f);
            RealDustRing(floor, 2, 0.6f, 0.22f);
            QbPing(floor + Vector3.up * 0.3f, QueenGoldOf(a.by), 1.1f, 0.2f, 1.6f);
            QbSoundAt("QbBoing", floor, 0.9f, 1f + 0.12f * n + Random.Range(-0.05f, 0.05f));
            if (n == 0) SkSay("FeelHit", 0.7f * S3Heard(e.at), 1f);
            QbCry(e.target, 3, a.stage.cries++, 0.12f, 0.5f);
        }

        // ---------------------------------------------------------------- 4 퀸 희생

        /// <summary>Up goes her sword. Her hands are empty now.</summary>
        void QbTossShow(QbLook a)
        {
            RealFlash(a.grip, 1.2f);
            RealThud(FloorUnder(a.by), 1f, 3, 0.35f, 8);
            RealStreak(a.by, QueenGoldOf(a.by), QueenLightOf(a.by), 0.3f, 0.2f, 0.2f, 0.5f, true);
            QbSound("QbSwing", a.by, 1f, 1.25f);
        }

        void QbRamShow(QbLook a, SkillFxEvent e)
        {
            int n = Mathf.RoundToInt(e.normal.x);
            RealStreak(a.by, QueenGoldOf(a.by), QueenLightOf(a.by), e.size + 0.1f, 0.42f, 0.24f, 0.8f, true);
            if (n == 0)
            {
                Vector3 feet = FloorUnder(a.by);
                RealThud(feet, 1f, 3, 0.35f, 10);
                QbCrack(feet, 1.1f, 2f, QueenGoldOf(a.by), 1.6f);
            }
            QbSound("QbLeap", a.by, n == 0 ? 1f : 0.6f, 1.1f + 0.08f * n);
        }

        /// <summary>콩: her crown into him; the next one a note higher.</summary>
        void QbRamHitShow(QbLook a, SkillFxEvent e)
        {
            if (e.target == null) return;
            Color gold = QueenGoldOf(a.by), light = QueenLightOf(a.by);
            Vector3 way = a.way.sqrMagnitude > 1e-4f ? a.way.normalized : Vector3.up;
            int n = a.stage.cries++;
            RealFlash(e.at, 1.5f);
            RealLight(e.at, 7f, 0.25f, 6f, light);
            QbPing(e.at, gold, 2.4f, 0.26f, 3f);
            SparkBurst(e.at, 18, gold, way, 60f, 5f, 12f, 0.5f, 0.06f);
            RealChips(e.at, way + Vector3.up * 0.4f, BodyColor(e.target), 10, 5f);
            HitStop(5f * Frame);
            Shake(0.3f, 0.22f);
            QbSoundAt("QbRam", e.at, 1f, 0.9f + 0.07f * n);
            QbCry(e.target, 4, n, 0.05f, 0.5f);
        }

        void QbRamEndShow(QbLook a)
        {
            if (a.size < 0.5f)
            {
                QbBang(a, FloorUnder(a.by) + a.dir * 0.6f, 0.2f);
                return;
            }
            Vector3 feet = FloorUnder(a.by);
            RealThud(feet, 1.6f, 5, 0.4f, 14);
            QbShock(feet, 2.4f, QueenLightOf(a.by), 0.4f, 0.8f);
            Shake(0.2f, 0.25f);
            QbSound("QbBang", a.by, 0.5f, 1.2f);
        }

        // ---------------------------------------------------------------- 5 체크메이트

        void QbMateFallShow(QbLook a)
        {
            QbSound("QbCreak", a.by, 1f);
            QbSay(5);
        }

        void QbMateDownShow(QbLook a, SkillFxEvent e)
        {
            Color gold = QueenGoldOf(a.by), light = QueenLightOf(a.by);
            float reach = e.normal.x > 1f ? e.normal.x : T.MateLong;
            Vector3 right = Vector3.Cross(Vector3.up, a.dir), foot = e.at;
            Vector3 On(float along, float across) => Kit.FloorUnder(foot + a.dir * along + right * across, 0.9f);
            // All along it at once: the floor breaks, two walls of dust go up, the sparks run out to the point.
            for (int i = 0; i < 5; i++)
            {
                float l = reach * (0.1f + 0.2f * i);
                QbCrack(On(l, 0f), 1.7f + 0.5f * (i % 2), 4.5f, gold, 4f);
                if (i % 2 == 0)
                {
                    QbShock(On(l, 0f), 4.2f, light, 0.55f, 0.9f);
                    RealLight(On(l, 0f) + Vector3.up * 1.4f, 4f, 0.4f, 7f, light);
                }
            }
            for (int i = 0; i < 13; i++)
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector3 at = On(reach * i / 12f, side * 0.8f);
                    RealPuff(at + Vector3.up * 0.1f + right * side * 0.3f, ToneDust, 3, 0.9f, 0.6f, 0.75f, 0.8f, right * side * 2.4f, 0.75f, 0.5f);
                    QbRubble(at, right * side * 0.8f + Vector3.up, 4, 7.5f, 2.6f, 0.5f);
                    SparkBurst(at + Vector3.up * 0.1f, 6, gold, right * side + Vector3.up * 0.7f, 40f, 4f, 13f, 0.7f, 0.07f);
                }
            for (int i = 0; i < 6; i++)
                for (int side = -1; side <= 1; side += 2)
                    QbSquare(On(reach * (0.08f + 0.17f * i), side * (T.MateHalf + 0.75f)), right * side, (i + side) % 2 == 0, 1f, 0.6f, 0.012f * i, 0.8f, 30f);
            HitStop(8f * Frame);
            Shake(0.8f, 0.8f);
            // The hard frames of the ultimates (PawnRushSkillFx.Impact.cs): all of them for her, one red one for those under it, a soft one for
            // whoever sees it from farther off; one soft frame for all with ReduceFlash.
            if (!hush) UltFrames(ImpactSeq.Blow, foot + a.dir * (reach * 0.5f) + Vector3.up * 0.5f, new UltShow { by = a.by }, a.stage.under);
            a.stage.under.Clear();
            QbWord(Loc.T("체크메이트!"), foot + a.dir * (reach * 0.45f) + Vector3.up * 2.4f, 0.95f, Color.Lerp(gold, light, 0.35f), 1.9f, 0.5f, 2.4f, -4f);
            QbSoundAt("QbBoom", foot + a.dir * (reach * 0.5f), 1f);
        }

        void QbMateHitShow(QbLook a, SkillFxEvent e)
        {
            if (e.target == null) return;
            a.stage.under.Add(e.target);
            RealChips(e.at, Vector3.up, BodyColor(e.target), 12, 5f);
        }

        void QbMateShockShow(QbLook a, SkillFxEvent e)
        {
            if (e.target == null) return;
            a.stage.under.Add(e.target);
            RealStreak(e.target, QueenGoldOf(a.by), QueenLightOf(a.by), 0.5f, 0.3f, 0.2f, 0.7f, true);
            RealChips(e.at, Vector3.up, BodyColor(e.target), 6, 4f);
        }

        // ---------------------------------------------------------------- the dark round the tower

        float qbNight, qbNightAsked;

        /// <summary>How dark the greatsword makes this screen's world this frame (0..1; UltScreenIdle dims the lights by it): while the tower
        /// stands and falls the day goes, and its gold is what there is to see. Asked for each frame by QbDarken.</summary>
        float QbNightNow(float dt)
        {
            qbNight = Mathf.MoveTowards(qbNight, qbNightAsked, dt * (qbNightAsked > qbNight ? 1.6f : 2.2f));
            qbNightAsked = 0f;
            return qbNight;
        }

        /// <summary>...all of it on her own screen and close by, none from 30 m on.</summary>
        void QbDarken(QbLook a, float k)
        {
            var cam = ViewCamera;
            float near = cam == null ? 0f : Viewer != null && Viewer == a.by ? 1f : 1f - Mathf.Clamp01((Vector3.Distance(cam.transform.position, a.point) - 14f) / 16f);
            qbNightAsked = Mathf.Max(qbNightAsked, k * near);
        }

        // ---------------------------------------------------------------- each frame of each step

        void QbShow(QbLook a, float t, float d)
        {
            var s = a.stage;
            Vector3 feet = QbFeetOf(a);
            switch (a.what)
            {
                case M.FileWind: QbWindStep(a, t, 1); break;
                case M.CapWind: QbWindStep(a, t, 2); break;
                case M.DrumWind: QbWindStep(a, t, 3); break;
                case M.SacWind: QbWindStep(a, t, 4); break;
                case M.FileGo: QbFileGoStep(a, t, feet); break;
                case M.DrumLeap:
                    s.glow = 1.6f;
                    s.Lamp(feet + Vector3.up, 3f, 5f);
                    break;
                case M.SacToss:
                case M.SacRam:
                case M.SacEnd:
                    s.glow = 1f;
                    s.Lamp(a.by.Hips.position, a.what == M.SacEnd ? 0f : 3.5f, 4.5f);
                    if (a.what == M.SacRam && s.Every(t, 0.03f)) MoteBurst(a.by.Hips.position, 2, QueenGoldOf(a.by), 0.3f, 0.6f, 0.4f, 0.5f, 0.08f);
                    break;
                case M.MateRaise: QbRaiseStep(a, t, feet); break;
                case M.MateFall: QbFallStep(a, t); break;
                case M.MateDown:
                    s.lane.Hide();
                    s.laneLine.Hide();
                    s.glow = t < 0.45f ? 1.2f : 3f;
                    s.Lamp(a.point + a.dir * T.MateLong * 0.5f + Vector3.up * 1.5f, 5f * (1f - QbAt(t, 0f, 0.8f)), 10f);
                    if (t > 0.42f && t < 0.85f)
                        for (int i = 0; i < 4; i++) MoteBurst(a.grip + a.Along * Random.Range(-1f, T.Tip * a.drawn), 1, QueenGoldOf(a.by), 0.5f, 1.4f, 0.7f, 0.9f, 0.1f);
                    break;
                case QbLost:
                    s.lane.Hide();
                    s.laneLine.Hide();
                    s.glow = 0f;
                    s.Lamp(feet, 0f, 1f);
                    break;
                default:
                    // The pause: she stands there with it. The sword glows softly when the key plays the next.
                    s.glow = a.by.QueenBladeReady && t > T.Hold ? 0.7f + 0.5f * Mathf.Sin(t * 8f) : 0.8f * Mathf.Exp(-t * 4f);
                    s.Lamp(a.grip + a.Along * 0.8f, 1.2f * s.glow, 3.5f);
                    break;
            }
        }

        /// <summary>Her hand up: the day goes, and out of the sky it comes down before her.</summary>
        void QbRaiseStep(QbLook a, float t, Vector3 feet)
        {
            var s = a.stage;
            Color gold = QueenGoldOf(a.by), light = QueenLightOf(a.by);
            Vector3 foot = a.by.PlanPoint;
            t *= 0.95f / Mathf.Max(0.3f, a.size);   // (its beats, in a rise of 0.95)
            s.glow = 2.4f;
            QbDarken(a, 0.62f * QbAt(t, 0.12f, 0.6f));
            Vector3 hand = HeadOf(a.by) + Vector3.up * 0.6f;
            if (s.Beat(0, t >= 0.12f))
            {
                RealFlash(hand, 1.6f);
                SparkBurst(hand, 24, gold, Vector3.up, 20f, 6f, 15f, 0.6f, 0.06f);
            }
            if (t > 0.12f && t < 0.42f) MoteBurst(hand, 2, gold, 0.15f, 5f, 0.5f, 0.8f, 0.08f);
            // It is on its way: heard, and the grit runs from where it will stand.
            if (s.Beat(3, t >= 0.3f)) QbSoundAt("QbComes", foot, 1f);
            if (t > 0.3f && t < 0.6f && s.Every(t, 0.03f)) RealPuff(foot, ToneDust, 2, 0.5f, 0.4f, 0.45f, 0.2f, default, 0.75f, 0.4f);
            if (s.Beat(1, t >= 0.61f))
            {
                // Down it comes, and stands.
                QbCrack(foot, 2.1f, 2.6f, gold);
                QbShock(foot, 4f, light, 0.5f, 1.4f);
                RealThud(foot, 2.6f, 5, 0.42f, 24);
                QbRubble(foot, Vector3.up, 24, 7f, 2.4f, 0.9f);
                RealFlash(foot + Vector3.up * 0.6f, 2f);
                RealLight(foot + Vector3.up, 11f, 0.45f, 9f, light);
                HitStop(6f * Frame);
                Shake(0.55f, 0.5f);
                QbSoundAt("QbStuck", foot, 1f, 0.8f);
                QbSoundAt("QbBang", foot, 0.8f, 0.85f);
            }
            if (s.Beat(2, t >= 0.7f))
            {
                s.cries = 0;
                QbLaneCry(a, foot, s.Fall(a.by.PlanDir), 0);   // "...어?"
            }
            s.Lamp(foot + Vector3.up * (1f + 3f * QbAt(t, 0.16f, 0.6f)), 6f, 9f);
            QbLane(a, foot, s.Fall(a.by.PlanDir), QbAt(t, 0.3f, 0.6f) * 0.45f, 0.35f + 0.15f * Mathf.Sin(t * 16f));
        }

        void QbFallStep(QbLook a, float t)
        {
            var s = a.stage;
            float u = t / Mathf.Max(0.2f, a.size);
            s.glow = 1.6f + 1.4f * u;
            QbDarken(a, 0.62f + 0.14f * u);
            s.Lamp(a.grip + a.Along * T.MateLong * 0.5f, 5f, 10f);
            // Its shadow lies there before it does, darker and darker.
            QbLane(a, a.point, a.dir, Mathf.Lerp(0.45f, 0.9f, u), 0.45f + 0.55f * Mathf.Abs(Mathf.Sin(t * Mathf.Lerp(7f, 20f, u))));
            if (s.Every(t, 0.05f)) RealPuff(a.point - a.dir * 0.2f, ToneDust, 1, 0.5f, 0.4f, 0.5f, 0.6f);
            if (u > 0.55f)
                for (int i = 0; i < 2; i++)
                {
                    float l = Random.Range(0.15f, 1f) * T.MateLong;
                    Vector3 at = Kit.FloorUnder(a.point + a.dir * l + Vector3.Cross(Vector3.up, a.dir) * Random.Range(-1f, 1f), 0.9f);
                    RealPuff(at, ToneDust, 1, 0.9f, 0.4f, 0.4f, 0.15f, default, 0.75f, 0.35f);   // (the air pressed out from under it)
                }
            if (s.EveryB(t, 0.13f)) Shake(0.05f + 0.14f * u, 0.16f);
            if (s.EveryC(t, 0.34f)) QbLaneCry(a, a.point, a.dir, s.cries == 0 ? 0 : 1 + s.cries % 3);
        }

        /// <summary>One of those under it sees it come.</summary>
        void QbLaneCry(QbLook a, Vector3 foot, Vector3 dir, int word)
        {
            Vector3 right = Vector3.Cross(Vector3.up, dir);
            int skip = a.stage.cries;
            RagdollPawn first = null;
            foreach (var p in RagdollPawn.All)
            {
                if (p == null || p == a.by || OnSide(a.by, p)) continue;
                Vector3 off = p.Hips.position - foot;
                float along = Vector3.Dot(off, dir);
                if (along < 0f || along > T.MateLong + 0.5f || Mathf.Abs(Vector3.Dot(off, right)) > T.MateHalf + 0.5f || off.y < -1.6f || off.y > T.MateLong) continue;
                if (first == null) first = p;
                if (skip-- > 0) continue;
                first = p;
                break;
            }
            if (first == null) return;
            a.stage.cries++;
            QbCry(first, 5, word, 0f, 0.3f, 0.85f);
        }

        /// <summary>The lane it will come down on: its shadow, and the line round it (red on the screens it is meant for).</summary>
        void QbLane(QbLook a, Vector3 foot, Vector3 dir, float dark, float line)
        {
            var s = a.stage;
            Vector3 right = Vector3.Cross(Vector3.up, dir);
            Vector3 On(float along, float across)
            {
                Vector3 p = foot + dir * along + right * across;
                p.y = foot.y + 0.015f;
                return p;
            }
            const float From = 0.1f;
            float w = T.MateHalf + 0.12f;
            s.lane.Sheet(On(From, -w), On(From, w), On(T.MateLong, -w), On(T.MateLong, w));
            s.lane.Paint(new Color(0.02f, 0.01f, 0.02f), 1f, dark);
            bool foe = QueenIsFoe(a.by);
            s.laneLine.Sheet(On(From, -w) + Vector3.up * 0.004f, On(From, w) + Vector3.up * 0.004f, On(T.MateLong, -w) + Vector3.up * 0.004f, On(T.MateLong, w) + Vector3.up * 0.004f);
            s.laneLine.Paint(foe ? new Color(1f, 0.16f, 0.08f) : QueenGoldOf(a.by), (foe ? 1.1f : 0.5f) * line, 0.12f);
        }

        // ---------------------------------------------------------------- sounds

        /// <summary>One layer of a sound: a clip (its path under Resources), how loud, how high.</summary>
        readonly struct QbVoice
        {
            public readonly string path;
            public readonly float level, pitch;
            public QbVoice(string path, float level, float pitch = 1f) { this.path = path; this.level = level; this.pitch = pitch; }
        }

        /// <summary>The rough set: clips the game already has, laid over one another. The five names (QueenBladeSfx) are her own.</summary>
        static readonly Dictionary<string, QbVoice[]> QbVoices = new Dictionary<string, QbVoice[]>
        {
            { "QbDraw", new[] { new QbVoice("Loading/SwordPick/Sound/SwordOpen", 0.5f), new QbVoice("SwordFightSkillSfx/BishopDraw", 0.4f, 0.8f) } },
            { "QbLift", new[] { new QbVoice("SwordFightUltSfx/RookUltStand", 0.8f, 0.9f), new QbVoice("RoyalWardrobeSfx/RwTrunkCreak", 0.3f, 0.8f) } },
            { "QbSwing", new[] { new QbVoice("PawnRushHallSfx/HallHammerWhoosh", 0.9f, 1f), new QbVoice("SwordFightSkillSfx/SwingRook", 0.8f, 0.8f) } },
            { "QbBang", new[] { new QbVoice("PawnRushSkillRealSfx/RkCrash", 1f, 0.8f), new QbVoice("SwordFightSkillSfx/RookSlam", 0.7f, 0.7f), new QbVoice("RoyalObservatorySfx/RoMeteorImpact", 0.6f, 0.9f) } },
            { "QbBat", new[] { new QbVoice("Loading/SwordPick/Sound/SwordClash", 0.9f, 0.62f), new QbVoice("RoyalWardrobeSfx/RwIronHit", 0.9f, 0.75f), new QbVoice("PawnRushSkillRealSfx/RkCrash", 1f, 0.95f), new QbVoice("SwordFightSkillSfx/RookSlam", 0.7f, 0.8f) } },
            { "QbRam", new[] { new QbVoice("PawnRushSkillRealSfx/KnStomp", 1f, 1.1f), new QbVoice("PawnRushSkillRealSfx/RkCrash", 0.6f, 1.25f), new QbVoice("RoyalClockTowerSfx/CtDrumStep0", 0.6f, 1f) } },
            { "QbComes", new[] { new QbVoice("PawnRushHallSfx/HallHammerWhoosh", 1f, 0.55f), new QbVoice("SwordFightSkillSfx/SwingRook", 0.8f, 0.5f) } },
            { "QbDrum", new[] { new QbVoice("RoyalClockTowerSfx/CtDrumLand0", 1f, 0.8f), new QbVoice("PawnRushGardenSfx/DrumLand", 0.9f, 0.8f) } },
            { "QbBoing", new[] { new QbVoice("PawnRushGardenSfx/DrumLand", 0.8f, 1.25f), new QbVoice("RoyalClockTowerSfx/CtDrumStep0", 0.7f, 1.2f) } },
            { "QbLeap", new[] { new QbVoice("PawnRushHallSfx/HallHammerWhoosh", 1f, 0.8f), new QbVoice("SwordFightUltSfx/QueenUltRise", 0.8f, 1.2f), new QbVoice("PawnRushSkillRealSfx/KnStomp", 0.8f, 0.8f) } },
            { "QbStuck", new[] { new QbVoice("SwordFightSkillSfx/RookSlam", 0.6f, 0.8f), new QbVoice("RoyalWardrobeSfx/RwIronHit", 0.7f, 0.8f), new QbVoice("Loading/SwordPick/Sound/SwordClash", 0.4f, 0.8f) } },
            { "QbRise", new[] { new QbVoice("SwordFightUltSfx/QueenUltRise", 1f, 0.8f), new QbVoice("Loading/SwordPick/Sound/SwordOpen", 0.5f, 0.7f) } },
            { "QbCreak", new[] { new QbVoice("RoyalWardrobeSfx/RwTrunkCreak", 0.8f, 0.75f) } },
            { "QbBoom", new[] { new QbVoice("SwordFightSkillSfx/RookCollapse", 0.9f, 0.7f), new QbVoice("SwordFightUltSfx/QueenUltImpact", 1f, 0.8f), new QbVoice("PawnRushSkillRealSfx/RkCrash", 1f, 0.6f), new QbVoice("RoyalObservatorySfx/RoMeteorImpact", 0.8f, 0.7f) } },
            { "QbClang", new[] { new QbVoice("Loading/SwordPick/Sound/SwordClash", 0.7f, 0.8f), new QbVoice("RoyalWardrobeSfx/RwIronHit", 0.7f, 1.1f) } },
        };

        readonly Dictionary<string, AudioClip> qbClips = new Dictionary<string, AudioClip>();

        AudioClip QbClip(string path)
        {
            if (!qbClips.TryGetValue(path, out var c)) qbClips[path] = c = Resources.Load<AudioClip>(path);
            return c;
        }

        void QbPlay(string path, float level, float pitch, float delay)
        {
            if (hush || root == null || level <= 0.01f) return;
            UltAudioBuild();
            UltPlay(QbClip(path), level, delay, pitch);
        }

        void QbSound(string name, RagdollPawn by, float level, float pitch = 1f, float delay = 0f) => QbSoundAt(name, by != null ? ChestOf(by) : Vector3.zero, level, pitch, delay);

        void QbSoundAt(string name, Vector3 at, float level, float pitch = 1f, float delay = 0f)
        {
            if (!QbVoices.TryGetValue(name, out var layers)) return;
            float heard = level * S3Heard(at), sway = Random.Range(0.97f, 1.03f);
            foreach (var v in layers) QbPlay(v.path, v.level * heard, v.pitch * pitch * sway, delay);
        }

        /// <summary>The step's name, in English, over the whole arena: everyone hears it alike, wherever they are (dy: "스킬명을 글로벌 음성으로 …
        /// 멋있게. 막 perpetual check checkmate").</summary>
        void QbSay(int step) => QbPlay("QueenBladeSfx/QbName" + Mathf.Clamp(step, 1, 5), 1f, 1f, 0f);

        // ---------------------------------------------------------------- what the struck ones shout

        static readonly string[][] QbCries =
        {
            new string[0],
            new[] { "밀지 마~!", "어어어?!", "좁아! 좁다고!", "내 발!" },
            new[] { "홈런~!", "으아아악~!", "나 공 아니야!", "엄마야~!" },
            new[] { "못 내려가~!", "또야?!", "멈춰 줘~!", "통통통..." },
            new[] { "머리로?!", "아야!", "왕관 아파!", "너무 붙었잖아!" },
            new[] { "...어?", "도망쳐!", "잠깐만!", "오지 마!" },
        };

        float qbCriedAt = -9f;

        /// <summary>One of them shouts (a speech bubble), never two in the same breath. The same words on every screen.</summary>
        void QbCry(RagdollPawn who, int step, int n, float delay = 0.12f, float gap = 0.4f, float life = 1.15f)
        {
            if (who == null || kit == null || hush || NoWords || Mathf.Abs(Clock - qbCriedAt) < gap) return;
            qbCriedAt = Clock;
            var words = QbCries[Mathf.Clamp(step, 1, 5)];
            string word = Loc.T(words[Mathf.Abs(n) % words.Length]);
            kit.Run(delay, (fx, d) => true).end = () =>
            {
                if (who != null && kit != null) SayBubble(who, word, life, 0.22f);
            };
        }
    }
}
