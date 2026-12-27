using ChessFight.Gameplay;
using UnityEngine;
using B = ChessFight.PawnRush.RoyalJewelWorkshopBuilder;
using T = ChessFight.PawnRush.RoyalJewelWorkshopTimes;

namespace ChessFight.PawnRush
{
    // R1123 12-27 (the user: "나머지 번호 작업하자"), signs 3 to 7 of the list. Sign 3 here: the stone-saw carts (B4, C24 - C30).
    // Each of the three runs on the clock (RoyalJewelWorkshopTimes.CartX): rolls to the saw at the east wall (C24, over the rail's
    // joints C25), the blade spinning up as it comes (C26), the cut for as long as it stands there (C27) and the blade running down
    // (C28); its chain snaps taut CartLead before it is pulled back - the warning (B4) - faster and louder than it went, and it
    // stops at the lip (C29). Whoever it pushes (C30) is known only where that is judged: CourseHitSound.
    public sealed partial class RoyalJewelWorkshopSound
    {
        // The workshop's kinds of course hit (CourseHitSound's `kind`, sent as a byte; the kitchen uses 90 - 99, the rook rampart
        // 110 - 112, the wardrobe 120 on).
        public const int HitCart = 100, HitArm = 101, FellVat = 102, FellTrough = 103, FellDust = 104, FellThud = 105;

        const float SawAt = T.CartLoad + T.CartGo, BackAt = SawAt + T.CartSaw;
        const float WarnLead = .03f, SpinLead = .5f, StopLead = .02f;   // bake.py's `lead`
        const float RollMost = 1.5f * (T.CartEEnd - T.CartWEnd) / T.CartBack;   // m/s, pulled back at its fastest (T.Ease)
        static readonly float[] Joints = { .7f, 1.9f, 3.1f };          // m from the lip's end of its run
        readonly AudioSource[] rolls = new AudioSource[3];
        readonly float[] cartAt = { float.NaN, float.NaN, float.NaN };

        void FindCarts()
        {
            for (int c = 0; c < rolls.Length; c++)
            {
                rolls[c] = Loop("JwCartRoll", Cart(c, 0.0), 3f, 22f);
                if (rolls[c] != null) rolls[c].time = rolls[c].clip.length * c / rolls.Length;
            }
        }

        Vector3 Cart(int c, double now, float up = .8f) => frame.TransformPoint(new Vector3(T.CartX(c, now), B.SawY + up, T.CartZ[c]));

        // `from` < `to`: this frame's step of the clock, or `to` twice when it stood still or jumped.
        void Carts(double from, double to, float dt)
        {
            for (int c = 0; c < rolls.Length; c++)
            {
                float a = (float)T.Mod(from + T.CartAt[c], T.CartT), b = (float)T.Mod(to + T.CartAt[c], T.CartT), x = T.CartX(c, to);
                float speed = dt > 1e-4f && !float.IsNaN(cartAt[c]) ? Mathf.Abs(x - cartAt[c]) / dt : 0f, was = cartAt[c];
                cartAt[c] = x;
                float run = Mathf.Clamp01(speed / RollMost);
                Turn(rolls[c], "JwCartRoll", Cart(c, to), speed < .08f ? 0f : Mathf.Lerp(.25f, 1f, run), Mathf.Lerp(.82f, 1.12f, run), dt);
                if (to <= from) continue;

                Vector3 saw = frame.TransformPoint(new Vector3(B.HallX1 - 1f, B.SawY + 2.2f, T.CartZ[c]));
                if (Crossed(a, b, BackAt - RoyalJewelWorkshopFx.CartLead - WarnLead)) Play("JwCartWarn", Cart(c, to), 3f, 24f);
                if (Crossed(a, b, SawAt - SpinLead)) Play("JwSawSpin", saw, 3f, 24f);
                if (Crossed(a, b, SawAt)) Play("JwSawCut", saw, 3f, 28f);
                if (Crossed(a, b, BackAt)) Play("JwSawDown", saw, 3f, 18f);
                if (Crossed(a, b, T.CartT - StopLead)) Play("JwCartStop", Cart(c, to), 3f, 24f);
                foreach (float joint in Joints)
                {
                    float at = T.CartWEnd + joint;
                    if ((was < at) != (x < at)) Play(Take("JwRailJoint", 3), Cart(c, to, .2f), 2f, 12f, Mathf.Lerp(.6f, 1f, run));
                }
            }
        }

        // C30, C33: a cart's push and a pad's knock; D1 - D3, C16: the falls (Fell). On every PC as it shows them.
        void OnHeard(int kind, Vector3 at, float strength)
        {
            if (!ready) return;
            if (kind == HitCart) Play("JwCartHit", at, 3f, 28f);
            else if (kind == HitArm) Play("JwArmHit", at, 3f, 28f);
            else if (kind == FellVat) Play(Splash + new[] { "", "2", "3" }[Random.Range(0, 3)], at, 4f, 28f, 1f, .82f);
            else if (kind == FellTrough) Play(Take("JwTroughSplash", 3), at, 3f, 24f);
            else if (kind == FellDust) Play(Take("JwPitPoof", 2), at, 3f, 24f);
            else if (kind == FellThud) Play("JwPitThud", at, 4f, 24f);
        }

        // For the check: how loud cart c's wheels are now, of their own volume.
        public float Rolling(int c) => rolls[c] != null ? rolls[c].volume / VolumeOf("JwCartRoll") : 0f;
    }
}
