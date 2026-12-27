using System;
using ChessFight.Gameplay;
using UnityEngine;
using T = ChessFight.PawnRush.RoyalJewelWorkshopTimes;

namespace ChessFight.PawnRush
{
    public static partial class RoyalJewelWorkshopTimes
    {
        // ------------------------------------------------------------------ ④ ⑤end the polishing arms (R1123, 12-20)
        // The user, after the first run: "3번은 하나로 묶어서 제안을 빛 빛2 빛3 하면 너무 정신이 없어", then "연마 팔로 해주고" -
        // one device for the lights instead of one per light: none on light 1 (the first ride), one on light 2, two on
        // light 3. Each hangs from a rod out of the ceiling over the light's second leg (mirror -> frame), ArmAt of the way
        // along that leg, and swings across the light like a pendulum, there and back in ArmT: its pad sweeps ArmAmp to
        // either side of the light's middle (past the light's edge, SideOut). A rider who passes it with the pad within
        // ArmHit across is knocked out of the light - ArmKnockV aside, ArmKnockUp up, and like anyone who leaves a light
        // before its end it keeps none of its speed along it (FallKeep): it drops into the vat under the arm, not on along
        // the light onto a loft (RoyalJewelWorkshopValidation E9 throws one each way and sees where it lands; with the
        // speed kept, light 3's second arm put one on the polishing loft ahead). Light 3's two swing
        // half a swing apart, so the open half changes between them. Dodged with the ride's own A / D (nothing new to
        // learn); seen coming because the camera turns along the light (OrbitCamera.Steer).
        public const float ArmT = 4f, ArmAmp = 1.75f, ArmHang = 3.4f, ArmHit = .8f, ArmAlong = .45f, ArmKnockV = 3f, ArmKnockUp = 1f;
        public const float ArmPadW = 1f, ArmPadH = 1.1f, ArmPadD = .5f;
        public static readonly int[] ArmLight = { JewelBeam.Swinging, JewelBeam.Loop, JewelBeam.Loop };
        public static readonly float[] ArmAt = { .35f, .35f, .65f }, ArmPhase = { 0f, 0f, .5f };

        // Where arm k's pad is across its light at t: metres to the light's right of its middle (Cross(up, the way)).
        public static float ArmSide(int k, double t) => ArmAmp * Mathf.Sin((float)(2.0 * Math.PI * Mod(t / ArmT + ArmPhase[k], 1.0)));

        // Seconds a rider who joined a light at `from` (at JoinV) takes to reach `to` along it at `speed` (eased up at
        // RideAccel; the easing down to the landing is not reached by then): the checks time their stand-ins with it.
        public static float RideReach(float from, float to, float speed = RideV)
        {
            float d = Mathf.Max(0f, to - from), up = (speed - JoinV) / RideAccel, upS = (speed + JoinV) * .5f * up;
            if (d <= upS) return (-JoinV + Mathf.Sqrt(JoinV * JoinV + 2f * RideAccel * d)) / RideAccel;
            return up + (d - upS) / speed;
        }
    }

    // ④ ⑤end One polishing arm over a light's second leg: a rod from the ceiling, a hub and the arm swinging on it with its
    // purple pad (pictures, no collider), posed on the clock on every PC. Who it knocks out is judged where the riders are
    // moved (LightRides, ObstacleClock.Authority). This object sits at the workshop's origin (its frame); `swing` turns
    // about the leg's way (its parent, the hub, looks along it).
    public sealed class PolishArm : MonoBehaviour, IWorkshopPicture
    {
        [SerializeField] int index;
        [SerializeField] JewelBeam beam;
        [SerializeField] Transform swing;

        public int Index => index;
        public JewelBeam Beam => beam;
        public LightRides.Way Way => beam != null ? beam.Way : null;

        // How far along its light's way the arm hangs (on the second leg, ArmAt of it).
        public float S
        {
            get
            {
                var w = Way;
                return w == null || w.at.Length < 3 ? 0f : w.at[1] + T.ArmAt[index] * (w.at[2] - w.at[1]);
            }
        }

        public void Configure(int arm, JewelBeam light, Transform pivot)
        {
            index = arm;
            beam = light;
            swing = pivot;
        }

        // Whether a rider who moved from sFrom to sTo along this arm's way, `side` across it, meets the pad at t.
        public bool Hits(float sFrom, float sTo, float side, double t)
        {
            float s = S;
            if (sTo < s - T.ArmAlong || sFrom > s + T.ArmAlong) return false;
            return Mathf.Abs(side - T.ArmSide(index, t)) < T.ArmHit;
        }

        void LateUpdate() => PosePicture(ObstacleClock.Now);

        public void PosePicture(double time)
        {
            if (swing == null) return;
            float side = T.ArmSide(index, time);
            swing.localRotation = Quaternion.Euler(0f, 0f, Mathf.Asin(Mathf.Clamp(side / T.ArmHang, -1f, 1f)) * Mathf.Rad2Deg);
        }
    }
}
