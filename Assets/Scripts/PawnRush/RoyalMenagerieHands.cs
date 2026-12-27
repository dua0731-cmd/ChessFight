using System;
using System.Collections.Generic;
using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;
using T = ChessFight.PawnRush.RoyalMenagerieTimes;

namespace ChessFight.PawnRush
{
    // ⑥ One orangutan (왕실 동물원, R1121 design v0.1 ⑥ "which hand?", the catch-up stretch; 12-22, the user: "평소에 가만히
    // 있는게 아니라 제자리에서 다리 손 몸 웃기게 움직이면서 타겟 구역까지 다가갈 때 자연스러운 움직임으로 ... 오랑우탄이 가까이
    // 가면서 올려주고 다시 되돌아가 갈때도 웃기게 되돌아가게"): what it is doing, one move after another (RoyalMenagerieTimes ⑥).
    // At home it plays about - the same on every PC, by the clock, until somebody is near; then acts on its feet, to them.
    // Someone in one of its two squares: it leaves off, comes on its knuckles, and its hand (OrangutanHand) scoops up whoever
    // is in it by then; nobody there any more: it looks at its empty hand. After that the next square somebody is in, a while
    // beside whoever is still on its step, or home again - backwards, waving, sliding, wagging, or laughing after a wrong hand.
    // Every PC sees who stands where and does the same (the squares' answers are the seed's); which square the host's one goes
    // for, and what has been shown, come in OrangutanHands' byte. Every move starts and ends in the same two poses, so they
    // follow each other without a blend; one left off half way goes over into the next (Over, OrangutanMotion). Lying down it
    // gets up as soon as somebody is on its step, so that it is on its feet when they stand in a square. This object is the
    // orangutan's home: the floor between its feet, facing the cage's middle.
    [DefaultExecutionOrder(-10)]   // before its hands and its body (movers) step
    public sealed partial class OrangutanBody : MonoBehaviour
    {
        public enum Does { Act, Come, Carry, Miss, Back }

        // How a move goes over from one left off half way: not at all (that one had ended), coming for somebody, coming for the
        // other square instead, on into the end of a lying act, an empty hand that has somebody after all.
        public enum Over { None, Come, Swap, Rise, Late }

        // One move as it is played: its clip `From` seconds in at clock time Since, for Length seconds of the clock at Pace; where
        // it starts from (T.OrangAt); shown from Seen on (Since, or another time: it waits a moment first, or was turned to late),
        // over whatever was before. Number: the how manieth it is.
        public struct Leg
        {
            public T.OrangMove Move;
            public Does Does;
            public Over Over;
            public double Since, Seen;
            public float From, Pace, Length;
            public int At, Number;

            public double Ends => Since + Length;
            public float Clip(double t) => Mathf.Clamp(From + (float)(t - Since) * Pace, 0f, T.OrangFor[(int)Move]);
        }

        const float Beat = .15f;                    // it stops short at what it was doing before it sets off
        const float Beside = 6f;                    // the longest it stays by its squares with somebody about but in neither
        const float SureFor = .6f;                  // online: how far into coming it still turns to the other square, as the host's
        const float LateFor = 1f;                   // online: how long an empty hand may still turn out full, as the host's
        const int LookEvery = 12;                   // physics steps between looks at who is about
        const int Kept = 4;

        [SerializeField] int orang;
        [SerializeField] OrangutanHand[] hands = new OrangutanHand[2];   // square 0 the farther, 1 the nearer

        readonly Leg[] legs = new Leg[Kept];   // the newest first
        readonly double[] waiting = { double.NaN, double.NaN };   // since when somebody is in each square
        OrangutanBody below, above;            // the orangutans of the steps beside its own
        int count, serving = -1, picks, look, number;
        double free;                           // since when it has had nothing to do at its squares
        bool about, wrongLast;
        T.OrangMove lastPick, pickBefore;

        public int Orang => orang;
        public double Clock => ObstacleClock.Now;
        public int Legs => count;
        public Leg this[int back] => legs[back];     // 0: now
        public Does Doing => count > 0 ? legs[0].Does : Does.Act;
        public int Serving => count > 0 && (legs[0].Does == Does.Come || legs[0].Does == Does.Carry || legs[0].Does == Does.Miss) ? serving : -1;
        public bool SomebodyAbout => about;
        public int Trips { get; private set; }
        public int Misses { get; private set; }
        public int Returns { get; private set; }
        public int LeftOff { get; private set; }     // acts left half way for somebody in a square
        public double Longest { get; private set; }  // the longest somebody waited in a square until its hand started in (s)
        public OrangutanHand Hand(int square) => hands[square];

        public void Configure(int o, OrangutanHand farther, OrangutanHand nearer)
        {
            orang = o;
            hands = new[] { farther, nearer };
        }

        // the orangutans a step down and a step up from it
        public void Between(OrangutanBody lower, OrangutanBody upper)
        {
            below = lower;
            above = upper;
        }

        public void Clear()
        {
            count = 0;
            serving = -1;
            picks = 0;
            about = wrongLast = false;
            waiting[0] = waiting[1] = double.NaN;
        }

        // Which leg shows at clock time t (-1: it has done nothing yet).
        public int Newest(double t)
        {
            for (int k = 0; k < count; k++) if (t >= legs[k].Seen) return k;
            return count - 1;
        }

        // How far ahead of home its feet are at clock time t: where its picture has them (OrangutanMotion).
        public float Ahead(double t) => count > 0 ? Ahead(Newest(t), t) : 0f;

        float Ahead(int k, double t)
        {
            var leg = legs[k];
            float own = Own(leg, t), into = (float)(t - leg.Seen), body = OrangutanOver.Body(leg.Over);
            // (12-25: a leg with nothing to go over, asked for a moment before it began - by the next one, begun within a sixtieth
            // of it - divided 0 by 0 below: no place at all for its trunk as long as that next one was going over, half a second)
            if (body <= 0f || into >= body || k + 1 >= count) return own;
            const double Before = 1.0 / 60.0;
            float off = Ahead(k + 1, leg.Seen) - Own(leg, leg.Seen), was = Ahead(k + 1, leg.Seen - Before) - Own(leg, leg.Seen - Before);
            return own + new Dying(new Vector3(off, 0f), new Vector3((float)((off - was) / Before), 0f), 6f, body).At(Mathf.Max(0f, into)).x;
        }

        static float Own(in Leg leg, double t) => T.OrangAt(leg.At) + T.OrangAhead(leg.Move, leg.Clip(t));

        void Push(Does does, T.OrangMove move, double since, int at, Over over = Over.None, float from = 0f, float pace = 1f, double seen = double.NaN)
        {
            if (double.IsNaN(seen)) seen = since;
            // the one before not quite gone over yet when it ends: what is left goes on into this one
            if (over == Over.None && count > 0 && legs[0].Over != Over.None && seen < legs[0].Seen + OrangutanOver.Gone(legs[0])) over = Over.Late;
            for (int k = Kept - 1; k > 0; k--) legs[k] = legs[k - 1];
            legs[0] = new Leg
            {
                Move = move, Does = does, Over = over, Since = since, Seen = seen, At = at, From = from, Pace = pace, Number = ++number,
                Length = (T.OrangFor[(int)move] - from) / pace,
            };
            count = Mathf.Min(count + 1, Kept);
        }

        void FixedUpdate()
        {
            if (hands[0] == null || hands[1] == null) return;
            double now = Clock;
            See(now);
            // the clock set anew (into a match, out of it), or its first step: in the middle of whatever it plays now
            if (count == 0 || now < legs[0].Since - .5 || now > legs[0].Ends + 3.0)
            {
                Clear();
                var act = T.OrangPlays(orang, now, out double began);
                Push(Does.Act, act, began, 0);
            }
            if (Follows(now)) return;   // (12-26: on a PC that only draws the characters, the host's moves - RoyalMenagerieNet)
            if (legs[0].Does == Does.Act && Wanted(out int square)) LeaveOff(now, square);
            else if (legs[0].Does == Does.Act && about) GetUp(now);
            if (legs[0].Does == Does.Miss) Late(now);
            for (int guard = 0; now >= legs[0].Ends && guard < 16; guard++) Next(legs[0].Ends);
        }

        // ------------------------------------------------------------------ who is where

        void See(double now)
        {
            // the two squares: whoever stands in one (nobody in the air over it: they are being carried, or jump)
            bool far = false, near = false;
            var turn = transform.rotation;
            Vector3 stand = transform.position + turn * Vector3.forward * T.OrangAt(1);
            float middle = T.OrangNear + T.OrangGap * .5f;
            foreach (var one in MenagerieReach.Launchables(stand + turn * new Vector3(0f, .8f, middle), new Vector3(1.2f, 1f, T.OrangGap + .1f), turn))
            {
                Vector3 p = Quaternion.Inverse(turn) * (one.LaunchFrom - stand);
                if (p.y < -.3f || p.y > .6f || Mathf.Abs(p.x) > T.Palm * .5f + .3f || Mathf.Abs(p.z - middle) > T.OrangGap) continue;
                if (p.z > middle) far = true; else near = true;
            }
            Mark(0, far, now);
            Mark(1, near, now);
            if (look-- > 0) return;
            look = LookEvery + orang;
            // its step (the first: the bridge's end too), the bars to the cage's middle
            float mid = orang == 0 ? 1.5f : 0f;   // the plate reaches further to the side they come from (its left)
            about = false;
            foreach (var one in MenagerieReach.Launchables(stand + turn * new Vector3(-mid, 1f, 3.4f), new Vector3(2.1f + mid, 1.4f, 8.9f), turn))
            {
                float up = one.LaunchFrom.y - stand.y;
                if (up > -.4f && up < .9f) { about = true; break; }
            }
        }

        void Mark(int square, bool someone, double now)
        {
            if (!someone) waiting[square] = double.NaN;
            else if (double.IsNaN(waiting[square])) waiting[square] = now;
        }

        // The square somebody waits in the longest (both at once: the nearer), of those it still holds a hand out to.
        bool Wanted(out int square)
        {
            square = -1;
            for (int h = 1; h >= 0; h--)
                if (!hands[h].Withdrawn && !double.IsNaN(waiting[h]) && (square < 0 || waiting[h] < waiting[square] - .05)) square = h;
            return square >= 0;
        }

        // Somebody on its step, or on the way there in the hand of an orangutan beside it.
        bool Company() => about || Brings(below, T.OrangWay.Up) || Brings(above, T.OrangWay.Down);

        static bool Brings(OrangutanBody other, T.OrangWay way) =>
            other != null && other.count > 0 && other.legs[0].Does == Does.Carry && other.hands[other.serving].Way == way && !other.hands[other.serving].Judged;

        bool Near() => Company() || below != null && below.about || above != null && above.about;

        // ------------------------------------------------------------------ what next

        void LeaveOff(double now, int square)
        {
            if (legs[0].Ends - now < .1) return;                  // done in a moment
            if (GetUp(now)) LeftOff++;
            if (T.OrangRise(legs[0].Move, legs[0].Clip(now)) >= 0f) return;   // on its way up, or not to be stopped just now
            Come(now + Beat, square, Over.Come, now);
            LeftOff++;
        }

        // Lying or turned away: on to where it gets up.
        bool GetUp(double now)
        {
            var leg = legs[0];
            float rise = T.OrangRise(leg.Move, leg.Clip(now));
            if (rise <= 0f) return false;
            Push(Does.Act, leg.Move, now, leg.At, Over.Rise, rise);
            return true;
        }

        void Come(double at, int square, Over over = Over.None, double seen = double.NaN)
        {
            int place = legs[0].At == 0 && legs[0].Does != Does.Back || legs[0].Does == Does.Back ? 0 : 1;
            serving = square;
            Push(Does.Come, place == 0 ? (square == 1 ? T.OrangMove.Come1 : T.OrangMove.Come0) : square == 1 ? T.OrangMove.Dip : T.OrangMove.Fwd, at, place, over, 0f, 1f, seen);
        }

        void Next(double at)
        {
            switch (legs[0].Does)
            {
                case Does.Come:
                    if (hands[serving].Look(1f) > 0) Scoop(at, Over.None, at);
                    else
                    {
                        Misses++;
                        Push(Does.Miss, serving == 1 ? T.OrangMove.Miss1 : T.OrangMove.Miss0, at, serving == 1 ? 1 : 2);
                    }
                    return;
                case Does.Carry:
                    wrongLast = !hands[serving].Right;
                    free = at;
                    picks = 0;
                    AtSquares(at);
                    return;
                case Does.Miss:
                    wrongLast = false;
                    free = at;
                    picks = 0;
                    AtSquares(at);
                    return;
                case Does.Back:
                    Home(at);
                    return;
                default:
                    if (legs[0].At == 0) Home(at);
                    else AtSquares(at);
                    return;
            }
        }

        void Scoop(double at, Over over, double seen)
        {
            var hand = hands[serving];
            var way = T.WayOf(orang, hand.Right);
            if (!double.IsNaN(waiting[serving])) Longest = Math.Max(Longest, at - waiting[serving]);
            Trips++;
            hand.Begin(at, way);
            Push(Does.Carry, T.HandMove(way, serving), at, serving == 1 ? 1 : 2, over, 0f, 1f, seen);
        }

        // An empty hand that turns out not to be: somebody steps into it while it still lies there; online, the host's one had them.
        void Late(double now)
        {
            var leg = legs[0];
            double into = now - leg.Since;
            var hand = hands[serving];
            if (into < .2 && hand.Look(1f) > 0) { Misses--; Scoop(now, Over.Late, now); }
            else if (!ObstacleClock.Authority && into < LateFor && hand.LiftedInTime(into)) { Misses--; Scoop(leg.Since, Over.Late, now); }
        }

        // On its feet and fists by its squares.
        void AtSquares(double at)
        {
            if (Wanted(out int square)) { Come(at, square); return; }
            if (at - free < Beside && Company())
            {
                Push(Does.Act, legs[0].Does != Does.Act ? T.OrangMove.Hey : Pick(besides, at), at, 1);
                return;
            }
            Returns++;
            Push(Does.Back, wrongLast ? T.OrangMove.BackLaugh : backs[Hash(3, backs.Length)], at, 1);
            wrongLast = false;
        }

        // Home, on its feet and fists.
        void Home(double at)
        {
            if (Wanted(out int square)) { Come(at, square); return; }
            if (Near())
            {
                Push(Does.Act, about && lastPick != T.OrangMove.Hey && Hash(5, 2) == 0 ? Picked(T.OrangMove.Hey) : Pick(standing, at), at, 0);
                return;
            }
            // nobody near: what the clock says; off its beat (somebody was here), a few acts and a breath stretched to meet it again
            var now = T.OrangPlays(orang, at + .002, out double began);
            if (Math.Abs(began - at) < .004) { Push(Does.Act, now, began, 0); return; }
            double left = began + T.OrangFor[(int)now] - at, rest = T.OrangFor[(int)T.OrangMove.Rest];
            if (left > rest * .8 && left < rest * 1.3) Push(Does.Act, T.OrangMove.Rest, at, 0, Over.None, 0f, (float)(rest / left));
            else Push(Does.Act, Pick(standing, at), at, 0);
        }

        static readonly T.OrangMove[] standing =
        {
            T.OrangMove.Drum, T.OrangMove.Disco, T.OrangMove.Hula, T.OrangMove.Nose, T.OrangMove.Peek, T.OrangMove.Scratch, T.OrangMove.Hey, T.OrangMove.Rest,
        };
        static readonly T.OrangMove[] besides = { T.OrangMove.Rest, T.OrangMove.Hey, T.OrangMove.Scratch };
        static readonly T.OrangMove[] backs = { T.OrangMove.BackWave, T.OrangMove.BackMoon, T.OrangMove.BackTurn };

        int Hash(int what, int of) => Math.Min(of - 1, (int)(MenagerieHash.Hash01(1121, 6, orang, Trips + Misses, picks, what) * of));

        // One of them, not one of the last two: by the trips it has made and how many it has picked since, the same on every PC.
        T.OrangMove Pick(T.OrangMove[] from, double at)
        {
            var m = from[0];
            for (int k = 0; k < 8; k++)
            {
                m = from[Hash(10 + k, from.Length)];
                if (m != lastPick && (from.Length < 4 || m != pickBefore)) break;
            }
            return Picked(m);
        }

        T.OrangMove Picked(T.OrangMove m)
        {
            picks++;
            pickBefore = lastPick;
            lastPick = m;
            return m;
        }

        // ------------------------------------------------------------------ online

        // Host's side: it is after the farther square's people (or has them). The others': the host's one is, or is not - turn to
        // the same square while it is still early enough to look natural.
        public bool ServesFarther => count > 0 && serving == 0 && (legs[0].Does == Does.Come || legs[0].Does == Does.Carry);

        public void HostServes(bool farther)
        {
            if (led || count == 0 || legs[0].Does != Does.Come || (serving == 0) == farther) return;
            double now = Clock;
            var leg = legs[0];
            if (now - leg.Since > (leg.At == 0 ? SureFor : SureFor * .5f) || !farther && double.IsNaN(waiting[1])) return;   // by its squares it is there sooner
            serving = farther ? 0 : 1;
            Push(Does.Come, leg.At == 0 ? (farther ? T.OrangMove.Come0 : T.OrangMove.Come1) : farther ? T.OrangMove.Fwd : T.OrangMove.Dip,
                 leg.Since, leg.At, Over.Swap, 0f, 1f, now);
        }

        // ------------------------------------------------------------------ edit mode (the validation's pictures)

        // As if it were `u` seconds into this move at clock time `time`.
        public void PretendForPicture(T.OrangMove move, float u, double time)
        {
            if (Application.isPlaying) return;
            Clear();
            for (int h = 0; h < 2; h++) hands[h].PretendForPicture(-1f, T.OrangWay.Up, time);
            bool carry = move >= T.OrangMove.Up1 && move <= T.OrangMove.Flat0;
            int square = ((int)move - (int)T.OrangMove.Up1) % 2 == 0 ? 1 : 0;
            if (carry)
            {
                serving = square;
                hands[square].PretendForPicture(u, (T.OrangWay)(((int)move - (int)T.OrangMove.Up1) / 2), time);
            }
            Push(carry ? Does.Carry : Does.Act, move, time - u, T.OrangFrom(move));
        }
    }

    // ⑥ Its trunk as it walks to its squares and back: a body that pushes whoever is in the way, never held. The rest of it is a
    // picture (OrangutanMotion). The grey shapes ride on it, with the arm (two bars) to whichever hand is out.
    public sealed class OrangutanTrunk : RampartMover, IMenageriePicture
    {
        [SerializeField] OrangutanBody body;
        [SerializeField] Transform upperArm, foreArm;   // grey, in the frame: not under this object

        public OrangutanBody Body => body;
        public Transform[] Arm => new[] { upperArm, foreArm };

        public void Configure(OrangutanBody ape, Transform upper, Transform fore)
        {
            body = ape;
            upperArm = upper;
            foreArm = fore;
        }

        protected override void Local(double time, out Vector3 offset, out Quaternion turn)
        {
            turn = Quaternion.identity;
            offset = new Vector3(0f, 0f, body != null ? body.Ahead(time) : 0f);
        }

        void LateUpdate() => PosePicture(ObstacleClock.Now);

        public void PosePicture(double time)
        {
            if (upperArm == null || foreArm == null || body == null) return;
            var hand = body.Hand(body.Serving == 0 ? 0 : 1);
            var frame = transform.parent;
            Vector3 shoulder = frame.InverseTransformPoint(transform.TransformPoint(new Vector3(1.15f, 3.3f, .3f)));
            Vector3 palm = hand.Moving(time) ? frame.InverseTransformPoint(hand.transform.position) + Vector3.down * .3f
                                             : frame.InverseTransformPoint(transform.TransformPoint(new Vector3(.98f, .3f, 1.5f)));
            Vector3 elbow = (shoulder + palm) * .5f + Vector3.up * .5f;
            MenagerieLimb.Pose(upperArm, shoulder, elbow, .55f);
            MenagerieLimb.Pose(foreArm, elbow, palm, .42f);
        }
    }

    // ⑥ One of an orangutan's two squares, and the hand in under whoever stands there: at rest nothing but a frame on the step.
    // As the orangutan's open hand slides in (OrangutanBody: Begin) a floor comes up under them out of the step, low walls close
    // round them, and the two go where the hand's hollow goes (RoyalMenagerieTimes.HandAt, the numbers its clips were made
    // from) - up to its chin, over, down - until the hand is out from under them and the floor goes: they drop off its fingers.
    // Where that is, is the seed's (OrangutanHands): from the right square a step up. This object is the carried floor's middle,
    // turned as the orangutan stands.
    public sealed class OrangutanHand : RampartMover
    {
        [SerializeField] int orang, hand;
        [SerializeField] Collider floor;
        [SerializeField] Collider[] rim = new Collider[0];        // right, left, ahead, behind
        [SerializeField] Renderer[] grey = new Renderer[0];       // the floor and the walls as the grey box draws them
        [SerializeField] Transform frame;                         // the square's frame on the step (it does not move)

        readonly List<ILaunchable> riders = new List<ILaunchable>();
        double startedAt = double.NaN, withdrawnAt = double.NaN, cutAt = double.NaN;
        bool right, dressed;

        public int Orang => orang;
        public int Hand => hand;                       // 0 the farther square, 1 the nearer
        public bool Right => right;
        public T.OrangWay Way { get; private set; }
        public Vector3 Home => T.PalmHome(orang, hand);
        public Vector3 Drop => T.SetDownAt(orang, T.WayOf(orang, right), hand);
        public bool Withdrawn => !double.IsNaN(withdrawnAt);
        public double StartedAt => startedAt;
        public bool Judged { get; private set; }       // this trip's floor has gone
        public int Riders { get; private set; }
        public int Trips { get; private set; }
        public int Delivered { get; private set; }
        public Transform Frame => frame;
        public Collider Floor => floor;
        public event Action<OrangutanHand> SetDown;

        public void Configure(int o, int h, Collider palmFloor, Collider[] walls, Renderer[] pictures, Transform square)
        {
            orang = o;
            hand = h;
            floor = palmFloor;
            rim = walls;
            grey = pictures;
            frame = square;
            Solid(-1f);
        }

        // This round's answer (OrangutanHands, from the seed).
        public void SetTrip(bool rightOne) => right = rightOne;

        public void Clear()
        {
            startedAt = withdrawnAt = double.NaN;
            Judged = false;
            Show(1f);
        }

        // Its rigged model is hung: the hand is its own (the grey floor and walls stay off).
        public void Dressed()
        {
            dressed = true;
            foreach (var r in grey) if (r != null) r.enabled = false;
        }

        // The orangutan has shown its answer: the wrong square goes.
        public void Withdraw(double at)
        {
            if (!Withdrawn) withdrawnAt = at;
        }

        public void Begin(double at, T.OrangWay way)
        {
            startedAt = at;
            Way = way;
            Judged = false;
            Trips++;
            if (ObstacleClock.Now - at > .1) cutAt = ObstacleClock.Now;   // (online) well under way at the host's
        }

        // Online: the host's made no such trip (12-26).
        public void CallOff()
        {
            if (!Moving(ObstacleClock.Now)) return;
            startedAt = double.NaN;
            cutAt = ObstacleClock.Now;
        }

        // Seconds into the trip at clock time t (-1: at rest).
        public float Into(double t)
        {
            if (double.IsNaN(startedAt)) return -1f;
            double u = t - startedAt;
            return u >= 0.0 && u < T.HandTrip(Way) ? (float)u : -1f;
        }

        public bool Moving(double t) => Into(t) >= 0f;

        protected override void Local(double time, out Vector3 offset, out Quaternion turn)
        {
            Vector3 p = T.HandAt(Way, hand, Mathf.Max(0f, Into(time)), out float a);
            offset = p - new Vector3(0f, 0f, T.OrangNear + (hand == 0 ? T.OrangGap : 0f));
            turn = Quaternion.Euler(0f, a, 0f);
        }

        // Back to its square once the hand is home, its floor long gone (or out of it to where the host's is): a cut.
        protected override bool JumpsBetween(double from, double to) =>
            Into(from) >= 0f && Into(to) < Into(from) || from < cutAt && cutAt <= to;

        // Who stands in the square (while at rest), `half` metres round its middle.
        public int Look(float half)
        {
            riders.Clear();
            Vector3 at = StartPosition;
            foreach (var one in MenagerieReach.Launchables(at + Vector3.up * .8f, new Vector3(half, .9f, half), StartRotation))
            {
                Vector3 p = Quaternion.Inverse(StartRotation) * (one.LaunchFrom - at);
                if (Mathf.Abs(p.x) <= half && Mathf.Abs(p.z) <= half && p.y > -.3f && p.y < .6f) riders.Add(one);
            }
            return riders.Count;
        }

        // Not the host: somebody about where the host's hand has them `u` seconds into the trip this PC thought empty.
        public bool LiftedInTime(double u)
        {
            float half = 1.1f, up = T.HandAt(T.WayOf(orang, right), hand, (float)u, out _).y;
            if (up < .35f) return false;
            foreach (var one in MenagerieReach.Launchables(StartPosition + Vector3.up * (up + .3f), new Vector3(half, 1f, half + .6f), StartRotation))
                if (one.LaunchFrom.y - StartPosition.y > .35f) return true;
            return false;
        }

        int CountRiders()
        {
            float half = T.Palm * .5f + .15f;
            int count = 0;
            foreach (var one in MenagerieReach.Launchables(transform.position + Vector3.up * .8f, new Vector3(half, .9f, half), transform.rotation))
            {
                Vector3 p = transform.InverseTransformPoint(one.LaunchFrom);
                if (Mathf.Abs(p.x) <= half && Mathf.Abs(p.z) <= half && p.y > -.3f && p.y < T.HandRim + .5f) count++;
            }
            return count;
        }

        protected override void FixedUpdate()
        {
            double now = ObstacleClock.Now + phase;
            float u = Into(now);
            Solid(u);
            if (u >= 0f && !Judged)
            {
                Riders = CountRiders();
                if (u >= T.HandOpen(Way))
                {
                    Judged = true;
                    if (ObstacleClock.Authority && Riders > 0)
                    {
                        Delivered++;
                        SetDown?.Invoke(this);
                    }
                }
            }
            else Riders = 0;
            base.FixedUpdate();
        }

        // The floor and the walls u seconds into a trip (-1: none): the walls come up a pawn's width out and close in on them.
        void Solid(float u)
        {
            bool under = u >= 0f && u < T.HandOpen(Way), walls = u >= .04f && u < T.HandOut(Way);
            if (floor != null && floor.enabled != under) floor.enabled = under;
            float at = T.Palm * .5f + .06f + .35f * (1f - T.Ease(u / .34f));
            for (int k = 0; k < rim.Length; k++)
            {
                if (rim[k] == null) continue;
                if (walls && (!rim[k].enabled || u < .5f))
                {
                    Vector3 p = rim[k].transform.localPosition;
                    if (k < 2) p.x = k == 0 ? at : -at; else p.z = k == 2 ? at : -at;
                    rim[k].transform.localPosition = p;
                }
                if (rim[k].enabled != walls) rim[k].enabled = walls;
            }
            if (dressed) return;
            for (int k = 0; k < grey.Length; k++)
            {
                bool on = k == 0 ? under : walls;
                if (grey[k] != null && grey[k].enabled != on) grey[k].enabled = on;
            }
        }

        void LateUpdate()
        {
            if (!Withdrawn) return;
            Show(1f - T.Ease((float)(ObstacleClock.Now - withdrawnAt) / .6f));
        }

        // The square's frame: sunk into the step once it is no longer one.
        void Show(float k)
        {
            if (frame == null) return;
            bool on = k > .01f;
            if (frame.gameObject.activeSelf != on) frame.gameObject.SetActive(on);
            if (on) frame.localScale = new Vector3(k, k, k);
        }

        // Edit mode only (the validation's pictures): `u` seconds into a trip (-1: at rest).
        public void PretendForPicture(float u, T.OrangWay way, double time, bool withdrawn = false)
        {
            if (Application.isPlaying) return;
            startedAt = u < 0f ? double.NaN : time - u;
            Way = way;
            withdrawnAt = withdrawn ? time - 1.0 : double.NaN;
            Show(withdrawn ? 0f : 1f);
            Solid(u);
        }
    }

    // ⑥ The orangutans together: which square of each is right (from the section's seed, OnSection: the same on every PC for the
    // round; the C# draw is not the layout script's Python one) and, online, which of them have shown their answer and which
    // are after the farther square's people (one byte).
    public sealed class OrangutanHands : MonoBehaviour, ISectionPart, ISectionNetPart
    {
        [SerializeField] OrangutanHand[] hands = new OrangutanHand[0];   // orangutan o's square h at [2 o + h]
        [SerializeField] OrangutanBody[] bodies = new OrangutanBody[0];
        [SerializeField] int salt = 1121;

        int[] rightOf;
        int shown;

        public int Count => hands.Length;
        public OrangutanHand this[int k] => hands[k];
        public OrangutanBody Body(int o) => bodies[o];
        public int RightOf(int o) { Ready(); return rightOf[o]; }
        public bool Shown(int o) => (shown & (1 << o)) != 0;

        public void Configure(OrangutanHand[] all, OrangutanBody[] apes)
        {
            hands = all;
            bodies = apes;
            Neighbours();
        }

        void Neighbours()
        {
            for (int o = 0; o < bodies.Length; o++)
                if (bodies[o] != null) bodies[o].Between(o > 0 ? bodies[o - 1] : null, o < bodies.Length - 1 ? bodies[o + 1] : null);
        }

        void Awake()
        {
            Neighbours();
            Ready();
        }

        void OnEnable()
        {
            foreach (var h in hands) if (h != null) { h.SetDown -= OnSetDown; h.SetDown += OnSetDown; }
        }

        void OnDisable()
        {
            foreach (var h in hands) if (h != null) h.SetDown -= OnSetDown;
        }

        void Ready()
        {
            if (rightOf != null) return;
            Draw(1);
        }

        public void Draw(int seed)
        {
            rightOf = new int[T.Orangs];
            var rng = new SeededRandom(SeededSchedule.Hash(seed, salt));
            for (int o = 0; o < T.Orangs; o++) rightOf[o] = rng.Next(2);
            foreach (var h in hands) if (h != null) h.SetTrip(h.Hand == rightOf[h.Orang]);
        }

        public void OnSection(PawnRushSection section)
        {
            Draw(section.Seed);
            shown = 0;
            foreach (var h in hands) if (h != null) h.Clear();
            foreach (var b in bodies) if (b != null) b.Clear();
        }

        void OnSetDown(OrangutanHand hand) => Show(hand.Orang, ObstacleClock.Now);

        void Show(int o, double at)
        {
            if (Shown(o)) return;
            shown |= 1 << o;
            foreach (var h in hands)
                if (h != null && h.Orang == o && !h.Right) h.Withdraw(at);
        }

        // ------------------------------------------------------------------ online

        public int NetBytes => 1;

        public void WriteNet(ref NetBlock block)
        {
            int farther = 0;
            for (int o = 0; o < bodies.Length; o++) if (bodies[o] != null && bodies[o].ServesFarther) farther |= 16 << o;
            block.U8((shown | farther) & 255);
        }

        // Not the host: the host's shown answers, for the pictures (a new round there clears them here), and the squares its
        // orangutans are after.
        public void ReadNet(ref NetBlock block)
        {
            int bits = block.ReadU8();
            for (int o = 0; o < T.Orangs; o++)
            {
                if ((bits & (1 << o)) != 0) Show(o, ObstacleClock.Now);
                if (o < bodies.Length && bodies[o] != null) bodies[o].HostServes((bits & (16 << o)) != 0);
            }
        }

        // Edit mode only: an orangutan as if it had shown its answer.
        public void PretendShown(int o, double time)
        {
            if (Application.isPlaying) return;
            shown |= 1 << o;
            foreach (var h in hands)
                if (h != null && h.Orang == o && !h.Right) h.PretendForPicture(-1f, T.OrangWay.Up, time, true);
        }

        public void PretendClear()
        {
            if (Application.isPlaying) return;
            shown = 0;
            foreach (var h in hands) if (h != null) h.PretendForPicture(-1f, T.OrangWay.Up, 0.0);
            foreach (var b in bodies) if (b != null) b.Clear();
        }
    }
}
