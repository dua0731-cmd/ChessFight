using System;
using System.Collections.Generic;
using ChessFight.Game;
using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;
using Kit = ChessFight.RagdollLab.SkillInkKit;
using Random = UnityEngine.Random;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// R1251: the look and sound of dy's three results of 2026-12-30 21:38 (rules: RagdollPawn.PrayerMore.cs). 제네시스: the day goes dark,
    /// a golden bishop spreads great wings of light in the sky, a ring of light opens high over a place, fills and swells down like a
    /// bowl, and out of it a thick white pillar with golden edges slams onto the floor in a white spray - after dy's own picture of a
    /// bishop's great spell in another game (2026-12-31 05:22), in this game's own shapes: the winged one is a chess piece. No stained
    /// glass (dy 05:18: "왜 스테인드 글라스 컨셉은 넣은 건지 모르겠어"). 십일조: a winged offering bag over every enemy that fills with his coins, which
    /// rain on the bishop's team. 딸랑이 종: a brass hand bell.
    /// </summary>
    public sealed partial class PawnRushSkillFx
    {
        // ---------------------------------------------------------------- 제네시스

        const string GenGold = "#FFAE1F", GenLemon = "#FFE98A", GenPale = "#FFF6CF";
        // A pillar's three walls of light, one in the other (soft at their edges, streaming down), what it throws up, its marks on the
        // floor and its bowl in the sky: each part's own colour and strength are painted on it every frame (PrGlowOn).
        Material genEdge, genBody, genCore, genPlain, genLines, genPool, genBowl;
        Material genRim, genQuill, genQuillEdge, genGoldBody;
        MaterialPropertyBlock genBlock;
        Texture2D genTexLines;

        void PrGenesisLight()
        {
            if (genCore != null) return;
            PrAltarPictures();
            genEdge = Glow(PrWhite, opacity: 1f, noise: 0.45f, noiseST: new Vector4(4f, 2.2f, 0f, 1.7f), rim: -1f, rimPower: 0.6f);
            genBody = Glow(PrWhite, opacity: 1f, noise: 0.4f, noiseST: new Vector4(3f, 1.7f, 0.05f, 2.1f), rim: -1f, rimPower: 1.5f);
            genCore = Glow(PrWhite, opacity: 1f, noise: 0.3f, noiseST: new Vector4(3f, 1.7f, 0f, 2.4f), rim: -1f, rimPower: 2.6f);
            genPlain = Glow(PrWhite, opacity: 1f);
            genBowl = Glow(PrWhite, opacity: 1f, rim: -0.75f, rimPower: 1.3f);
            // A thin line round the place, and a breath of light within it.
            genTexLines = Tex(256, 256, TextureWrapMode.Clamp, (u, v) =>
            {
                float r = Radius(u, v);
                return White(Mathf.Clamp01(Mathf.Exp(-Sq((r - 0.93f) / 0.014f)) + 0.3f * Mathf.Exp(-Sq((r - 0.84f) / 0.008f)) + (r < 0.93f ? 0.2f * r * r * r : 0f)));
            });
            genLines = Glow(genTexLines, opacity: 0.6f);
            genPool = Glow(texSoft);
            foreach (var (m, q) in new[] { (genBowl, 3004), (genLines, 3005), (genPool, 3005), (genEdge, 3006), (genBody, 3008), (genCore, 3010), (genPlain, 3012) }) m.renderQueue = q;
            Material Solid(string hex, float bright) { var m = LitMaterials.NewUnlit(Hex(hex) * bright); m.SetFloat("_Cull", 0f); m.hideFlags = HideFlags.HideAndDontSave; return m; }
            genRim = Solid(GenPale, 1.1f);
            genQuill = Solid("#FFF1C4", 0.96f);
            genQuillEdge = Solid("#F0982A", 0.9f);
            genGoldBody = PrM("#FFBE3A", 0.72f, 0.35f, 0.55f);
        }

        static Texture2D PrWhite => Texture2D.whiteTexture;

        /// <summary>A part made of light, painted for this frame: <paramref name="k"/> of it is there; <paramref name="cover"/>: how much of what is
        /// behind it goes under (0: only light on top).</summary>
        void PrGlowOn(Renderer r, Color c, float k, float cover = 1f)
        {
            if (genBlock == null) genBlock = new MaterialPropertyBlock();
            bool on = k > 0.004f;
            if (r.enabled != on) r.enabled = on;
            if (!on) return;
            genBlock.SetColor("_Color", new Color(c.r * k, c.g * k, c.b * k, k));
            genBlock.SetFloat("_Opacity", cover);
            r.SetPropertyBlock(genBlock);
        }

        /// <summary>A pillar right before the eye, or between it and the piece it looks after, is seen through: all light at 1.</summary>
        float PrSeenThrough(Vector3 at, float r)
        {
            var cam = ViewCamera;
            if (cam == null) return 1f;
            Vector3 to = at - cam.transform.position;
            to.y = 0f;
            float k = Mathf.Clamp01((to.magnitude - r * 1.1f) / (r * 1.7f));
            var me = Viewer;
            if (me != null && me.bodies != null)
            {
                Vector3 mine = PrAt(me, BodyId.Hips) - cam.transform.position;
                mine.y = 0f;
                float far = mine.magnitude, along = far > 0.1f ? Vector3.Dot(to, mine / far) : 0f;
                if (far < 14f && along > 0f && along < far) k = Mathf.Min(k, Mathf.Clamp01(((to - mine / far * along).magnitude - r * 0.45f) / (r * 0.9f)));
            }
            return Mathf.Lerp(0.08f, 1f, Mathf.SmoothStep(0f, 1f, k));
        }

        /// <summary>How high the sky is over a place: under a roof the window hangs just below it.</summary>
        static float PrSkyOver(Vector3 at, float most)
        {
            float high = most;
            foreach (var h in Physics.RaycastAll(at + Vector3.up * 2f, Vector3.up, most, ~0, QueryTriggerInteraction.Ignore))
            {
                if (RagdollPawn.ColliderOwner.ContainsKey(h.collider)) continue;
                var rb = h.collider.attachedRigidbody;
                if (rb != null && !rb.isKinematic) continue;
                high = Mathf.Min(high, h.distance + 1.7f);
            }
            return Mathf.Max(4.5f, high);
        }

        /// <summary>A flat mark laid on a slope or a stair: how it tilts.</summary>
        static Quaternion PrTilt(Vector3 at, float r)
        {
            float H(float x, float z) => Kit.FloorUnder(at + V(x, 0f, z), 1f, out var f) && Mathf.Abs(f.y - at.y) < r * 0.9f ? f.y : at.y;
            Vector3 up = Vector3.Cross(V(0f, H(0f, r) - H(0f, -r), 2f * r), V(2f * r, H(r, 0f) - H(-r, 0f), 0f)).normalized;
            return up.y < 0.6f ? Quaternion.identity : Quaternion.FromToRotation(Vector3.up, up);
        }

        // ---- the shapes

        static Mesh PrLightBowl => PrLathe("genesis bowl", 32, 0f, -0.52f, 0.3f, -0.505f, 0.55f, -0.455f, 0.75f, -0.36f, 0.89f, -0.23f, 0.97f, -0.1f, 1f, 0f);
        static Mesh PrQuill => PrPlate("light quill", 0.02f, -0.12f, 0f, 0.12f, 0f, 0.4f, 0.16f, 0.5f, 0.42f, 0.4f, 0.74f, 0.1f, 1f, -0.12f, 0.95f, -0.32f, 0.7f, -0.4f, 0.4f, -0.3f, 0.14f);

        /// <summary>A pillar's wall: radius 1, height 1, spread a little at the floor and where it leaves its ring.</summary>
        static Mesh PrTube => PrMesh("genesis tube", () =>
        {
            const int N = 32;
            float[] y = { 0f, 0.01f, 0.03f, 0.25f, 0.5f, 0.92f, 1f }, r = { 1.1f, 1.04f, 1.01f, 1f, 0.99f, 1f, 1.1f };
            var v = new List<Vector3>();
            var uv = new List<Vector2>();
            var tri = new List<int>();
            for (int k = 0; k < y.Length; k++)
                for (int i = 0; i <= N; i++)
                {
                    float a = i * Mathf.PI * 2f / N;
                    v.Add(V(Mathf.Cos(a) * r[k], y[k], Mathf.Sin(a) * r[k]));
                    uv.Add(new Vector2(2f * i / N, 0.13f * y[k]));
                    if (k == 0 || i == 0) continue;
                    int c = v.Count - 1, below = c - N - 1;
                    tri.AddRange(new[] { below - 1, c - 1, below, below, c - 1, c });
                }
            var m = new Mesh();
            m.SetVertices(v);
            m.SetUVs(0, uv);
            m.SetTriangles(tri, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        });

        /// <summary>What a pillar throws up where it strikes: rows of fine white feathers bending outward, about a foot of radius 1; they
        /// go out toward their tips.</summary>
        static Mesh PrSpray => PrMesh("genesis spray", () =>
        {
            var rnd = new System.Random(5);
            float R(float a, float b) => a + (b - a) * (float)rnd.NextDouble();
            var v = new List<Vector3>();
            var c = new List<Color>();
            var tri = new List<int>();
            for (int row = 0; row < 4; row++)
            {
                int n = 26 + 6 * row;
                for (int i = 0; i < n; i++)
                {
                    const int S = 5;
                    float tall = (1.1f - 0.2f * row) * R(0.45f, 1.25f), lean = (9f + 15f * row) * R(0.7f, 1.4f), half = R(0.018f, 0.04f);
                    var turn = E(0f, (i + R(-0.45f, 0.45f)) * 360f / n, 0f);
                    Vector3 p = turn * V(0f, -0.03f, 0.9f + 0.06f * row), side = turn * Vector3.right;
                    for (int k = 0; k <= S; k++)
                    {
                        float x = k / (float)S, w = half * 2.1f * Mathf.Sqrt(x + 0.01f) * (1f - x);
                        v.Add(p - side * w);
                        v.Add(p + side * w);
                        var a = new Color(1f, Mathf.Lerp(1f, 0.93f, x), Mathf.Lerp(1f, 0.62f, x), Mathf.Clamp01(1.25f * (1f - x)));
                        c.Add(a);
                        c.Add(a);
                        p += turn * E(lean * (0.5f + 1.5f * x), 0f, 0f) * Vector3.up * (tall / S);
                        if (k == 0) continue;
                        int o = v.Count - 4;
                        tri.AddRange(new[] { o, o + 2, o + 1, o + 1, o + 2, o + 3 });
                    }
                }
            }
            return PrLightMesh(v, c, tri);
        });

        /// <summary>Lances of light that come down about a pillar: thin, pointed at both ends, of all lengths; radius 1, height 1.</summary>
        static Mesh PrLances => PrMesh("genesis lances", () =>
        {
            var rnd = new System.Random(11);
            float R(float a, float b) => a + (b - a) * (float)rnd.NextDouble();
            var v = new List<Vector3>();
            var c = new List<Color>();
            var tri = new List<int>();
            for (int i = 0; i < 16; i++)
            {
                float turn = (i + R(-0.3f, 0.3f)) * Mathf.PI / 8f, far = R(1.12f, 1.75f), foot = R(0f, 0.45f), tall = R(0.22f, 0.5f), half = R(0.018f, 0.045f);
                Vector3 at = V(Mathf.Cos(turn) * far, foot, Mathf.Sin(turn) * far);
                for (int side = 0; side < 2; side++)
                {
                    Vector3 w = (side == 0 ? Vector3.right : Vector3.forward) * half;
                    int o = v.Count;
                    v.AddRange(new[] { at, at + V(0f, tall * 0.2f, 0f) - w, at + V(0f, tall * 0.2f, 0f) + w, at + V(0f, tall, 0f) });
                    c.AddRange(new[] { Color.white, Color.white, Color.white, new Color(1f, 0.9f, 0.5f, 0f) });
                    tri.AddRange(new[] { o, o + 1, o + 2, o + 1, o + 3, o + 2 });
                }
            }
            return PrLightMesh(v, c, tri);
        });

        static Mesh PrLightMesh(List<Vector3> v, List<Color> c, List<int> tri)
        {
            var m = new Mesh();
            m.SetVertices(v);
            m.SetColors(c);
            m.SetTriangles(tri, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        // ---- the one in the sky

        /// <summary>A golden bishop, the chess piece, 1.23 high, its foot at 0, with two great wings of light. Each quill turns by itself:
        /// folded up about the head at first, then spread like a fan.</summary>
        sealed class PrHerald
        {
            public Transform root, wingL, wingR, halo, glory;
            public readonly List<(Transform q, float side, float x, bool small)> quills = new List<(Transform, float, float, bool)>();
        }

        PrHerald PrMakeHerald(Transform parent)
        {
            PrGenesisLight();
            var h = new PrHerald { root = PrGroup(parent, "herald") };
            PrPart(h.root, PrLathe("light bishop", 30, 0.34f, 0f, 0.36f, 0.04f, 0.34f, 0.1f, 0.27f, 0.14f, 0.25f, 0.2f, 0.17f, 0.3f, 0.13f, 0.5f, 0.115f, 0.62f, 0.2f, 0.66f, 0.2f, 0.69f, 0.13f, 0.72f, 0.17f, 0.8f, 0.19f, 0.88f, 0.17f, 0.98f, 0.1f, 1.08f, 0.035f, 1.14f, 0.055f, 1.17f, 0.05f, 1.21f, 0f, 1.23f), genGoldBody, Vector3.zero, Vector3.one, null, false);
            PrPart(h.root, PrBox(0.035f, 0.26f, 0.42f, 0.01f), genRim, V(0.06f, 0.95f, 0f), Vector3.one, E(0f, 0f, -32f), false);
            foreach (var (y, r) in new[] { (0.05f, 0.37f), (0.675f, 0.215f) }) PrPart(h.root, PrRing(0.05f), genRim, V(0f, y, 0f), V(r), null, false);
            foreach (float s in new[] { -1f, 1f })
            {
                var wing = PrGroup(h.root, "wing", V(0.1f * s, 0.74f, -0.14f), E(0f, -16f * s, 0f));
                if (s < 0f) h.wingL = wing; else h.wingR = wing;
                for (int row = 0; row < 2; row++)
                {
                    int n = row == 0 ? 11 : 8;
                    for (int i = 0; i < n; i++)
                    {
                        // The lowest quills are short, the ones that reach out sideways and up the longest.
                        float x = i / (n - 1f), tall = (row == 0 ? 1f : 0.52f) * Mathf.Lerp(0.8f, 2.5f, Mathf.Sin(Mathf.PI * Mathf.Clamp01(0.06f + 0.62f * x)));
                        var q = PrGroup(wing, "quill", V(0f, 0f, -0.012f * i + 0.05f * row));
                        PrPart(q, PrQuill, genQuill, Vector3.zero, V(0.2f, tall, 1f), null, false);
                        PrPart(q, PrQuill, genQuillEdge, V(0f, -0.02f, -0.006f), V(0.255f, tall * 1.045f + 0.03f, 1f), null, false);
                        h.quills.Add((q, s, x, row == 1));
                    }
                }
            }
            h.halo = PrGroup(h.root, "halo", V(0f, 1.42f, 0f));
            PrPart(h.halo, PrRing(0.07f), genRim, Vector3.zero, V(0.3f), null, false);
            h.glory = PrPart(h.root, PrMesh("glory", () => PrQuad(new Vector3(-0.5f, -0.5f, 0f), Vector3.right, Vector3.up)), PrLight("#FFC95A", 0.45f, prGlory), V(0f, 0.85f, -0.35f), V(4.4f), null, false);
            return h;
        }

        /// <summary><paramref name="open"/>: 0 folded, 1 spread wide.</summary>
        void PrHeraldStep(PrHerald h, float open, float beat)
        {
            foreach (var (q, side, x, small) in h.quills)
            {
                float k = Kit.EaseOutBack(Mathf.Clamp01(open * 1.7f - 0.7f * (1f - x)));
                float a = Mathf.LerpUnclamped(97f - 9f * x, Mathf.Lerp(-34f, small ? 58f : 70f, x), k) + beat * Mathf.Lerp(1f, 0.3f, x);
                q.localRotation = E(0f, 0f, -side * (90f - a));
            }
            h.halo.localRotation = E(8f * Mathf.Sin(Clock * 1.3f), Clock * 60f, 0f);
            h.glory.localRotation = E(0f, 0f, Clock * 9f);
        }

        /// <summary>Turned to whoever looks, upright.</summary>
        Quaternion PrToEye(Vector3 at, Quaternion was)
        {
            var cam = ViewCamera;
            if (cam == null) return was;
            Vector3 to = cam.transform.position - at;
            to.y = 0f;
            return to.sqrMagnitude > 0.04f ? Quaternion.LookRotation(to) : was;
        }

        void PrGenesis(PrLook l)
        {
            var t = l.t;
            // One over him who prayed for it; one as big as a tower in the sky before those it is for (none under a roof).
            var small = PrMakeHerald(l.root);
            var great = PrMakeHerald(l.root);
            float open = 0f, night = 0f, size = 0f, look = 0f;
            bool roof = PrSkyOver(t.at, 22f) < 20f;
            Vector3 over = t.at, high = t.at;
            bool placed = false;
            l.step = dt =>
            {
                float way = t.phase == 0 ? Mathf.Clamp01(t.age / Mathf.Max(0.1f, t.life)) : 1f, beat = 7f * Mathf.Sin(Clock * 2.6f);
                open = Mathf.Clamp01((way - 0.3f) / 0.6f);
                size = Kit.EaseOut(Mathf.Clamp01(way / 0.35f));
                var by = t.owner;
                bool here = by != null && by.bodies != null;
                Vector3 head = here ? DrawnHead(by) + Vector3.up * (PrTop(by) + 0.75f + 0.12f * Mathf.Sin(Clock * 1.7f)) : over;
                Vector3 far = t.drawn + (t.dir.sqrMagnitude > 0.1f ? t.dir : Vector3.forward) * 62f + Vector3.up * (9f + 0.6f * Mathf.Sin(Clock * 1.1f));
                if ((look -= dt) <= 0f) { look = 1f; roof = PrSkyOver(t.drawn, 22f) < 20f; }
                over = placed ? Vector3.Lerp(over, head, 1f - Mathf.Exp(-9f * dt)) : head;
                high = placed ? Vector3.Lerp(high, far, 1f - Mathf.Exp(-1.6f * dt)) : far;
                placed = true;
                small.root.gameObject.SetActive(here);
                small.root.SetPositionAndRotation(over, PrToEye(over, small.root.rotation));
                small.root.localScale = V(1.45f * size + 0.001f);
                great.root.gameObject.SetActive(!roof);
                great.root.SetPositionAndRotation(high, PrToEye(high, great.root.rotation));
                great.root.localScale = V(7f * size + 0.001f);
                PrHeraldStep(small, open, beat);
                PrHeraldStep(great, open, beat);
                PrGenesisNight(t, ref night, Mathf.Clamp01(way * 2.4f), dt);
            };
            l.leave = gone =>
            {
                // The wings close and it goes up; the day comes back.
                float k = Mathf.Clamp01(gone / 1f);
                foreach (var h in new[] { small, great })
                {
                    PrHeraldStep(h, 1f - 0.8f * Kit.EaseIn(k), 0f);
                    h.root.position += Vector3.up * (h.root.localScale.y * 2.5f * k * Dt);
                    h.root.localScale = V((h == small ? 1.45f : 7f) * (1f - Kit.EaseIn(k)) + 0.001f);
                }
                PrGenesisNight(t, ref night, 1f - Mathf.Clamp01(gone / 0.8f), Dt);
                return gone < 1f;
            };
        }

        /// <summary>The world's light goes down for all who are near one it hunts, and for him who called it.</summary>
        void PrGenesisNight(PrayerThing t, ref float night, float k, float dt)
        {
            var cam = ViewCamera;
            float near = 0f;
            if (cam != null)
            {
                float d = (cam.transform.position - t.drawn).magnitude;
                foreach (var p in RagdollPawn.All)
                    if (p != null && p.bodies != null && t.owner != null && (p == t.owner || Teams.AreEnemies(t.owner.Team, p.Team))) d = Mathf.Min(d, (cam.transform.position - PrAt(p, BodyId.Hips)).magnitude);
                near = Mathf.Clamp01((75f - d) / 30f);
            }
            night = Mathf.MoveTowards(night, near, dt * 1.5f);
            qbNightAsked = Mathf.Max(qbNightAsked, 1.3f * night * k);
        }

        // ---- the pillars

        /// <summary>An approach's pillar, or the seven of the end about one enemy (<paramref name="what"/> 20).</summary>
        void PrLightDown(Vector3 at, Vector3 way, int what, float sky, PrayerNumbers n)
        {
            n = n ?? new PrayerNumbers();
            if (sky < 3f) sky = n.genHigh;
            if (what < 20) { PrPillar(at, n.genWarn, n.genStand, n.genRadius, sky, what, false); return; }
            for (int i = 0; i < 7; i++)
                if (Kit.FloorUnder(RagdollPawn.LastLightAt(at, way, i, n.genLastRound), 3f, out var floor)) PrPillar(floor, n.genLastWarn, n.genStand * 1.4f, n.genLastRadius, sky, i, true);
        }

        /// <summary>One pillar. <paramref name="warn"/> seconds: high over the place a thin ring of light opens, fills and swells down like a
        /// bowl, and a ring closes on the floor. Then the light slams down out of it at once, stands, thick and white with golden
        /// edges, and grows thin and goes out; its ring in the sky last.</summary>
        void PrPillar(Vector3 at, float warn, float stand, float r, float sky, int beat, bool great)
        {
            PrGenesisLight();
            const float Drop = 0.07f, Fade = 0.4f;
            float high = PrSkyOver(at, sky), rim = r * 1.42f, hoop = r * 2f / 0.93f;   // (the line in its picture stands at 0.93 of the half)
            Color gold = Hex(GenGold), lemon = Hex(GenLemon), pale = Hex(GenPale);
            var g = PrGroup(prRoot, "Pillar", at + Vector3.up * 0.05f);
            var lie = PrGroup(g, "lie", Vector3.zero, PrTilt(at, r * 0.8f));
            MeshRenderer Lit(Transform on, Mesh mesh, Material m) { var p = PrPart(on, mesh, m, Vector3.zero, V(0.001f), null, false).GetComponent<MeshRenderer>(); p.enabled = false; return p; }
            var top = PrGroup(g, "top", Vector3.up * high);
            var pillar = PrGroup(g, "pillar");
            MeshRenderer mark = Lit(lie, PrFlat, genLines), pool = Lit(lie, PrFlat, genPool), wave = Lit(lie, PrFlat, genLines), spray = Lit(lie, PrSpray, genPlain);
            MeshRenderer bowl = Lit(top, PrLightBowl, genBowl), ring = Lit(top, PrRing(0.03f), genPlain), shine = Lit(top, PrFlat, genPool);
            MeshRenderer edge = Lit(pillar, PrTube, genEdge), body = Lit(pillar, PrTube, genBody), core = Lit(pillar, PrTube, genCore), lances = Lit(g, PrLances, genPlain);
            foreach (var (wall, wide) in new[] { (edge, 1f), (body, 0.95f), (core, 0.86f) }) wall.transform.localScale = V(r * wide, high, r * wide);
            pool.transform.localPosition = wave.transform.localPosition = V(0f, 0.01f, 0f);
            bool struck = false;
            float wait = Random.Range(0f, 0.12f) * (great ? 1f : 0f), all = stand + Fade + 0.3f, turn = Random.Range(0f, 360f);
            spray.transform.localRotation = lances.transform.localRotation = E(0f, turn, 0f);
            var f = kit.Run(warn + all, (fx, d) =>
            {
                if (g == null) return false;
                float age = fx.age, s = age - warn, k = Mathf.Clamp01((age - wait) / Mathf.Max(0.1f, warn - wait)), seen = PrSeenThrough(at, r);
                float last = Kit.EaseIn(Mathf.Clamp01((s - stand - 0.1f) / (Fade + 0.15f)));
                // In the sky.
                float ringed = Kit.EaseOutBack(Mathf.Clamp01(k / 0.28f)), swell = Mathf.SmoothStep(0f, 1f, (k - 0.22f) / 0.78f);
                float wide = rim * ringed * (1f + 0.1f * Mathf.Exp(-9f * Mathf.Max(0f, s)) * (s > 0f ? 1f : 0f)) * (1f - 0.3f * last);
                ring.transform.localScale = V(wide + 0.001f);
                shine.transform.localScale = V(wide * 3.4f + 0.001f);
                bowl.transform.localScale = V(wide * 0.98f + 0.001f, wide * Mathf.Lerp(0.02f, 1.1f, swell) * (1f - 0.5f * last) + 0.001f, wide * 0.98f + 0.001f);
                PrGlowOn(ring, pale, (1f - last) * Mathf.Clamp01(k * 10f), 1f);
                PrGlowOn(shine, gold, 0.5f * swell * (1f - last), 0f);
                PrGlowOn(bowl, Color.Lerp(lemon, pale, 0.35f + 0.5f * swell), Mathf.Clamp01(k / 0.6f) * 0.92f * (1f - last), 0.95f);
                // On the floor: the line closes, the light gathers.
                if (s < -Drop)
                {
                    mark.transform.localScale = V(hoop * Mathf.Lerp(1.7f, 1f, k * k) + 0.001f);
                    pool.transform.localScale = V(r * 2.6f + 0.001f);
                    PrGlowOn(mark, gold, Mathf.Clamp01(k * 6f) * (great ? 0.45f : 0.95f), 0.6f);
                    PrGlowOn(pool, gold, (great ? 0.22f : 0.3f) * k * k, 0f);
                    return true;
                }
                // Down it comes.
                float fall = Mathf.Clamp01((s + Drop) / Drop), out_ = Mathf.Clamp01((s - stand) / Fade), after = Mathf.Max(0f, s);
                float thick = (1f + 0.28f * Mathf.Exp(-13f * after) + 0.025f * Mathf.Sin(s * 47f)) * (1f - 0.7f * Kit.EaseIn(out_));
                pillar.localPosition = Vector3.up * (high * (1f - fall));
                pillar.localScale = new Vector3(thick, Mathf.Max(0.001f, fall), thick);
                PrGlowOn(edge, gold, 0.95f * (1f - out_) * Mathf.Lerp(0.3f, 1f, seen), 0.8f * seen);
                PrGlowOn(body, lemon, (1f - out_) * seen, 0.95f * seen);
                PrGlowOn(core, Color.white, (1f - out_ * out_) * seen * seen, seen);
                // The lances come down with it, a little after, and are through the floor at once.
                float lance = Mathf.Clamp01((s + 0.05f) / 0.3f);
                lances.transform.localScale = V(r, high * 0.8f, r);
                lances.transform.localPosition = Vector3.up * (high * Mathf.Lerp(0.9f, -0.55f, lance));
                PrGlowOn(lances, pale, lance > 0f && lance < 1f ? 0.95f * (1f - lance * lance) * seen : 0f, 0.7f);
                if (s < 0f) return true;
                if (!struck)
                {
                    struck = true;
                    PrLightStruck(at, r, beat, great);
                }
                float up = s < 0.06f ? Kit.EaseOut(s / 0.06f) : 1f - 0.75f * Kit.EaseIn(Mathf.Clamp01((s - 0.06f) / 0.4f)), spread = r * (1f + 0.75f * Kit.EaseOut(Mathf.Clamp01(s / 0.34f)));
                spray.transform.localScale = new Vector3(spread, r * 0.85f * up + 0.001f, spread);
                PrGlowOn(spray, Color.white, (1f - Mathf.Clamp01((s - 0.14f) / 0.3f)) * Mathf.Clamp01((seen - 0.2f) / 0.7f), 0.85f);
                // Light runs out over the floor.
                float run = Kit.EaseOut(Mathf.Clamp01(s / 0.45f)), glow = 1f - Mathf.Clamp01(s / (stand + Fade));
                wave.transform.localScale = V(hoop * Mathf.Lerp(1f, 2.5f, run) + 0.001f);
                PrGlowOn(wave, lemon, 0.85f * (1f - run), 0.3f);
                mark.transform.localScale = V(hoop * thick);
                PrGlowOn(mark, gold, 0.9f * glow, 0.5f);
                pool.transform.localScale = V(r * 5.4f);
                PrGlowOn(pool, gold, (great ? 0.45f : 0.75f) * glow, 0f);
                return true;
            });
            f.end = () => { if (g != null) Destroy(g.gameObject); };
        }

        /// <summary>The blow: harder the nearer it is.</summary>
        void PrLightStruck(Vector3 at, float r, int beat, bool great)
        {
            float near = PrNear(at, 24f);
            if (!great || beat == 0)
            {
                PrSound(PrSnd.Beam, at, great ? 1f : 0.9f, great ? 0.78f : Random.Range(0.9f, 1.08f), great ? 140f : 60f);
                if (great) PrSound(PrSnd.Boom, at, 1f, 0.7f, 120f, 0.04f);
            }
            Shake((great ? 0.34f : 0.3f) * near * near, great ? 0.6f : 0.3f);
            if (PrNear(at, 60f) <= 0f) return;
            if (!great || beat % 3 == 0) Flare(at + Vector3.up * 2f, Hex("#FFE7A0"), 9f, 13f, 0.35f);
            for (int i = 0; i < 7; i++)
            {
                Vector2 c = Random.insideUnitCircle.normalized * r * Random.Range(0.6f, 1.1f);
                PrBitAt(PrStar, PrM(i % 2 == 0 ? "#FFFBE0" : "#FFD34A", 0.6f, 0.1f, 2.4f), at + V(c.x, 0.15f, c.y), V(c.x * 2.2f, Random.Range(4f, 9f), c.y * 2.2f), V(Random.Range(0.05f, 0.11f)), Random.Range(0.5f, 0.9f), 11f, 0.4f, 500f);
            }
            RealThud(at, r * 1.15f, great ? 6 : 9, 0.85f, great ? 5 : 9);
        }

        // ---------------------------------------------------------------- 십일조

        sealed class PrAlms
        {
            public Transform root, bag, wingL, wingR;
            public float swell, flap, born;
            public Vector3 at;
        }

        /// <summary>A small offering bag on two white wings.</summary>
        PrAlms PrMakeAlms(Transform parent)
        {
            var a = new PrAlms { root = PrGroup(parent, "alms"), flap = Random.value * 6f, born = Clock };
            a.bag = PrGroup(a.root, "in");
            PrBagModel(a.bag).localScale = V(0.6f);
            var wing = PrPlate("dovewing", 0.012f, 0f, -0.045f, 0.09f, -0.062f, 0.17f, -0.05f, 0.215f, -0.012f, 0.2f, 0.026f, 0.13f, 0.05f, 0.05f, 0.052f, 0f, 0.04f);
            foreach (int s in new[] { -1, 1 })
            {
                var hinge = PrGroup(a.root, "wing", V(0.15f * s, 0.24f, -0.03f));
                var lay = PrGroup(hinge, "lay", Vector3.zero, E(24f, 0f, 0f));
                lay.localScale = new Vector3(1.9f * s, 1.9f, 1.9f);
                PrPart(lay, wing, PrM("#FFFFFF", 0.3f, 0f, 0.2f), Vector3.zero, Vector3.one);
                if (s < 0) a.wingL = hinge; else a.wingR = hinge;
            }
            return a;
        }

        void PrTithe(PrLook l)
        {
            var t = l.t;
            var bags = new Dictionary<RagdollPawn, PrAlms>();
            int told = 0;
            bool cried = false;
            var coin = PrM("#FFC93C", 0.85f, 0.85f, 0.45f);
            l.step = dt =>
            {
                var by = t.owner;
                if (by == null || by.bodies == null) return;
                bool tick = t.count != told;
                told = t.count;
                float near = 0f;
                foreach (var p in RagdollPawn.All)
                {
                    if (p == null || p.bodies == null) continue;
                    if (p == by || p.Team == by.Team && by.Team != Teams.None)
                    {
                        if (!tick) continue;
                        // Alms from above: they are never out of breath now.
                        Vector3 top = DrawnHead(p) + Vector3.up * (PrTop(p) + 0.9f);
                        for (int i = 0; i < 4; i++) PrBitAt(PrDrum, coin, top + Random.insideUnitSphere * 0.28f, Vector3.down * Random.Range(0.2f, 1f), V(0.055f, 0.013f, 0.055f), 0.75f, 5f, 0f, 700f);
                        PrRingOut(PrFeet(p) + Vector3.up * 0.05f, 0.25f, 0.95f, "#9BE36B", 0.45f);
                        near = Mathf.Max(near, PrNear(top, 28f));
                        continue;
                    }
                    if (!Teams.AreEnemies(by.Team, p.Team)) continue;
                    if (!bags.TryGetValue(p, out var a)) bags[p] = a = PrMakeAlms(l.root);
                    a.swell = Mathf.MoveTowards(a.swell, 0f, dt * 3.2f);
                    a.flap += dt * 21f;
                    float beat = Mathf.Sin(a.flap), full = 0.72f + 0.38f * Mathf.Clamp01(t.age / Mathf.Max(0.1f, t.life));
                    Vector3 head = DrawnHead(p) + Vector3.up * (PrTop(p) + 0.34f + 0.05f * Mathf.Sin(Clock * 3.1f));
                    a.at = head;
                    a.root.SetPositionAndRotation(head, E(6f * Mathf.Sin(Clock * 4.3f), Clock * 40f, 8f * Mathf.Sin(Clock * 3.7f)));
                    a.root.localScale = V(Mathf.Max(0.01f, full * (1f + 0.3f * a.swell) * Kit.EaseOutBack(Mathf.Clamp01((Clock - a.born) / 0.35f))));
                    a.wingR.localRotation = E(0f, 0f, 20f + 42f * beat);
                    a.wingL.localRotation = E(0f, 0f, -20f - 42f * beat);
                    if (!tick) continue;
                    a.swell = 1f;
                    for (int i = 0; i < 4; i++) PrBitAt(PrDrum, coin, PrAt(p, BodyId.Chest) + Random.insideUnitSphere * 0.2f, Vector3.up * Random.Range(2.6f, 3.6f) + Random.insideUnitSphere * 0.35f, V(0.06f, 0.014f, 0.06f), 0.34f, 3f, 0f, 900f);
                    PrBitAt(PrBall, PrM("#6FC6FF", 0.92f, 0f, 0.25f), DrawnHead(p) + Vector3.up * 0.1f, p.Facing * 0.5f + Vector3.up * 1.4f, V(0.035f, 0.05f, 0.035f), 0.7f, 7f);   // (sweat)
                    near = Mathf.Max(near, PrNear(head, 28f));
                    if (!cried) { cried = true; SayBubble(p, "내 기운이…!", 1.3f, 0.22f); }
                }
                if (tick && near > 0f && !hush)
                {
                    PrSound(PrSnd.Coin, ViewCamera != null ? ViewCamera.transform.position : t.drawn, 0.5f * Mathf.Pow(near, 0.8f), Random.Range(0.92f, 1.12f), 30f);
                }
                foreach (var kv in bags) if (kv.Key == null || kv.Key.bodies == null) kv.Value.root.gameObject.SetActive(false);
            };
            l.leave = gone =>
            {
                foreach (var a in bags.Values)
                {
                    // Full: off they fly with it.
                    if (a.root == null) continue;
                    if (gone < 0.03f) PrCoins(a.at, 8, 1.8f);
                    a.flap += Dt * 30f;
                    a.wingR.localRotation = E(0f, 0f, 20f + 46f * Mathf.Sin(a.flap));
                    a.wingL.localRotation = E(0f, 0f, -20f - 46f * Mathf.Sin(a.flap));
                    a.root.position += Vector3.up * (2.4f + 5f * gone) * Dt;
                    a.root.localScale = V(Mathf.Max(0.01f, 1.1f * (1f - gone / 1.1f)));
                }
                return gone < 1.1f;
            };
        }

        // ---------------------------------------------------------------- 딸랑이 종

        /// <summary>A brass bell on a turned grip with a red ribbon: the middle of the grip at 0, the mouth down.</summary>
        Transform PrHandBellModel(Transform parent)
        {
            var g = PrGroup(parent, "hand bell");
            var bell = PrBellModel(g, "#F2BE48", false);
            bell.localScale = V(0.34f);
            bell.localPosition = V(0f, -0.29f, 0f);
            var gold = PrM("#F2C45A", 0.82f, 0.95f);
            PrPart(g, PrLathe("bellgrip", 16, 0f, -0.1f, 0.022f, -0.1f, 0.031f, -0.05f, 0.025f, 0.02f, 0.034f, 0.08f, 0.031f, 0.115f, 0.016f, 0.135f, 0f, 0.138f), PrM("#6E3B1F", 0.55f), Vector3.zero, Vector3.one);
            PrPart(g, PrDrum, gold, V(0f, -0.15f, 0f), V(0.034f, 0.055f, 0.034f));
            PrPart(g, PrBall, gold, V(0f, 0.145f, 0f), V(0.026f));
            var red = PrM("#D8343A", 0.35f, 0f, 0.1f);
            PrPart(g, PrRing(0.32f), red, V(0f, -0.105f, 0f), V(0.034f), null, false);
            foreach (int s in new[] { -1, 1 })
            {
                PrPart(g, PrBall, red, V(0.055f * s, -0.1f, 0.03f), V(0.04f, 0.026f, 0.014f), E(0f, 0f, 24f * s), false);
                PrPart(g, PrPlate("ribbon end", 0.006f, -0.014f, 0f, 0.014f, 0f, 0.022f, -0.13f, 0.004f, -0.115f, -0.014f, -0.13f), red, V(0.026f * s, -0.11f, 0.035f), Vector3.one, E(0f, 0f, 20f * s), false);
            }
            return g;
        }

        /// <summary>A hand bell's record: the bell itself in the bishop's hand, or what it did to one enemy.</summary>
        void PrHandBell(PrLook l)
        {
            var t = l.t;
            if (t.phase > 0) { PrRung(l); return; }
            var bell = PrHandBellModel(l.root);
            var clap = bell.Find("bell/clapper");
            l.rung = Clock;
            l.step = dt =>
            {
                var by = t.owner;
                bell.gameObject.SetActive(by != null && by.bodies != null);
                if (by == null || by.bodies == null) return;
                Vector3 hand = PrAt(by, BodyId.HandR), arm = PrAt(by, BodyId.ArmR), f = by.Facing;
                float s = Clock - l.rung, swing = 62f * Mathf.Sin(s * 27f) * Mathf.Exp(-2.6f * s) + 5f * Mathf.Sin(Clock * 3.4f);
                // It hangs from the hand, and swings from side to side as it is rung.
                Vector3 way = (hand - arm).sqrMagnitude > 1e-4f ? (hand - arm).normalized : f;
                bell.SetPositionAndRotation(hand + way * 0.05f, PrLook2(f) * E(-8f, 0f, swing));
                bell.localScale = V(1.25f * Kit.EaseOutBack(Mathf.Clamp01(l.age / 0.3f)) + 0.001f);
                if (clap != null) clap.localRotation = E(0f, 0f, -0.75f * swing);
            };
            l.leave = PrShrink(bell, () => bell.position, 0.25f);
        }

        /// <summary>One who heard it: startled ("!"), then asleep, a bubble out of the nose going in and out with his breath.</summary>
        void PrRung(PrLook l)
        {
            var t = l.t;
            var bubble = PrGroup(l.root, "bubble");
            PrPart(bubble, PrBall, PrClear("#BFE9FF", 0.45f), V(0f, 0f, 0.5f), V(0.5f), null, false);
            PrPart(bubble, PrBall, PrM("#FFFFFF", 0.9f, 0f, 0.9f), V(-0.19f, 0.24f, 0.82f), V(0.07f, 0.09f, 0.05f), E(0f, 0f, 30f), false);
            bubble.gameObject.SetActive(false);
            float zed = 0.35f, snore = 0.2f, was = 0f;
            l.step = dt =>
            {
                var who = t.target;
                bool asleep = t.phase == 3 && who != null && who.bodies != null;
                bubble.gameObject.SetActive(asleep);
                if (!asleep) return;
                var head = PrTurn(who, BodyId.Head);
                Vector3 f = head * Vector3.forward, face = DrawnHead(who) + f * 0.2f + head * Vector3.down * 0.03f;
                float breath = Mathf.Repeat(t.age, 1.5f) / 1.5f, size = 0.05f + 0.2f * (breath < 0.86f ? Mathf.SmoothStep(0f, 1f, breath / 0.86f) : 1f - (breath - 0.86f) / 0.14f);
                bubble.SetPositionAndRotation(face, Quaternion.LookRotation(f + Vector3.up * 0.15f, head * Vector3.up));
                bubble.localScale = V(size);
                if (was < 0.86f && breath >= 0.86f) PrSound(PrSnd.Pop, face, 0.3f, 1.7f, 16f);
                was = breath;
                if ((snore -= dt) <= 0f) { snore = 1.5f; PrSound(PrSnd.Snore, face, 0.55f, 1.25f, 20f); }
                if ((zed -= dt) > 0f) return;
                zed = 0.46f;
                Vector3 side = Vector3.Cross(Vector3.up, who.Facing);
                PrWord("Z", DrawnHead(who) + Vector3.up * (PrTop(who) + 0.12f) + side * 0.12f, Vector3.up * 0.55f + side * Random.Range(0.15f, 0.4f), Hex("#CFE8FF"), 0.24f, 1.5f, 0.7f, Random.Range(-20f, 6f));
            };
            l.leave = gone => false;
        }

        /// <summary>He rings it.</summary>
        void PrBellRings(SkillFxEvent e)
        {
            int uid = Mathf.RoundToInt(e.normal.y);
            foreach (var l in prLooks) if (l.t.uid == uid) l.rung = Clock;
            var by = e.by;
            if (by == null || by.bodies == null) return;
            var n = by.PawnRushSkills != null ? by.PawnRushSkills.pray : null;
            float reach = n != null ? n.ringReach : 6.5f;
            Vector3 hand = PrAt(by, BodyId.HandR), feet = PrFeet(by), side = Vector3.Cross(Vector3.up, by.Facing);
            PrSound(PrSnd.Ting, hand, 1f, 1f, 45f);
            for (int i = 0; i < 3; i++) PrRingOut(feet + Vector3.up * (0.06f + 0.012f * i), 0.3f, reach * (1f - 0.2f * i), i == 1 ? "#FFF3C8" : "#FFD23F", 0.5f + 0.14f * i);
            PrAirRing(hand, 0.15f, 1.3f, "#FFE9A8", 0.4f);
            PrWord("딸랑~", hand + Vector3.up * 0.45f, Vector3.up * 0.45f + side * 0.35f, Hex("#FFD23F"), 0.42f, 0.95f, 0.3f, Random.Range(-14f, 14f));
            for (int i = 0; i < 4; i++) PrNote(hand, Random.onUnitSphere * 1.3f + Vector3.up * 0.8f, 0.13f, i);
        }

        // ---------------------------------------------------------------- their moments and their small models

        void PrBuildMore(PrLook l)
        {
            switch (l.t.id)
            {
                case PawnRushSkillIds.Genesis: PrGenesis(l); break;
                case PawnRushSkillIds.Tithe: PrTithe(l); break;
                case PawnRushSkillIds.HandBell: PrHandBell(l); break;
            }
        }

        void PrCastMore(SkillFxEvent e, int id)
        {
            var by = e.by;
            switch (id)
            {
                case PawnRushSkillIds.Genesis:
                    // The whole match hears the sky open.
                    PrSound(PrSnd.Grace, e.at, 1f, 1f, 400f);
                    if (by != null && by.bodies != null) PrRingOut(PrFeet(by) + Vector3.up * 0.05f, 0.4f, 3f, "#FFE3A0", 0.8f);
                    break;
                case PawnRushSkillIds.Tithe:
                    PrSound(PrSnd.Chime, e.at, 0.7f, 0.9f, 60f);
                    PrSound(PrSnd.Coin, e.at, 0.8f, 0.85f, 60f, 0.2f);
                    if (by != null) SayBubble(by, "십일조 걷겠습니다~", 1.8f, 0.26f);
                    break;
            }
        }

        void PrHitMore(SkillFxEvent e, int id, int extra)
        {
            var who = e.target;
            if (id == PawnRushSkillIds.Genesis)
            {
                if (extra <= 20)
                {
                    PrLightDown(e.at, e.dir, extra, e.normal.z, e.by != null && e.by.PawnRushSkills != null ? e.by.PawnRushSkills.pray : null);
                    return;
                }
                // Off he flies.
                PrFlash(e.at, 2.6f);
                if (who == null) return;
                CmSmack(who, e.at, e.dir, CmDust, 1.9f);
                CmStreak(who, CmDust, 1.1f, 0.13f, 0.2f);
                PrBump(who);
                PrSound(PrSnd.Boom, e.at, 0.9f, 1.15f, 50f);
                if (who == Viewer) Shake(0.4f, 0.55f);
                return;
            }
            if (id != PawnRushSkillIds.HandBell || who == null) return;
            Vector3 top = DrawnHead(who) + Vector3.up * (PrTop(who) + 0.3f);
            switch (extra)
            {
                case 1:
                    PrFlash(top, 0.7f);
                    PrWord("움찔!", top, Vector3.up * 0.4f, Hex("#FFFFFF"), 0.32f, 0.7f, 0.2f, 8f);
                    break;
                case 2:
                    PrSound(PrSnd.Slip, top, 0.4f, 1.3f, 22f);
                    PrWord("비틀비틀~", top, Vector3.up * 0.3f, Hex("#FFD23F"), 0.32f, 1f, 0.15f, -8f);
                    kit.Daze(who, 0f, 2.4f);
                    break;
                default:
                    PrSound(PrSnd.Fail, top, 0.35f, 0.7f, 24f);
                    PrWord("쿨쿨…", top, Vector3.up * 0.25f, Hex("#CFE8FF"), 0.36f, 1.4f, 0.1f);
                    break;
            }
        }

        bool PrIconMore(int id, Transform to)
        {
            switch (id)
            {
                case PawnRushSkillIds.Genesis:
                {
                    PrGenesisLight();
                    void Lit(Mesh mesh, Material m, Vector3 at, Vector3 size, string hex) => PrGlowOn(PrPart(to, mesh, m, at, size, null, false).GetComponent<MeshRenderer>(), Hex(hex), 1f);
                    PrPart(to, PrRing(0.09f), genRim, V(0f, 0.2f, 0f), V(0.135f), null, false);
                    Lit(PrLightBowl, genBowl, V(0f, 0.2f, 0f), V(0.13f), GenPale);
                    Lit(PrTube, genEdge, V(0f, -0.2f, 0f), V(0.12f, 0.4f, 0.12f), GenGold);
                    Lit(PrTube, genBody, V(0f, -0.2f, 0f), V(0.1f, 0.4f, 0.1f), GenLemon);
                    Lit(PrTube, genCore, V(0f, -0.2f, 0f), V(0.072f, 0.4f, 0.072f), "#FFFFFF");
                    Lit(PrSpray, genPlain, V(0f, -0.2f, 0f), V(0.17f, 0.12f, 0.17f), "#FFFFFF");
                    foreach (float w in new[] { -1f, 1f })
                        for (int i = 0; i < 4; i++) PrPart(to, PrQuill, genQuill, V(0.05f * w, 0.02f, 0.02f), V(0.075f, 0.27f - 0.02f * Mathf.Abs(i - 2), 1f), E(0f, 0f, -w * (102f - 27f * i)), false);
                    return true;
                }
                case PawnRushSkillIds.Tithe:
                {
                    var a = PrMakeAlms(to);
                    a.root.localPosition = V(0f, -0.17f, 0f);
                    a.root.localScale = V(0.86f);
                    a.wingR.localRotation = E(0f, 0f, 34f);
                    a.wingL.localRotation = E(0f, 0f, -34f);
                    return true;
                }
                case PawnRushSkillIds.HandBell:
                {
                    var b = PrHandBellModel(to);
                    b.localScale = V(0.86f);
                    b.localRotation = E(0f, 0f, 26f);
                    b.localPosition = V(-0.06f, 0.11f, 0f);
                    return true;
                }
            }
            return false;
        }

        // ---------------------------------------------------------------- their sounds (made in code, like all of the prayer's)

        /// <summary>The sky opens: two great chords as the wings spread, and with the third - when the light begins to fall - the whole
        /// choir, the organ and bells running up. In the hymn's own key.</summary>
        static float[] PrGrace()
        {
            int count = (int)(6.8f * PrRate);
            float[] l = new float[count], r = new float[count];
            float[][] chord = { new[] { 43f, 50f, 59f, 62f, 67f, 71f, 74f }, new[] { 45f, 52f, 57f, 61f, 69f, 73f, 76f }, new[] { 38f, 50f, 57f, 66f, 69f, 74f, 81f } };
            for (int v = 0; v < 7; v++)
                for (int k = 0; k < 2; k++)
                    PrSingLine(l, r, new[] { new PrTone(0.02f, 0.74f, chord[0][v], VowU), new PrTone(0.76f, 0.72f, chord[1][v], VowO), new PrTone(1.48f, 2.9f, chord[2][v], VowA) },
                        v < 3 ? 0.95f : 1.14f, (v < 3 ? 0.34f : 0.26f), (k - 0.5f) * 1.3f, 210 + v * 3 + k, 0.8f, false, 0.1f);
            for (int v = 0; v < 6; v++)
            {
                PrPipe(l, r, 0.02f, 0.74f, PrHz(chord[0][v]), 0.07f);
                PrPipe(l, r, 0.76f, 0.72f, PrHz(chord[1][v]), 0.1f);
                PrPipe(l, r, 1.48f, 2.8f, PrHz(chord[2][v]), 0.15f);
            }
            float[] run = { 62f, 66f, 69f, 74f, 78f, 81f, 86f, 90f, 93f, 98f };
            for (int i = 0; i < run.Length; i++) PrToll(l, r, 0.75f + i * 0.082f, PrHz(run[i]) * 0.5f, 0.1f + 0.012f * i, 2.6f);
            PrToll(l, r, 1.5f, PrHz(50f), 0.75f, 5f);
            // A wind of light rising into it.
            var air = PrBand(1.7f, 233, t => 500f + 3600f * t * t / 2.4f, 1.6f, t => 0.5f * P01(t * 0.8f) * P01((1.62f - t) * 9f));
            for (int i = 0; i < air.Length; i++) { l[i] += air[i]; r[i] += air[Math.Max(0, i - 90)]; }
            return PrHall(l, r, 0.55f, 0.85f, 4.2f, false);
        }

        /// <summary>One pillar strikes: a short tearing fall, a crack, a blow that goes through the floor, and the light roaring on a moment;
        /// high up in it a chord of voices and glass, so that it stays holy.</summary>
        static float[] PrBeam()
        {
            const float Hit = 0.06f;
            var fall = PrBand(0.12f, 171, t => 1400f + 60000f * t, 1.1f, t => 0.7f * P01(t * 22f) * P01((0.085f - t) * 50f));
            var crack = PrBand(0.4f, 172, t => 4200f * PExp(-t * 16f) + 500f, 0.8f, t => PExp(-t * 13f));
            var roar = PrBand(1.5f, 173, t => 560f * PExp(-t * 2.6f) + 85f, 0.7f, t => P01(t * 120f) * PExp(-t * 3.6f));
            float At(float[] d, float t) { int i = (int)(t * PrRate); return t < 0f || i >= d.Length ? 0f : d[i]; }
            return PrLevel(PrFill(1.55f, t =>
            {
                float s = t - Hit;
                if (s < 0f) return 0.5f * At(fall, t);
                // A falling drum under it all, hard enough to bend.
                float drum = PSin(PrTau * (36f * s + 62f / 13f * (1f - PExp(-13f * s)))) * PExp(-s * 5.2f);
                float voices = PrPing(587.33f, s, 2.6f) + 0.8f * PrPing(880f, s, 2.8f) + 0.7f * PrPing(1174.66f, s, 3f) + 0.4f * PrPing(1479.98f, s, 3.4f);
                float x = 1.9f * drum + 1.3f * At(crack, s) + 1.5f * At(roar, s);
                return (float)Math.Tanh(1.5f * x) + 0.13f * voices * P01(s * 60f);
            }), 0.96f);
        }

        /// <summary>A brass hand bell: "딸랑 딸랑".</summary>
        static float[] PrTing()
        {
            float[] at = { 0f, 0.115f, 0.25f, 0.375f, 0.53f }, loud = { 1f, 0.8f, 0.95f, 0.7f, 0.5f }, bend = { 1f, 1.006f, 0.997f, 1.004f, 1f };
            float[] ratio = { 0.5f, 1f, 1.21f, 2.02f, 2.53f, 3.05f, 4.3f, 5.6f }, part = { 0.25f, 1f, 0.45f, 0.6f, 0.4f, 0.45f, 0.3f, 0.2f }, fade = { 3f, 3.2f, 4f, 5f, 6.5f, 8f, 12f, 17f };
            const float F0 = 1396.9f;
            var click = PrNoise((int)(0.02f * PrRate), 191);
            return PrLevel(PrFill(1.7f, t =>
            {
                float s = 0f;
                for (int k = 0; k < at.Length; k++)
                {
                    float x = t - at[k];
                    if (x < 0f) continue;
                    float v = 0f;
                    for (int i = 0; i < ratio.Length; i++) v += part[i] * PExp(-x * fade[i]) * PSin(PrTau * F0 * bend[k] * ratio[i] * x + i);
                    // (Each stroke takes the ring of the one before half away.)
                    float left = k + 1 < at.Length ? 1f - 0.55f * P01((t - at[k + 1]) * 60f) : 1f;
                    int c = (int)(x * PrRate);
                    s += loud[k] * left * P01(x * 900f) * (v + (c < click.Length ? 0.7f * click[c] * PExp(-x * 260f) : 0f));
                }
                return s;
            }), 0.72f);
        }
    }
}
