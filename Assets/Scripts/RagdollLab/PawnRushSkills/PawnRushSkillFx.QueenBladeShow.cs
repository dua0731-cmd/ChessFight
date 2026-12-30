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
    /// R1252 (dy: "이펙트까지 좀 살벌하고 멋있고 압도적으로"): what flies round the queen's greatsword (PawnRushSkillFx.QueenBlade.cs has the
    /// sword and her poses). The blade leaves sheets of light behind it - a dark red edge under white-hot gold, so it reads on
    /// white marble as well as on dark wood -, sparks and a glowing gouge where its point drags, and the floor bursts where it comes down.
    /// Every touch says "체크!" over the one it hit, larger and higher each time; the tower's fall says "체크메이트!".
    /// </summary>
    public partial class PawnRushSkillFx
    {
        Texture2D texQbSlash, texQbCrest, texQbScar, texQbLane, texQbEdge, texQbSweep;
        Material matQbSlash, matQbCrest, matQbScar, matQbLane, matQbSweep;

        void EnsureQbShow()
        {
            if (texQbSlash != null) return;
            // A swing: along it (u) from its tail to the blade, across (v) from the hilt to the point: a keen bright line at the
            // point's way, threads behind it, nothing by the hilt.
            texQbSlash = Tex(256, 64, TextureWrapMode.Clamp, (u, v) =>
            {
                float thread = Fbm(0.13f + u * 0.12f, v * 0.9f, 24, 3);
                float tail = Mathf.Pow(u, 1.35f), keen = Mathf.Exp(-Sq((v - 0.93f) / 0.032f));
                float body = Mathf.Pow(v, 1.9f) * (0.25f + 0.95f * thread * thread) * 0.85f, front = Mathf.Exp(-(1f - u) * 26f) * Mathf.Pow(v, 0.7f) * 0.8f;
                float rim = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((1f - v) / 0.035f));
                return White(Mathf.Clamp01((body + keen * (0.5f + 0.5f * thread) + front) * tail * rim));
            });
            // The tower's fall, ten metres long: fine lines run round behind it (a swing's threads are clouds at that size), a bright front.
            texQbSweep = Tex(256, 256, TextureWrapMode.Clamp, (u, v) =>
            {
                float line = Mathf.Pow(Fbm(0.37f, v, 90, 3), 2.6f) * 1.7f, fine = Mathf.Pow(Fbm(0.71f, v, 230, 2), 4f) * 1.6f;
                float tail = Mathf.Pow(u, 1.7f), front = Mathf.Exp(-(1f - u) * 11f) * 0.42f, rim = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((1f - v) / 0.02f));
                float keen = Mathf.Exp(-Sq((v - 0.965f) / 0.012f)) * 0.9f;
                return White(Mathf.Clamp01(((line + fine) * 0.55f * tail + front + keen * tail) * Mathf.Pow(v, 0.75f) * rim));
            });
            // A standing wave (the charge's bow wave): thick at its foot, a bright lip on top, flames of it between.
            texQbCrest = Tex(256, 64, TextureWrapMode.Clamp, (u, v) =>
            {
                float lick = Fbm(u * 0.9f, v * 0.12f, 20, 3), top = Mathf.Lerp(0.55f, 0.98f, lick);
                float in_ = Mathf.Clamp01((top - v) / 0.09f), lip = Mathf.Exp(-Sq((v - top + 0.07f) / 0.05f));
                float side = Mathf.Pow(Mathf.Clamp01(u), 0.8f);
                return White(Mathf.Clamp01((0.62f * Mathf.Pow(1f - v, 0.8f) + 0.75f * lip) * in_ * side));
            });
            // A scar in the floor: ragged sides, gone at both ends.
            texQbScar = Tex(256, 32, TextureWrapMode.Clamp, (u, v) =>
            {
                float half = 0.30f + 0.17f * (Fbm(u, 0.3f, 48, 3) - 0.3f) * 2f, d = Mathf.Abs(v - 0.5f);
                return White(Mathf.Clamp01((half - d) / 0.10f));
            });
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
            matQbSlash = Glow(texQbSlash, opacity: 0.6f, noise: 0.35f, noiseST: new Vector4(1.3f, 0.5f, -1.6f, 0f));
            matQbSweep = Glow(texQbSweep, opacity: 0.6f);
            matQbCrest = Glow(texQbCrest, opacity: 0.6f, noise: 0.55f, noiseST: new Vector4(2.2f, 0.7f, 0.4f, -2.4f));
            matQbScar = Glow(texQbScar, opacity: 1f, noise: 0.25f, noiseST: new Vector4(3f, 1f, 0f, 0f));
            matQbLane = Glow(texQbLane, opacity: 1f);
        }

        void DestroyQbShow()
        {
            foreach (var t in new[] { texQbSlash, texQbCrest, texQbScar, texQbLane, texQbEdge, texQbSweep })
                if (t != null) Destroy(t);
        }

        /// <summary>The menace under the light: nearly black, wine in it (an enemy queen's: blood).</summary>
        Color QbDark(RagdollPawn q) => QueenIsFoe(q) ? new Color(0.26f, 0.015f, 0.02f) : new Color(0.15f, 0.02f, 0.07f);

        // ---------------------------------------------------------------- a sheet of light

        /// <summary>A sheet of light (Skill Glow) between two rows of points, made anew each frame: a swing, a wave, a scar.</summary>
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

            void Begin()
            {
                v.Clear();
                uv.Clear();
                tint.Clear();
                tri.Clear();
            }

            void Pair(Vector3 inner, Vector3 outer, float u, Color c)
            {
                int s = v.Count;
                v.Add(inner);
                v.Add(outer);
                uv.Add(new Vector2(u, 0f));
                uv.Add(new Vector2(u, 1f));
                tint.Add(c);
                tint.Add(c);
                if (s == 0) return;
                tri.Add(s - 2); tri.Add(s - 1); tri.Add(s);
                tri.Add(s - 1); tri.Add(s + 1); tri.Add(s);
            }

            void End()
            {
                mesh.Clear();
                if (v.Count < 4)
                {
                    r.enabled = false;
                    return;
                }
                mesh.SetVertices(v);
                mesh.SetUVs(0, uv);
                mesh.SetColors(tint);
                mesh.SetTriangles(tri, 0);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
            }

            /// <summary>Part of a round about <paramref name="c"/>: from <paramref name="behind"/> degrees back up to
            /// <paramref name="head"/>, between two radii, each edge lifted along the axis.</summary>
            public void Arc(Vector3 c, Vector3 axis, Vector3 head, float behind, float r0, float r1, float lift0 = 0f, float lift1 = 0f)
            {
                Begin();
                int n = Mathf.Clamp(Mathf.RoundToInt(Mathf.Abs(behind) / 5f), 4, 72);
                for (int i = 0; i <= n; i++)
                {
                    float u = i / (float)n;
                    Vector3 way = Quaternion.AngleAxis(-behind * (1f - u), axis) * head;
                    Pair(c + way * r0 + axis * lift0, c + way * r1 + axis * lift1, u, Color.white);
                }
                End();
            }

            /// <summary>A ribbon along <paramref name="pts"/>, facing the eye or lying flat; each point's own colour.</summary>
            public void Path(IList<Vector3> pts, Func<int, float> width, Func<int, Color> color, Vector3 eye, bool flat)
            {
                Begin();
                int n = pts.Count;
                for (int i = 0; i < n; i++)
                {
                    Vector3 way = pts[Mathf.Min(n - 1, i + 1)] - pts[Mathf.Max(0, i - 1)];
                    if (way.sqrMagnitude < 1e-8f) way = Vector3.forward;
                    Vector3 side = Vector3.Cross(flat ? Vector3.up : eye - pts[i], way).normalized * (width(i) * 0.5f);
                    Pair(pts[i] - side, pts[i] + side, i / Mathf.Max(1f, n - 1f), color(i));
                }
                End();
            }

            /// <summary>A four-cornered sheet (left and right at its near end, then at its far one).</summary>
            public void Sheet(Vector3 a, Vector3 b2, Vector3 c, Vector3 d)
            {
                Begin();
                // (u across, v along: the lane's picture)
                v.Add(a); v.Add(b2); v.Add(c); v.Add(d);
                uv.Add(new Vector2(0f, 0f)); uv.Add(new Vector2(1f, 0f)); uv.Add(new Vector2(0f, 1f)); uv.Add(new Vector2(1f, 1f));
                for (int i = 0; i < 4; i++) tint.Add(Color.white);
                tri.AddRange(new[] { 0, 2, 1, 1, 2, 3 });
                End();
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

            public void Hide() => r.enabled = false;

            public void Destroy()
            {
                if (go != null) UnityEngine.Object.Destroy(go);
                if (mesh != null) UnityEngine.Object.Destroy(mesh);
            }
        }

        // ---------------------------------------------------------------- what one queen's combo keeps going

        /// <summary>The parts that last: the swings of light, the light they throw, the scar her point leaves, the tower's lane.</summary>
        sealed class QbStage
        {
            readonly PawnRushSkillFx o;
            readonly QbLook a;
            public float began, seen, glow, flyFloor, stuckAt;
            public Vector3 stuckDir = Vector3.forward;
            /// <summary>The single beats of the moment under way that have been.</summary>
            int told;
            float next, nextB, nextC;
            /// <summary>Those hung on her sword, as this screen was told; how many cries there have been.</summary>
            public readonly List<RagdollPawn> hung = new List<RagdollPawn>();
            public int cries;
            /// <summary>Whom the tower has come down on (the same step as its fall).</summary>
            public readonly List<RagdollPawn> under = new List<RagdollPawn>();
            // Three to a swing: the dark under it, the gold, the white-hot edge.
            public readonly QbLight[] swing = new QbLight[3], back = new QbLight[3], sweep = new QbLight[3];
            public readonly QbLight[] crest = new QbLight[4];
            public readonly QbLight lane, laneLine;
            public readonly Light lamp;
            public readonly Kit.Strip[] wind = new Kit.Strip[3];
            Vector3 foot, fall;
            bool footed;
            float left = 1f;

            public QbStage(PawnRushSkillFx o, QbLook a)
            {
                this.o = o;
                this.a = a;
                o.EnsureQbShow();
                began = seen = o.Clock;
                for (int i = 0; i < 3; i++)
                {
                    swing[i] = new QbLight(o, o.matQbSlash, "Greatsword swing", i - 1);
                    back[i] = new QbLight(o, o.matQbSlash, "Greatsword swing back", i - 1);
                    sweep[i] = new QbLight(o, o.matQbSweep, "Greatsword sweep", i - 1);
                    wind[i] = o.WispStrip(ToneDust.main, Color.white, true);
                }
                for (int i = 0; i < 4; i++) crest[i] = new QbLight(o, o.matQbCrest, "Greatsword wave", i / 2 - 1);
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
            public bool Every(float t, float gap)
            {
                if (t < next) return false;
                next = Mathf.Max(next + gap, t);
                return true;
            }

            public bool EveryB(float t, float gap)
            {
                if (t < nextB) return false;
                nextB = Mathf.Max(nextB + gap, t);
                return true;
            }

            public bool EveryC(float t, float gap)
            {
                if (t < nextC) return false;
                nextC = Mathf.Max(nextC + gap, t);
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

            /// <summary>One swing: from <paramref name="behind"/> degrees back up to the blade, <paramref name="reach"/> out.</summary>
            public void Swing(QbLight[] s, Vector3 c, Vector3 axis, Vector3 head, float behind, float reach, float power, float hilt = 0.2f)
            {
                if (power <= 0.01f)
                {
                    foreach (var x in s) x.Hide();
                    return;
                }
                Color gold = o.QueenGoldOf(a.by), light = o.QueenLightOf(a.by);
                s[0].Arc(c, axis, head, behind * 1.0f, reach * (hilt + 0.18f), reach * 1.07f, -0.012f, -0.012f);
                s[0].Paint(o.QbDark(a.by), 1f * power, 0.85f * power, 1f - power);
                s[1].Arc(c, axis, head, behind * 0.86f, reach * hilt, reach * 1.02f);
                s[1].Paint(gold, 1.05f * power, 0.72f * power, 0.8f * (1f - power));
                s[2].Arc(c, axis, head, behind * 0.5f, reach * 0.72f, reach * 1.03f, 0.012f, 0.012f);
                s[2].Paint(light, 1.9f * power, 0.5f * power, 0.6f * (1f - power));
            }

            public void NoSwing()
            {
                foreach (var x in swing) x.Hide();
                foreach (var x in back) x.Hide();
                foreach (var x in sweep) x.Hide();
                foreach (var w in wind) w.Hide();
            }

            public void NoCrest() { foreach (var x in crest) x.Hide(); }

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
                NoSwing();
                NoCrest();
                lane.Hide();
                laneLine.Hide();
                lamp.intensity *= Mathf.Exp(-9f * d);
                glow = 0f;
                return left > 0f;
            }

            public void Destroy()
            {
                foreach (var x in swing) x.Destroy();
                foreach (var x in back) x.Destroy();
                foreach (var x in sweep) x.Destroy();
                foreach (var x in crest) x.Destroy();
                foreach (var w in wind) w.Destroy();
                lane.Destroy();
                laneLine.Destroy();
                if (lamp != null) UnityEngine.Object.Destroy(lamp.gameObject);
            }
        }

        // ---------------------------------------------------------------- bursts

        /// <summary>A word popping up in the world: "체크!"</summary>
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

        /// <summary>The scar her point draws over the floor: glowing, then black. <paramref name="where"/>: the point's floor now, null when
        /// it is off it.</summary>
        void QbScar(Func<Vector3?> where, float seconds, float width, float lasts, Color hot)
        {
            if (hush) return;
            EnsureQbShow();
            var burnt = new QbLight(this, matQbScar, "Greatsword scar", -4);
            var glow = new QbLight(this, matQbScar, "Greatsword scar's glow", -3);
            var pts = new List<Vector3>();
            var born = new List<float>();
            var f = kit.Run(seconds + lasts, (fx, d) =>
            {
                if (fx.age < seconds)
                {
                    var p = where();
                    if (p.HasValue && (pts.Count == 0 || (pts[pts.Count - 1] - p.Value).sqrMagnitude > 0.0016f))
                    {
                        pts.Add(p.Value + Vector3.up * 0.012f);
                        born.Add(fx.age);
                    }
                }
                if (pts.Count < 3) return true;
                float left = Mathf.Clamp01((seconds + lasts - fx.age) / 0.7f);
                burnt.Path(pts, i => width * (0.75f + 0.25f * Mathf.Sin(i * 1.7f)), i => Color.white, kit.Eye, true);
                burnt.Paint(new Color(0.055f, 0.03f, 0.03f), 1f, 0.82f * left);
                glow.Path(pts, i => width * 0.55f, i =>
                {
                    float k = Mathf.Clamp01(1f - (fx.age - born[i]) / 0.85f);
                    return new Color(1f, Mathf.Lerp(0.35f, 1f, k), Mathf.Lerp(0.2f, 1f, k * k), k * k);
                }, kit.Eye, true);
                glow.Paint(hot, 4f, 0.7f);
                return true;
            });
            f.end = () =>
            {
                burnt.Destroy();
                glow.Destroy();
            };
        }

        /// <summary>Floor broken up and thrown.</summary>
        void QbRubble(Vector3 floor, Vector3 way, int n, float speed, float big, float spread = 0.6f) =>
            RealChips(floor + Vector3.up * 0.05f, way, FloorColor(floor), n, speed, big, null, spread);

        bool QbTipOnFloor(QbLook a, float within, out Vector3 floor)
        {
            Vector3 tip = a.Tip;
            floor = Kit.FloorUnder(tip, 0.5f);
            return tip.y - floor.y < within;
        }

        // ---------------------------------------------------------------- every hit: "체크!"

        /// <summary>One struck: its "체크!" - larger and brighter by how many there have been -, a flash, sparks, chips of it.</summary>
        void QbHitShow(QbLook a, SkillFxEvent e, float strength, bool pin = false)
        {
            if (e.target == null) return;
            int n = Mathf.Max(1, Mathf.RoundToInt(e.normal.x));
            Vector3 at = e.at, way = e.dir.sqrMagnitude > 1e-4f ? e.dir.normalized : Vector3.up;
            Color gold = QueenGoldOf(a.by), light = QueenLightOf(a.by);
            float more = Mathf.Min(n, 12) / 12f;
            QbWord(Loc.T("체크!"), at + Vector3.up * 0.55f + QbBeside(n), (0.36f + 0.15f * more) * Mathf.Lerp(0.85f, 1.1f, strength - 0.4f),
                   Color.Lerp(new Color(1f, 0.96f, 0.86f), gold, 0.25f + 0.6f * more), 0.72f, 0.42f, 1.9f, Random.Range(-11f, 11f));
            RealFlash(at - way * 0.1f, 0.9f * strength);
            QbPing(at, gold, 1.5f * strength);
            SparkBurst(at, pin ? 16 : 12, gold, way + Vector3.up * 0.3f, 58f, 3f, 10f, 0.5f, 0.055f);
            RealChips(at, way + Vector3.up * 0.6f, BodyColor(e.target), pin ? 6 : 9, 4.5f);
            RealStreak(e.target, gold, light, pin ? 0.35f : 0.55f, 0.34f, 0.2f, 0.75f, true);
            HitStop((pin ? 2.5f : 3.5f) * strength * Frame);
            Shake(0.10f * strength, 0.16f);
            QbCheckSound(a, n, at, pin);
            int step = a.what < M.ScoopWind ? 1 : a.what < M.SpinWind ? 2 : a.what < M.ThrowWind ? 3 : 4;
            if (step < 4) QbCry(e.target, step, n + step, step == 2 ? 0.45f : 0.12f);
            else if (a.what == M.Throw || a.what == M.Catch) a.stage.hung.Add(e.target);
        }

        /// <summary>Where the n-th word stands round its place, so that five at once are five words.</summary>
        Vector3 QbBeside(int n)
        {
            var cam = ViewCamera;
            if (cam == null) return Vector3.zero;
            float a = n * 137.5f * Mathf.Deg2Rad, far = 0.16f + 0.10f * (n % 5);
            return (cam.transform.right * (1.5f * Mathf.Cos(a)) + cam.transform.up * Mathf.Sin(a)) * far;
        }

        // ---------------------------------------------------------------- 0: she calls it

        void QbCallShow(QbLook a)
        {
            var by = a.by;
            Color gold = QueenGoldOf(by), light = QueenLightOf(by);
            Vector3 feet = FloorUnder(by), up = HeadOf(by) + Vector3.up * 0.6f;
            RealFlash(up, 1.5f);
            RealLight(up, 6f, 0.5f, 6f, light);
            MoteBurst(up, 22, gold, 0.35f, 0.6f, 2.2f, 0.7f, 0.07f);
            QbShock(feet, 2.2f, light, 0.45f, 0.8f);
            RealDustRing(feet, 3, 1.5f, 0.26f);
            QbSound("QbDraw", by, 1f);
        }

        // ---------------------------------------------------------------- 1 오픈 파일

        void QbFileGoShow(QbLook a)
        {
            var by = a.by;
            Color gold = QueenGoldOf(by), light = QueenLightOf(by);
            Vector3 feet = FloorUnder(by);
            QbShock(feet, 2.6f, light, 0.4f);
            RealThud(feet, 1.7f, 3, 0.32f, 12);
            QbRubble(feet - a.dir * 0.2f, -a.dir + Vector3.up * 0.9f, 14, 5.5f, 1.6f);
            RealFlash(ChestOf(by) + a.dir * 0.4f, 1.6f);
            RealLight(feet + Vector3.up * 0.6f, 7f, 0.45f, 7f, light);
            RealStreak(by, gold, light, 0.95f, 0.75f, 0.24f, 0.85f, true);
            Shake(0.2f, 0.3f);
            QbSound("QbCharge", by, 1f);
            QbSound("QbDrag", by, 1f);
            var me = a;
            QbScar(() => me.live && me.what == M.FileGo && QbTipOnFloor(me, 0.22f, out var floor) ? floor : (Vector3?)null, 1f, 0.17f, 2.6f, new Color(1f, 0.55f, 0.2f));
            // ...and one on her other side, where the pommel's end of the wave ploughs.
            QbScar(() => me.live && me.what == M.FileGo ? Kit.FloorUnder(FloorUnder(me.by) + Vector3.Cross(Vector3.up, me.dir) * 0.95f + me.dir * 0.5f, 0.6f) : (Vector3?)null, 1f, 0.11f, 2.2f, new Color(1f, 0.55f, 0.2f));
        }

        /// <summary>The wave of light before her: from the middle out to both sides, licking up.</summary>
        void QbWave(QbLook a, Vector3 c, Vector3 way, float reach, float high, float power)
        {
            var s = a.stage;
            if (power <= 0.01f)
            {
                s.NoCrest();
                return;
            }
            Color gold = QueenGoldOf(a.by), light = QueenLightOf(a.by);
            for (int side = 0; side < 2; side++)
            {
                float behind = side == 0 ? 82f : -82f;
                s.crest[side].Arc(c, Vector3.up, way, behind, reach, reach * 1.32f, 0f, high * 1.18f);
                s.crest[side].Paint(QbDark(a.by), power, 0.75f * power, 0.35f * (1f - power));
                s.crest[2 + side].Arc(c, Vector3.up, way, behind * 0.9f, reach * 0.97f, reach * 1.2f, 0.01f, high * 0.92f);
                s.crest[2 + side].Paint(Color.Lerp(gold, light, 0.25f), 1.5f * power, 0.55f * power, 0.5f * (1f - power));
            }
        }

        void QbFileEndShow(QbLook a, SkillFxEvent e)
        {
            Vector3 at = Kit.FloorUnder(e.at, 0.7f);
            Color gold = QueenGoldOf(a.by), light = QueenLightOf(a.by);
            bool wall = e.normal.x > 0.5f && e.normal.x < 1.5f;
            QbShock(at, wall ? 3.4f : 2.6f, light, 0.45f, wall ? 1.4f : 1f);
            RealThud(at, wall ? 1.9f : 1.4f, 6, 0.55f, wall ? 26 : 14);
            QbRubble(at, a.dir + Vector3.up * 0.8f, 14, 6f, 1.8f);
            QbCrack(at, wall ? 1.9f : 1.3f, 2.6f, gold);
            RealLight(at + Vector3.up * 0.6f, 6f, 0.4f, 6f, light);
            Shake(wall ? 0.34f : 0.22f, 0.32f);
            QbSound("QbStop", a.by, wall ? 1.1f : 0.9f);
        }

        // ---------------------------------------------------------------- 2 캡처

        void QbScoopShow(QbLook a) => QbSound("QbSwing", a.by, 1f, 0.86f);

        void QbScoopBurst(QbLook a)
        {
            Vector3 front = Kit.FloorUnder(FloorUnder(a.by) + a.dir * 1.25f, 0.6f);
            Color gold = QueenGoldOf(a.by), light = QueenLightOf(a.by);
            QbCrack(front, 1.35f, 2.4f, gold);
            QbShock(front, 2.7f, light, 0.42f, 1.2f);
            QbRubble(front, Vector3.up + a.dir * 0.35f, 26, 8f, 2f, 0.45f);
            RealThud(front, 2.1f, 4, 0.34f, 10);
            SparkBurst(front + Vector3.up * 0.1f, 40, gold, Vector3.up + a.dir * 0.4f, 34f, 5f, 15f, 0.7f, 0.065f);
            RealFlash(front + Vector3.up * 0.6f, 2f);
            RealLight(front + Vector3.up * 0.9f, 9f, 0.45f, 8f, light);
            if (!hush) UltFrames(ImpactSeq.Punch, front + Vector3.up * 0.6f, new UltShow { by = a.by });
            Shake(0.28f, 0.3f);
        }

        // ---------------------------------------------------------------- 3 퍼페추얼 체크

        void QbSpinWindShow(QbLook a) => QbSound("QbDraw", a.by, 0.6f, 0.8f);

        void QbSpinGoShow(QbLook a)
        {
            Vector3 feet = FloorUnder(a.by);
            QbShock(feet, 2.8f, QueenLightOf(a.by), 0.45f);
            RealDustRing(feet, 4, 2f, 0.34f);
            Shake(0.14f, 0.25f);
        }

        void QbSpinWallShow(QbLook a, SkillFxEvent e)
        {
            Vector3 at = e.at + Vector3.up * 0.1f;
            SparkBurst(at, 30, QueenGoldOf(a.by), e.dir + Vector3.up * 0.4f, 70f, 3f, 11f, 0.5f, 0.06f);
            QbPing(at, QueenLightOf(a.by), 1.8f);
            Shake(0.12f, 0.14f);
            QbSound("QbClang", a.by, 0.8f, Random.Range(0.9f, 1.1f));
        }

        void QbSpinEndShow(QbLook a)
        {
            var me = a;
            QbScar(() => me.live && me.what == M.SpinEnd && QbTipOnFloor(me, 0.2f, out var floor) ? floor : (Vector3?)null, 0.6f, 0.14f, 1.8f, new Color(1f, 0.55f, 0.2f));
            QbSound("QbDrag", a.by, 0.7f, 1.15f);
        }

        // ---------------------------------------------------------------- 4 퀸 희생

        void QbThrowWindShow(QbLook a) => QbSound("QbSwing", a.by, 0.9f, 0.75f);

        void QbThrowShow(QbLook a)
        {
            a.stage.flyFloor = a.point.y;
            Vector3 at = ChestOf(a.by) + a.dir * 0.5f;
            Color gold = QueenGoldOf(a.by), light = QueenLightOf(a.by);
            RealFlash(at, 1.7f);
            QbShock(FloorUnder(a.by), 2.4f, light, 0.36f);
            RealLight(at, 6f, 0.35f, 6f, light);
            Shake(0.2f, 0.22f);
            QbSound("QbThrow", a.by, 1f);
        }

        void QbStuckShow(QbLook a, SkillFxEvent e)
        {
            a.stage.stuckAt = Clock;
            a.stage.stuckDir = a.dir;
            Vector3 at = Kit.FloorUnder(e.at, 0.7f);
            Color gold = QueenGoldOf(a.by), light = QueenLightOf(a.by);
            QbCrack(at, 1.9f, 5f, gold);
            QbShock(at, 3.2f, light, 0.5f, 1.3f);
            RealThud(at, 2.4f, 4, 0.4f, 20);
            QbRubble(at, Vector3.up, 26, 7f, 2.2f, 0.8f);
            SparkBurst(at + Vector3.up * 0.1f, 34, gold, Vector3.up, 65f, 3f, 11f, 0.6f, 0.06f);
            RealFlash(at + Vector3.up * 0.4f, 1.8f);
            RealLight(at + Vector3.up * 0.6f, 8f, 0.4f, 7f, light);
            HitStop(4f * Frame);
            Shake(0.3f, 0.34f);
            QbSoundAt("QbStuck", at, 1f);
        }

        void QbDropShow(QbLook a) => RealDustRing(Kit.FloorUnder(a.point, 0.7f), 4, 0.8f, 0.35f);

        // ---------------------------------------------------------------- 5 체크메이트

        void QbMateRunShow(QbLook a)
        {
            RealStreak(a.by, QueenGoldOf(a.by), QueenLightOf(a.by), 1.2f, 0.4f, 0.2f, 0.6f, true);
            RealDustRing(FloorUnder(a.by), 3, 0.9f, 0.26f);
        }

        void QbMateRaiseShow(QbLook a, SkillFxEvent e)
        {
            Vector3 at = Kit.FloorUnder(e.at, 0.7f);
            QbCrack(at, 2.2f, 2.8f, QueenGoldOf(a.by));
            QbRubble(at, Vector3.up, 20, 6f, 2f, 0.7f);
            QbSound("QbRise", a.by, 1f);
        }

        void QbMateFallShow(QbLook a) => QbSound("QbCreak", a.by, 1f);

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
            HitStop(7f * Frame);
            Shake(0.75f, 0.75f);
            // The hard frames of the ultimates (PawnRushSkillFx.Impact.cs): all of them for her, one red one for those under it, a soft one for
            // whoever sees it from farther off; one soft frame for all with ReduceFlash.
            if (!hush) UltFrames(ImpactSeq.Blow, foot + a.dir * (reach * 0.5f) + Vector3.up * 0.5f, new UltShow { by = a.by }, a.stage.under);
            a.stage.under.Clear();
            QbWord(Loc.T("체크메이트!"), foot + a.dir * (reach * 0.45f) + Vector3.up * 2.4f, 0.95f, Color.Lerp(gold, light, 0.35f), 1.9f, 0.5f, 2.4f, -4f);
            QbSoundAt("QbBoom", foot + a.dir * (reach * 0.5f), 1f);
            QbMateSound(a, foot + a.dir * (reach * 0.5f));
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

        void QbOverShow(QbLook a)
        {
            if (a.what == M.MateDown) return;
            // Back into the light it came out of.
            for (int i = 0; i < 7; i++) MoteBurst(a.grip + a.Along * (T.Tip * a.drawn * i / 6f), 3, QueenGoldOf(a.by), 0.12f, 0.6f, 0.5f, 0.6f, 0.06f);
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
            var by = a.by;
            var s = a.stage;
            Color gold = QueenGoldOf(by), light = QueenLightOf(by);
            Vector3 feet = FloorUnder(by);
            switch (a.what)
            {
                case M.FileWind:
                {
                    float k = QbAt(t, 0.34f, T.FileWind);
                    s.glow = 0.25f + 1.5f * k;
                    if (s.Beat(0, t >= 0.34f))
                    {
                        // The point comes down behind her: 깡.
                        Vector3 floor = Kit.FloorUnder(a.Tip, 0.8f);
                        SparkBurst(floor + Vector3.up * 0.05f, 30, gold, Vector3.up - a.dir * 0.4f, 60f, 3f, 9f, 0.5f, 0.06f);
                        RealThud(floor, 0.8f, 4, 0.35f, 10);
                        QbCrack(floor, 0.7f, 2f, gold);
                        RealLight(floor + Vector3.up * 0.3f, 4f, 0.3f, 4f, light);
                        Shake(0.12f, 0.18f);
                        QbSound("QbClang", by, 1f, 0.8f);
                        QbSound("QbDrag", by, 0.8f, 0.8f, 0.05f);
                        var me = a;
                        QbScar(() => me.live && me.what == M.FileWind && QbTipOnFloor(me, 0.2f, out var f) ? f : (Vector3?)null, 0.6f, 0.13f, 2f, new Color(1f, 0.55f, 0.2f));
                    }
                    if (t > 0.36f && QbTipOnFloor(a, 0.25f, out var tip))
                    {
                        SparkBurst(tip + Vector3.up * 0.03f, 2 + (int)(3f * k), Color.Lerp(gold, Color.white, 0.2f), Vector3.up + a.Along * 0.6f, 42f, 2f, 6f + 3f * k, 0.4f, 0.05f);
                        if (s.Every(t, 0.06f)) RealPuff(tip, ToneDust, 1, 0.3f, 0.3f, 0.5f, 0.5f);
                    }
                    // The floor's grit drawn up to her, light rising off it.
                    if (s.EveryB(t, 0.045f))
                    {
                        Vector3 round = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward * Random.Range(0.7f, 1.7f);
                        if (k > 0f) GritIn(feet + round + Vector3.up * 0.03f, by, FloorColor(feet), 0.35f);
                        MoteBurst(feet + round * 0.6f, 1, gold, 0.1f, 1.6f + 1.5f * k, 0.2f, 0.6f, 0.06f);
                    }
                    s.Lamp(ChestOf(by) + Vector3.up * 0.4f, 0.8f + 2.6f * k, 3f + 1.5f * k);
                    if (t < 0.36f && t > 0.14f) s.Swing(s.swing, a.grip, Vector3.Cross(Vector3.up, a.Along).normalized, a.Along, 70f * QbAt(t, 0.14f, 0.3f), T.Tip * 1.02f, 0.8f * (1f - QbAt(t, 0.3f, 0.36f)));
                    else s.NoSwing();
                    break;
                }
                case M.FileGo:
                {
                    s.glow = 2f;
                    float on = QbAt(t, 0.02f, 0.14f);
                    if (t < 0.24f) s.Swing(s.swing, feet + Vector3.up * 0.3f, Vector3.down, Flat(a.Along).normalized, 150f * QbAt(t, 0f, 0.16f), T.Tip * 1.04f, 1f - QbAt(t, 0.12f, 0.24f));
                    else s.NoSwing();
                    QbWave(a, feet + a.dir * 0.42f, a.dir, 1.05f + 0.05f * Mathf.Sin(t * 57f), 0.95f + 0.12f * Mathf.Sin(t * 41f), on);
                    Vector3 right = Vector3.Cross(Vector3.up, a.dir);
                    for (int i = 0; i < 3; i++)
                    {
                        Vector3 at = a.grip + a.Along * Random.Range(1.1f, T.Tip), floor = Kit.FloorUnder(at, 0.5f);
                        SparkBurst(floor + Vector3.up * 0.04f, 2, Color.Lerp(gold, Color.white, 0.25f), Vector3.up * 0.7f - a.dir + right * Random.Range(-0.5f, 0.5f), 30f, 3f, 11f, 0.45f, 0.055f);
                    }
                    if (s.Every(t, 0.035f))
                        for (int side = -1; side <= 1; side += 2)
                        {
                            RealPuff(feet + right * side * 1.05f + a.dir * 0.2f, ToneDust, 2, 0.55f, 0.5f, 0.55f, 0.55f, right * side * 0.8f - a.dir * 0.5f, 0.75f, 0.5f);
                            if (Random.value < 0.6f) QbRubble(feet + right * side + a.dir * 0.4f, right * side * 0.7f + Vector3.up - a.dir * 0.3f, 1, 5f, 1.8f);
                        }
                    if (s.EveryB(t, 0.05f)) RealGhost(by, 0.4f, 0.22f, -a.dir);
                    s.Lamp(feet + a.dir * 1.1f + Vector3.up * 0.6f, 4.5f, 5f);
                    break;
                }
                case M.FileEnd:
                {
                    s.NoSwing();
                    // The wave runs on without her, and breaks.
                    float k = QbAt(t, 0f, 0.32f);
                    QbWave(a, feet + a.dir * (0.42f + 2.4f * Kit.EaseOut(k)), a.dir, 1.05f + 0.5f * k, 0.95f * (1f - 0.6f * k), 1f - k);
                    s.glow = Mathf.Lerp(1.6f, 0.7f, QbAt(t, 0f, 0.5f));
                    s.Lamp(feet + a.dir + Vector3.up * 0.6f, 3f * (1f - QbAt(t, 0f, 0.6f)) + 0.6f, 4f);
                    QbIdle(a, t, feet);
                    break;
                }
                case M.ScoopWind:
                    s.NoCrest();
                    s.glow = 1.2f + 1.2f * QbAt(t, 0f, T.ScoopWind);
                    s.Lamp(a.grip + a.Along * 1f, 3f, 3.5f);
                    if (QbTipOnFloor(a, 0.25f, out var edge)) SparkBurst(edge + Vector3.up * 0.03f, 3, gold, Vector3.up, 60f, 2f, 6f, 0.4f, 0.05f);
                    break;
                case M.Scoop:
                {
                    s.glow = t < 0.35f ? 2.4f : 0.8f;
                    if (s.Beat(0, t >= T.ScoopAt * 0.75f)) QbScoopBurst(a);
                    // A wheel of light over her, floor to back.
                    float swept = Keys(t, 0f, 0f, 0.05f, 13f, 0.17f, 105f, 0.25f, 161f, 0.4f, 170f), power = QbAt(t, 0.02f, 0.06f) * (1f - QbAt(t, 0.2f, 0.46f));
                    if (t < 0.46f) s.Swing(s.swing, a.grip, -(a.blade * Vector3.right), a.Along, swept, T.Tip * 1.06f, power, 0.12f);
                    else s.NoSwing();
                    for (int i = 0; i < 2; i++)
                        RealArc(s.wind[i], a.grip, Quaternion.AngleAxis(swept * 0.5f, a.blade * Vector3.right) * a.Along, -(a.blade * Vector3.right), T.Tip * (0.75f + 0.45f * i), swept * 0.5f, 0.22f, 0.32f * power, true);
                    s.Lamp(a.Tip, 5f * power + 0.6f, 5f);
                    QbIdle(a, t, feet);
                    break;
                }
                case M.SpinWind:
                    s.glow = 1f + 1.6f * QbAt(t, 0f, T.SpinWind);
                    s.Swing(s.swing, a.grip, Vector3.up, Flat(a.Along).normalized, 40f * QbAt(t, 0.12f, T.SpinWind), T.Tip, 0.6f * QbAt(t, 0.12f, T.SpinWind));
                    s.Lamp(a.grip + a.Along, 2.5f, 4f);
                    break;
                case M.SpinGo:
                case M.SpinEnd:
                {
                    bool goes = a.what == M.SpinGo;
                    float turned = goes ? T.SpinAngle(a.spin) : 720f, power = goes ? QbAt(a.spin, 0f, 0.12f) : 1f - QbAt(t, 0f, 0.3f);
                    float reach = T.SpinReach * 1.02f;
                    Vector3 blade = FlatDirOr(Flat(a.Along)), c = new Vector3(feet.x, a.grip.y + 0.02f, feet.z);
                    s.glow = goes ? 2.4f : 0.8f;
                    if (power > 0.01f)
                    {
                        s.Swing(s.swing, c, Vector3.up, blade, Mathf.Min(turned, 265f), reach, power, 0.25f);
                        // A second, lower and wider round of it, half a round behind.
                        s.Swing(s.back, c + Vector3.down * 0.22f, Vector3.up, Quaternion.Euler(0f, -120f, 0f) * blade, Mathf.Min(turned, 190f), reach * 0.86f, 0.5f * power, 0.4f);
                        for (int i = 0; i < 3; i++)
                            RealArc(s.wind[i], c + Vector3.up * (0.75f - 0.45f * i), Quaternion.Euler(0f, -70f - 97f * i, 0f) * blade, Vector3.up, reach * (0.8f + 0.18f * i), 62f, 0.20f, 0.30f * power, true);
                    }
                    else s.NoSwing();
                    s.Lamp(c + blade * 1.3f, 4f * power + 0.5f, 5f);
                    if (!goes)
                    {
                        if (QbTipOnFloor(a, 0.25f, out var drag) && t < 0.5f) SparkBurst(drag + Vector3.up * 0.03f, 4, gold, Vector3.up + Vector3.Cross(Vector3.up, blade), 40f, 2f, 8f, 0.4f, 0.05f);
                        QbIdle(a, t, feet);
                        break;
                    }
                    // The air she stirs up: dust running round with it, chips off the floor.
                    if (s.Every(a.spin, 0.04f))
                    {
                        Vector3 at = Kit.FloorUnder(feet + blade * reach * Random.Range(0.55f, 0.95f), 0.6f);
                        RealPuff(at, ToneDust, 2, 0.6f, 0.45f, 0.6f, 0.5f, Vector3.Cross(Vector3.up, blade) * 1.4f, 0.75f, 0.42f);
                        if (Random.value < 0.35f) QbRubble(at, Vector3.Cross(Vector3.up, blade) + Vector3.up * 0.7f, 2, 5f, 1.5f);
                    }
                    if (Random.value < 0.6f) SparkBurst(c + blade * reach, 1, gold, Vector3.Cross(Vector3.up, blade), 18f, 5f, 11f, 0.3f, 0.05f);
                    // Whoosh, whoosh: once a round.
                    int round = Mathf.FloorToInt(turned / 360f);
                    if (s.EveryB(round, 1f)) QbSound("QbWhirl", by, 0.75f, 0.92f + 0.08f * (round % 3));
                    break;
                }
                case M.ThrowWind:
                {
                    float u = QbAt(t, 0f, T.ThrowWind);
                    Vector3 blade = FlatDirOr(Flat(a.Along)), c = new Vector3(feet.x, a.grip.y, feet.z);
                    s.glow = 1f + 2f * u;
                    s.Swing(s.swing, c, Vector3.up, blade, 290f * Mathf.Pow(u, 1.8f), T.SpinReach * 1.05f, Mathf.Clamp01(u * 1.6f), 0.25f);
                    s.Lamp(c + blade, 1.5f + 3.5f * u, 5f);
                    if (s.Every(t, 0.045f)) RealPuff(Kit.FloorUnder(feet + blade * 1.5f, 0.6f), ToneDust, 2, 0.5f, 0.4f, 0.5f, 0.5f, Vector3.Cross(Vector3.up, blade), 0.75f, 0.42f);
                    break;
                }
                case M.Throw:
                {
                    // A saw of light over the floor.
                    s.glow = 2.6f;
                    Vector3 along = a.Along, c = a.grip + along * 0.55f, floor = new Vector3(c.x, s.flyFloor, c.z);
                    s.Swing(s.swing, c, Vector3.up, FlatDirOr(Flat(along)), Mathf.Min(T.FlyAngle(t) + 60f, 230f), 1.44f, 1f, 0.1f);
                    s.Swing(s.back, c, Vector3.up, -FlatDirOr(Flat(along)), Mathf.Min(T.FlyAngle(t) + 40f, 170f), 1.02f, 0.75f, 0.1f);
                    for (int i = 0; i < 3; i++)
                        RealArc(s.wind[i], c + Vector3.up * (0.25f - 0.2f * i), Quaternion.Euler(0f, t * 700f + 120f * i, 0f) * Vector3.forward, Vector3.up, 1.3f + 0.2f * i, 55f, 0.18f, 0.3f, true);
                    s.Lamp(c + Vector3.up * 0.3f, 5f, 5f);
                    if (s.Every(t, 0.028f))
                    {
                        RealPuff(floor, ToneDust, 1, 0.6f, 0.34f, 0.5f, 0.35f, -a.dir * 0.4f, 0.75f, 0.4f);
                        QbRubble(floor, Vector3.up - a.dir * 0.5f, 1, 5f, 1.7f);
                    }
                    SparkBurst(c + Flat(along).normalized * 1.3f, 2, gold, Vector3.Cross(Vector3.up, along), 20f, 4f, 10f, 0.35f, 0.05f);
                    if (s.EveryB(t, 0.17f)) QbSoundAt("QbWhirl", c, 0.8f, 1.25f);
                    break;
                }
                case M.Stuck:
                    s.NoSwing();
                    s.glow = 0.5f + 0.35f * Mathf.Sin(t * 7f);
                    s.Lamp(a.point + Vector3.up * 0.8f, 1.6f + 0.6f * Mathf.Sin(t * 7f), 4f);
                    if (s.Every(t, 0.12f)) MoteBurst(a.point + Vector3.up * 0.1f, 1, gold, 0.4f, 1.2f, 0.2f, 0.8f, 0.05f);
                    if (t > 0.25f && s.EveryC(t, 0.7f)) QbHungCry(a);
                    break;
                case M.MateRun:
                    s.glow = 1f + 0.6f * Mathf.Sin(t * 14f);
                    s.Lamp(a.point + Vector3.up * 0.9f, 2.6f, 4.5f);
                    if (s.Every(t, 0.06f)) RealGhost(by, 0.3f, 0.2f, -a.dir);
                    if (s.EveryB(t, 0.1f)) RealPuff(feet, ToneDust, 1, 0.35f, 0.32f, 0.45f, 0.5f, -a.dir);
                    if (s.EveryC(t, 0.7f)) QbHungCry(a);
                    break;
                case M.MateRaise: QbRaiseStep(a, t, feet); break;
                case M.MateFall: QbFallStep(a, t); break;
                case M.MateDown:
                {
                    s.lane.Hide();
                    s.laneLine.Hide();
                    float k = QbAt(t, 0f, 0.22f);
                    s.Swing(s.sweep, a.point, Vector3.Cross(Vector3.up, a.dir), a.Along, 80f * (1f - 0.7f * k), T.MateLong * 1.03f, (1f - k) * (1f - k), 0.1f);
                    s.glow = t < 0.45f ? 1.2f : 3f;
                    s.Lamp(a.point + a.dir * T.MateLong * 0.5f + Vector3.up * 1.5f, 5f * (1f - QbAt(t, 0f, 0.8f)), 10f);
                    if (t > 0.42f && t < 0.85f)
                        for (int i = 0; i < 4; i++) MoteBurst(a.grip + a.Along * Random.Range(-1f, T.Tip * a.drawn), 1, gold, 0.5f, 1.4f, 0.7f, 0.9f, 0.1f);
                    break;
                }
            }
        }

        /// <summary>Between two steps: the sword still alive in her hands - the key plays the next one now.</summary>
        void QbIdle(QbLook a, float t, Vector3 feet)
        {
            var s = a.stage;
            if (!a.by.QueenBladeReady) return;
            s.glow = 1.1f + 0.7f * Mathf.Sin(t * 11f);
            if (s.EveryB(t, 0.07f)) MoteBurst(feet + Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward * 0.5f, 1, QueenGoldOf(a.by), 0.1f, 1.8f, 0.2f, 0.6f, 0.055f);
            if (a.by.HorizontalSpeed > 0.6f && QbTipOnFloor(a, 0.2f, out var tip)) SparkBurst(tip + Vector3.up * 0.03f, 1, QueenGoldOf(a.by), Vector3.up - a.by.Facing, 40f, 1.5f, 5f, 0.35f, 0.045f);
        }

        /// <summary>Out of the floor and up: light under it, the tower set down before her.</summary>
        void QbRaiseStep(QbLook a, float t, Vector3 feet)
        {
            var s = a.stage;
            Color gold = QueenGoldOf(a.by), light = QueenLightOf(a.by);
            Vector3 foot = a.by.PlanPoint;
            s.glow = 2.4f;
            QbDarken(a, 0.62f * QbAt(t, 0.12f, 0.6f));
            if (s.Beat(0, t >= 0.15f))
            {
                QbShock(a.point, 3f, light, 0.45f, 1.2f);
                RealFlash(a.point + Vector3.up * 0.8f, 2.2f);
                RealLight(a.point + Vector3.up, 10f, 0.5f, 8f, light);
                SparkBurst(a.point + Vector3.up * 0.1f, 40, gold, Vector3.up, 25f, 6f, 15f, 0.7f, 0.065f);
                Shake(0.25f, 0.3f);
            }
            if (t > 0.15f && t < 0.62f)
            {
                MoteBurst(foot + Vector3.up * 0.2f, 3, gold, 0.8f, 5f, 0.6f, 0.9f, 0.09f);
                if (s.Every(t, 0.05f)) RealPuff(foot, ToneDust, 2, 0.7f, 0.5f, 0.6f, 0.6f);
            }
            if (s.Beat(1, t >= 0.61f))
            {
                // Her crown's end on the floor, all of its weight on it.
                QbCrack(foot, 1.7f, 2.2f, gold);
                QbShock(foot, 3.6f, light, 0.5f, 1.3f);
                RealThud(foot, 2.6f, 4, 0.42f, 20);
                QbRubble(foot, Vector3.up, 18, 6f, 2.2f, 0.9f);
                HitStop(3f * Frame);
                Shake(0.38f, 0.4f);
                QbSoundAt("QbStuck", foot, 1f, 0.8f);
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
            float u = t / Mathf.Max(0.2f, a.size), lean = T.MateTilt(u);
            s.glow = 1.6f + 1.4f * u;
            QbDarken(a, 0.62f + 0.14f * u);
            s.Lamp(a.grip + a.Along * T.MateLong * 0.5f, 5f, 10f);
            // Its shadow lies there before it does, darker and darker.
            QbLane(a, a.point, a.dir, Mathf.Lerp(0.45f, 0.9f, u), 0.45f + 0.55f * Mathf.Abs(Mathf.Sin(t * Mathf.Lerp(7f, 20f, u))));
            float power = QbAt(lean, 9f, 40f);
            s.Swing(s.sweep, a.point, Vector3.Cross(Vector3.up, a.dir), a.Along, Mathf.Min(lean, 62f), T.MateLong * 1.03f, power, 0.1f);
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

        void QbHungCry(QbLook a)
        {
            var hung = a.stage.hung;
            hung.RemoveAll(p => p == null);
            if (hung.Count > 0) QbCry(hung[a.stage.cries % hung.Count], 4, a.stage.cries++, 0f, 0.5f, 1.2f);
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
                if (along < 0f || along > T.MateLong + 0.5f || Mathf.Abs(Vector3.Dot(off, right)) > T.MateHalf + 0.5f || Mathf.Abs(off.y) > 1.6f) continue;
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

        /// <summary>The first rough set: clips the game already has, laid over one another. Her calls (QueenBladeSfx) are her own.</summary>
        static readonly Dictionary<string, QbVoice[]> QbVoices = new Dictionary<string, QbVoice[]>
        {
            { "QbDraw", new[] { new QbVoice("Loading/SwordPick/Sound/SwordOpen", 0.5f), new QbVoice("SwordFightSkillSfx/BishopDraw", 0.4f, 0.8f) } },
            { "QbClang", new[] { new QbVoice("Loading/SwordPick/Sound/SwordClash", 0.55f), new QbVoice("RoyalWardrobeSfx/RwIronHit", 0.5f, 1.1f) } },
            { "QbDrag", new[] { new QbVoice("SwordFightUltSfx/RookUltStand", 1f, 1.3f), new QbVoice("PawnRushSkillRealSfx/KnScrape", 0.5f, 0.7f), new QbVoice("RoyalObservatorySfx/RoIrisScrape", 0.35f, 0.8f) } },
            { "QbCharge", new[] { new QbVoice("PawnRushHallSfx/HallHammerWhoosh", 0.8f, 1.1f), new QbVoice("SwordFightUltSfx/QueenUltRise", 1f, 1.1f) } },
            { "QbStop", new[] { new QbVoice("PawnRushSkillRealSfx/RkCrash", 0.9f), new QbVoice("SwordFightSkillSfx/RookSlam", 0.35f, 0.9f) } },
            { "QbSwing", new[] { new QbVoice("PawnRushHallSfx/HallHammerWhoosh", 0.8f, 1.2f), new QbVoice("SwordFightSkillSfx/SwingRook", 1f, 0.9f) } },
            { "QbWhirl", new[] { new QbVoice("PawnRushHallSfx/HallHammerWhoosh", 0.65f, 1.45f), new QbVoice("SwordFightSkillSfx/SwingRook", 0.6f) } },
            { "QbThrow", new[] { new QbVoice("SwordFightSkillSfx/SwingRook", 1f, 0.75f), new QbVoice("Loading/SwordPick/Sound/SwordOpen", 0.35f, 1.2f) } },
            { "QbStuck", new[] { new QbVoice("SwordFightSkillSfx/RookSlam", 0.6f, 0.8f), new QbVoice("RoyalWardrobeSfx/RwIronHit", 0.7f, 0.8f), new QbVoice("Loading/SwordPick/Sound/SwordClash", 0.4f, 0.8f) } },
            { "QbRise", new[] { new QbVoice("SwordFightUltSfx/QueenUltRise", 1f, 0.8f), new QbVoice("Loading/SwordPick/Sound/SwordOpen", 0.5f, 0.7f) } },
            { "QbCreak", new[] { new QbVoice("RoyalWardrobeSfx/RwTrunkCreak", 0.8f, 0.75f) } },
            { "QbBoom", new[] { new QbVoice("SwordFightSkillSfx/RookCollapse", 0.9f, 0.7f), new QbVoice("SwordFightUltSfx/QueenUltImpact", 1f, 0.8f), new QbVoice("PawnRushSkillRealSfx/RkCrash", 1f, 0.7f), new QbVoice("RoyalObservatorySfx/RoMeteorImpact", 0.6f, 0.7f) } },
        };

        const string QbFolder = "QueenBladeSfx/";
        /// <summary>Her "체크!", from the lowest to the highest.</summary>
        const int QbCalls = 5;
        readonly Dictionary<string, AudioClip> qbClips = new Dictionary<string, AudioClip>();
        float qbCalledAt = -9f;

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

        /// <summary>Her "체크!": all hear it, wherever they are; the more hits, the higher she cries it.</summary>
        void QbCheckSound(QbLook a, int n, Vector3 at, bool pin)
        {
            float heard = S3Heard(at);
            SkSay("FeelHit", (pin ? 0.6f : 0.8f) * heard, 1f + 0.04f * Mathf.Min(n, 12));
            if (Mathf.Abs(RealClock - qbCalledAt) < 0.09f) return;   // (several at the very same moment: one cry)
            qbCalledAt = RealClock;
            int take = Mathf.Clamp(n - 1, 0, QbCalls - 1);
            QbPlay(QbFolder + "QbCheck" + take, 0.85f * Mathf.Max(0.5f, heard), 1f + 0.025f * Mathf.Clamp(n - QbCalls, 0, 10), 0f);
        }

        void QbMateSound(QbLook a, Vector3 at) => QbPlay(QbFolder + "QbCheckmate", Mathf.Max(0.6f, S3Heard(at)), 1f, 0.12f);

        // ---------------------------------------------------------------- what the struck ones shout

        static readonly string[][] QbCries =
        {
            new string[0],
            new[] { "으악!", "밀지 마!", "어어어?!", "나 끼었어!", "저 칼 뭐야?!" },
            new[] { "으아아악~!", "엄마야!", "나 난다~!", "너무 높아!" },
            new[] { "억!", "또 나야?!", "그만 돌아!", "어지러워~" },
            new[] { "내려 줘~!", "나 빨래 아니야!", "흔들지 마!", "대롱대롱..." },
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
