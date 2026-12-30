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
    /// R1252: the queen's fifth blow, 체크메이트 (dy 12-30 20:26: every sound cut, her sword grows up to the sky and splits the board). Silence. She lifts
    /// the sword; in three goes it grows out of sight; "Checkmate." It leans, slowly; then nothing holds it. Across the board it lies, and
    /// whoever is under it stands there stiff as a piece of the set. Nothing. Then light runs down it, the board splits along it, both halves
    /// throw off whoever is on them - and those who are mated go over one by one, as one lays down one's king: "졌습니다…".
    /// </summary>
    public partial class PawnRushSkillFx
    {
        /// <summary>The blade in the sky, over her own sword; the light it leaves in the board.</summary>
        sealed class QbSky
        {
            readonly PawnRushSkillFx o;
            readonly QbLook a;
            readonly Transform t;
            readonly Kit.Prop steel;
            readonly MeshRenderer aura;
            readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
            readonly QbSheet line;

            public QbSky(PawnRushSkillFx o, QbLook a)
            {
                this.o = o;
                this.a = a;
                t = new GameObject("Queen's sword in the sky").transform;
                t.SetParent(o.root, false);
                bool black = a.by.Team == ChessFight.Gameplay.Teams.Black;
                steel = o.QbPart(QueenBladeMesh.Steel(), black ? new Color(0.44f, 0.48f, 0.60f) : new Color(0.92f, 0.94f, 0.98f), "Steel", o.QbSteelMaterial(), t);
                var go = new GameObject("Light", typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(t, false);
                go.GetComponent<MeshFilter>().sharedMesh = QueenBladeMesh.Aura();
                aura = go.GetComponent<MeshRenderer>();
                aura.sharedMaterial = o.QbAuraMaterial();
                aura.shadowCastingMode = ShadowCastingMode.Off;
                aura.receiveShadows = false;
                line = new QbSheet(o, o.matQbPaint, "Queen's crack", 3);
                Blade(0f, 0f);
            }

            /// <summary>As much of it as <paramref name="k"/> says (0: her own sword, 1: up to the sky), its edges so bright.</summary>
            public void Blade(float k, float glow)
            {
                bool on = k > 0.005f;
                steel.Show(on);
                aura.enabled = on && glow > 0.01f;
                if (!on) return;
                float size = T.Sword * Mathf.Lerp(1f, T.SkyLong, k), wide = T.Sword * Mathf.Lerp(1.12f, T.SkyWide, k);
                // (Its guard stays where her sword has it.)
                t.SetPositionAndRotation(a.grip - a.Along * (T.Guard * (size - T.Sword)), a.blade);
                t.localScale = new Vector3(wide, wide * 0.5f, size);
                block.SetColor("_Color", Hdr(o.QueenGoldOf(a.by), glow));
                block.SetFloat("_Opacity", Mathf.Clamp01(0.4f * glow));
                aura.SetPropertyBlock(block);
            }

            /// <summary>The line down the middle of it, on the board: so wide, so bright.</summary>
            public void Line(float wide, float bright, float over)
            {
                if (bright <= 0.01f) { line.Hide(); return; }
                line.Begin();
                Vector3 right = Vector3.Cross(Vector3.up, a.dir);
                Color c = Hdr(Color.Lerp(o.QueenGoldOf(a.by), Color.white, 0.6f), bright);
                for (int i = 0; i < 12; i++)
                {
                    Vector3 p0 = At(i / 12f, over), p1 = At((i + 1) / 12f, over);
                    float w = wide * (0.8f + 0.2f * Mathf.Sin(o.Clock * 53f + i * 1.7f));
                    line.Quad(p0 - right * w, p1 - right * w, p1, p0, Color.black, c);
                    line.Quad(p0 + right * w, p1 + right * w, p1, p0, Color.black, c);
                }
                line.End(1f, 0f);
            }

            float rise = float.NaN;

            /// <summary>Along the line, <paramref name="u"/> 0 her feet, 1 its end: straight, whatever stands on the floor between.</summary>
            public Vector3 At(float u, float over)
            {
                if (float.IsNaN(rise))
                {
                    // (The slope of it: from the lower half of what is found on the way.)
                    float end = float.MaxValue;
                    for (float l = 0.55f; l < 1.01f; l += 0.15f) end = Mathf.Min(end, (o.stageFloor(a.point + a.dir * (T.MateFar * l), a.point.y) - a.point.y) / l);
                    rise = end;
                }
                Vector3 p = a.point + a.dir * (0.4f + (T.MateFar - 0.4f) * u);
                p.y = a.point.y + rise * u + over;
                return p;
            }

            /// <summary>The board has split: <paramref name="t"/> seconds ago. A wall of light out of the crack, running down it, falling in again.</summary>
            public void Burst(float t)
            {
                float gone = QbAt(t, 0.30f, 1.05f), k = (1f - gone) * (1f - gone);
                if (k <= 0.003f) { line.Hide(); return; }
                Color gold = o.QueenGoldOf(a.by), light = o.QueenLightOf(a.by), none = Color.black;
                Vector3 right = Vector3.Cross(Vector3.up, a.dir);
                line.Begin();
                const int Parts = 14;
                for (int i = 0; i < Parts; i++)
                {
                    float u0 = i / (float)Parts, u1 = (i + 1f) / Parts;
                    Vector3 p0 = At(u0, 0.02f), p1 = At(u1, 0.02f);
                    Color low = Color.Lerp(gold, light, 0.35f) * (0.95f * k), hot = Color.Lerp(light, Color.white, 0.4f) * (1.9f * k);
                    float h0 = High(u0), h1 = High(u1);
                    for (int side = -1; side <= 1; side++)
                    {
                        // (Three of them, leaning apart: it is as thick as it is high.)
                        Vector3 off = right * (0.20f * side), top = right * (0.95f * side) * (1f - 0.4f * gone);
                        line.Quad(p0 + off, p1 + off, p1 + off + top + Vector3.up * h1, p0 + off + top + Vector3.up * h0, low, none);
                    }
                    float w = 0.75f * (1f - 0.6f * gone);
                    line.Quad(p0, p1, p1 + right * w, p0 + right * w, hot, none);
                    line.Quad(p0, p1, p1 - right * w, p0 - right * w, hot, none);
                }
                line.End(1f, 0f);

                float High(float u) => (5.0f - 1.4f * u) * Kit.EaseOut(QbAt(t, u * 0.10f, u * 0.10f + 0.12f)) * (1f - 0.75f * gone) * (0.85f + 0.15f * Mathf.Sin(u * 37f + 5f * t));
            }

            public void Hide()
            {
                Blade(0f, 0f);
                line.Hide();
            }

            public void Destroy()
            {
                if (t != null) UnityEngine.Object.Destroy(t.gameObject);
                line.Destroy();
            }
        }

        /// <summary>It grows in three goes: when, and how much of it there is then.</summary>
        static readonly float[] QbGrowAt = { 0.24f, 0.44f, 0.64f }, QbGrowTo = { 0.14f, 0.42f, 1f };

        void QbMateWindShow(QbLook a)
        {
            EnsureQbLooks();
            var s = a.stage;
            s.star?.Hide();
            s.drop?.Hide();
            s.Lay(new QbBoard(this, a.point, a.dir, Clock, QbBoard.Lie.Long) { soft = a.look != T.LookDark });
            s.sky?.Destroy();
            s.sky = new QbSky(this, a);
            s.cries = s.cuts = 0;
            QbCutSound(0.18f);
            // (Into the silence, as it begins to lean.)
            QbSay(5, a.size * 0.76f);
        }

        void QbMateStep(QbLook a, float t, float d)
        {
            var s = a.stage;
            var b = s.board;
            var g = s.sky;
            if (b == null || g == null) return;
            float all = Mathf.Max(0.1f, a.size);
            Color gold = QueenGoldOf(a.by), light = QueenLightOf(a.by);
            s.thread.Hide();
            s.Before();
            s.Giant(default, Quaternion.identity, Vector3.one, 0f, 0f, default, default);
            switch (a.what)
            {
                case M.MateWind:
                {
                    float k = 0f, from = 0f;
                    for (int i = 0; i < 3; i++)
                    {
                        float at = all * QbGrowAt[i];
                        if (t < at) break;
                        k = Mathf.LerpUnclamped(from, QbGrowTo[i], Kit.EaseOutBack(QbAt(t, at, at + 0.30f)));
                        from = QbGrowTo[i];
                        if (!s.Beat(1 + i, true)) continue;
                        QbSound("QbSky", a.by, 0.45f + 0.22f * i, 1f + 0.13f * i);
                        RealFlash(a.grip + Vector3.up * 0.3f, 1f + 0.5f * i);
                        QbShock(a.point, 3f + 2f * i, light, 0.5f, 0.6f + 0.25f * i);
                        SparkBurst(a.grip + Vector3.up * 0.3f, 8 + 6 * i, gold, Vector3.up, 20f, 6f, 14f + 6f * i, 0.6f, 0.06f);
                        Shake(0.12f + 0.12f * i, 0.25f);
                    }
                    float sway = QbAt(t, all * 0.7f, all);
                    g.Blade(k, (1.1f + 0.9f * k) * (1f + 0.12f * Mathf.Sin(Clock * 21f)));
                    g.Line(0.16f, 0.5f + 1.2f * sway * k, 0.03f);
                    QbDarken(a, Mathf.Lerp(0.95f, 1.34f, QbSmooth(t, 0f, 0.4f)));
                    b.charge = Mathf.Lerp(-1f, T.MateRanks + 3f, QbAt(t, all * 0.22f, all * 0.88f));
                    s.Lamps(Color.Lerp(light, gold, 0.3f), 1.2f + 2.4f * k, 5.5f + 2f * k, 14f, 1.2f);
                    s.glow = 1.4f + 1.6f * k;
                    s.gather.Step(a.grip + Vector3.up * 0.5f, QbAt(t, all * 0.08f, all * 0.3f) * (1f - sway), Color.Lerp(gold, light, 0.3f), Clock, d, ViewCamera);
                    if (s.Beat(5, t > all * 0.50f)) QbCryNear(a, a.point + a.dir * 3f, 7, 0);
                    if (s.Beat(6, t > all * 0.80f)) QbCryNear(a, a.point + a.dir * 5f, 7, 1);
                    if (k > 0.5f && s.EveryB(t, 0.1f)) Shake(0.05f, 0.12f);
                    break;
                }
                case M.MateDrop:
                {
                    s.gather.Hide();
                    float u = QbAt(t, 0f, all);
                    QbDarken(a, 1.38f);
                    g.Blade(1f, 2.0f + 1.2f * u);
                    g.Line(0.16f + 0.3f * u, 1.7f + 2f * u, 0.03f);
                    s.Lamps(light, 3.2f, 7f, 14f, 1.4f);
                    s.glow = 3f;
                    break;
                }
                case M.MateLand:
                {
                    float swell = QbAt(t, all - 0.12f, all);
                    QbDarken(a, 1.45f);
                    g.Blade(1f, 0.35f + 3f * Mathf.Exp(-t * 8f) + 1.2f * swell);
                    // The light in the crack under it, seen through it: thin, and thinner.
                    g.Line(Mathf.Lerp(0.4f, 0.05f, Kit.EaseOut(QbAt(t, 0f, 0.25f))) + 0.4f * swell * swell, 1.8f + 2.5f * Mathf.Exp(-t * 9f) + 3f * swell, 0.55f);
                    s.Lamps(Color.Lerp(light, gold, 0.3f), 1.2f + 2f * swell, 6f, 11f, 1.3f);
                    s.glow = 0.5f;
                    if (s.Beat(1, t > all * 0.45f)) QbCryNear(a, a.point + a.dir * 3.5f, 0, 0);
                    break;
                }
                case M.MateSplit:
                {
                    g.Blade(0f, 0f);
                    g.Burst(t);
                    QbDarken(a, Mathf.Lerp(1.4f, 0.85f, QbSmooth(t, 0.4f, 0.9f)) * (1f - QbSmooth(t, 1.9f, 2.6f)));
                    s.Lamps(Color.Lerp(light, gold, 0.5f), 8f * Mathf.Exp(-t * 1.8f), 7.5f, 40f, 1.4f);
                    s.glow = 1.1f * Mathf.Exp(-t * 1.6f);
                    if (t < 1.1f && s.Every(t, 0.025f)) MoteBurst(g.At(Random.value, 0.1f), 2, new Color(1f, 0.6f, 0.2f), 0.4f, 2.6f, 0.9f, 1.2f, 0.07f);
                    if (s.Beat(1, t > 0.72f))
                    {
                        // The halves are down again.
                        Vector3 right = Vector3.Cross(Vector3.up, a.dir);
                        QbSoundAt("QbStones", g.At(0.4f, 0f), 0.8f, 0.75f);
                        Shake(0.6f, 0.4f);
                        for (int i = 0; i < 12; i++) RealPuff(g.At((i / 2 + 0.5f) / 6f, 0.1f) + right * ((i & 1) == 0 ? -1.1f : 1.1f), QbDust, 2, 0.9f, 0.7f, 0.8f, 0.5f, right * ((i & 1) == 0 ? -1.6f : 1.6f), 1f, 0.3f);
                    }
                    if (b.leaveAt < 0f && t > 2.0f) b.leaveAt = Clock;
                    break;
                }
                case QbLost:
                    // Knocked over: what stood in the sky goes out like a lamp.
                    if (s.Beat(1, true))
                    {
                        for (int i = 1; i < 6; i++) SparkBurst(a.grip + Vector3.up * (1.3f * i), 7, gold, Random.onUnitSphere, 90f, 1f, 5f, 0.7f, 0.06f);
                        QbPlay("QueenBladeSfx/QbSky", 0.5f, 0.55f, 0f);
                    }
                    g.Hide();
                    s.gather.Hide();
                    if (b.leaveAt < 0f) b.leaveAt = Clock;
                    b.charge = -1f;
                    s.Lamps(light, 0f);
                    s.glow = 0f;
                    break;
            }
            b.Step(Clock, 1f);
        }

        void QbMateDropShow(QbLook a)
        {
            if (a.stage.sky == null) return;
            QbSound("QbLean", a.by, 1f, 1f, Mathf.Max(0f, a.size - 0.55f));
        }

        void QbMateLandShow(QbLook a)
        {
            var s = a.stage;
            var g = s.sky;
            if (g == null || s.board == null) return;
            s.board.charge = 99f;
            s.board.goAt = Clock;
            s.board.stillAt = Clock + 0.14f;
            Color gold = QueenGoldOf(a.by), light = QueenLightOf(a.by);
            Vector3 right = Vector3.Cross(Vector3.up, a.dir);
            QbCutSound(0.05f);
            QbSoundAt("QbSlap", g.At(0.4f, 0f), 1f);
            HitStop(9f * Frame);
            Shake(1.3f, 0.5f);
            RealFlash(g.At(0.35f, 0.4f), 2.8f);
            for (int i = 0; i < 9; i++)
            {
                Vector3 at = g.At(i / 8f, 0.05f);
                for (int side = -1; side <= 1; side += 2)
                {
                    RealPuff(at + right * (side * 1.2f), QbDust, 2, 0.9f, 0.8f, 0.6f, 0.4f, right * (side * 3.4f), 1f, 0.32f);
                    RealChips(at + right * (side * 1.1f), right * side + Vector3.up * 0.7f, FloorColor(at), 3, 7f, 2f, null, 0.5f);
                    SparkBurst(at + right * (side * 1.1f), 4, gold, right * side + Vector3.up * 0.4f, 24f, 5f, 13f, 0.5f, 0.05f);
                }
                if (i % 3 == 1) QbShock(at, 4.5f, light, 0.45f, 1.1f);
            }
            if (!hush) UltFrames(ImpactSeq.Blow, g.At(0.3f, 0.9f), new UltShow { by = a.by }, null);
        }

        /// <summary>Under it: up he stands, 딱, on his square.</summary>
        void QbMateCutShow(QbLook a, SkillFxEvent e)
        {
            RealFlash(e.at, 0.9f);
            QbSoundAt("QbPin", e.at, 0.6f, 1.25f, T.MateStand);
        }

        /// <summary>Over he goes: 툭.</summary>
        void QbMateDownShow(QbLook a, SkillFxEvent e)
        {
            if (e.target == null) return;
            Vector3 floor = FloorUnder(e.target);
            int n = a.stage.cuts++;
            QbSoundAt("QbPin", e.at, 1f, 0.8f + 0.05f * (n % 5));
            RealPuff(floor + Vector3.up * 0.08f, QbDust, 3, 0.7f, 0.42f, 0.5f, 0.3f, Vector3.zero, 1f, 0.3f);
            RealThud(floor, 0.8f, 2, 0.25f, 4);
            Shake(0.12f, 0.15f);
            QbCry(e.target, 8, n, 0.12f, 0.1f, 1.7f);   // (each his own line, one after another)
        }

        void QbMateSplitShow(QbLook a)
        {
            var s = a.stage;
            var b = s.board;
            var g = s.sky;
            if (g == null || b == null) return;
            b.burstAt = Clock;
            Color gold = QueenGoldOf(a.by), light = QueenLightOf(a.by);
            Quaternion square = Quaternion.LookRotation(a.dir);
            Vector3 right = Vector3.Cross(Vector3.up, a.dir);
            bool beams = SwordPillarBuild();
            for (int r = 0; r <= T.MateRanks; r++)
            {
                if (!b.Has(r, 0)) continue;
                Vector3 at = b.Floor(r, 0);
                float wait = r * 0.010f;
                if (r > 0)
                    for (int side = -1; side <= 1; side += 2)
                    {
                        if (r % 3 != 0) QbSlab(at + right * (side * 0.22f), Vector3.up * Random.Range(6f, 11f) + right * (side * Random.Range(1.4f, 3.4f)), ((r + side) & 2) != 0, T.Square * Random.Range(0.45f, 0.75f), Random.Range(0.13f, 0.2f), wait, square);
                        SparkBurst(at + Vector3.up * 0.15f, 7, gold, Vector3.up + right * (side * 0.5f), 26f, 6f, 18f, 0.85f, 0.06f);
                    }
                if (beams && r % 2 == 0) anims.Add(new QbPillar(this, at, Color.Lerp(gold, light, 0.6f), 0.85f, Random.Range(8f, 11f), 1.35f, wait, 0.14f, Random.Range(0.55f, 0.8f)) { along = a.dir });
                if (r % 4 == 1) QbCrack(at, 2f, 3.2f, gold, 4.5f);
                if (r % 4 == 2) QbShock(at, 6.5f, light, 0.6f, 1.2f);
            }
            for (int i = 0; i < 4; i++) RealLight(g.At(0.1f + 0.28f * i, 1.7f), 14f, 0.8f, 9f, light);
            // What was the blade: gone in light.
            for (int i = 0; i < 14; i++) MoteBurst(g.At(i / 13f, 0.5f) + right * Random.Range(-0.9f, 0.9f), 4, light, 0.5f, 2.2f, 1f, 1.3f, 0.08f);
            RealFlash(g.At(0.3f, 1f), 3.8f);
            HitStop(11f * Frame);
            Shake(1.6f, 1.3f);
            if (!hush) UltFrames(ImpactSeq.Blow, g.At(0.3f, 1f), new UltShow { by = a.by }, null);
            QbSoundAt("QbSplit", g.At(0.35f, 0.5f), 1f);
        }
    }
}
