using System;
using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;
using T = ChessFight.PawnRush.RoyalJewelWorkshopTimes;

namespace ChessFight.PawnRush
{
    // What a hanging sieve does under the pawns on it (R1123, 2026-12-25; the user: "흔들체 기물이 올라가면 작용 반작용 물리엔진도
    // 넣어줘"). Whatever a pawn's body does on it, the sieve gets the opposite of: its weight sinks it and tips it to the side it
    // stands on, a landing knocks it down and it bobs, a jump kicks it, one who starts to run shoves it back and one who stops
    // drags it along. Action and reaction by momentum: a pawn's change of velocity against the sieve, times its share of the
    // two masses, is the sieve's the other way. The chains then bring it back, each way of moving a damped spring of its own.
    //
    // StateDrivenMover: this part of the sieve's pose comes from who stands on it, not from the obstacle clock (the swing
    // still does). Nothing is sent: a pawn is simulated on the authority alone, on the sieve as it is there; the other PCs
    // draw the pawns where the host says and work the same out from those, so their sieve gives alike (a picture there).
    // The gaps' sizes stay the design's within ShiftMost at each side.
    public sealed class SieveGive
    {
        // The sieve weighs SieveMass pawns. Rates: radians a second of each spring; Calm: their damping (1 = no swinging on).
        public const float SieveMass = 5f, Gravity = 9.81f;
        const float AlongRate = 2.6f, AcrossRate = 2.3f, SinkRate = 6f, PitchRate = 6.2f, TipRate = 5f;
        const float SlowCalm = .16f, QuickCalm = .24f;
        // The most it gives (m, degrees): eased into, never a stop. AlongMost is what a gap can be off by, a side.
        public const float AlongMost = .18f, AcrossMost = .15f, SinkMost = .17f, PitchMost = 5f, TipMost = 4f;
        // The shaft its chains meet at, over its bed: it swings across about that.
        public const float ChainTop = 9.53f;
        // A pawn's feet this near its bed (m) are on it.
        const float Over = .16f, Under = -.24f, Hold = .04f, Smooth = .03f, Reach = 1.6f, ScanEvery = .1f;

        struct Spring
        {
            public float q, v;

            public void Step(float push, float pull, float rate, float calm, float most, float dt)
            {
                v += push + (pull - rate * rate * q - 2f * calm * rate * v) * dt;
                q += v * dt;
                float far = most * 2.5f;
                if (q > far) { q = far; v = Mathf.Min(v, 0f); }
                else if (q < -far) { q = -far; v = Mathf.Max(v, 0f); }
            }

            public float Eased(float most) => most * (float)Math.Tanh(q / most);
            public bool Still => Mathf.Abs(q) < 1e-5f && Mathf.Abs(v) < 1e-4f;
        }

        sealed class Rider
        {
            public ICharacterDriver who;
            public Transform hips;
            public Rigidbody body;
            public Vector3 last, against;       // where it was; its velocity against the sieve, smoothed (the frame's)
            public float on;
            public bool known, here;
        }

        readonly List<Rider> riders = new List<Rider>();
        Spring along, across, sink, pitch, tip;
        float scanIn;
        Vector3 lastShift, lastSpeed;

        // On it now, and how many pawns' weight (one coming down or leaving counts in part).
        public int Riders { get { int n = 0; foreach (var r in riders) if (r.on > .5f) n++; return n; } }
        public float Load { get; private set; }

        // The pose: a slide along the line and a swing across about the shaft; hung in those, sunk by Sunk (m, up positive) and
        // turned by Tilt about the bed's middle.
        public float Along => along.Eased(AlongMost);
        public float Sunk => sink.Eased(SinkMost);
        public Quaternion Swing => Quaternion.Euler(-Mathf.Asin(across.Eased(AcrossMost) / ChainTop) * Mathf.Rad2Deg, 0f, 0f);
        public Quaternion Tilt => Quaternion.Euler(tip.Eased(TipMost * Mathf.Deg2Rad) * Mathf.Rad2Deg, 0f, pitch.Eased(PitchMost * Mathf.Deg2Rad) * Mathf.Rad2Deg);
        // How its own shoves speed it up (m/s2, the frame's): what is loose on it feels the opposite.
        public Vector3 Speeding { get; private set; }

        public void Pose(ref Vector3 offset, ref Quaternion turn)
        {
            if (Still) return;
            Quaternion swing = Swing;
            Vector3 shaft = Vector3.up * ChainTop;
            offset += new Vector3(Along, 0f, 0f) + shaft - swing * shaft + swing * (Vector3.up * Sunk);
            turn = swing * Tilt * turn;
        }

        public bool Still => along.Still && across.Still && sink.Still && pitch.Still && tip.Still;

        // One physics step. `sieve`: this body, as posed now; `frame`: the way its unturned frame lies; `speedAt`: how fast the
        // sieve moves at a world point.
        public void Step(Transform sieve, Quaternion frame, Func<Vector3, Vector3> speedAt, float dt)
        {
            if (dt <= 0f) return;
            scanIn -= dt;
            if (scanIn <= 0f) { scanIn = ScanEvery; Scan(sieve, frame); }

            var back = Quaternion.Inverse(frame);
            float keep = Mathf.Exp(-dt / Smooth), load = 0f, pitchMass = SieveMass * T.SieveL * T.SieveL / 9f, tipMass = SieveMass * T.SieveW * T.SieveW / 9f;
            Vector3 push = Vector3.zero;
            float pitchPush = 0f, tipPush = 0f;
            for (int i = riders.Count - 1; i >= 0; i--)
            {
                var r = riders[i];
                if (r.who is UnityEngine.Object o && o == null || r.hips == null) { riders.RemoveAt(i); continue; }
                Vector3 at = r.body != null && !r.body.isKinematic ? r.body.position : r.hips.position;
                Vector3 went = (at - r.last) / dt;
                r.last = at;
                Vector3 local = sieve.InverseTransformPoint(at);
                float feet = local.y - T.PawnHips;
                bool over = feet < Over && feet > Under && Mathf.Abs(local.x) < T.SieveL * .5f + .08f && Mathf.Abs(local.z) < T.SieveW * .5f + .08f;
                // (put somewhere else: a respawn, a ride's landing)
                if (!r.known || went.sqrMagnitude > 900f) { r.known = true; r.against = Vector3.zero; r.on = 0f; continue; }
                Vector3 against = Vector3.Lerp(back * (went - speedAt(at)), r.against, keep);
                Vector3 change = Vector3.ClampMagnitude(against - r.against, 1.5f);
                r.against = against;
                r.on = Mathf.MoveTowards(r.on, over ? 1f : 0f, dt / Hold);
                if (r.on <= 0f) { if (!r.here) riders.RemoveAt(i); continue; }
                // the pawn's change of velocity and its weight, the other way round
                Vector3 back1 = -r.on * (change + Vector3.up * (Gravity * dt));
                push += back1;
                load += r.on;
                pitchPush += local.x * back1.y;
                tipPush -= local.z * back1.y;
                pitchMass += r.on * local.x * local.x;
                tipMass += r.on * local.z * local.z;
            }
            Load = load;
            if (load <= 0f && Still) { along = across = sink = pitch = tip = default; Speeding = lastSpeed = lastShift = Vector3.zero; return; }
            push /= SieveMass + load;
            along.Step(push.x, 0f, AlongRate, SlowCalm, AlongMost, dt);
            across.Step(push.z, 0f, AcrossRate, SlowCalm, AcrossMost, dt);
            sink.Step(push.y, 0f, SinkRate, QuickCalm, SinkMost, dt);
            pitch.Step(pitchPush / pitchMass, 0f, PitchRate, QuickCalm, PitchMost * Mathf.Deg2Rad, dt);
            tip.Step(tipPush / tipMass, 0f, TipRate, QuickCalm, TipMost * Mathf.Deg2Rad, dt);

            Vector3 shift = new Vector3(Along, Sunk, across.Eased(AcrossMost)), speed = (shift - lastShift) / dt;
            Speeding = Vector3.Lerp((speed - lastSpeed) / dt, Speeding, Mathf.Exp(-dt / .05f));
            lastShift = shift;
            lastSpeed = speed;
        }

        // Who is on it or near enough to land on it soon.
        void Scan(Transform sieve, Quaternion frame)
        {
            foreach (var r in riders) r.here = false;
            var near = WorkshopReach.Drivers(sieve.position + frame * new Vector3(0f, 1.4f, 0f), new Vector3(T.SieveL * .5f + Reach, 2.2f, T.SieveW * .5f + 1f), frame);
            foreach (var who in near)
            {
                if (who.FollowTarget == null) continue;
                Rider mine = null;
                foreach (var r in riders) if (ReferenceEquals(r.who, who)) { mine = r; break; }
                if (mine == null) riders.Add(mine = new Rider { who = who, hips = who.FollowTarget, body = who.FollowTarget.GetComponent<Rigidbody>() });
                mine.here = true;
            }
            for (int i = riders.Count - 1; i >= 0; i--) if (!riders[i].here && riders[i].on <= 0f) riders.RemoveAt(i);
        }
    }
}
