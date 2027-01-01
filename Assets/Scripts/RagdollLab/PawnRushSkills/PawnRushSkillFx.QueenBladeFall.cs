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
    /// R1252: the queen's fourth blow, 퀸 희생 (dy 12-30 20:26: gone upward, a shadow that grows, crash). She kneels, and is gone. The board lies
    /// there empty; a round shadow slides about on it, pushed by her keys, and grows; somebody looks up. A queen of the chess set as tall
    /// as a house comes down on it. It stands there, rocks once, and breaks up into light: she is in it, on her knee.
    /// </summary>
    public partial class PawnRushSkillFx
    {
        /// <summary>The shadow, the ring round it, and the piece that casts it.</summary>
        sealed class QbDrop
        {
            readonly PawnRushSkillFx o;
            readonly QbLook a;
            readonly QbSheet shade;
            readonly Kit.Prop piece;
            /// <summary>How tall it is.</summary>
            public const float Tall = 5.2f;

            public QbDrop(PawnRushSkillFx o, QbLook a)
            {
                this.o = o;
                this.a = a;
                shade = new QbSheet(o, o.matQbPaint, "Queen's shadow", 1);
                piece = o.QbPart(QueenBladeMesh.Piece(), BodyColor(a.by), "Queen of the set", o.RealPolishMaterial(), o.root);
                piece.Show(false);
            }

            /// <summary>On the floor at <paramref name="at"/>: so wide, so dark (0..1); the ring at the edge of what it takes closes in by
            /// <paramref name="close"/> and lights up by <paramref name="lit"/>.</summary>
            public void Shadow(Vector3 at, float wide, float dark, float close, float lit)
            {
                shade.Begin();
                at += Vector3.up * 0.05f;
                Color full = new Color(0f, 0f, 0f, dark), none = new Color(0f, 0f, 0f, 0f), gold = new Color(3.0f, 0.62f, 0.12f) * lit, dim = gold * 0.0f;
                gold.a = 0.75f * Mathf.Clamp01(lit);
                const int Parts = 44;
                float r = T.FallRound * Mathf.Lerp(1.45f, 1f, close), spin = o.Clock * 50f;
                for (int i = 0; i < Parts; i++)
                {
                    Vector3 u0 = Quaternion.Euler(0f, i * 360f / Parts, 0f) * Vector3.forward, u1 = Quaternion.Euler(0f, (i + 1) * 360f / Parts, 0f) * Vector3.forward;
                    shade.Quad(at, at, at + u1 * (wide * 0.72f), at + u0 * (wide * 0.72f), full, full);
                    shade.Quad(at + u0 * (wide * 0.72f), at + u1 * (wide * 0.72f), at + u1 * wide, at + u0 * wide, full, none);
                    if (lit <= 0.01f) continue;
                    shade.Quad(at + u0 * (r - 0.05f), at + u1 * (r - 0.05f), at + u1 * r, at + u0 * r, gold);
                    shade.Quad(at + u0 * (r - 0.05f), at + u1 * (r - 0.05f), at + u1 * (r - 0.75f), at + u0 * (r - 0.75f), gold * 0.30f, dim);
                }
                // Four marks that turn round it, as on a target.
                for (int i = 0; i < 4 && lit > 0.01f; i++)
                {
                    Vector3 u = Quaternion.Euler(0f, spin + 90f * i, 0f) * Vector3.forward, side = Vector3.Cross(Vector3.up, u);
                    shade.Quad(at + u * (r + 0.42f) - side * 0.20f, at + u * (r + 0.42f) + side * 0.20f, at + u * (r + 0.08f), at + u * (r + 0.08f), gold);
                }
                shade.End(1f, 1f);
            }

            public void NoShadow() => shade.Hide();

            /// <summary>The piece, its foot <paramref name="over"/> metres above the floor there.</summary>
            public void Piece(Vector3 at, float over, float press, float rock)
            {
                piece.Show(true);
                piece.t.SetPositionAndRotation(at + Vector3.up * over, Quaternion.AngleAxis(rock, Vector3.Cross(Vector3.up, a.dir)) * Quaternion.LookRotation(a.dir));
                piece.t.localScale = new Vector3(Tall * (1.25f + press * 0.55f), Tall * (1f - press), Tall * (1.25f + press * 0.55f));
            }

            public void NoPiece() => piece.Show(false);

            public void Hide()
            {
                NoShadow();
                NoPiece();
            }

            public void Destroy()
            {
                shade.Destroy();
                if (piece.t != null) UnityEngine.Object.Destroy(piece.t.gameObject);
            }
        }

        void QbFallWindShow(QbLook a)
        {
            EnsureQbLooks();
            var s = a.stage;
            s.star?.Hide();
            s.Lay(new QbBoard(this, a.point, a.dir, Clock, QbBoard.Lie.Round) { soft = a.look != T.LookDark });
            s.drop?.Destroy();
            s.drop = new QbDrop(this, a);
            s.cries = s.cuts = 0;
            QbSay(4, 0.25f);
            QbSound("QbBoard", a.by, 0.9f, 0.75f);
            QbShock(a.point, 3.4f, QueenLightOf(a.by), 0.6f, 0.7f);
        }

        void QbFallStep(QbLook a, float t, float d)
        {
            var s = a.stage;
            var b = s.board;
            var g = s.drop;
            if (b == null || g == null) return;
            float all = Mathf.Max(0.1f, a.size);
            Color gold = QueenGoldOf(a.by), light = QueenLightOf(a.by);
            s.thread.Hide();
            s.Before();
            switch (a.what)
            {
                case M.FallWind:
                {
                    // All the light runs in to her; she trembles.
                    float k = QbAt(t, all * 0.1f, all);
                    QbDarken(a, Mathf.Lerp(0.9f, 1.5f, k));
                    s.gather.Step(a.point + Vector3.up * 0.4f, k * 0.95f, Color.Lerp(gold, light, 0.25f), Clock, d, ViewCamera);
                    s.Lamps(Color.Lerp(light, gold, 0.5f), 1.0f + 1.6f * k, 4.6f);
                    s.glow = 0.4f + 2.2f * k;
                    if (s.Every(t, 0.05f)) MoteBurst(a.point + Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward * Random.Range(0.4f, 1.2f), 1, gold, 0.1f, 1.5f + 2f * k, 0.3f, 0.7f, 0.06f);
                    if (s.EveryB(t, 0.1f)) Shake(0.03f + 0.09f * k, 0.12f);
                    break;
                }
                case M.FallUp:
                {
                    s.gather.Hide();
                    s.glow = 0f;
                    float u = QbAt(t, T.FallUp, all), left = all - t;
                    Vector3 at = a.by.PlanPoint;
                    if ((at - a.point).sqrMagnitude > 100f) at = a.point;
                    QbDarken(a, Mathf.Lerp(1.0f, 1.55f, u));
                    b.hole = at;
                    b.holeSize = Mathf.Lerp(0.5f, 2.2f, u * u);
                    // (Quicker and quicker, as it nears.)
                    float beat = 0.5f + 0.5f * Mathf.Sin(6.2831853f * (1.1f * t + 1.5f * t * t));
                    g.Shadow(at, Mathf.Lerp(0.32f, 1.75f, Mathf.Pow(u, 1.7f)), Mathf.Lerp(0.35f, 0.94f, u), QbSmooth(u, 0f, 0.7f), QbSmooth(t, 0.15f, 0.5f) * (0.45f + 0.55f * beat));
                    s.Lamps(light, 0.9f * (1f - u), 4.6f);
                    const float Fall = 0.30f;
                    if (left < Fall) g.Piece(at, 21f * Mathf.Clamp01(left / Fall), -0.10f, 0f);
                    else g.NoPiece();
                    if (s.Beat(1, t > 0.60f)) QbCryNear(a, at, 6, 0);
                    if (s.Beat(2, t > 1.25f)) QbCryNear(a, at, 6, 1);
                    if (t > all * 0.55f && s.EveryB(t, 0.09f)) Shake(0.03f + 0.12f * QbAt(t, all * 0.55f, all), 0.12f);
                    break;
                }
                case M.FallDown:
                {
                    g.NoShadow();
                    bool goes = s.cries > 0 && a.by.QueenBladeStep > 0 && T.Steps > 4;
                    QbDarken(a, Mathf.Max(goes ? 0.85f : 0f, 1.42f * (1f - QbSmooth(t, 0.8f, 1.35f))));
                    s.Lamps(Color.Lerp(light, gold, 0.6f), 7f * Mathf.Exp(-t * 2.2f), 6.5f, 40f, 1.1f);
                    // It stands, rocks, and breaks up into light.
                    const float Stands = 0.58f;
                    if (t < Stands) g.Piece(a.point, 0f, 0.24f * Mathf.Exp(-t * 10f) * Mathf.Cos(t * 26f), 3.2f * Mathf.Exp(-t * 4f) * Mathf.Sin(t * 17f));
                    else g.NoPiece();
                    float gone = QbAt(t, Stands, Stands + 0.55f);
                    if (t >= Stands - 0.02f && gone < 1f) s.Giant(a.point, Quaternion.LookRotation(a.dir), new Vector3(1.25f, 1f, 1.25f) * QbDrop.Tall, 1f - gone, 2.4f - 1.4f * gone, gold, light);
                    else s.Giant(default, Quaternion.identity, Vector3.one, 0f, 0f, default, default);
                    if (s.Beat(1, t >= Stands))
                    {
                        RealFlash(a.point + Vector3.up * 1.6f, 2f);
                        QbSoundAt("QbStarOff", a.point, 0.5f, 1.35f);
                    }
                    if (gone > 0f && gone < 1f && s.EveryB(t, 0.02f))
                        for (int i = 0; i < 5; i++)
                        {
                            float h = Random.value;
                            MoteBurst(a.point + Vector3.up * (h * QbDrop.Tall) + Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward * (1.2f - 0.7f * h), 1, gold, 0.2f, 1.4f, 0.6f, 1.2f, 0.08f);
                        }
                    s.glow = 1.1f * Mathf.Exp(-Mathf.Max(0f, t - Stands) * 2f);
                    if (!goes && b.leaveAt < 0f && t > 1.1f) b.leaveAt = Clock;
                    if (t < 0.9f && s.Every(t, 0.03f)) MoteBurst(a.point + Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward * Random.Range(1f, 2.4f) + Vector3.up * 0.1f, 2, new Color(1f, 0.55f, 0.16f), 0.3f, 1.8f, 0.8f, 1.1f, 0.06f);
                    break;
                }
                case QbLost:
                    g.Hide();
                    s.gather.Hide();
                    if (b.leaveAt < 0f) b.leaveAt = Clock;
                    b.holeSize = 0f;
                    s.Lamps(light, 0f);
                    s.glow = 0f;
                    break;
            }
            b.Step(Clock, 1f);
        }

        void QbFallUpShow(QbLook a)
        {
            var s = a.stage;
            if (s.drop == null) return;
            Color gold = QueenGoldOf(a.by), light = QueenLightOf(a.by);
            s.gather.Hide();
            RealFlash(a.point + Vector3.up * 0.6f, 2.4f);
            QbShock(a.point, 5.5f, light, 0.5f, 1.1f);
            QbCrack(a.point, 1.4f, 2.2f, gold, 3f);
            RealDustRing(a.point, 8, 1.5f, 0.42f);
            SparkBurst(a.point + Vector3.up * 0.1f, 26, gold, Vector3.up, 16f, 9f, 24f, 0.6f, 0.06f);
            if (SwordPillarBuild()) anims.Add(new QbPillar(this, a.point, light, 0.7f, 15f, 1.5f, 0f, 0.05f, 0.5f));
            Shake(0.5f, 0.3f);
            QbSound("QbUp", a.by, 1f);
            // (It ends as she comes down.)
            QbSoundAt("QbWhistle", a.point, 1f, 1f, Mathf.Max(0f, a.size - 1.93f));
        }

        void QbFallDownShow(QbLook a)
        {
            var s = a.stage;
            var b = s.board;
            if (s.drop == null || b == null) return;
            b.hole = a.point;
            b.burstAt = Clock;
            Color gold = QueenGoldOf(a.by), light = QueenLightOf(a.by);
            Quaternion square = Quaternion.LookRotation(a.dir);
            QbCutSound(0.04f);
            QbSoundAt("QbCrash", a.point, 1f);
            HitStop(10f * Frame);
            Shake(1.5f, 1.1f);
            RealFlash(a.point + Vector3.up * 0.6f, 3.6f);
            for (int i = 0; i < 14; i++)
            {
                Vector3 way = Quaternion.Euler(0f, i * 360f / 14f + Random.Range(-9f, 9f), 0f) * Vector3.forward, at = a.point + way * Random.Range(1.1f, 1.5f);
                QbSlab(at, Vector3.up * Random.Range(4.5f, 8.5f) + way * Random.Range(2.2f, 4.8f), (i & 1) == 0, T.Square * Random.Range(0.6f, 0.92f), Random.Range(0.13f, 0.2f), Random.Range(0f, 0.03f), square);
                RealPuff(at + way * 0.4f + Vector3.up * 0.1f, QbDust, 2, 1f, 0.95f, 0.9f, 0.6f, way * 3.2f, 1f, 0.34f);
                RealChips(at, way + Vector3.up * 0.8f, FloorColor(at), 4, 9f, 2.4f, null, 0.5f);
                SparkBurst(at + Vector3.up * 0.1f, 7, gold, way + Vector3.up * 0.7f, 26f, 6f, 17f, 0.7f, 0.06f);
            }
            QbCrack(a.point, 4.2f, 3.4f, gold, 4.5f);
            QbShock(a.point, 9f, light, 0.6f, 1.6f);
            QbShock(a.point, 5.5f, gold, 0.8f, 1.1f);
            for (int i = 0; i < 3; i++) RealLight(a.point + Quaternion.Euler(0f, 120f * i, 0f) * a.dir * 2f + Vector3.up * 1.3f, 12f, 0.7f, 8f, light);
            if (!hush) UltFrames(ImpactSeq.Blow, a.point + Vector3.up * 0.9f, new UltShow { by = a.by }, null);
        }
    }
}
