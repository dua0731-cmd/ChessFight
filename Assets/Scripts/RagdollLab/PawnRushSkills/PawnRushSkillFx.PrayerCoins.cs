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
    /// R1251: how dy's third idea looks (the tithe's pole, the sack, the wheel: RagdollPawn.PrayerCoins.cs), with the two new results for the
    /// foremost enemy (화형, 파문) and the marks of the ones set down out of the sky. A light prototype on purpose (dy 2026-12-31 06:12: "이펙트까지
    /// 끝까지 해서 다 만들 게 아니라 가벼운 프로토타입으로 끝까지 다 만들었어야 하는 거였어"): plain solid shapes, the prayer's own sounds, no finish.
    /// </summary>
    public sealed partial class PawnRushSkillFx
    {
        static Mesh PrFacing => PrMesh("facing", () => PrQuad(new Vector3(-0.5f, -0.5f, 0f), Vector3.right, Vector3.up));

        // ---------------------------------------------------------------- the sack on his back, and coins on the floor

        void PrSack(PrLook l)
        {
            var t = l.t;
            if (t.phase == 1) { PrPile(l); return; }
            var bag = PrBagModel(l.root);
            float size = 0.01f, jolt = 0f;
            int had = 0;
            l.step = dt =>
            {
                var who = t.owner;
                if (who == null || who.bodies == null) return;
                if (t.count != had) { jolt = 1f; had = t.count; }
                jolt = Mathf.MoveTowards(jolt, 0f, dt * 3f);
                // It swells with every coin: a purse at first, as big as himself when it is full.
                float want = 0.42f + 0.1f * Mathf.Min(12, (int)t.count);
                size = Mathf.Lerp(size, want, 1f - Mathf.Exp(-9f * dt));
                Vector3 chest = PrAt(who, BodyId.Chest), up = HeadUp(who), f = Vector3.ProjectOnPlane(who.Facing, up).normalized;
                if (f.sqrMagnitude < 0.5f) f = who.Facing;
                float run = Mathf.Sin(Clock * 14f) * Mathf.Clamp01(who.bodies[0].linearVelocity.magnitude / 5f);
                float fat = size * (1f + 0.22f * jolt * Mathf.Sin(jolt * 14f));
                bag.position = chest - f * (0.25f + 0.34f * size) - up * (0.36f * size - 0.05f + 0.03f * run);
                bag.rotation = Quaternion.LookRotation(f, up) * E(9f + 5f * run, 0f, 6f * run);
                bag.localScale = V(fat, size * (1f + 0.05f * run), fat);
            };
            l.leave = gone => false;
        }

        void PrPile(PrLook l)
        {
            var t = l.t;
            var gold = PrM("#FFC93C", 0.85f, 0.85f, 0.45f);
            var coins = new List<Transform>();
            var spots = new List<Vector3>();
            for (int i = 0; i < 12; i++)
            {
                float a = i * 2.4f, r = 0.3f + 0.16f * Mathf.Sqrt(i) * 1.5f;
                spots.Add(V(Mathf.Cos(a) * r, 0.05f, Mathf.Sin(a) * r));
                coins.Add(PrPart(l.root, PrDrum, gold, Vector3.zero, V(0.14f, 0.035f, 0.14f)));
            }
            var ring = PrPart(l.root, PrFlat, PrLight("#FFC23A", 0.9f, texRing), V(0f, 0.04f, 0f), V(2.7f), null, false);
            l.step = dt =>
            {
                l.root.position = t.drawn;
                float land = Mathf.Clamp01(l.age / 0.55f);
                for (int i = 0; i < coins.Count; i++)
                {
                    coins[i].gameObject.SetActive(i < t.count);
                    float hop = Mathf.Abs(Mathf.Sin(Clock * 4f + i)) * 0.08f + 1.5f * 4f * land * (1f - land);
                    coins[i].localPosition = Vector3.Lerp(V(0f, 0.7f, 0f), spots[i], land) + Vector3.up * hop;
                    coins[i].localRotation = E(78f, Clock * 140f + i * 40f, 0f);
                }
                bool blink = t.Left < 3f && Mathf.Repeat(Clock * 5f, 1f) < 0.4f;
                ring.gameObject.SetActive(!blink);
            };
            l.leave = gone => false;
        }

        /// <summary>Coins on their way out of one's pocket into the bishop's sack.</summary>
        void PrCoinsFly(RagdollPawn from, RagdollPawn to, int n)
        {
            if (from == null || to == null) return;
            for (int i = 0; i < n; i++)
            {
                var coin = PrPart(prRoot, PrDrum, PrM("#FFC93C", 0.85f, 0.85f, 0.45f), PrAt(from, BodyId.Hips), V(0.11f, 0.026f, 0.11f), null, false);
                Vector3 a = PrAt(from, BodyId.Hips), side = Random.insideUnitSphere * 0.9f + Vector3.up * Random.Range(1.2f, 1.9f);
                float wait = 0.05f * i, life = 0.42f;
                var f = kit.Run(wait + life, (fx, d) =>
                {
                    if (coin == null || to == null) return false;
                    float k = Mathf.Clamp01((fx.age - wait) / life);
                    Vector3 b = PrAt(to, BodyId.Chest) - to.Facing * 0.3f, m = (a + b) * 0.5f + side;
                    coin.position = Vector3.Lerp(Vector3.Lerp(a, m, k), Vector3.Lerp(m, b, k), k);
                    coin.rotation = E(fx.age * 900f, i * 70f, 0f);
                    return true;
                });
                f.end = () => { if (coin != null) Destroy(coin.gameObject); };
            }
        }

        static readonly string[] prPaid = { "내 돈!!", "저번 주에 냈는데요!", "카드 되나요?", "또 걷어?!", "지갑 두고 왔는데…", "이거 버스비인데!" };
        static readonly string[] prShaken = { "어어, 내 동전!", "끌고 가면서 걷어?!", "아이고 내 돈…", "이게 무슨 십일조야!", "그만 흔들어요!" };
        static readonly string[] prBroke = { "빈털터리예요…", "먼지밖에 없어요…", "진짜 없다니까요!" };
        static readonly string[] prMatePaid = { "같은 편인데요?!", "나한테도 걷어?!", "아니 왜 나까지!" };
        static readonly string[] prShun = { "파문당한 놈이다!", "저리 가!", "오지 마!", "난 너 몰라!", "퉤퉤퉤!" };
        static readonly string[] prLonely = { "나 좀 껴 줘…", "같이 가…", "우리 친구잖아…" };

        void PrTitheFx(SkillFxEvent e)
        {
            var by = e.by;
            var who = e.target;
            int got = Mathf.RoundToInt(e.normal.x), kind = Mathf.RoundToInt(e.normal.y), line = Mathf.RoundToInt(e.normal.z);
            switch (kind)
            {
                case RagdollPawn.CoinFoe:
                case RagdollPawn.CoinMate:
                    PrSound(PrSnd.Bonk, e.at, 0.45f, 1.35f, 35f);
                    PrFlash(e.at, 0.5f);
                    if (got <= 0)
                    {
                        PrSound(PrSnd.Fail, e.at, 0.5f, 1.2f, 30f);
                        RealPuff(who != null ? PrAt(who, BodyId.Hips) : e.at, CmDust, 6, 0.3f, 0.2f, 0.5f);
                        if (who != null) SayBubble(who, prBroke[line % prBroke.Length], 1.3f, 0.22f, by);
                        break;
                    }
                    PrSound(PrSnd.Coin, e.at, 0.95f, 1f, 45f);
                    PrSound(PrSnd.Coin, e.at, 0.7f, 1.25f, 45f, 0.16f);
                    PrCoins(who != null ? PrAt(who, BodyId.Hips) + Vector3.up * 0.2f : e.at, 5 + 3 * got, 2.6f);
                    PrCoinsFly(who, by, got);
                    if (who != null) SayBubble(who, kind == RagdollPawn.CoinMate ? prMatePaid[line % prMatePaid.Length] : prPaid[line % prPaid.Length], 1.4f, 0.24f, by);
                    if (by != null) PrWord("+" + got + "닢", DrawnHead(by) + Vector3.up * 0.75f, Vector3.up * 0.8f, Hex("#FFC93C"), 0.3f, 0.9f, 0.1f);
                    break;
                case RagdollPawn.CoinShaken:
                case RagdollPawn.CoinBeaten:
                {
                    // On the bishop's stole: shaken out of him with every hop, beaten out of him on the floor.
                    bool beaten = kind == RagdollPawn.CoinBeaten;
                    PrSound(PrSnd.Coin, e.at, beaten ? 1f : 0.7f, beaten ? 0.95f : 1.15f, 45f);
                    if (beaten) PrSound(PrSnd.Coin, e.at, 0.75f, 1.25f, 45f, 0.14f);
                    PrCoins((who != null ? PrAt(who, BodyId.Hips) : e.at) + Vector3.up * 0.2f, beaten ? 14 : 5, beaten ? 3.6f : 2.4f);
                    PrCoinsFly(who, by, got);
                    if (who != null && (beaten || line % 3 == 0)) SayBubble(who, beaten ? prPaid[line % prPaid.Length] : prShaken[line % prShaken.Length], 1.3f, 0.24f, by);
                    if (by != null) PrWord("+" + got + "닢", DrawnHead(by) + Vector3.up * 0.75f, Vector3.up * 0.8f, Hex("#FFC93C"), beaten ? 0.34f : 0.26f, 0.9f, 0.1f);
                    break;
                }
                case RagdollPawn.CoinPicked:
                    PrSound(PrSnd.Ting, e.at, 0.5f, Random.Range(1f, 1.3f), 30f);
                    if (line == 1 && who != null) SayBubble(who, "횡재!", 1.2f, 0.24f);
                    break;
                default:
                    // One out of the blue, into the sack.
                    PrSound(PrSnd.Ting, e.at, 0.28f, 1.5f, 18f, 0.35f);
                    if (who != null)
                    {
                        Vector3 at = PrAt(who, BodyId.Chest) - who.Facing * 0.35f + Vector3.up * 2.6f;
                        PrBitAt(PrDrum, PrM("#FFC93C", 0.85f, 0.85f, 0.45f), at, who.bodies[0].linearVelocity + Vector3.down * 5f, V(0.1f, 0.024f, 0.1f), 0.42f, 3f, 0f, 700f);
                    }
                    break;
            }
        }

        // ---------------------------------------------------------------- the pole with the offering bag

        void PrWalkPole(PrBishop b, float dt)
        {
            var p = b.who;
            if (!p.PrayerCollects)
            {
                if (b.walk != null) { Destroy(b.walk.gameObject); b.walk = null; }
                return;
            }
            if (b.walk == null)
            {
                b.walk = PrGroup(prRoot, "Tithe pole");
                PrPart(b.walk, PrDrum, PrM("#8A5A2E", 0.45f), Vector3.zero, V(0.034f, 1f, 0.034f)).name = "wood";
                var end = PrGroup(b.walk, "end");
                var gold = PrM("#E3AE3D", 0.78f, 0.9f);
                var velvet = PrM("#A01E3C", 0.15f);
                // A brass hoop, a velvet bag hanging in it with a tassel, and a little bell under it.
                PrPart(end, PrRing(0.1f), gold, V(0f, 0f, 0.24f), V(0.24f));
                PrPart(end, PrLathe("alms", 22, 0f, -0.46f, 0.06f, -0.45f, 0.15f, -0.36f, 0.2f, -0.22f, 0.225f, -0.06f, 0.23f, 0f, 0.2f, 0f, 0.17f, -0.2f, 0f, -0.36f), velvet, V(0f, 0f, 0.24f), Vector3.one);
                PrPart(end, PrStar, gold, V(0f, -0.2f, 0.45f), V(0.07f), E(-6f, 0f, 0f));
                var bell = PrBellModel(end, "#E3AE3D", false);
                bell.localPosition = V(0f, -0.55f, 0.24f);
                bell.localScale = V(0.15f);
            }
            var n = Params != null ? Params.pray : null;
            if (n == null) return;
            float t = p.PlanTime;
            float k = p.PlanPhaseNow == PlanPhase.Windup ? -0.3f * Kit.EaseOut(Mathf.Clamp01(t / Mathf.Max(0.03f, n.walkWind)))
                : p.PlanPhaseNow == PlanPhase.Active ? Mathf.Lerp(-0.3f, 1f, Kit.EaseOut(Mathf.Clamp01(t / Mathf.Max(0.03f, n.walkOut))))
                : 1f - Kit.EaseOut(Mathf.Clamp01(t / Mathf.Max(0.05f, n.walkBack)));
            Vector3 hand = PrAt(p, BodyId.HandR), way = p.PlanDir.sqrMagnitude > 0.1f ? p.PlanDir.normalized : p.Facing;
            var who = p.PlanTarget;
            float reach = n.walkReach;
            if (who != null && who.bodies != null)
            {
                Vector3 to = DrawnHead(who) - hand;
                reach = Mathf.Min(reach, to.magnitude);
                way = to.normalized;
            }
            float tip = Mathf.Lerp(0.9f, Mathf.Max(1.2f, reach - 0.35f), Mathf.Clamp01(k)) + Mathf.Min(0f, k) * 1.2f, back = 0.8f;
            b.walk.SetPositionAndRotation(hand, Quaternion.LookRotation(way, Vector3.up));
            var wood = b.walk.Find("wood");
            wood.localPosition = V(0f, 0f, -back);
            wood.localRotation = E(90f, 0f, 0f);
            wood.localScale = V(0.034f, Mathf.Max(0.1f, tip + back), 0.034f);
            var bag = b.walk.Find("end");
            bag.localPosition = V(0f, 0f, tip);
            bag.localRotation = Quaternion.Inverse(b.walk.rotation) * Quaternion.LookRotation(PrFlatWay(way, p.Facing), Vector3.up) * E(0f, 0f, 10f * Mathf.Sin(Clock * 30f));
        }

        static Vector3 PrFlatWay(Vector3 v, Vector3 or)
        {
            v.y = 0f;
            return v.sqrMagnitude > 0.01f ? v.normalized : or;
        }

        // ---------------------------------------------------------------- the wheel

        static readonly string[] prWedge = { "#E2453C", "#F6E3B4", "#3D8FE2", "#FFC93C", "#4FB35A", "#F6E3B4", "#9A5BD0", "#FF8A3D" };
        static readonly string[] prWheelRim = { "#B9763A", "#B9763A", "#D4DAE4", "#FFC93C" };
        static readonly string[] prWheelName = { "", "동 룰렛", "은 룰렛", "금 룰렛" };

        void PrWheel(PrLook l)
        {
            var t = l.t;
            var wedges = RagdollPawn.WedgesOf(t);
            int tier = Mathf.Clamp(Mathf.RoundToInt(t.size) % 10, 1, 3), N = wedges.Length;
            float part = 360f / N;
            var stand = PrGroup(l.root, "wheel");
            var disc = PrGroup(stand, "disc");
            const float R = 0.74f;
            var rim = PrM(prWheelRim[tier], 0.75f, 0.85f, 0.1f);
            var pie = PrMesh("wheel wedge " + N, () =>
            {
                var o = new List<Vector2> { Vector2.zero };
                for (int i = 0; i <= 6; i++)
                {
                    float a = (-0.5f + i / 6f) * part * Mathf.Deg2Rad;
                    o.Add(new Vector2(Mathf.Sin(a), Mathf.Cos(a)));
                }
                return CmExtrude(o.ToArray(), 0.06f, "wedge");
            });
            for (int i = 0; i < N; i++)
            {
                // (Wedge i stands i parts clockwise of the top, as it is looked at: along +Z.)
                var one = PrGroup(disc, "wedge", Vector3.zero, E(0f, 0f, -part * i));
                bool none = wedges[i] == 0;
                PrPart(one, pie, PrM(none ? "#3A3A44" : prWedge[i % prWedge.Length], 0.3f, 0f, 0.25f), Vector3.zero, V(R, R, 1f));
                var spot = PrGroup(one, "spot", V(0f, R * 0.66f, -0.1f));
                if (none)
                {
                    var word = new Text3D(spot, font, "꽝", Hex("#FF6A5A"), 0.2f);
                    word.root.localPosition = V(0f, 0f, -0.04f);
                    continue;
                }
                spot.localScale = V(0.62f);
                spot.localRotation = E(0f, 180f, 0f);
                try { PrIcon(wedges[i], spot); }
                catch (Exception ex) { FxFault("wheel icon " + wedges[i], ex); }
            }
            PrPart(disc, PrRing(0.07f), rim, Vector3.zero, V(R * 1.03f), E(90f, 0f, 0f));
            for (int i = 0; i < N; i++) PrPart(disc, PrBall, PrM("#FFF6D8", 0.6f, 0f, 1.2f), E(0f, 0f, part * (i + 0.5f)) * V(0f, R * 1.03f, -0.07f), V(0.04f), null, false);
            PrPart(disc, PrBall, rim, V(0f, 0f, -0.04f), V(0.13f, 0.13f, 0.08f));
            // The pointer at the top, and its name under it.
            var pin = PrGroup(stand, "pin", V(0f, R * 1.17f, -0.14f));
            PrPart(pin, PrCone, PrM("#E2453C", 0.6f, 0f, 0.6f), V(0f, 0.13f, 0f), V(0.1f, 0.3f, 0.06f), E(180f, 0f, 0f));
            var name = new Text3D(stand, font, prWheelName[tier], Hex(prWheelRim[tier]), 0.2f);
            name.root.localPosition = V(0f, -R * 1.25f, -0.1f);

            float total = Mathf.Max(0.5f, t.life), turn = 0f, was = 0f, nudge = 0f, down = 0f;
            bool first = true, fell = false;
            Vector3 at = Vector3.zero;
            l.step = dt =>
            {
                var who = t.owner;
                var cam = ViewCamera;
                if (who == null || who.bodies == null) return;
                float left = t.phase == 0 ? Mathf.Max(0f, t.life - t.age) : 0f, k = left / total;
                // Ends with the wedge it will stop on at the top; before that so many turns as time is left, slowing down.
                float want = part * t.count + 360f * 5f * k * k;
                if (first) { turn = want; was = want; first = false; }
                turn = Mathf.Lerp(turn, want, 1f - Mathf.Exp(-16f * dt));
                if (Mathf.FloorToInt(turn / part + 0.5f) != Mathf.FloorToInt(was / part + 0.5f))
                {
                    nudge = 1f;
                    PrSound(PrSnd.Tick, at, 0.45f, 1.1f + 0.3f * (1f - k), 30f);
                }
                was = turn;
                nudge = Mathf.MoveTowards(nudge, 0f, dt * 9f);
                Vector3 head = DrawnHead(who) + Vector3.up * (PrTop(who) + 1.05f);
                bool lost = t.phase == 1 && wedges[t.count % N] == 0;
                if (lost)
                {
                    // Nothing: it comes down on his head.
                    down += dt;
                    float f = Mathf.Clamp01((down - 0.2f) / 0.22f);
                    head += Vector3.down * (0.95f * f * f) + Vector3.up * (0.25f * Mathf.Sin(Mathf.Clamp01(down / 0.2f) * Mathf.PI));
                    if (f >= 1f && !fell)
                    {
                        fell = true;
                        PrSound(PrSnd.Bonk, head, 1f, 0.7f, 45f);
                        PrSound(PrSnd.Fail, head, 0.8f, 0.9f, 45f, 0.1f);
                        PrFlash(DrawnHead(who) + Vector3.up * 0.4f, 1.3f);
                        PrWord("꽝!!", DrawnHead(who) + Vector3.up * 1.3f, Vector3.up * 0.5f, Hex("#FF6A5A"), 0.6f, 1.2f, 0.2f, -8f);
                        PrBump(who);
                    }
                }
                at = head;
                float pop = Kit.EaseOutBack(Mathf.Clamp01(l.age / 0.28f)), shut = t.phase == 1 && !lost ? 1f - Mathf.Clamp01((t.age - 0.75f) / 0.25f) : lost ? 1f - Mathf.Clamp01((down - 0.8f) / 0.3f) : 1f;
                stand.position = head;
                if (cam != null) stand.rotation = Quaternion.LookRotation(cam.transform.forward, Vector3.up) * E(lost ? 70f * Mathf.Clamp01((down - 0.35f) / 0.12f) : 0f, 0f, fell ? 14f * Mathf.Sin(down * 22f) * Mathf.Exp(-3f * down) : 0f);
                float win = t.phase == 1 && !lost ? 1f + 0.16f * Mathf.Sin(Mathf.Clamp01(t.age / 0.4f) * Mathf.PI) : 1f;
                stand.localScale = V(Mathf.Max(0.01f, pop * shut * win));
                disc.localRotation = E(0f, 0f, turn);
                pin.localRotation = E(0f, 0f, -28f * nudge);
            };
            l.leave = gone => false;
        }

        void PrWheelFx(SkillFxEvent e)
        {
            int extra = Mathf.RoundToInt(e.normal.x);
            var who = e.by;
            if (extra == RagdollPawn.WheelJolt)
            {
                PrSound(PrSnd.Lock, e.at, 0.9f, 1.2f, 40f);
                PrSound(PrSnd.Bonk, e.at, 0.6f, 1.3f, 40f);
                PrWord("덜컹!", e.at + Vector3.up * 2.5f, Vector3.up * 0.5f, Hex("#FFFFFF"), 0.4f, 0.8f, 0.2f, Random.Range(-12f, 12f));
                Shake(0.05f * PrNear(e.at, 12f), 0.16f);
                return;
            }
            if (extra != RagdollPawn.WheelWon || who == null) return;   // (nothing: the wheel itself falls, PrWheel)
            var t = who.WheelOut;
            if (t == null) return;
            var wedges = RagdollPawn.WedgesOf(t);
            int id = wedges[t.count % wedges.Length];
            if (id != 0) PrDrawn(e, id);
        }

        // ---------------------------------------------------------------- 화형

        void PrStake(PrLook l)
        {
            var t = l.t;
            Transform pile = null, ropes = null;
            var fires = new List<Transform>();
            var tail = new List<Transform>();
            Vector3 place = t.at;
            float lit = 0f, cry = 0f, smoke = 0f, since = 0f;
            int said = 0;
            byte was = t.phase;
            string[] hot = { "앗뜨뜨뜨뜨!", "물! 물 어디 있어!", "엉덩이! 내 엉덩이!", "앗뜨! 앗뜨!" };

            void Pile()
            {
                place = Kit.FloorUnder(t.at + Vector3.up * 0.6f, 4f);
                pile = PrGroup(l.root, "pile", place, Quaternion.LookRotation(t.dir.sqrMagnitude > 0.1f ? t.dir : Vector3.forward, Vector3.up));
                var bark = PrM("#7A4B2A", 0.25f);
                var cut = PrM("#D9AE74", 0.2f);
                // Three crossed layers of logs, and the post behind him.
                for (int y = 0; y < 3; y++)
                    for (int i = 0; i < 4; i++)
                    {
                        var log = PrGroup(pile, "log", V(0f, 0.12f + 0.21f * y, 0f), E(0f, y * 90f + 8f * Mathf.Sin(i * 2.3f + y), 0f));
                        PrPart(log, PrDrum, bark, V((i - 1.5f) * 0.36f, 0f, -0.78f), V(0.115f, 1.56f, 0.115f), E(90f, 0f, 0f));
                        foreach (float z in new[] { -0.785f, 0.785f }) PrPart(log, PrBall, cut, V((i - 1.5f) * 0.36f, 0f, z), V(0.1f, 0.1f, 0.012f), null, false);
                    }
                PrPart(pile, PrDrum, bark, V(0f, 0.5f, -0.34f), V(0.085f, 2.1f, 0.085f));
                for (int i = 0; i < 9; i++)
                {
                    float a = i * 40f * Mathf.Deg2Rad;
                    fires.Add(PrFlame(pile, V(Mathf.Cos(a) * (0.62f + 0.2f * (i % 2)), 0.1f + 0.22f * (i % 3), Mathf.Sin(a) * (0.62f + 0.2f * (i % 2))), 0.01f));
                }
            }

            l.step = dt =>
            {
                var v = t.target;
                if (v == null || v.bodies == null) return;
                if (t.phase != was)
                {
                    was = t.phase;
                    since = 0f;
                }
                since += dt;
                if (t.phase == 1)
                {
                    if (pile == null) Pile();
                    float up = Kit.EaseOutBack(Mathf.Clamp01(since / 0.32f));
                    pile.position = place + Vector3.down * (0.8f * (1f - up));
                    lit = Mathf.Clamp01((since - 0.45f) / Mathf.Max(0.3f, t.life - 0.6f));
                    if (ropes == null)
                    {
                        ropes = PrGroup(l.root, "ropes");
                        for (int i = 0; i < 4; i++) PrPart(ropes, PrRing(0.12f), PrM("#D8B06A", 0.3f), V(0f, -0.16f + 0.13f * i, 0f), V(0.3f + 0.02f * (i % 2)), E(6f * (i % 2 == 0 ? 1f : -1f), 0f, 0f), false);
                    }
                    ropes.SetPositionAndRotation(PrAt(v, BodyId.Chest) - v.Facing * 0.06f, PrTurn(v, BodyId.Chest));
                }
                else if (ropes != null) { Destroy(ropes.gameObject); ropes = null; }
                if (pile != null)
                {
                    float big = t.phase == 1 ? 1f + 4.5f * lit : 5.5f * Mathf.Clamp01((3.2f - since) / 1.2f);
                    foreach (var f in fires) { f.localScale = V(Mathf.Max(0.01f, big)); PrFlicker(f); }
                    if (t.phase == 2 && since > 3.4f) { Destroy(pile.gameObject); pile = null; fires.Clear(); }
                }
                if (t.phase != 2) return;
                // The fire on his behind goes with him, and the smoke stays.
                Vector3 seat = PrAt(v, BodyId.Hips), face = v.Facing, hipUp = PrTurn(v, BodyId.Hips) * Vector3.up;
                while (tail.Count < 4) tail.Add(PrFlame(l.root, seat, 0.01f));
                for (int i = 0; i < tail.Count; i++)
                {
                    Vector3 side = Vector3.Cross(hipUp, face) * ((i - 1.5f) * 0.1f);
                    tail[i].position = seat - face * (0.24f + 0.05f * (i % 2)) - hipUp * 0.06f + side;
                    tail[i].localScale = V(Mathf.Max(0.01f, (3.1f + 0.7f * Mathf.Sin(Clock * 17f + i * 2f)) * Mathf.Clamp01(since / 0.15f) * Mathf.Clamp01(t.Left / 0.4f + 0.25f)));
                    PrFlicker(tail[i]);
                }
                smoke -= dt;
                if (smoke <= 0f)
                {
                    smoke = 0.07f;
                    PrBitAt(PrBall, PrM("#A8A4AE", 0.05f), seat - face * 0.35f + Random.insideUnitSphere * 0.08f, Vector3.up * 1.5f + Random.insideUnitSphere * 0.35f, V(Random.Range(0.04f, 0.08f)), 0.7f, -0.8f, 0.8f, 40f).grow = 1.1f;
                    PrBitAt(PrStar, PrM("#FF9A2E", 0.4f, 0f, 2.2f), seat - face * 0.3f, -face * 1.5f + Random.insideUnitSphere * 1.6f + Vector3.up * 1.6f, V(0.035f), 0.5f, 3f, 0f, 500f);
                }
                cry -= dt;
                if (cry <= 0f)
                {
                    cry = 1.35f;
                    SayBubble(v, hot[said++ % hot.Length], 1.15f, 0.25f);
                    if (said % 2 == 1) PrSound(PrSnd.Scream, DrawnHead(v), 0.5f, Random.Range(1.25f, 1.5f), 40f);
                }
            };
            l.leave = gone =>
            {
                foreach (var f in tail) if (f != null) f.localScale = V(0.001f);
                if (ropes != null) { Destroy(ropes.gameObject); ropes = null; }
                if (pile != null) foreach (var f in fires) f.localScale = V(Mathf.Max(0.001f, 5f * (1f - gone)));
                return pile != null && gone < 1f;
            };
        }

        void PrStakeFx(SkillFxEvent e)
        {
            var who = e.target;
            switch (Mathf.RoundToInt(e.normal.x))
            {
                case 0:
                    PrSound(PrSnd.Thud, e.at, 0.9f, 0.8f, 45f);
                    PrSound(PrSnd.Snap, e.at, 0.7f, 0.8f, 45f, 0.12f);
                    RealPuff(e.at + Vector3.up * 0.15f, CmDust, 12, 1.1f, 0.4f, 0.5f);
                    PrWord("화형!", e.at + Vector3.up * 3f, Vector3.up * 0.35f, Hex("#FF7A2E"), 0.55f, 1.5f, 0.1f);
                    if (who != null) SayBubble(who, "저 아닌데요?!", 1.5f, 0.25f);
                    break;
                case 1:
                    // Up he goes.
                    PrSound(PrSnd.Boom, e.at, 0.8f, 1.35f, 55f);
                    PrSound(PrSnd.Scream, e.at, 0.9f, 1.15f, 55f);
                    PrFlash(e.at, 2f);
                    PrWord("화르륵!", e.at + Vector3.up * 1.2f, Vector3.up * 1.2f, Hex("#FFB02E"), 0.5f, 1f, 0.3f, 8f);
                    for (int i = 0; i < 26; i++) PrBitAt(PrStar, PrM(i % 2 == 0 ? "#FF7A2E" : "#FFD23F", 0.4f, 0f, 2.2f), e.at, Random.onUnitSphere * 3.4f + Vector3.up * 3f, V(0.07f), 0.9f, 6f);
                    Shake(0.09f * PrNear(e.at, 24f), 0.25f);
                    break;
                case 2:
                    PrSound(PrSnd.Pop, e.at, 0.8f, 0.8f, 40f);
                    PrFlash(e.at, 1f);
                    PrWord("옮겨붙었다!", e.at + Vector3.up * 1.2f, Vector3.up * 0.6f, Hex("#FF7A2E"), 0.36f, 1f);
                    break;
                default:
                    // Out: in the water with a hiss, else with a last puff.
                    PrSound(PrSnd.Swish, e.at, 0.8f, 0.5f, 35f);
                    bool wet = Mathf.RoundToInt(e.normal.x) == 4;
                    for (int i = 0; i < 12; i++) PrBitAt(PrBall, PrM(wet ? "#F2F6FA" : "#5B5B62", 0.05f), e.at + Random.insideUnitSphere * 0.3f, Vector3.up * 1.6f + Random.insideUnitSphere, V(0.12f), 1.2f, -0.6f, 1f, 40f).grow = 1.8f;
                    PrWord(wet ? "치이익~" : "푸쉬쉬…", e.at + Vector3.up * 1f, Vector3.up * 0.5f, Color.white, 0.36f, 1.1f);
                    break;
            }
        }

        // ---------------------------------------------------------------- 파문

        /// <summary>The great foot: bare, in a gold sandal; the sole at 0, the toes along +Z, about 1.6 long.</summary>
        Transform PrFootModel(Transform parent)
        {
            var foot = PrGroup(parent, "foot");
            var skin = PrM("#F1C6A0", 0.3f);
            var gold = PrM("#E3AE3D", 0.78f, 0.9f);
            PrPart(foot, PrBall, skin, V(0f, 0.2f, 0f), V(0.33f, 0.2f, 0.72f));
            PrPart(foot, PrBall, skin, V(0f, 0.3f, -0.38f), V(0.28f, 0.3f, 0.32f));
            PrPart(foot, PrDrum, skin, V(0f, 0.3f, -0.42f), V(0.21f, 2.6f, 0.21f));
            for (int i = 0; i < 5; i++) PrPart(foot, PrBall, skin, V(-0.24f + 0.12f * i, 0.14f, 0.7f - 0.035f * i * i * 0.6f), V(i == 0 ? 0.1f : 0.066f, 0.09f, 0.11f));
            PrPart(foot, PrBox(0.7f, 0.07f, 1.6f, 0.03f), PrM("#7A4B2A", 0.3f), V(0f, 0f, 0.03f), Vector3.one);
            foreach (float z in new[] { 0.3f, 0f }) PrPart(foot, PrRing(0.16f), gold, V(0f, 0.18f, z), V(0.33f, 0.3f, 0.23f), E(90f, 0f, 0f));
            PrPart(foot, PrRing(0.14f), gold, V(0f, 0.72f, -0.42f), V(0.23f));
            // The hem of a white robe with a gold border, where the leg goes up into the light.
            PrPart(foot, PrLathe("robe hem", 26, 0.42f, 1.5f, 0.5f, 1.5f, 0.52f, 1.62f, 0.4f, 3.2f), PrM("#FFFDF4", 0.2f, 0f, 0.35f), V(0f, 0f, -0.42f), Vector3.one);
            PrPart(foot, PrRing(0.08f), gold, V(0f, 1.52f, -0.42f), V(0.5f));
            return foot;
        }

        void PrBan(PrLook l)
        {
            var t = l.t;
            var bell = PrBellModel(l.root);
            var beam = PrGroup(l.root, "beam");
            for (int k = 0; k < 3; k++) PrPart(beam, PrStand, PrLight("#C9B6FF", 0.35f, texBeam), Vector3.zero, V(2.6f, 9f, 1f), E(0f, k * 60f, 0f), false);
            Transform foot = null, stamp = null, cloud = null;
            float swing = 0f, since = 0f, drip = 0f, sad = 1.5f;
            Vector3 struck = t.at;
            int tolls = 0, said = 0;
            byte was = 0;
            l.step = dt =>
            {
                var v = t.target;
                if (v == null || v.bodies == null) return;
                if (t.phase != was) { was = t.phase; since = 0f; }
                since += dt;
                Vector3 head = DrawnHead(v), up = HeadUp(v);
                if (t.count != tolls) { tolls = t.count; swing = 1f; }
                swing = Mathf.MoveTowards(swing, 0f, dt * 0.9f);
                bool toll = t.phase == 0;
                bell.gameObject.SetActive(toll);
                beam.gameObject.SetActive(toll);
                if (toll)
                {
                    float come = Kit.EaseOutBack(Mathf.Clamp01(l.age / 0.35f));
                    bell.SetPositionAndRotation(head + Vector3.up * (1.95f + 2f * (1f - come)), Quaternion.LookRotation(PrFlatWay(t.dir, v.Facing), Vector3.up) * E(0f, 0f, 34f * swing * Mathf.Sin(Clock * 9f)));
                    bell.localScale = V(0.95f * Mathf.Max(0.01f, come));
                    beam.position = PrFeet(v);
                    return;
                }
                if (t.phase == 1 || since < 0.55f && t.phase == 2)
                {
                    // The foot out of the sky: drawn back behind him, and through.
                    if (foot == null) { foot = PrFootModel(l.root); foot.localScale = V(1.5f); }
                    Vector3 way = PrFlatWay(t.dir, v.Facing);
                    float k = t.phase == 1 ? Mathf.Clamp01(since / Mathf.Max(0.1f, t.life)) : 1f, through = t.phase == 2 ? Mathf.Clamp01(since / 0.5f) : 0f;
                    float back = Mathf.Lerp(3.4f, 0.9f, k * k) - 1.6f * Kit.EaseOut(through);
                    if (t.phase == 1) struck = PrAt(v, BodyId.Hips);
                    foot.SetPositionAndRotation(struck - way * back + Vector3.up * (Mathf.Lerp(2.2f, -0.35f, k) + 2.4f * through), Quaternion.LookRotation(way, Vector3.up) * E(Mathf.Lerp(34f, -28f, k) - 34f * through, 0f, 0f));
                }
                else if (foot != null) { Destroy(foot.gameObject); foot = null; }
                if (t.phase != 2) return;
                if (stamp == null)
                {
                    // Stamped on his forehead, and a cloud of his own to go with it.
                    stamp = PrGroup(l.root, "stamp");
                    PrPart(stamp, PrBox(0.46f, 0.25f, 0.02f, 0.01f), PrM("#C4161C", 0.3f, 0f, 0.35f), Vector3.zero, Vector3.one, null, false);
                    PrPart(stamp, PrBox(0.42f, 0.21f, 0.022f, 0.008f), PrM("#FFF3E2", 0.2f, 0f, 0.25f), V(0f, 0f, -0.002f), Vector3.one, null, false);
                    var word = new Text3D(stamp, font, "파문", Hex("#D8191F"), 0.17f, true);
                    word.root.localPosition = V(0f, 0f, -0.03f);
                    cloud = PrGroup(l.root, "cloud");
                    for (int i = 0; i < 5; i++) PrPart(cloud, PrBall, PrM(i % 2 == 0 ? "#6E6A7C" : "#807C90", 0.1f), V((i - 2) * 0.17f, 0.05f * Mathf.Sin(i * 1.9f), 0.06f * Mathf.Cos(i * 2.4f)), V(0.2f, 0.15f, 0.17f));
                }
                Vector3 f = Vector3.ProjectOnPlane(v.Facing, up).normalized;
                if (f.sqrMagnitude < 0.5f) f = v.Facing;
                float hit = Kit.EaseOutBack(Mathf.Clamp01(since / 0.2f));
                stamp.SetPositionAndRotation(head + f * 0.27f + up * 0.13f, Quaternion.LookRotation(-f, up) * E(0f, 0f, 9f));
                stamp.localScale = V(Mathf.Lerp(3f, 1f, hit));
                cloud.position = Vector3.Lerp(cloud.position == Vector3.zero ? head : cloud.position, head + Vector3.up * (PrTop(v) + 0.55f), 1f - Mathf.Exp(-9f * dt));
                cloud.localScale = V(Mathf.Clamp01(since / 0.4f) * Mathf.Clamp01(t.Left / 0.4f) + 0.01f);
                drip -= dt;
                if (drip <= 0f)
                {
                    drip = 0.06f;
                    PrBitAt(PrBall, PrM("#7FC4FF", 0.9f, 0f, 0.2f), cloud.position + V(Random.Range(-0.36f, 0.36f), -0.12f, Random.Range(-0.1f, 0.1f)), Vector3.down * 2.5f, V(0.013f, 0.04f, 0.013f), 0.4f, 8f, 0f, 0f);
                }
                sad -= dt;
                if (sad <= 0f && v.State == PawnState.Active)
                {
                    sad = 3.4f;
                    SayBubble(v, prLonely[said++ % prLonely.Length], 1.4f, 0.22f);
                }
            };
            l.leave = gone => false;
        }

        void PrBanFx(SkillFxEvent e)
        {
            int extra = Mathf.RoundToInt(e.normal.x);
            var who = e.target;
            if (extra <= 2)
            {
                // One toll after another, a word with each.
                PrSound(PrSnd.Bell, e.at, 0.8f, 0.72f, 90f);
                PrAirRing(e.at + Vector3.up * 1.9f, 0.5f, 3.2f, "#D9C8FF", 0.5f);
                PrWord(extra == 0 ? "파!" : extra == 1 ? "문!" : "선고!!", e.at + Vector3.up * (0.95f + 0.1f * extra), Vector3.up * 0.3f, Hex("#FF4A3C"), extra == 2 ? 0.62f : 0.5f, 0.85f, 0.25f, extra == 1 ? 8f : -8f);
                if (extra == 0 && who != null) SayBubble(who, "네? 저요?", 1.3f, 0.24f);
                return;
            }
            if (extra == 3)
            {
                PrSound(PrSnd.Boom, e.at, 1f, 1.2f, 60f);
                PrSound(PrSnd.Slap, e.at, 1f, 0.7f, 60f);
                PrSound(PrSnd.Scream, e.at, 0.8f, 1.1f, 60f, 0.05f);
                PrFlash(e.at, 2.2f);
                PrWord("뻥!!", e.at + Vector3.up * 1f, Vector3.up * 0.9f, Hex("#FFD23F"), 0.8f, 1f, 0.35f, 10f);
                if (who != null) { CmSmack(who, e.at, e.dir, CmDust, 1.6f); CmStreak(who, CmDust, 1f); }
                Shake(0.14f * PrNear(e.at, 26f), 0.3f);
                return;
            }
            PrSound(PrSnd.Bonk, e.at, 0.7f, 1.2f, 40f);
            PrSound(PrSnd.Pop, e.at, 0.6f, 0.8f, 40f);
            PrFlash(e.at - e.dir * 0.4f, 0.8f);
            if (who != null) SayBubble(who, prShun[Random.Range(0, prShun.Length)], 1.3f, 0.25f);
        }

        // ---------------------------------------------------------------- where it will come down

        Transform prSpot;
        int prSpotOf;

        /// <summary>For the bell, the choir and the gate, on the screen of the one who chooses: the thing itself hanging in the air over the place
        /// under his mouse, a beam down from it, and on the floor what it will reach.</summary>
        void PrPlaceMark(RagdollPawn me, float dt)
        {
            int id = me != null && me.PlanPhaseNow == PlanPhase.Aim && RagdollPawn.Placed(me.PrayerInUse) ? me.PrayerInUse : 0;
            if (id != prSpotOf)
            {
                if (prSpot != null) Destroy(prSpot.gameObject);
                prSpot = null;
                prSpotOf = id;
                if (id == 0) return;
                var n = Params != null ? Params.pray : null;
                prSpot = PrGroup(prRoot, "Place", me.PlanPoint);
                var glow = PrLight("#FFC93A", 1.5f, texRing);
                var hang = PrGroup(prSpot, "hang", V(0f, 3.4f, 0f));
                try { PrIcon(id, hang); }
                catch (Exception ex) { FxFault("place icon", ex); }
                hang.localScale = V(id == PawnRushSkillIds.ChurchGate ? 4.6f : 5.4f);
                PrPart(prSpot, PrDrum, PrLight("#FFE08A", 0.55f), Vector3.zero, V(0.05f, 3f, 0.05f), null, false);
                if (id == PawnRushSkillIds.ChurchGate)
                    PrPart(prSpot, PrBox(n != null ? n.gateWide : 9f, 0.06f, 0.6f, 0.02f), PrM("#FFC93A", 0.4f, 0f, 1.4f), V(0f, 0.06f, 0f), Vector3.one, null, false);
                else
                {
                    float r = id == PawnRushSkillIds.Choir ? n != null ? n.choirRadius : 8f : n != null ? n.bellRadius : 1.7f;
                    PrPart(prSpot, PrFlat, glow, V(0f, 0.07f, 0f), V(r * 2f), null, false);
                    PrPart(prSpot, PrFlat, PrLight("#FFC93A", 0.3f, texSoft), V(0f, 0.06f, 0f), V(r * 2.2f), null, false);
                }
                var way = PrGroup(prSpot, "way");
                if (id == PawnRushSkillIds.GreatBell)
                    for (int i = 0; i < 6; i++) PrPart(way, PrPlate("sky way", 0.05f, -0.42f, -0.26f, 0.42f, -0.26f, 0f, 0.4f), PrM("#FF5A3C", 0.5f, 0f, 1.3f), Vector3.zero, V(1.5f), E(90f, 180f, 0f), false);
            }
            if (prSpot == null) return;
            prSpot.position = Vector3.Lerp(prSpot.position, me.PlanPoint, 1f - Mathf.Exp(-22f * dt));
            prSpot.rotation = Quaternion.LookRotation(PrFlatWay(me.PlanDir, Vector3.forward), Vector3.up);
            var up = prSpot.Find("hang");
            up.localPosition = V(0f, 3.4f + 0.18f * Mathf.Sin(Clock * 4f), 0f);
            up.localRotation = E(0f, id == PawnRushSkillIds.ChurchGate ? 0f : Clock * 50f, 0f);
            var rows = prSpot.Find("way");
            float run = Mathf.Repeat(Clock * 1.6f, 1f);
            for (int i = 0; i < rows.childCount; i++)
            {
                rows.GetChild(i).localPosition = V(0f, 0.08f, -2.4f - (i + run) * 1.35f);
                rows.GetChild(i).localScale = V(1.5f * Mathf.Max(0.01f, Mathf.Clamp01(Mathf.Min(i + run, 6f - i - run))));
            }
        }

        // ---------------------------------------------------------------- their small models

        bool PrIconCoins(int id, Transform to)
        {
            switch (id)
            {
                case PawnRushSkillIds.Stake:
                    for (int i = 0; i < 3; i++) PrPart(to, PrDrum, PrM("#7A4B2A", 0.25f), E(0f, i * 60f, 0f) * V(0f, -0.13f, -0.19f), V(0.035f, 0.38f, 0.035f), E(0f, i * 60f, 0f) * E(90f, 0f, 0f));
                    PrPart(to, PrDrum, PrM("#7A4B2A", 0.25f), V(0f, -0.13f, 0f), V(0.03f, 0.36f, 0.03f));
                    foreach (var (x, s) in new[] { (-0.1f, 1.3f), (0f, 2f), (0.1f, 1.4f) }) PrFlame(to, V(x, -0.11f, 0.05f), s);
                    return true;
                case PawnRushSkillIds.Ban:
                {
                    var f = PrFootModel(to);
                    f.localScale = V(0.22f);
                    f.localPosition = V(0f, -0.16f, 0f);
                    f.localRotation = E(0f, 90f, 0f);
                    return true;
                }
                case PawnRushSkillIds.TitheWalk:
                {
                    var g = PrGroup(to, "alms", V(0.06f, 0.09f, 0f), E(0f, 0f, 0f));
                    PrPart(g, PrDrum, PrM("#8A5A2E", 0.45f), V(-0.08f, 0f, 0f), V(0.014f, 0.34f, 0.014f), E(0f, 0f, 118f));
                    PrPart(g, PrRing(0.12f), PrM("#E3AE3D", 0.78f, 0.9f), Vector3.zero, V(0.1f));
                    PrPart(g, PrLathe("alms", 22, 0f, -0.46f, 0.06f, -0.45f, 0.15f, -0.36f, 0.2f, -0.22f, 0.225f, -0.06f, 0.23f, 0f, 0.2f, 0f, 0.17f, -0.2f, 0f, -0.36f), PrM("#A01E3C", 0.15f), Vector3.zero, V(0.46f, 0.6f, 0.46f));
                    foreach (int s in new[] { -1, 1 }) PrPart(g, PrStar, PrM("#E3AE3D", 0.78f, 0.9f), V(0f, -0.11f, 0.1f * s), V(0.034f));
                    for (int i = 0; i < 3; i++) PrPart(g, PrDrum, PrM("#FFC93C", 0.82f, 0.85f, 0.25f), V(0.04f * (i - 1), 0.05f + 0.05f * (i % 2), 0f), V(0.04f, 0.01f, 0.04f), E(80f, i * 50f, 0f));
                    return true;
                }
                case PawnRushSkillIds.Roulette:
                {
                    var pie = PrMesh("icon wedge", () =>
                    {
                        var o = new List<Vector2> { Vector2.zero };
                        for (int i = 0; i <= 6; i++) { float a = (-0.5f + i / 6f) * 45f * Mathf.Deg2Rad; o.Add(new Vector2(Mathf.Sin(a), Mathf.Cos(a))); }
                        return CmExtrude(o.ToArray(), 0.05f, "wedge");
                    });
                    for (int i = 0; i < 8; i++) PrPart(to, pie, PrM(prWedge[i], 0.3f, 0f, 0.2f), V(0f, -0.02f, 0f), V(0.17f, 0.17f, 1f), E(0f, 0f, -45f * i));
                    PrPart(to, PrRing(0.1f), PrM("#FFC93C", 0.8f, 0.85f, 0.1f), V(0f, -0.02f, 0f), V(0.178f), E(90f, 0f, 0f));
                    PrPart(to, PrBall, PrM("#FFC93C", 0.8f, 0.85f, 0.1f), V(0f, -0.02f, 0f), V(0.04f));
                    foreach (int s in new[] { -1, 1 }) PrPart(to, PrCone, PrM("#E2453C", 0.6f, 0f, 0.6f), V(0f, 0.23f, 0.03f * s), V(0.035f, 0.09f, 0.02f), E(180f, 0f, 0f));
                    return true;
                }
            }
            return false;
        }
    }
}
