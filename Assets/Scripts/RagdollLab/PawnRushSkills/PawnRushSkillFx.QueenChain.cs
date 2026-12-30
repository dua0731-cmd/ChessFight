using System;
using System.Collections.Generic;
using ChessFight.Game;
using ChessFight.Network;
using UnityEngine;
using Random = UnityEngine.Random;
using C = ChessFight.RagdollLab.QueenChainTuning;
using Kit = ChessFight.RagdollLab.SkillInkKit;
using M = ChessFight.RagdollLab.QueenBladeFx;
using T = ChessFight.RagdollLab.QueenBladeTuning;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// R1252, the third plan of the queen's combo (QueenChainTuning) as every PC sees it: a light prototype (dy 2026-12-31 06:12, "이펙트까지 끝까지 해서
    /// 다 만들 게 아니라 가벼운 프로토타입으로"). Her poses, her sword, the names called; of effects only a mark on the floor where it will strike, the
    /// ring that runs out from the blow, dust, the jolt. All the rest waits until dy has picked.
    /// </summary>
    public partial class PawnRushSkillFx
    {
        Material matQcFlat;

        /// <summary>A mark on the floor. It is there as long as <paramref name="on"/> says so, and gone 0.12 s after.</summary>
        void QcMark(Material m, Func<Vector3> at, Quaternion turn, Vector2 size, Color c, float strength, Func<bool> on)
        {
            float k = 0f;
            Add(new Shape(root, "Queen's mark", meshQuad, m)
            {
                life = 6f, rotation = turn * Quaternion.Euler(90f, 0f, 0f), scale = new Vector3(size.x, size.y, 1f), color = c,
                animate = (s, u) =>
                {
                    bool stays = on();
                    k = Mathf.MoveTowards(k, stays ? 1f : 0f, Dt / (stays ? 0.10f : 0.12f));
                    if (!stays && k <= 0f) s.life = 0f;
                    if (stays) s.at = at() + Vector3.up * 0.05f;
                    s.bright = strength * k * (0.82f + 0.18f * Mathf.Sin(Clock * 22f));
                    s.paint = 0.75f * k;
                },
            });
        }

        /// <summary>The blow running out over the floor as far as it reaches.</summary>
        void QcWave(Vector3 floor, float radius, Color c, float bright)
        {
            float run = radius / C.Wave, life = run + 0.32f;
            Add(new Shape(root, "Queen's wave", meshQuad, matRing)
            {
                life = life, at = floor + Vector3.up * 0.07f, rotation = Quaternion.Euler(90f, 0f, 0f), color = c, paint = 0.6f,
                animate = (s, u) =>
                {
                    float t = u * life;
                    s.scale = Vector3.one * (2f * radius * Mathf.Lerp(0.12f, 1f, Mathf.Clamp01(t / run)) + 0.8f * Mathf.Clamp01((t - run) / 0.32f));
                    s.bright = bright * (1f - Mathf.Clamp01((t - run * 0.7f) / (life - run * 0.7f)));
                },
            });
        }

        /// <summary>The mark a move like that gets, slammed onto the picture.</summary>
        void QcBang(string word, Vector3 at, Color color, float height, float life)
        {
            if (font == null || kit == null || hush) return;
            var text = new Text3D(root, font, word, color, height);
            var f = kit.Run(life, (fx, d) =>
            {
                var cam = ViewCamera;
                float size = Mathf.Lerp(2.4f, 1f, Kit.EaseOut(Mathf.Clamp01(fx.age / 0.09f))), gone = Mathf.Clamp01((fx.age / life - 0.72f) / 0.28f);
                text.Place(at + Vector3.up * (0.3f * fx.age / life), cam, size * (1f - 0.6f * gone), 1f - gone);
                if (cam != null) text.root.rotation = cam.transform.rotation * Quaternion.Euler(0f, 0f, 8f);
                return true;
            });
            f.end = () => text.Destroy();
        }

        void QcSay(int step) => QbPlay("QueenBladeSfx/QcName" + step, 1f, 1f, 0f);

        static readonly string[][] QcCries =
        {
            new[] { "으아아악~!", "뭐, 뭐야~?!", "비켜어~!" },
            new[] { "떴다아~?!", "엄마야~!", "발이 안 닿아~!" },
            new[] { "박치기~!", "아야~!", "너 왜 여기 있어~?!" },
            new[] { "나 왜 날아~!!", "다음 판에 보자~!", "졌습니다~!" },
        };

        void QcCry(RagdollPawn who, int step, int n, float delay)
        {
            if (who == null || kit == null || hush || NoWords || Mathf.Abs(Clock + delay - qbCriedAt) < 0.22f) return;
            qbCriedAt = Clock + delay;
            var words = QcCries[Mathf.Clamp(step - 1, 0, QcCries.Length - 1)];
            string word = Loc.T(words[Mathf.Abs(n) % words.Length]);
            kit.Run(Mathf.Max(0.01f, delay), (fx, d) => true).end = () =>
            {
                if (who != null && kit != null) SayBubble(who, word, 0.95f, 0.24f);
            };
        }

        // ---------------------------------------------------------------- the moments

        void QcMoment(QbLook a, SkillFxEvent e)
        {
            int step = M.ChainStep(e.count), part = M.ChainPart(e.count);
            Color gold = QueenGoldOf(a.by), light = QueenLightOf(a.by);
            if (part == 3)
            {
                if (e.target == null) return;
                int n = a.stage.cuts++;
                QbPing(e.at, light, 1.5f, 0.16f, 2f);
                QbSoundAt("QbPin", e.at, 0.85f, 0.86f + 0.08f * (n % 5));
                QcCry(e.target, step, n, 0.08f + 0.05f * (n % 3));
                return;
            }
            if (part == 4)
            {
                if (e.size < 0.5f) return;
                Vector3 mid = e.at + Vector3.up * 0.9f;
                QbPing(mid, light, 3f, 0.2f, 2.6f);
                RealThud(e.at, 1.6f, 4, 0.4f, 4);
                QbSoundAt("QbSet", mid, 1f, 1.25f);
                QbSoundAt("QbPin", mid, 1f, 0.7f);
                Shake(0.30f, 0.16f);
                HitStop(2f * Frame);
                return;
            }
            QbTurnTo(a, e);
            a.missed = false;
            a.stuck = false;
            a.heavy = false;
            int code = e.count;
            var by = a.by;
            bool Now() => a.live && a.what == code && a.overAt < 0f;
            Quaternion way = Quaternion.LookRotation(a.dir);
            if (matQcFlat == null) matQcFlat = Glow(texQbPlain, opacity: 0.45f);
            switch (code - M.Chain)
            {
                case 10:
                    a.overAt = -1f;
                    a.drawn = 0f;
                    a.far = C.DashFar;
                    QbStart(a);
                    QcSay(1);
                    QbSound("QbGlint", by, 0.9f, 1.15f);
                    Vector3 lane = e.at + a.dir * ((C.DashFar + C.DashFront) * 0.5f);
                    QcMark(matQcFlat, () => lane, way, new Vector2(2f * C.DashHalf, C.DashFar + C.DashFront), gold, 0.75f, Now);
                    break;
                case 11:
                    Vector3 mid = e.at + a.dir * ((a.far + C.DashFront) * 0.5f);
                    QcMark(matQcFlat, () => mid, way, new Vector2(2f * C.DashHalf, a.far + C.DashFront), light, 0.9f, () => Now() && Clock - a.at < 0.13f);
                    RealDustRing(e.at, 4, 1.8f, 0.4f);
                    RealThud(e.at + a.dir * a.far, 2.2f, 4, 0.45f, 5);
                    QbSound("QbFlash", by, 1f);
                    QbSound("QbOrder", by, 1f, 0.8f);
                    Shake(0.42f, 0.24f);
                    break;
                case 20:
                    QcSay(2);
                    QbSound("QbLift", by, 0.5f, 1.8f);
                    QcMark(matRing, () => by.PlanPoint, Quaternion.identity, Vector2.one * (2f * C.SlamRound), gold, 0.9f, () => a.live && a.overAt < 0f && (a.what == code || a.what == code + 1));
                    QcMark(matRing, () => by.PlanPoint, Quaternion.identity, Vector2.one * 1.8f, light, 1.4f, () => a.live && a.overAt < 0f && (a.what == code || a.what == code + 1));
                    break;
                case 21:
                    RealThud(e.at, 1.6f, 4, 0.4f, 3);
                    QbSound("QbUp", by, 0.9f, 1.25f);
                    Shake(0.16f, 0.14f);
                    break;
                case 22:
                    QcWave(e.at, C.SlamRound, light, 1.1f);
                    QcWave(e.at, C.SlamRound * 0.55f, gold, 1.0f);
                    RealThud(e.at, 4.6f, 7, 0.8f, 14);
                    QcBang("!!", e.at + Vector3.up * 4.1f, new Color(0.10f, 0.70f, 0.66f), 1.9f, 0.9f);
                    QbSoundAt("QbCrash", e.at, 1f);
                    QbSoundAt("QbTok", e.at, 1f, 0.55f);
                    Shake(0.85f, 0.42f);
                    // (Not before she is seen to be down: it holds her as she is drawn.)
                    kit.Run(0.06f, (fx, d) => true).end = () => HitStop(3f * Frame);
                    break;
                case 30:
                    QcSay(3);
                    QbSound("QbImage", by, 0.9f, 0.9f);
                    QbSound("QbImage", by, 0.9f, 1.2f, 0.09f);
                    QcTwins(a, e.at, Vector3.Cross(Vector3.up, a.dir), code);
                    Vector3 across = e.at;
                    QcMark(matQcFlat, () => across, way, new Vector2(2f * C.MeetSide, 2f * C.MeetDeep), gold, 0.55f, Now);
                    break;
                case 31:
                    a.meetLow = e.normal.x;
                    a.meetHigh = e.normal.z;
                    QbSound("QbEight", by, 1f);
                    Shake(0.36f, 0.22f);
                    break;
                case 40:
                    QcSay(4);
                    QbSound("QbSky", by, 1f, 1.5f);
                    QcMark(matRing, () => e.at, Quaternion.identity, Vector2.one * (2f * C.MateRound), gold, 0.9f, () => a.live && a.overAt < 0f && (a.what == code || a.what == code + 1));
                    break;
                case 41:
                    QbSound("QbOrder", by, 1f, 0.6f);
                    break;
                case 42:
                    QcWave(e.at, C.MateRound, light, 1.3f);
                    QcWave(e.at, C.MateRound * 0.6f, gold, 1.1f);
                    for (int i = 0; i < 4; i++) RealThud(QueenFloorAt(e.at, by, a.dir, i), i == 1 ? 4.2f : 2.4f, i == 1 ? 7 : 4, i == 1 ? 0.8f : 0.55f, i == 1 ? 14 : 6);
                    QbSoundAt("QbSplit", e.at, 1f);
                    QbSoundAt("QbBlastBig", e.at, 1f);
                    QbSoundAt("QbSlap", e.at, 0.8f, 0.8f);
                    Shake(1.15f, 0.6f);
                    HitStop(4f * Frame);
                    break;
            }
        }

        /// <summary>Four places along the blade as it lies on the floor.</summary>
        Vector3 QueenFloorAt(Vector3 struck, RagdollPawn by, Vector3 dir, int i) => Kit.FloorUnder(FloorUnder(by) + dir * (1.4f + 2.1f * i) + Vector3.up * 1.2f, 4f);

        // ---------------------------------------------------------------- 3: a queen from either side

        /// <summary>Her as she was at the end of her dash (QcKeep): the two of the third come as she came in the first.</summary>
        sealed class QcShape
        {
            public Mesh mesh;
            public Material[] stuff;
            public readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
            /// <summary>From her feet, looking along +z.</summary>
            public Vector3 at, hand;
            public Quaternion turn;
        }

        readonly Dictionary<RagdollPawn, QcShape> qcShapes = new Dictionary<RagdollPawn, QcShape>();

        void QcKeep(QbLook a)
        {
            var skin = DrawnSkinOf(a.by);
            if (skin == null || a.right == null) return;
            if (!qcShapes.TryGetValue(a.by, out var c)) qcShapes[a.by] = c = new QcShape { mesh = new Mesh { name = "Queen's double", hideFlags = HideFlags.HideAndDontSave } };
            BakeSkin(skin, c.mesh);
            Quaternion back = Quaternion.Inverse(Quaternion.LookRotation(a.dir));
            Vector3 feet = QbFeetOf(a);
            c.stuff = skin.sharedMaterials;
            skin.GetPropertyBlock(c.block);
            c.at = back * (skin.transform.position - feet);
            c.turn = back * skin.transform.rotation;
            c.hand = back * (a.right.Mitt - feet);
        }

        void DestroyQcShapes()
        {
            foreach (var c in qcShapes.Values) if (c.mesh != null) Destroy(c.mesh);
            qcShapes.Clear();
        }

        /// <summary>Two of her, solid as she is: there at the wind-up, off at each other with their swords ahead, whoever is in between driven along,
        /// and gone as they have met.</summary>
        void QcTwins(QbLook a, Vector3 middle, Vector3 right, int code)
        {
            if (hush || kit == null) return;
            if (!qcShapes.ContainsKey(a.by)) QcKeep(a);
            if (!qcShapes.TryGetValue(a.by, out var c)) return;
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 off = right * side;
                float left = side;
                Quaternion way = Quaternion.LookRotation(-off);
                var body = new GameObject("Queen's double", typeof(MeshFilter), typeof(MeshRenderer)).transform;
                body.SetParent(root, false);
                body.GetComponent<MeshFilter>().sharedMesh = c.mesh;
                var drawn = body.GetComponent<MeshRenderer>();
                drawn.sharedMaterials = c.stuff;
                drawn.SetPropertyBlock(c.block);
                var sword = new QbSword(this, a.by);
                bool dusted = false;
                float goneAt = -1f;
                var run = kit.Run(3f, (fx, d) =>
                {
                    bool wind = a.live && a.overAt < 0f && a.what == code, go = a.live && a.overAt < 0f && a.what == code + 1;
                    float t = Clock - a.at, along = C.MeetFrom, size, high = 0f, lean = -8f;
                    if (wind)
                    {
                        size = Kit.EaseOutBack(Mathf.Clamp01(t / 0.18f));
                        // (They crouch for it.)
                        along += 0.5f * Smooth01(QbAt(t, 0.12f, C.Wind[2]));
                    }
                    else if (go)
                    {
                        float u = Mathf.Clamp01(t / C.MeetTime);
                        along = Mathf.Lerp(C.MeetFrom, C.MeetStop, u);
                        high = (left < 0f ? a.meetLow : a.meetHigh) * Smooth01(Mathf.Clamp01(u * 1.6f)) * (1f - Smooth01(QbAt(t, C.MeetAt + 0.05f, C.MeetAt + 0.3f)));
                        lean = Mathf.Lerp(QbLunge[Qp.Lean], 4f, Smooth01(QbAt(t, C.MeetAt, C.MeetAt + 0.16f)));
                        size = 1f - Kit.EaseIn(QbAt(t, C.MeetAt + 0.26f, C.MeetAt + 0.44f));
                        if (!dusted)
                        {
                            dusted = true;
                            RealThud(Kit.FloorUnder(middle + off * C.MeetFrom + Vector3.up, 4f), 2.4f, 4, 0.5f, 4);
                        }
                        if (size <= 0.01f) return false;
                    }
                    else
                    {
                        if (goneAt < 0f) goneAt = Clock;
                        size = 1f - Mathf.Clamp01((Clock - goneAt) / 0.12f);
                        if (size <= 0.01f) return false;
                    }
                    Vector3 feet = middle + off * along;
                    feet.y = Mathf.Max(middle.y - 1.5f, Kit.FloorUnder(feet + Vector3.up * 1.6f, 4f).y) + high;
                    size = Mathf.Max(0.01f, size) * C.MeetBig;
                    Quaternion stands = way * Quaternion.Euler(lean, 0f, 0f);
                    body.SetPositionAndRotation(feet + stands * (c.at * size), stands * c.turn);
                    body.localScale = Vector3.one * size;
                    sword.Place(feet + stands * (c.hand * size), way * Quaternion.Euler(0f, 0f, 90f), T.Sword * size);
                    return true;
                });
                run.end = () =>
                {
                    if (body != null) Destroy(body.gameObject);
                    sword.Destroy();
                };
            }
        }

        // ---------------------------------------------------------------- her, each frame

        /// <summary>Where she is pulled to (as QbPull): short, sharp ways from one pose to the next.</summary>
        static void QcPull(QbLook a, float t, out float[] to, out float rate, out float calm)
        {
            float all = Mathf.Max(0.05f, a.size);
            rate = 14f;
            calm = 0.85f;
            switch (a.what - M.Chain)
            {
                case 10: to = t < all * 0.5f ? QbAimed : QbCoiled; rate = 19f; return;
                case 11:
                    if (t < C.DashTime + 0.03f) { to = QbLunge; rate = 85f; }
                    else if (t < C.DashTime + 0.26f) { to = QbBrake; rate = 26f; calm = 0.65f; }
                    else { to = QbStand; rate = 11f; }
                    return;
                case 20: to = QbKneel; rate = 20f; return;
                case 21:
                    if (t < C.LeapUp) { to = QbAloft; rate = 24f; }
                    else { to = QbDriven; rate = 34f; }
                    return;
                case 22:
                    if (t < 0.4f) { to = QbDriven; rate = 34f; calm = 0.6f; }
                    else { to = QbOnPommel; rate = 11f; }
                    return;
                case 30: to = QbRaised; rate = 17f; return;
                case 31:
                    if (t < 0.55f) { to = QbOrdered; rate = 44f; calm = 0.7f; }
                    else { to = QbStand; rate = 9f; }
                    return;
                case 40: to = QbAloft; rate = 13f; return;
                case 41: to = QbCleave; rate = 44f; return;
                case 42:
                    if (t < 0.5f) { to = QbCleave; rate = 30f; calm = 0.6f; }
                    else { to = QbStand; rate = 8f; }
                    return;
                default: to = QbStand; return;
            }
        }

        /// <summary>How big she is drawn: swelling as she comes down in the second, all of her weight in it; herself again at once.</summary>
        static float QcBig(QbLook a, float t)
        {
            if (a.what == M.Chain + 21) return Mathf.Lerp(1f, C.SlamBig, Smooth01(Mathf.Clamp01((t - C.LeapUp) / (C.LeapAir - C.LeapUp - 0.05f))));
            if (a.what == M.Chain + 22) return 1f + (C.SlamBig - 1f) * (1f - Kit.EaseOut(Mathf.Clamp01((t - 0.16f) / 0.2f)));
            return 1f;
        }

        /// <summary>...and her sword.</summary>
        static float QcSword(QbLook a, float t)
        {
            float up = C.MateSword;
            switch (a.what - M.Chain)
            {
                case 10: return Kit.EaseOutBack(QbAt(t, 0.02f, 0.2f));
                case 40: return Mathf.Lerp(1f, up, Kit.EaseOutBack(QbAt(t, 0.14f, 0.52f)));
                case 41: return up;
                case 42: return Mathf.Lerp(up, 1f, Smooth01(QbAt(t, 0.5f, 0.78f)));
                default: return 1.15f;
            }
        }

        /// <summary>So far out along its blade the great sword is held: by the end of its hilt, that she stays to be seen.</summary>
        static float QcHeldAt(QbLook a) => M.OfChain(a.what) ? Mathf.Max(0f, a.drawn - T.Sword) * (-T.Pommel - 0.02f) : 0f;

        /// <summary>The fourth's sword goes its own way, whatever her small arms do.</summary>
        static bool QcBladePitch(QbLook a, float t, out float pitch)
        {
            pitch = 90f;
            switch (a.what - M.Chain)
            {
                case 40:
                    float back = Smooth01(QbAt(t, a.size * 0.55f, a.size));
                    pitch = 90f + 13f * back + 0.7f * Mathf.Sin(t * 58f) * back;
                    return t > 0.1f;
                case 41: pitch = Mathf.Lerp(103f, 0.5f, Mathf.Pow(Mathf.Clamp01(t / Mathf.Max(0.02f, a.size)), 1.8f)); return true;
                case 42: pitch = 0.5f + 5f * Mathf.Exp(-9f * t) * Mathf.Abs(Mathf.Sin(t * 21f)); return t < 0.55f;
                default: return false;
            }
        }
    }
}