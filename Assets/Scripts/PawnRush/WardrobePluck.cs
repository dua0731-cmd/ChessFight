using System.Collections.Generic;
using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // The pluck of a tooth of the royal wardrobe's music box (R968, beat 5): while the tooth's tip springs up
    // (RoyalWardrobeRules.SincePluck under PluckUp - the clock's, the same on every PC), whoever stands on the tooth is
    // thrown straight up, as fast as the Rules say for where it stands (PluckSpeedAt: all of PluckSpeed at the tip, nothing
    // at the root), once a pluck. "Stands on it": its hips are over the tooth's top, inside the tooth's outline, and no
    // higher than a standing pawn's a little way into a jump - so a jump timed to the wave clears it.
    //
    // It rides the tooth's WardrobeMover root: the tooth's top is this object's y = 0, the root line z = 0, the tip z =
    // `length`. Not a YardImpact: that one's push is flat and its lift one number, while a tooth throws up and by the
    // radius. Given on the PC that simulates the characters (YardKit.Movable), in FixedUpdate.
    public sealed class WardrobePluck : MonoBehaviour
    {
        // How far over the tooth's top a pawn's hips may be and still be thrown, and the outline's margin.
        const float Margin = .15f, MinThrow = .3f;

        [Tooltip("The tooth (RoyalWardrobeRules.ToothAngle index)")]
        [SerializeField] int tooth;
        [SerializeField] WardrobeRound round;
        [SerializeField] float length = 7f, rootWide = 2.4f, tipWide = .5f;

        static readonly Collider[] found = new Collider[256];
        readonly HashSet<ICharacterDriver> thrown = new HashSet<ICharacterDriver>();

        public int Tooth => tooth;
        // Characters thrown since it woke (the checks and the bots read it).
        public int Thrown { get; private set; }

        static float Reach => (float)(RoyalWardrobeRules.PawnHips + RoyalWardrobeRules.PluckClear);

        public void Configure(int tooth, WardrobeRound round, float length, float rootWide, float tipWide)
        {
            this.tooth = tooth;
            this.round = round;
            this.length = length;
            this.rootWide = rootWide;
            this.tipWide = tipWide;
        }

        void FixedUpdate()
        {
            if (!ObstacleClock.Authority) return;
            int song = RoyalWardrobeRules.Song(round != null ? round.Seed : 0);
            // Between plucks the list empties: the next pluck may throw everyone again.
            if (RoyalWardrobeRules.SincePluck(song, tooth, ObstacleClock.Now) >= RoyalWardrobeRules.PluckUp)
            {
                thrown.Clear();
                return;
            }
            float reach = Reach;
            Vector3 centre = transform.TransformPoint(new Vector3(0f, reach * .5f, length * .5f));
            var half = new Vector3(rootWide * .5f + Margin, reach * .5f + .3f, length * .5f + Margin);
            int n = Physics.OverlapBoxNonAlloc(centre, half, found, transform.rotation, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                if (!YardKit.Movable(found[i], out var driver, out var hits) || thrown.Contains(driver)) continue;
                Vector3 hips = driver.FollowTarget != null ? driver.FollowTarget.position : found[i].bounds.center;
                Vector3 local = transform.InverseTransformPoint(hips);
                if (local.z < -Margin || local.z > length + Margin || local.y < 0f || local.y > reach) continue;
                float wide = Mathf.Lerp(rootWide, tipWide, Mathf.Clamp01(local.z / length)) * .5f + Margin;
                if (Mathf.Abs(local.x) > wide) continue;
                thrown.Add(driver);
                float speed = (float)RoyalWardrobeRules.PluckSpeedAt(RoyalWardrobeRules.ToothRoot - local.z);
                if (speed < MinThrow) continue;
                hits.ApplyHit(Vector3.up * speed, 0f, 0f, false);
                YardKit.ReportHit(driver, this, Vector3.up * speed, 0f);
                Thrown++;
            }
        }
    }
}
