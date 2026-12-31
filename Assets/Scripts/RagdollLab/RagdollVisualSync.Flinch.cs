using UnityEngine;

namespace ChessFight.RagdollLab
{
    // R1237 (the user 12-31: "소드파이트에 타격감이 없어. 피격 모션도, 이펙트도 명확하지 않아 그냥 칼만 붕붕 휘두르는데 적이 넘어지는 것처럼 보여"):
    // a cut piece is seen knocked back at once. The bodies take half a second to topple and a quarter of one before it shows
    // (HIT_FEEL_PLAN.md section 2), so the blow and the fall did not look like cause and effect. Now the drawn piece snaps back about its feet,
    // away from the cutter, within two frames of the bite - in the held picture too (RagdollPawn.HoldVisual) - goes on a little as it
    // is let go, and eases out while the bodies' own fall catches up. A piece already lying is not turned.
    // Drawing only, the same on every screen: the bodies, the push, the knockdown and every time of the cut are untouched (R1025).
    public partial class RagdollVisualSync
    {
        const float FlinchTurn = 27f;      // degrees back at the most
        const float FlinchShift = 0.07f;   // m back along the floor at the most
        const float FlinchSnap = 0.035f;   // s until most of it is there
        const float FlinchHeld = 0.1f;     // s that it stays so (as long as the picture is held, SwordFightSkillFx.CutHoldFrames)
        const float FlinchPeak = 0.16f;    // s until all of it is
        const float FlinchOver = 0.5f;     // s until none of it is left

        float flinchAt = -10f;
        Vector3 flinchAway = Vector3.forward, flinchFoot;
        float flinchUp;                    // 0..1: how upright it stands
        Vector3[] flinchPos;               // the skeleton as drawn without it
        Quaternion[] flinchRot;

        /// <summary>Knock the drawn piece back along <paramref name="away"/> (a cut landing on it, now).</summary>
        public void Flinch(Vector3 away)
        {
            away.y = 0f;
            if (away.sqrMagnitude < 1e-4f || pawn == null || !isActiveAndEnabled) return;
            Setup();
            // The picture may be held from now on: it is turned from what is drawn now (still knocked back by the last cut: from before that).
            if (!Flinching) KeepPose();
            flinchAway = away.normalized;
            flinchAt = Time.unscaledTime;
        }

        /// <summary>It is being drawn knocked back.</summary>
        internal bool Flinching => flinchPos != null && Time.unscaledTime - flinchAt < FlinchOver;

        /// <summary>A point and a turn of the piece as its bodies have them, to where they are drawn while it is knocked back
        /// (a client's sword, which goes with the body and not with the drawn hand).</summary>
        internal void AddFlinch(ref Vector3 position, ref Quaternion rotation)
        {
            if (!Flinching) return;
            FlinchNow(out Quaternion turn, out Vector3 shift);
            position = flinchFoot + shift + turn * (position - flinchFoot);
            rotation = turn * rotation;
        }

        static float FlinchShare(float t)
        {
            if (t < FlinchSnap) return 0.75f * t / FlinchSnap;
            if (t < FlinchHeld) return 0.75f;
            if (t < FlinchPeak) return Mathf.Lerp(0.75f, 1f, (t - FlinchHeld) / (FlinchPeak - FlinchHeld));
            return 1f - Mathf.SmoothStep(0f, 1f, (t - FlinchPeak) / (FlinchOver - FlinchPeak));
        }

        void FlinchNow(out Quaternion turn, out Vector3 shift)
        {
            // half a frame on, so that the first frame drawn after the bite shows it already
            float share = FlinchShare(Time.unscaledTime - flinchAt + 0.008f) * flinchUp;
            turn = Quaternion.AngleAxis(FlinchTurn * share, Vector3.Cross(Vector3.up, flinchAway));
            shift = flinchAway * (FlinchShift * share);
        }

        void KeepPose()
        {
            if (flinchPos == null || flinchPos.Length != entries.Length)
            {
                flinchPos = new Vector3[entries.Length];
                flinchRot = new Quaternion[entries.Length];
            }
            for (int i = 0; i < entries.Length; i++)
            {
                Transform t = stretch[i] != null ? stretch[i] : entries[i].bone;
                if (t != null) t.GetPositionAndRotation(out flinchPos[i], out flinchRot[i]);
            }
            Transform hips = pawn.Hips.transform;
            flinchFoot = hips.position - Vector3.up * pawn.standHeight;
            flinchUp = Mathf.Clamp01(Vector3.Dot(hips.up, Vector3.up));
        }

        /// <summary>Over the skeleton as it was just posed, or over the one last drawn while the picture is held. False: nothing to do.</summary>
        bool DrawFlinch(bool held)
        {
            if (!Flinching) return false;
            if (!held) KeepPose();
            FlinchNow(out Quaternion turn, out Vector3 shift);
            // Parents first, as the entries are; a bone that is only turned keeps its place on its parent.
            for (int i = 0; i < entries.Length; i++)
            {
                Transform t = stretch[i] != null ? stretch[i] : entries[i].bone;
                if (t == null) continue;
                Quaternion rotation = turn * flinchRot[i];
                if (stretch[i] != null || entries[i].setPosition) t.SetPositionAndRotation(flinchFoot + shift + turn * (flinchPos[i] - flinchFoot), rotation);
                else t.rotation = rotation;
            }
            return true;
        }
    }
}
