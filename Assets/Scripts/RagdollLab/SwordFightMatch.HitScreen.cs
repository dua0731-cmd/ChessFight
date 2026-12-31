using ChessFight.Game;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// R1107 (팀 12-16, 박승규 목록 5번: "소드 파이트 스킬로 인한 타격 시 각 플레이어 화면에 그려지는 드로우 콜"): when an enemy's
    /// skill (F, E or the ultimate) lands on the piece played on this PC, this screen - and only this screen - shows it:
    /// the edges flush red for a moment and a bright red arc on the side the blow came from. Everyone else's screen is
    /// unchanged, so each player sees the hits on themselves. R1237 (the user 12-31, no hit feel): a sword's cut does too,
    /// weaker and shorter than a skill (it was left out until then).
    /// <list type="bullet">
    /// <item>Every PC already hears every skill moment (SwordFightSkills.Fx, OnSkillFx; the ultimates through
    /// RagdollPawn.SkillFx, OnRushFx), so nothing new goes over the wire and the protocol stays as it is.</item>
    /// <item>Drawn in IMGUI under the glass HUD (OnGUI, SwordFightMatch.Hud.cs). Settings → 접근성 → 번쩍임 줄이기
    /// (GameSettings.FlashScale) dims it to 30 %.</item>
    /// <item>The numbers (how long, how red) are first guesses; nobody has seen it in Unity yet.</item>
    /// </list>
    /// </summary>
    public sealed partial class SwordFightMatch
    {
        /// <summary>How long a hit's red lasts (s): a skill's, and an ultimate's.</summary>
        const float HitScreenTime = 0.55f, HitScreenUltTime = 0.85f;
        /// <summary>The edges' red at its peak (alpha), a skill's and an ultimate's.</summary>
        const float HitScreenEdge = 0.55f, HitScreenUltEdge = 0.75f;
        /// <summary>R1237: a sword's cut: how long, how red.</summary>
        const float HitScreenCutTime = 0.35f, HitScreenCutEdge = 0.36f;
        static readonly Color HitScreenRed = new Color(0.86f, 0.08f, 0.06f);

        float hitScreenAt = -10f, hitScreenLength, hitScreenPeak;
        Vector3 hitScreenFrom;
        bool hitScreenHasFrom;

        /// <summary>A skill moment on any PC: a blow on this PC's own piece by an enemy's F or E starts the red.</summary>
        void HitScreenSkill(SfFxEvent e)
        {
            if (!HitScreenKind(e.kind) || e.target == null) return;
            var by = e.by != null ? e.by.Pawn : null;
            HitScreenNote(e.target, by, e.at, e.kind == SfFxKind.UltHit);
        }

        /// <summary>An ultimate's blow (Pawn Rush's driven ultimates in Sword Fight, OnRushFx) on this PC's own piece.</summary>
        void HitScreenRush(SkillFxEvent e)
        {
            if (e.kind != SkillFxKind.UltStrike || e.target == null) return;
            HitScreenNote(e.target, e.by, e.target.Hips.position, true);
        }

        /// <summary>R1237: a sword's cut on this PC's own piece (SwordFightPawn.Cut, every PC).</summary>
        void HitScreenCut(SwordFightPawn victim, SwordFightPawn by)
        {
            if (victim == null || victim.Pawn == null) return;
            HitScreenNote(victim.Pawn, by != null ? by.Pawn : null, victim.Pawn.Hips.position, HitScreenCutTime, HitScreenCutEdge);
        }

        void HitScreenNote(RagdollPawn target, RagdollPawn by, Vector3 at, bool ultimate) =>
            HitScreenNote(target, by, at, ultimate ? HitScreenUltTime : HitScreenTime, ultimate ? HitScreenUltEdge : HitScreenEdge);

        void HitScreenNote(RagdollPawn target, RagdollPawn by, Vector3 at, float length, float peak)
        {
            var me = LocalPawn();
            if (me == null || target != me) return;
            if (by != null && (by == me || by.Team == me.Team)) return;
            float now = Time.unscaledTime;
            // A second blow while the first still shows: start again, never weaker than what is left of the first.
            float left = HitScreenLevel(now);
            hitScreenAt = now;
            hitScreenLength = length;
            hitScreenPeak = Mathf.Max(peak, left);
            hitScreenHasFrom = by != null;
            hitScreenFrom = by != null ? by.Hips.position : at;
        }

        /// <summary>The F, E and ultimate moments that land on a piece (target = the piece hit). Not the sword's own
        /// (ChargedHit), not a block (SwordBlocked), not the bishop's slow (it follows its pin).</summary>
        static bool HitScreenKind(SfFxKind kind)
        {
            switch (kind)
            {
                case SfFxKind.KingCounterHit: case SfFxKind.KingRepel: case SfFxKind.KingLandHit:
                case SfFxKind.QueenHit: case SfFxKind.QueenCut:
                case SfFxKind.RookHit:
                case SfFxKind.BishopPin: case SfFxKind.BishopHit: case SfFxKind.BishopSlideHit: case SfFxKind.BishopCatch:
                case SfFxKind.KnightHit: case SfFxKind.KnightKickHit:
                case SfFxKind.PawnHit: case SfFxKind.PawnBounce:
                case SfFxKind.UltHit:
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>0..peak: a quick rise (0.06 s) and an eased fall over the rest.</summary>
        float HitScreenLevel(float now)
        {
            float t = now - hitScreenAt;
            if (t < 0f || t >= hitScreenLength || hitScreenLength <= 0f) return 0f;
            const float rise = 0.06f;
            float k = t < rise ? t / rise : 1f - (t - rise) / (hitScreenLength - rise);
            return hitScreenPeak * k * k;
        }

        /// <summary>OnGUI (pixels, before the glass HUD): the red edges and the arc towards the blow.</summary>
        void DrawHitScreen(float w, float h)
        {
            if (Event.current.type != EventType.Repaint) return;
            var me = game != null ? game.Local : null;
            if (me == null || !me.Alive || !Live(view.Phase)) return;
            float level = HitScreenLevel(Time.unscaledTime) * GameSettings.FlashScale;
            if (level <= 0.004f) return;

            var old = GUI.color;
            GUI.color = new Color(HitScreenRed.r, HitScreenRed.g, HitScreenRed.b, level);
            GUI.DrawTexture(new Rect(0f, 0f, w, h), Baked("hitEdges", HitEdgesTex));
            GUI.color = old;

            // The arc: the blow's side, measured round the camera's forward on the ground (0 = in front, top of the screen).
            if (!hitScreenHasFrom) return;
            var cam = game.CameraRig != null ? game.CameraRig.Cam : Camera.main;
            if (cam == null) return;
            Vector3 way = hitScreenFrom - me.Pawn.Hips.position;
            Vector3 fwd = cam.transform.forward, right = cam.transform.right;
            fwd.y = 0f; right.y = 0f; way.y = 0f;
            if (way.sqrMagnitude < 0.01f || fwd.sqrMagnitude < 1e-4f) return;
            float angle = Mathf.Atan2(Vector3.Dot(way, right.normalized), Vector3.Dot(way, fwd.normalized)) * Mathf.Rad2Deg;
            float r = 0.36f * Mathf.Min(w, h), arcW = 0.42f * Mathf.Min(w, h), arcH = 0.07f * Mathf.Min(w, h);
            var pivot = new Vector2(w * 0.5f, h * 0.5f);
            var keep = GUI.matrix;
            GUIUtility.RotateAroundPivot(angle, pivot);
            GUI.color = new Color(1f, 0.16f, 0.1f, Mathf.Clamp01(level * 1.5f));
            GUI.DrawTexture(new Rect(pivot.x - arcW * 0.5f, pivot.y - r - arcH * 0.5f, arcW, arcH), Baked("hitArc", HitArcTex));
            GUI.matrix = keep;
            GUI.color = old;
        }

        /// <summary>White, clear in the middle and full at the edges and corners (GUI.color tints it red).</summary>
        static Texture2D HitEdgesTex()
        {
            const int n = 128;
            var t = NewTex(n, n);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float u = Mathf.Abs((x + 0.5f) / n - 0.5f) * 2f, v = Mathf.Abs((y + 0.5f) / n - 0.5f) * 2f;
                    // Closer to the edges than the round vignette: the middle 60 % stays clear for the fight.
                    float d = Mathf.Max(u, v) * 0.7f + new Vector2(u, v).magnitude * 0.3f;
                    float a = Mathf.Clamp01((d - 0.6f) / 0.4f);
                    t.SetPixel(x, y, new Color(1f, 1f, 1f, a * a * (3f - 2f * a)));
                }
            t.Apply();
            return t;
        }

        /// <summary>A soft crescent, its bulge towards the top (outward once rotated), brightest in the middle.</summary>
        static Texture2D HitArcTex()
        {
            const int w = 128, h = 32;
            var t = NewTex(w, h);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float u = (x + 0.5f) / w * 2f - 1f;            // -1..1 across
                    float v = (y + 0.5f) / h;                       // 0 bottom .. 1 top
                    float centre = 0.35f + 0.45f * (1f - u * u);    // the band's middle bows up in the middle
                    float band = Mathf.Clamp01(1f - Mathf.Abs(v - centre) / 0.22f);
                    float ends = Mathf.Clamp01(1f - Mathf.Abs(u));
                    float a = band * band * Mathf.Sqrt(ends);
                    t.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            t.Apply();
            return t;
        }
    }
}
