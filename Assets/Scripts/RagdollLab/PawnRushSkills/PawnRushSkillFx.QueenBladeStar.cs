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
    /// R1252: the queen's third blow, 퍼페추얼 체크 (dy 12-30 20:26: afterimages in eight directions at once, silence, a burst shaped as a star). In
    /// a flash she is in the thick of them. There she stands still, and herself in light steps out of her, once each way a queen may go:
    /// tick, tick, tick; its line on the board lights up with it. All eight go at once. Nothing. She lowers the sword: a star goes off.
    /// </summary>
    public partial class PawnRushSkillFx
    {
        /// <summary>Her eight images, the threads from her to them, and the walls of light they leave.</summary>
        sealed class QbStar
        {
            readonly PawnRushSkillFx o;
            readonly QbLook a;
            readonly Transform[] image = new Transform[8];
            readonly MeshRenderer[] drawn = new MeshRenderer[8];
            readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
            readonly QbSheet lines, walls;
            Mesh mesh;
            /// <summary>Those hanging in the air from the blow before still do.</summary>
            public bool hung;

            public QbStar(PawnRushSkillFx o, QbLook a)
            {
                this.o = o;
                this.a = a;
                lines = new QbSheet(o, o.matQbThread, "Queen's eight threads", 2);
                walls = new QbSheet(o, o.matQbPaint, "Queen's star", 3);
                for (int i = 0; i < 8; i++)
                {
                    var go = new GameObject("Queen's image", typeof(MeshFilter), typeof(MeshRenderer));
                    go.transform.SetParent(o.root, false);
                    image[i] = go.transform;
                    var r = drawn[i] = go.GetComponent<MeshRenderer>();
                    r.sharedMaterial = o.matQbEcho;
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    r.receiveShadows = false;
                    r.sortingOrder = 1;
                    r.enabled = false;
                }
            }

            public static Vector3 Way(Vector3 dir, int i) => Quaternion.Euler(0f, 45f * i, 0f) * dir;
            /// <summary>The squares of a slanting line are longer.</summary>
            public static float Step(int i) => T.Square * ((i & 1) == 0 ? 1f : 1.41421f);

            /// <summary>As she stands now: that is how they look.</summary>
            public void Take()
            {
                if (mesh != null) return;
                mesh = o.QbShapeOf(a, Quaternion.identity, Quaternion.LookRotation(a.dir) * Quaternion.Euler(4f, 0f, 90f));
                foreach (var r in drawn) r.GetComponent<MeshFilter>().sharedMesh = mesh;
            }

            /// <summary>One of them, <paramref name="far"/> metres out, leaning <paramref name="lean"/> degrees into it, so bright.</summary>
            public void Image(int i, float far, float lean, float bright, float paint = 0.35f)
            {
                bool on = mesh != null && bright > 0.01f;
                drawn[i].enabled = on;
                if (!on) return;
                Vector3 way = Way(a.dir, i), at = a.point + way * far;
                at.y = o.stageFloor(at, a.point.y);
                image[i].SetPositionAndRotation(at, Quaternion.AngleAxis(lean, Vector3.Cross(Vector3.up, way)) * Quaternion.Euler(0f, 45f * i, 0f));
                block.SetColor("_Color", Color.Lerp(o.QueenGoldOf(a.by), o.QueenLightOf(a.by), 0.3f) * bright);
                block.SetFloat("_Opacity", paint);
                drawn[i].SetPropertyBlock(block);
            }

            public void NoImages() { foreach (var r in drawn) r.enabled = false; }

            /// <summary>The threads from her out to <paramref name="far"/> metres, all eight.</summary>
            public void Threads(float far, float wide, float bright)
            {
                var cam = o.ViewCamera;
                if (cam == null || bright <= 0.01f) { lines.Hide(); return; }
                lines.Begin();
                Color c = Hdr(Color.Lerp(o.QueenGoldOf(a.by), Color.white, 0.5f), bright);
                for (int i = 0; i < 8; i++)
                {
                    Vector3 way = Way(a.dir, i), p0 = a.point + Vector3.up * 0.62f + way * 0.3f, p1 = a.point + Vector3.up * 0.62f + way * far, side = Vector3.Cross(way, cam.transform.position - (p0 + p1) * 0.5f).normalized * (wide * 0.5f);
                    lines.Quad(p0 - side, p0 + side, p1 + side, p1 - side, c);
                }
                lines.End();
            }

            public void NoThreads() => lines.Hide();

            /// <summary>The star: <paramref name="t"/> seconds after it went off. Eight walls of light, highest over her, running out to points; the same star flat
            /// on the floor, and standing before the eye.</summary>
            public void Burst(float t)
            {
                float rise = Kit.EaseOut(QbAt(t, 0f, 0.10f)), gone = QbAt(t, 0.12f, 0.62f), k = (1f - gone) * (1f - gone);
                if (k <= 0.003f) { walls.Hide(); return; }
                Color gold = o.QueenGoldOf(a.by), light = o.QueenLightOf(a.by), none = Color.black;
                Color low = Color.Lerp(gold, light, 0.5f) * (3.4f * k), hot = Color.Lerp(light, Color.white, 0.5f) * (4.5f * k);
                walls.Begin();
                const int Parts = 5;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 way = Way(a.dir, i), right = Vector3.Cross(Vector3.up, way);
                    float far = (T.Star + 0.9f) * Step(i) * Mathf.Lerp(0.25f, 1f, rise), over = a.point.y + 0.03f;
                    for (int p = 0; p < Parts; p++)
                    {
                        float u0 = p / (float)Parts, u1 = (p + 1f) / Parts;
                        Vector3 g0 = a.point + way * (far * u0), g1 = a.point + way * (far * u1);
                        g0.y = g1.y = over;
                        float h0 = High(u0), h1 = High(u1);
                        walls.Quad(g0, g1, g1 + Vector3.up * h1, g0 + Vector3.up * h0, low * (1f - 0.55f * u0), none);
                    }
                    Vector3 mid = a.point, tip = a.point + way * far;
                    mid.y = tip.y = over + 0.02f;
                    float wide = 0.42f * (1f - 0.5f * gone);
                    walls.Quad(mid - right * wide, mid + right * wide, tip, tip, hot, none);
                }
                walls.End(1f, 0f);

                float High(float u) => (5.2f * Mathf.Pow(1f - u, 1.5f) + 0.9f * (1f - u)) * rise * (1f - 0.5f * gone);
            }

            public void NoBurst() => walls.Hide();

            public void Hide()
            {
                NoImages();
                NoThreads();
                NoBurst();
            }

            public void Destroy()
            {
                foreach (var t in image)
                    if (t != null) UnityEngine.Object.Destroy(t.gameObject);
                if (mesh != null) UnityEngine.Object.Destroy(mesh);
                lines.Destroy();
                walls.Destroy();
            }
        }

        /// <summary>The floor under <paramref name="at"/>, or <paramref name="otherwise"/> (a hole, a step too high).</summary>
        float stageFloor(Vector3 at, float otherwise)
        {
            at.y = otherwise + 1.2f;
            return QbGround(at, 2.4f, out var floor, out _) ? floor.y : otherwise;
        }

        void QbStarWindShow(QbLook a)
        {
            EnsureQbLooks();
            var s = a.stage;
            s.dress?.Destroy();
            s.dress = null;
            s.gather.Hide();
            Vector3 was = FloorUnder(a.by);
            s.Lay(new QbBoard(this, a.point, a.dir, Clock, QbBoard.Lie.Star) { soft = a.look != T.LookDark });
            s.star?.Destroy();
            s.star = new QbStar(this, a) { hung = s.take != null && s.take.Hung.Count > 0 };
            s.cries = s.cuts = 0;
            QbSay(3, 0.45f);
            QbSound("QbFlash", a.by, 0.9f, 1.05f);
            QbSound("QbBoard", a.by, 0.8f, 1.1f, 0.12f);
            RealFlash(was + Vector3.up * 0.5f, 1.4f);
            QbShock(was, 2f, QueenLightOf(a.by), 0.35f, 0.7f);
            RealDustRing(was, 4, 1.2f, 0.32f);
            Shake(0.2f, 0.15f);
        }

        void QbStarStep(QbLook a, float t, float d)
        {
            var s = a.stage;
            var b = s.board;
            var g = s.star;
            if (b == null || g == null) return;
            float all = Mathf.Max(0.1f, a.size);
            Color gold = QueenGoldOf(a.by), light = QueenLightOf(a.by);
            s.thread.Hide();
            s.Before();
            bool hangs = g.hung && a.what != M.CheckBurst && a.what != QbLost;
            s.take?.Rings(1f, false, false, p => false, hangs ? 1f : 0f);
            switch (a.what)
            {
                case M.CheckWind:
                {
                    if (t < T.CheckMove)
                    {
                        // The way she goes: gone before one sees it.
                        QbDarken(a, 1.2f);
                        s.glow = 3f;
                        return;
                    }
                    if (s.Beat(1, true))
                    {
                        RealFlash(a.point + Vector3.up * 0.5f, 1.5f);
                        QbShock(a.point, 4.2f, light, 0.6f, 0.9f);
                    }
                    if (t > T.ImageFrom - 0.05f) g.Take();
                    float n = (t - T.ImageFrom) / T.ImageGap, near = QbAt(t, all * 0.80f, all);
                    b.charge = n < 0f ? -1f : n * 1.0f;
                    QbDarken(a, Mathf.Lerp(1.0f, 1.45f, QbSmooth(t, 0.1f, 0.5f)));
                    for (int i = 0; i < 8; i++)
                    {
                        float age = t - T.ImageFrom - T.ImageGap * i;
                        if (age < 0f) { g.Image(i, 0f, 0f, 0f); continue; }
                        if (s.Beat(2 + i, true))
                        {
                            Vector3 at = a.point + QbStar.Way(a.dir, i) * 0.9f;
                            QbSoundAt("QbImage", at, 0.75f + 0.03f * i, Mathf.Pow(2f, QbScale[i] / 12f));
                            MoteBurst(at + Vector3.up * 0.4f, 4, gold, 0.4f, 0.5f, 0.5f, 0.7f, 0.06f);
                        }
                        float k = Kit.EaseOutBack(Mathf.Clamp01(age / 0.15f));
                        // Out they come; at the end they crouch back for it, trembling.
                        float far = 0.98f * k - 0.20f * near + 0.012f * near * Mathf.Sin(t * 80f + i);
                        g.Image(i, far, -10f * near, 0.75f + 1.6f * Mathf.Exp(-age * 7f) + 0.8f * near, 0.45f);
                    }
                    g.Threads(1.1f + 2.4f * near, 0.03f, 0.9f * near);
                    s.Lamps(Color.Lerp(light, gold, 0.5f), 1f + 1.1f * QbAt(n, 0f, 8f), 5f);
                    s.glow = 0.4f + 1.5f * QbAt(n, 0f, 8f);
                    if (s.Beat(11, n > 4.5f)) QbCryNear(a, a.point, 5, 0);
                    if (n > 5f && s.EveryB(t, 0.1f)) Shake(0.03f + 0.06f * near, 0.12f);
                    break;
                }
                case M.CheckGo:
                {
                    float u = QbAt(t, 0f, all);
                    QbDarken(a, 1.45f);
                    s.glow = 2.6f;
                    s.Lamps(light, 2.6f, 5.5f, 30f);
                    for (int i = 0; i < 8; i++)
                    {
                        float end = T.Star * QbStar.Step(i), far = Mathf.Lerp(0.78f, end, u * u);
                        g.Image(i, far, 34f, 2.2f, 0.6f);
                        // (Themselves again on the way they went.)
                        for (int e = 1; e <= 3; e++)
                            if (s.Beat(1 + i * 3 + e - 1, far > end * e / 4f)) QbStarEcho(a, i, end * e / 4f);
                    }
                    g.Threads(Mathf.Lerp(1f, T.Star * T.Square * 1.2f, u), 0.12f, 3f);
                    break;
                }
                case M.CheckStop:
                {
                    QbDarken(a, 1.55f);
                    float fade = Kit.EaseOut(QbAt(t, 0.05f, all * 0.7f)), swell = QbAt(t, all - 0.10f, all);
                    for (int i = 0; i < 8; i++) g.Image(i, T.Star * QbStar.Step(i), 34f * Mathf.Exp(-t * 14f), Mathf.Lerp(1.5f, 0.45f, fade) + 1.2f * swell, 0.4f);
                    g.Threads(T.Star * T.Square * 1.25f, Mathf.Lerp(0.12f, 0.03f, Kit.EaseOut(QbAt(t, 0f, 0.3f))) + 0.3f * swell * swell, 1.4f + 2f * Mathf.Exp(-t * 9f) + 4f * swell + 0.35f * Mathf.Sin(Clock * 43f));
                    s.Lamps(Color.Lerp(light, gold, 0.3f), 1.5f, 5.5f, 11f, 1.2f);
                    s.glow = 0.5f;
                    if (s.Beat(1, t >= all * 0.36f))
                    {
                        RagdollPawn first = null;
                        foreach (var o in RagdollPawn.All)
                            if (o != null && o != a.by && o.CurrentCc == Cc4.Frozen) { first = o; break; }
                        if (first != null) QbCry(first, 0, 1, 0f, 0f, all * 0.5f);
                        else QbCryNear(a, a.point, 3, 1);
                    }
                    if (s.Beat(2, t >= all * 0.78f)) QbSound("QbOrder", a.by, 1f);
                    break;
                }
                case M.CheckBurst:
                {
                    g.NoImages();
                    g.NoThreads();
                    g.Burst(t);
                    bool goes = s.cries > 0 && a.by.QueenBladeStep > 0 && T.Steps > 3;
                    QbDarken(a, Mathf.Max(goes ? 0.85f : 0f, 1.42f * (1f - QbSmooth(t, 0.55f, 1.05f))));
                    s.Lamps(Color.Lerp(light, gold, 0.6f), 7f * Mathf.Exp(-t * 2.6f), 6.5f, 40f, 0.9f);
                    s.glow = 0.9f * Mathf.Exp(-t * 2f);
                    if (!goes && b.leaveAt < 0f && t > 0.8f) b.leaveAt = Clock;
                    if (t < 0.9f && s.Every(t, 0.03f)) MoteBurst(a.point + QbStar.Way(a.dir, Random.Range(0, 8)) * Random.Range(0.5f, 3.6f) + Vector3.up * 0.1f, 2, new Color(1f, 0.55f, 0.16f), 0.3f, 1.8f, 0.8f, 1.1f, 0.06f);
                    break;
                }
                case QbLost:
                    g.Hide();
                    if (b.leaveAt < 0f) b.leaveAt = Clock;
                    b.charge = -1f;
                    s.Lamps(light, 0f);
                    s.glow = 0f;
                    break;
            }
            b.Step(Clock, 1f);
        }

        /// <summary>One of the eight as it passed there, fading.</summary>
        void QbStarEcho(QbLook a, int i, float far)
        {
            if (hush) return;
            Vector3 way = QbStar.Way(a.dir, i), at = a.point + way * far + Vector3.up * 0.02f;
            SparkBurst(at + Vector3.up * 0.3f, 3, QueenGoldOf(a.by), way, 25f, 2f, 6f, 0.4f, 0.045f);
            QbPing(at + Vector3.up * 0.45f, QueenGoldOf(a.by), 0.9f, 0.22f, 1.4f);
        }

        void QbStarGoShow(QbLook a)
        {
            var s = a.stage;
            if (s.board == null || s.star == null) return;
            s.board.goAt = Clock;
            s.board.charge = 99f;
            RealFlash(ChestOf(a.by), 2.2f);
            QbShock(a.point, 5.5f, QueenLightOf(a.by), 0.45f, 1.1f);
            RealDustRing(a.point, 6, 1.4f, 0.36f);
            QbSound("QbEight", a.by, 1f);
            Shake(0.45f, 0.2f);
        }

        void QbStarStopShow(QbLook a)
        {
            var s = a.stage;
            if (s.board != null) s.board.stillAt = Clock;
            QbCutSound(0.09f);
            QbSound("QbRing", a.by, 0.8f, 1f, 0.1f);
            for (int i = 0; i < 8; i++)
                SparkBurst(a.point + QbStar.Way(a.dir, i) * (T.Star * QbStar.Step(i)) + Vector3.up * 0.05f, 5, QueenGoldOf(a.by), QbStar.Way(a.dir, i) + Vector3.up * 0.25f, 24f, 3f, 8f, 0.4f, 0.045f);
            Shake(0.16f, 0.12f);
        }

        void QbStarBurstShow(QbLook a)
        {
            var s = a.stage;
            var b = s.board;
            if (b == null || s.star == null) return;
            b.burstAt = Clock;
            s.star.hung = false;
            Color gold = QueenGoldOf(a.by), light = QueenLightOf(a.by);
            Quaternion square = Quaternion.LookRotation(a.dir);
            bool beams = SwordPillarBuild();
            for (int i = 0; i < 8; i++)
            {
                Vector3 way = QbStar.Way(a.dir, i);
                int r1 = Mathf.RoundToInt(Mathf.Cos(i * 45f * Mathf.Deg2Rad) * 1.2f), c1 = Mathf.RoundToInt(Mathf.Sin(i * 45f * Mathf.Deg2Rad) * 1.2f);
                for (int n = 1; n <= T.Star; n++)
                {
                    if (!b.Has(r1 * n, c1 * n)) continue;
                    Vector3 at = b.Floor(r1 * n, c1 * n);
                    float wait = n * T.StarRun;
                    if (((n + i) & 1) == 0) QbSlab(at, Vector3.up * Random.Range(5.5f, 9f) + way * Random.Range(0.8f, 2.6f), ((r1 * n + c1 * n) & 1) != 0, T.Square * Random.Range(0.8f, 0.94f), Random.Range(0.13f, 0.2f), wait, square);
                    if (beams) anims.Add(new QbPillar(this, at, Color.Lerp(gold, light, 0.3f), 0.5f, Random.Range(4f, 6f) * (1.25f - 0.17f * n), 1.05f, wait, 0.08f, Random.Range(0.4f, 0.65f)) { along = way });
                    SparkBurst(at + Vector3.up * 0.15f, 7, gold, Vector3.up + way * 0.5f, 28f, 5f, 15f, 0.75f, 0.06f);
                    if (n == T.Star)
                    {
                        RealPuff(at + way * 0.3f, QbDust, 2, 1f, 0.7f, 0.8f, 0.8f, way * 1.8f, 1f, 0.3f);
                        RealChips(at, way + Vector3.up, FloorColor(at), 4, 7f, 2.4f, null, 0.5f);
                    }
                }
            }
            if (beams) anims.Add(new QbPillar(this, a.point - a.dir * 0.1f, light, 1.15f, 9.5f, 1.3f, 0f, 0.10f, 0.6f));
            QbCrack(a.point, 2.6f, 3f, gold, 4f);
            QbShock(a.point, 7.5f, light, 0.6f, 1.3f);
            for (int i = 0; i < 3; i++) RealLight(a.point + QbStar.Way(a.dir, i * 3) * 1.8f + Vector3.up * 1.6f, 12f, 0.7f, 8f, light);
            RealFlash(a.point + Vector3.up * 1f, 3.4f);
            HitStop(8f * Frame);
            Shake(1.1f, 0.95f);
            if (!hush) UltFrames(ImpactSeq.Blow, a.point + Vector3.up * 0.9f, new UltShow { by = a.by }, null);
            QbSoundAt("QbBlast", a.point, 0.9f, 0.95f);
            QbSoundAt("QbStarOff", a.point, 1f);
        }
    }
}
