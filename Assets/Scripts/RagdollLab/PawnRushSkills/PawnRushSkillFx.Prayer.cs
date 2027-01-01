using System;
using System.Collections.Generic;
using ChessFight.Game;
using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;
using Kit = ChessFight.RagdollLab.SkillInkKit;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// R1251: how the bishop's prayer looks and sounds on every PC: him on his knees in the light, what he draws, and each thing a
    /// result leaves (PrayerThings), drawn from its record alone. The parts here: small solid props of lit material, loose bits
    /// that fly and fall, soft light. The things' own looks: PawnRushSkillFx.PrayerLooks.cs, their sounds
    /// PawnRushSkillFx.PrayerSounds.cs, the sky's camera PrayerSky.cs.
    /// </summary>
    public sealed partial class PawnRushSkillFx
    {
        // ---------------------------------------------------------------- parts

        sealed class PrLook
        {
            public PrayerThing t;
            public Transform root;
            public Action<float> step;            // every frame while the thing is there (dt)
            public Func<float, bool> leave;       // after it is gone (the seconds since): false when done
            public Action end;
            public float gone = -1f, age, rung = -9f;   // (rung: when the hand bell was last rung, on this PC's clock)
        }

        sealed class PrBit
        {
            public Transform tr;
            public MeshRenderer r;
            public MeshFilter f;
            public Vector3 v, spin, size;
            public float age, life, grav, drag, floor, grow;
            public bool lies;
        }

        Transform prRoot;
        readonly List<PrLook> prLooks = new List<PrLook>();
        readonly List<PrBit> prBits = new List<PrBit>(), prBitPool = new List<PrBit>();
        static readonly Dictionary<string, Mesh> prMeshes = new Dictionary<string, Mesh>();
        static readonly Dictionary<string, Material> prMats = new Dictionary<string, Material>();

        static Color Hex(string s) => Kit.Hex(s);

        Material PrM(string hex, float smooth = 0.35f, float metal = 0f, float glow = 0f)
        {
            string key = hex + smooth + "|" + metal + "|" + glow;
            if (prMats.TryGetValue(key, out var m) && m != null) return m;
            m = LitMaterials.NewLit(Hex(hex), smooth, metal);
            if (glow > 0f)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", Hex(hex) * glow);
            }
            m.hideFlags = HideFlags.HideAndDontSave;
            return prMats[key] = m;
        }

        /// <summary>Light: added over the picture, in a soft texture (a disc, a ring, a beam) or none.</summary>
        Material PrLight(string hex, float k, Texture2D tex = null)
        {
            string key = "light" + hex + k + (tex != null ? tex.GetInstanceID() : 0);
            if (prMats.TryGetValue(key, out var m) && m != null) return m;
            Color c = Hex(hex) * k;
            c.a = 1f;
            m = LitMaterials.NewUnlit(c);
            if (tex != null) m.mainTexture = tex;
            LitMaterials.MakeTransparent(m, true);
            m.SetFloat("_Cull", 0f);
            m.hideFlags = HideFlags.HideAndDontSave;
            return prMats[key] = m;
        }

        Material PrClear(string hex, float alpha, float smooth = 0.9f)
        {
            string key = "clear" + hex + alpha + smooth;
            if (prMats.TryGetValue(key, out var m) && m != null) return m;
            Color c = Hex(hex);
            c.a = alpha;
            m = LitMaterials.NewLit(c, smooth);
            LitMaterials.MakeTransparent(m);
            m.hideFlags = HideFlags.HideAndDontSave;
            return prMats[key] = m;
        }

        static Mesh PrMesh(string key, Func<Mesh> make)
        {
            if (prMeshes.TryGetValue(key, out var m) && m != null) return m;
            m = make();
            m.name = "Prayer " + key;
            m.hideFlags = HideFlags.HideAndDontSave;
            return prMeshes[key] = m;
        }

        /// <summary>A shape round Y from radius, height, radius, height ..., foot first; a corner given twice stays hard.</summary>
        static Mesh PrLathe(string key, int around, params float[] rh) => PrMesh(key, () =>
        {
            var p = new Vector2[rh.Length / 2];
            for (int i = 0; i < p.Length; i++) p[i] = new Vector2(rh[i * 2], rh[i * 2 + 1]);
            var m = CmLathe(p, around, key);
            // (The seam's two columns share one normal, or a line shows down the side.)
            var n = m.normals;
            for (int i = 0; i < p.Length; i++)
            {
                int a = i * (around + 1), b = a + around;
                n[a] = n[b] = (n[a] + n[b]).normalized;
            }
            m.normals = n;
            return m;
        });

        /// <summary>A ball of radius 1; a drum of radius 1, height 1, its foot at 0, with hard rims; a cone the same.</summary>
        static Mesh PrBall => PrMesh("ball", () =>
        {
            const int N = 12;
            var p = new Vector2[N + 1];
            for (int i = 0; i <= N; i++) p[i] = new Vector2(Mathf.Sin(Mathf.PI * i / N), -Mathf.Cos(Mathf.PI * i / N));
            return CmLathe(p, 20, "ball");
        });
        static Mesh PrDrum => PrLathe("drum", 24, 0f, 0f, 1f, 0f, 1f, 0f, 1f, 1f, 1f, 1f, 0f, 1f);
        static Mesh PrCone => PrLathe("cone", 20, 0f, 0f, 1f, 0f, 1f, 0f, 0f, 1f);
        static Mesh PrRing(float thin) => PrMesh("ring" + thin, () =>
        {
            const int A = 40, B = 10;
            var v = new List<Vector3>();
            var tri = new List<int>();
            for (int i = 0; i <= A; i++)
                for (int k = 0; k <= B; k++)
                {
                    float a = i * Mathf.PI * 2f / A, b = k * Mathf.PI * 2f / B;
                    float r = 1f + thin * Mathf.Cos(b);
                    v.Add(new Vector3(Mathf.Cos(a) * r, thin * Mathf.Sin(b), Mathf.Sin(a) * r));
                }
            for (int i = 0; i < A; i++)
                for (int k = 0; k < B; k++)
                {
                    int a = i * (B + 1) + k, c = a + B + 1;
                    tri.AddRange(new[] { a, a + 1, c, c, a + 1, c + 1 });
                }
            var m = new Mesh();
            m.SetVertices(v);
            m.SetTriangles(tri, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        });
        /// <summary>A square of light lying flat (1 m, middle at 0), and one standing (foot at 0).</summary>
        static Mesh PrFlat => PrMesh("flat", () => PrQuad(new Vector3(-0.5f, 0f, -0.5f), Vector3.right, Vector3.forward));
        static Mesh PrStand => PrMesh("stand", () => PrQuad(new Vector3(-0.5f, 0f, 0f), Vector3.right, Vector3.up));

        static Mesh PrQuad(Vector3 at, Vector3 u, Vector3 v)
        {
            var m = new Mesh();
            m.SetVertices(new List<Vector3> { at, at + v, at + u + v, at + u });
            m.SetUVs(0, new List<Vector2> { new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f) });
            m.SetTriangles(new[] { 0, 1, 2, 0, 2, 3 }, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        static Mesh PrPlate(string key, float depth, params float[] xy) => PrMesh(key, () =>
        {
            var p = new Vector2[xy.Length / 2];
            for (int i = 0; i < p.Length; i++) p[i] = new Vector2(xy[i * 2], xy[i * 2 + 1]);
            return CmExtrude(p, depth, key);
        });

        Mesh PrBox(float x, float y, float z, float r) => kit.RoundBox(new Vector3(x, y, z), r);

        /// <summary>A round cord along a path, written into <paramref name="m"/> again each frame.</summary>
        static void PrCord(Mesh m, List<Vector3> path, float radius, int sides, List<Vector3> v, List<Vector3> n, List<int> tri)
        {
            v.Clear();
            n.Clear();
            tri.Clear();
            int count = path.Count;
            if (count < 2) { m.Clear(); return; }
            Vector3 up = Vector3.up;
            for (int i = 0; i < count; i++)
            {
                Vector3 way = (path[Mathf.Min(count - 1, i + 1)] - path[Mathf.Max(0, i - 1)]).normalized;
                if (Mathf.Abs(Vector3.Dot(way, up)) > 0.95f) up = Vector3.right;
                Vector3 a = Vector3.Cross(way, up).normalized, b = Vector3.Cross(a, way);
                up = b;
                for (int k = 0; k <= sides; k++)
                {
                    float t = k * Mathf.PI * 2f / sides;
                    Vector3 o = a * Mathf.Cos(t) + b * Mathf.Sin(t);
                    v.Add(path[i] + o * radius);
                    n.Add(o);
                }
            }
            for (int i = 0; i < count - 1; i++)
                for (int k = 0; k < sides; k++)
                {
                    int a = i * (sides + 1) + k, c = a + sides + 1;
                    tri.Add(a); tri.Add(c); tri.Add(a + 1);
                    tri.Add(a + 1); tri.Add(c); tri.Add(c + 1);
                }
            m.Clear();
            m.SetVertices(v);
            m.SetNormals(n);
            m.SetTriangles(tri, 0);
            m.RecalculateBounds();
        }

        Transform PrGroup(Transform parent, string name, Vector3 at = default, Quaternion? rot = null)
        {
            var g = new GameObject(name).transform;
            g.SetParent(parent != null ? parent : prRoot, false);
            g.localPosition = at;
            g.localRotation = rot ?? Quaternion.identity;
            return g;
        }

        Transform PrPart(Transform parent, Mesh mesh, Material mat, Vector3 at, Vector3 scale, Quaternion? rot = null, bool shadow = true)
        {
            var go = new GameObject("part");
            go.transform.SetParent(parent != null ? parent : prRoot, false);
            go.transform.localPosition = at;
            go.transform.localRotation = rot ?? Quaternion.identity;
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = shadow ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            return go.transform;
        }

        static Quaternion E(float x, float y, float z) => Quaternion.Euler(x, y, z);
        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
        static Vector3 V(float s) => new Vector3(s, s, s);

        /// <summary>One loose bit: thrown, falling, turning, shrinking away at the end.</summary>
        PrBit PrBitAt(Mesh mesh, Material mat, Vector3 at, Vector3 v, Vector3 size, float life, float grav = 9.8f, float drag = 0f, float spin = 400f, bool lies = false)
        {
            if (prBits.Count > 500) return prBits[0];
            PrBit b;
            if (prBitPool.Count > 0)
            {
                b = prBitPool[prBitPool.Count - 1];
                prBitPool.RemoveAt(prBitPool.Count - 1);
                b.tr.gameObject.SetActive(true);
            }
            else
            {
                b = new PrBit { tr = PrPart(prRoot, mesh, mat, at, size, null, false) };
                b.r = b.tr.GetComponent<MeshRenderer>();
                b.f = b.tr.GetComponent<MeshFilter>();
            }
            b.f.sharedMesh = mesh;
            b.r.sharedMaterial = mat;
            b.tr.position = at;
            b.tr.rotation = Random.rotation;
            b.tr.localScale = size;
            b.size = size;
            b.v = v;
            b.spin = Random.insideUnitSphere * spin;
            b.age = 0f;
            b.grow = 0f;
            b.life = life;
            b.grav = grav;
            b.drag = drag;
            b.lies = lies;
            b.floor = lies ? Kit.FloorUnder(at + Vector3.up * 0.3f, 6f).y : float.NegativeInfinity;
            prBits.Add(b);
            return b;
        }

        void PrBitsStep(float dt)
        {
            for (int i = prBits.Count - 1; i >= 0; i--)
            {
                var b = prBits[i];
                b.age += dt;
                if (b.age >= b.life || b.tr == null)
                {
                    prBits.RemoveAt(i);
                    if (b.tr == null) continue;
                    b.tr.gameObject.SetActive(false);
                    prBitPool.Add(b);
                    continue;
                }
                b.v += Vector3.down * (b.grav * dt);
                if (b.drag > 0f) b.v *= Mathf.Exp(-b.drag * dt);
                Vector3 p = b.tr.position + b.v * dt;
                if (b.lies && p.y < b.floor + 0.02f)
                {
                    p.y = b.floor + 0.02f;
                    b.v = new Vector3(b.v.x * 0.4f, -b.v.y * 0.35f, b.v.z * 0.4f);
                    b.spin *= 0.4f;
                }
                b.tr.position = p;
                b.tr.rotation = Quaternion.AngleAxis(b.spin.magnitude * dt, b.spin.sqrMagnitude > 1e-4f ? b.spin.normalized : Vector3.up) * b.tr.rotation;
                float left = (b.life - b.age) / Mathf.Max(0.01f, Mathf.Min(0.35f, b.life * 0.5f));
                b.tr.localScale = b.size * (Mathf.Clamp01(left) * (1f + b.grow * b.age / b.life));
            }
        }

        /// <summary>Written words that fly (a sermon's "블라"): out of a mouth, growing, gone.</summary>
        void PrWord(string word, Vector3 at, Vector3 v, Color color, float height, float life, float grow = 0.6f, float roll = 0f)
        {
            if (font == null || kit == null || NoWords) return;
            var text = new Text3D(root, font, word, color, height);
            Vector3 p = at;
            var f = kit.Run(life, (fx, d) =>
            {
                p += v * d;
                float t = fx.age / life, pop = Kit.EaseOutBack(Mathf.Clamp01(fx.age / 0.1f));
                var cam = ViewCamera;
                text.Place(p, cam, Mathf.Max(0.01f, pop * (1f + grow * t)), Mathf.Clamp01((1f - t) * 3f));
                if (cam != null) text.root.rotation = cam.transform.rotation * Quaternion.Euler(0f, 0f, roll);
                return true;
            });
            f.end = () => text.Destroy();
        }

        static Vector3 PrAt(RagdollPawn p, BodyId part) => p.bodies[(int)part].transform.position;
        static Quaternion PrTurn(RagdollPawn p, BodyId part) => p.bodies[(int)part].transform.rotation;
        static Vector3 PrFeet(RagdollPawn p) => PrAt(p, BodyId.Hips) + Vector3.down * p.standHeight;

        // ---------------------------------------------------------------- every frame

        float prLook;

        void PrayerFrame(float dt)
        {
            if (kit == null) return;
            if ((prLook -= dt) <= 0f)
            {
                // The sounds are made while everybody still stands about: somebody here can pray.
                prLook = 1f;
                foreach (var p in RagdollPawn.All) if (p != null && (p.HasSkill(PawnRushSkillIds.Prayer) || p.HasSkill(PawnRushSkillIds.TitheWalk) || p.HasSkill(PawnRushSkillIds.Roulette))) { PrSoundsWarm(); PrAltarPictures(); prLook = 1e9f; break; }
            }
            if (prRoot == null)
            {
                if (PrayerThings.All.Count == 0 && !PrAnyBishop()) return;
                prRoot = new GameObject("Prayer").transform;
                prRoot.SetParent(root, false);
            }
            foreach (var t in PrayerThings.All)
            {
                if (t.look != null) continue;
                var look = new PrLook { t = t, root = PrGroup(prRoot, "Thing " + t.id) };
                t.look = look;
                t.drawn = t.at;
                try { PrBuild(look); }
                catch (Exception ex) { FxFault("prayer look " + t.id, ex); }
                prLooks.Add(look);
            }
            for (int i = prLooks.Count - 1; i >= 0; i--)
            {
                var l = prLooks[i];
                l.age += dt;
                bool there = PrayerThings.All.Contains(l.t);
                try
                {
                    if (there)
                    {
                        // The host's own is where it is; another PC's is told of it a few times a second and glides after.
                        l.t.drawn = PrayerThings.Follows && (l.t.drawn - l.t.at).sqrMagnitude < 36f ? Vector3.Lerp(l.t.drawn, l.t.at, 1f - Mathf.Exp(-16f * dt)) : l.t.at;
                        l.step?.Invoke(dt);
                        continue;
                    }
                    if (l.gone < 0f) l.gone = 0f;
                    l.gone += dt;
                    if (l.leave != null && l.leave(l.gone) && l.gone < 6f) continue;
                }
                catch (Exception ex) { FxFault("prayer look step " + l.t.id, ex); }
                l.end?.Invoke();
                if (l.root != null) Destroy(l.root.gameObject);
                prLooks.RemoveAt(i);
            }
            PrBishops(dt);
            PrSkyMark(dt);
            PrBitsStep(dt);
        }

        // ---------------------------------------------------------------- the one he is choosing from the sky

        Transform prMark, prMarkRing, prMarkArrow, prMarkWay;
        RagdollPawn prMarked;
        float prMarkAge;

        /// <summary>On the screen of the one who chooses only: a ring under the enemy he is on and an arrow bobbing over the head;
        /// where he points a way (the finger, the candlestick), a row of arrows on the floor.</summary>
        void PrSkyMark(float dt)
        {
            var me = Viewer;
            PrPlaceMark(me, dt);   // (the bell, the choir, the gate: where they will come down, PawnRushSkillFx.PrayerCoins.cs)
            var who = me != null && me.PlanPhaseNow == PlanPhase.Aim && PrayerSky.FromSky(me.PrayerInUse) ? me.PlanTarget : null;
            if (who == null || who.bodies == null)
            {
                if (prMark != null) prMark.gameObject.SetActive(false);
                prMarked = null;
                return;
            }
            if (prMark == null)
            {
                prMark = PrGroup(prRoot, "Sky mark");
                prMarkRing = PrGroup(prMark, "ring");
                PrPart(prMarkRing, PrFlat, PrLight("#FFC93A", 1.7f, texRing), V(0f, 0.04f, 0f), V(2.5f), null, false);
                for (int i = 0; i < 4; i++) PrPart(prMarkRing, PrPlate("sky tip", 0.05f, -0.2f, -0.12f, 0.2f, -0.12f, 0f, 0.24f), PrM("#FFD23F", 0.5f, 0f, 1.4f), E(0f, i * 90f, 0f) * V(0f, 0.06f, 1.24f), Vector3.one, E(90f, i * 90f + 180f, 0f), false);
                prMarkArrow = PrGroup(prMark, "arrow");
                PrPart(prMarkArrow, PrCone, PrM("#FF5A3C", 0.5f, 0f, 1.1f), Vector3.zero, V(0.26f, 0.42f, 0.26f), E(180f, 0f, 0f), false);
                PrPart(prMarkArrow, PrDrum, PrM("#FF5A3C", 0.5f, 0f, 1.1f), Vector3.zero, V(0.1f, 0.3f, 0.1f), null, false);
                prMarkWay = PrGroup(prMark, "way");
                for (int i = 0; i < 6; i++) PrPart(prMarkWay, PrPlate("sky way", 0.05f, -0.42f, -0.26f, 0.42f, -0.26f, 0f, 0.4f), PrM("#FF5A3C", 0.5f, 0f, 1.3f), Vector3.zero, Vector3.one, E(90f, 0f, 0f), false);
            }
            prMark.gameObject.SetActive(true);
            if (who != prMarked)
            {
                prMarked = who;
                prMarkAge = 0f;
                PrSound(PrSnd.Tick, PrAt(who, BodyId.Head), 0.5f, 1.3f, 60f);
            }
            prMarkAge += dt;
            float pop = Kit.EaseOutBack(Mathf.Clamp01(prMarkAge / 0.22f));
            prMark.position = PrFeet(who);
            prMarkRing.localRotation = E(0f, Clock * 70f, 0f);
            prMarkRing.localScale = V(Mathf.Lerp(1.7f, 1f, pop) * (1f + 0.05f * Mathf.Sin(Clock * 8f)));
            prMarkArrow.position = DrawnHead(who) + Vector3.up * (1.05f + 0.13f * Mathf.Abs(Mathf.Sin(Clock * 5f)));
            prMarkArrow.localScale = V(Mathf.Max(0.01f, pop));
            bool line = me.PrayerInUse == PawnRushSkillIds.Skewer, way = line || me.PrayerInUse == PawnRushSkillIds.SaintFinger && me.PlanNote == 1;
            prMarkWay.gameObject.SetActive(way);
            if (!way) return;
            Vector3 d = me.PlanDir;
            d.y = 0f;
            if (d.sqrMagnitude < 0.01f) return;
            prMarkWay.rotation = Quaternion.LookRotation(d.normalized);
            float run = Mathf.Repeat(Clock * 1.6f, 1f);
            for (int i = 0; i < prMarkWay.childCount; i++)
            {
                float z = line ? (i - 3f + run) * 1.5f : 1.2f + (i + run) * 0.95f, edge = Mathf.Clamp01(Mathf.Min(i + run, 6f - i - run));
                var q = prMarkWay.GetChild(i);
                q.localPosition = V(0f, 0.07f, z);
                q.localScale = V(Mathf.Max(0.01f, edge));
            }
        }

        /// <summary>This drawing goes: hidden pieces shown again, loops stopped, and the things free to be drawn by the next.</summary>
        void DestroyPrayer()
        {
            foreach (var l in prLooks)
            {
                try { l.end?.Invoke(); }
                catch (Exception ex) { FxFault("prayer look end " + l.t.id, ex); }
                l.t.look = null;
            }
            prLooks.Clear();
            foreach (var b in prBishops.Values) if (b.voice != null) Destroy(b.voice);
            prBishops.Clear();
        }

        /// <summary>The cartoon flash of a blow, small enough to leave the face that got it to be seen.</summary>
        void PrFlash(Vector3 at, float size) => CmFlash(at, size * 0.42f);

        static bool PrBusy(RagdollPawn p) => p.PrayerLaying || p.Praying || p.PrayerRising || p.PrayerGift != 0 || p.PrayerInUse != 0 || p.PrayerCollects;

        static bool PrAnyBishop()
        {
            foreach (var p in RagdollPawn.All) if (p != null && PrBusy(p)) return true;
            return false;
        }

        // ---------------------------------------------------------------- the bishop: praying, what he holds

        sealed class PrBishop
        {
            public RagdollPawn who;
            public PrAltar altar;   // his mat, candles and light (PawnRushSkillFx.PrayerAltar.cs)
            public AudioSource voice;   // what he prays (PrVoiceStep)
            public Transform gift, pole, book, walk;   // (walk: the tithe's pole, PrWalkPole)
            public float poleK, giftAge;
            public int gifted;
            public Vector3 poleUp = Vector3.up;
        }

        readonly Dictionary<RagdollPawn, PrBishop> prBishops = new Dictionary<RagdollPawn, PrBishop>();
        static readonly string[] prTone = { "#FFF3D0", "#FFF0C4", "#FFE08A", "#FFC23A" };   // (1 white, 2 pale gold, 3 gold)

        void PrBishops(float dt)
        {
            foreach (var p in RagdollPawn.All)
            {
                if (p == null || p.bodies == null) continue;
                if (!prBishops.TryGetValue(p, out var b))
                {
                    if (!PrBusy(p)) continue;
                    prBishops[p] = b = new PrBishop { who = p };
                }
                PrVoiceStep(b, dt);
                PrAltarStep(b, dt);
                PrGiftOver(b, dt);
                PrPole(b, dt);
                PrWalkPole(b, dt);
                PrBookInHand(b, dt);
            }
        }

        /// <summary>What he has drawn turns over his head until he uses it.</summary>
        void PrGiftOver(PrBishop b, float dt)
        {
            int id = b.who.PrayerGift;
            if (id != b.gifted)
            {
                if (b.gift != null) Destroy(b.gift.gameObject);
                b.gift = null;
                b.gifted = id;
                b.giftAge = 0f;
                if (id != 0)
                {
                    b.gift = PrGroup(prRoot, "Gift " + id);
                    var tone = prTone[Mathf.Clamp(PawnRushPrayer.StepOf(id), 0, 3)];
                    PrPart(b.gift, PrBall, PrClear(tone, 0.16f), Vector3.zero, V(0.3f), null, false);
                    var icon = PrGroup(b.gift, "icon");
                    try { PrIcon(id, icon); }
                    catch (Exception ex) { FxFault("prayer icon", ex); }
                }
            }
            if (b.gift == null) return;
            b.giftAge += dt;
            float left = b.who.PrayerGiftLeft;
            float pop = Kit.EaseOutBack(Mathf.Clamp01(b.giftAge / 0.3f));
            bool blink = left > 0f && left < 4f && Mathf.Repeat(Clock * (left < 2f ? 8f : 4f), 1f) < 0.35f;
            bool choosing = b.who.PrayerInUse == id || (id == PawnRushSkillIds.HandBell && b.who.HandBellOut != null);   // (the bell is in his hand)
            b.gift.gameObject.SetActive(!blink && !choosing && b.who.skin != null);
            b.gift.position = PrAt(b.who, BodyId.Head) + Vector3.up * (0.92f + 0.05f * Mathf.Sin(Clock * 2.6f));
            b.gift.localScale = V(Mathf.Max(0.01f, pop));
            var turn = b.gift.Find("icon");
            if (turn != null) turn.localRotation = E(0f, Clock * 90f, 0f);
        }

        // ---------------------------------------------------------------- the pole in his hands

        const float PoleLong = 2.3f;

        void PrPole(PrBishop b, float dt)
        {
            var p = b.who;
            bool on = p.PrayerInUse == PawnRushSkillIds.Pole;
            if (!on)
            {
                if (b.pole != null) { Destroy(b.pole.gameObject); b.pole = null; }
                return;
            }
            if (b.pole == null)
            {
                b.pole = PrGroup(prRoot, "Pole");
                PrPoleModel(b.pole);
                b.poleUp = Vector3.up;
            }
            // Laid along the line of the two hands when they hold it across; upright in the right hand else; over the head and
            // down in a blow: the hands carry it, so the wood follows them.
            Vector3 l = PrAt(p, BodyId.HandL), r = PrAt(p, BodyId.HandR), f = p.Facing;
            bool across = p.PoleAcross, strike = (p.PlanNote & 32) != 0;
            Vector3 side = Vector3.Cross(Vector3.up, f), mid = (l + r) * 0.5f;
            Vector3 chest = PrAt(p, BodyId.Chest);
            Vector3 want;
            Vector3 at;
            if (strike)
            {
                Vector3 hand = (mid - chest);
                float up = Mathf.Clamp(Vector3.Dot(hand.normalized, Vector3.up), -1f, 1f);
                want = Vector3.Slerp(f, Vector3.up - f * 0.5f, Mathf.InverseLerp(-0.35f, 0.75f, up)).normalized;
                at = mid + want * (PoleLong * 0.33f);
            }
            else if (across)
            {
                want = side;
                at = mid + f * 0.06f;
            }
            else
            {
                want = (Vector3.up * 0.9f + side * 0.22f + f * 0.16f).normalized;
                at = r + want * 0.18f;
            }
            float ease = 1f - Mathf.Exp(-(strike ? 60f : 22f) * dt);
            if (Vector3.Dot(b.poleUp, want) < -0.2f) want = -want;
            b.poleUp = Vector3.Slerp(b.poleUp, want, ease).normalized;
            b.pole.SetPositionAndRotation(at, Quaternion.FromToRotation(Vector3.up, b.poleUp));
            // It cracks a little more with every hit: a shiver, then splinters stand out.
            int hits = p.PoleHitsMade;
            for (int i = 0; i < b.pole.childCount; i++)
            {
                var c = b.pole.GetChild(i);
                if (c.name.StartsWith("crack")) c.gameObject.SetActive(hits > int.Parse(c.name.Substring(5)));
            }
        }

        void PrPoleModel(Transform at)
        {
            var wood = PrM("#8A5A2E", 0.45f);
            PrPart(at, PrLathe("pole", 14, 0f, -1.15f, 0.045f, -1.15f, 0.05f, -1.1f, 0.047f, -0.6f, 0.052f, -0.2f, 0.049f, 0.3f, 0.052f, 0.8f, 0.046f, 1.1f, 0.042f, 1.15f, 0f, 1.15f), wood, Vector3.zero, Vector3.one);
            var gold = PrM("#E3AE3D", 0.78f, 0.9f);
            foreach (float y in new[] { -1.12f, 1.02f })
            {
                PrPart(at, PrLathe("polecap", 16, 0f, 0f, 0.066f, 0f, 0.072f, 0.02f, 0.066f, 0.05f, 0.06f, 0.09f, 0.066f, 0.12f, 0f, 0.13f), gold, V(0f, y, 0f), Vector3.one);
            }
            var wrap = PrM("#B5342C", 0.2f);
            PrPart(at, PrDrum, wrap, V(0f, -0.18f, 0f), V(0.058f, 0.36f, 0.058f));
            // Splinters that show as it wears (after the 2nd, 3rd, 4th, 5th hit).
            var pale = PrM("#E9C796", 0.2f);
            for (int i = 0; i < 8; i++)
            {
                var s = PrPart(at, PrCone, pale, V(0.045f * Mathf.Cos(i * 2.1f), 0.24f + 0.07f * (i % 3), 0.045f * Mathf.Sin(i * 2.1f)), V(0.014f, 0.11f, 0.014f), E(40f * Mathf.Sin(i * 1.7f), i * 77f, 50f));
                s.name = "crack" + (1 + i / 2);
            }
        }

        // ---------------------------------------------------------------- the confession book in his hand

        void PrBookInHand(PrBishop b, float dt)
        {
            var p = b.who;
            bool on = p.PrayerInUse == PawnRushSkillIds.Confession;
            if (!on)
            {
                if (b.book != null) { Destroy(b.book.gameObject); b.book = null; }
                return;
            }
            bool open = p.PlanPhaseNow == PlanPhase.Active;
            if (b.book != null && b.book.name != (open ? "open" : "shut")) { Destroy(b.book.gameObject); b.book = null; }
            if (b.book == null)
            {
                b.book = PrGroup(prRoot, open ? "open" : "shut");
                PrBookModel(b.book, open);
            }
            Vector3 f = p.Facing;
            if (open)
            {
                Vector3 hand = PrAt(p, BodyId.HandL);
                b.book.SetPositionAndRotation(hand + f * 0.13f + Vector3.up * 0.08f, Quaternion.LookRotation(-f, Vector3.up) * E(-38f, 0f, 3f * Mathf.Sin(Clock * 2.4f)));
            }
            else
            {
                Vector3 hand = PrAt(p, BodyId.HandR), arm = PrAt(p, BodyId.ArmR);
                Vector3 way = (hand - arm).sqrMagnitude > 1e-4f ? (hand - arm).normalized : f;
                b.book.SetPositionAndRotation(hand + way * 0.2f, Quaternion.LookRotation(way, Vector3.up) * E(90f, 0f, 0f));
            }
        }

        /// <summary>A fat old book: red leather, gold corners and clasp, thick pages; open, both halves lie apart with lines of
        /// writing on them. Its middle at 0, the pages looking along -Z.</summary>
        void PrBookModel(Transform at, bool open)
        {
            var leather = PrM("#7E2A22", 0.42f);
            var gold = PrM("#E3AE3D", 0.78f, 0.9f);
            var paper = PrM("#F4E8CB", 0.12f);
            var ink = PrM("#5A4632", 0.1f);
            if (!open)
            {
                PrPart(at, PrBox(0.42f, 0.54f, 0.03f, 0.014f), leather, V(0f, 0f, 0.075f), Vector3.one);
                PrPart(at, PrBox(0.42f, 0.54f, 0.03f, 0.014f), leather, V(0f, 0f, -0.075f), Vector3.one);
                PrPart(at, PrBox(0.05f, 0.54f, 0.17f, 0.02f), leather, V(-0.205f, 0f, 0f), Vector3.one);
                PrPart(at, PrBox(0.37f, 0.49f, 0.13f, 0.01f), paper, V(0.01f, 0f, 0f), Vector3.one);
                foreach (float x in new[] { -0.17f, 0.17f })
                    foreach (float y in new[] { -0.23f, 0.23f })
                        foreach (float z in new[] { -0.092f, 0.092f })
                            PrPart(at, PrBox(0.09f, 0.09f, 0.012f, 0.005f), gold, V(x, y, z), Vector3.one);
                PrPart(at, PrBox(0.05f, 0.09f, 0.2f, 0.012f), gold, V(0.215f, 0f, 0f), Vector3.one);
                PrPart(at, PrPlate("boss", 0.02f, 0f, 0.09f, -0.07f, 0f, 0f, -0.09f, 0.07f, 0f), gold, V(0f, 0f, -0.095f), Vector3.one);
                return;
            }
            foreach (int s in new[] { -1, 1 })
            {
                var half = PrGroup(at, "half", Vector3.zero, E(0f, 16f * s, 0f));
                PrPart(half, PrBox(0.4f, 0.54f, 0.026f, 0.012f), leather, V(0.21f * s, 0f, 0.05f), Vector3.one);
                PrPart(half, PrBox(0.36f, 0.49f, 0.06f, 0.012f), paper, V(0.19f * s, 0f, 0.008f), Vector3.one);
                for (int i = 0; i < 7; i++)
                    PrPart(half, PrBox(0.27f - (i % 3 == 2 ? 0.09f : 0f), 0.014f, 0.004f, 0.001f), ink, V((0.19f - (i % 3 == 2 ? 0.045f : 0f) * s) * s, 0.17f - i * 0.056f, -0.024f), Vector3.one, null, false);
                foreach (float y in new[] { -0.24f, 0.24f })
                    PrPart(half, PrBox(0.08f, 0.08f, 0.034f, 0.006f), gold, V(0.385f * s, y, 0.05f), Vector3.one);
            }
        }

        // ---------------------------------------------------------------- the moments

        void PrayerFx(SkillFxEvent e)
        {
            if (kit == null) return;
            if (prRoot == null)
            {
                prRoot = new GameObject("Prayer").transform;
                prRoot.SetParent(root, false);
            }
            PrSoundsWarm();
            var by = e.by;
            int id = Mathf.RoundToInt(e.size);
            switch (e.count)
            {
                case RagdollPawn.PrayStart:
                    // The mat shaken out and thrown down, the two candlesticks and the book set on it.
                    PrSound(PrSnd.Cloth, e.at, 0.85f, 1f, 40f);
                    PrSound(PrSnd.Tick, e.at, 0.4f, 0.55f, 25f, 0.56f);
                    PrSound(PrSnd.Tick, e.at, 0.4f, 0.6f, 25f, 0.66f);
                    PrSound(PrSnd.Thud, e.at, 0.25f, 1.7f, 25f, 0.8f);
                    break;
                case RagdollPawn.PrayKneel:
                    // Down on his knees; from here on the whole match hears him (PrVoiceStep).
                    PrSound(PrSnd.Thud, e.at, 0.4f, 1.5f, 30f);
                    RealPuff(e.at, CmDust, 4, 0.3f, 0.16f, 0.35f);
                    break;
                case RagdollPawn.PrayHeard:
                    PrHeardFx(e, Mathf.Clamp(id, 1, 3));
                    break;
                case RagdollPawn.PrayStep:
                {
                    int step = Mathf.Clamp(id, 1, 3);
                    string c = prTone[step];
                    if (step == 3) break;   // (heard at once: PrHeardFx)
                    PrSound(PrSnd.Bell, e.at, 0.26f + 0.06f * step, step == 1 ? 1.33f : 1f, 400f);   // (one soft toll for each step)
                    if (by == null) break;
                    Vector3 feet = PrFeet(by);
                    PrRingOut(feet + Vector3.up * 0.05f, 0.5f, 2.6f + 0.9f * step, c, 1.1f);
                    for (int i = 0; i < 8 + 6 * step; i++)
                    {
                        // A slow spray of light, not a bang.
                        float a = i * Mathf.PI * 2f / (8 + 6 * step);
                        PrBitAt(PrStar, PrM(c, 0.6f, 0.2f, 1.7f), feet + V(Mathf.Cos(a) * 0.7f, 0.1f, Mathf.Sin(a) * 0.7f), V(Mathf.Cos(a) * 0.35f, 1.1f + 0.4f * step, Mathf.Sin(a) * 0.35f), V(0.06f), 1.6f, 0.4f, 0.5f, 120f);
                    }
                    PrWord(step + "단계", e.at + Vector3.up * 1.1f, Vector3.up * 0.3f, Hex(c), 0.3f, 1.5f, 0.1f);
                    break;
                }
                case RagdollPawn.PrayLost:
                case RagdollPawn.PrayNothing:
                    if (by != null && prBishops.TryGetValue(by, out var cut) && cut.altar != null) cut.altar.lost = e.count == RagdollPawn.PrayLost;
                    RealPuff(e.at, CmDust, 7, 0.4f, 0.3f, 0.5f);
                    if (e.count == RagdollPawn.PrayLost)
                    {
                        // His voice stops in the middle of a word; the candlesticks clatter down, the mat flies.
                        PrSound(PrSnd.Cloth, e.at, 0.7f, 1.25f, 40f);
                        PrSound(PrSnd.Lock, e.at, 0.7f, 1.3f, 40f, 0.12f);
                        PrSound(PrSnd.Tick, e.at, 0.7f, 0.5f, 40f, 0.3f);
                    }
                    else PrSound(PrSnd.Fail, e.at, 0.6f, 1f, 30f);
                    if (e.count == RagdollPawn.PrayLost)
                        for (int i = 0; i < 16; i++)
                            PrBitAt(PrStar, PrM("#FFE9A8", 0.5f, 0f, 1f), e.at, Random.onUnitSphere * 3f + Vector3.up * 2f, V(0.07f), 0.8f);
                    break;
                case RagdollPawn.PrayDraw:
                    PrDrawn(e, id);
                    break;
                case RagdollPawn.PrayGone:
                    PrSound(PrSnd.Pop, e.at, 0.5f, 0.7f, 25f);
                    RealPuff(e.at + Vector3.up * 0.9f, CmDust, 5, 0.2f, 0.2f, 0.4f);
                    break;
                case RagdollPawn.PrayMiss:
                    if (id == PawnRushSkillIds.Roulette)
                    {
                        PrSound(PrSnd.Fail, e.at, 0.5f, 1.2f, 20f);
                        if (by != null) SayBubble(by, $"동전이 모자라… ({Mathf.RoundToInt(e.normal.x)}/{Mathf.RoundToInt(e.normal.y)})", 1.3f, 0.22f);
                        break;
                    }
                    PrSound(PrSnd.Swish, e.at, 0.5f, 1.1f, 25f);
                    break;
                case RagdollPawn.PraySwing:
                    if (id == PawnRushSkillIds.HandBell) { PrBellRings(e); break; }
                    PrSound(PrSnd.Swish, e.at, 0.7f, id == PawnRushSkillIds.Pole ? 0.85f : 1.1f, 25f);
                    break;
                case RagdollPawn.PrayBonk:
                {
                    PrSound(PrSnd.Bonk, e.at, 1f, Random.Range(0.94f, 1.06f), 45f);
                    PrFlash(e.at, 0.9f);
                    for (int i = 0; i < 9; i++)
                        PrBitAt(PrStar, PrM("#FFD23F", 0.6f, 0.2f, 1.4f), e.at, Quaternion.Euler(0f, i * 40f, 0f) * V(2.4f, 1.8f, 0f), V(0.1f), 0.6f, 6f);
                    PrWord("딱!", e.at + Vector3.up * 0.45f, Vector3.up * 0.6f, Hex("#FFD23F"), 0.42f, 0.7f, 0.3f, Random.Range(-14f, 14f));
                    Shake(0.05f * PrNear(e.at, 14f), 0.16f);
                    PrBump(e.target);
                    if (kit != null && e.target != null) kit.Daze(e.target, 0f, 0.8f);
                    PrSplinters(e.at, 3 + Mathf.RoundToInt(e.normal.x));
                    break;
                }
                case RagdollPawn.PrayBreak:
                {
                    if (id == PawnRushSkillIds.TitheWalk)
                    {
                        // The sack bursts open as he falls (the coins on the floor: PrPile).
                        PrSound(PrSnd.Coin, e.at, 1f, 0.85f, 45f);
                        PrSound(PrSnd.Coin, e.at, 0.8f, 1.15f, 45f, 0.12f);
                        PrCoins(e.at, 10 + 2 * Mathf.RoundToInt(e.normal.x), 3.6f);
                        PrWord("와르르!", e.at + Vector3.up * 1.1f, Vector3.up * 0.6f, Hex("#FFC93C"), 0.42f, 1.1f, 0.2f);
                        if (by != null) SayBubble(by, "내 헌금!!", 1.3f, 0.25f);
                        break;
                    }
                    PrSound(PrSnd.Snap, e.at, 0.95f, 1f, 40f);
                    PrSplinters(e.at, 14);
                    var half = PrMesh("polehalf", () => CmLathe(new[] { new Vector2(0f, -0.5f), new Vector2(0.05f, -0.5f), new Vector2(0.05f, 0.42f), new Vector2(0.02f, 0.56f), new Vector2(0f, 0.6f) }, 12, "h"));
                    for (int i = 0; i < 2; i++)
                        PrBitAt(half, PrM("#8A5A2E", 0.45f), e.at, V(i == 0 ? 1.8f : -1.6f, 4.4f, 0.8f) + e.dir * 1.4f, Vector3.one, 2f, 9.8f, 0f, 700f, true);
                    PrWord("뚝!", e.at + Vector3.up * 0.7f, Vector3.up * 0.5f, Hex("#E9C796"), 0.4f, 0.9f);
                    break;
                }
                case RagdollPawn.PrayCast: PrCastFx(e, id); break;
                case RagdollPawn.PrayHit: PrHitFx(e, id); break;
            }
        }

        float PrNear(Vector3 at, float reach)
        {
            var cam = ViewCamera;
            return cam == null ? 0f : Mathf.Clamp01(1f - (cam.transform.position - at).magnitude / reach);
        }

        static Mesh PrStar => PrPlate("star", 0.22f, 0f, 1f, -0.235f, 0.324f, -0.951f, 0.309f, -0.38f, -0.124f, -0.588f, -0.809f, 0f, -0.4f, 0.588f, -0.809f, 0.38f, -0.124f, 0.951f, 0.309f, 0.235f, 0.324f);

        void PrRingOut(Vector3 at, float from, float to, string hex, float life)
        {
            var ring = PrPart(prRoot, PrFlat, PrLight(hex, 1.2f, texRing), at, V(from), null, false);
            var f = kit.Run(life, (fx, d) =>
            {
                float t = Mathf.Clamp01(fx.age / life);
                if (ring == null) return false;
                ring.position = at;
                ring.localScale = V(Mathf.Lerp(from, to, 1f - (1f - t) * (1f - t)) * 2f) * (t < 0.98f ? 1f : 0.01f);
                ring.GetComponent<MeshRenderer>().sharedMaterial = PrLight(hex, Mathf.Round(12f * (1f - t)) / 10f, texRing);
                return true;
            });
            f.end = () => { if (ring != null) Destroy(ring.gameObject); };
        }

        void PrSplinters(Vector3 at, int n)
        {
            for (int i = 0; i < n; i++)
                PrBitAt(PrCone, PrM(i % 2 == 0 ? "#8A5A2E" : "#E9C796", 0.3f), at, Random.onUnitSphere * 2.4f + Vector3.up * 2f, V(0.02f, Random.Range(0.08f, 0.2f), 0.02f), 0.9f, 9.8f, 0f, 900f, true);
        }

        /// <summary>A lump swelling out of a struck head, red and shining, going down after a while.</summary>
        void PrBump(RagdollPawn who)
        {
            if (who == null) return;
            var bump = PrGroup(prRoot, "Bump");
            PrPart(bump, PrBall, PrM("#F0828C", 0.75f), Vector3.zero, V(0.11f, 0.15f, 0.11f), null, false);
            PrPart(bump, PrBall, PrM("#FFD2D0", 0.85f), V(0.03f, 0.09f, -0.05f), V(0.03f), null, false);
            float side = Random.Range(-0.1f, 0.1f);
            const float Life = 2.6f;
            var f = kit.Run(Life, (fx, d) =>
            {
                if (who == null || bump == null) return false;
                float k = Kit.EaseOutBack(Mathf.Clamp01(fx.age / 0.25f)) * Mathf.Clamp01((Life - fx.age) / 0.5f);
                Vector3 up = HeadUp(who);
                bump.SetPositionAndRotation(DrawnHead(who) + up * 0.46f + Vector3.Cross(up, who.Facing) * side, Quaternion.FromToRotation(Vector3.up, up));
                bump.localScale = V(Mathf.Max(0.01f, k * (1f + 0.08f * Mathf.Sin(fx.age * 12f))));
                return true;
            });
            f.end = () => { if (bump != null) Destroy(bump.gameObject); };
        }

        /// <summary>The gacha: a capsule falls down the light, bursts, and what was in it turns over his head.</summary>
        void PrDrawn(SkillFxEvent e, int id)
        {
            var who = e.by;
            if (who == null) return;
            int step = Mathf.Clamp(PawnRushPrayer.StepOf(id), 1, 3);
            string c = prTone[step];
            Vector3 at = PrAt(who, BodyId.Head) + Vector3.up * 0.95f;
            PrSound(PrSnd.Pop, at, 0.8f, 1f, 40f);
            PrSound(PrSnd.Fanfare, at, 0.55f + 0.12f * step, 1f, 40f);
            PrFlash(at, 0.7f + 0.3f * step);
            PrRingOut(PrFeet(who) + Vector3.up * 0.05f, 0.4f, 1.8f + step, c, 0.5f);
            for (int k = 0; k < 2; k++)
            {
                // The two halves of the capsule fly apart.
                var half = PrLathe("capsule", 20, 0.3f, 0f, 0.28f, 0.11f, 0.2f, 0.22f, 0.1f, 0.28f, 0f, 0.3f);
                PrBitAt(half, PrM(k == 0 ? c : "#FFFFFF", 0.8f), at, V(k == 0 ? 1.6f : -1.6f, 2.6f, 0.4f), Vector3.one, 1.1f, 9.8f, 0f, 700f);
            }
            for (int i = 0; i < 14 + 8 * step; i++)
                PrBitAt(PrBox(0.05f, 0.03f, 0.008f, 0.002f), PrM(prParty[i % prParty.Length], 0.4f, 0f, 0.3f), at, Random.onUnitSphere * 2.6f + Vector3.up * 1.6f, Vector3.one, 1.4f, 5f, 1.6f, 900f);
            PrWord(PawnRushSkillBook.Name(id) + "!", at + Vector3.up * 0.5f, Vector3.up * 0.28f, Hex(c), 0.3f, 1.7f, 0.1f);
        }

        static readonly string[] prParty = { "#FF5A5F", "#FFD23F", "#3DB2FF", "#5FD068", "#C77DFF", "#FFFFFF" };
    }
}
