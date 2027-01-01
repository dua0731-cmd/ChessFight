using System.Collections.Generic;
using ChessFight.Gameplay;
using ChessFight.Game;
using UnityEngine;
using Kit = ChessFight.RagdollLab.SkillInkKit;
using Random = UnityEngine.Random;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// R1251: where the bishop prays (dy 2026-12-30 20:16: "돗자리를 깔던지 아무튼 기도할 수 있는 환경을 비숍이 만드는 거고 … 사운드는 좀 더 성스러운
    /// 느낌으로 바꿔야 돼. 애니메이션도 그렇고"): a red mat he rolls out, two tall candles, an open book; then, step by step, a halo, small
    /// candles round him, one thin shaft of light in which he rises; golden rays on the floor, the other shafts and the glory come
    /// only when he has been heard. Quiet and in earnest (dy 2026-12-31 04:52: "그냥 성스럽게 기도하는 건데 웃기도록"): nothing hops,
    /// steams or burns. His voice too. Drawn from the piece's own public state alone, so every PC shows it.
    /// </summary>
    public sealed partial class PawnRushSkillFx
    {
        const float MatLong = 1.62f, MatWide = 1.02f, MatBack = -0.62f;

        sealed class PrAltar
        {
            public Transform root, lie, cloth, roll, book, rose, ring, glow, rays, halo, halo2, glory;
            public readonly List<Transform> sticks = new List<Transform>(), small = new List<Transform>(), flames = new List<Transform>();
            public float lit, leave = -1f, mote, down, spin, s1, s2, s3, light, beam, room = 2.05f;
            public bool lost;
            public Vector3 at;
            // How far his clock (PrayerAct) was last frame, how high the mat hangs, where the halo is.
            public float act = -1f, high;
            public Vector3 haloAt;
        }

        Texture2D prCloth, prGlory, prFlameTex, prShaft;

        static float PrEdge(float d, float soft) => Mathf.Clamp01(0.5f - d / soft);
        static Color PrOver(Color under, Color over, float k) { k *= over.a; return new Color(Mathf.Lerp(under.r, over.r, k), Mathf.Lerp(under.g, over.g, k), Mathf.Lerp(under.b, over.b, k), Mathf.Max(under.a, k)); }

        void PrAltarPictures()
        {
            if (prCloth != null) return;
            Color flameEdge = Hex("#FF7418"), flameBody = Hex("#FFB92E"), flameCore = Hex("#FFFBE6"), flameFoot = Hex("#7FB2FF");
            prCloth = Tex(160, 256, TextureWrapMode.Clamp, (u, v) =>
            {
                float x = (u - 0.5f) * MatWide, y = (v - 0.5f) * MatLong, ax = Mathf.Abs(x), ay = Mathf.Abs(y), half = MatWide * 0.5f, end = MatLong * 0.5f;
                Color red = Hex("#8E1626"), deep = Hex("#5E0D1B"), gold = Hex("#E8B64C"), cream = Hex("#F6EBCF"), brown = Hex("#5A2F1C");
                // The field with a faint lattice of gold thread.
                Color c = red;
                float a = Mathf.Abs(Mathf.Repeat((x + y) / 0.12f, 1f) - 0.5f), b = Mathf.Abs(Mathf.Repeat((x - y) / 0.12f, 1f) - 0.5f);
                c = PrOver(c, gold, 0.3f * Mathf.Max(PrEdge(a - 0.05f, 0.08f), PrEdge(b - 0.05f, 0.08f)));
                // The middle: a lozenge with a bishop's hat, its cut across.
                float loz = ax / 0.27f + ay / 0.4f - 1f;
                c = PrOver(c, gold, PrEdge(loz - 0.09f, 0.04f));
                c = PrOver(c, deep, PrEdge(loz, 0.04f));
                float hat = Mathf.Sqrt(Sq(x / 0.095f) + Sq((y + 0.01f) / (y > -0.01f ? 0.2f : 0.11f))) - 1f, cut = Mathf.Abs((x - 0.02f) * 0.8f - (y - 0.06f) * 0.6f) - 0.012f;
                c = PrOver(c, cream, PrEdge(hat, 0.1f));
                if (hat < 0.05f && y > 0f) c = PrOver(c, deep, PrEdge(cut, 0.012f));
                c = PrOver(c, gold, PrEdge(Mathf.Max(ax - 0.12f, Mathf.Abs(y + 0.15f) - 0.018f), 0.012f));
                // A chessboard's edge at both ends.
                float band = Mathf.Abs(ay - (end - 0.17f)) - 0.085f;
                if (band < 0f)
                {
                    int i = Mathf.FloorToInt((x + half) / 0.085f), j = Mathf.FloorToInt((ay - (end - 0.255f)) / 0.085f);
                    c = ((i + j) & 1) == 0 ? cream : brown;
                }
                c = PrOver(c, gold, PrEdge(Mathf.Abs(band - 0.012f) - 0.01f, 0.01f));
                // The gold hem.
                float hem = Mathf.Max(ax - half, ay - end);
                c = PrOver(c, gold, PrEdge(-hem - 0.045f, 0.012f));
                c = PrOver(c, deep, PrEdge(Mathf.Abs(hem + 0.052f) - 0.006f, 0.01f));
                c.a = 1f;
                return c;
            });
            prFlameTex = Tex(48, 96, TextureWrapMode.Clamp, (u, v) =>
            {
                // A candle's flame: blue at the wick, white hot within, orange at the edge, thin at the tip.
                float x = Mathf.Abs(u - 0.5f) * 2f;
                float w = 0.82f * (v < 0.27f ? Mathf.Sqrt(Mathf.Clamp01(1f - Sq((v - 0.27f) / 0.27f))) : Mathf.Pow(Mathf.Clamp01(1f - (v - 0.27f) / 0.73f), 1.2f));
                float d = x / Mathf.Max(0.03f, w), core = Mathf.Clamp01(1.2f - d * 1.35f - Mathf.Max(0f, v - 0.42f) * 1.5f);
                var c = Color.Lerp(flameEdge, flameBody, Mathf.Clamp01(1.25f - d));
                c = Color.Lerp(c, flameCore, core);
                c = Color.Lerp(c, flameFoot, 0.6f * Mathf.Clamp01(1f - v / 0.13f));
                c.a = Mathf.Clamp01((1f - d) * 2.6f) * Mathf.Clamp01(w * 9f);
                return c;
            });
            // A shaft of light: soft at its sides, thinning out high up and at its foot.
            prShaft = Tex(64, 128, TextureWrapMode.Clamp, (u, v) => White(Mathf.Exp(-Sq((u - 0.5f) / 0.19f)) * Mathf.Clamp01(1f - Mathf.Abs(u - 0.5f) * 2.02f) * Mathf.Pow(1f - v, 1.1f) * Mathf.SmoothStep(0.25f, 1f, v * 9f)));
            prGlory = Tex(256, 256, TextureWrapMode.Clamp, (u, v) =>
            {
                float x = (u - 0.5f) * 2f, y = (v - 0.5f) * 2f, r = Mathf.Sqrt(x * x + y * y), a = Mathf.Atan2(y, x);
                float big = Mathf.Pow(Mathf.Abs(Mathf.Cos(a * 8f)), 14f), little = Mathf.Pow(Mathf.Abs(Mathf.Sin(a * 8f)), 22f), hair = Mathf.Pow(Mathf.Abs(Mathf.Cos(a * 24f)), 8f) * 0.25f;
                float fall = Mathf.Clamp01((1f - r) / 0.75f), core = Mathf.Clamp01((r - 0.2f) / 0.08f);
                float k = core * (big * fall + little * Mathf.Clamp01((0.72f - r) / 0.5f) * 0.8f + hair * fall * fall) + 0.9f * PrEdge(Mathf.Abs(r - 0.24f) - 0.016f, 0.02f) + 0.3f * Mathf.Clamp01(1f - r / 0.75f) * Mathf.Clamp01(1f - r / 0.75f);
                return White(k);
            });
        }

        Material PrPicture(string key, Texture2D tex, bool lit, float alpha = 1f, float bright = 1f)
        {
            if (prMats.TryGetValue(key, out var m) && m != null) return m;
            var c = new Color(bright, bright, bright, alpha);
            m = lit ? LitMaterials.NewLit(c, 0.12f) : LitMaterials.NewUnlit(c);
            m.mainTexture = tex;
            if (!lit) LitMaterials.MakeTransparent(m);
            m.SetFloat("_Cull", 0f);
            m.hideFlags = HideFlags.HideAndDontSave;
            return prMats[key] = m;
        }

        PrAltar PrMakeAltar(RagdollPawn p)
        {
            PrAltarPictures();
            var a = new PrAltar { root = PrGroup(prRoot, "Prayer altar"), at = p.PlanPoint };
            a.lie = PrGroup(a.root, "lie");
            var gold = PrM("#E3AE3D", 0.78f, 0.9f);
            // The mat: it grows out of its back edge as the roll before it runs.
            a.cloth = PrGroup(a.lie, "cloth", V(0f, 0f, MatBack));
            PrPart(a.cloth, PrBox(MatWide, 0.018f, MatLong, 0.006f), PrM("#C9952F", 0.4f, 0.3f), V(0f, 0.01f, MatLong * 0.5f), Vector3.one);
            PrPart(a.cloth, PrFlat, PrPicture("prayer mat", prCloth, true), V(0f, 0.0215f, MatLong * 0.5f), V(MatWide * 0.985f, 1f, MatLong * 0.99f), null, false);
            var fringe = PrJoin("prayer fringe", () =>
            {
                var one = kit.RoundBox(new Vector3(0.022f, 0.008f, 0.075f), 0.003f);
                var list = new (Mesh, Matrix4x4)[36];
                for (int i = 0; i < 18; i++)
                    for (int e = 0; e < 2; e++)
                        list[i * 2 + e] = (one, Matrix4x4.TRS(V((i - 8.5f) * 0.057f, 0.008f, e == 0 ? -0.03f : MatLong + 0.03f), E(0f, (i % 3 - 1) * 7f, 0f), Vector3.one));
                return list;
            });
            PrPart(a.cloth, fringe, PrM("#F3DFA6", 0.2f), Vector3.zero, Vector3.one, null, false);
            a.roll = PrGroup(a.root, "roll");
            PrPart(a.roll, PrDrum, PrM("#7C1322", 0.2f), V(-MatWide * 0.5f, 0f, 0f), V(1f, MatWide, 1f), E(0f, 0f, -90f));
            foreach (float x in new[] { -0.47f, 0.47f }) PrPart(a.roll, PrDrum, PrM("#E8B64C", 0.4f, 0.3f), V(x - 0.02f, 0f, 0f), V(1.04f, 0.04f, 1.04f), E(0f, 0f, -90f));
            // Two tall candles before him, the open book between them on a low stand.
            foreach (float x in new[] { -0.66f, 0.66f })
            {
                var s = PrGroup(a.lie, "stick", V(x, 0f, 0.66f));
                PrPart(s, PrLathe("prayerstick", 18, 0f, 0f, 0.13f, 0f, 0.13f, 0.025f, 0.06f, 0.05f, 0.028f, 0.09f, 0.022f, 0.2f, 0.045f, 0.23f, 0.045f, 0.25f, 0.022f, 0.28f, 0.024f, 0.46f, 0.075f, 0.5f, 0.078f, 0.53f, 0f, 0.53f), gold, Vector3.zero, Vector3.one);
                PrPart(s, PrDrum, PrM("#FBF3DC", 0.5f), V(0f, 0.52f, 0f), V(0.034f, 0.24f, 0.034f));
                a.flames.Add(PrFlame(s, V(0f, 0.77f, 0f), 0.01f));
                a.sticks.Add(s);
            }
            a.book = PrGroup(a.lie, "book", V(0f, 0f, 0.62f));
            PrPart(a.book, PrBox(0.44f, 0.05f, 0.3f, 0.015f), PrM("#6B3E22", 0.35f), V(0f, 0.045f, 0f), Vector3.one, E(-24f, 0f, 0f));
            foreach (float x in new[] { -0.17f, 0.17f }) PrPart(a.book, PrBox(0.04f, 0.16f, 0.04f, 0.01f), PrM("#5A3219", 0.35f), V(x, 0.07f, 0.1f), Vector3.one);
            var pages = PrGroup(a.book, "pages", V(0f, 0.115f, -0.01f), E(64f, 0f, 0f));
            pages.localScale = V(0.52f);
            PrBookModel(pages, true);
            // Small candles in a ring: four with the first step, eight more with the second.
            for (int i = 0; i < 12; i++)
            {
                bool first = i < 4;
                float turn = first ? 45f + i * 90f : 15f + (i - 4) * 45f + (i - 4) / 2 * 0f, r = first ? 0.98f : 1.5f;
                var c = PrGroup(a.lie, "candle", E(0f, turn, 0f) * V(0f, 0f, r));
                float tall = 0.1f + 0.05f * ((i * 7) % 4);
                PrPart(c, PrDrum, PrM("#FBF3DC", 0.5f), Vector3.zero, V(0.042f, tall, 0.042f));
                PrPart(c, PrDrum, PrM("#F0DDB0", 0.5f), Vector3.zero, V(0.075f, 0.012f, 0.075f));
                a.flames.Add(PrFlame(c, V(0f, tall, 0f), 0.8f));
                c.localScale = V(0.001f);
                a.small.Add(c);
            }
            // The light.
            a.glow = PrPart(a.lie, PrFlat, PrLight("#FFE9B8", 0.6f, texSoft), V(0f, 0.032f, 0f), V(0.01f), null, false);
            a.ring = PrPart(a.lie, PrFlat, PrLight("#FFE2A0", 0.95f, texRing), V(0f, 0.036f, 0f), V(0.01f), null, false);
            a.rose = PrPart(a.lie, PrFlat, PrLight("#FFCF72", 0.75f, prGlory), V(0f, 0.028f, 0f), V(0.01f), null, false);
            a.rays = PrGroup(a.root, "rays");
            for (int i = 0; i < 7; i++)
            {
                var shaft = PrGroup(a.rays, "shaft", V(0f, 12f, 0f));
                PrPart(shaft, PrStand, PrLight(i % 3 == 1 ? "#FFF8E6" : "#FFE3A0", i % 2 == 0 ? 0.5f : 0.34f, prShaft), V(0f, -12.4f, 0f), V(1f, 12.4f, 1f), null, false);
            }
            a.halo = PrGroup(a.root, "halo");
            PrPart(a.halo, PrRing(0.09f), PrM("#FFD766", 0.7f, 0.3f, 1.9f), Vector3.zero, Vector3.one, null, false);
            PrPart(a.halo, PrFlat, PrLight("#FFE6A0", 0.7f, texSoft), Vector3.zero, V(3.6f), null, false);
            a.halo2 = PrGroup(a.root, "halo2");
            PrPart(a.halo2, PrRing(0.035f), PrM("#FFF0C0", 0.7f, 0.3f, 2.2f), Vector3.zero, Vector3.one, null, false);
            for (int i = 0; i < 8; i++) PrPart(a.halo2, PrStar, PrM("#FFE08A", 0.6f, 0.2f, 1.9f), E(0f, i * 45f, 0f) * V(0f, 0f, 1f), V(0.075f), E(0f, i * 45f, 0f), false);
            a.glory = PrPart(a.root, PrMesh("glory", () => PrQuad(new Vector3(-0.5f, -0.5f, 0f), Vector3.right, Vector3.up)), PrLight("#FFD98A", 0.95f, prGlory), Vector3.zero, V(0.01f), null, false);
            return a;
        }

        /// <summary>How the mat lies: his way, tilted with the floor under it.</summary>
        static Quaternion PrMatLie(Vector3 at, Vector3 way)
        {
            Vector3 side = Vector3.Cross(Vector3.up, way);
            Vector3 Floor(Vector3 q) { var f = Kit.FloorUnder(q, 0.5f); return Mathf.Abs(f.y - at.y) > 0.6f ? new Vector3(q.x, at.y, q.z) : f; }
            Vector3 up = Vector3.Cross(Floor(at + way * 0.6f) - Floor(at - way * 0.45f), Floor(at + side * 0.42f) - Floor(at - side * 0.42f)).normalized;
            return up.y < 0.7f ? Quaternion.LookRotation(way) : Quaternion.LookRotation(Vector3.ProjectOnPlane(way, up), up);
        }

        /// <summary>The floor under a place near the mat (not a piece on it); false over an edge.</summary>
        static bool PrFloorAt(Vector3 q, out Vector3 floor)
        {
            floor = q;
            float best = float.MaxValue;
            int n = Physics.RaycastNonAlloc(q + Vector3.up * 0.7f, Vector3.down, prRoomHits, 1.35f, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                if (prRoomHits[i].distance >= best || prRoomHits[i].collider.GetComponentInParent<RagdollPawn>() != null) continue;
                best = prRoomHits[i].distance;
                floor = prRoomHits[i].point;
            }
            return best < float.MaxValue;
        }

        static readonly RaycastHit[] prRoomHits = new RaycastHit[16];

        /// <summary>Everything he sets up stays on the floor there is (dy 2026-12-30: the narrow places of Pawn Rush): the light no
        /// wider than the way, each candle on its own bit of floor, none in the air past an edge.</summary>
        void PrRoomFor(PrAltar a)
        {
            a.room = 2.05f;
            for (int i = 0; i < 12; i++)
            {
                Vector3 way = a.lie.rotation * E(0f, i * 30f, 0f) * Vector3.forward;
                for (float r = 0.6f; r <= a.room; r += 0.24f)
                {
                    if (PrFloorAt(a.at + way * r, out _)) continue;
                    a.room = Mathf.Max(0.6f, r - 0.14f);
                    break;
                }
            }
            foreach (var c in a.small)
            {
                bool on = PrFloorAt(c.position, out var floor);
                c.gameObject.SetActive(on);
                if (on) c.SetPositionAndRotation(floor, Quaternion.identity);
            }
            for (int i = 0; i < a.sticks.Count; i++)
            {
                // Beside the mat, or closer in at its corner on a narrow way.
                var s = a.sticks[i];
                float side = i == 0 ? -1f : 1f;
                foreach (float x in new[] { 0.66f, 0.4f })
                {
                    s.localPosition = V(side * x, 0f, 0.66f);
                    if (PrFloorAt(s.position, out var floor)) { s.position = floor; break; }
                }
            }
        }

        void PrAltarStep(PrBishop b, float dt)
        {
            var p = b.who;
            bool laying = p.PrayerLaying, praying = p.Praying, rising = p.PrayerRising;
            var a = b.altar;
            if (!laying && !praying && !rising)
            {
                if (a == null) return;
                PrAltarLeave(a, p, dt);
                if (a.leave < 0.7f) return;
                Destroy(a.root.gameObject);
                b.altar = null;
                return;
            }
            if (a != null && a.leave >= 0f)
            {
                Destroy(a.root.gameObject);
                a = b.altar = null;
            }
            var n = p.PawnRushSkills != null ? p.PawnRushSkills.pray : null;
            if (n == null) return;
            Vector3 way = p.PlanDir;
            way.y = 0f;
            way = way.sqrMagnitude > 0.01f ? way.normalized : p.Facing;
            if (a == null)
            {
                a = b.altar = PrMakeAltar(p);
                a.at = Kit.FloorUnder(p.PlanPoint, 0.6f);
                a.root.position = a.at;
                a.lie.rotation = PrMatLie(a.at, way);
                PrRoomFor(a);
            }
            // (Praying on the move - the other pose to compare - the mat slides along under his knees.)
            Vector3 feet = PrFeet(p);
            if (praying && new Vector2(feet.x - a.at.x, feet.z - a.at.z).sqrMagnitude > 0.12f)
            {
                a.at = Kit.FloorUnder(Vector3.Lerp(a.at, new Vector3(feet.x, a.at.y, feet.z), 1f - Mathf.Exp(-6f * dt)), 0.6f);
                a.root.position = a.at;
                a.lie.rotation = PrMatLie(a.at, way);
            }
            float k = laying ? Mathf.Clamp01(p.PlanTime / Mathf.Max(0.1f, n.lay)) : 1f;
            int step = p.PrayedStep;
            // Heard: with the "아멘" the light comes down through a window that is not there, and as he gets up all of it.
            float amen = rising ? p.PlanTime - n.AmenAt(step) : -1f, up = rising ? p.PlanTime - n.UpAt(step) : -1f;
            a.s1 = Mathf.MoveTowards(a.s1, step >= 1 ? 1f : 0f, dt / 1.1f);
            a.s2 = Mathf.MoveTowards(a.s2, step >= 2 ? 1f : 0f, dt / 1.5f);
            a.light = Mathf.MoveTowards(a.light, amen > 0f ? step >= 3 ? 1f : 0.55f : 0f, dt / (step >= 3 ? 1f : 0.45f));
            a.s3 = Mathf.MoveTowards(a.s3, up > 0f ? step >= 3 ? 1f : 0.55f : 0f, dt / 0.4f);
            a.beam = Mathf.MoveTowards(a.beam, step >= 2 ? 1f : step == 1 ? 0.4f : 0f, dt / 3.5f);
            float s1 = Mathf.SmoothStep(0f, 1f, a.s1), s2 = Mathf.SmoothStep(0f, 1f, a.light), s3 = Mathf.SmoothStep(0f, 1f, a.s3), beam = Mathf.SmoothStep(0f, 1f, a.beam);

            // The mat: the roll in his hands, thrown down, running out before him.
            float run = Mathf.SmoothStep(0f, 1f, (k - 0.3f) / 0.34f);
            a.cloth.localScale = new Vector3(1f, 1f, Mathf.Max(0.001f, run));
            a.cloth.gameObject.SetActive(run > 0f);
            a.roll.gameObject.SetActive(run < 1f);
            if (run < 1f)
            {
                float fat = Mathf.Lerp(0.1f, 0.03f, run);
                Vector3 hands = (PrAt(p, BodyId.HandL) + PrAt(p, BodyId.HandR)) * 0.5f, floor = a.root.position + a.lie.rotation * V(0f, fat, MatBack + MatLong * run);
                a.roll.position = Vector3.Lerp(hands, floor, Mathf.SmoothStep(0f, 1f, (k - 0.2f) / 0.12f));
                a.roll.rotation = a.lie.rotation * E(run * MatLong / 0.07f * Mathf.Rad2Deg, 0f, 0f);
                a.roll.localScale = new Vector3(Mathf.Clamp01(k / 0.08f), fat, fat);
            }
            for (int i = 0; i < a.sticks.Count; i++) a.sticks[i].localScale = V(Mathf.Max(0.001f, Kit.EaseOutBack(Mathf.Clamp01((k - 0.5f - 0.1f * i) / 0.2f))));
            a.book.localScale = V(Mathf.Max(0.001f, Kit.EaseOutBack(Mathf.Clamp01((k - 0.74f) / 0.2f))));

            // The candles: his two lit as he kneels, the small ones one after the other with each step.
            if (!laying) a.lit += dt;
            for (int i = 0; i < a.small.Count; i++)
            {
                float since = i < 4 ? (a.s1 - 0.12f * i) * 1.1f : (a.s2 - 0.07f * (i - 4)) * 1.5f;   // (what he has earned so far, to be seen from afar)
                a.small[i].localScale = V(Mathf.Max(0.001f, Kit.EaseOutBack(Mathf.Clamp01(since / 0.3f))));
            }
            for (int i = 0; i < a.flames.Count; i++)
            {
                var f = a.flames[i];
                float full = i < 2 ? Mathf.Clamp01((a.lit - 0.12f * i) / 0.25f) * (1f + 0.35f * s1 + 0.45f * s2 + 0.8f * s3) : 0.8f * (1f + 0.3f * s2 + 0.9f * s3);
                f.localScale = V(Mathf.Max(0.001f, full));
                PrFlicker(f);
            }

            PrActStep(a, p, dt);
            // The light on the floor and from above.
            float on = Mathf.Clamp01(a.lit / 0.8f), breath = 1f + 0.035f * Mathf.Sin(Clock * 1.5f);
            a.spin += dt * (5f + 16f * s3);
            float wide = a.room * 2f;
            a.glow.localScale = V(Mathf.Min(1.5f + 0.4f * s1 + 0.7f * beam + 1.8f * s2 + 1.8f * s3, wide * 1.4f) * on * breath + 0.001f);
            a.ring.localScale = V(Mathf.Min(2.3f + 0.9f * Mathf.SmoothStep(0f, 1f, a.s2), wide * 1.12f) * (1f + 0.5f * s3) * s1 * breath + 0.001f);
            a.rose.localScale = V(wide * (1f + 0.35f * s3) * (0.25f + 0.75f * s2) * (s2 > 0f ? 1f : 0f) + 0.001f);
            a.rose.localRotation = E(0f, a.spin, 0f);
            a.rose.gameObject.SetActive(s2 > 0f);
            var cam = ViewCamera;
            for (int i = 0; i < a.rays.childCount; i++)
            {
                // Shafts through a high window: a fan that hardly moves, each breathing on its own.
                var q = a.rays.GetChild(i);
                float lean = (i - 3) * (1.1f + 1.2f * s2), beat = 0.72f + 0.28f * Mathf.Sin(Clock * (0.55f + 0.13f * i) + i * 2.1f);
                float share = i == 3 ? Mathf.Max(0.62f * beam, s2) : i == 2 || i == 4 ? s2 : i == 1 || i == 5 ? Mathf.Clamp01(s2 * 1.6f - 0.6f) : Mathf.Max(0f, s2 * 2f - 1f);
                Vector3 face = cam != null ? cam.transform.forward : Vector3.forward;
                face.y = 0f;
                q.localRotation = (face.sqrMagnitude > 0.01f ? Quaternion.LookRotation(face) : Quaternion.identity) * E(0f, 0f, lean + 0.5f * Mathf.Sin(Clock * 0.4f + i));
                q.localScale = new Vector3((0.9f + 1.1f * s2 + 1.5f * s3) * beat * share * on + 0.001f, 1f, 1f);
            }

            // Over his head: a halo with the first step, following him without haste; heard, a second one with stars, and behind him, for
            // whoever looks, the glory.
            Vector3 top = DrawnHead(p) + Vector3.up * (PrTop(p) + 0.1f);
            a.haloAt = s1 <= 0f ? top : Vector3.Lerp(a.haloAt, top, 1f - Mathf.Exp(-9f * dt));
            a.halo.gameObject.SetActive(s1 > 0f);
            a.halo.SetPositionAndRotation(a.haloAt, E(7f, Clock * 25f, 0f));
            a.halo.localScale = V(0.2f * Mathf.SmoothStep(0f, 1f, a.s1 * 1.4f) * (1f + 0.25f * s3) + 0.001f);
            a.halo2.gameObject.SetActive(s2 > 0f);
            a.halo2.position = top + Vector3.up * 0.05f;
            a.halo2.rotation = E(-5f, -Clock * 18f, 0f);
            a.halo2.localScale = V((0.4f + 0.35f * s3) * Kit.EaseOutBack(Mathf.Clamp01(a.s2 * 1.6f)) + 0.001f);
            a.glory.gameObject.SetActive(s2 > 0f && cam != null);
            if (cam != null && s2 > 0f)
            {
                Vector3 head = DrawnHead(p), off = (head - cam.transform.position).normalized;
                a.glory.position = head + off * 0.45f;
                a.glory.rotation = Quaternion.LookRotation(off, cam.transform.up) * E(0f, 0f, a.spin * 0.8f);
                a.glory.localScale = V((1.5f * s2 + 2.7f * s3) * (1f + 0.04f * Mathf.Sin(Clock * 2.1f)) + 0.001f);
            }

            // Gold dust going up slowly, white feathers coming down.
            if (laying) return;
            a.mote -= dt * (2f + 3f * s1 + 3f * beam + 14f * s2 + 40f * s3);
            while (a.mote < 0f)
            {
                a.mote += 1f;
                Vector2 r = Random.insideUnitCircle * (0.7f + 0.6f * s2);
                PrBitAt(PrStar, PrM(Random.value < 0.6f ? "#FFC94A" : "#FFF3CC", 0.6f, 0.1f, 1.7f), a.at + V(r.x, 0.05f, r.y), Vector3.up * Random.Range(0.3f, 0.8f + 1.4f * s3), V(Random.Range(0.012f, 0.028f)), Random.Range(1.8f, 3.2f), 0f, 0f, 140f);
            }
            if (s2 <= 0.3f) return;
            a.down -= dt * (1.6f + 9f * s3);
            if (a.down > 0f) return;
            a.down = 1f;
            Vector2 w = Random.insideUnitCircle * 1.3f;
            var bit = PrBitAt(PrPlate("featherbit", 0.004f, 0f, -0.06f, 0.016f, -0.03f, 0.02f, 0.02f, 0f, 0.06f, -0.02f, 0.02f, -0.016f, -0.03f), PrM("#FFFFFF", 0.2f, 0f, 0.55f),
                a.at + V(w.x, 3.2f, w.y), V(Random.Range(-0.12f, 0.12f), -0.62f, Random.Range(-0.12f, 0.12f)), V(Random.Range(1.5f, 2.3f)), 4.6f, 0f, 0f, 70f);
            bit.lies = false;
        }

        /// <summary>He is up, or thrown off: heard, all of it goes up in the light; lost, the candles fall over and go out and the mat
        /// flies.</summary>
        void PrAltarLeave(PrAltar a, RagdollPawn p, float dt)
        {
            if (a.leave < 0f)
            {
                a.leave = 0f;
                a.glory.gameObject.SetActive(false);
                a.halo.gameObject.SetActive(false);
                a.halo2.gameObject.SetActive(false);
                a.roll.gameObject.SetActive(false);
                if (a.lost)
                    for (int i = 0; i < a.flames.Count; i++)
                    {
                        if (a.flames[i].parent.localScale.x > 0.5f) RealPuff(a.flames[i].position, CmDust, 1, 0.12f, 0.1f, 0.5f);
                        a.flames[i].gameObject.SetActive(false);
                    }
            }
            a.leave += dt;
            float k = Mathf.Clamp01(a.leave / 0.6f), left = 1f - Kit.EaseIn(k);
            foreach (Transform q in a.rays) q.localScale = new Vector3(q.localScale.x * Mathf.Exp(-9f * dt), 1f, 1f);
            a.glow.localScale *= Mathf.Exp(-7f * dt);
            a.ring.localScale *= Mathf.Exp(-7f * dt);
            a.rose.localScale *= Mathf.Exp(-6f * dt);
            if (a.lost)
            {
                for (int i = 0; i < a.sticks.Count; i++) a.sticks[i].localRotation = E(0f, 0f, (i == 0 ? 88f : -88f) * Kit.EaseIn(Mathf.Clamp01(a.leave / 0.28f)));
                a.cloth.localRotation = E(-46f * Mathf.Sin(Mathf.PI * k), 0f, 14f * k);
                a.cloth.localPosition = V(0f, a.high * (1f - k) + 0.7f * Mathf.Sin(Mathf.PI * k * 0.9f), MatBack - 0.5f * k);
            }
            float small = a.leave > 0.35f ? Mathf.Clamp01(1f - (a.leave - 0.35f) / 0.3f) : 1f;
            a.lie.localScale = V(Mathf.Max(0.001f, a.lost ? small : left));
            if (!a.lost) a.lie.localPosition = Vector3.up * (0.9f * Kit.EaseIn(k));
        }

        /// <summary>His prayer has been heard (PrayHeard): "아멘.", said like all the rest; and as he gets up the light, a bell far off,
        /// and the step's name.</summary>
        void PrHeardFx(SkillFxEvent e, int step)
        {
            bool high = step >= 3;
            const string C = "#FFDF92";
            var by = e.by;
            var n = by != null && by.PawnRushSkills != null ? by.PawnRushSkills.pray : new PrayerNumbers();
            float amen = n.AmenAt(step), up = n.UpAt(step);
            PrSound(PrSnd.Amen, e.at, high ? 0.9f : 0.62f, 1f, 400f, amen);
            PrSound(PrSnd.Bell, e.at, high ? 0.5f : 0.3f, high ? 0.75f : 1f, 400f, up);
            bool said = false;
            kit.Run(up + 0.5f, (fx, d) =>
            {
                if (by == null) return false;
                if (!said && fx.age >= amen)
                {
                    said = true;
                    PrWord("아멘.", PrMouth(by) + PrSide(by) * 0.4f, Vector3.up * 0.12f, Hex("#FFF6DC"), high ? 0.28f : 0.22f, high ? 1.9f : 1.2f, 0.12f);
                }
                if (fx.age < up) return true;
                Vector3 at = PrFeet(by);
                PrWord($"기도 {step}단계", at + Vector3.up * 1.95f, Vector3.up * 0.35f, Hex(C), high ? 0.42f : 0.32f, 1.5f, 0.15f);
                for (int i = 0; i < (high ? 3 : 1); i++) PrRingOut(at + Vector3.up * (0.06f + 0.02f * i), 0.5f, (high ? 4.5f : 2.8f) + 1.8f * i, C, 0.8f + 0.25f * i);
                int stars = high ? 26 : 12;
                for (int i = 0; i < stars; i++)
                {
                    // (Rising, not bursting.)
                    float a = i * Mathf.PI * 2f / stars;
                    PrBitAt(PrStar, PrM(i % 3 == 0 ? "#FFF6DC" : "#FFD766", 0.6f, 0.2f, 1.9f), at + V(Mathf.Cos(a) * 0.7f, 0.15f, Mathf.Sin(a) * 0.7f), V(Mathf.Cos(a) * 0.5f, Random.Range(0.9f, high ? 2.4f : 1.7f), Mathf.Sin(a) * 0.5f), V(Random.Range(0.04f, 0.08f)), high ? 2.1f : 1.4f, 0f, 0.7f, 160f);
                }
                if (high) PrFeather(at + Vector3.up * 1.6f, 14, 1.3f, 1.4f);
                return false;
            });
        }

        // ---------------------------------------------------------------- his voice

        static Vector3 PrMouth(RagdollPawn p) => PrAt(p, BodyId.Head) + PrTurn(p, BodyId.Head) * V(0f, 0f, 0.24f);

        /// <summary>To the right, for whoever looks.</summary>
        Vector3 PrSide(RagdollPawn p)
        {
            var cam = ViewCamera;
            return cam != null ? cam.transform.right : Vector3.Cross(Vector3.up, p.Facing);
        }

        /// <summary>One voice to each bishop while he prays: one take, kept in step with his body. dy 2026-12-30 20:16: "하는 동안 글로벌
        /// 음성으로 들려야 되고": everyone hears him wherever he is, near him loud, far away only faintly. Heard, it dies away under his
        /// "아멘"; hit, it stops in the middle of a word.</summary>
        void PrVoiceStep(PrBishop b, float dt)
        {
            var p = b.who;
            if (!p.Praying || hush || SwordLook)
            {
                if (b.voice == null) return;
                if (p.PrayerRising && !hush && b.voice.volume > 0.004f) { b.voice.volume *= Mathf.Exp(-12f * dt); return; }
                Destroy(b.voice);
                b.voice = null;
                return;
            }
            float act = p.PrayerActAt;
            if (b.voice == null)
            {
                var clip = PrClip(PrSnd.Prayer);
                if (clip == null) return;   // (still being made)
                b.voice = root.gameObject.AddComponent<AudioSource>();
                b.voice.playOnAwake = false;
                b.voice.spatialBlend = 0f;
                b.voice.clip = clip;
                b.voice.volume = 0f;
            }
            float left = b.voice.clip.length - act;
            if (left > 0.05f && (!b.voice.isPlaying || Mathf.Abs(b.voice.time - act) > 0.3f))
            {
                if (!b.voice.isPlaying) b.voice.Play();
                b.voice.time = Mathf.Max(0f, act);
            }
            float near = PrNear(PrAt(p, BodyId.Head), 40f);
            b.voice.volume = PrVolume(Mathf.Lerp(0.14f, 0.9f, near * near));
        }

        /// <summary>What goes with the act: the mat that rises with him after the second step; and his words, small and pale, one for each
        /// phrase, going up like the smoke of a candle.</summary>
        void PrActStep(PrAltar a, RagdollPawn p, float dt)
        {
            float act = p.Praying ? p.PrayerActAt : -1f, was = a.act;
            if (p.Praying && was < 0f) was = act;
            a.act = act;
            a.high = act >= 0f ? PrayerAct.Lift(act) : p.PrayerRising && p.PrayedStep >= 3 ? PrayerAct.Sink(p.PlanTime) : Mathf.MoveTowards(a.high, 0f, dt * 0.8f);
            a.cloth.localPosition = V(0f, a.high, MatBack);
            if (act < 0f) return;
            for (int i = 0; i < PrayerAct.Phrases.Length; i++)
            {
                float at = PrayerAct.Phrases[i].at + 0.15f;
                if (was >= at || act < at) continue;
                PrWord(PrayerAct.Phrases[i].words > 5 ? "블라블라블라…" : "블라블라…", PrMouth(p) + PrSide(p) * 0.26f + Vector3.up * 0.05f, Vector3.up * 0.17f, Hex("#F1EAD6"), 0.12f, 2.5f, 0.3f);
            }
        }
    }
}
