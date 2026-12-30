using System.Collections.Generic;
using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;
using Object = UnityEngine.Object;
using R = ChessFight.Network.RoyalWardrobeRules;

namespace ChessFight.PawnRush
{
    // The two scent bottles on the royal wardrobe's tray (R1202; RoyalWardrobeRules.Meets.cs), where the two lanes meet: whoever
    // dives onto a bottle's rubber bulb sets it off. It swells for a moment, puffs along the hat boxes that lead off the tray on
    // its side and drives off everybody there, whichever team, then gets its breath back.
    //
    // What a player does sets it off, not the shared clock (as WardrobeDoors): the authority (offline, or the host) sees the
    // dive and gives the hits, and online the host sends each bottle in one byte of the course state (RoyalWardrobeRules.ScentCode:
    // the time since its bulb was pressed). Every PC draws bottle, bulb and puff from that time. The times are kept on the
    // obstacle clock, which all PCs share, so a late word moves nothing and a new host goes on from what was heard.
    //
    // Whom a puff finds is the Rules' answer for where a character's hips are, in the section's frame. Someone kinematic (a
    // climber) is looked for as well: this looks itself (Physics.Overlap...), as WardrobeSpray does.
    public sealed class WardrobeScent : MonoBehaviour, ISectionPart, ISectionNetPart
    {
        // A word that differs from what this PC has by less than this is the same press (a step of the byte and the clocks' slack).
        const double Slack = .15;

        [SerializeField] Transform frame;
        [SerializeField] Transform[] bulbs = new Transform[0], bodies = new Transform[0], mists = new Transform[0];

        readonly double[] pressed = new double[R.BottleCount];      // ObstacleClock time; NaN: ready
        static readonly Collider[] found = new Collider[256];
        readonly HashSet<ICharacterDriver> scented = new HashSet<ICharacterDriver>();
        readonly Dictionary<ICharacterDriver, float> last = new Dictionary<ICharacterDriver, float>();

        // Bulbs pressed and hits given since the round began (on the PC that judges; the checks and the bots read them).
        public int Presses { get; private set; }
        public int Hits { get; private set; }

        // Per bottle, its pictures: the bulb (squeezed about its own middle), the body (swells about its foot), the puff (grows
        // from the nozzle). On an inactive object, before Awake.
        public void Configure(Transform frame, Transform[] bulbs, Transform[] bodies, Transform[] mists)
        {
            this.frame = frame;
            this.bulbs = bulbs;
            this.bodies = bodies;
            this.mists = mists;
        }

        void Awake() => Rest();

        public void OnSection(PawnRushSection section) => Rest();

        void Rest()
        {
            for (int i = 0; i < pressed.Length; i++) pressed[i] = double.NaN;
            Presses = Hits = 0;
            last.Clear();
            Show();
        }

        /// <summary>Seconds since a bottle's bulb was pressed; negative: it is ready.</summary>
        public double Since(int bottle)
        {
            double since = ObstacleClock.Now - pressed[bottle];
            return since >= 0 && since < R.ScentCycle ? since : -1;      // (not a number: ready)
        }

        /// <summary>What a dive onto its bulb does, if the bottle is ready. The checks call it to try one without a pawn.</summary>
        public bool Press(int bottle)
        {
            if (Since(bottle) >= 0) return false;
            pressed[bottle] = ObstacleClock.Now;
            Presses++;
            return true;
        }

        void Update() => Show();

        void FixedUpdate()
        {
            if (frame == null || !ObstacleClock.Authority) return;
            for (int i = 0; i < pressed.Length; i++)
            {
                double since = Since(i);
                if (since < 0) { if (Dived(i)) Press(i); }
                else if (R.ScentPuffs(since)) Puff(i);
            }
        }

        bool Dived(int bottle)
        {
            var at = frame.TransformPoint(new Vector3((float)R.BulbX(bottle), (float)(R.ChestY + R.BulbUp), (float)R.BulbZ(bottle)));
            int n = Physics.OverlapSphereNonAlloc(at, (float)(R.BulbRadius + R.BulbTouch), found, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var driver = found[i].GetComponentInParent<ICharacterDriver>();
                if (driver != null && ChapelReach.Diving(driver)) return true;
            }
            return false;
        }

        void Puff(int bottle)
        {
            // A box over all of it: from the nozzle ScentReach on, as wide as it gets there.
            var turn = Quaternion.Euler(0f, (float)R.BottleYaw[bottle], 0f);
            float reach = (float)R.ScentReach, wide = (float)(R.ScentMouth + R.ScentReach * System.Math.Tan(R.ScentHalf * System.Math.PI / 180));
            float low = (float)-R.ScentUnder, high = (float)(R.PawnTall + R.JumpRise);
            var mid = new Vector3((float)R.BottleX[bottle], (float)R.ChestY + (low + high) * .5f, (float)R.BottleZ) + turn * new Vector3(0f, 0f, reach * .5f);
            int n = Physics.OverlapBoxNonAlloc(frame.TransformPoint(mid), new Vector3(wide, (high - low) * .5f, reach * .5f), found, frame.rotation * turn, ~0, QueryTriggerInteraction.Ignore);
            scented.Clear();
            for (int i = 0; i < n; i++)
            {
                var driver = found[i].GetComponentInParent<ICharacterDriver>();
                if (driver == null || !scented.Add(driver)) continue;
                var hits = found[i].GetComponentInParent<IHitReceiver>();
                if (hits != null) Drive(bottle, driver, hits, frame.TransformDirection(turn * Vector3.forward));
            }
        }

        void Drive(int bottle, ICharacterDriver driver, IHitReceiver hits, Vector3 way)
        {
            if (driver is Object gone && gone == null) return;
            var hips = driver.FollowTarget;
            if (hips == null) return;
            var p = frame.InverseTransformPoint(hips.position);
            if (!R.InScent(bottle, p.x, p.y, p.z)) return;
            float now = Time.time;
            if (last.TryGetValue(driver, out float before) && now - before < R.ScentAgain) return;
            var body = hips.GetComponent<Rigidbody>();
            float have = body != null ? Vector3.Dot(body.linearVelocity, way) : 0f, speed = (float)R.ScentPush, lying = (float)R.ScentDown;
            bool fresh = !YardKit.RecentlyDown(driver);
            // TakeHit moves a piece 1 / weight as far: times its weight, every piece goes alike.
            hits.ApplyHit((way * Mathf.Max(0f, speed - have) + Vector3.up * (float)R.ScentLift) * WardrobeSpray.Weight(driver), fresh ? lying : 0f, 0f, true);
            if (fresh) YardKit.MarkDown(driver);
            YardKit.ReportHit(driver, this, way * speed, fresh ? lying : 0f);
            if (last.Count > 64) last.Clear();
            last[driver] = now;
            Hits++;
        }

        void Show()
        {
            for (int i = 0; i < pressed.Length; i++)
            {
                double since = Since(i);
                float full = (float)R.BulbFull(since), swollen = (float)R.ScentSwollen(since), far = (float)R.ScentOut(since);
                if (i < bulbs.Length && bulbs[i] != null) bulbs[i].localScale = new Vector3(1.25f - .25f * full, .35f + .65f * full, 1.25f - .25f * full);
                if (i < bodies.Length && bodies[i] != null) bodies[i].localScale = new Vector3(1f + .3f * swollen, 1f + .1f * swollen, 1f + .3f * swollen);
                if (i >= mists.Length || mists[i] == null) continue;
                if (mists[i].gameObject.activeSelf != far > 0f) mists[i].gameObject.SetActive(far > 0f);
                if (far > 0f) mists[i].localScale = Vector3.one * (.25f + .75f * far);
            }
        }

        // ------------------------------------------------------------------ online

        public int NetBytes => R.BottleCount;

        public void WriteNet(ref NetBlock block)
        {
            for (int i = 0; i < R.BottleCount; i++) block.U8(R.ScentCode(Since(i)));
        }

        // Not the host: the host's bottles.
        public void ReadNet(ref NetBlock block)
        {
            for (int i = 0; i < R.BottleCount; i++)
            {
                int code = block.ReadU8();
                if (code == 0) { pressed[i] = double.NaN; continue; }
                double at = ObstacleClock.Now - R.ScentSince(code);
                if (!(System.Math.Abs(at - pressed[i]) < Slack)) pressed[i] = at;
            }
        }
    }
}
