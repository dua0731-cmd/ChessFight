using System.Collections.Generic;
using UnityEngine;
using Kit = ChessFight.RagdollLab.SkillInkKit;
using Random = UnityEngine.Random;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// R1251: the comedy of the prayer (dy 2026-12-30 22:08: "노래다. 좀 안 웃기고 너무 과한 것 같아. 기도 컨셉을 더 잘 살리면서 모션도 웃기고
    /// 사운드도 웃기게 하고 싶은데"), on one clock with his body (PrayerAct, RagdollPawn.Prayer.cs) and his voice (PrayerSpeech): his words come
    /// out of his mouth to be read, a bubble at his nose while he dozes, his forehead knocks on the mat and everything on it hops, his
    /// palms smoke and catch fire, sweat flies, steam whistles out of his ears; hit, he rolls away wrapped up in the mat. One voice to
    /// each bishop, heard by all, but softly from afar.
    /// </summary>
    public sealed partial class PawnRushSkillFx
    {
        static Vector3 PrMouth(RagdollPawn p) => PrAt(p, BodyId.Head) + PrTurn(p, BodyId.Head) * V(0f, 0f, 0.24f);

        /// <summary>To the right, for whoever looks.</summary>
        Vector3 PrSide(RagdollPawn p)
        {
            var cam = ViewCamera;
            return cam != null ? cam.transform.right : Vector3.Cross(Vector3.up, p.Facing);
        }

        // ---------------------------------------------------------------- his voice

        /// <summary>His own voice while he prays: one take, kept in step with his body, cut dead when it ends. dy 20:16: "하는 동안 글로벌
        /// 음성으로 들려야 되고": everyone hears him wherever he is, near him loud, far away only faintly.</summary>
        void PrVoiceStep(PrBishop b)
        {
            var p = b.who;
            if (!p.Praying || hush || SwordLook)
            {
                if (b.voice != null) Destroy(b.voice);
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

        // ---------------------------------------------------------------- what comes with the act

        void PrActStep(PrBishop b, PrAltar a, float dt)
        {
            var p = b.who;
            float act = p.Praying ? p.PrayerActAt : -1f, was = a.act;
            if (p.Praying && was < 0f) was = act;
            a.act = act;
            // The mat under him: hopping at each knock, up in the air in the third act, trembling; heard, it sinks back.
            float shake = act < 0f ? 0f : PrayerAct.Shake(act), high = act < 0f ? 0f : PrayerAct.Lift(act);
            a.high = act >= 0f ? high : Mathf.MoveTowards(a.high, 0f, dt * 1.3f);
            a.knock = Mathf.Max(0f, a.knock - dt);
            Vector3 quake = V(Mathf.Sin(Clock * 67f), 0.6f * Mathf.Sin(Clock * 83f), Mathf.Sin(Clock * 59f)) * (0.012f * shake);
            a.cloth.localPosition = V(0f, a.high, MatBack) + quake;
            a.cloth.localRotation = E(1.6f * shake * Mathf.Sin(Clock * 61f), 0f, 2.4f * shake * Mathf.Sin(Clock * 47f));
            while (a.stickAt.Count < a.sticks.Count) a.stickAt.Add(a.sticks[a.stickAt.Count].localPosition);
            for (int i = 0; i <= a.sticks.Count; i++)
            {
                // Candles and book: a hop and a wobble at each knock; in the third act they only shiver.
                var q = i < a.sticks.Count ? a.sticks[i] : a.book;
                Vector3 rest = i < a.sticks.Count ? a.stickAt[i] : V(0f, 0f, 0.62f);
                float t = 1f - a.knock / 0.34f, hop = a.knock > 0f ? 4f * t * (1f - t) : 0f, tilt = a.knock > 0f ? Mathf.Sin(t * 13f + i * 2f) * (1f - t) : 0f;
                q.localPosition = rest + Vector3.up * (0.05f * hop * (1f + 0.3f * i)) + quake * 0.7f;
                q.localRotation = E(4f * tilt, 0f, 9f * tilt + 2.2f * shake * Mathf.Sin(Clock * (63f + 9f * i)));
            }
            PrBubbleStep(a, p, act);
            PrHandsStep(a, p, act, dt);
            if (act < 0f) return;
            bool Now(float at) => was < at && act >= at;
            Vector3 right = PrSide(p), head = DrawnHead(p), mouth = PrMouth(p);

            // 1. He mumbles; dozes; starts up; looks round; goes on.
            for (int i = 0; i < PrayerAct.Mumbles.Length; i++)
            {
                if (!Now(PrayerAct.Mumbles[i].at)) continue;
                float side = i % 2 == 0 ? 1f : -1f;
                PrWord(i % 3 == 2 ? "중얼" : "웅얼", mouth + right * (side * 0.2f) + Vector3.up * 0.06f, right * (side * 0.22f) + Vector3.up * 0.2f, Hex(i > 6 ? "#E9ECF2" : "#B9C0CC"), i > 6 ? 0.15f : 0.12f, i > 6 ? 0.6f : 1f, 0.2f, side * -7f);
            }
            if (Now(2.5f)) PrWord("드르렁…", head + right * 0.42f + Vector3.up * 0.3f, right * 0.14f + Vector3.up * 0.16f, Hex("#C9D3E6"), 0.17f, 0.75f, 0.35f, -8f);
            if (Now(PrayerAct.Snort))
            {
                PrWord("커헉!", head + Vector3.up * 0.62f, Vector3.up * 0.4f, Hex("#FFFFFF"), 0.27f, 0.55f, 0.2f, 7f);
                PrSweat(p, 3);
            }
            if (Now(PrayerAct.LookLeft + 0.08f)) PrWord("흠?", mouth - right * 0.34f + Vector3.up * 0.2f, Vector3.up * 0.1f, Hex("#E9ECF2"), 0.16f, 0.45f, 0.1f, 6f);
            if (Now(PrayerAct.LookRight + 0.08f)) PrWord("흠.", mouth + right * 0.34f + Vector3.up * 0.2f, Vector3.up * 0.1f, Hex("#E9ECF2"), 0.16f, 0.45f, 0.1f, -6f);

            // 2. He begs. Two words to a bow, a knock at the bottom of each.
            for (int i = 0; i < PrayerAct.BowCount; i++)
            {
                float from = PrayerAct.Bows[i], whole = PrayerAct.Bows[i + 1] - from, late = i / (PrayerAct.BowCount - 1f);
                for (int half = 0; half < 2; half++)
                {
                    if (!Now(from + whole * (0.04f + 0.5f * half))) continue;
                    float side = half == 0 ? 1f : -1f;
                    PrWord("주세요", head + right * (side * 0.42f) + Vector3.up * Random.Range(0.1f, 0.3f), right * (side * (0.35f + 0.5f * late)) + Vector3.up * 0.3f, Hex("#FFD766"), 0.16f + 0.09f * late, 0.75f - 0.25f * late, 0.35f, side * Random.Range(-13f, -4f));
                }
                if (!Now(PrayerAct.BangTime(i))) continue;
                a.knock = 0.34f;
                Vector3 at = a.root.position + a.lie.rotation * V(0f, 0.05f, 0.42f);
                PrWord("콩!", at + right * ((i % 2 == 0 ? 0.36f : -0.36f)) + Vector3.up * 0.16f, Vector3.up * 0.35f + right * (i % 2 == 0 ? 0.3f : -0.3f), Color.white, 0.2f + 0.12f * late, 0.45f, 0.35f, i % 2 == 0 ? -9f : 9f);
                PrRingOut(at, 0.12f, 0.45f + 0.3f * late, "#FFF1C9", 0.28f);
                RealPuff(at, CmDust, 2, 0.16f, 0.12f, 0.35f);
                Shake((0.012f + 0.02f * late) * PrNear(at, 9f), 0.1f);
                if (i == 5 || i == 11) PrBump(p);
            }

            // 3. He pleads, and boils over.
            if (Now(PrayerAct.Breath)) PrWord("흐으읍…", head + right * 0.45f + Vector3.up * 0.25f, (-right + Vector3.up * 0.2f) * 0.35f, Hex("#D8ECFF"), 0.2f, 0.65f, -0.5f, -5f);
            for (int i = 0; i < PrayerAct.PleaCount; i++)
            {
                float late = i / (PrayerAct.PleaCount - 1f), side = i % 2 == 0 ? 1f : -1f;
                if (Now(PrayerAct.Pleas[i]))
                {
                    var tone = Color.Lerp(Hex("#FFB04A"), Hex("#FF3B2F"), late);
                    PrWord(i == PrayerAct.PleaCount - 1 ? "제발!!!" : "제발!", head + right * (side * Random.Range(0.4f, 0.62f)) + Vector3.up * Random.Range(-0.05f, 0.42f), right * (side * (0.7f + 1.1f * late)) + Vector3.up * Random.Range(0.1f, 0.7f), tone, 0.2f + 0.2f * late, 0.62f, 0.5f, side * Random.Range(-18f, -3f));
                }
                if (PrayerAct.GaspAfter(i) && Now(PrayerAct.Pleas[i] + PrayerAct.PleaLong[i])) PrWord("히익!", head + Vector3.up * 0.66f, Vector3.up * 0.2f, Hex("#D8ECFF"), 0.2f, 0.32f, 0.1f, 5f);
            }
            if (Now(20.7f)) PrWord("삐이이—", head + Vector3.up * 0.95f, Vector3.up * 0.18f, Hex("#FFFFFF"), 0.24f, 1.7f, 0.5f, -4f);
            if (Now(22.9f)) PrWord("삐이이이익!!", head + Vector3.up * 1f, Vector3.up * 0.2f, Hex("#FFFFFF"), 0.34f, 2f, 0.4f, 4f);

            // Sweat, more and more; steam out of both ears, in jets once it whistles.
            float hard = act < PrayerAct.One ? 0f : act < PrayerAct.Two ? Mathf.InverseLerp(PrayerAct.One + 3f, PrayerAct.Two, act) : 1f;
            a.wet -= dt * hard * 3.2f;
            if (a.wet < 0f) { a.wet += 1f; PrSweat(p, 1); }
            float steam = PrayerAct.Steam(act);
            a.puff -= dt * (steam > 0f ? 5f + 15f * steam : 0f);
            while (a.puff < 0f)
            {
                a.puff += 1f;
                Vector3 up = HeadUp(p), ear = Vector3.Cross(up, PrTurn(p, BodyId.Head) * Vector3.forward).normalized;
                for (int s = -1; s <= 1; s += 2)
                    PrJet(head + up * 0.04f + ear * (s * 0.17f), ear * (s * (1.6f + 2.6f * steam)) + up * 0.5f, steam);
                PrJet(head + up * PrTop(p) * 0.95f, up * (1.3f + 1.7f * steam), steam);
            }
        }

        /// <summary>Asleep: a bubble at his nose, in and out with the snore; it bursts as he starts up.</summary>
        void PrBubbleStep(PrAltar a, RagdollPawn p, float act)
        {
            bool on = act > PrayerAct.NodOff + 0.35f && act < PrayerAct.Snort;
            if (!on)
            {
                if (a.bubble == null) return;
                if (act >= PrayerAct.Snort)
                {
                    PrSound(PrSnd.Pop, a.bubble.position, 0.4f, 1.6f, 20f);
                    for (int i = 0; i < 7; i++) PrBitAt(PrBall, PrClear("#CDEFFF", 0.7f), a.bubble.position, Random.onUnitSphere * 1.6f, V(0.018f), 0.3f, 5f);
                }
                Destroy(a.bubble.gameObject);
                a.bubble = null;
                return;
            }
            if (a.bubble == null)
            {
                a.bubble = PrGroup(a.root, "bubble");
                PrPart(a.bubble, PrBall, PrClear("#BFE9FF", 0.45f), V(0f, 0f, 0.5f), V(0.5f), null, false);
                PrPart(a.bubble, PrBall, PrM("#FFFFFF", 0.9f, 0f, 0.9f), V(-0.19f, 0.24f, 0.82f), V(0.07f, 0.09f, 0.05f), E(0f, 0f, 30f), false);
            }
            Quaternion q = PrTurn(p, BodyId.Head);
            float t = act - PrayerAct.NodOff - 0.35f, breath = 0.55f + 0.45f * Mathf.Sin(t * 7.4f - 1.2f);
            a.bubble.SetPositionAndRotation(PrAt(p, BodyId.Head) + q * V(0.05f, -0.02f, 0.2f), q * E(20f, 25f, 0f));
            a.bubble.localScale = V((0.05f + 0.2f * Mathf.Clamp01(t / 0.7f) * breath) + 0.001f);
        }

        /// <summary>His palms: rubbed till they smoke, then till they burn; the fire goes on into the third act.</summary>
        void PrHandsStep(PrAltar a, RagdollPawn p, float act, float dt)
        {
            float heat = act < 0f ? 0f : PrayerAct.Heat(act);
            if (heat <= 0f)
            {
                if (a.hand != null) a.hand.gameObject.SetActive(false);
                return;
            }
            // (the drawn mittens end further out than the bodies' hands, which a prayer holds close to the face)
            Vector3 at = (PrAt(p, BodyId.HandL) + PrAt(p, BodyId.HandR)) * 0.5f + p.Facing * 0.17f;
            a.handK -= dt * (3f + 9f * heat);
            if (a.handK < 0f)
            {
                a.handK = 1f;
                PrBitAt(PrBall, PrClear("#B9B5B0", 0.5f, 0.1f), at + Vector3.up * 0.04f, Vector3.up * Random.Range(0.5f, 0.8f) + Random.insideUnitSphere * 0.12f, V(0.016f + 0.012f * heat), 0.7f, 0f, 0.8f, 0f).grow = 2.6f;
                if (heat > 0.5f) PrBitAt(PrStar, PrM("#FF9A2E", 0.6f, 0.1f, 2f), at, Random.onUnitSphere * 0.9f + Vector3.up * 1.1f, V(0.022f), 0.4f, 5f);
            }
            if (heat < 1f) return;
            if (a.hand == null) a.hand = PrFlame(a.root, Vector3.zero, 0.01f);
            a.hand.gameObject.SetActive(true);
            a.hand.position = at + Vector3.up * 0.03f;
            a.hand.localScale = V(1.1f + 0.7f * PrayerAct.Shake(act));
            PrFlicker(a.hand);
        }

        /// <summary>A puff of steam: small where it comes out, wide where it ends.</summary>
        void PrJet(Vector3 at, Vector3 way, float k)
        {
            PrBitAt(PrBall, PrM("#FFFFFF", 0.1f, 0f, 0.5f), at, way * Random.Range(0.85f, 1.15f) + Random.insideUnitSphere * 0.25f, V((0.022f + 0.026f * k) * Random.Range(0.8f, 1.25f)), 0.3f + 0.3f * k, -1.5f, 3.5f, 0f).grow = 3.4f;
        }

        void PrSweat(RagdollPawn p, int n)
        {
            for (int i = 0; i < n; i++)
            {
                Vector3 way = Random.onUnitSphere;
                way.y = Mathf.Abs(way.y) + 0.5f;
                PrBitAt(PrBall, PrM("#9FDCFF", 0.95f, 0f, 0.35f), DrawnHead(p) + way * 0.2f, way * Random.Range(1f, 1.9f), V(0.022f, 0.032f, 0.022f), 0.5f, 7f, 0f, 60f);
            }
        }

        /// <summary>The halo of the first step: crooked, blinking like a tired lamp, hung on a spring, so that it is late for every bow;
        /// heard, it sits straight at last and shines.</summary>
        void PrHaloStep(PrAltar a, RagdollPawn p, Vector3 top, float s1, float s2, float s3, float dt)
        {
            a.halo.gameObject.SetActive(s1 > 0f);
            if (s1 <= 0f) { a.haloAt = top; a.haloGo = Vector3.zero; return; }
            float still = Mathf.Clamp01(s2 * 2f), shake = a.act < 0f ? 0f : PrayerAct.Shake(a.act), step = Mathf.Min(dt, 0.03f);
            a.haloGo += ((top - a.haloAt) * 190f - a.haloGo * 9f) * step;
            a.haloAt += a.haloGo * step;
            if ((a.haloAt - top).sqrMagnitude > 0.5f) a.haloAt = top;
            Vector3 at = Vector3.Lerp(a.haloAt, top, still), off = (a.haloAt - top) * 160f * (1f - still);
            float blink = still < 0.5f && Mathf.PerlinNoise(Clock * 5.5f, 3.7f) < 0.3f && Mathf.Sin(Clock * 71f) > 0f ? 0.001f : 1f;
            a.halo.position = at;
            a.halo.rotation = E(7f + 15f * (1f - still) + off.z + 9f * shake * Mathf.Sin(Clock * 53f), Clock * 25f, 13f * (1f - still) - off.x);
            a.halo.localScale = V(0.2f * Kit.EaseOutBack(Mathf.Clamp01(a.s1 * 2f)) * (1f + 0.25f * s3)) * blink + V(0.001f);
        }

        // ---------------------------------------------------------------- hit in the middle of it

        /// <summary>The mat rolled up: one and three quarter turns, its end sticking out a little.</summary>
        static Mesh PrMatRolled => PrMesh("mat rolled", () =>
        {
            const int N = 54;
            var v = new List<Vector3>();
            var uv = new List<Vector2>();
            var tri = new List<int>();
            for (int i = 0; i <= N; i++)
            {
                float k = i / (float)N, turn = k * Mathf.PI * 3.5f, r = 0.205f + 0.03f * k + (k > 0.94f ? (k - 0.94f) * 0.9f : 0f);
                for (int e = 0; e < 2; e++)
                {
                    v.Add(new Vector3(Mathf.Cos(turn) * r, (e - 0.5f) * 0.62f, Mathf.Sin(turn) * r));
                    uv.Add(new Vector2(e, k));
                }
                if (i == N) break;
                int a = i * 2;
                tri.AddRange(new[] { a, a + 1, a + 2, a + 2, a + 1, a + 3 });
            }
            var m = new Mesh();
            m.SetVertices(v);
            m.SetUVs(0, uv);
            m.SetTriangles(tri, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        });

        /// <summary>"끄엑!!": over and over in his own mat, only head and feet out of it, until it flies off him.</summary>
        void PrRollUp(RagdollPawn who, Vector3 at)
        {
            PrSound(PrSnd.Squawk, at, 1f, Random.Range(0.95f, 1.06f), 70f);
            PrSound(PrSnd.Bonk, at, 0.6f, 0.8f, 40f);
            PrWord("끄엑!!", at + Vector3.up * 0.55f, Vector3.up * 0.55f, Hex("#FF6B5A"), 0.42f, 0.95f, 0.3f, 9f);
            if (who == null) return;
            PrAltarPictures();
            var mat = PrPart(prRoot, PrMatRolled, PrPicture("prayer mat", prCloth, true), at, Vector3.one);
            const float Long = 1.35f;
            var f = kit.Run(Long, (fx, d) =>
            {
                if (who == null || mat == null) return false;
                Vector3 low = PrAt(who, BodyId.Hips), high = PrAt(who, BodyId.Head), axis = high - low;
                axis = axis.sqrMagnitude > 1e-4f ? axis.normalized : Vector3.up;
                Vector3 side = Vector3.Cross(axis, Mathf.Abs(axis.y) < 0.9f ? Vector3.up : Vector3.forward).normalized;
                mat.SetPositionAndRotation(Vector3.Lerp(low, high, 0.4f), Quaternion.AngleAxis(fx.age * 620f, axis) * Quaternion.LookRotation(Vector3.Cross(side, axis), axis));
                float k = Mathf.Clamp01(fx.age / 0.12f);
                mat.localScale = new Vector3(Mathf.Lerp(2.1f, 1.08f, k), 1f, Mathf.Lerp(2.1f, 1.08f, k));
                return true;
            });
            f.end = () =>
            {
                if (mat == null) return;
                Vector3 from = mat.position;
                Destroy(mat.gameObject);
                PrBitAt(PrFlat, PrPicture("prayer mat", prCloth, true), from + Vector3.up * 0.15f, V(Random.Range(-1.6f, 1.6f), 3.6f, Random.Range(-1.6f, 1.6f)), new Vector3(MatWide * 0.8f, 1f, MatLong * 0.8f), 1.2f, 6f, 0.9f, 420f);
            };
        }
    }
}
