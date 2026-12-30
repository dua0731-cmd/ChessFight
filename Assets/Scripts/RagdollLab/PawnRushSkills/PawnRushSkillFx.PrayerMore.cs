using System;
using System.Collections.Generic;
using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;
using Kit = ChessFight.RagdollLab.SkillInkKit;
using Random = UnityEngine.Random;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// R1251: the look and sound of dy's three results of 2026-12-30 21:38 (rules: RagdollPawn.PrayerMore.cs). 제네시스: a rose window
    /// of light opens in the sky over the enemy team, its coloured light falls on the floor, and out of it one shaft after another
    /// strikes down onto the squares of a chessboard; the last ones carry a bishop, the chess piece, made of light. An homage to a
    /// bishop's great spell in another game in its idea only: shapes, colours, pattern and sounds are this game's own. 십일조: a
    /// winged offering bag over every enemy that fills with his coins, which rain on the bishop's team. 딸랑이 종: a brass hand bell.
    /// </summary>
    public sealed partial class PawnRushSkillFx
    {
        // ---------------------------------------------------------------- 제네시스

        /// <summary>The panes of the window: each light has the colour of one.</summary>
        static readonly string[] prGlass = { "#FFC94A", "#B57BFF", "#5FB0FF", "#FF6F8E" };
        int prGlassNext;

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

        void PrGenesis(PrLook l)
        {
            PrAltarPictures();
            var t = l.t;
            float high = PrSkyOver(t.at, 15f), wide = Mathf.Min(13f, high * 0.95f);
            // The window in the sky.
            var sky = PrGroup(l.root, "sky");
            var rose = PrGroup(sky, "rose");
            PrPart(rose, PrFlat, PrPicture("genesis rose", prRose, false, 0.95f, 1.6f), Vector3.zero, V(wide), null, false);
            var hoop = PrGroup(sky, "hoop");
            PrPart(hoop, PrRing(0.02f), PrM("#FFE08A", 0.7f, 0.3f, 2.4f), Vector3.zero, V(wide * 0.52f), null, false);
            for (int i = 0; i < 16; i++)
                PrPart(hoop, PrMesh("genesis pane", () => PrPolyLine(4, 0.5f, 0.05f)), PrLight(prGlass[i % 4], 1.6f), E(0f, i * 22.5f, 0f) * V(0f, 0f, wide * 0.585f), V(wide * 0.075f), E(0f, i * 22.5f, 0f), false);
            PrPart(sky, PrFlat, PrLight("#FFF0C8", 0.75f, texSoft), V(0f, 0.2f, 0f), V(wide * 1.9f), null, false);
            // Its light: shafts in the colours of the panes, and the window's picture on the floor.
            var shafts = PrGroup(l.root, "shafts");
            for (int i = 0; i < 9; i++)
            {
                var s = PrGroup(shafts, "shaft", Vector3.zero);
                PrPart(s, PrStand, PrLight(i == 4 ? "#FFF4D6" : prGlass[i % 4], i == 4 ? 0.42f : 0.3f, prShaft), V(0f, -high * 1.03f, 0f), V(1f, high * 1.03f, 1f), null, false);
            }
            var floor = PrGroup(l.root, "floor");
            PrPart(floor, PrFlat, PrPicture("genesis floor", prRose, false, 0.36f, 1.2f), Vector3.zero, V(wide * 0.92f), null, false);
            var pool = PrPart(floor, PrFlat, PrLight("#FFE3A0", 0.3f, texSoft), V(0f, 0.01f, 0f), V(wide * 1.5f), null, false);
            float mote = 0f, lie = 0f;
            Vector3 mid = Kit.FloorUnder(t.at, 1.2f);
            var tilt = PrTilt(mid, 3f);
            l.step = dt =>
            {
                Vector3 want = Kit.FloorUnder(t.drawn, 1.2f);
                mid = Vector3.Lerp(mid, want, 1f - Mathf.Exp(-3f * dt));
                if ((lie -= dt) <= 0f) { lie = 0.4f; tilt = PrTilt(want, 3f); }
                float open = t.phase == 0 ? Mathf.Clamp01(t.age / Mathf.Max(0.1f, t.life)) : 1f, k = Kit.EaseOutBack(Mathf.Clamp01(open * 1.1f));
                sky.position = mid + Vector3.up * high;
                sky.localScale = V(Mathf.Max(0.01f, k));
                rose.localRotation = E(0f, Clock * 14f + 220f * (1f - open), 0f);
                hoop.localRotation = E(0f, -Clock * 9f, 0f);
                floor.position = mid + Vector3.up * 0.045f;
                floor.rotation = Quaternion.Slerp(floor.rotation, tilt * E(0f, Clock * 14f, 0f), 1f - Mathf.Exp(-9f * dt));
                floor.localScale = V(Mathf.Max(0.01f, Mathf.Clamp01(open * 1.6f - 0.6f)));
                shafts.position = sky.position;
                var cam = ViewCamera;
                Vector3 face = cam != null ? cam.transform.forward : Vector3.forward;
                face.y = 0f;
                var turn = face.sqrMagnitude > 0.01f ? Quaternion.LookRotation(face) : Quaternion.identity;
                for (int i = 0; i < shafts.childCount; i++)
                {
                    // A fan out of the window, each breathing on its own.
                    var q = shafts.GetChild(i);
                    float beat = 0.7f + 0.3f * Mathf.Sin(Clock * (0.9f + 0.17f * i) + i * 2.1f);
                    q.localRotation = turn * E(0f, 0f, (i - 4) * 5.2f + 1.4f * Mathf.Sin(Clock * 0.7f + i));
                    q.localScale = new Vector3(wide * 0.2f * beat * Mathf.Clamp01(open * 1.5f - 0.3f) + 0.001f, 1f, 1f);
                }
                mote -= dt;
                if (mote <= 0f)
                {
                    // Gold and coloured dust sinking down the light.
                    mote = 0.05f;
                    Vector2 r = Random.insideUnitCircle * wide * 0.45f;
                    PrBitAt(PrStar, PrM(prGlass[Random.Range(0, 4)], 0.6f, 0.1f, 1.8f), mid + V(r.x, Random.Range(2f, 7f), r.y), Vector3.down * Random.Range(0.6f, 1.6f), V(Random.Range(0.03f, 0.07f)), 1.8f, 0f, 0f, 160f);
                }
            };
            l.leave = gone =>
            {
                float k = 1f - Kit.EaseIn(Mathf.Clamp01(gone / 0.9f));
                sky.localScale = V(Mathf.Max(0.01f, k));
                floor.localScale = V(Mathf.Max(0.01f, k));
                foreach (Transform q in shafts) q.localScale = new Vector3(q.localScale.x * Mathf.Exp(-6f * Dt), 1f, 1f);
                return gone < 0.9f;
            };
        }

        /// <summary>The bishop, the chess piece, made of light: 1.2 high, its foot at 0.</summary>
        Transform PrBishopOfLight(Transform parent, float k)
        {
            var g = PrGroup(parent, "bishop of light");
            PrPart(g, PrLathe("light bishop", 30, 0.34f, 0f, 0.36f, 0.04f, 0.34f, 0.1f, 0.27f, 0.14f, 0.25f, 0.2f, 0.17f, 0.3f, 0.13f, 0.5f, 0.115f, 0.62f, 0.2f, 0.66f, 0.2f, 0.69f, 0.13f, 0.72f, 0.17f, 0.8f, 0.19f, 0.88f, 0.17f, 0.98f, 0.1f, 1.08f, 0.035f, 1.14f, 0.055f, 1.17f, 0.05f, 1.21f, 0f, 1.23f), PrLight("#FFCF78", k), Vector3.zero, Vector3.one, null, false);
            PrPart(g, PrBox(0.035f, 0.26f, 0.42f, 0.01f), PrLight("#FFFFFF", k * 1.6f), V(0.06f, 0.95f, 0f), Vector3.one, E(0f, 0f, -32f), false);
            foreach (var y in new[] { (0.05f, 0.37f), (0.675f, 0.215f) }) PrPart(g, PrRing(0.05f), PrLight("#FFFFFF", k * 1.5f), V(0f, y.Item1, 0f), V(y.Item2), null, false);
            return g;
        }

        /// <summary>One light: its place on the floor with a ring that closes on it and a thread down from the window; then the shaft
        /// falls, stands (several of a volley at the same time, each a moment after the one before) and drains away from the top,
        /// the squares it burnt into the floor last. <paramref name="what"/>: which of its volley (0 to 4, 10 more for the last), 20:
        /// a great one, far wider, with a bishop of light coming down in it.</summary>
        void PrLightDown(Vector3 at, int what, PrayerNumbers n)
        {
            bool big = what == 20, last = what >= 10 && what < 20;
            float warn = n != null ? big ? n.genLastWarn : n.genWarn : big ? 1.15f : 0.5f, r = n != null ? big ? n.genLastRadius : n.genRadius : big ? 2.3f : 0.95f;
            float stand = (n != null ? n.genStand : 0.85f) * (big ? 1.5f : 1f);
            string tone = big ? "#FFDC8C" : prGlass[prGlassNext++ % prGlass.Length];
            float high = PrSkyOver(at, 15f), hoop = r * 2f / 0.86f;   // (the ring in its picture stands at 0.86 of the half)
            var g = PrGroup(prRoot, "Light", at + Vector3.up * 0.05f);
            var lie = PrGroup(g, "lie", Vector3.zero, PrTilt(at, r * 0.8f));
            var ring = PrPart(lie, PrFlat, PrLight(tone, 1.1f, texRing), Vector3.zero, V(hoop), null, false);
            var soft = PrPart(lie, PrFlat, PrLight(tone, 0.26f, texSoft), Vector3.zero, V(r * 2.6f), null, false);
            var close = PrPart(lie, PrFlat, PrLight("#FFFFFF", 0.55f, texRing), V(0f, 0.01f, 0f), V(hoop * 3f), null, false);
            var thread = PrPart(g, PrDrum, PrLight(tone, 0.55f), Vector3.zero, V(0.03f, high, 0.03f), null, false);
            // The squares: a piece of a chessboard, every other one in light, as wide as the shaft.
            int half = big ? 2 : 1;
            var board = PrPart(lie, PrJoin("genesis board" + half, () =>
            {
                var list = new List<(Mesh, Matrix4x4)>();
                for (int x = -half; x <= half; x++)
                    for (int z = -half; z <= half; z++)
                        if (((x + z) & 1) == 0) list.Add((PrFlat, PrMat(V(x, 0f, z), V(0.94f))));
                return list.ToArray();
            }), PrLight(tone, 0.55f), V(0f, 0.012f, 0f), V(0.01f), null, false);
            float cell = r * 1.8f / (half * 2 + 1);
            var pillar = PrGroup(g, "pillar");
            // (Many stand together, and lights add up: each is faint enough that the pieces in them are still seen.)
            for (int i = 0; i < 2; i++) PrPart(pillar, PrStand, PrLight(tone, big ? 0.42f : 0.5f, prShaft), Vector3.zero, V(r * 3.1f, high, 1f), E(0f, 45f + i * 90f, 0f), false);
            PrPart(pillar, PrDrum, PrLight("#FFFFFF", big ? 0.3f : 0.36f), Vector3.zero, V(r * 0.16f, high, r * 0.16f), null, false);
            PrPart(pillar, PrDrum, PrLight(tone, big ? 0.16f : 0.2f), Vector3.zero, V(r * 0.82f, high, r * 0.82f), null, false);
            var figure = big ? PrBishopOfLight(g, 0.62f) : null;
            figure?.gameObject.SetActive(false);
            pillar.gameObject.SetActive(false);
            bool struck = false;
            float after = stand + (big ? 0.7f : 0.5f), tall = Mathf.Min(high * 0.62f, 5.6f) / 1.23f, dust = 0f;
            var f = kit.Run(warn + after, (fx, d) =>
            {
                if (g == null) return false;
                float age = fx.age, k = Mathf.Clamp01(age / warn), s = age - warn;
                if (figure != null)
                {
                    // The figure falls in the last moment before the blow and stands there, turning, until the light is out.
                    float drop = Mathf.Clamp01((s + 0.26f) / 0.26f);
                    figure.gameObject.SetActive(drop > 0f);
                    figure.localPosition = Vector3.up * (high * (1f - drop * drop));
                    figure.localRotation = E(0f, 25f + 70f * Mathf.Max(0f, s), 0f);
                    float land = s > 0f ? 1f - 0.22f * Mathf.Exp(-9f * s) * Mathf.Cos(26f * s) : 1.12f, fade = Mathf.Clamp01((after - s) / 0.5f) + 0.001f;
                    figure.localScale = new Vector3(tall * fade * (2f - land), tall * land, tall * fade * (2f - land));
                }
                if (s < 0f)
                {
                    close.localScale = V(hoop * Mathf.Lerp(big ? 2.6f : 2.8f, 1f, k * k));
                    thread.localScale = new Vector3(0.015f + 0.05f * k * k, high, 0.015f + 0.05f * k * k);
                    return true;
                }
                if (!struck)
                {
                    struck = true;
                    close.gameObject.SetActive(false);
                    thread.gameObject.SetActive(false);
                    pillar.gameObject.SetActive(true);
                    PrLightStruck(at, r, big, last, what % 10, tone);
                }
                // Down it comes; it stands, breathing; its tail falls after it.
                float fall = Mathf.Clamp01(s / 0.06f), tail = Kit.EaseIn(Mathf.Clamp01((s - stand) / 0.28f));
                float w = (1.12f - 0.12f * Mathf.Clamp01(s / 0.2f)) * (1f + 0.05f * Mathf.Sin(s * 40f)) * (1f - 0.65f * tail);
                pillar.localPosition = Vector3.up * (high * (1f - fall));
                pillar.localScale = new Vector3(w, Mathf.Max(0.001f, fall * (1f - tail)), w);
                pillar.localRotation = E(0f, s * 70f, 0f);
                float burn = 1f - Kit.EaseIn(Mathf.Clamp01((s - stand) / (after - stand)));
                board.localScale = V(Mathf.Max(0.001f, cell * burn));
                ring.localScale = V(hoop * (1f + 0.25f * Kit.EaseOut(Mathf.Clamp01(s / 0.3f))) * burn + 0.001f);
                soft.localScale = V(r * 3.8f * burn + 0.001f);
                dust -= d;
                if (dust <= 0f && s < stand)
                {
                    dust = 0.09f;
                    Vector2 c = Random.insideUnitCircle * r * 0.8f;
                    PrBitAt(PrStar, PrM(Random.value < 0.4f ? "#FFFFFF" : tone, 0.6f, 0.1f, 2.2f), at + V(c.x, 0.1f, c.y), Vector3.up * Random.Range(2f, 5f), V(Random.Range(0.04f, 0.08f)), 0.6f, 0f, 0.4f, 300f);
                }
                return true;
            });
            f.end = () => { if (g != null) Destroy(g.gameObject); };
        }

        /// <summary>A light strikes: each of a volley a note higher, the last one with a blow under it ("파-바-바-바-방").</summary>
        void PrLightStruck(Vector3 at, float r, bool big, bool last, int beat, string tone)
        {
            float[] scale = { 1f, 1.122f, 1.26f, 1.498f, 1.682f };
            PrSound(PrSnd.Beam, at, big ? 1f : last ? 0.85f : 0.62f, big ? 0.5f : last ? 0.75f : scale[Mathf.Clamp(beat, 0, 4)], big ? 90f : 45f);
            if (last) PrSound(PrSnd.Boom, at, 0.5f, 1.35f, 40f);
            if (big)
            {
                PrSound(PrSnd.Boom, at, 0.9f, 0.8f, 80f);
                PrSound(PrSnd.Bell, at, 0.75f, 0.94f, 120f);
            }
            for (int i = 0; i < (big ? 26 : 6); i++)
            {
                Vector2 c = Random.insideUnitCircle * r * 0.7f;
                PrBitAt(PrStar, PrM(i % 3 == 0 ? "#FFFFFF" : tone, 0.6f, 0.1f, 2.2f), at + V(c.x, 0.1f, c.y), V(c.x * 1.6f, Random.Range(2.5f, big ? 9f : 6f), c.y * 1.6f), V(Random.Range(0.05f, big ? 0.13f : 0.09f)), Random.Range(0.5f, 0.95f), 7f, 0.5f, 400f);
            }
            RealPuff(at + Vector3.up * 0.1f, CmDust, big ? 12 : 3, r * 0.8f, big ? 0.7f : 0.4f, 0.5f, 0.5f);
            PrRingOut(at + Vector3.up * 0.08f, r * 0.7f, r * (big ? 2.4f : 2f), tone, big ? 0.6f : 0.4f);
            if (!big) { Shake((last ? 0.06f : 0.03f) * PrNear(at, 12f), 0.12f); return; }
            RealThud(at, r * 1.1f, 16, 0.8f, 10);
            Shake(0.16f * PrNear(at, 26f), 0.4f);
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
                    PrLightDown(e.at, extra, e.by != null && e.by.PawnRushSkills != null ? e.by.PawnRushSkills.pray : null);
                    return;
                }
                PrFlash(e.at, 1.5f);
                if (who == null) return;
                CmSmack(who, e.at, e.dir, CmDust, 1.3f);
                CmStreak(who, CmDust, 0.8f);
                PrBump(who);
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
                    PrAltarPictures();
                    var sky = PrGroup(to, "sky", V(0f, 0.17f, 0f), E(-24f, 0f, 0f));
                    PrPart(sky, PrFlat, PrPicture("genesis icon", prRose, false, 1f, 1.5f), Vector3.zero, V(0.42f), null, false);
                    PrPart(sky, PrRing(0.05f), PrM("#FFD766", 0.8f, 0.6f, 0.6f), Vector3.zero, V(0.215f), null, false);
                    var bishop = PrGroup(to, "bishop", V(0f, -0.2f, 0f));
                    PrPart(bishop, PrLathe("light bishop", 30, 0.34f, 0f), PrM("#FFDF92", 0.7f, 0.2f, 0.9f), Vector3.zero, V(0.24f), null, false);
                    for (int i = 0; i < 2; i++) PrPart(to, PrStand, PrLight("#FFE9B8", 0.5f, prShaft), V(0f, -0.2f, 0.01f), V(0.36f, 0.4f, 1f), E(0f, i * 90f, 0f), false);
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

        /// <summary>The sky opens: two great chords as the window spreads, and with the third - when the light begins to fall - the whole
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

        /// <summary>One light strikes: glass struck, a hiss coming down, a soft blow.</summary>
        static float[] PrBeam()
        {
            var air = PrBand(1.1f, 171, t => 5000f * PExp(-t * 8f) + 500f, 1.3f, t => PExp(-t * 9f) * P01(t * 160f));
            return PrLevel(PrFill(1.1f, t => 0.8f * air[Math.Min(air.Length - 1, (int)(t * PrRate))] + 0.8f * PSin(PrTau * (104f * t - 46f * t * t)) * PExp(-t * 12f)
                + 0.3f * (PrPing(587.33f, t, 5f) + 0.8f * PrPing(880f, t - 0.012f, 5.5f) + 0.6f * PrPing(1174.66f, t - 0.026f, 6f) + 0.35f * PrPing(1760f, t - 0.04f, 7f))), 0.9f);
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

        /// <summary>The end of the sermon: an old throat cleared with all its might, "어…흠!!", in an empty church.</summary>
        static float[] PrAhem()
        {
            const float Long = 1.9f;
            var d = new float[(int)(Long * PrRate)];
            Vowel eo = new Vowel(560f, 1020f, 2400f), hum = new Vowel(290f, 900f, 2100f);
            PrVoice(d, t => (t < 0.42f ? 116f + 46f * P01(t / 0.3f) : 172f - 88f * P01((t - 0.42f) / 0.6f)) * (1f + 0.02f * PSin(PrTau * 6f * t) + 0.02f * PSin(PrTau * 31f * t)),
                t => t < 0.4f ? eo : t < 0.6f ? PrMix(new Vowel(420f, 1200f, 2300f), hum, (t - 0.5f) / 0.09f) : hum,
                t => t < 0.36f ? P01(t * 26f) * (0.7f + 0.3f * P01(t / 0.25f)) : t < 0.42f ? P01((0.42f - t) * 17f) * 0.7f : 1.15f * P01((t - 0.42f) * 45f) * P01((1.25f - t) * 2.6f), 0.92f);
            var rasp = PrBand(Long, 251, t => t < 0.42f ? 900f : 1500f - 700f * P01((t - 0.42f) / 0.4f), 0.8f,
                t => t < 0.36f ? 0.35f * P01(t * 20f) : t < 0.43f ? 0f : 0.9f * P01((t - 0.43f) * 60f) * PExp(-(t - 0.43f) * 7f));
            PrLevel(d, 1f);
            for (int i = 0; i < d.Length && i < rasp.Length; i++) d[i] += rasp[i];
            float low = 0f;
            for (int i = 0; i < d.Length; i++) { low += (d[i] - low) * 0.55f; d[i] = low; }
            return PrHall(d, (float[])d.Clone(), 0.9f, 0.55f, 2.6f, false);
        }
    }
}
