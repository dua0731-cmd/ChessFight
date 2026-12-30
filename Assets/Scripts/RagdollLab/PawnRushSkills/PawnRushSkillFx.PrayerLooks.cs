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
    /// R1251: the look of the six results of the prayer that dy wanted finished with care (2026-12-30): the doves, the punishment
    /// of greed, the great bell, the choir, the confession book (the pole is in his hands: PawnRushSkillFx.Prayer.cs). The other
    /// eighteen, plain shapes that work: PawnRushSkillFx.PrayerPlain.cs. Every look reads its record only.
    /// </summary>
    public sealed partial class PawnRushSkillFx
    {
        void PrBuild(PrLook l)
        {
            switch (l.t.id)
            {
                case PawnRushSkillIds.Doves: PrDoves(l); break;
                case PawnRushSkillIds.Greed: PrGreed(l); break;
                case PawnRushSkillIds.GreatBell: PrGreatBell(l); break;
                case PawnRushSkillIds.Choir: PrChoir(l); break;
                case PawnRushSkillIds.Confession: PrConfession(l); break;
                default: PrBuildPlain(l); break;
            }
        }

        /// <summary>How far over the head's middle the piece ends.</summary>
        static float PrTop(RagdollPawn p)
        {
            switch (p.Piece)
            {
                case PieceKind.Pawn: return 0.3f;
                case PieceKind.Rook: return 0.36f;
                case PieceKind.Knight: return 0.42f;
                case PieceKind.King: return 0.55f;
                default: return 0.48f;
            }
        }

        // ---------------------------------------------------------------- the doves

        sealed class PrDove
        {
            public Transform root, head, wingL, wingR;
            public float phase, flap, peck;
            public Vector3 from, at, v;
            public Quaternion turn;
        }

        PrDove PrMakeDove(Transform parent, float scale = 1f)
        {
            var d = new PrDove { root = PrGroup(parent, "Dove"), phase = Random.value * 10f };
            d.root.localScale = V(scale);
            var body = PrGroup(d.root, "body");
            var white = PrM("#F7F8FB", 0.3f);
            var grey = PrM("#C9D0DB", 0.25f);
            // The body (looking along +Z), a breast, a fan of a tail.
            PrPart(body, PrBall, white, V(0f, 0.075f, 0f), V(0.07f, 0.068f, 0.108f), E(-14f, 0f, 0f));
            PrPart(body, PrBall, white, V(0f, 0.085f, 0.055f), V(0.058f, 0.062f, 0.06f));
            var tail = PrPlate("dovetail", 0.012f, -0.022f, 0f, 0.022f, 0f, 0.052f, 0.1f, 0.028f, 0.114f, 0f, 0.118f, -0.028f, 0.114f, -0.052f, 0.1f);
            PrPart(body, tail, white, V(0f, 0.07f, -0.085f), Vector3.one, E(-80f, 0f, 0f));
            var foot = PrM("#EE8B8B", 0.3f);
            foreach (float x in new[] { -0.026f, 0.026f })
            {
                PrPart(body, PrDrum, foot, V(x, -0.004f, 0.012f), V(0.006f, 0.03f, 0.006f), null, false);
                PrPart(body, PrBox(0.024f, 0.006f, 0.034f, 0.002f), foot, V(x, 0f, 0.02f), Vector3.one, null, false);
            }
            d.head = PrGroup(d.root, "head", V(0f, 0.135f, 0.075f));
            PrPart(d.head, PrBall, white, V(0f, 0.018f, 0.008f), V(0.043f, 0.043f, 0.046f));
            PrPart(d.head, PrCone, PrM("#F29A3C", 0.45f), V(0f, 0.012f, 0.045f), V(0.013f, 0.04f, 0.013f), E(98f, 0f, 0f), false);
            var eye = PrM("#1B1B22", 0.9f);
            var shine = PrM("#FFFFFF", 0.9f, 0f, 0.6f);
            foreach (float x in new[] { -1f, 1f })
            {
                PrPart(d.head, PrBall, eye, V(0.034f * x, 0.026f, 0.024f), V(0.0105f), null, false);
                PrPart(d.head, PrBall, shine, V(0.041f * x, 0.031f, 0.029f), V(0.004f), null, false);
            }
            // Wings: a plate of feathers with a grey hem, hinged at the shoulder.
            var wing = PrPlate("dovewing", 0.012f, 0f, -0.045f, 0.09f, -0.062f, 0.17f, -0.05f, 0.215f, -0.012f, 0.2f, 0.026f, 0.13f, 0.05f, 0.05f, 0.052f, 0f, 0.04f);
            var hem = PrPlate("dovehem", 0.008f, 0.02f, -0.075f, 0.1f, -0.086f, 0.19f, -0.066f, 0.24f, -0.02f, 0.2f, -0.012f, 0.1f, -0.05f, 0.02f, -0.045f);
            foreach (int s in new[] { -1, 1 })
            {
                var hinge = PrGroup(d.root, "wing", V(0.05f * s, 0.105f, 0.03f));
                var lay = PrGroup(hinge, "lay", Vector3.zero, E(90f, 0f, 0f));
                lay.localScale = new Vector3(s, 1f, 1f);
                PrPart(lay, wing, white, Vector3.zero, Vector3.one);
                PrPart(lay, hem, grey, V(0f, 0f, 0.004f), Vector3.one);
                if (s < 0) d.wingL = hinge; else d.wingR = hinge;
            }
            return d;
        }

        /// <summary>Wings: <paramref name="open"/> 0 folded on the back, 1 beating.</summary>
        void PrDoveWings(PrDove d, float open, float speed)
        {
            d.flap += speed;
            float beat = Mathf.Sin(d.flap);
            float up = Mathf.Lerp(-58f, 12f + 52f * beat, open), back = Mathf.Lerp(66f, 6f - 14f * beat, open);
            d.wingR.localRotation = E(0f, back, 0f) * E(0f, 0f, up);
            d.wingL.localRotation = E(0f, -back, 0f) * E(0f, 0f, -up);
        }

        void PrFeather(Vector3 at, int n, float speed = 1.4f, float size = 1f)
        {
            var mesh = PrPlate("featherbit", 0.004f, 0f, -0.06f, 0.016f, -0.03f, 0.02f, 0.02f, 0f, 0.06f, -0.02f, 0.02f, -0.016f, -0.03f);
            for (int i = 0; i < n; i++)
                PrBitAt(mesh, PrM(i % 3 == 0 ? "#DDE2EA" : "#FFFFFF", 0.2f, 0f, 0.12f), at + Random.insideUnitSphere * 0.12f, Random.onUnitSphere * speed + Vector3.up * speed * 0.7f, V(Random.Range(0.8f, 1.5f) * size), Random.Range(1.2f, 2f), 1.5f, 1.9f, 260f);
        }

        void PrDoves(PrLook l)
        {
            var t = l.t;
            var birds = new List<PrDove>();
            // Four on the head, one over his eyes, two on the shoulders, two that find no room.
            const int N = 9;
            for (int i = 0; i < N; i++)
            {
                var d = PrMakeDove(l.root, i == 4 ? 1.25f : Random.Range(1.02f, 1.2f));
                float a = i * 2.4f;
                d.from = V(Mathf.Cos(a) * 3.4f, 4.6f + 0.5f * (i % 3), Mathf.Sin(a) * 3.4f);
                birds.Add(d);
            }
            // The one who wears them sees wings: two big ones beating before his eyes.
            var veil = new List<PrDove>();
            float coo = 0.3f, feathers = 0f, arrived = -1f;
            Vector3 last = t.at;

            Vector3 Perch(RagdollPawn who, int i, out Quaternion turn)
            {
                Vector3 up = HeadUp(who), f = who.Facing;
                f = Vector3.ProjectOnPlane(f, up).normalized;
                if (f.sqrMagnitude < 0.5f) f = who.Facing;
                var stand = Quaternion.LookRotation(f, up);
                Vector3 head = DrawnHead(who);
                float top = PrTop(who);
                switch (i)
                {
                    case 0: turn = stand * E(0f, 18f, 0f); return head + stand * V(0f, top - 0.03f, 0f);
                    case 1: turn = stand * E(0f, -64f, 10f); return head + stand * V(-0.16f, top - 0.11f, 0.02f);
                    case 2: turn = stand * E(0f, 78f, -10f); return head + stand * V(0.16f, top - 0.12f, 0.01f);
                    case 3: turn = stand * E(0f, 160f, 0f); return head + stand * V(0.02f, top - 0.12f, -0.14f);
                    // Flat on his face, tail up, the wings round his eyes.
                    case 4: turn = stand * E(-78f, 180f, 0f); return head + stand * V(0f, -0.02f, 0.21f);
                    case 5: turn = stand * E(0f, 40f, 0f); return head + stand * V(-0.23f, -0.24f, 0.02f);
                    case 6: turn = stand * E(0f, -40f, 0f); return head + stand * V(0.23f, -0.24f, 0.02f);
                    default:
                    {
                        float a = Clock * (i == 7 ? 3.2f : -2.7f) + i * 2f;
                        Vector3 r = V(Mathf.Cos(a) * 0.72f, top + 0.12f + 0.16f * Mathf.Sin(Clock * 2.3f + i), Mathf.Sin(a) * 0.72f);
                        turn = Quaternion.LookRotation(V(-Mathf.Sin(a), 0.1f, Mathf.Cos(a)) * (i == 7 ? 1f : -1f), Vector3.up);
                        return head + r;
                    }
                }
            }

            l.step = dt =>
            {
                var who = t.target;
                if (who == null) return;
                last = DrawnHead(who);
                float k = t.phase == 0 ? Mathf.Clamp01(t.age / Mathf.Max(0.1f, t.life)) : 1f;
                if (t.phase == 1 && arrived < 0f)
                {
                    arrived = Clock;
                    PrFeather(last + Vector3.up * 0.3f, 16);
                }
                float since = arrived < 0f ? 0f : Clock - arrived;
                for (int i = 0; i < birds.Count; i++)
                {
                    var d = birds[i];
                    Vector3 to = Perch(who, i, out var turn);
                    if (k < 1f)
                    {
                        // Down in a spiral, each a moment after the other.
                        float u = Mathf.Clamp01((k - i * 0.03f) / 0.76f), e1 = u * u * (3f - 2f * u);
                        Vector3 off = Quaternion.Euler(0f, 260f * (1f - e1), 0f) * d.from * (1f - e1);
                        Vector3 p = to + off;
                        Vector3 way = p - d.root.position;
                        d.root.position = p;
                        if (way.sqrMagnitude > 1e-6f) d.root.rotation = Quaternion.Slerp(d.root.rotation, Quaternion.LookRotation(way.normalized, Vector3.up), 1f - Mathf.Exp(-14f * dt));
                        PrDoveWings(d, 1f, dt * 34f);
                        continue;
                    }
                    bool airy = i >= 7;
                    // Hopping, turning its head, now and then beating to keep its hold; pecking away.
                    float restless = airy ? 1f : Mathf.Clamp01(Mathf.Sin(Clock * 1.7f + d.phase) * 3f - 1.6f);
                    if (i == 4) restless = 0.55f + 0.45f * Mathf.Sin(Clock * 3f);
                    float hop = airy ? 0f : Mathf.Abs(Mathf.Sin(Clock * 5.2f + d.phase)) * 0.018f;
                    d.root.SetPositionAndRotation(to + HeadUp(who) * hop, turn * E(0f, airy ? 0f : 9f * Mathf.Sin(Clock * 2.1f + d.phase), 0f));
                    PrDoveWings(d, restless, dt * (airy ? 34f : 30f));
                    if (i == 4)
                    {
                        // Its wings lie round the eyes.
                        float hold = 26f + 9f * Mathf.Sin(Clock * 13f);
                        d.wingR.localRotation = E(0f, 0f, hold - 8f);
                        d.wingL.localRotation = E(0f, 0f, 8f - hold);
                    }
                    d.peck -= dt;
                    if (d.peck <= 0f && !airy)
                    {
                        d.peck = Random.Range(0.35f, 1.1f);
                        d.v.x = Clock;
                    }
                    float p1 = Mathf.Clamp01((Clock - d.v.x) / 0.18f), nod = Mathf.Sin(p1 * Mathf.PI);
                    d.head.localRotation = E(70f * nod, 24f * Mathf.Sin(Clock * 2.7f + d.phase * 2f) * (1f - nod), 0f);
                }
                if (t.phase == 1)
                {
                    feathers -= dt;
                    if (feathers <= 0f)
                    {
                        feathers = Random.Range(0.12f, 0.3f);
                        PrFeather(last + Vector3.up * 0.25f, 1, 0.8f);
                    }
                    coo -= dt;
                    if (coo <= 0f)
                    {
                        coo = Random.Range(0.45f, 0.95f);
                        PrSound(Random.value < 0.6f ? PrSnd.Coo : PrSnd.Flap, last, 0.5f, Random.Range(0.92f, 1.14f), 30f);
                    }
                }
                PrVeil(veil, l.root, who == Viewer && t.phase == 1, since, dt);
            };
            // Off they go, all at once, the way each one looks.
            l.leave = gone =>
            {
                if (gone < 0.05f && l.age > 0.1f)
                {
                    if (birds[0].at == Vector3.zero)
                    {
                        PrFeather(last + Vector3.up * 0.2f, 26, 2.6f);
                        PrSound(PrSnd.Flap, last, 0.9f, 1f, 35f);
                        PrSound(PrSnd.Flap, last, 0.7f, 1.2f, 35f, 0.1f);
                        for (int i = 0; i < birds.Count; i++)
                        {
                            float a = i * Mathf.PI * 2f / birds.Count;
                            birds[i].at = Vector3.one;
                            birds[i].v = V(Mathf.Cos(a), 0f, Mathf.Sin(a)) * Random.Range(1.6f, 3f) + Vector3.up * Random.Range(2.2f, 3.4f);
                        }
                    }
                }
                float dt = Dt;
                foreach (var d in birds)
                {
                    d.v += (V(d.v.x, 0f, d.v.z).normalized * 3f + Vector3.up * 2.4f) * dt;
                    d.root.position += d.v * dt;
                    d.root.rotation = Quaternion.Slerp(d.root.rotation, Quaternion.LookRotation(d.v.sqrMagnitude > 0.01f ? d.v.normalized : Vector3.forward, Vector3.up), 1f - Mathf.Exp(-9f * dt));
                    PrDoveWings(d, 1f, dt * 40f);
                    d.root.localScale = V(1.1f * Mathf.Clamp01((2.1f - gone) * 2f));
                }
                foreach (var d in veil) if (d.root != null) d.root.gameObject.SetActive(false);
                return gone < 2.1f;
            };
        }

        /// <summary>On his own screen: wings beating right before the lens, now here now there; never the whole view.</summary>
        void PrVeil(List<PrDove> veil, Transform parent, bool on, float since, float dt)
        {
            var cam = ViewCamera;
            if (!on || cam == null)
            {
                foreach (var d in veil) d.root.gameObject.SetActive(false);
                return;
            }
            while (veil.Count < 3) veil.Add(PrMakeDove(parent, 1.5f));
            var c = cam.transform;
            float tall = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad), wide = tall * cam.aspect;
            for (int i = 0; i < veil.Count; i++)
            {
                var d = veil[i];
                d.root.gameObject.SetActive(true);
                float a = Clock * (0.9f + 0.23f * i) + i * 2.1f, z = 0.92f + 0.12f * i;
                float x = Mathf.Sin(a) * 0.52f + (i - 1) * 0.28f, y = 0.34f * Mathf.Sin(a * 1.63f + i) + 0.12f;
                float come = Kit.EaseOut(Mathf.Clamp01((since - 0.1f * i) / 0.5f));
                d.root.position = c.position + c.forward * z + c.right * (x * wide * z) + c.up * ((y + (1f - come) * 2f) * tall * z);
                d.root.rotation = c.rotation * E(18f * Mathf.Sin(a * 2.3f), 180f + 34f * Mathf.Sin(a * 1.3f), 14f * Mathf.Sin(a * 1.9f));
                PrDoveWings(d, 1f, dt * 30f);
            }
        }

        // ---------------------------------------------------------------- the punishment of greed

        Transform PrBagModel(Transform parent)
        {
            var bag = PrGroup(parent, "bag");
            var skin = PrM("#9A6433", 0.28f);
            PrPart(bag, PrLathe("moneybag", 26, 0f, 0f, 0.2f, 0.005f, 0.3f, 0.05f, 0.355f, 0.14f, 0.36f, 0.24f, 0.32f, 0.35f, 0.22f, 0.45f, 0.13f, 0.505f, 0.115f, 0.53f, 0.15f, 0.57f, 0.2f, 0.62f, 0.21f, 0.635f, 0.17f, 0.62f, 0.08f, 0.55f), skin, Vector3.zero, Vector3.one);
            PrPart(bag, PrRing(0.16f), PrM("#E8C15A", 0.4f), V(0f, 0.522f, 0f), V(0.13f, 0.13f, 0.13f));
            var gold = PrM("#FFC93C", 0.82f, 0.85f, 0.25f);
            for (int i = 0; i < 6; i++)
                PrPart(bag, PrDrum, gold, V(0.09f * Mathf.Cos(i * 1.05f), 0.6f + 0.012f * (i % 3), 0.09f * Mathf.Sin(i * 1.05f)), V(0.075f, 0.018f, 0.075f), E(50f + 12f * i, i * 60f, 0f));
            // A coin's stamp on both sides: a crown.
            foreach (int s in new[] { 0, 1 })
            {
                var face = PrGroup(bag, "stamp", Vector3.zero, E(0f, s * 180f, 0f));
                PrPart(face, PrDrum, gold, V(0f, 0.23f, 0.325f), V(0.135f, 0.035f, 0.135f), E(86f, 0f, 0f));
                var crown = PrPlate("bagcrown", 0.02f, -0.075f, -0.045f, 0.075f, -0.045f, 0.085f, 0.05f, 0.04f, 0.012f, 0f, 0.066f, -0.04f, 0.012f, -0.085f, 0.05f);
                PrPart(face, crown, PrM("#A86A12", 0.5f), V(0f, 0.228f, 0.363f), Vector3.one, E(-4f, 0f, 0f), false);
            }
            return bag;
        }

        void PrCoins(Vector3 at, int n, float speed)
        {
            var gold = PrM("#FFC93C", 0.85f, 0.85f, 0.3f);
            for (int i = 0; i < n; i++)
                PrBitAt(PrDrum, gold, at + Random.insideUnitSphere * 0.1f, Random.onUnitSphere * speed + Vector3.up * speed * 1.1f, V(0.058f, 0.014f, 0.058f), Random.Range(1f, 1.7f), 9.8f, 0f, 900f, true);
        }

        void PrGreed(PrLook l)
        {
            var t = l.t;
            var bag = PrGroup(l.root, "warning");
            var bagIn = PrBagModel(bag);
            var glow = PrPart(bag, PrFlat, PrLight("#FFC23A", 0.7f, texSoft), Vector3.zero, V(1.3f), null, false);
            var rope = PrGroup(l.root, "rope");
            var ropeMesh = new Mesh { name = "Greed rope", hideFlags = HideFlags.HideAndDontSave };
            ropeMesh.MarkDynamic();
            var hangMesh = new Mesh { name = "Greed line", hideFlags = HideFlags.HideAndDontSave };
            hangMesh.MarkDynamic();
            var gold = PrM("#FFCB45", 0.62f, 0.2f, 0.75f);
            PrPart(rope, ropeMesh, gold, Vector3.zero, Vector3.one);
            PrPart(rope, hangMesh, gold, Vector3.zero, Vector3.one);
            // The magic circle it hangs from, and the light it comes down.
            var ring = PrGroup(l.root, "circle");
            PrPart(ring, PrFlat, PrLight("#FFC23A", 1.3f, texRing), Vector3.zero, V(2.6f), null, false);
            PrPart(ring, PrFlat, PrLight("#FFE9A8", 1f, texRing), V(0f, 0.02f, 0f), V(1.75f), null, false);
            PrPart(ring, PrFlat, PrLight("#FFC23A", 0.7f, texSoft), V(0f, 0.01f, 0f), V(2.8f), null, false);
            // (Squares of a chessboard round it: no star, no sign that means something to somebody.)
            for (int i = 0; i < 10; i++)
                PrPart(ring, PrMesh("square line", () => PrPolyLine(4, 0.16f, 0.03f)), PrLight("#FFE08A", 1.4f), E(0f, i * 36f, 0f) * V(0f, 0.015f, 0.69f), Vector3.one, E(0f, i * 36f, 0f), false);
            var beam = PrGroup(l.root, "beam");
            for (int i = 0; i < 3; i++) PrPart(beam, PrStand, PrLight("#FFC23A", 0.42f, texBeam), Vector3.zero, V(1.5f, 7f, 1f), E(0f, i * 60f, 0f), false);
            ring.gameObject.SetActive(false);
            beam.gameObject.SetActive(false);
            rope.gameObject.SetActive(false);

            var path = new List<Vector3>();
            var v = new List<Vector3>();
            var nn = new List<Vector3>();
            var tri = new List<int>();
            int told = 99;
            float swell = 0f;
            Vector3 mid = t.at;
            Text3D num = null;
            string numIs = null;

            void Rope(RagdollPawn who, float k, float tight, bool cut = false)
            {
                // Round and round from the shins to the chest, then up to the circle.
                Vector3 hips = PrAt(who, BodyId.Hips), head = DrawnHead(who), up = (head - hips).normalized;
                Vector3 foot = hips - up * (who.standHeight - 0.02f);
                Vector3 a = Vector3.Cross(up, PrTurn(who, BodyId.Hips) * Vector3.forward).normalized, b = Vector3.Cross(a, up);
                float tall = Vector3.Distance(foot, head) - 0.02f;
                const float Turns = 7.5f;
                int seg = Mathf.Max(2, Mathf.RoundToInt(200 * k));
                path.Clear();
                for (int i = 0; i <= seg; i++)
                {
                    float u = i / 200f, ang = u * Turns * Mathf.PI * 2f;
                    float y = 0.1f + (tall - 0.16f) * u;
                    // Narrow at the shins, wide at the arms, in again at the neck.
                    float r = Mathf.Lerp(0.235f, 0.315f, Mathf.Sin(Mathf.Clamp01(u * 1.12f) * Mathf.PI * 0.86f)) + 0.012f * Mathf.Sin(ang * 3f);
                    r += (1f - tight) * 0.3f;
                    path.Add(foot + up * y + (a * Mathf.Cos(ang) + b * Mathf.Sin(ang)) * r);
                }
                PrCord(ropeMesh, path, 0.027f, 7, v, nn, tri);
                // (Cut loose from the sky, its end wags over his head.)
                Vector3 end = path[path.Count - 1], top = cut ? end + up * 0.5f + a * (0.16f * Mathf.Sin(Clock * 9f)) + b * 0.12f : ring.position;
                path.Clear();
                for (int i = 0; i <= 20; i++)
                {
                    float u = i / 20f;
                    Vector3 p = Vector3.Lerp(end, top, u);
                    float w = Mathf.Sin(u * Mathf.PI) * (cut ? 0.09f : k < 1f ? 0.35f : 0.05f);
                    path.Add(p + (a * Mathf.Sin(Clock * 7f + u * 6f) + b * Mathf.Cos(Clock * 6f + u * 5f)) * w);
                }
                PrCord(hangMesh, path, 0.024f, 7, v, nn, tri);
            }

            l.step = dt =>
            {
                var who = t.target;
                if (who == null) return;
                mid = PrAt(who, BodyId.Chest);
                bag.gameObject.SetActive(t.phase == 0);
                if (t.phase == 0)
                {
                    float left = t.Left, k = Mathf.Clamp01(t.age / Mathf.Max(0.1f, t.life));
                    int s = Mathf.CeilToInt(left);
                    if (s != told && s >= 1)
                    {
                        told = s;
                        swell = 1f;
                        PrSound(PrSnd.Tick, mid, 0.9f, s <= 2 ? 1.35f : 1f, 50f);
                        PrSound(PrSnd.Coin, mid, 0.5f, 1f, 35f);
                        PrCoins(bag.position + Vector3.up * 0.4f, 4 + 2 * (5 - s), 1.6f);
                    }
                    swell = Mathf.MoveTowards(swell, 0f, dt * 3f);
                    float size = Mathf.Lerp(0.75f, 1.7f, k * k) * (1f + 0.22f * swell * swell) * Kit.EaseOutBack(Mathf.Clamp01(l.age / 0.35f));
                    float shake = Mathf.Clamp01(1.4f - left);
                    Vector3 head = DrawnHead(who) + Vector3.up * (PrTop(who) + 0.22f);
                    bag.position = head + Random.insideUnitSphere * 0.05f * shake;
                    bag.localScale = V(Mathf.Max(0.01f, size));
                    bagIn.localRotation = E(8f * Mathf.Sin(Clock * (5f + 9f * k)), Clock * 60f, 7f * Mathf.Sin(Clock * (6f + 11f * k) + 1f));
                    PrFace(glow, bag.position + Vector3.up * 0.3f * size, 1.7f * size * (1f + 0.3f * swell));
                    string word = s >= 1 ? s.ToString() : "!";
                    if (!NoWords && font != null && word != numIs)
                    {
                        num?.Destroy();
                        num = new Text3D(l.root, font, word, Hex(s <= 2 ? "#FF5A3C" : "#FFD23F"), 0.34f);
                        numIs = word;
                    }
                    num?.Place(bag.position + Vector3.up * (0.78f * size + 0.16f), ViewCamera, (1f + 0.5f * swell), 1f);
                    return;
                }
                if (num != null) { num.Destroy(); num = null; }
                bool up = t.phase == 1 || t.phase == 2;
                ring.gameObject.SetActive(up);
                beam.gameObject.SetActive(up);
                rope.gameObject.SetActive(true);
                if (!up)
                {
                    // Slammed down, bouncing, hopping: wound up like a ham all the while.
                    Rope(who, 1f, 1f, true);
                    return;
                }
                float rise = t.phase == 1 ? Mathf.Clamp01(t.age / Mathf.Max(0.1f, t.life)) : 1f;
                Vector3 top = mid + Vector3.up * Mathf.Lerp(3.4f, 1.75f, rise);
                ring.SetPositionAndRotation(top, E(0f, Clock * 50f, 0f));
                ring.localScale = V(Kit.EaseOutBack(Mathf.Clamp01((t.phase == 1 ? t.age : 9f) / 0.35f)));
                beam.position = mid + Vector3.down * 2.4f;
                beam.localRotation = E(0f, -Clock * 35f, 0f);
                beam.localScale = V(0.9f + 0.08f * Mathf.Sin(Clock * 6f), 1f, 0.9f + 0.08f * Mathf.Sin(Clock * 6f));
                float wound = t.phase == 1 ? 0.05f + 0.3f * rise : Mathf.Clamp01(0.35f + 0.65f * t.age / 1.05f);
                float squeeze = t.phase == 2 ? 0.92f + 0.08f * Mathf.Sin(Clock * 5f) : 0.55f + 0.35f * rise;
                Rope(who, wound, t.phase == 2 && t.age > 1.05f ? squeeze : Mathf.Min(squeeze, 0.9f));
                if (Random.value < dt * 26f)
                    PrBitAt(PrStar, PrM("#FFE08A", 0.6f, 0.2f, 1.8f), mid + Random.onUnitSphere * 0.6f, Vector3.up * Random.Range(0.4f, 1.2f), V(Random.Range(0.025f, 0.05f)), 0.8f, 0f, 0f, 300f);
                // He is worth a coin now and then while he hangs there.
                if (t.phase == 2 && Random.value < dt * 2.2f)
                {
                    PrCoins(mid + Vector3.down * 0.2f, 1, 0.6f);
                    PrSound(PrSnd.Coin, mid, 0.25f, 1.2f, 20f);
                }
            };
            l.leave = gone =>
            {
                // The rope gives: "팅!", and it flies in pieces.
                if (!rope.gameObject.activeSelf) return false;
                rope.gameObject.SetActive(false);
                PrSound(PrSnd.Snap, mid, 0.8f, 1.5f, 35f);
                PrSound(PrSnd.Ting, mid, 0.5f, 1f, 30f, 0.04f);
                for (int i = 0; i < 26; i++)
                    PrBitAt(PrBox(0.05f, 0.13f, 0.05f, 0.02f), gold, mid + Random.insideUnitSphere * 0.4f, Random.onUnitSphere * 3f + Vector3.up * 1.5f, Vector3.one, 1f, 7f, 0f, 700f);
                PrCoins(mid, 8, 2f);
                PrWord("팅!", mid + Vector3.up * 0.9f, Vector3.up * 0.5f, Hex("#FFD23F"), 0.36f, 0.7f);
                return false;
            };
            l.end = () =>
            {
                num?.Destroy();
                Object.Destroy(ropeMesh);
                Object.Destroy(hangMesh);
            };
        }

        /// <summary>The outline of a regular polygon lying flat, <paramref name="wide"/> thick.</summary>
        static Mesh PrPolyLine(int corners, float r, float wide)
        {
            var v = new List<Vector3>();
            var tri = new List<int>();
            for (int i = 0; i <= corners; i++)
            {
                float a = i * Mathf.PI * 2f / corners;
                Vector3 d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                v.Add(d * r);
                v.Add(d * (r - wide * 2f));
                if (i == corners) break;
                int k = i * 2;
                tri.AddRange(new[] { k, k + 1, k + 2, k + 2, k + 1, k + 3 });
            }
            var m = new Mesh();
            m.SetVertices(v);
            m.SetTriangles(tri, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        /// <summary>A flat piece of light turned to the camera.</summary>
        void PrFace(Transform flat, Vector3 at, float size)
        {
            var cam = ViewCamera;
            if (cam == null || flat == null) return;
            flat.position = at + cam.transform.forward * 0.25f;
            flat.rotation = cam.transform.rotation * Quaternion.Euler(-90f, 0f, 0f);
            Vector3 p = flat.parent != null ? flat.parent.lossyScale : Vector3.one;
            flat.localScale = V(size / Mathf.Max(0.001f, p.x));
        }

        // ---------------------------------------------------------------- the great bell

        /// <summary>A bell 1 high with its crown, its middle at 0, the mouth down; the lip's radius 0.5.</summary>
        Transform PrBellModel(Transform parent, string tone = "#C98A2E", bool rich = true)
        {
            var bell = PrGroup(parent, "bell");
            var bronze = PrM(tone, 0.72f, 0.9f);
            var bright = PrM("#F2C45A", 0.82f, 0.95f);
            var dark = PrM("#5A3A14", 0.5f, 0.8f);
            PrPart(bell, PrLathe("bigbell", 40,
                0.4f, -0.5f, 0.47f, -0.5f, 0.5f, -0.48f, 0.5f, -0.45f, 0.462f, -0.39f, 0.425f, -0.3f, 0.385f, -0.15f, 0.355f, 0f, 0.335f, 0.13f, 0.31f, 0.23f, 0.26f, 0.31f, 0.18f, 0.355f, 0.1f, 0.37f, 0f, 0.372f), bronze, Vector3.zero, Vector3.one);
            // Inside, seen up the mouth.
            PrPart(bell, PrLathe("bigbellin", 40, 0f, 0.3f, 0.2f, 0.28f, 0.28f, 0.18f, 0.31f, 0f, 0.35f, -0.2f, 0.4f, -0.5f), dark, Vector3.zero, Vector3.one);
            foreach (var y in new[] { (-0.4f, 0.468f, 0.02f), (-0.33f, 0.438f, 0.012f), (0.16f, 0.332f, 0.016f), (0.235f, 0.312f, 0.012f) })
                PrPart(bell, PrRing(0.035f), bright, V(0f, y.Item1, 0f), V(y.Item2, y.Item2, y.Item2));
            // The crown it hangs by.
            for (int i = 0; i < 4; i++)
                PrPart(bell, PrRing(0.3f), bronze, E(0f, i * 45f, 0f) * V(0.055f, 0.42f, 0f), V(0.055f), E(0f, i * 45f, 0f) * E(90f, 0f, 0f));
            if (rich)
                for (int i = 0; i < 8; i++)
                {
                    // Reliefs round the waist, so that its turning shows: pawns and stars by turns.
                    var side = PrGroup(bell, "relief", Vector3.zero, E(0f, i * 45f, 0f));
                    if (i % 2 == 0)
                    {
                        PrPart(side, PrStar, bright, V(0f, -0.07f, 0.372f), V(0.085f), E(-8f, 0f, 0f));
                    }
                    else
                    {
                        PrPart(side, PrBall, bright, V(0f, 0.02f, 0.352f), V(0.042f, 0.042f, 0.03f));
                        PrPart(side, PrCone, bright, V(0f, -0.15f, 0.36f), V(0.062f, 0.16f, 0.04f), E(-7f, 0f, 0f));
                    }
                }
            // The clapper.
            var clap = PrGroup(bell, "clapper", V(0f, 0.26f, 0f));
            PrPart(clap, PrDrum, dark, V(0f, -0.7f, 0f), V(0.028f, 0.7f, 0.028f));
            PrPart(clap, PrBall, bright, V(0f, -0.72f, 0f), V(0.085f));
            return bell;
        }

        void PrGreatBell(PrLook l)
        {
            var t = l.t;
            float r = t.size > 0.2f ? t.size : 1.7f;
            var turn = PrGroup(l.root, "turn");
            var bell = PrBellModel(turn);
            bell.localScale = V(r * 2f);
            var clap = bell.Find("clapper");
            // Where it will come down.
            var mark = PrGroup(l.root, "mark");
            PrPart(mark, PrFlat, PrLight("#FFC23A", 1.1f, texRing), Vector3.zero, V(r * 3.1f), null, false);
            PrPart(mark, PrFlat, PrClear("#20140A", 0.42f, 0f), V(0f, 0.01f, 0f), V(0.01f), null, false);
            float spin = 0f, half = 0f, dust = 0f, tall = 0f, wob = 0f;
            Vector3 last = t.drawn, floor = Kit.FloorUnder(t.at, 0.5f);
            bool wasDown = false;
            l.step = dt =>
            {
                Vector3 at = t.drawn, move = at - last;
                last = at;
                Vector3 f = t.dir.sqrMagnitude > 0.1f ? t.dir : Vector3.forward, side = Vector3.Cross(Vector3.up, f);
                if (t.phase == 0)
                {
                    // Down it comes, mouth first, a circle growing on the floor under it.
                    tall += dt;
                    floor = Kit.FloorUnder(at, 0.2f);
                    mark.gameObject.SetActive(true);
                    mark.position = floor + Vector3.up * 0.05f;
                    mark.localScale = V(1f + 0.06f * Mathf.Sin(Clock * 14f));
                    turn.SetPositionAndRotation(at, Quaternion.LookRotation(f, Vector3.up) * E(8f * Mathf.Sin(Clock * 9f), 0f, 6f * Mathf.Sin(Clock * 7f)));
                    clap.localRotation = E(20f * Mathf.Sin(Clock * 12f), 0f, 0f);
                    return;
                }
                mark.gameObject.SetActive(false);
                if (!wasDown) { wasDown = true; spin = 0f; }
                float d = new Vector2(move.x, move.z).magnitude;
                if (d > r) d = 0f;
                spin += d / r * Mathf.Rad2Deg;
                half += d / r / Mathf.PI;
                wob += dt * 6f;
                // On its side: the axis lies across the way, tipped so that the lip and the shoulder both touch.
                float lie = Kit.EaseOut(Mathf.Clamp01(t.age / 0.45f));
                var across = Quaternion.LookRotation(Vector3.up, side);          // (its mouth to the left)
                var stood = Quaternion.LookRotation(f, Vector3.up);
                var tip = Quaternion.AngleAxis(9f + 2.5f * Mathf.Sin(wob), f);
                turn.rotation = Quaternion.Slerp(stood, tip * Quaternion.AngleAxis(spin, side) * across, lie);
                turn.position = at + Vector3.up * (0.05f * Mathf.Abs(Mathf.Sin(spin * Mathf.Deg2Rad)));
                clap.localRotation = E(24f * Mathf.Sin(spin * Mathf.Deg2Rad + 0.6f), 0f, 24f * Mathf.Cos(spin * Mathf.Deg2Rad));
                Vector3 foot = at + Vector3.down * r;
                if (half >= 1f)
                {
                    half -= 1f;
                    PrDang(at, foot, r, 0.3f, false);   // (the clapper as it rolls; the tolls are the host's: PrHitFx)
                }
                dust -= dt;
                if (dust <= 0f && d > 0.001f)
                {
                    dust = 0.07f;
                    RealPuff(foot + side * Random.Range(-r, r) * 0.7f - f * 0.5f, CmDust, 2, 0.35f, 0.42f, 0.6f, 0.5f);
                    if (Random.value < 0.4f) RealChips(foot - f * 0.3f, (Vector3.up - f).normalized, Hex("#B7A68C"), 2, 3.4f, 0.8f);
                }
                Shake(0.028f * PrNear(at, 22f), 0.12f);
            };
            l.leave = gone =>
            {
                if (gone < 0.05f)
                {
                    if (mark != null) mark.gameObject.SetActive(false);
                    PrDang(last, last + Vector3.down * r, r, 0.6f);
                    for (int i = 0; i < 26; i++)
                        PrBitAt(PrStar, PrM("#FFD23F", 0.6f, 0.3f, 1.4f), last + Random.onUnitSphere * r, Random.onUnitSphere * 2f + Vector3.up * 2f, V(0.13f), 1.1f, 3f);
                    CmPoof(last, CmDust, 12, r * 0.7f, 0.8f, 0.6f, 0.4f);
                }
                turn.localScale = V(Mathf.Max(0.01f, 1f - Kit.EaseIn(gone / 0.28f)));
                return gone < 0.28f;
            };
        }

        /// <summary>One stroke: heard far off, rings of gold in the air and on the floor, the word.</summary>
        void PrDang(Vector3 at, Vector3 foot, float r, float level, bool word = true)
        {
            PrSound(PrSnd.Bell, at, level, Random.Range(0.97f, 1.03f), 75f);
            PrRingOut(foot + Vector3.up * 0.08f, r * 0.6f, r * 2.6f, "#FFC23A", 0.55f);
            PrAirRing(at, r * 0.8f, r * 2.1f, "#FFE08A", 0.5f);
            if (word) PrWord("댕!", at + Vector3.up * (r + 0.6f), Vector3.up * 0.8f, Hex("#FFD23F"), 0.85f, 0.75f, 0.35f, Random.Range(-16f, 16f));
        }

        /// <summary>A ring that opens in the air, turned to the camera.</summary>
        void PrAirRing(Vector3 at, float from, float to, string hex, float life)
        {
            var ring = PrPart(prRoot, PrFlat, PrLight(hex, 1.1f, texRing), at, V(from), null, false);
            var f = kit.Run(life, (fx, d) =>
            {
                if (ring == null) return false;
                float t = Mathf.Clamp01(fx.age / life);
                PrFace(ring, at, Mathf.Lerp(from, to, 1f - (1f - t) * (1f - t)) * 2f);
                ring.GetComponent<MeshRenderer>().sharedMaterial = PrLight(hex, Mathf.Round(11f * (1f - t)) / 10f, texRing);
                return true;
            });
            f.end = () => { if (ring != null) Destroy(ring.gameObject); };
        }

        // ---------------------------------------------------------------- the choir

        sealed class PrSinger
        {
            public Transform root, body, mouth, book, halo;
            public float phase;
        }

        static readonly string[] prNoteTone = { "#FFD23F", "#FF7AA8", "#6BD0FF", "#8CE27A", "#C79BFF" };

        /// <summary>A little singer 0.62 high: a round ivory head, a red gown, a white surplice with a ruff, a book of songs.</summary>
        PrSinger PrMakeSinger(Transform parent, float phase)
        {
            var s = new PrSinger { root = PrGroup(parent, "singer"), phase = phase };
            s.body = PrGroup(s.root, "body");
            var red = PrM("#C22F36", 0.25f);
            var white = PrM("#FBF8F0", 0.2f);
            var skin = PrM("#F3E3C4", 0.5f);
            var gold = PrM("#F2C45A", 0.7f, 0.7f);
            PrPart(s.body, PrLathe("gown", 24, 0f, 0f, 0.15f, 0f, 0.158f, 0.012f, 0.15f, 0.03f, 0.128f, 0.14f, 0.1f, 0.26f, 0.075f, 0.34f, 0f, 0.35f), red, Vector3.zero, Vector3.one);
            PrPart(s.body, PrLathe("surplice", 24, 0.14f, 0.13f, 0.15f, 0.122f, 0.145f, 0.14f, 0.118f, 0.23f, 0.092f, 0.31f, 0.07f, 0.36f, 0f, 0.365f), white, Vector3.zero, Vector3.one);
            PrPart(s.body, PrRing(0.34f), white, V(0f, 0.362f, 0f), V(0.066f, 0.045f, 0.066f));
            PrPart(s.body, PrRing(0.02f), gold, V(0f, 0.133f, 0f), V(0.146f, 0.146f, 0.146f), null, false);
            var head = PrGroup(s.body, "head", V(0f, 0.475f, 0f));
            PrPart(head, PrBall, skin, Vector3.zero, V(0.122f, 0.117f, 0.12f));
            // A round cap, eyes shut in song (or open), red cheeks, the mouth.
            PrPart(head, PrLathe("cap", 20, 0.112f, 0f, 0.118f, 0.004f, 0.108f, 0.05f, 0.07f, 0.086f, 0f, 0.098f), red, V(0f, 0.052f, -0.012f), Vector3.one, E(-10f, 0f, 0f));
            PrPart(head, PrBall, gold, V(0f, 0.152f, -0.03f), V(0.016f), null, false);
            var ink = PrM("#231A16", 0.6f);
            foreach (float x in new[] { -1f, 1f })
            {
                PrPart(head, PrBall, ink, V(0.043f * x, 0.02f, 0.108f), V(0.0125f, 0.017f, 0.008f), null, false);
                PrPart(head, PrBall, PrM("#F29C97", 0.3f), V(0.07f * x, -0.018f, 0.094f), V(0.02f, 0.013f, 0.008f), null, false);
                // Hands on the book.
                PrPart(s.body, PrBall, skin, V(0.078f * x, 0.262f, 0.152f), V(0.025f), null, false);
                PrPart(s.body, PrLathe("sleeve", 12, 0.022f, 0f, 0.04f, 0.0f, 0.03f, 0.1f, 0.02f, 0.13f), white, V(0.076f * x, 0.258f, 0.145f), Vector3.one, E(-62f, 28f * x, 0f), false);
            }
            s.mouth = PrGroup(head, "mouth", V(0f, -0.034f, 0.108f));
            PrPart(s.mouth, PrBall, PrM("#7E1E22", 0.6f), Vector3.zero, V(0.024f, 0.028f, 0.012f), null, false);
            PrPart(s.mouth, PrBall, PrM("#E8717A", 0.5f), V(0f, -0.013f, 0.005f), V(0.014f, 0.01f, 0.008f), null, false);
            s.book = PrGroup(s.body, "book", V(0f, 0.275f, 0.165f), E(-52f, 0f, 0f));
            foreach (int k in new[] { -1, 1 })
            {
                PrPart(s.book, PrBox(0.09f, 0.115f, 0.012f, 0.004f), PrM("#2F5D8C", 0.35f), V(0.046f * k, 0f, 0f), Vector3.one, E(0f, 14f * k, 0f));
                PrPart(s.book, PrBox(0.08f, 0.105f, 0.01f, 0.003f), white, V(0.045f * k, 0f, -0.009f), Vector3.one, E(0f, 14f * k, 0f), false);
            }
            return s;
        }

        void PrNote(Vector3 at, Vector3 v, float size, int tone)
        {
            var mesh = PrJoin("note" + (tone % 2), () => tone % 2 == 0
                // A head, a stem, a flag; or two heads under one beam.
                ? new[]
                {
                    (PrBall, PrMat(new Vector3(-0.14f, -0.42f, 0f), new Vector3(0.24f, 0.17f, 0.12f), Quaternion.Euler(0f, 0f, 22f))),
                    (PrDrum, PrMat(new Vector3(0.07f, -0.4f, 0f), new Vector3(0.045f, 0.95f, 0.045f))),
                    (PrBall, PrMat(new Vector3(0.2f, 0.36f, 0f), new Vector3(0.2f, 0.07f, 0.05f), Quaternion.Euler(0f, 0f, -42f))),
                }
                : new[]
                {
                    (PrBall, PrMat(new Vector3(-0.4f, -0.42f, 0f), new Vector3(0.2f, 0.145f, 0.11f), Quaternion.Euler(0f, 0f, 22f))),
                    (PrBall, PrMat(new Vector3(0.24f, -0.32f, 0f), new Vector3(0.2f, 0.145f, 0.11f), Quaternion.Euler(0f, 0f, 22f))),
                    (PrDrum, PrMat(new Vector3(-0.23f, -0.4f, 0f), new Vector3(0.04f, 0.85f, 0.04f))),
                    (PrDrum, PrMat(new Vector3(0.41f, -0.3f, 0f), new Vector3(0.04f, 0.85f, 0.04f))),
                    (PrDrum, PrMat(new Vector3(-0.25f, 0.42f, 0f), new Vector3(0.075f, 0.68f, 0.05f), Quaternion.Euler(0f, 0f, -81f))),
                });
            var b = PrBitAt(mesh, PrM(prNoteTone[tone % prNoteTone.Length], 0.55f, 0f, 0.8f), at, v, V(size), 1.7f, -0.25f, 0.7f, 0f);
            var cam = ViewCamera;
            if (cam != null) b.tr.rotation = cam.transform.rotation * E(0f, 0f, Random.Range(-18f, 18f));
            b.spin = (cam != null ? cam.transform.forward : Vector3.forward) * Random.Range(-60f, 60f);
        }

        void PrChoir(PrLook l)
        {
            var t = l.t;
            float reach = t.size > 0.5f ? t.size : 6f;
            var stand = PrGroup(l.root, "stand");
            // Two steps with a red carpet and candles at the ends.
            var wood = PrM("#7A4B2A", 0.4f);
            var carpet = PrM("#A9282E", 0.15f);
            PrPart(stand, PrBox(2.1f, 0.14f, 0.5f, 0.02f), wood, V(0f, 0.07f, 0.16f), Vector3.one);
            PrPart(stand, PrBox(2.1f, 0.34f, 0.5f, 0.02f), wood, V(0f, 0.17f, -0.32f), Vector3.one);
            PrPart(stand, PrBox(1.9f, 0.02f, 0.46f, 0.008f), carpet, V(0f, 0.145f, 0.16f), Vector3.one);
            PrPart(stand, PrBox(1.9f, 0.02f, 0.46f, 0.008f), carpet, V(0f, 0.345f, -0.32f), Vector3.one);
            var singers = new List<PrSinger>();
            for (int i = 0; i < 5; i++)
            {
                var s = PrMakeSinger(stand, i * 0.9f);
                bool back = i >= 3;
                s.root.localPosition = back ? V((i - 3.5f) * 0.78f, 0.355f, -0.3f) : V((i - 1f) * 0.62f, 0.155f, 0.16f);
                s.root.localRotation = E(0f, (back ? (i - 3.5f) * 14f : (i - 1f) * 13f), 0f);
                s.root.localScale = V(1.18f);
                singers.Add(s);
            }
            var flames = new List<Transform>();
            foreach (float x in new[] { -1.22f, 1.22f })
            {
                PrPart(stand, PrLathe("tallcandle", 16, 0f, 0f, 0.13f, 0f, 0.13f, 0.03f, 0.03f, 0.06f, 0.026f, 0.7f, 0.075f, 0.74f, 0.075f, 0.76f, 0f, 0.77f), PrM("#E3AE3D", 0.78f, 0.9f), V(x, 0f, 0f), Vector3.one);
                PrPart(stand, PrDrum, PrM("#FBF3DC", 0.5f), V(x, 0.76f, 0f), V(0.035f, 0.26f, 0.035f));
                flames.Add(PrFlame(stand, V(x, 1.04f, 0f), 1f));
            }
            var circle = PrGroup(l.root, "circle");
            var ring = PrPart(circle, PrFlat, PrLight("#FFD98A", 0.8f, texRing), Vector3.zero, V(reach * 2f), null, false);
            var soft = PrPart(circle, PrFlat, PrLight("#FFD98A", 0.24f, texSoft), Vector3.zero, V(reach * 2.4f), null, false);
            var lie = PrLie(t, reach * 0.4f);   // (on a slope the circle lies on it)
            var halos = new Dictionary<RagdollPawn, Transform>();
            AudioSource song = null, song2 = null;
            float note = 0f, born = 0f, vol = 0f;
            Vector3 mid = t.at;
            l.step = dt =>
            {
                born += dt;
                mid = t.drawn;
                stand.SetPositionAndRotation(t.drawn, Quaternion.LookRotation(t.dir.sqrMagnitude > 0.1f ? t.dir : Vector3.forward, Vector3.up));
                stand.localScale = V(Mathf.Max(0.01f, Kit.EaseOutBack(Mathf.Clamp01(born / 0.4f))));
                circle.position = t.drawn + Vector3.up * 0.05f;
                circle.rotation = lie * E(0f, Clock * 6f, 0f);
                circle.localScale = V(Kit.EaseOut(Mathf.Clamp01((born - 0.2f) / 0.6f)) * (1f + 0.012f * Mathf.Sin(Clock * 4f)) + 0.001f);
                // Two beats a bar: they sway together, mouths wide on every beat.
                float beat = born * Mathf.PI * 1.5f;
                for (int i = 0; i < singers.Count; i++)
                {
                    var s = singers[i];
                    float open = 0.55f + 0.75f * Mathf.Clamp01(0.5f + 0.7f * Mathf.Sin(beat * 2f + (i % 2) * 0.7f));
                    s.body.localRotation = E(-5f * open, 0f, 9f * Mathf.Sin(beat + (i >= 3 ? Mathf.PI : 0f)));
                    s.body.localPosition = V(0f, 0.022f * Mathf.Abs(Mathf.Sin(beat)), 0f);
                    s.mouth.localScale = V(0.9f + 0.35f * open, 0.45f + 1.35f * open, 1f);
                }
                foreach (var f in flames) PrFlicker(f);
                note -= dt;
                if (note <= 0f)
                {
                    note = 0.2f / (1f + 0.25f * t.crew.Count);
                    var s = singers[Random.Range(0, singers.Count)];
                    PrNote(s.root.position + Vector3.up * 0.75f, stand.forward * Random.Range(0.5f, 1.3f) + stand.right * Random.Range(-0.7f, 0.7f) + Vector3.up * Random.Range(0.5f, 1f), Random.Range(0.13f, 0.2f), Random.Range(0, 10));
                }
                foreach (var p in t.crew)
                {
                    if (p == null) continue;
                    if (!halos.TryGetValue(p, out var h) || h == null)
                    {
                        halos[p] = h = PrGroup(l.root, "halo");
                        PrPart(h, PrRing(0.13f), PrM("#FFD23F", 0.7f, 0.3f, 1.5f), Vector3.zero, V(0.2f), null, false);
                        for (int k = 0; k < 3; k++) PrPart(h, PrStand, PrLight("#FFF0C0", 0.3f, texBeam), V(0f, -1.3f, 0f), V(1.25f, 6f, 1f), E(0f, k * 60f, 0f), false);
                    }
                    h.gameObject.SetActive(true);
                    h.position = DrawnHead(p) + Vector3.up * (PrTop(p) + 0.13f + 0.02f * Mathf.Sin(Clock * 5f));
                    h.rotation = E(8f * Mathf.Sin(Clock * 3f), Clock * 80f, 6f);
                    if (Random.value < dt * 5f) PrNote(DrawnHead(p) + p.Facing * 0.25f, p.Facing * 0.6f + Vector3.up * Random.Range(0.6f, 1f), Random.Range(0.11f, 0.16f), Random.Range(0, 10));
                }
                foreach (var kv in halos) if (kv.Value != null && (kv.Key == null || !t.crew.Contains(kv.Key))) kv.Value.gameObject.SetActive(false);
                // More who sing, fuller the song.
                if (song == null) song = PrLoop(PrSnd.Choir);
                if (song2 == null) song2 = PrLoop(PrSnd.Choir, 0.5f);
                vol = Mathf.MoveTowards(vol, 1f, dt * 1.6f);
                float near = Mathf.Pow(PrNear(mid, 34f), 0.8f);
                if (song != null) song.volume = PrVolume(near * vol * (0.36f + 0.1f * t.crew.Count));
                if (song2 != null) song2.volume = PrVolume(near * vol * 0.14f * t.crew.Count);
            };
            l.leave = gone =>
            {
                if (gone < 0.04f)
                    for (int i = 0; i < 18; i++) PrNote(mid + V(Random.Range(-1f, 1f), 0.6f, Random.Range(-0.4f, 0.4f)), Random.onUnitSphere + Vector3.up * 1.6f, 0.17f, i);
                float k = 1f - Kit.EaseIn(gone / 0.5f);
                stand.localScale = V(Mathf.Max(0.01f, k));
                circle.localScale = V(Mathf.Max(0.01f, k));
                foreach (var h in halos.Values) if (h != null) h.gameObject.SetActive(false);
                if (song != null) song.volume *= 0.88f;
                if (song2 != null) song2.volume *= 0.88f;
                return gone < 0.5f;
            };
            l.end = () =>
            {
                if (song != null) Destroy(song);
                if (song2 != null) Destroy(song2);
            };
        }

        Transform PrFlame(Transform parent, Vector3 at, float size)
        {
            PrAltarPictures();
            var f = PrGroup(parent, "flame", at);
            f.localScale = V(size);
            var fire = PrPicture("prayer flame", prFlameTex, false, 1f, 1.7f);
            // Two sheets crossed, so that it has a body from every side; a soft light round it that turns to whoever looks (PrFlicker).
            foreach (float turn in new[] { 0f, 90f }) PrPart(f, PrStand, fire, Vector3.zero, V(0.085f, 0.17f, 1f), E(0f, turn, 0f), false);
            var glow = PrGroup(f, "glow", V(0f, 0.065f, 0f));
            PrPart(glow, PrMesh("facing", () => PrQuad(new Vector3(-0.5f, -0.5f, 0f), Vector3.right, Vector3.up)), PrLight("#FFB24A", 0.42f, texSoft), Vector3.zero, V(0.42f), null, false);
            return f;
        }

        void PrFlicker(Transform f)
        {
            if (f == null) return;
            float a = Clock * 9f + f.position.x * 7f + f.position.z * 5f;
            f.localRotation = E(4f * Mathf.Sin(a), 0f, 5f * Mathf.Sin(a * 0.83f));
            var s = f.localScale;
            f.localScale = new Vector3(s.x, s.x * (1f + 0.1f * Mathf.Sin(a * 1.7f)), s.z);
            var glow = f.Find("glow");
            if (glow == null || ViewCamera == null) return;
            glow.rotation = ViewCamera.transform.rotation;
            glow.localScale = V(1f + 0.08f * Mathf.Sin(a * 1.3f));
        }

        // ---------------------------------------------------------------- the confession

        void PrConfession(PrLook l)
        {
            var t = l.t;
            var light = PrGroup(l.root, "light");
            PrPart(light, PrFlat, PrLight("#FFE3A0", 0.55f, texSoft), Vector3.up * 0.03f, V(4.2f), null, false);
            for (int k = 0; k < 3; k++) PrPart(light, PrStand, PrLight("#FFF0C8", 0.26f, texBeam), Vector3.zero, V(3f, 9f, 1f), E(0f, k * 60f, 0f), false);
            float tear = 0f, sob = 0.9f, plead = 0.15f, voice = 0f, wide = 1f, over = 0f;
            int said = 0, line = 0, word = 0, turn = 0;
            string[] sorry = { "신부님, 잘못했어요…", "다신 안 그럴게요 흑흑", "살려 주세요, 신부님!", "다리 저려요, 신부님…", "제발 결론만요, 네?" };
            string[] sorryToo = { "저도 잘못했어요…", "이제 끝난 거죠…?", "흑흑…", "언제 끝나요…" };
            // What he says, and when: the bubbles, and the words that drift out of his mouth with the voice (PrSermon's own times).
            (float at, float life, string text)[] lines =
            {
                (0.12f, 2.15f, "자고로 말이지, 블라블라~"), (RagdollPawn.SermonCough, 0.62f, "어흠!"), (3.1f, 2.2f, "옛말에 이르기를, 블라블라~"),
                (RagdollPawn.SermonHot + 0.15f, 2.3f, "그리하여! 결론은! 블라블라블라!"),
            };
            string[] dull =
            {
                "블라", "블라", "에…", "블라", "그러니까", "블라", "블라", "또한", "블라", "블라", "그리하여", "블라~",
                "블라", "블라!", "블라", "블라!", "즉!", "블라!", "블라!", "블라!", "블라!", "블라!!", "블라!!", "블라!!",
            };
            AudioSource drone = null;
            bool begun = false;
            l.step = dt =>
            {
                var priest = t.owner;
                var who = t.target;
                if (t.phase == 1)
                {
                    // Said: the last "어흠!!" (PrHitFx) cuts his own sentence off; the light goes out.
                    over = Mathf.MoveTowards(over, 1f, dt / 0.35f);
                    if (drone != null) drone.volume *= 1f - Mathf.Clamp01(dt * 30f);
                    light.localScale = V(Mathf.Max(0.01f, wide * (1f - over)), 1f, Mathf.Max(0.01f, wide * (1f - over)));
                    return;
                }
                if (priest == null || who == null) return;
                Vector3 a = PrFeet(priest), b = PrFeet(who);
                // (The more kneel, the wider the light.)
                wide = Mathf.MoveTowards(wide, t.crew.Count > 0 ? 2.1f : 1f, dt * 2.5f);
                light.position = Vector3.Lerp((a + b) * 0.5f, a, (wide - 1f) / 1.1f);
                float grown = wide * Kit.EaseOut(Mathf.Clamp01(l.age / 0.4f));
                light.localScale = V(grown, 1f, grown);
                Vector3 mouth = PrAt(priest, BodyId.Head) + priest.Facing * 0.22f + Vector3.down * 0.02f, face = DrawnHead(who);
                Vector3 way = (face - mouth).normalized;
                if (!begun && !hush)
                {
                    begun = true;
                    drone = PrLoop(PrSnd.Sermon);
                    if (drone != null) drone.loop = false;
                }
                voice = Mathf.MoveTowards(voice, 1f, dt * 6f);
                if (drone != null) drone.volume = hush ? 0f : PrVolume(0.5f * voice * Mathf.Pow(PrNear(mouth, 26f), 0.8f));
                if (line < lines.Length && t.age >= lines[line].at)
                {
                    if (t.Left > 0.4f) SayBubble(priest, lines[line].text, Mathf.Min(lines[line].life, t.Left), 0.22f, who);
                    line++;
                }
                if (word < PrSermonWords.Length && t.age >= PrSermonWords[word])
                {
                    // Grey words, drifting over to him one after the other and settling on his head like dust.
                    // (His conclusion: bigger and faster, over all who kneel.)
                    float hot = Mathf.Clamp01((word - PrSermonHot + 1) / 12f);
                    if (t.crew.Count > 0 && word % 2 == 1)
                    {
                        var other = t.crew[word / 2 % t.crew.Count];
                        if (other != null) way = (DrawnHead(other) - mouth).normalized;
                    }
                    PrWord(dull[word % dull.Length], mouth + way * 0.2f + Random.insideUnitSphere * 0.05f, way * (0.75f + 1.5f * hot) + V(0f, Random.Range(0.12f, 0.34f), 0f), hot > 0f ? Color.Lerp(Hex("#EFE6D2"), Hex("#FF8A3C"), hot) : Hex(word % 3 == 0 ? "#D8CBB0" : word % 3 == 1 ? "#B9B2A4" : "#EFE6D2"), 0.13f + 0.15f * hot, 1.7f - 0.6f * hot, 0.35f, Random.Range(-10f, 10f));
                    word++;
                }
                tear -= dt;
                if (tear <= 0f)
                {
                    tear = t.crew.Count > 1 ? 0.035f : 0.055f;
                    // The one hit cries all the time, the others in turn.
                    var cries = t.crew.Count > 0 && turn++ % 2 == 1 ? t.crew[turn / 2 % t.crew.Count] : who;
                    if (cries == null) cries = who;
                    Vector3 f = cries.Facing, r = Vector3.Cross(Vector3.up, f), eyes = DrawnHead(cries);
                    foreach (int s in new[] { -1, 1 })
                        PrBitAt(PrBall, PrM("#6FC6FF", 0.92f, 0f, 0.25f), eyes + f * 0.2f + r * 0.09f * s + Vector3.up * 0.05f, r * s * Random.Range(0.6f, 1.1f) + Vector3.up * Random.Range(1f, 1.6f) + f * 0.2f, V(0.02f, 0.028f, 0.02f), 0.7f, 8f, 0f, 200f);
                }
                sob -= dt;
                if (sob <= 0f)
                {
                    sob = 1.7f;
                    PrSound(PrSnd.Sob, face, 0.24f, Random.Range(0.95f, 1.1f), 18f);
                }
                plead -= dt;
                if (plead <= 0f && said < sorry.Length && t.Left > 0.6f)
                {
                    SayBubble(who, sorry[said++], 1.55f, 0.22f, priest);
                    if (said > 1 && t.crew.Count > 0)
                    {
                        var other = t.crew[said % t.crew.Count];
                        if (other != null) SayBubble(other, sorryToo[said % sorryToo.Length], 1.5f, 0.2f, priest);
                    }
                    plead = 1.62f;
                }
            };
            l.leave = gone =>
            {
                float still = Mathf.Max(0.01f, wide * (1f - over) * (1f - gone / 0.3f));
                light.localScale = V(still, 1f, still);
                // (Cut off in the middle of a word when somebody saves him.)
                if (drone != null) drone.volume *= 0.7f;
                if (gone < 0.3f) return true;
                if (drone != null) Destroy(drone);
                drone = null;
                return false;
            };
        }

        // ---------------------------------------------------------------- the moments of the six

        void PrCastFx(SkillFxEvent e, int id)
        {
            switch (id)
            {
                case PawnRushSkillIds.Doves: PrSound(PrSnd.Flap, e.at, 0.8f, 1f, 40f); PrSound(PrSnd.Coo, e.at, 0.6f, 1.05f, 40f, 0.25f); break;
                case PawnRushSkillIds.Greed: PrSound(PrSnd.Coin, e.at, 0.8f, 0.9f, 60f); PrSound(PrSnd.Chime, e.at, 0.5f, 0.7f, 60f); break;
                case PawnRushSkillIds.GreatBell: PrSound(PrSnd.Slip, e.at, 0.7f, 0.6f, 60f); break;
                case PawnRushSkillIds.Choir: PrSound(PrSnd.Chime, e.at, 0.6f, 1.2f, 35f); CmPoof(e.at + Vector3.up * 0.4f, CmDust, 9, 0.8f, 0.4f, 0.45f); break;
                case PawnRushSkillIds.Confession:
                {
                    // Smack on the head with the book.
                    Vector3 at = e.target != null ? DrawnHead(e.target) + Vector3.up * 0.12f : e.at;
                    PrSound(PrSnd.Slap, at, 1f, 1f, 40f);
                    PrSound(PrSnd.Bonk, at, 0.5f, 0.8f, 40f);
                    PrFlash(at, 1f);
                    if (e.target != null) CmSmack(e.target, at, e.dir, CmDust, 0.8f);
                    PrWord("탁!", at + Vector3.up * 0.4f, Vector3.up * 0.6f, Hex("#FFD23F"), 0.42f, 0.6f, 0.4f, 10f);
                    var page = PrMesh("page", () => PrQuad(new Vector3(-0.5f, 0f, -0.5f), Vector3.right, Vector3.forward));
                    for (int i = 0; i < 9; i++)
                        PrBitAt(PrBox(0.12f, 0.004f, 0.16f, 0.001f), PrM("#F4E8CB", 0.1f), at, Random.onUnitSphere * 2f + Vector3.up * 2f, Vector3.one, 1.5f, 3f, 1.4f, 500f);
                    Shake(0.05f * PrNear(at, 12f), 0.16f);
                    break;
                }
                case PawnRushSkillIds.Pole: PrSound(PrSnd.Swish, e.at, 0.7f, 0.8f, 25f); break;
                default: PrCastPlain(e, id); break;
            }
        }

        void PrHitFx(SkillFxEvent e, int id)
        {
            int extra = Mathf.RoundToInt(e.normal.x);
            var who = e.target;
            switch (id)
            {
                case PawnRushSkillIds.Doves:
                    if (extra == 0) { PrSound(PrSnd.Flap, e.at, 0.8f, 1.1f, 35f); break; }
                    PrSound(PrSnd.Peck, e.at, 0.7f, Random.Range(0.9f, 1.2f), 25f);
                    PrSound(PrSnd.Peck, e.at, 0.6f, 1.1f, 25f, 0.1f);
                    PrFeather(e.at + Vector3.up * 0.25f, 4, 1.2f);
                    PrFlash(e.at + Vector3.up * 0.2f, 0.3f);
                    break;
                case PawnRushSkillIds.Greed:
                    if (extra == 0)
                    {
                        PrSound(PrSnd.Boom, e.at, 0.7f, 1.3f, 50f);
                        PrSound(PrSnd.Coin, e.at, 0.9f, 1f, 50f);
                        PrSound(PrSnd.Rise, e.at, 0.7f, 1f, 50f);
                        PrFlash(e.at + Vector3.up * 0.9f, 1.8f);
                        PrCoins(e.at + Vector3.up * 1f, 40, 3.4f);
                        PrRingOut(Kit.FloorUnder(e.at) + Vector3.up * 0.06f, 0.4f, 2.6f, "#FFC23A", 0.6f);
                        PrWord("욕심쟁이!", e.at + Vector3.up * 1.5f, Vector3.up * 0.5f, Hex("#FFC93C"), 0.4f, 1.3f, 0.15f);
                    }
                    else if (extra == 1)
                    {
                        PrSound(PrSnd.Swish, e.at, 0.8f, 0.7f, 35f);
                        PrSound(PrSnd.Swish, e.at, 0.8f, 0.9f, 35f, 0.3f);
                        PrSound(PrSnd.Swish, e.at, 0.8f, 1.1f, 35f, 0.6f);
                    }
                    else if (extra == 2)
                    {
                        // The line to the sky is cut; down he goes.
                        PrSound(PrSnd.Snap, e.at, 0.9f, 1f, 40f);
                        PrSound(PrSnd.Swish, e.at, 0.9f, 0.6f, 40f, 0.05f);
                        if (who != null) CmStreak(who, CmDust, 0.5f);
                    }
                    else if (extra == 3)
                    {
                        PrSound(PrSnd.Boom, e.at, 1f, 0.9f, 55f);
                        PrSound(PrSnd.Thud, e.at, 1f, 0.8f, 45f);
                        PrSound(PrSnd.Coin, e.at, 0.9f, 0.9f, 45f, 0.05f);
                        RealThud(e.at, 2.2f, 14, 0.7f, 8);
                        PrCoins(e.at + Vector3.up * 0.5f, 26, 3.6f);
                        PrRingOut(e.at + Vector3.up * 0.06f, 0.4f, 3.2f, "#FFC23A", 0.45f);
                        PrWord("쿵!", e.at + Vector3.up * 1.7f, Vector3.up * 0.5f, Hex("#FFD23F"), 0.7f, 0.8f, 0.4f, -8f);
                        Shake(0.14f * PrNear(e.at, 22f), 0.3f);
                    }
                    else
                    {
                        // "통! 통! 통!"
                        int b = extra - 4;
                        PrSound(PrSnd.Pop, e.at, 0.9f - 0.15f * b, 0.75f + 0.17f * b, 35f);
                        PrSound(PrSnd.Bonk, e.at, 0.4f, 0.7f + 0.15f * b, 30f);
                        PrRingOut(e.at + Vector3.up * 0.06f, 0.2f, 1.1f, "#FFE08A", 0.3f);
                        RealPuff(e.at, CmDust, 4, 0.4f, 0.3f, 0.4f);
                        PrCoins(e.at + Vector3.up * 0.6f, 3, 1.6f);
                        PrWord("통!", e.at + Vector3.up * 1.4f + Random.insideUnitSphere * 0.3f, Vector3.up * 0.5f, Color.white, 0.46f - 0.07f * b, 0.6f, 0.3f, b % 2 == 0 ? 12f : -12f);
                    }
                    break;
                case PawnRushSkillIds.GreatBell:
                    if (extra == 3)
                    {
                        // A toll: the floor leaps as far as it is heard, and every enemy on it.
                        PrDang(e.at + Vector3.up * 1.7f, e.at, 1.7f, 1f);
                        PrRingOut(e.at + Vector3.up * 0.1f, 1.6f, 9f, "#FFD23F", 0.45f);
                        PrRingOut(e.at + Vector3.up * 0.12f, 1f, 8f, "#FFF0B8", 0.6f);
                        RealPuff(e.at + Vector3.up * 0.1f, CmDust, 12, 2.2f, 0.5f, 0.5f, 0.6f);
                        Shake(0.12f * PrNear(e.at, 26f), 0.3f);
                        break;
                    }
                    if (extra <= 1)
                    {
                        PrDang(e.at + Vector3.up * 1.7f, e.at, 1.7f, extra == 0 ? 1f : 0.7f);
                        PrSound(PrSnd.Boom, e.at, extra == 0 ? 1f : 0.5f, 1f, 60f);
                        RealThud(e.at, extra == 0 ? 2.4f : 1.4f, extra == 0 ? 18 : 9, 0.7f, extra == 0 ? 14 : 6);
                        Shake((extra == 0 ? 0.16f : 0.07f) * PrNear(e.at, 30f), 0.35f);
                        break;
                    }
                    PrDang(e.at, e.at + Vector3.down * 0.8f, 1.1f, 0.9f);
                    PrSound(PrSnd.Bonk, e.at, 0.7f, 0.7f, 40f);
                    PrFlash(e.at, 1.6f);
                    if (who != null) { CmSmack(who, e.at, e.dir, CmDust, 1.4f); CmStreak(who, CmDust, 0.8f); }
                    Shake(0.1f * PrNear(e.at, 20f), 0.25f);
                    break;
                case PawnRushSkillIds.Choir:
                {
                    float[] chord = { 1f, 1.26f, 1.5f, 2f, 1.68f, 1.33f };
                    PrSound(PrSnd.Chime, e.at, 0.6f, chord[Mathf.Clamp(extra - 1, 0, 5)], 35f);
                    PrFlash(e.at, 0.6f);
                    for (int i = 0; i < 6; i++) PrNote(e.at, Random.onUnitSphere * 1.4f + Vector3.up, 0.15f, i);
                    if (who != null) SayBubble(who, "라라라~♪", 1.6f, 0.24f);
                    break;
                }
                case PawnRushSkillIds.Confession:
                    if (extra == 2)
                    {
                        // One more within hearing gives himself up.
                        PrSound(PrSnd.Sob, e.at, 0.5f, Random.Range(0.85f, 1.2f), 25f);
                        PrSound(PrSnd.Thud, e.at, 0.4f, 1.5f, 20f);
                        if (who != null) SayBubble(who, prJoin[who.GetInstanceID() & 3], 1.6f, 0.22f);
                        break;
                    }
                    if (extra != 3) break;   // (the first blow: PrCastFx)
                    // The last word of the sermon: "어흠!!".
                    PrSound(PrSnd.Ahem, e.at, 1f, 1f, 70f);
                    PrSound(PrSnd.Boom, e.at, 0.7f, 1.2f, 45f, 0.03f);
                    PrWord("어흠!!", e.at + Vector3.up * 0.75f, Vector3.up * 0.4f, Hex("#FFE9B0"), 0.85f, 1.1f, 0.7f);
                    PrAirRing(e.at, 0.4f, 3.4f, "#FFE9B0", 0.45f);
                    for (int i = 0; i < 3; i++) PrRingOut(Kit.FloorUnder(e.at) + Vector3.up * (0.06f + 0.02f * i), 0.4f, 6f - 1.1f * i, "#FFE0A0", 0.35f + 0.12f * i);
                    for (int i = 0; i < 26; i++)
                    {
                        Vector3 way = Random.onUnitSphere;
                        way.y = Mathf.Abs(way.y) * 0.6f + 0.1f;
                        PrBitAt(PrBox(0.12f, 0.004f, 0.16f, 0.001f), PrM("#F4E8CB", 0.1f), e.at + way * 0.3f, way * Random.Range(4f, 8f), Vector3.one, 1.7f, 3f, 1.6f, 600f);
                    }
                    RealPuff(Kit.FloorUnder(e.at) + Vector3.up * 0.1f, CmDust, 18, 1.6f, 0.6f, 0.6f, 0.5f);
                    Shake(0.13f * PrNear(e.at, 20f), 0.35f);
                    break;
                default: PrHitPlain(e, id, extra); break;
            }
        }

        static readonly string[] prJoin = { "저, 저도 잘못했어요…", "저도요, 신부님…", "왜 저까지…", "찔리는 게 있어서…" };
    }
}
