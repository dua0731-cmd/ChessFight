using System;
using System.Collections.Generic;
using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;
using Kit = ChessFight.RagdollLab.SkillInkKit;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// R1251: the other eighteen results of the prayer, in plain shapes that show what is going on (dy 2026-12-30: "나머진 그냥
    /// 빠르게 대충 완성해서 보여줘"), and the small model of every result that turns over the bishop's head.
    /// </summary>
    public sealed partial class PawnRushSkillFx
    {
        static Mesh PrJoin(string key, Func<(Mesh, Matrix4x4)[]> parts) => PrMesh(key, () =>
        {
            var p = parts();
            var c = new CombineInstance[p.Length];
            for (int i = 0; i < p.Length; i++) c[i] = new CombineInstance { mesh = p[i].Item1, transform = p[i].Item2 };
            var m = new Mesh();
            m.CombineMeshes(c, true, true);
            return m;
        });

        static Matrix4x4 PrMat(Vector3 at, Vector3 scale, Quaternion? rot = null) => Matrix4x4.TRS(at, rot ?? Quaternion.identity, scale);

        void PrBuildPlain(PrLook l)
        {
            switch (l.t.id)
            {
                case PawnRushSkillIds.OwnPawns: PrOwnPawns(l); break;
                case PawnRushSkillIds.SaintSandals: PrSandals(l); break;
                case PawnRushSkillIds.SinWeight: PrSinBall(l); break;
                case PawnRushSkillIds.FatePin: PrPin(l); break;
                case PawnRushSkillIds.BackBell: PrBackBell(l); break;
                case PawnRushSkillIds.SaintFinger: PrFinger(l); break;
                case PawnRushSkillIds.ChurchGate: PrGate(l); break;
                case PawnRushSkillIds.Congrats: PrCongrats(l); break;
                case PawnRushSkillIds.Skewer: PrSkewer(l); break;
                case PawnRushSkillIds.BitingSkull: PrSkull(l); break;
                case PawnRushSkillIds.HolyOil: PrOil(l); break;
                case PawnRushSkillIds.AngelFeather: PrAngelFeather(l); break;
                case PawnRushSkillIds.LastCandles: PrCandles(l); break;
                case PawnRushSkillIds.Flock: PrFlock(l); break;
                case PawnRushSkillIds.HeavenKey: PrKey(l); break;
                case PawnRushSkillIds.FakeHeaven: PrHeaven(l); break;
                case PawnRushSkillIds.Organ: PrOrgan(l); break;
                case PawnRushSkillIds.Reliquary: PrBoxOver(l); break;
                default: PrBuildMore(l); break;   // (PawnRushSkillFx.PrayerMore.cs)
            }
        }

        static Quaternion PrLook2(Vector3 f) => Quaternion.LookRotation(f.sqrMagnitude > 0.01f ? f : Vector3.forward, Vector3.up);

        /// <summary>Shrinks away at the end, with a puff.</summary>
        Func<float, bool> PrShrink(Transform what, Func<Vector3> at, float seconds = 0.3f)
        {
            bool puffed = false;
            return gone =>
            {
                if (!puffed) { puffed = true; CmPoof(at() + Vector3.up * 0.4f, CmDust, 8, 0.5f, 0.42f, 0.45f); }
                if (what != null) what.localScale = V(Mathf.Max(0.01f, 1f - gone / seconds));
                return gone < seconds;
            };
        }

        // 제 편에 막힌 비숍: six little pawns in his own colour, hand in hand.
        Transform PrLittlePawn(Transform parent, string body, string scarf, float scale = 1f)
        {
            var g = PrGroup(parent, "little pawn");
            g.localScale = V(scale);
            var skin = PrM(body, 0.5f);
            PrPart(g, PrLathe("littlepawn", 22, 0f, 0f, 0.19f, 0f, 0.2f, 0.02f, 0.19f, 0.06f, 0.15f, 0.09f, 0.1f, 0.2f, 0.085f, 0.3f, 0.12f, 0.325f, 0.12f, 0.345f, 0f, 0.35f), skin, Vector3.zero, Vector3.one);
            PrPart(g, PrBall, skin, V(0f, 0.46f, 0f), V(0.135f));
            PrPart(g, PrRing(0.3f), PrM(scarf, 0.3f), V(0f, 0.335f, 0f), V(0.1f, 0.1f, 0.1f));
            var ink = PrM("#201A18", 0.7f);
            foreach (float x in new[] { -1f, 1f })
            {
                PrPart(g, PrBall, ink, V(0.045f * x, 0.48f, 0.12f), V(0.015f, 0.022f, 0.01f), null, false);
                PrPart(g, PrBall, skin, V(0.24f * x, 0.24f, 0.02f), V(0.05f));
                PrPart(g, PrDrum, skin, V(0.09f * x, 0.27f, 0.01f), V(0.028f, 0.15f, 0.028f), E(0f, 0f, -100f * x));
            }
            PrPart(g, PrBall, PrM("#7E1E22", 0.5f), V(0f, 0.425f, 0.122f), V(0.03f, 0.02f, 0.01f), null, false);
            return g;
        }

        void PrOwnPawns(PrLook l)
        {
            var t = l.t;
            bool black = t.target != null && t.target.Team == 1;
            var pawns = new List<Transform>();
            var down = new float[6];
            for (int i = 0; i < 6; i++) pawns.Add(PrLittlePawn(l.root, black ? "#4A4552" : "#F2E6CC", i % 2 == 0 ? "#E2453C" : "#3D8FE2", 1.25f));
            float say = 0.6f;
            string[] cheer = { "대장 힘내요!", "저희가 지킬게요!", "화이팅!!", "같이 가요~" };
            int said = 0;
            l.step = dt =>
            {
                var rot = PrLook2(-t.dir);
                Vector3 side = Vector3.Cross(Vector3.up, t.dir);
                for (int i = 0; i < 6; i++)
                {
                    bool fell = (t.count & (1 << i)) != 0;
                    down[i] = Mathf.MoveTowards(down[i], fell ? 1f : 0f, dt * 3.4f);
                    Vector3 at = t.drawn + side * RagdollPawn.PawnSpot(i);
                    at.y = Kit.FloorUnder(at, 0.8f).y;
                    float hop = fell ? Mathf.Sin(down[i] * Mathf.PI) * 0.7f : 0.11f * Mathf.Abs(Mathf.Sin(Clock * 6.5f + i * 0.9f));
                    pawns[i].position = at + Vector3.up * hop + t.dir * (0.9f * down[i]);
                    pawns[i].rotation = rot * E(-88f * down[i], 0f, fell ? 0f : 9f * Mathf.Sin(Clock * 6.5f + i));
                    pawns[i].localScale = V(1.25f * Kit.EaseOutBack(Mathf.Clamp01((l.age - 0.05f * i) / 0.3f)) + 0.001f);
                }
                say -= dt;
                if (say <= 0f && !NoWords)
                {
                    say = 1.7f;
                    PrWord(cheer[said++ % cheer.Length], pawns[Random.Range(0, 6)].position + Vector3.up * 1.05f, Vector3.up * 0.3f, Color.white, 0.21f, 1.3f, 0.05f);
                }
            };
            l.leave = PrShrink(l.root, () => t.at);
        }

        // 성자의 샌들.
        Transform PrSandal(Transform parent, int side)
        {
            var g = PrGroup(parent, "sandal");
            var leather = PrM("#A9672F", 0.3f);
            PrPart(g, PrBox(0.15f, 0.035f, 0.27f, 0.016f), leather, V(0f, 0.018f, 0.02f), Vector3.one);
            PrPart(g, PrBox(0.17f, 0.03f, 0.05f, 0.012f), PrM("#7A4520", 0.3f), V(0f, 0.09f, 0.08f), Vector3.one);
            PrPart(g, PrBox(0.17f, 0.03f, 0.045f, 0.012f), PrM("#7A4520", 0.3f), V(0f, 0.1f, -0.04f), Vector3.one);
            PrPart(g, PrBall, PrM("#F2C45A", 0.8f, 0.8f), V(0f, 0.11f, 0.08f), V(0.026f));
            // A small wing on each: a saint's shoes.
            var wing = PrPlate("shoewing", 0.012f, 0f, 0f, 0.05f, -0.02f, 0.12f, 0.03f, 0.13f, 0.09f, 0.07f, 0.075f, 0.02f, 0.06f);
            PrPart(g, wing, PrM("#FFFFFF", 0.3f), V(0.09f * side, 0.07f, -0.05f), Vector3.one, E(0f, 90f, 0f));
            return g;
        }

        void PrSandals(PrLook l)
        {
            var t = l.t;
            var a = PrSandal(l.root, -1);
            var b = PrSandal(l.root, 1);
            float step = 0f;
            l.step = dt =>
            {
                var who = t.target;
                if (who == null) return;
                if (t.phase == 0)
                {
                    a.SetPositionAndRotation(t.drawn + Vector3.left * 0.12f, E(Clock * 720f, 0f, 0f));
                    b.SetPositionAndRotation(t.drawn + Vector3.right * 0.12f, E(Clock * 640f, 40f, 0f));
                    a.localScale = b.localScale = V(1.5f);
                    return;
                }
                foreach (var (s, foot) in new[] { (a, BodyId.FootL), (b, BodyId.FootR) })
                {
                    s.localScale = V(1.25f);
                    s.SetPositionAndRotation(PrAt(who, foot) + Vector3.down * 0.07f, PrLook2(who.Facing) * E(foot == BodyId.FootL ? 22f * Mathf.Sin(Clock * 16f) : -22f * Mathf.Sin(Clock * 16f), 0f, 0f));
                }
                step -= dt;
                if (step > 0f) return;
                step = 0.2f;
                PrSound(PrSnd.Peck, t.drawn, 0.5f, 0.55f, 20f);
                RealPuff(t.drawn, CmDust, 1, 0.12f, 0.14f, 0.35f);
            };
            l.leave = gone =>
            {
                if (gone < 0.03f) { PrSound(PrSnd.Pop, t.at, 0.5f, 1f, 20f); }
                a.position += (Vector3.up * (3.4f - 12f * gone) + Vector3.left * 1.6f) * Dt;
                b.position += (Vector3.up * (3f - 12f * gone) + Vector3.right * 1.6f) * Dt;
                a.Rotate(700f * Dt, 0f, 200f * Dt);
                b.Rotate(-600f * Dt, 0f, 200f * Dt);
                return gone < 0.8f;
            };
        }

        // 죄의 무게: the ball and its chain.
        void PrSinBall(PrLook l)
        {
            var t = l.t;
            const float R = 0.38f;
            var iron = PrM("#3D4047", 0.6f, 0.7f);
            var ball = PrGroup(l.root, "ball");
            PrPart(ball, PrBall, iron, Vector3.zero, V(R));
            for (int i = 0; i < 6; i++) PrPart(ball, PrBall, PrM("#7D828C", 0.7f, 0.8f), Quaternion.Euler(0f, i * 60f, 0f) * V(R * 0.97f, 0f, 0f), V(0.05f));
            PrPart(ball, PrRing(0.09f), PrM("#7D828C", 0.7f, 0.8f), Vector3.zero, V(R * 0.97f));
            var links = new List<Transform>();
            for (int i = 0; i < 14; i++) links.Add(PrPart(l.root, PrRing(0.28f), iron, Vector3.zero, V(0.055f, 0.04f, 0.075f)));
            var cuff = PrPart(l.root, PrRing(0.3f), iron, Vector3.zero, V(0.1f));
            Vector3 last = t.at;
            float rattle = 0f;
            l.step = dt =>
            {
                var who = t.target;
                Vector3 at = t.drawn, move = at - last;
                last = at;
                move.y = 0f;
                if (move.sqrMagnitude > 1e-7f && move.magnitude < 1f) ball.rotation = Quaternion.AngleAxis(move.magnitude / R * Mathf.Rad2Deg, Vector3.Cross(Vector3.up, move.normalized)) * ball.rotation;
                ball.position = at;
                if (who == null) return;
                Vector3 foot = PrAt(who, BodyId.FootR) + Vector3.up * 0.04f, d = foot - at;
                cuff.position = foot;
                float sag = Mathf.Clamp(1.5f - d.magnitude, 0f, 1.2f) * 0.4f;
                for (int i = 0; i < links.Count; i++)
                {
                    float u = (i + 0.5f) / links.Count;
                    Vector3 p = Vector3.Lerp(at + d.normalized * R, foot, u) + Vector3.down * (sag * Mathf.Sin(u * Mathf.PI));
                    p.y = Mathf.Max(p.y, Mathf.Min(at.y - R, foot.y) + 0.03f);
                    links[i].SetPositionAndRotation(p, Quaternion.LookRotation(d.sqrMagnitude > 1e-4f ? d.normalized : Vector3.forward) * E(0f, 0f, i % 2 * 90f));
                }
                rattle -= dt;
                if (move.magnitude < 0.6f * dt || rattle > 0f) return;
                rattle = 0.35f;
                PrSound(PrSnd.Chain, at, 0.35f, Random.Range(0.85f, 1.05f), 22f);
                RealPuff(at + Vector3.down * R, CmDust, 1, 0.2f, 0.2f, 0.4f);
            };
            l.leave = PrShrink(l.root, () => t.at);
        }

        // 핀: the ray between two.
        void PrPin(PrLook l)
        {
            var t = l.t;
            var core = PrPart(l.root, PrDrum, PrLight("#FFFFFF", 1.4f), Vector3.zero, V(0.02f), null, false);
            var glow = PrPart(l.root, PrDrum, PrLight("#C79BFF", 0.8f), Vector3.zero, V(0.06f), null, false);
            var pins = new[] { PrGroup(l.root, "pin"), PrGroup(l.root, "pin") };
            foreach (var p in pins)
            {
                PrPart(p, PrCone, PrM("#C9CEDA", 0.8f, 0.9f), V(0f, 0.34f, 0f), V(0.03f, 0.34f, 0.03f), E(180f, 0f, 0f));
                PrPart(p, PrBall, PrM("#E2453C", 0.7f), V(0f, 0.42f, 0f), V(0.12f));
            }
            var rings = new[] { PrPart(l.root, PrFlat, PrLight("#C79BFF", 1.2f, texRing), Vector3.zero, V(2f), null, false), PrPart(l.root, PrFlat, PrLight("#C79BFF", 1.2f, texRing), Vector3.zero, V(2f), null, false) };
            l.step = dt =>
            {
                RagdollPawn a = t.target, b = t.other;
                if (a == null || b == null) return;
                Vector3 p = PrAt(a, BodyId.Chest), q = PrAt(b, BodyId.Chest), d = q - p;
                float len = d.magnitude, w = 1f + 0.35f * Mathf.Sin(Clock * 18f);
                foreach (var (r, wide) in new[] { (core, 0.022f), (glow, 0.07f * w) })
                {
                    r.SetPositionAndRotation(p, Quaternion.FromToRotation(Vector3.up, len > 0.01f ? d / len : Vector3.up));
                    r.localScale = V(wide, len, wide);
                }
                int i = 0;
                foreach (var who in new[] { a, b })
                {
                    pins[i].position = DrawnHead(who) + Vector3.up * (PrTop(who) + 0.02f + 0.05f * Mathf.Abs(Mathf.Sin(Clock * 4f)));
                    rings[i].position = PrFeet(who) + Vector3.up * 0.05f;
                    rings[i].localScale = V(2f * (1f + 0.05f * Mathf.Sin(Clock * 9f)));
                    i++;
                }
            };
        }

        // 등 뒤의 종.
        void PrBackBell(PrLook l)
        {
            var t = l.t;
            var bell = PrBellModel(l.root, "#D9A441", false);
            float ring = 1f;
            l.step = dt =>
            {
                var who = t.target;
                if (who == null) return;
                if (t.phase == 0)
                {
                    // On everyone's screen but his own.
                    bell.gameObject.SetActive(who != Viewer);
                    float hurry = Mathf.Clamp01((4f - t.Left) / 4f);
                    Vector3 back = -who.Facing;
                    bell.SetPositionAndRotation(PrAt(who, BodyId.Chest) + back * 0.38f + Vector3.up * 0.02f, PrLook2(back) * E(16f * Mathf.Sin(Clock * (6f + 16f * hurry)), 0f, 18f * Mathf.Sin(Clock * (5f + 14f * hurry))));
                    bell.localScale = V(0.4f * (1f + 0.35f * hurry * Mathf.Abs(Mathf.Sin(Clock * 12f))));
                    ring -= dt;
                    if (ring > 0f || who == Viewer) return;
                    ring = Mathf.Lerp(1.8f, 0.3f, hurry);
                    PrSound(PrSnd.Bell, bell.position, 0.25f, 2.6f, 18f);
                    return;
                }
                bell.gameObject.SetActive(true);
                float k = Kit.EaseOutBack(Mathf.Clamp01(t.age / 0.25f));
                bell.localScale = V(Mathf.Lerp(0.4f, 1.65f, k));
                bell.SetPositionAndRotation(PrFeet(who) + Vector3.up * (0.5f * bell.localScale.x - 0.02f), E(5f * Mathf.Sin(Clock * 22f), 0f, 5f * Mathf.Sin(Clock * 19f)));
                ring -= dt;
                if (ring > 0f) return;
                ring = 0.42f;
                PrDang(bell.position, PrFeet(who), 0.75f, 0.5f);
            };
            l.leave = PrShrink(bell, () => t.at);
        }

        // 성자의 손가락뼈: a bony finger over his head that points the way.
        Transform PrFingerModel(Transform parent)
        {
            var g = PrGroup(parent, "finger");
            var bone = PrM("#F0E6CC", 0.45f);
            for (int i = 0; i < 3; i++)
            {
                float z = 0.16f * i, r = 0.045f - 0.007f * i;
                PrPart(g, PrBall, bone, V(0f, 0f, z), V(r * 1.35f));
                PrPart(g, PrDrum, bone, V(0f, 0f, z), V(r * 0.8f, 0.16f, r * 0.8f), E(90f, 0f, 0f));
            }
            PrPart(g, PrBall, bone, V(0f, 0f, 0.48f), V(0.032f, 0.03f, 0.045f));
            PrPart(g, PrRing(0.3f), PrM("#F2C45A", 0.8f, 0.9f), V(0f, 0f, 0.05f), V(0.055f), E(90f, 0f, 0f));
            return g;
        }

        void PrFinger(PrLook l)
        {
            var t = l.t;
            var f = PrFingerModel(l.root);
            var arrow = PrGroup(l.root, "arrow");
            PrPart(arrow, PrPlate("arrow", 0.02f, -0.12f, 0f, 0.12f, 0f, 0.12f, 0.6f, 0.3f, 0.6f, 0f, 1f, -0.3f, 0.6f, -0.12f, 0.6f), PrLight("#FFC23A", 0.7f), Vector3.zero, Vector3.one, E(90f, 0f, 0f), false);
            l.step = dt =>
            {
                var who = t.target;
                if (who == null) return;
                f.SetPositionAndRotation(DrawnHead(who) + Vector3.up * (PrTop(who) + 0.25f) + t.dir * (0.12f * Mathf.Sin(Clock * 12f) - 0.2f), PrLook2(t.dir) * E(6f, 0f, 0f));
                f.localScale = V(1.5f);
                arrow.SetPositionAndRotation(PrFeet(who) + Vector3.up * 0.06f + t.dir * (0.5f + Mathf.Repeat(Clock * 2.2f, 1f)), PrLook2(t.dir));
                if (Random.value < dt * 14f) RealPuff(PrFeet(who), CmDust, 1, 0.15f, 0.22f, 0.4f);
            };
            l.leave = PrShrink(l.root, () => t.target != null ? DrawnHead(t.target) : t.at, 0.2f);
        }

        // 성당 문.
        Transform PrGateModel(Transform parent, float wide, float high, out Transform left, out Transform right)
        {
            var g = PrGroup(parent, "gate");
            var stone = PrM("#B9B2A6", 0.15f);
            var oak = PrM("#6E4426", 0.3f);
            var iron = PrM("#33363C", 0.55f, 0.7f);
            foreach (int s in new[] { -1, 1 })
            {
                PrPart(g, PrBox(0.7f, high + 0.5f, 0.9f, 0.06f), stone, V(s * (wide * 0.5f - 0.35f), (high + 0.5f) * 0.5f, 0f), Vector3.one);
                PrPart(g, PrBox(0.9f, 0.3f, 1.1f, 0.06f), stone, V(s * (wide * 0.5f - 0.35f), high + 0.5f, 0f), Vector3.one);
            }
            PrPart(g, PrBox(wide, 0.6f, 0.9f, 0.06f), stone, V(0f, high + 0.2f, 0f), Vector3.one);
            float leaf = wide * 0.5f - 0.7f;
            left = PrGroup(g, "left", V(-leaf, 0f, 0f));
            right = PrGroup(g, "right", V(leaf, 0f, 0f));
            foreach (var (h, s) in new[] { (left, 1f), (right, -1f) })
            {
                PrPart(h, PrBox(leaf, high, 0.26f, 0.04f), oak, V(leaf * 0.5f * s, high * 0.5f, 0f), Vector3.one);
                for (int i = 0; i < 3; i++) PrPart(h, PrBox(leaf * 0.94f, 0.16f, 0.32f, 0.03f), iron, V(leaf * 0.5f * s, high * (0.18f + 0.32f * i), 0f), Vector3.one);
                foreach (float z in new[] { -0.2f, 0.2f }) PrPart(h, PrRing(0.16f), PrM("#E3AE3D", 0.8f, 0.9f), V(leaf * 0.86f * s, high * 0.42f, z), V(0.17f), E(90f, 0f, 0f));
            }
            return g;
        }

        void PrGate(PrLook l)
        {
            var t = l.t;
            float wide = t.size > 1f ? t.size : 9f;
            const float High = 5.2f;
            var g = PrGateModel(l.root, wide, High, out var left, out var right);
            var bar = PrGroup(l.root, "bar");
            PrPart(bar, PrBox(2.2f, 0.2f, 0.05f, 0.02f), PrM("#221C18", 0.3f), Vector3.zero, Vector3.one, null, false);
            var fill = PrPart(bar, PrBox(1f, 0.13f, 0.06f, 0.01f), PrM("#FFC93C", 0.4f, 0f, 1f), Vector3.zero, Vector3.one, null, false);
            bool landed = false;
            float open = 0f, was = 0f, creak = 0f;
            l.step = dt =>
            {
                float drop = Mathf.Clamp01(l.age / 0.3f);
                g.SetPositionAndRotation(t.at + Vector3.up * (11f * (1f - drop * drop)), PrLook2(t.dir));
                if (drop >= 1f && !landed)
                {
                    landed = true;
                    PrSound(PrSnd.Boom, t.at, 1f, 0.9f, 55f);
                    RealThud(t.at, wide * 0.4f, 16, 0.8f, 10);
                    Shake(0.13f * PrNear(t.at, 24f), 0.3f);
                }
                float k = t.phase == 1 ? 1f : t.count / 200f;
                open = Mathf.MoveTowards(open, t.phase == 1 ? 1f : k * 0.16f, dt * (t.phase == 1 ? 2.2f : 0.4f));
                left.localRotation = E(0f, -100f * open, 0f);
                right.localRotation = E(0f, 100f * open, 0f);
                creak -= dt;
                if (k > was + 0.001f && creak <= 0f && t.phase == 0) { creak = 0.9f; PrSound(PrSnd.Door, t.at, 0.6f, 0.9f, 30f); }
                was = k;
                var cam = ViewCamera;
                bar.gameObject.SetActive(landed && t.phase == 0 && cam != null);
                if (cam == null) return;
                bar.SetPositionAndRotation(t.at + Vector3.up * 2.5f + (cam.transform.position - t.at).normalized * 0.9f, cam.transform.rotation);
                fill.localPosition = V(-1.05f + 1.05f * k, 0f, -0.02f);
                fill.localScale = V(Mathf.Max(0.01f, 2.1f * k), 1f, 1f);
            };
            l.leave = PrShrink(l.root, () => t.at, 0.25f);
        }

        // 축하합니다!
        void PrCongrats(PrLook l)
        {
            var t = l.t;
            var hole = PrGroup(l.root, "hole");
            PrPart(hole, PrDrum, PrM("#120D0A", 0f), V(0f, -0.02f, 0f), V(0.75f, 0.05f, 0.75f), null, false);
            PrPart(hole, PrRing(0.06f), PrM("#F2C45A", 0.7f, 0.8f), V(0f, 0.03f, 0f), V(0.78f), null, false);
            hole.gameObject.SetActive(false);
            float bits = 0f;
            Vector3 spot = t.at;
            l.step = dt =>
            {
                var who = t.target;
                if (t.phase == 1 && who != null)
                {
                    spot = PrFeet(who);
                    bits -= dt;
                    if (bits > 0f) return;
                    bits = 0.05f;
                    PrParty(DrawnHead(who) + Vector3.up * 0.9f, 4, 2f);
                    return;
                }
                if (t.phase != 2) return;
                hole.gameObject.SetActive(true);
                hole.position = spot + Vector3.up * 0.03f;
                float k = t.age < 0.8f ? Kit.EaseOutBack(Mathf.Clamp01(t.age / 0.14f)) : Mathf.Clamp01((1.1f - t.age) / 0.25f);
                hole.localScale = V(Mathf.Max(0.01f, k), 1f, Mathf.Max(0.01f, k));
            };
        }

        void PrParty(Vector3 at, int n, float speed)
        {
            for (int i = 0; i < n; i++)
                PrBitAt(PrBox(0.07f, 0.04f, 0.008f, 0.002f), PrM(prParty[Random.Range(0, prParty.Length)], 0.4f, 0f, 0.35f), at + Random.insideUnitSphere * 0.3f, Random.onUnitSphere * speed + Vector3.up * speed * 0.8f, Vector3.one, 1.8f, 4f, 1.7f, 800f, true);
        }

        // 스큐어: the long candlestick.
        Transform PrCandlestick(Transform parent, float length)
        {
            var g = PrGroup(parent, "candlestick");   // (along +Z, its point at 0)
            var gold = PrM("#E3AE3D", 0.8f, 0.9f);
            PrPart(g, PrDrum, gold, Vector3.zero, V(0.05f, length, 0.05f), E(-90f, 0f, 0f));
            PrPart(g, PrCone, gold, V(0f, 0f, -0.05f), V(0.075f, 0.42f, 0.075f), E(90f, 0f, 0f));
            for (int i = 1; i < 4; i++) PrPart(g, PrBall, gold, V(0f, 0f, -length * i / 4f), V(0.095f));
            PrPart(g, PrLathe("sconce", 18, 0f, 0f, 0.2f, 0f, 0.22f, 0.04f, 0.09f, 0.08f, 0.07f, 0.2f, 0f, 0.2f), gold, V(0f, 0f, -length), Vector3.one, E(-90f, 0f, 0f));
            return g;
        }

        void PrSkewer(PrLook l)
        {
            var t = l.t;
            var g = PrCandlestick(l.root, 5f);
            float puff = 0f;
            l.step = dt =>
            {
                if (t.phase == 0)
                {
                    g.SetPositionAndRotation(t.drawn, PrLook2(t.dir) * E(0f, 0f, Clock * 700f));
                    return;
                }
                float half = t.crew.Count * 0.4f + 0.9f;
                g.SetPositionAndRotation(t.drawn + Vector3.up * 0.1f + t.dir * half, PrLook2(t.dir) * E(3f * Mathf.Sin(Clock * 9f), 0f, 0f));
                g.localScale = V(1f, 1f, half * 2f / 5f);
                puff -= dt;
                if (puff > 0f) return;
                puff = 0.18f;
                RealPuff(t.drawn + Vector3.down * 0.25f + t.dir * Random.Range(-1f, 1f), CmDust, 1, 0.3f, 0.24f, 0.4f);
            };
            l.leave = gone =>
            {
                g.position += (Vector3.up * (4f - 13f * gone)) * Dt;
                g.Rotate(320f * Dt, 90f * Dt, 0f);
                g.localScale = g.localScale * Mathf.Clamp01(1f - Mathf.Max(0f, gone - 0.5f) * Dt * 20f);
                return gone < 0.9f;
            };
        }

        // 물어뜯는 해골.
        Transform PrSkullModel(Transform parent, out Transform jaw)
        {
            var g = PrGroup(parent, "skull");
            var bone = PrM("#F1E8D2", 0.4f);
            var dark = PrM("#1C1512", 0.2f);
            PrPart(g, PrBall, bone, V(0f, 0.06f, 0f), V(0.27f, 0.25f, 0.29f));
            PrPart(g, PrBox(0.3f, 0.17f, 0.2f, 0.05f), bone, V(0f, -0.13f, 0.12f), Vector3.one);
            foreach (float x in new[] { -1f, 1f })
            {
                // (Far enough apart that one of them is seen from the side too.)
                PrPart(g, PrBall, dark, V(0.135f * x, 0.04f, 0.195f), V(0.088f, 0.092f, 0.085f), null, false);
                PrPart(g, PrBall, PrM("#FF4A2A", 0.4f, 0f, 2.4f), V(0.176f * x, 0.04f, 0.258f), V(0.03f), null, false);
                for (int i = 0; i < 3; i++) PrPart(g, PrBox(0.03f, 0.06f, 0.036f, 0.008f), bone, V(0.135f * x, -0.225f, 0.045f + 0.055f * i), Vector3.one);
            }
            PrPart(g, PrCone, dark, V(0f, -0.1f, 0.222f), V(0.032f, 0.06f, 0.02f), null, false);
            jaw = PrGroup(g, "jaw", V(0f, -0.15f, 0.02f));
            PrPart(jaw, PrBox(0.27f, 0.08f, 0.24f, 0.03f), bone, V(0f, -0.09f, 0.1f), Vector3.one);
            for (int i = 0; i < 6; i++)
            {
                PrPart(jaw, PrBox(0.036f, 0.06f, 0.03f, 0.008f), bone, V(-0.105f + 0.042f * i, -0.04f, 0.2f), Vector3.one);
                PrPart(g, PrBox(0.036f, 0.06f, 0.03f, 0.008f), bone, V(-0.105f + 0.042f * i, -0.225f, 0.2f), Vector3.one);
            }
            return g;
        }

        void PrSkull(PrLook l)
        {
            var t = l.t;
            var g = PrSkullModel(l.root, out var jaw);
            float roll = 0f, sound = 0f;
            Vector3 last = t.at;
            l.step = dt =>
            {
                float move = (t.drawn - last).magnitude;
                last = t.drawn;
                if (t.phase == 0)
                {
                    roll += move / 0.28f * Mathf.Rad2Deg;
                    g.SetPositionAndRotation(t.drawn + Vector3.up * (0.05f * Mathf.Abs(Mathf.Sin(roll * 0.02f))), PrLook2(t.dir) * E(roll, 0f, 0f));
                    jaw.localRotation = E(18f + 14f * Mathf.Sin(Clock * 24f), 0f, 0f);
                    return;
                }
                var who = t.target;
                if (who == null) return;
                // Teeth in the seat of his trousers, shaking; red and faster as the fuse runs out.
                float hurry = 1f - Mathf.Clamp01(t.Left / Mathf.Max(0.1f, t.life));
                // (From the side: from right behind, where the one who wears it looks from, its face would be hidden in him.)
                Vector3 back = -who.Facing, side = Vector3.Cross(Vector3.up, who.Facing);
                g.SetPositionAndRotation(PrAt(who, BodyId.Hips) + back * 0.3f + side * 0.36f + Vector3.up * 0.03f, PrLook2(-side + back * 0.12f) * E(10f * Mathf.Sin(Clock * 31f), 0f, 14f * Mathf.Sin(Clock * 23f)));
                jaw.localRotation = E(6f + 10f * Mathf.Abs(Mathf.Sin(Clock * 14f)), 0f, 0f);
                g.localScale = V(1f + 0.35f * hurry * Mathf.Abs(Mathf.Sin(Clock * (5f + 18f * hurry))));
                sound -= dt;
                if (sound > 0f) return;
                sound = Mathf.Lerp(0.8f, 0.13f, hurry);
                PrSound(PrSnd.Tick, t.drawn, 0.6f, 0.9f + 0.6f * hurry, 28f);
                PrBitAt(PrBall, PrM("#FFB43A", 0.3f, 0f, 2.4f), g.position + Vector3.up * 0.3f, Vector3.up * 1.5f + Random.insideUnitSphere, V(0.025f), 0.4f, 3f);
            };
        }

        // 성유.
        Transform PrJug(Transform parent)
        {
            var g = PrGroup(parent, "jug");
            PrPart(g, PrLathe("jug", 22, 0f, 0f, 0.13f, 0f, 0.2f, 0.09f, 0.2f, 0.2f, 0.13f, 0.32f, 0.07f, 0.38f, 0.07f, 0.44f, 0.1f, 0.47f, 0.06f, 0.46f), PrM("#C9763C", 0.45f), Vector3.zero, Vector3.one);
            PrPart(g, PrRing(0.2f), PrM("#C9763C", 0.45f), V(0.14f, 0.37f, 0f), V(0.085f), E(90f, 0f, 0f));
            PrPart(g, PrBall, PrM("#F6C945", 0.95f, 0f, 0.3f), V(0f, 0.45f, 0f), V(0.055f, 0.03f, 0.055f), null, false);
            return g;
        }

        /// <summary>How a laid thing lies: turned its way and tilted with the floor <paramref name="r"/> m round it (a slope, a
        /// stair).</summary>
        static Quaternion PrLie(PrayerThing t, float r)
        {
            Vector3 way = t.dir.sqrMagnitude > 0.1f ? t.dir : Vector3.forward, side = Vector3.Cross(Vector3.up, way);
            Vector3 ahead = RagdollPawn.LaidFloor(t, t.at + way * r) - RagdollPawn.LaidFloor(t, t.at - way * r);
            Vector3 across = RagdollPawn.LaidFloor(t, t.at + side * r) - RagdollPawn.LaidFloor(t, t.at - side * r);
            Vector3 up = Vector3.Cross(ahead, across).normalized;
            return up.y < 0.6f ? PrLook2(way) : Quaternion.LookRotation(Vector3.ProjectOnPlane(way, up), up);
        }

        void PrOil(PrLook l)
        {
            var t = l.t;
            float wide = t.size > 0.5f ? t.size : 4f;
            var pool = PrGroup(l.root, "pool");
            var oil = PrM("#E9B430", 0.96f, 0.1f, 0.12f);
            var blob = PrMesh("oilpool", () =>
            {
                var p = new Vector2[48];
                for (int i = 0; i < p.Length; i++)
                {
                    float a = i * Mathf.PI * 2f / p.Length, r = 0.5f * (0.9f + 0.06f * Mathf.Sin(a * 3f + 0.6f) + 0.05f * Mathf.Sin(a * 5f) + 0.03f * Mathf.Sin(a * 8f + 2f));
                    p[i] = new Vector2(Mathf.Cos(a) * r, Mathf.Sin(a) * r);
                }
                return CmExtrude(p, 1f, "oil");
            });
            PrPart(pool, blob, oil, Vector3.zero, V(1f, 1f, 0.02f), E(90f, 0f, 0f), false);
            for (int i = 0; i < 7; i++)
            {
                float a = i * 0.9f + 0.4f, r = 0.16f + 0.05f * (i % 4);
                PrPart(pool, PrBall, PrM("#FFE58A", 0.97f, 0f, 0.4f), V(Mathf.Cos(a) * r, 0.01f, Mathf.Sin(a) * r), V(0.05f + 0.02f * (i % 3), 0.006f, 0.03f + 0.01f * (i % 2)), E(0f, i * 50f, 0f), false);
            }
            Vector3 floor = Kit.FloorUnder(t.at, 0.5f);
            pool.rotation = PrLie(t, wide * 0.35f);
            l.step = dt =>
            {
                pool.position = floor + Vector3.up * 0.03f;
                float k = Kit.EaseOut(Mathf.Clamp01(l.age / 0.7f)) * (1f + 0.012f * Mathf.Sin(Clock * 3f)) * Mathf.Clamp01(t.Left / 0.8f);
                pool.localScale = V(wide * Mathf.Max(0.01f, k), 1f, wide * Mathf.Max(0.01f, k));
            };
        }

        // 천사의 깃털.
        Transform PrPlume(Transform parent)
        {
            var g = PrGroup(parent, "plume");
            var white = PrM("#FFFFFF", 0.3f, 0f, 0.25f);
            PrPart(g, PrPlate("plume", 0.012f, 0f, 0f, 0.05f, 0.05f, 0.09f, 0.2f, 0.08f, 0.38f, 0f, 0.52f, -0.075f, 0.37f, -0.085f, 0.2f, -0.05f, 0.06f), white, Vector3.zero, Vector3.one);
            PrPart(g, PrDrum, PrM("#F2C45A", 0.7f, 0.7f), V(0f, -0.14f, 0f), V(0.009f, 0.6f, 0.009f));
            return g;
        }

        void PrAngelFeather(PrLook l)
        {
            var t = l.t;
            var g = PrPlume(l.root);
            l.step = dt =>
            {
                var who = t.target;
                if (who == null) return;
                // Tickling right under the nose; it gets the shudders before each sneeze.
                Vector3 f = who.Facing, side = Vector3.Cross(Vector3.up, f);
                g.SetPositionAndRotation(DrawnHead(who) + f * 0.36f + side * (0.05f * Mathf.Sin(Clock * 19f)) + Vector3.down * 0.25f, PrLook2(-f) * E(-18f + 9f * Mathf.Sin(Clock * 15f), 0f, 22f * Mathf.Sin(Clock * 19f)));
                g.localScale = V(0.9f);
            };
            l.leave = gone =>
            {
                g.position += Vector3.up * Dt * 0.9f;
                g.Rotate(0f, 200f * Dt, 0f);
                g.localScale = V(Mathf.Max(0.01f, 0.9f * (1f - gone / 0.8f)));
                return gone < 0.8f;
            };
        }

        // 마지막 촛불: three candles on their stands across the way.
        void PrCandles(PrLook l)
        {
            var t = l.t;
            float wide = t.size > 0.5f ? t.size : 5f;
            var g = PrGroup(l.root, "candles");
            var flames = new List<Transform>();
            for (int i = 0; i < 3; i++)
            {
                float x = (i - 1) * wide * 0.42f;
                float y = RagdollPawn.LaidFloor(t, t.at + PrLook2(t.dir) * V(x, 0f, 0f)).y - t.at.y;   // (each on its own floor)
                PrPart(g, PrLathe("tallcandle", 16, 0f, 0f, 0.13f, 0f, 0.13f, 0.03f, 0.03f, 0.06f, 0.026f, 0.7f, 0.075f, 0.74f, 0.075f, 0.76f, 0f, 0.77f), PrM("#E3AE3D", 0.78f, 0.9f), V(x, y, 0f), V(1.2f, 0.75f, 1.2f));
                PrPart(g, PrDrum, PrM("#FBF3DC", 0.5f), V(x, y + 0.56f, 0f), V(0.06f, 0.34f, 0.06f));
                flames.Add(PrFlame(g, V(x, y + 0.91f, 0f), 1.9f));
            }
            var line = PrPart(g, PrFlat, PrLight("#FFB43A", 0.35f, texSoft), V(0f, 0.04f, 0f), V(wide * 1.2f, 1f, 1.2f), null, false);
            l.step = dt =>
            {
                g.SetPositionAndRotation(t.at, PrLook2(t.dir));
                g.localScale = V(Kit.EaseOutBack(Mathf.Clamp01(l.age / 0.3f)) + 0.001f);
                for (int i = 0; i < 3; i++)
                {
                    flames[i].gameObject.SetActive(i < t.count);
                    PrFlicker(flames[i]);
                }
                line.gameObject.SetActive(t.count > 0);
            };
            l.leave = PrShrink(g, () => t.at);
        }

        // 양 떼.
        Transform PrSheepModel(Transform parent)
        {
            var g = PrGroup(parent, "sheep");
            var wool = PrM("#FBF7EC", 0.1f);
            var face = PrM("#3A332F", 0.35f);
            for (int i = 0; i < 12; i++)
            {
                float a = i * 2.399f, y = -0.7f + 1.4f * (i + 0.5f) / 12f, r = Mathf.Sqrt(Mathf.Max(0f, 1f - y * y));
                PrPart(g, PrBall, wool, V(Mathf.Cos(a) * r * 0.2f, 0.47f + y * 0.17f, Mathf.Sin(a) * r * 0.29f), V(0.17f));
            }
            PrPart(g, PrBall, wool, V(0f, 0.47f, 0f), V(0.28f, 0.25f, 0.38f));
            var head = PrGroup(g, "head", V(0f, 0.62f, 0.42f));
            PrPart(head, PrBall, face, V(0f, 0f, 0.03f), V(0.11f, 0.12f, 0.15f));
            PrPart(head, PrBall, wool, V(0f, 0.1f, -0.03f), V(0.12f, 0.08f, 0.11f));
            foreach (float x in new[] { -1f, 1f })
            {
                PrPart(head, PrBall, face, V(0.15f * x, 0.02f, -0.02f), V(0.08f, 0.03f, 0.045f), E(0f, 0f, -18f * x));
                PrPart(head, PrBall, PrM("#FFFFFF", 0.8f), V(0.055f * x, 0.035f, 0.14f), V(0.032f), null, false);
                PrPart(head, PrBall, PrM("#111111", 0.9f), V(0.055f * x, 0.035f, 0.166f), V(0.014f), null, false);
                foreach (float z in new[] { -0.2f, 0.2f }) PrPart(g, PrDrum, face, V(0.13f * x, 0f, z), V(0.042f, 0.3f, 0.042f));
            }
            return g;
        }

        void PrFlock(PrLook l)
        {
            var t = l.t;
            var sheep = new List<Transform>();
            var rolled = new float[8];
            for (int i = 0; i < 8; i++) sheep.Add(PrSheepModel(l.root));
            float baa = 0.2f;
            l.step = dt =>
            {
                for (int i = 0; i < 8; i++)
                {
                    bool off = (t.count & (1 << i)) != 0;
                    rolled[i] = off ? rolled[i] + dt : 0f;
                    Vector3 at = RagdollPawn.SheepAt(t, i, t.age, out var look);
                    at = RagdollPawn.LaidFloor(t, at);
                    float r = rolled[i], walk = Mathf.Sin(Clock * 7f + i);
                    var turn = PrLook2(look);
                    if (off)
                    {
                        Vector3 way = Quaternion.Euler(0f, i * 77f, 0f) * Vector3.forward;
                        at += way * (3.4f * r) + Vector3.up * (0.3f + 0.7f * Mathf.Abs(Mathf.Sin(r * 5f)) * Mathf.Clamp01(1.4f - r));
                        turn = PrLook2(way) * E(r * 620f, 0f, 0f);
                    }
                    sheep[i].SetPositionAndRotation(at + Vector3.up * (off ? 0f : 0.035f * Mathf.Abs(walk)), turn * E(0f, 0f, off ? 0f : 3f * walk));
                    float k = Kit.EaseOutBack(Mathf.Clamp01((l.age - 0.04f * i) / 0.3f)) * Mathf.Clamp01((1.8f - r) * 2f);
                    sheep[i].localScale = V(Mathf.Max(0.001f, 1.15f * k));
                }
                baa -= dt;
                if (baa > 0f) return;
                baa = Random.Range(0.6f, 1.5f);
                PrSound(PrSnd.Sheep, sheep[Random.Range(0, 8)].position, 0.5f, Random.Range(0.85f, 1.2f), 28f);
            };
            l.leave = PrShrink(null, () => t.at, 0.05f);
        }

        // 천국의 열쇠.
        Transform PrKeyModel(Transform parent)
        {
            var g = PrGroup(parent, "key");   // (point down at 0)
            var gold = PrM("#FFCB45", 0.82f, 0.9f, 0.2f);
            PrPart(g, PrDrum, gold, Vector3.zero, V(0.045f, 0.8f, 0.045f));
            foreach (int s in new[] { -1, 1 }) PrPart(g, PrRing(0.2f), gold, V(0.12f * s, 0.92f, 0f), V(0.13f), E(90f, 0f, 0f));
            PrPart(g, PrRing(0.2f), gold, V(0f, 1.08f, 0f), V(0.13f), E(90f, 0f, 0f));
            PrPart(g, PrBox(0.2f, 0.07f, 0.06f, 0.01f), gold, V(0.12f, 0.08f, 0f), Vector3.one);
            PrPart(g, PrBox(0.15f, 0.07f, 0.06f, 0.01f), gold, V(0.1f, 0.22f, 0f), Vector3.one);
            return g;
        }

        void PrKey(PrLook l)
        {
            var t = l.t;
            float Half = t.size > 0.3f ? t.size : 1.3f;
            var pit = PrPart(l.root, PrBox(1f, 1f, 1f, 0.001f), PrM("#0C0908", 0f), Vector3.zero, V(Half * 2f, 0.03f, Half * 2f), null, false);
            var frame = PrGroup(l.root, "frame");
            var gold = PrM("#E3AE3D", 0.75f, 0.9f);
            for (int i = 0; i < 4; i++) PrPart(frame, PrBox(Half * 2f + 0.16f, 0.07f, 0.13f, 0.02f), gold, E(0f, i * 90f, 0f) * V(0f, 0.03f, Half), Vector3.one, E(0f, i * 90f, 0f));
            var leaves = new[] { PrGroup(frame, "a", V(-Half, 0.05f, 0f)), PrGroup(frame, "b", V(Half, 0.05f, 0f)) };
            foreach (var (h, s) in new[] { (leaves[0], 1f), (leaves[1], -1f) })
            {
                PrPart(h, PrBox(Half, 0.07f, Half * 2f, 0.02f), PrM("#8A5A33", 0.3f), V(Half * 0.5f * s, 0f, 0f), Vector3.one);
                foreach (float z in new[] { -0.8f, 0.8f }) PrPart(h, PrBox(Half * 0.9f, 0.09f, 0.16f, 0.02f), PrM("#33363C", 0.5f, 0.7f), V(Half * 0.5f * s, 0f, z), Vector3.one);
            }
            var key = PrKeyModel(frame);
            var rot = PrLie(t, Half);
            RagdollPawn hidden = null;
            float turn = 0f;
            l.step = dt =>
            {
                frame.SetPositionAndRotation(t.at + Vector3.up * 0.02f, rot);
                pit.SetPositionAndRotation(t.at + Vector3.up * 0.035f, rot);
                float k = Kit.EaseOutBack(Mathf.Clamp01(l.age / 0.3f)) + 0.001f;
                frame.localScale = V(k);
                pit.localScale = V(Half * 2f * k, 0.03f, Half * 2f * k);
                // It opens (a clap), shuts over him, and claps open once more to throw him out.
                float open = t.phase == 0 ? 0f : t.phase == 1 ? (t.age < 0.5f ? Mathf.Clamp01(t.age / 0.1f) : Mathf.Clamp01((0.62f - t.age) / 0.12f)) : Mathf.Clamp01((0.6f - t.age) / 0.3f);
                leaves[0].localRotation = E(0f, 0f, -104f * open);
                leaves[1].localRotation = E(0f, 0f, 104f * open);
                turn = Mathf.MoveTowards(turn, l.age > 0.35f ? 180f : 0f, dt * 700f);
                key.localPosition = V(0f, 0.06f, -Half - 0.25f);
                key.localRotation = E(0f, turn, 0f);
                bool under = t.phase == 1 && t.age > 0.1f;
                PrHide(ref hidden, under ? t.target : null);
                if (under && t.age > 0.7f && Random.value < dt * 9f) { PrSound(PrSnd.Thud, t.at, 0.35f, 1.6f, 20f); RealPuff(t.at + Vector3.up * 0.1f, CmDust, 2, 0.6f, 0.2f, 0.3f); }
            };
            l.leave = gone =>
            {
                PrHide(ref hidden, null);
                l.root.localScale = Vector3.one;
                frame.localScale = V(Mathf.Max(0.01f, 1f - gone / 0.25f));
                pit.gameObject.SetActive(false);
                return gone < 0.25f;
            };
            l.end = () => PrHide(ref hidden, null);
        }

        /// <summary>Takes a piece out of the picture (under the floor), and gives back the one before.</summary>
        static void PrHide(ref RagdollPawn was, RagdollPawn now)
        {
            if (was == now) return;
            if (was != null && was.skin != null) was.skin.forceRenderingOff = false;
            if (now != null && now.skin != null) now.skin.forceRenderingOff = true;
            was = now;
        }

        // 가짜 천국문.
        Transform PrHeavenGate(Transform parent, bool light)
        {
            var g = PrGroup(parent, "heaven");
            var gold = PrM("#FFD461", 0.85f, 0.9f, 0.35f);
            foreach (int s in new[] { -1, 1 })
            {
                PrPart(g, PrLathe("pillar", 20, 0f, 0f, 0.28f, 0f, 0.28f, 0.12f, 0.18f, 0.18f, 0.16f, 1.3f, 0.15f, 2.4f, 0.24f, 2.52f, 0.24f, 2.62f, 0f, 2.62f), PrM("#FFF7E2", 0.6f, 0f, 0.15f), V(1.15f * s, 0f, 0f), Vector3.one);
                PrPart(g, PrBall, gold, V(1.15f * s, 2.78f, 0f), V(0.19f));
                // The leaf stands open.
                var leaf = PrGroup(g, "leaf", V(0.95f * s, 0f, 0.05f), E(0f, 62f * s, 0f));
                for (int i = 0; i < 6; i++) PrPart(leaf, PrDrum, gold, V(-s * (0.08f + 0.15f * i), 0.1f, 0f), V(0.022f, 1.9f + 0.1f * i, 0.022f));
                foreach (float y in new[] { 0.2f, 1.1f, 1.9f }) PrPart(leaf, PrBox(0.86f, 0.05f, 0.05f, 0.015f), gold, V(-s * 0.45f, y, 0f), Vector3.one);
            }
            for (int i = 0; i <= 12; i++)
            {
                float a = Mathf.PI * i / 12f;
                PrPart(g, PrBall, PrM("#FFFFFF", 0.1f, 0f, 0.5f), V(Mathf.Cos(a) * 1.3f, 2.7f + Mathf.Sin(a) * 0.7f, 0f), V(0.26f + 0.05f * (i % 3)), null, false);
            }
            for (int i = 0; i < 9; i++) PrPart(g, PrBall, PrM("#FFFFFF", 0.1f, 0f, 0.5f), V(-1.9f + 0.48f * i, 0.05f, -0.1f + 0.25f * (i % 2)), V(0.36f, 0.2f, 0.3f), null, false);
            if (!light) return g;
            PrPart(g, PrStand, PrM("#FFF3C4", 0f, 0f, 3.2f), V(0f, 0f, 0.02f), V(1.95f, 2.75f, 1f), null, false);
            PrPart(g, PrStand, PrM("#FFF3C4", 0f, 0f, 3.2f), V(0f, 0f, 0.03f), V(1.95f, 2.75f, 1f), E(0f, 180f, 0f), false);
            return g;
        }

        void PrHeaven(PrLook l)
        {
            var t = l.t;
            var g = PrHeavenGate(l.root, true);
            var rays = PrGroup(l.root, "rays");
            for (int i = 0; i < 3; i++) PrPart(rays, PrStand, PrLight("#FFE08A", 0.5f, texBeam), Vector3.zero, V(3.4f, 13f, 1f), E(0f, i * 60f, 0f), false);
            PrPart(rays, PrFlat, PrLight("#FFE08A", 0.9f, texSoft), V(0f, 0.05f, 0f), V(7f), null, false);
            AudioSource song = null;
            float pull = 0f;
            l.step = dt =>
            {
                g.SetPositionAndRotation(t.at, PrLook2(t.dir));
                g.localScale = V(Kit.EaseOutBack(Mathf.Clamp01(l.age / 0.5f)) + 0.001f);
                rays.position = t.at;
                rays.rotation = E(0f, Clock * 20f, 0f);
                if (Random.value < dt * 14f) PrBitAt(PrStar, PrM("#FFE08A", 0.6f, 0.2f, 1.8f), t.at + V(Random.Range(-1.2f, 1.2f), Random.Range(0.2f, 2.6f), 0f), t.dir * Random.Range(0.4f, 1.4f) + Vector3.up * 0.4f, V(0.05f), 1.2f, 0f);
                // What it draws in: dust and light from five metres round, faster the nearer.
                pull -= dt;
                if (pull <= 0f && l.age > 0.6f)
                {
                    pull = 0.045f;
                    float a = Random.Range(0f, Mathf.PI * 2f), far = Random.Range(3.4f, 5f);
                    Vector3 from = t.at + V(Mathf.Cos(a) * far, Random.Range(0.15f, 1.6f), Mathf.Sin(a) * far), to = t.at + Vector3.up * 1.1f;
                    PrBitAt(PrStar, PrM(Random.value < 0.5f ? "#FFE9A8" : "#FFFFFF", 0.3f, 0f, 1.4f), from, (to - from) * 1.5f, V(Random.Range(0.03f, 0.06f)), 0.6f, 0f);
                }
                if (song == null) song = PrLoop(PrSnd.Choir, 1.26f);
                if (song != null) song.volume = PrVolume(0.42f * Mathf.Pow(PrNear(t.at, 36f), 0.8f));
            };
            l.leave = gone =>
            {
                g.localScale = V(Mathf.Max(0.01f, 1f - gone / 0.3f));
                rays.gameObject.SetActive(false);
                if (song != null) song.volume *= 0.85f;
                return gone < 0.3f;
            };
            l.end = () => { if (song != null) Destroy(song); };
        }

        // 파이프 오르간: ten keys lying in the road, pipes at its side.
        void PrOrgan(PrLook l)
        {
            var t = l.t;
            float longWay = t.size > 1f ? t.size : 8f;
            const float Wide = 6f;
            int n = RagdollPawn.OrganKeys;
            var g = PrGroup(l.root, "organ");
            var keys = new List<Transform>();
            var rest = new float[n];   // (on a slope or a stair each key lies on its own floor)
            float Rise(float z) => RagdollPawn.LaidFloor(t, t.at + PrLook2(t.dir) * V(0f, 0f, z)).y - t.at.y;
            for (int i = 0; i < n; i++)
            {
                float z = ((i + 0.5f) / n - 0.5f) * longWay;
                rest[i] = Rise(z);
                var k = PrGroup(g, "key" + i, V(0f, rest[i], z));
                PrPart(k, PrBox(Wide, 0.12f, longWay / n - 0.04f, 0.03f), PrM("#FBF7EC", 0.75f), V(0f, 0.05f, 0f), Vector3.one);
                if (i % 7 != 2 && i % 7 != 6) PrPart(k, PrBox(Wide * 0.55f, 0.16f, longWay / n * 0.5f, 0.03f), PrM("#1E1A1C", 0.8f), V(Wide * 0.2f, 0.09f, longWay / n * 0.5f), Vector3.one);
                keys.Add(k);
            }
            for (int i = 0; i < 9; i++)
            {
                float h = 1.5f + 1.7f * Mathf.Sin(Mathf.PI * (i + 0.5f) / 9f);
                PrPart(g, PrLathe("pipe", 16, 0f, 0f, 0.05f, 0f, 0.13f, 0.12f, 0.13f, 1f, 0.11f, 1f), PrM("#D9B24C", 0.85f, 0.95f), V(-Wide * 0.5f - 0.3f, Rise((i - 4f) * longWay / 9.5f), (i - 4f) * longWay / 9.5f), V(1.5f, h, 1.5f));
            }
            l.step = dt =>
            {
                g.SetPositionAndRotation(t.at, PrLook2(t.dir));
                g.localScale = V(1f, Kit.EaseOutBack(Mathf.Clamp01(l.age / 0.4f)) * Mathf.Clamp01(t.Left / 0.3f) + 0.001f, 1f);
                for (int i = 0; i < n; i++) keys[i].localPosition = Vector3.MoveTowards(keys[i].localPosition, new Vector3(0f, rest[i], keys[i].localPosition.z), dt * 0.5f);
            };
        }

        /// <summary>A key pressed: it dips, blows.</summary>
        void PrOrganKey(ushort uid, int key)
        {
            foreach (var l in prLooks)
            {
                if (l.t.uid != uid) continue;
                var k = l.root.Find("organ/key" + key);
                if (k != null) k.localPosition += Vector3.down * 0.1f;
            }
        }

        // 성물함.
        Transform PrCasket(Transform parent)
        {
            var g = PrGroup(parent, "casket");   // (its mouth down at 0)
            var wood = PrM("#7E2F3A", 0.4f);
            var gold = PrM("#E3AE3D", 0.8f, 0.9f);
            PrPart(g, PrBox(0.9f, 0.62f, 0.9f, 0.05f), wood, V(0f, 0.31f, 0f), Vector3.one);
            foreach (float y in new[] { 0.04f, 0.58f }) PrPart(g, PrBox(0.98f, 0.09f, 0.98f, 0.03f), gold, V(0f, y, 0f), Vector3.one);
            foreach (float x in new[] { -0.44f, 0.44f })
                foreach (float z in new[] { -0.44f, 0.44f }) PrPart(g, PrBox(0.1f, 0.6f, 0.1f, 0.02f), gold, V(x, 0.31f, z), Vector3.one);
            for (int i = 0; i < 4; i++) PrPart(g, PrBall, PrM(i % 2 == 0 ? "#4BC3FF" : "#FF5A6E", 0.95f, 0f, 0.3f), E(0f, i * 90f, 0f) * V(0f, 0.31f, 0.46f), V(0.09f), null, false);
            return g;
        }

        void PrBoxOver(PrLook l)
        {
            var t = l.t;
            var g = PrCasket(l.root);
            float stretch = 1f;
            l.step = dt =>
            {
                // Over the head of the one inside, who stands on it upside down: only the legs come out of the top.
                var who = t.target;
                if (who == null) return;
                float k = t.phase == 0 ? Mathf.Clamp01(t.age / Mathf.Max(0.05f, t.life)) : 1f;
                Vector3 at = t.owner != null && t.phase == 1 ? PrAt(who, BodyId.Hips) + Vector3.down * 0.72f : t.drawn + Vector3.down * 0.5f;
                g.SetPositionAndRotation(at, PrLook2(t.owner != null ? t.owner.Facing : t.dir) * E(t.phase == 1 ? 4f * Mathf.Sin(Clock * 17f) : 0f, 0f, t.phase == 1 ? 5f * Mathf.Sin(Clock * 13f) : 0f));
                // (Wider for each one more in it.)
                stretch = Mathf.MoveTowards(stretch, 1f + 0.22f * t.crew.Count, Dt * 2f);
                float grown = Kit.EaseOutBack(k) + 0.001f;
                g.localScale = V(grown * stretch, grown, grown * stretch);
            };
            l.leave = PrShrink(g, () => g.position, 0.25f);
        }

        // ---------------------------------------------------------------- moments

        void PrCastPlain(SkillFxEvent e, int id)
        {
            switch (id)
            {
                case PawnRushSkillIds.OwnPawns: PrSound(PrSnd.Fanfare, e.at, 0.5f, 1.3f, 40f); break;
                case PawnRushSkillIds.SaintSandals: PrSound(PrSnd.Swish, e.at, 0.7f, 1f, 30f); break;
                case PawnRushSkillIds.SinWeight: PrSound(PrSnd.Chain, e.at, 0.8f, 0.9f, 45f); PrSound(PrSnd.Thud, e.at, 0.9f, 1f, 45f, 0.25f); break;
                case PawnRushSkillIds.FatePin: PrSound(PrSnd.Chime, e.at, 0.7f, 0.8f, 50f); break;
                case PawnRushSkillIds.BackBell: PrSound(PrSnd.Bell, e.at, 0.3f, 2.6f, 25f); break;
                case PawnRushSkillIds.SaintFinger: PrSound(PrSnd.Scream, e.at, 0.7f, 1.1f, 40f); break;
                case PawnRushSkillIds.ChurchGate: PrSound(PrSnd.Slip, e.at, 0.6f, 0.7f, 50f); break;
                case PawnRushSkillIds.Skewer: PrSound(PrSnd.Swish, e.at, 0.9f, 0.7f, 45f); break;
                case PawnRushSkillIds.BitingSkull: PrSound(PrSnd.Fail, e.at, 0.6f, 1.6f, 30f); break;
                case PawnRushSkillIds.HolyOil: PrSound(PrSnd.Suck, e.at, 0.5f, 0.7f, 25f); break;
                case PawnRushSkillIds.LastCandles: PrSound(PrSnd.Chime, e.at, 0.4f, 0.9f, 25f); break;
                case PawnRushSkillIds.Flock: PrSound(PrSnd.Sheep, e.at, 0.7f, 1f, 35f); break;
                case PawnRushSkillIds.HeavenKey: PrSound(PrSnd.Lock, e.at, 0.8f, 1f, 25f); break;
                case PawnRushSkillIds.FakeHeaven: PrSound(PrSnd.Rise, e.at, 0.7f, 1f, 45f); break;
                case PawnRushSkillIds.Organ: for (int i = 0; i < 3; i++) PrSound(PrSnd.Organ, e.at, 0.4f, new[] { 1f, 1.26f, 1.5f }[i], 40f); break;
                case PawnRushSkillIds.Reliquary: PrSound(PrSnd.Suck, e.at, 0.9f, 1f, 30f); break;
                default: PrCastMore(e, id); break;
            }
        }

        void PrHitPlain(SkillFxEvent e, int id, int extra)
        {
            var who = e.target;
            switch (id)
            {
                case PawnRushSkillIds.OwnPawns:
                    PrSound(PrSnd.Pop, e.at, 0.7f, 1.3f, 25f);
                    PrWord("으악!", e.at + Vector3.up * 0.6f, Vector3.up * 0.6f, Color.white, 0.22f, 0.8f);
                    break;
                case PawnRushSkillIds.SaintSandals: PrSound(PrSnd.Slap, e.at, 0.8f, 1.2f, 30f); PrWord("철썩!", e.at + Vector3.up * 1.3f, Vector3.up * 0.4f, Hex("#FFD23F"), 0.32f, 0.8f); break;
                case PawnRushSkillIds.FatePin:
                    PrSound(PrSnd.Boom, e.at, 0.9f, 1.3f, 45f);
                    PrFlash(e.at, 1.3f);
                    PrWord("뻥!", e.at + Vector3.up * 0.8f, Vector3.up * 0.6f, Hex("#C79BFF"), 0.5f, 0.8f);
                    if (who != null) CmStreak(who, CmDust, 0.8f);
                    break;
                case PawnRushSkillIds.BackBell: PrDang(e.at + Vector3.up * 0.7f, e.at, 0.9f, 1f); RealThud(e.at, 1f, 10, 0.5f, 5); Shake(0.09f * PrNear(e.at, 18f), 0.25f); break;
                case PawnRushSkillIds.ChurchGate:
                    if (extra == 1)
                    {
                        // Right on the forehead, and off its wood he bounces.
                        PrSound(PrSnd.Bonk, e.at, 1f, 0.7f, 45f);
                        PrSound(PrSnd.Pop, e.at, 0.7f, 0.7f, 35f, 0.05f);
                        PrFlash(e.at, 1.3f);
                        PrWord("꽝!", e.at + Vector3.up * 0.7f, Vector3.up * 0.6f, Hex("#FFD23F"), 0.6f, 0.8f, 0.5f, 10f);
                        if (who != null) { CmSmack(who, e.at, e.dir, CmDust, 1.2f); CmStreak(who, CmDust, 0.8f); }
                        break;
                    }
                    PrSound(PrSnd.Boom, e.at, 0.8f, 0.8f, 45f);
                    PrSound(PrSnd.Door, e.at, 0.8f, 0.8f, 40f);
                    break;
                case PawnRushSkillIds.Congrats:
                    if (extra != 1)   // (10 + the place he came in)
                    {
                        PrSound(PrSnd.Fanfare, e.at, 1f, 1f, 60f);
                        PrSound(PrSnd.Fanfare, e.at, 0.8f, 1.26f, 60f, 0.35f);
                        PrParty(e.at + Vector3.up * 0.8f, 60, 4f);
                        PrWord($"{Mathf.Clamp(extra - 10, 1, 9)}등! 축하합니다!", e.at + Vector3.up * 1f, Vector3.up * 0.2f, Hex("#FFD23F"), 0.48f, 1.6f, 0.05f);
                        PrFlash(e.at + Vector3.up * 0.5f, 1.4f);
                    }
                    else { PrSound(PrSnd.Slip, e.at, 0.9f, 1f, 45f); PrSound(PrSnd.Scream, e.at, 0.8f, 1f, 45f, 0.1f); PrWord("덜컥!", e.at + Vector3.up * 0.7f, Vector3.up * 0.5f, Color.white, 0.4f, 0.8f); }
                    break;
                case PawnRushSkillIds.Skewer:
                    if (extra == 20)
                    {
                        // Off the stick, every one another way.
                        PrSound(PrSnd.Pop, e.at, 0.9f, Random.Range(0.7f, 1.1f), 40f);
                        PrSound(PrSnd.Swish, e.at, 0.6f, 1.1f, 35f);
                        PrFlash(e.at, 1f);
                        if (who != null) CmStreak(who, CmDust, 0.8f);
                        PrWord("뽕!", e.at + Vector3.up * 0.8f, Vector3.up * 0.7f, Hex("#FFD23F"), 0.44f, 0.8f, 0.4f, Random.Range(-14f, 14f));
                        break;
                    }
                    PrSound(PrSnd.Bonk, e.at, 0.7f, 0.8f + 0.15f * extra, 35f); PrFlash(e.at, 0.8f); PrWord(extra + "명!", e.at + Vector3.up * 0.9f, Vector3.up * 0.5f, Hex("#FFD23F"), 0.36f, 0.8f); break;
                case PawnRushSkillIds.BitingSkull:
                    if (extra == 2)
                    {
                        PrSound(PrSnd.Boom, e.at, 1f, 1f, 60f);
                        PrFlash(e.at, 2.6f);
                        CmPoof(e.at, CmDust, 20, 1f, 1f, 0.7f);
                        for (int i = 0; i < 16; i++) PrBitAt(PrBox(0.08f, 0.05f, 0.05f, 0.01f), PrM("#F1E8D2", 0.4f), e.at, Random.onUnitSphere * 4f + Vector3.up * 3f, Vector3.one, 1.4f, 9.8f, 0f, 800f, true);
                        Shake(0.15f * PrNear(e.at, 22f), 0.35f);
                        PrWord("펑!!", e.at + Vector3.up * 0.8f, Vector3.up * 0.5f, Hex("#FF6A3D"), 0.7f, 0.9f);
                        break;
                    }
                    PrSound(PrSnd.Snap, e.at, 0.8f, 1.4f, 30f);
                    PrWord(extra == 1 ? "옮았다!" : "콱!", e.at + Vector3.up * 1f, Vector3.up * 0.5f, Hex("#FF6A3D"), 0.36f, 0.9f);
                    break;
                case PawnRushSkillIds.HolyOil: PrSound(PrSnd.Slip, e.at, 0.8f, 1.2f, 30f); PrWord("미끌!", e.at + Vector3.up * 1.2f, Vector3.up * 0.4f, Hex("#F6C945"), 0.36f, 0.8f); break;
                case PawnRushSkillIds.AngelFeather:
                    PrSound(PrSnd.Sneeze, e.at, 1f, Random.Range(0.95f, 1.1f), 40f);
                    if (who != null) SayBubble(who, "에취!", 0.9f, 0.32f);
                    for (int i = 0; i < 22; i++) PrBitAt(PrBall, PrM("#D9F2FF", 0.9f, 0f, 0.2f), e.at + e.dir * 0.2f, e.dir * Random.Range(3f, 6f) + Random.insideUnitSphere * 1.4f, V(Random.Range(0.012f, 0.03f)), 0.6f, 6f, 1f, 0f);
                    RealPuff(e.at + e.dir * 0.5f, CmDust, 5, 0.25f, 0.35f, 0.4f, 0.1f, e.dir * 2f);
                    break;
                case PawnRushSkillIds.LastCandles:
                    if (extra > 0)
                    {
                        // One candle, a small bang: back he goes.
                        PrSound(PrSnd.Boom, e.at, 0.6f, 1.6f, 40f);
                        PrFlash(e.at, 1.1f);
                        CmPoof(e.at, CmDust, 7, 0.6f, 0.6f, 0.45f);
                        PrWord(extra == 2 ? "펑! 하나…" : "펑! 둘…", e.at + Vector3.up * 0.9f, Vector3.up * 0.3f, Hex("#FFB43A"), 0.4f, 1f);
                        if (who != null) CmStreak(who, CmDust, 0.6f);
                        break;
                    }
                    PrSound(PrSnd.Boom, e.at, 1f, 1.1f, 55f);
                    PrFlash(e.at, 2.2f);
                    CmPoof(e.at, CmDust, 16, 1f, 0.9f, 0.6f);
                    Shake(0.13f * PrNear(e.at, 20f), 0.3f);
                    PrWord("셋! 펑!", e.at + Vector3.up * 1f, Vector3.up * 0.5f, Hex("#FF6A3D"), 0.6f, 0.9f);
                    if (who != null) CmStreak(who, CmDust, 0.9f);
                    break;
                case PawnRushSkillIds.Flock:
                    PrSound(PrSnd.Sheep, e.at, 0.8f, extra >= 8 ? 1.5f : 1.15f, 30f);
                    PrSound(PrSnd.Pop, e.at, 0.7f, 0.7f, 30f);
                    for (int i = 0; i < 7; i++) PrBitAt(PrBall, PrM("#FBF7EC", 0.1f), e.at, Random.onUnitSphere * 1.6f + Vector3.up, V(0.05f), 0.9f, 2f, 1.5f);
                    PrWord(extra >= 8 ? "데굴데굴" : "퉁!", e.at + Vector3.up * 0.9f, Vector3.up * 0.4f, Color.white, 0.34f, 0.7f);
                    break;
                case PawnRushSkillIds.HeavenKey:
                    if (extra == 0) { PrSound(PrSnd.Lock, e.at, 1f, 0.9f, 35f); PrSound(PrSnd.Scream, e.at, 0.7f, 1.2f, 35f); PrSound(PrSnd.Boom, e.at, 0.8f, 1.1f, 35f, 0.55f); PrWord("덜컥!", e.at + Vector3.up * 1f, Vector3.up * 0.4f, Hex("#FFD23F"), 0.45f, 0.8f); Shake(0.06f * PrNear(e.at, 14f), 0.2f); }
                    else { PrSound(PrSnd.Boom, e.at, 0.7f, 1.4f, 35f); RealPuff(e.at + Vector3.up * 0.2f, CmDust, 9, 0.7f, 0.5f, 0.5f); }
                    break;
                case PawnRushSkillIds.FakeHeaven:
                    if (extra == 0) { PrSound(PrSnd.Pop, e.at, 0.9f, 0.8f, 35f); PrFlash(e.at, 1.6f); }
                    else { PrSound(PrSnd.Scream, e.at, 1f, 1f, 45f); PrFlash(e.at, 1.4f); PrWord("으아아아악!", e.at + Vector3.up * 0.6f, Vector3.down * 3f, Color.white, 0.5f, 1.2f); }
                    break;
                case PawnRushSkillIds.Organ:
                {
                    int[] scale = { 0, 2, 4, 5, 7, 9, 11, 12, 14, 16 };
                    PrSound(PrSnd.Organ, e.at, 0.9f, Mathf.Pow(2f, scale[Mathf.Clamp(extra, 0, 9)] / 12f), 45f);
                    PrOrganKey((ushort)Mathf.RoundToInt(e.normal.y), extra);
                    for (int i = 0; i < 5; i++) PrNote(e.at + Vector3.up * 0.3f, Vector3.up * Random.Range(2f, 4f) + Random.insideUnitSphere, 0.22f, i);
                    RealPuff(e.at, CmDust, 7, 0.5f, 0.42f, 0.45f, 1.2f, Vector3.up * 3f);
                    PrWord("뿌우!", e.at + Vector3.up * 1.2f, Vector3.up * 1.2f, Hex(prNoteTone[extra % prNoteTone.Length]), 0.42f, 0.8f);
                    break;
                }
                case PawnRushSkillIds.Reliquary:
                    PrSound(extra == 0 ? PrSnd.Boom : PrSnd.Pop, e.at, 0.7f, extra == 0 ? 1.7f : 0.8f, 30f);
                    PrWord(extra == 0 ? "쏙!" : "와르르", e.at + Vector3.up * 0.9f, Vector3.up * 0.4f, Hex("#FFD23F"), 0.4f, 0.8f);
                    break;
                default: PrHitMore(e, id, extra); break;
            }
        }

        // ---------------------------------------------------------------- the small model of each

        /// <summary>The result as a thing one could hold, about 0.4 across, its middle at 0.</summary>
        void PrIcon(int id, Transform to)
        {
            Transform Fit(Transform g, float scale, Vector3 at) { g.localScale = V(scale); g.localPosition = at; return g; }
            switch (id)
            {
                case PawnRushSkillIds.Doves: { var d = PrMakeDove(to, 1.7f); d.root.localPosition = V(0f, -0.16f, 0f); PrDoveWings(d, 1f, 1.2f); break; }
                case PawnRushSkillIds.OwnPawns: for (int i = -1; i <= 1; i++) Fit(PrLittlePawn(to, "#F2E6CC", i == 0 ? "#3D8FE2" : "#E2453C"), 0.5f, V(i * 0.17f, -0.15f, 0f)); break;
                case PawnRushSkillIds.SaintSandals: Fit(PrSandal(to, -1), 1.1f, V(-0.1f, -0.06f, 0f)); Fit(PrSandal(to, 1), 1.1f, V(0.1f, -0.06f, 0f)); break;
                case PawnRushSkillIds.SinWeight:
                    PrPart(to, PrBall, PrM("#3D4047", 0.6f, 0.7f), V(0f, -0.05f, 0f), V(0.15f));
                    for (int i = 0; i < 4; i++) PrPart(to, PrRing(0.28f), PrM("#7D828C", 0.7f, 0.8f), V(0.02f * i, 0.12f + 0.055f * i, 0f), V(0.036f, 0.03f, 0.036f), E(90f, i % 2 * 90f, 0f));
                    break;
                case PawnRushSkillIds.FatePin:
                    foreach (int s in new[] { -1, 1 })
                    {
                        PrPart(to, PrCone, PrM("#C9CEDA", 0.8f, 0.9f), V(0.13f * s, 0.05f, 0f), V(0.02f, 0.24f, 0.02f), E(180f, 0f, 0f));
                        PrPart(to, PrBall, PrM("#E2453C", 0.7f), V(0.13f * s, 0.1f, 0f), V(0.07f));
                    }
                    PrPart(to, PrDrum, PrM("#C79BFF", 0.4f, 0f, 2f), V(-0.13f, 0.1f, 0f), V(0.014f, 0.26f, 0.014f), E(0f, 0f, -90f), false);
                    break;
                case PawnRushSkillIds.BackBell: Fit(PrBellModel(to, "#D9A441", false), 0.34f, V(0f, 0f, 0f)); break;
                case PawnRushSkillIds.SaintFinger: Fit(PrFingerModel(to), 0.8f, V(0f, -0.02f, -0.2f)); break;
                case PawnRushSkillIds.Greed: Fit(PrBagModel(to), 0.55f, V(0f, -0.17f, 0f)); break;
                case PawnRushSkillIds.GreatBell: Fit(PrBellModel(to), 0.44f, V(0f, 0f, 0f)); break;
                case PawnRushSkillIds.ChurchGate: Fit(PrGateModel(to, 9f, 7f, out _, out _), 0.044f, V(0f, -0.17f, 0f)); break;
                case PawnRushSkillIds.Congrats:
                    PrPart(to, PrLathe("cup", 20, 0f, 0f, 0.09f, 0f, 0.09f, 0.03f, 0.025f, 0.05f, 0.025f, 0.12f, 0.09f, 0.17f, 0.13f, 0.27f, 0.14f, 0.36f, 0.12f, 0.36f, 0.1f, 0.26f, 0f, 0.18f), PrM("#FFCB45", 0.85f, 0.9f, 0.15f), V(0f, -0.18f, 0f), Vector3.one);
                    foreach (int s in new[] { -1, 1 }) PrPart(to, PrRing(0.2f), PrM("#FFCB45", 0.85f, 0.9f, 0.15f), V(0.15f * s, 0.08f, 0f), V(0.06f), E(90f, 0f, 0f));
                    PrPart(to, PrStar, PrM("#E2453C", 0.5f), V(0f, 0.07f, 0.13f), V(0.05f));
                    break;
                case PawnRushSkillIds.Skewer: { var c = PrCandlestick(to, 1.8f); c.localScale = V(0.26f); c.localRotation = E(-50f, 0f, 0f); c.localPosition = V(0f, 0.18f, 0.16f); break; }
                case PawnRushSkillIds.BitingSkull: Fit(PrSkullModel(to, out var jaw), 0.62f, V(0f, 0.03f, 0f)); jaw.localRotation = E(16f, 0f, 0f); break;
                case PawnRushSkillIds.Pole: { var p = PrGroup(to, "p", Vector3.zero, E(0f, 0f, 42f)); PrPoleModel(p); p.localScale = V(1.5f, 0.24f, 1.5f); foreach (Transform c in p) if (c.name.StartsWith("crack")) c.gameObject.SetActive(false); break; }
                case PawnRushSkillIds.HolyOil: Fit(PrJug(to), 0.75f, V(0f, -0.17f, 0f)); break;
                case PawnRushSkillIds.AngelFeather: { var p = PrPlume(to); p.localScale = V(0.72f); p.localRotation = E(0f, 0f, 24f); p.localPosition = V(0.07f, -0.14f, 0f); break; }
                case PawnRushSkillIds.Confession: { var b = PrGroup(to, "b"); PrBookModel(b, false); b.localScale = V(0.62f); b.localRotation = E(0f, 0f, 12f); break; }
                case PawnRushSkillIds.LastCandles:
                    for (int i = 0; i < 3; i++)
                    {
                        PrPart(to, PrDrum, PrM("#FBF3DC", 0.5f), V((i - 1) * 0.12f, -0.18f, 0f), V(0.04f, 0.2f + 0.05f * (i % 2), 0.04f));
                        PrFlame(to, V((i - 1) * 0.12f, 0.03f + 0.05f * (i % 2), 0f), 0.9f);
                    }
                    break;
                case PawnRushSkillIds.Flock: Fit(PrSheepModel(to), 0.42f, V(0f, -0.18f, 0f)); break;
                case PawnRushSkillIds.HeavenKey: { var k = PrKeyModel(to); k.localScale = V(0.36f); k.localRotation = E(0f, 0f, 30f); k.localPosition = V(0.1f, -0.17f, 0f); break; }
                case PawnRushSkillIds.FakeHeaven: Fit(PrHeavenGate(to, true), 0.11f, V(0f, -0.17f, 0f)); break;
                case PawnRushSkillIds.Choir: Fit(PrMakeSinger(to, 0f).root, 0.6f, V(0f, -0.18f, 0f)); break;
                case PawnRushSkillIds.Organ:
                    for (int i = 0; i < 5; i++) PrPart(to, PrLathe("pipe", 16, 0f, 0f, 0.05f, 0f, 0.13f, 0.12f, 0.13f, 1f, 0.11f, 1f), PrM("#D9B24C", 0.85f, 0.95f), V((i - 2) * 0.075f, -0.15f, 0f), V(0.26f, 0.2f + 0.13f * (2 - Mathf.Abs(i - 2)), 0.26f));
                    PrPart(to, PrBox(0.42f, 0.07f, 0.12f, 0.012f), PrM("#7A4B2A", 0.4f), V(0f, -0.16f, 0.02f), Vector3.one);
                    break;
                case PawnRushSkillIds.Reliquary: Fit(PrCasket(to), 0.36f, V(0f, -0.12f, 0f)); break;
                default: if (!PrIconMore(id, to) && !PrIconCoins(id, to)) PrPart(to, PrStar, PrM("#FFD23F", 0.6f, 0.2f, 1f), Vector3.zero, V(0.15f)); break;
            }
        }
    }
}
