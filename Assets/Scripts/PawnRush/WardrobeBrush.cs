using System.Collections.Generic;
using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // A brush of the royal wardrobe's robe rails (R968, beat 4): whoever has a part inside this object's box - a pawn hanging
    // on a robe that passes through it - lets go of what it holds and is nudged `push` along `away` (out from the rail), no
    // knockdown, once every `again` seconds. The low brush and the covers stand still; the travelling brush's box rides a
    // WardrobeMover whose height is the Rules' (RoyalWardrobeRules.Brush2Bottom), so where it sweeps is the clock's, the same
    // on every PC.
    //
    // Not a YardImpact and not a ClimbPeel: a pawn on a wall is kinematic from head to foot (RagdollPawn.ApplyClimbPose), and
    // both judge only characters YardKit.Movable passes, which leaves the kinematic ones out (VaultDrawerPunch's header tells
    // the story). So this looks for whoever overlaps its box every physics step (Physics.OverlapBox: kinematic or not), on
    // the PC that runs the obstacles (ObstacleClock.Authority), and hands the hit through IHitReceiver - RagdollPawn.TakeHit
    // lets go of the wall first, then pushes, and ignores network puppets. Given in FixedUpdate, never in a physics callback
    // (a hit lets go of what the hands hold: HANDOFF absolute rule 14).
    //
    // Its box is the BoxCollider on this object (a trigger, read only for its place and size). Configure before Awake.
    [RequireComponent(typeof(BoxCollider))]
    public sealed class WardrobeBrush : MonoBehaviour
    {
        [Tooltip("The rail it stands on (1 or 2)")]
        [SerializeField] int rail = 1;
        [Tooltip("A cover that takes the whole robe (true) or a brush that takes a band of it (false)")]
        [SerializeField] bool cover;
        [Tooltip("The nudge's way in this object's frame: out from the rail")]
        [SerializeField] Vector3 away = Vector3.forward;
        [Tooltip("Seconds before the same character can be brushed off again")]
        [SerializeField] float again = 1f;

        static readonly Collider[] found = new Collider[256];
        readonly Dictionary<ICharacterDriver, float> last = new Dictionary<ICharacterDriver, float>();
        BoxCollider box;

        public int Rail => rail;
        public bool Cover => cover;
        // Characters brushed off since it woke (the checks and the bots read it): hits handed out, an upper bound of pawns
        // moved (IHitReceiver.ApplyHit tells nothing back).
        public int Brushed { get; private set; }

        // The nudge (world, m/s): BrushPush flat along `away`.
        public Vector3 Push
        {
            get
            {
                var flat = transform.TransformDirection(away);
                flat.y = 0f;
                return flat.sqrMagnitude > 1e-6f ? flat.normalized * (float)RoyalWardrobeRules.BrushPush : Vector3.zero;
            }
        }

        public void Configure(int rail, bool cover, Vector3 awayLocal)
        {
            this.rail = rail;
            this.cover = cover;
            away = awayLocal.sqrMagnitude > 1e-6f ? awayLocal.normalized : Vector3.forward;
        }

        void Awake()
        {
            box = GetComponent<BoxCollider>();
            box.isTrigger = true;
        }

        void FixedUpdate()
        {
            if (!ObstacleClock.Authority || box == null) return;
            var t = box.transform;
            Vector3 centre = t.TransformPoint(box.center), half = Vector3.Scale(box.size, YardKit.Abs(t.lossyScale)) * .5f;
            int n = Physics.OverlapBoxNonAlloc(centre, half, found, t.rotation, ~0, QueryTriggerInteraction.Ignore);
            if (n == 0) return;
            var push = Push;
            float now = Time.time;
            for (int i = 0; i < n; i++)
            {
                var driver = found[i].GetComponentInParent<ICharacterDriver>();
                if (driver == null) continue;
                if (last.TryGetValue(driver, out float before) && now - before < again) continue;
                var hits = found[i].GetComponentInParent<IHitReceiver>();
                if (hits == null) continue;
                last[driver] = now;
                hits.ApplyHit(push, 0f, 0f, true);
                YardKit.ReportHit(driver, this, push, 0f);
                Brushed++;
            }
            if (last.Count > 64) Forget(now);
        }

        // Characters long gone (a destroyed pawn's entry would stay for ever).
        void Forget(float now)
        {
            var old = new List<ICharacterDriver>();
            foreach (var pair in last)
                if (now - pair.Value > again * 4f || (pair.Key is Object o && o == null)) old.Add(pair.Key);
            foreach (var key in old) last.Remove(key);
        }
    }
}
