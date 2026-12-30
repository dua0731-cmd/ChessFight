using System;
using System.Collections.Generic;
using ChessFight.Game;
using ChessFight.Network;
using UnityEngine;
using Kit = ChessFight.RagdollLab.SkillInkKit;
using M = ChessFight.RagdollLab.QueenBladeFx;
using T = ChessFight.RagdollLab.QueenBladeTuning;
using Random = UnityEngine.Random;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// R1252: the queen's second blow, 캡처 (the flow dy said yes to, 12-30 20:26: the sword into the floor, all dark squares shoot up, the enemies float;
    /// 21:49: slow and heavy). The board is laid the way she turns. While the sword goes up its dark squares fill with embers, one after
    /// another, and a red ring closes round everyone on it (off the board: no ring, he is safe). The sword goes in; nothing. Then every
    /// dark square is a block of black stone that shoots up, and they hang in the air over it. The blocks sink away under them - and only
    /// then do they fall.
    /// </summary>
    public partial class PawnRushSkillFx
    {
        /// <summary>The rings round those who are about to be taken, and who has been.</summary>
        sealed class QbTake
        {
            readonly PawnRushSkillFx o;
            readonly QbLook a;
            readonly QbSheet ring;
            readonly Dictionary<RagdollPawn, float> ringed = new Dictionary<RagdollPawn, float>();
            readonly List<RagdollPawn> hung = new List<RagdollPawn>();
            public IReadOnlyList<RagdollPawn> Hung => hung;

            public QbTake(PawnRushSkillFx o, QbLook a)
            {
                this.o = o;
                this.a = a;
                ring = new QbSheet(o, o.matQbPaint, "Queen's rings", -1);
            }

            public void Hit(RagdollPawn who) { if (who != null && !hung.Contains(who)) hung.Add(who); }

            /// <summary><paramref name="close"/> how far they have closed (0..1); <paramref name="caught"/>: is he in it?</summary>
            public void Rings(float close, bool on, bool tremble, Func<RagdollPawn, bool> caught, float halo = 0f)
            {
                float now = o.Clock;
                ring.Begin();
                foreach (var p in RagdollPawn.All)
                {
                    if (p == null || p == a.by || OnSide(a.by, p)) continue;
                    ringed.TryGetValue(p, out float k);
                    bool his = on && caught(p);
                    k = Mathf.MoveTowards(k, his ? 1f : 0f, o.Dt * (his ? 3.5f : 8f));
                    ringed[p] = k;
                    if (k <= 0.01f) continue;
                    Vector3 f = Kit.FloorUnder(p.Hips.position + Vector3.up * 0.1f, 3f) + Vector3.up * 0.05f;
                    float r = Mathf.Lerp(1.02f, 0.58f, close) * Mathf.Lerp(1.8f, 1f, Kit.EaseOut(k)) + (tremble ? 0.02f * Mathf.Sin(now * 70f) : 0f), wide = 0.05f, spin = now * Mathf.Lerp(40f, 200f, close);
                    Color red = new Color(3.2f, 0.34f, 0.08f) * (k * (0.7f + 0.6f * close));
                    red.a = k;
                    for (int i = 0; i < 6; i++)
                        for (int j = 0; j < 6; j++)
                        {
                            Vector3 u0 = Quaternion.Euler(0f, spin + i * 60f + j * 7f, 0f) * Vector3.forward, u1 = Quaternion.Euler(0f, spin + i * 60f + (j + 1) * 7f, 0f) * Vector3.forward;
                            ring.Quad(f + u0 * (r - wide), f + u1 * (r - wide), f + u1 * (r + wide), f + u0 * (r + wide), red);
                        }
                }
                // Those who hang there: a hoop of light about each, as if it held him.
                for (int n = 0; n < hung.Count && halo > 0.01f; n++)
                {
                    var p = hung[n];
                    if (p == null || p.State != PawnState.Ragdoll) continue;
                    Quaternion lean = Quaternion.Euler(14f * Mathf.Sin(now * 1.9f + n * 1.3f), now * 60f, 14f * Mathf.Cos(now * 1.6f + n * 2.1f));
                    Color c = o.QueenGoldOf(a.by) * (1.15f * halo);
                    c.a = halo;
                    for (int i = 0; i < 40; i++)
                    {
                        Vector3 u0 = lean * Quaternion.Euler(0f, i * 9f, 0f) * Vector3.forward, u1 = lean * Quaternion.Euler(0f, (i + 1) * 9f, 0f) * Vector3.forward, m = p.Hips.position;
                        ring.Quad(m + u0 * 0.56f, m + u1 * 0.56f, m + u1 * 0.605f, m + u0 * 0.605f, c);
                        ring.Quad(m + u0 * 0.6f - lean * Vector3.up * 0.018f, m + u1 * 0.6f - lean * Vector3.up * 0.018f, m + u1 * 0.6f + lean * Vector3.up * 0.018f, m + u0 * 0.6f + lean * Vector3.up * 0.018f, c);
                    }
                }
                ring.End(1f, 0.6f);
            }

            public void Hide() => ring.Hide();
            public void Destroy() => ring.Destroy();
        }

        Material qbBlockMat;

        /// <summary>On the board of the second blow (as RagdollPawn.QbOnBoard, walls aside).</summary>
        static bool QbOnBoard(QbBoard b, RagdollPawn p)
        {
            Vector3 off = p.Hips.position - b.foot;
            float l = Vector3.Dot(off, b.dir) / T.Square, c = Vector3.Dot(off, b.right) / T.Square;
            return l > -0.6f && l < T.RanksAhead + 0.6f && c > -T.FilesLeft - 0.6f && c < T.FilesRight + 0.6f && off.y > -T.OpenLow && off.y < T.OpenOver;
        }

        void QbTakeWindShow(QbLook a)
        {
            EnsureQbLooks();
            var s = a.stage;
            s.dress?.Fade(0f, 0f);
            s.dress?.Destroy();
            s.dress = null;
            s.gather.Hide();
            s.Lay(new QbBoard(this, a.point, a.dir, Clock) { takes = true, soft = a.look != T.LookDark });
            s.take?.Destroy();
            s.take = new QbTake(this, a);
            s.cries = s.cuts = 0;
            QbSay(2, 0.5f);
            QbSound("QbBoard", a.by, 0.8f, 0.8f);
            QbSound("QbLift", a.by, 1f);
            QbShock(a.point, 3f, QueenLightOf(a.by), 0.6f, 0.6f);
        }

        void QbTakeStep(QbLook a, float t, float d)
        {
            var s = a.stage;
            var b = s.board;
            if (s.take == null || b == null) return;
            float all = Mathf.Max(0.1f, a.size);
            Color gold = QueenGoldOf(a.by), light = QueenLightOf(a.by), ember = new Color(1f, 0.50f, 0.16f);
            if (a.what != M.TakeWind) s.thread.Hide();
            s.Before();
            switch (a.what)
            {
                case M.TakeWind:
                {
                    float k = QbAt(t, all * 0.06f, all * 0.86f), was = b.charge;
                    QbDarken(a, Mathf.Lerp(0.85f, 1.42f, QbSmooth(t, 0f, 0.4f)));
                    b.charge = Mathf.Lerp(-0.5f, T.RanksAhead + 2.6f, k);
                    for (int r = 0; r <= T.RanksAhead; r++)
                        if (was < r && b.charge >= r) QbSoundAt("QbTick", b.foot + b.dir * (r * T.Square), 0.5f + 0.05f * r, 0.5f * Mathf.Pow(2f, QbScale[r % QbScale.Length] / 12f));
                    s.Lamps(Color.Lerp(light, ember, 0.4f + 0.5f * k), 0.9f + 1.1f * k, 5f);
                    s.glow = 0.3f + 1.9f * k;
                    if (s.Every(t, 0.035f)) MoteBurst(b.foot + b.dir * Random.Range(0f, 6f * Mathf.Max(0.2f, k)) + b.right * Random.Range(-2.6f, 3.2f) + Vector3.up * 0.05f, 1, ember, 0.3f, 1.1f, 0.4f, 1.2f, 0.05f);
                    if (t > all * 0.45f && s.EveryB(t, 0.1f)) Shake(0.03f + 0.07f * QbAt(t, all * 0.45f, all), 0.12f);
                    if (s.Beat(1, t > all * 0.80f)) { RealFlash(a.grip + Vector3.up * 0.1f, 1.1f); QbSound("QbGlint", a.by, 0.9f, 0.8f); }
                    s.take.Rings(k, true, false, p => QbOnBoard(b, p));
                    QbPlumb(a, QbSmooth(t, all * 0.30f, all * 0.9f));
                    break;
                }
                case M.TakeStab:
                    QbDarken(a, 1.6f);
                    s.Lamps(ember, 0.9f, 4.4f, 12f);
                    s.glow = 2.6f * Mathf.Exp(-t * 6f) + 0.4f;
                    s.take.Rings(1f, true, true, p => QbOnBoard(b, p));
                    if (s.Beat(2, t > all * 0.35f)) QbCryNear(a, b.foot + b.dir * 2.6f, 3, 0);
                    break;
                case M.TakeRise:
                {
                    bool goes = s.take.Hung.Count > 0 && a.by.QueenBladeStep > 0;
                    float gone = QbSmooth(t, T.TakeAir - 0.2f, T.TakeAir + 0.5f);
                    QbDarken(a, 1.42f * (1f - gone));
                    // (Lit from below, those who hang there.)
                    s.Lamps(Color.Lerp(light, ember, 0.55f), 5.5f * Mathf.Exp(-t * 2.2f) + (goes ? 3.4f * (1f - gone) : 0f), 6.5f, 40f, 0.7f + 1.1f * QbSmooth(t, 0.1f, 0.6f));
                    s.glow = 0.5f + 1.2f * Mathf.Exp(-t * 2f);
                    s.take.Rings(1f, false, false, p => false, QbSmooth(t, 0.35f, 0.7f) * (1f - QbSmooth(t, T.TakeAir - 0.05f, T.TakeAir + 0.1f)));
                    if (t < T.TakeStand && s.Every(t, 0.03f)) MoteBurst(b.foot + b.dir * Random.Range(0f, 6f) + b.right * Random.Range(-2.5f, 3.2f) + Vector3.up * Random.Range(0.2f, 1.8f), 1, ember, 0.3f, 1.6f, 0.6f, 1.2f, 0.06f);
                    if (s.Beat(3, t > T.TakeStand)) { QbSoundAt("QbSink", b.foot + b.dir * 3f, 0.9f); Shake(0.12f, 0.6f); }
                    // The blocks are down again; he hangs there still, and begins to wonder.
                    if (s.Beat(4, t > T.TakeAir - 0.40f)) QbCryNear(a, b.foot + b.dir * 2.6f, 0, 0);
                    if (s.Beat(5, t > T.TakeAir))
                    {
                        if (s.take.Hung.Count > 0) QbSoundAt("QbDrop", b.foot + b.dir * 3f, 0.9f);
                        for (int i = 0; i < s.take.Hung.Count; i++) QbCry(s.take.Hung[i], 1, i + 1, 0.05f + 0.13f * i, 0.1f);
                        if (b.leaveAt < 0f) b.leaveAt = Clock;
                    }
                    break;
                }
                case QbLost:
                    if (b.leaveAt < 0f) b.leaveAt = Clock;
                    b.charge = -1f;
                    s.Lamps(light, 0f);
                    s.glow = 0f;
                    s.take.Rings(0f, false, false, p => false);
                    break;
            }
            b.Step(Clock, 1f);
        }

        /// <summary>The line it will come down on: from the point of it to the floor.</summary>
        void QbPlumb(QbLook a, float k)
        {
            var s = a.stage;
            var cam = ViewCamera;
            if (cam == null || k <= 0.01f) { s.thread.Hide(); return; }
            Vector3 up = a.Tip, down = new Vector3(up.x, a.point.y + 0.02f, up.z), side = Vector3.Cross(Vector3.up, cam.transform.position - up).normalized * (0.05f + 0.05f * k);
            s.thread.Begin();
            s.thread.Quad(down - side, down + side, up + side, up - side, Hdr(Color.Lerp(QueenGoldOf(a.by), Color.white, 0.4f), (0.5f + 1.7f * k) * (1f + 0.25f * Mathf.Sin(Clock * 37f))));
            s.thread.End();
        }

        /// <summary>Whoever of them is nearest to <paramref name="at"/> says one of <paramref name="set"/>.</summary>
        void QbCryNear(QbLook a, Vector3 at, int set, int n)
        {
            RagdollPawn near = null;
            float best = 5f;
            foreach (var o in RagdollPawn.All)
            {
                if (o == null || o == a.by || OnSide(a.by, o)) continue;
                float far = Vector3.ProjectOnPlane(o.Hips.position - at, Vector3.up).magnitude;
                if (far < best) { best = far; near = o; }
            }
            if (near != null) QbCry(near, set, n, 0f, 0f, 0.8f);
        }

        void QbTakeStabShow(QbLook a)
        {
            var s = a.stage;
            if (s.take == null || s.board == null) return;
            s.board.goAt = Clock;
            s.board.stillAt = Clock + 0.16f;
            Vector3 at = a.point + a.dir * 0.42f;
            QbCutSound(0.25f);
            QbSoundAt("QbStab", at, 1f);
            HitStop(5f * Frame);
            Shake(0.6f, 0.3f);
            RealFlash(at + Vector3.up * 0.1f, 1.8f);
            RealThud(at, 1.2f, 4, 0.35f, 10);
            QbCrack(at, 1.7f, 2.6f, QueenGoldOf(a.by), 3.4f);
            QbShock(at, 6.5f, QueenLightOf(a.by), 0.5f, 1.2f);
            SparkBurst(at + Vector3.up * 0.05f, 30, QueenGoldOf(a.by), Vector3.up, 62f, 3f, 12f, 0.55f, 0.05f);
        }

        void QbTakeRiseShow(QbLook a)
        {
            var s = a.stage;
            var b = s.board;
            if (s.take == null || b == null) return;
            b.burstAt = Clock;
            Color gold = QueenGoldOf(a.by), light = QueenLightOf(a.by);
            Vector3 mid = b.foot + b.dir * (T.Square * 3.5f);
            QbSoundAt("QbStones", mid, 1f);
            QbSoundAt("QbBlastBig", mid, 0.8f, 0.85f);
            HitStop(8f * Frame);
            Shake(1.1f, 1.0f);
            RealFlash(mid + Vector3.up * 0.8f, 2.6f);
            for (int i = 0; i < 2; i++) RealLight(b.foot + b.dir * (1.6f + 2.8f * i) + Vector3.up * 1.4f, 10f, 0.8f, 8f, light);
            bool beams = SwordPillarBuild();
            for (int r = 0; r <= T.RanksAhead; r++)
            {
                for (int c = -T.FilesLeft; c <= T.FilesRight; c++)
                {
                    if (((r + c) & 1) == 0 || !b.Has(r, c)) continue;
                    if (beams && Random.value < 0.4f) anims.Add(new QbPillar(this, b.Floor(r, c), gold, 0.42f, Random.Range(3.5f, 5.5f), 0.9f, r * T.TakeRun, 0.06f, Random.Range(0.35f, 0.6f)) { along = b.dir });
                }
                int rank = r;
                kit.Run(Mathf.Max(0.01f, r * T.TakeRun), (fx, d) => true).end = () =>
                {
                    if (kit == null) return;
                    for (int c = -T.FilesLeft; c <= T.FilesRight; c++)
                    {
                        if (((rank + c) & 1) == 0 || !b.Has(rank, c)) continue;
                        Vector3 at = b.Floor(rank, c);
                        SparkBurst(at + Vector3.up * 0.1f, 5, gold, Vector3.up, 26f, 5f, 15f, 0.7f, 0.055f);
                        if (c == -T.FilesLeft || c >= T.FilesRight - 1 || rank == T.RanksAhead)
                        {
                            RealPuff(at, QbDust, 1, 0.8f, 0.6f, 0.8f, 0.8f, b.right * (c < 0 ? -1.4f : 1.4f), 1f, 0.3f);
                            RealChips(at, Vector3.up, FloorColor(at), 3, 7f, 2.4f, null, 0.5f);
                        }
                    }
                };
            }
            if (!hush) UltFrames(ImpactSeq.Blow, mid + Vector3.up * 1f, new UltShow { by = a.by }, null);
        }

        void QbTakeHitShow(QbLook a, SkillFxEvent e)
        {
            if (e.target == null || a.stage.take == null) return;
            a.stage.take.Hit(e.target);
            RealFlash(e.at, 0.7f);
            RealStreak(e.target, QueenGoldOf(a.by), QueenLightOf(a.by), 0.45f, 0.28f, 0.2f, 0.6f, true);
            RealChips(e.at, Vector3.up, BodyColor(e.target), 8, 5f);
            QbCry(e.target, 4, a.stage.cuts++, 0.35f + 0.22f * a.stage.cuts, 0.18f);
        }
    }
}
