using System.Collections.Generic;
using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;
using RC = ChessFight.Network.RoyalChapelRules;

namespace ChessFight.PawnRush
{
    // ③ One of the organ's bellows pedals (R1131): it fills while anyone stands on it (RoyalChapelRules.PedalFill a second)
    // and drains while nobody does; full, its lamp blinks PedalWarnSeconds, then the bellows blow an updraft up the organ's
    // face: whoever is in its column in the first UpdraftCatch is carried straight up (ICarriable, the pawn's outer flight;
    // the cabinet's tubes carry the same way) to UpdraftOver over the loft's deck, then on over the organ's edge to the
    // pedal's landing, spread by where each one stood, and let go over it to drop onto the deck. Then the pedal rests
    // PedalCoolSeconds, empty. Its charge and phase are the authority's, sent in 2 bytes (ISectionNetPart).
    //   This object: the pedal's middle on the nave's floor. Content (its parent) is the section's frame.
    public sealed class ChapelPedal : MonoBehaviour, ISectionPart, ISectionNetPart
    {
        [SerializeField] int index;
        [SerializeField] Transform meter;           // the charge's bar on the organ's face (a picture): it grows as it fills
        [SerializeField] Renderer column;           // the updraft's picture, shown while it blows

        sealed class Ride
        {
            public ICharacterDriver who;
            public ICarriable carry;
            public int leg;                         // 0 up the column, 1 along over the organ's edge
            public Vector3 at, land;                // section frame: where the carry is, and the point over the landing
            public float off;
        }

        int phase;
        float phaseAt;
        double charge;
        Vector3 meterHome, meterSize;
        readonly List<Ride> rides = new List<Ride>();
        readonly List<ICharacterDriver> found = new List<ICharacterDriver>();

        public int Index => index;
        public int Phase => phase;
        public double Charge => charge;
        public float Since => phase == RC.PedalIdle ? 0f : Time.time - phaseAt;
        public RC.Cue Cue => RC.PedalCue(phase, charge);
        public int Riding => rides.Count;
        // Updrafts blown and pawns set down on the deck since the round began (on this PC).
        public int Blown { get; private set; }
        public int Lifted { get; private set; }

        Transform Frame => transform.parent != null ? transform.parent : transform;

        public void Configure(int pedal, Transform chargeBar, Renderer updraft)
        {
            index = pedal;
            meter = chargeBar;
            column = updraft;
        }

        void Awake()
        {
            if (meter != null)
            {
                meterHome = meter.localPosition;
                meterSize = meter.localScale;
            }
            Show();
        }

        public void OnSection(PawnRushSection section)
        {
            phase = RC.PedalIdle;
            phaseAt = Time.time;
            charge = 0;
            rides.Clear();
            Blown = Lifted = 0;
            Show();
        }

        // The checks' way to fill it at once.
        public void Fill()
        {
            if (phase != RC.PedalIdle) return;
            charge = 1;
            Enter(RC.PedalWarn, Time.time);
        }

        void Enter(int newPhase, float at)
        {
            phase = newPhase;
            phaseAt = at;
        }

        // The pedal's plate and its column, in this object's frame.
        Vector3 Half => new Vector3((float)RC.PedalHalfX[index], .7f, (float)(RC.PedalZ1[index] - RC.PedalZ0[index]) / 2);
        Vector3 ColumnHalf => new Vector3((float)RC.PedalHalfX[index], (float)RC.ColumnTall / 2, (float)(RC.PedalZ1[index] - RC.PedalZ0[index]) / 2);

        void FixedUpdate()
        {
            if (ObstacleClock.Authority)
            {
                Step(Time.time, Time.fixedDeltaTime);
                Carry(Time.time, Time.fixedDeltaTime);
            }
            Show();
        }

        void Step(float now, float dt)
        {
            if (phase == RC.PedalIdle)
            {
                bool on = false;
                foreach (var who in ChapelReach.In(transform.TransformPoint(new Vector3(0f, .7f, 0f)), Half, transform.rotation, found))
                    if (!ChapelReach.Down(who)) on = true;
                charge = on ? charge + RC.PedalFill[index] * dt : System.Math.Max(0, charge - RC.PedalDrain * dt);
                if (charge >= 1)
                {
                    charge = 1;
                    Enter(RC.PedalWarn, now);
                }
                return;
            }
            float since = now - phaseAt;
            if (phase == RC.PedalUpdraft && since < RC.UpdraftCatch) Catch();
            double length = RC.PedalPhaseSeconds(phase);
            if (since < length) return;
            int next = RC.PedalNext(phase);
            if (next == RC.PedalUpdraft) Blown++;
            if (next == RC.PedalIdle) charge = 0;
            Enter(next, next == RC.PedalIdle ? now : phaseAt + (float)length);
        }

        // Whoever is in the column and not carried yet is caught.
        void Catch()
        {
            var frame = Frame;
            foreach (var who in ChapelReach.In(transform.TransformPoint(new Vector3(0f, (float)RC.ColumnTall / 2, 0f)), ColumnHalf, transform.rotation, found))
            {
                if (ChapelReach.Down(who) || IsRiding(who)) continue;
                var carry = ChapelReach.Part<ICarriable>(who);
                var at = frame.InverseTransformPoint(carry != null ? carry.HipsPosition : ChapelReach.Hips(who));
                RC.PedalLanding(index, at.x, at.z, out double lx, out double lz);
                rides.Add(new Ride { who = who, carry = carry, at = at, land = new Vector3((float)lx, (float)RC.UpdraftTopHips, (float)lz) });
            }
        }

        bool IsRiding(ICharacterDriver who)
        {
            foreach (var r in rides)
                if (r.who == who) return true;
            return false;
        }

        // Each rider: up its column, then along to over its landing, then let go.
        void Carry(float now, float dt)
        {
            var frame = Frame;
            float x0 = (float)(RC.PedalX[index] - RC.PedalHalfX[index]) + .3f, x1 = (float)(RC.PedalX[index] + RC.PedalHalfX[index]) - .3f;
            float z0 = (float)RC.PedalZ0[index] + .3f, z1 = (float)RC.PedalZ1[index] - .3f, top = (float)RC.UpdraftTopHips;
            for (int i = rides.Count - 1; i >= 0; i--)
            {
                var r = rides[i];
                if (r.who == null || r.who is Object o && o == null || r.who.FollowTarget == null)
                {
                    rides.RemoveAt(i);
                    continue;
                }
                Vector3 velocity;
                if (r.leg == 0)
                {
                    r.at = new Vector3(Mathf.Clamp(r.at.x, x0, x1), Mathf.Min(top, r.at.y + (float)RC.UpdraftSpeed * dt), Mathf.Clamp(r.at.z, z0, z1));
                    velocity = Vector3.up * (float)RC.UpdraftSpeed;
                    if (r.at.y >= top) r.leg = 1;
                }
                else
                {
                    var way = r.land - r.at;
                    float step = (float)RC.GlideSpeed * dt;
                    if (way.magnitude <= step)
                    {
                        Release(r, frame.TransformDirection(Vector3.forward));
                        rides.RemoveAt(i);
                        Lifted++;
                        continue;
                    }
                    velocity = way.normalized * (float)RC.GlideSpeed;
                    r.at += way.normalized * step;
                }
                Vector3 want = frame.TransformPoint(r.at), wantVel = frame.TransformDirection(velocity);
                Vector3 hips = r.carry != null ? r.carry.HipsPosition : ChapelReach.Hips(r.who);
                // Caught on something far off its way for a while: let go (it falls where it is).
                r.off = (want - hips).sqrMagnitude > 2.5f * 2.5f ? r.off + dt : 0f;
                if (r.off > .6f)
                {
                    Release(r, wantVel * .3f);
                    rides.RemoveAt(i);
                    continue;
                }
                if (r.carry != null) r.carry.CarryTo(want, wantVel, 14f);
                else ChapelReach.Part<ILaunchable>(r.who)?.Launch(Vector3.ClampMagnitude(wantVel + (want - hips) * 8f, 20f) - Physics.gravity * dt);
            }
        }

        void Release(Ride r, Vector3 velocity)
        {
            if (r.carry != null) r.carry.EndCarry(velocity);
            else ChapelReach.Part<ILaunchable>(r.who)?.Launch(velocity);
        }

        // The bar grows from its west end as the pedal fills; the column shows while it blows.
        void Show()
        {
            if (meter != null)
            {
                float share = Mathf.Max(.02f, (float)charge);
                meter.localScale = new Vector3(meterSize.x * share, meterSize.y, meterSize.z);
                meter.localPosition = meterHome + Vector3.left * (meterSize.x * (1f - share) / 2f);
            }
            if (column != null) column.enabled = phase == RC.PedalUpdraft;
        }

        // ------------------------------------------------------------------ online

        public int NetBytes => 2;

        public void WriteNet(ref NetBlock block)
        {
            block.U8(RC.Code0(phase, 0));
            block.U8(phase == RC.PedalIdle ? RC.ChargeCode(charge) : RC.SinceCode(Since));
        }

        const float NetSlack = .15f;

        public void ReadNet(ref NetBlock block)
        {
            int p = RC.CodePhase(block.ReadU8()), second = block.ReadU8();
            if (p == RC.PedalIdle)
            {
                if (phase != RC.PedalIdle) Enter(p, Time.time);
                charge = RC.CodeCharge(second);
                return;
            }
            float at = Time.time - (float)RC.CodeSince(second);
            if (p != phase) Enter(p, at);
            else if (second < 255 && Mathf.Abs(phaseAt - at) > NetSlack) phaseAt = at;
            charge = p == RC.PedalCool ? 0 : 1;
        }
    }
}
