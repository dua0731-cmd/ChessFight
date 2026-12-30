using UnityEngine;

namespace ChessFight.RagdollLab
{
    // R1155: what a hold does to the two bodies. On the PC that simulates them only; the others get the poses, as ever. Not in Sword Fight
    // (PoseOverride): there as it was. What it follows, in dy's words (12-26):
    //   13:20 "팔 위치 수정한 건 좋은데, 그러면은 붙잡는 지점도 바뀌잖아. 물리적으로 그것도 반영해야지": the grip is where the hand is seen to be.
    //   17:47 "붙잡은 쪽을 더 강하게 해서 상대를 끌고 갈 수 있게": the captor pulls harder than the one held can. Both pull harder at a sprint and in
    //         leaps ("걷기, 달리기, 점프 달리기 ... 붙잡은 쪽이랑 붙잡힌 쪽 둘 다"), and the more that one does against it the slower it is dragged
    //         ("그런 행동이 일어나는 거에 따라서 붙잡은 쪽이 끌고 가는 게 더 느려지던가 해야 돼").
    //         "넘어지는 게 웃기다고 해서 억지로 넘어지게 해야 할 필요는 없고, 이것도 물리적으로 설득력 있게": nothing pushes it over. It has so much to keep
    //         itself upright with; the pull at the hand turns it over the more, the higher up the hand has it ("점프해서 머리 부분을 잡아가지고
    //         내 쪽으로 끌고 오면서 넘어지기 더 쉽게"), and stepping it holds itself better ("앞으로 걸어나가면서 중심을 바로잡으려 한다던가").
    //   13:23 "끌고 가다가 뒤로든 앞으로든 넘어지면은 그때 손을 놓으면은 넘어지는 거야. 그 모습 그대로".
    public partial class RagdollPawn
    {
        // ------------------------------------------------------------------ where the hand is

        // Where the drawn mitten of the hand that holds lies, given by the drawing on this PC (RagdollVisualSync.Grip): in the chest's space and
        // in the held part's.
        int gripSide;
        Vector3 gripInChest, gripInHeld;
        Rigidbody gripOn;

        PawnHand HandOf(int side) => side == 0 ? handL : handR;

        /// <summary>The mitten of the hand that holds is drawn settled on this part of the one it holds, with its middle here (world).</summary>
        internal void GripDrawn(int side, RagdollPawn on, BodyId part, Vector3 middle)
        {
            if (NetworkPuppet || PoseOverride != null || on.PoseOverride != null || PawnIn(HandOf(side)) != on) return;
            gripSide = side;
            gripOn = on.bodies[(int)part];
            gripInChest = bodies[(int)BodyId.Chest].transform.InverseTransformPoint(middle);
            gripInHeld = gripOn.transform.InverseTransformPoint(middle);
        }

        /// <summary>
        /// The held one's skin gives way to its bodies' turning, its waist most of all, and the mitten goes with the skin: the place on it that is
        /// held goes along (world, where the mitten lies now).
        /// </summary>
        internal void GripSlides(int side, RagdollPawn on, BodyId part, Vector3 middle)
        {
            PawnHand hand = HandOf(side);
            if (NetworkPuppet || !hand.Pivots || PawnIn(hand) != on) return;
            if (hand.HeldBody == on.bodies[(int)BodyId.Head] && part != BodyId.Head)
            {
                GripDrawn(side, on, part, hand.Pivot);   // over the neck, from the head to the body
                return;
            }
            gripInHeld = hand.HeldBody.transform.InverseTransformPoint(middle);
            gripSlides += Time.deltaTime;
        }

        /// <summary>It has just taken hold of this one, by the head, out of a leap: from above. (A PC that only draws the two goes by the height alone.)</summary>
        internal bool TookHead(RagdollPawn on) =>
            Hips.transform.position.y - on.Hips.transform.position.y > HeadFrom
            && (NetworkPuppet || handL.HeldBody == on.bodies[(int)BodyId.Head] || handR.HeldBody == on.bodies[(int)BodyId.Head]);

        const float HeadFrom = 0.2f;    // m that its hips are over the other's

        /// <summary>The one it holds gets on and is not pulled the other way: its head comes out of the hand. One that lies on the floor has to be up again
        /// first. (From snapshots nobody knows.)</summary>
        internal bool HeadSlips(RagdollPawn on) => !NetworkPuppet && on.getsOn && !on.heldOver && !PullsAgainst(on);

        bool PullsAgainst(RagdollPawn on) => Vector3.Dot(Flat(input.move), Flat(on.input.move)) <= -0.1f;

        float gripSlides;                   // s of play that the drawing's last word on where the mitten lies is good for: as long as its frame
        float headOut;                      // s that the head of the one held has been on its way out of the hand
        const float HeadOutMost = 1.5f, HeadOutTilt = 10f;   // s; degrees
        const float GripSlideRate = 2f;     // m/s
        const float HeadUpRate = 1.2f, HeadDownRate = 1.2f;   // m/s: a head that comes up through the hand pushes the whole of the one held off; and back

        /// <summary>The grip goes to the place where the mitten is drawn: what is seen to hold is what holds.</summary>
        void HoldWhereDrawn(RagdollParams p, float dt)
        {
            Rigidbody part = gripOn;
            gripOn = null;
            PawnHand hand = HandOf(gripSide), other = HandOf(1 - gripSide);
            RagdollPawn on = PawnIn(hand);
            if (part != null && on != null && System.Array.IndexOf(on.bodies, part) >= 0)
                hand.HoldAt(bodies[(int)BodyId.Chest], gripInChest, part, SkinOf(part), gripInHeld, p);
            bool holds = on != null && hand.Pivots;
            if (holds && gripSlides > 0f)
                hand.Slide(gripInHeld, (hand.HeldBody != on.bodies[(int)BodyId.Head] ? GripSlideRate : gripInHeld.y > hand.HeldAt.y ? HeadUpRate : HeadDownRate) * dt);
            gripSlides = holds ? Mathf.Max(0f, gripSlides - dt) : 0f;
            // (Bent down to the hand that glides down over its head it is on its way up yet: nothing pulls it over again before that is done.)
            headOut = holds && HeadSlips(on) && (hand.HeldBody == on.bodies[(int)BodyId.Head] || headOut > 0f && on.HipsTilt > HeadOutTilt) ? headOut + dt : 0f;
            if (headOut > 0f && headOut < HeadOutMost) on.heldRising = Mathf.Max(on.heldRising, 2f * dt);
            if (holds && PawnIn(other) == on) other.Lie(p);
            ArmsPass(holds ? on : null, dt);
        }

        /// <summary>
        /// The part of the held one that this hand has: with the other hand carrying it (HoldAt), the part that one has. This hand only lies on it
        /// then (Lie), maybe on a hand of it, and the whole throw of a click (StruggleClick) went into that hand: the body hung still while the hand
        /// whipped about at 20 m/s, and where it met the captor's chest both went down.
        /// </summary>
        internal Collider HeldPart(PawnHand hand)
        {
            PawnHand other = hand == handL ? handR : handL;
            return !hand.Pivots && other.Pivots && PawnIn(other) == PawnIn(hand) ? other.HeldCollider : hand.HeldCollider;
        }

        static Collider SkinOf(Rigidbody part)
        {
            foreach (Collider c in part.GetComponentsInChildren<Collider>())
                if (c.attachedRigidbody == part && !c.isTrigger && ColliderOwner.ContainsKey(c)) return c;
            return null;
        }

        // The arms' bodies are not where the arms are drawn, so they are not in the way of the one that is held: they pass through it, and for a
        // moment after it is let go, until they are back at the sides.
        RagdollPawn armsIn;
        float armsLeft;
        readonly System.Collections.Generic.List<(Collider arm, Collider body)> armsPass = new System.Collections.Generic.List<(Collider, Collider)>();
        const float ArmsBack = 0.3f;   // s

        void ArmsPass(RagdollPawn on, float dt)
        {
            armsLeft = on != null ? ArmsBack : armsLeft - dt;
            if (on == armsIn && on != null || on == null && (armsPass.Count == 0 || armsLeft > 0f)) return;
            foreach (var (arm, body) in armsPass)
                if (arm != null && body != null && !PassesThrough(body)) Physics.IgnoreCollision(arm, body, false);   // (not one that is a ghost by now)
            armsPass.Clear();
            armsIn = on;
            if (on == null) return;
            for (BodyId b = BodyId.ArmL; b <= BodyId.HandR; b++)
                foreach (Collider arm in bodies[(int)b].GetComponentsInChildren<Collider>())
                    foreach (Collider body in on.ownColliders)
                    {
                        if (body == null || !body.enabled || !body.gameObject.activeInHierarchy || Physics.GetIgnoreCollision(arm, body)) continue;
                        Physics.IgnoreCollision(arm, body, true);
                        armsPass.Add((arm, body));
                    }
        }

        // ------------------------------------------------------------------ what the two do to each other

        float footing = 1f;        // 1: its feet are under it; 0: they are off the floor, or it goes by faster than they can step
        bool getsOn;               // held, and it gets where it wants to go
        bool heldOver;             // held, and gone over: it hangs on the hand
        float heldUp = 1f;         // how far it stands on its own feet (0 over)
        float heldRest;            // s that its feet could have kept up since it went over
        float heldRising;          // s that it still has to get up again
        const float HeldRise = 0.6f;
        float holdHop;             // s left of a leap of the other one that has taken it off the floor
        bool heldLeaps;            // held, and in a leap of its own

        /// <summary>Held by another piece (not in Sword Fight).</summary>
        bool HeldLoose => heldTimer > 0f && PoseOverride == null && holder != null && holder.PoseOverride == null;

        /// <summary>Holding one, or held.</summary>
        bool InHold => HeldLoose || PoseOverride == null && (PawnIn(handL) != null || PawnIn(handR) != null);

        /// <summary>The other one in a hold is no floor to this one: the two would leap higher and higher off each other.</summary>
        bool HeldUnderfoot(Collider c) =>
            PoseOverride == null && ColliderOwner.TryGetValue(c, out var other) && other != this && other.PoseOverride == null
            && (HasHandOn(other) || other.HasHandOn(this));

        /// <summary>How fast it goes over what the two are on: on a carriage that drives nobody is dragged along by standing there.</summary>
        Vector3 OverFloor() => Flat(ComVelocity()) - (HeldLoose && holder.Grounded ? holder.carryVel : carryVel);

        /// <summary>It runs from the hand that has it, as long as it keeps some stamina to run away with once it is free (heldReserve).</summary>
        bool HeldMaySprint(RagdollParams p) => HeldLoose && stamina > p.heldReserve;

        /// <summary>And leaps.</summary>
        bool HeldMayJump => HeldLoose && !heldOver;

        /// <summary>It pulls along the one that has it, also when that one hangs at its side and not behind it: that pulls on the grip as much (StruggleClick).</summary>
        bool HeldHauls(Vector3 want) =>
            HeldLoose && Vector3.Dot(OverFloor(), want.normalized) > 0.2f && Vector3.Dot(Flat(holder.input.move), want.normalized) < 0.3f;

        /// <summary>It wants to go somewhere.</summary>
        bool Steps => Flat(input.move).sqrMagnitude > 0.0025f;

        /// <summary>
        /// How far the anchor may lead one that holds or is held, times the leash that it has alone: that is how hard its legs pull. The one that
        /// holds pulls harder than the one held, and either of them harder at a sprint; and one that gets on pulls less and less, the way legs do,
        /// and one that is dragged backwards more and more: so the two go at what is left over of the one's pull, and not at all or nothing.
        /// </summary>
        float HoldPull(RagdollParams p, Vector3 move, Vector3 vel, float top)
        {
            if (!InHold) return 1f;
            float pull = HeldLoose ? p.heldPull * Mathf.Lerp(1f, p.heldSprintPull, sprintBlend) : p.holdPull * Mathf.Lerp(1f, p.holdSprintPull, sprintBlend);
            if (HeldLoose)
                pull *= Mathf.InverseLerp(HeldRunsNoMore, HeldRunsWell, HipsTilt) * Mathf.Lerp(HeldSlips, 1f, footing) * (struggleTimer > 0f ? p.heldThrash : 1f);
            float along = Steps ? Vector3.Dot(vel, move.normalized) / Mathf.Max(0.1f, top) : 0f;
            return pull * Mathf.Clamp(1f - along / HoldPullEnds, HoldPullLeast, HoldPullMost);
        }

        const float HoldPullEnds = 1.4f, HoldPullLeast = 0.1f, HoldPullMost = 1.5f;   // of its top speed; times the pull
        const float HeldRunsWell = 42f, HeldRunsNoMore = 70f;   // degrees of tilt of the one held: down on the floor it pulls at nothing
        const float HeldSlips = 0.75f;                          // of its pull that is left when its feet have lost the floor

        Vector3 holdLean;                  // the way that it leans, times degrees
        const float HoldLeanRate = 90f;    // degrees/s
        const float HoldLeanEnds = 0.7f;   // of its top speed, from which on it need not lean

        /// <summary>Whoever pulls leans into it, away from the hand between the two, the more the less it gets on.</summary>
        Quaternion HoldLean(RagdollParams p, float dt)
        {
            Vector3 way = Flat(input.move), want = Vector3.zero;
            if (InHold && !heldOver && Steps && State == PawnState.Active && !Climbing && !Floating && rope == null)
            {
                way.Normalize();
                Vector3 other = HeldLoose ? holder.bodies[0].position : HeldPlace();
                float apart = Mathf.Clamp01(Vector3.Dot(way, Flat(bodies[0].position - other).normalized) * 2f);   // away from it: else it need not
                want = way * ((HeldLoose ? p.heldBrace : p.holdBrace) * apart * Mathf.Clamp01(1f - Vector3.Dot(OverFloor(), way) / Mathf.Max(0.1f, HoldLeanEnds * TopSpeed)));
            }
            holdLean = Vector3.MoveTowards(holdLean, want, HoldLeanRate * dt);
            float most = holdLean.magnitude;
            return most > 0.01f ? Quaternion.AngleAxis(most, Vector3.Cross(Vector3.up, holdLean / most)) : Quaternion.identity;
        }

        /// <summary>Of the lean that it runs with, what is left to one that runs at the other one in a hold: its head would be in that one's face.</summary>
        float HoldRunsUp()
        {
            if (!InHold) return 1f;
            Vector3 other = (HeldLoose ? holder.bodies[0].position : HeldPlace()) - bodies[0].position;
            return 1f - (1f - HoldRunLean) * Mathf.Clamp01(Vector3.Dot(facing, Flat(other).normalized) * 2f);
        }

        const float HoldRunLean = 0.2f;

        Vector3 HeldPlace()
        {
            RagdollPawn on = PawnIn(handL) ?? PawnIn(handR);
            return on != null ? on.bodies[0].position : bodies[0].position;
        }

        /// <summary>
        /// One that does nothing comes along: how fast its anchor comes after it (/s), which is how little it resists. The one that holds stands
        /// its ground; the one held comes along easily, but digs its feet in with every click that throws it about.
        /// </summary>
        float HoldFollow(RagdollParams p, float follow) =>
            !InHold ? follow : !HeldLoose ? p.holdDragFollow : struggleTimer > 0f && !heldOver ? p.heldDigIn : Mathf.Max(follow, 40f);

        /// <summary>
        /// A hold stretches the anchor's leash, and an anchor far ahead that comes back faster than its damper takes throws the body the other way
        /// (as at a wall: Locomotion): the two shot into each other the moment one of them stopped pulling or was let go of. In a hold, and
        /// for a moment after it, it comes back no faster than that.
        /// </summary>
        Vector3 HoldEases(RagdollParams p, Vector3 next, Vector3 hp, Vector3 vel, float dt)
        {
            holdEase = InHold ? HoldEase : holdEase - dt;
            Vector3 lead = Flat(anchorPos - hp);
            if (holdEase <= 0f || lead.sqrMagnitude < 1e-6f) return next;
            Vector3 way = lead.normalized;
            float back = -Vector3.Dot(Flat(next - anchorPos) / dt - vel, way);
            float most = lead.magnitude * 0.8f / Mathf.Max(0.05f, p.anchorDamperRatio > 0.0001f ? p.anchorDamperRatio : p.damperRatio) + HoldEaseLeast;
            return back > most ? next + way * ((back - most) * dt) : next;
        }

        float holdEase;                                     // s left of it
        const float HoldEase = 0.6f, HoldEaseLeast = 1f;    // s; m/s

        /// <summary>Off the floor in a hold there is nothing to push off from: neither of the two pulls at the other, they fly along.</summary>
        bool HoldGlides(bool planted) => !planted && InHold;

        /// <summary>In a hold the other one's weight cuts a leap short, and as low as the two then are they count as on the floor all the time: it takes
        /// a foot on it to leap again, or they climb through the air.</summary>
        bool HoldOffFeet => InHold && !FootTouches(footL) && !FootTouches(footR);

        /// <summary>
        /// One of the two leaps. The one that holds takes the other one off its feet with it, the way it runs. The one held is held down by the
        /// other: it gets less far, and has that one off its feet for a moment only, in which it is not dragged.
        /// </summary>
        void HoldLeap(RagdollParams p, float up)
        {
            if (!InHold) return;
            bool held = heldLeaps = HeldLoose;
            Vector3 way = Flat(input.move), push = Vector3.zero;
            if (way.sqrMagnitude > 0.04f)
            {
                // A yank in the direction it runs: the faster the two go, the less of one; shared out among all that are to come along, and less
                // with one in the hand that has its feet braced.
                way.Normalize();
                int n = 0;
                bool braced = false;
                foreach (var other in All)
                    if (InHoldWith(other)) { n++; braced |= !held && other.Braced(way); }
                push = way * ((held ? p.heldLeapPush : p.holdLeapPush) * (braced ? HoldYanked : 1f) / Mathf.Max(1, n)
                              * Mathf.Clamp01(1f - Vector3.Dot(OverFloor(), way) / Mathf.Max(0.1f, TopSpeed * LeapYankEnds)));
                AddVelocity(push);
            }
            if (held) TiresCaptors(p, p.holdDrainLeap / Mathf.Max(1, Captors()));
            riseBudget = 0f;   // the other's weight takes its share of the climb: nobody hands it back (GuardJumpRise)
            float rise = RiseOf(up);
            LeapsTo(rise);
            foreach (var other in All)
            {
                if (!InHoldWith(other)) continue;
                // One held that does not hold out goes along from the first moment. Yanked by the hand alone it took all the speed over, as one ball
                // does from another, and the one that leapt hung in the air on the spot.
                bool against = Vector3.Dot(Flat(other.input.move), way) < -0.3f;
                if (!held && !against && other.struggleTimer <= 0f) other.AddVelocity(push);
                // It loses the floor for a moment, a shorter one with its feet braced the other way.
                other.Snatched((held ? p.heldHopTime : p.holdHopTime) * (other.Braced(way) ? HoldBraced : 1f));
                if (other.holdAir <= 0f) other.LeapsTo(rise);
            }
        }

        /// <summary>Which way it goes when it comes to a lip (PawnRushStepOver): one that is dragged where the hand goes, whatever it wants itself.</summary>
        Vector3 HoldStepWay()
        {
            Vector3 dragged = HeldLoose ? Flat(holder.input.move) : Vector3.zero;
            return dragged.sqrMagnitude > 0.04f ? dragged : Flat(input.move);
        }

        /// <summary>The one that holds hops onto a lip: whoever it holds goes up with it. Its weight on the grip kept the hop down, and the two stood
        /// before the lowest stair.</summary>
        void HoldStepsUp(float up, float seconds)
        {
            if (!InHold || HeldLoose) return;
            foreach (var other in All)
            {
                if (!InHoldWith(other)) continue;
                foreach (var rb in other.bodies)
                    if (!rb.isKinematic && rb.linearVelocity.y < up) rb.linearVelocity += Vector3.up * (up - rb.linearVelocity.y);
                other.freeFlight = Mathf.Max(other.freeFlight, seconds);
                other.airTimer = Mathf.Max(other.airTimer, 0.1f);
            }
        }

        /// <summary>On its feet and pulling the other way than this.</summary>
        bool Braced(Vector3 way) => !heldOver && Vector3.Dot(Flat(input.move), way) < -0.3f;

        const float LeapYankEnds = 1.25f;   // of its top speed
        const float HoldBraced = 0.5f;       // times as long off the floor by the other's leap, with its feet braced the other way
        const float HoldYanked = 0.85f;      // times as far a captor's leap takes the two then

        bool InHoldWith(RagdollPawn other) => other != null && other != this && !other.NetworkPuppet && (other.HasHandOn(this) || HasHandOn(other));

        void Snatched(float seconds)
        {
            holdHop = Mathf.Max(holdHop, seconds);
            coyote = 0f;
            Grounded = false;
            freeFlight = Mathf.Max(freeFlight, seconds);
        }

        // Off the floor in a hold, or out of one: s that this still counts; how high its hips may get (m), and how fast the lift that it leapt from
        // takes that up.
        float holdAir, holdTop, holdLift;
        const float LeapAirMost = 1.5f, LeapSpare = 0.03f;   // s; m

        float RiseOf(float up) => up * up / (2f * Mathf.Max(0.1f, -Physics.gravity.y * RiseGravityScale));

        void LeapsTo(float rise)
        {
            holdAir = LeapAirMost;
            holdTop = bodies[0].position.y + rise + LeapSpare;
            holdLift = carryRise;
        }

        /// <summary>It breaks free, maybe in the middle of a leap, or lying against the other one: the leap, the burst and the two bodies that jam
        /// against each other all throw it up at once.</summary>
        void FreeLeap(RagdollParams p)
        {
            if (holdAir <= 0f) LeapsTo(RiseOf(JumpSpeed(p)));
        }

        /// <summary>
        /// One that leaps while the other one is in the air already carries it farther up, and is carried in its turn: neither gets higher than its
        /// own leap takes it, nor does one that breaks free on the way up.
        /// </summary>
        void LeapsNoHigher(float dt)
        {
            if (holdAir <= 0f) return;
            holdAir -= dt;
            if (airTimer <= 0f && Grounded || BodyCarried || Climbing || Floating || rope != null || hookPhase == HookPhase.Pulling || HoldingEnvironment() || State != PawnState.Active)
            {
                holdAir = 0f;
                return;
            }
            holdTop += holdLift * dt;
            float left = Mathf.Max(0f, holdTop - bodies[0].position.y), most = Mathf.Sqrt(2f * -Physics.gravity.y * RiseGravityScale * left);
            float over = ComVelocity().y - holdLift - most;
            if (over > 0f) AddVelocity(Vector3.down * over);
        }

        /// <summary>
        /// The one held stands as anybody does: with its weight over its feet, and so much and no more to hold itself up with (HeldBalance) against
        /// what turns it over. That is the pull at the hand, by the height it has over the hips, and its own legs, which push off from the
        /// floor: pulling away from the hand they run out from under it, stepping after the hand they come back under it. Gone over it hangs
        /// on the hand, until the floor goes by slowly enough for its feet to find it again.
        /// </summary>
        void HeldStands(RagdollParams p, float dt)
        {
            holdHop -= dt;
            LeapsNoHigher(dt);
            if (!HeldLoose || State != PawnState.Active || Climbing || Floating || rope != null)
            {
                heldOver = getsOn = heldLeaps = false;
                heldUp = footing = 1f;
                heldRising = 0f;
                return;
            }
            Vector3 way = Flat(input.move).normalized, vel = OverFloor();
            float along = Vector3.Dot(vel, way);
            bool steps = Steps, stands = Grounded && holdHop <= 0f;
            getsOn = steps && along > 0.1f;
            float keepUp = FeetKeepUp(p, along);
            if (stands) heldLeaps = false;
            // (In a leap of its own it holds itself as anybody does in one; snatched off the floor it has nothing.)
            float under = !stands ? (heldLeaps ? HeldLeapFooting : 0f) : 1f - Mathf.InverseLerp(keepUp, keepUp * FeetLost, vel.magnitude);
            footing = Mathf.MoveTowards(footing, under, dt / (under > footing ? 0.3f : 0.2f));
            heldRising -= dt;
            if (heldOver)
            {
                heldRest = vel.magnitude < (steps ? keepUp : p.heldRiseSpeed) ? heldRest + dt : 0f;
                if (heldRest >= p.heldRiseAfter)
                {
                    heldOver = false;
                    heldRising = HeldRise;
                    footing = 1f;
                }
            }
            else
            {
                heldOver = HipsTilt > p.heldFallTilt && heldRising <= 0f;
                heldRest = 0f;
            }
            float high = bodies[0].position.y - groundY;
            if (groundFound && holdHop <= 0f && high > 0f && (Grounded || heldOver && high < standHeight + 0.1f))
            {
                // Feet that cannot keep up drag over the floor and hold the two up, and so does all of it once it has gone over: what no longer walks
                // along is heavy. (The bodies themselves are smooth: Skin.)
                Vector3 drag = vel.normalized * (-Mathf.Clamp01(vel.magnitude / DragFrom) * HeldWeight * (heldOver ? p.heldFloorFriction : p.heldFootFriction * (1f - footing)));
                bodies[0].AddForce(drag);
                // What its legs do they do at the floor: that much lower than the hips, which the anchor moves instead of them. Pulling the other way
                // they run on ahead of its body; and feet that trail behind it trip it.
                Vector3 feet = steps ? Flat(anchorPos - bodies[0].position) * (anchorJoint.xDrive.positionSpring * p.heldLegPush) : Vector3.zero;
                if (!heldOver) bodies[0].AddTorque(Vector3.Cross(feet + drag, Vector3.up) * high);
            }
            heldUp = Mathf.MoveTowards(heldUp, heldOver ? 0f : 1f, dt / (heldOver ? 0.1f : 0.3f));
            if (holder.handL.Pivots) holder.handL.Twist(p, heldUp);
            if (holder.handR.Pivots) holder.handR.Twist(p, heldUp);
        }

        const float HeldRuns = 0.8f;      // of its top speed: how fast its legs go at the least while it wants to go somewhere

        /// <summary>How fast the floor may go by under its feet (m/s): somebody who does nothing is walked along; one that steps along keeps up with
        /// as much as it walks or runs itself; one that pulls the other way soon slips.</summary>
        float FeetKeepUp(RagdollParams p, float along) => !Steps ? p.heldIdleSpeed : along > 0f ? TopSpeed * FeetSpare : p.heldDigSpeed;

        const float HeldLeapFooting = 0.7f;
        const float HeldWeight = 600f;    // N
        const float DragFrom = 0.4f;      // m/s, from which on it drags with all its weight
        const float FeetSpare = 1.15f;    // of its own top speed
        const float FeetLost = 1.25f;     // times what they keep up with: they are lost

        /// <summary>
        /// All that it keeps itself upright with (N m): more while it steps, next to nothing with its feet lost, and less and less the farther its weight
        /// is out over them.
        /// </summary>
        float HeldBalance(RagdollParams p)
        {
            if (!HeldLoose) return float.MaxValue;
            float most = heldRising > 0f ? HeldGetsUp : Steps ? p.heldStepBalance : p.heldBalance;
            return Mathf.Max(1f, most * Mathf.Lerp(HeldFeetless, 1f, footing) * (1f - Mathf.InverseLerp(p.heldFallTilt * 0.5f, p.heldFallTilt * 1.2f, HipsTilt) * (heldRising > 0f ? 0f : 1f)));
        }

        /// <summary>How firmly one that pulls at somebody holds itself as it leans, times as firmly as it stands alone. Not one that clicks to get free: that throws it about as ever.</summary>
        float HoldFirm(RagdollParams p) => !InHold || heldOver || struggleTimer > 0f ? 1f : p.holdFirm;

        const float HeldFeetless = 0.2f;   // of its balance, without its feet
        const float HeldGetsUp = 900f;     // N m, while it gets up again

        // ------------------------------------------------------------------ what it takes of the one that holds

        // dy, 12-28 03:40: "붙잡기 자체가 스태미너를 소모하도록 ... 적을 붙잡고 있는 동안 천천히 스태미나가 소모되고 적의 저항이 심하면 심할수록 그 소모도 좀 더
        // 많이 되는 거지. 0이 되면 적이 풀리되 꼭 그게 0이 되어야만 풀리는 게 아니라 붙잡힌 사람이 좌클릭을 연타해가지고 버둥거리다가 어느 정도 반발력이 생겼을 때
        // 스태미너가 다 소모되지 않아도 탈출할 수 있도록". 03:43 "이대로 만들어서 게임에 넣어보자" to the rest: out of breath it takes hold of nobody until it is
        // back at sprintResume, as after a sprint; struggling costs the one held nothing. Letting go and taking hold again and again kept somebody for good
        // (the team's meeting, 12-26): between two such holds there is no time to get any breath back (staminaRecoverDelay), so that ends with the bar too.

        /// <summary>Holding this one takes stamina. Not in Sword Fight, nor in 폰 러쉬 추가판 (EndlessHold).</summary>
        bool HoldCosts(RagdollPawn on) => on != null && P.holdDrain > 0f && !EndlessHold && PoseOverride == null && on.PoseOverride == null;

        // 폰 러쉬 추가판 (R1257), dy 12-30 19:59: "붙잡기는 일단 우리 수정 전에 무한 붙잡기 가능하던 그때 버전으로 해보자. 그때가 사기였긴 했지만 재밌어서 그거
        // 보고 다듬으면 어떨까 싶었어". There the grab goes by the rules of the team's meeting of 12-26: a hold takes no breath, one out of breath still takes hold,
        // letting go and taking hold again keeps somebody for good, and one captor's grip bears the clicks for 3 to 4 s. The numbers of then: struggleGripForce,
        // struggleFastest and struggleStamina, which are 1200, 2 and 0 since 12-28. What was only wrong then stays mended: a hand that took hold of the floor,
        // two that went down together at a click, no way over a low step, one held that hauled a walking captor backwards by leaping (heldLeapPush, 1.3 then).
        // Asked anew every time: the room's mode turns it on and off.
        bool EndlessHold => ChessFight.Network.PawnRushPlus.On && PoseOverride == null;
        const float EndlessBears = 1700f, EndlessFastest = 3f, EndlessClick = 0.06f;   // N s; s; s of the held one's own stamina a click

        float Fastest(RagdollParams p) => holder == null ? TalonsFastest : EndlessHold ? EndlessFastest : p.struggleFastest;

        float ClickCosts(RagdollParams p) => EndlessHold ? EndlessClick : p.struggleStamina;

        /// <summary>Out of breath it has no strength left to hold <paramref name="on"/> with.</summary>
        internal bool TooTiredFor(RagdollPawn on) => Exhausted && on != this && HoldCosts(on);

        float captorsLeft = 1f;   // held: how much breath is left to the one of its captors that has most of it (0..1)

        float CaptorsLeft()
        {
            float left = 0f;
            foreach (var other in All)
                if (other != null && other != this && other.HasHandOn(this)) left = Mathf.Max(left, other.HoldCosts(this) ? other.Stamina : 1f);
            return left;
        }

        /// <summary>Every step that it has somebody in its hands: its stamina goes down, faster the harder that one pulls the other way with its legs. (Its clicks
        /// and leaps count as they come: StruggleClick, HoldLeap.) With none left its hands open.</summary>
        void HoldTires(RagdollParams p, float dt)
        {
            RagdollPawn left = PawnIn(handL), right = PawnIn(handR);
            HoldTires(p, left, dt);
            if (right != left) HoldTires(p, right, dt);
            if (!Exhausted) return;
            if (HoldCosts(left)) left.SlipsFrom(this, p);
            if (HoldCosts(right) && PawnIn(handR) == right) right.SlipsFrom(this, p);
        }

        void HoldTires(RagdollParams p, RagdollPawn on, float dt)
        {
            if (HoldCosts(on)) UseStamina(p, (p.holdDrain + p.holdDrainResist * p.holdDrainPull * on.HoldsOut(p) / Mathf.Max(1, on.Captors())) * dt);
        }

        /// <summary>How hard its legs pull it away from the hand: 0 for one that does not, 1 for one that walks, more at a sprint.</summary>
        float HoldsOut(RagdollParams p) =>
            !HeldLoose || heldOver || State != PawnState.Active || !PullsAway(Flat(bodies[0].position - holder.Hips.position)) ? 0f
            : Mathf.Clamp01(Flat(input.move).magnitude) * Mathf.Lerp(1f, p.heldSprintPull, sprintBlend) * Mathf.Lerp(HeldSlips, 1f, footing);

        /// <summary>What this one just did (a click, a leap) took so much of the breath of each that has a hand on it (s of stamina, before holdDrainResist).</summary>
        void TiresCaptors(RagdollParams p, float seconds)
        {
            seconds *= p.holdDrainResist;
            if (seconds <= 0f) return;
            foreach (var other in All)
                if (other != null && other != this && other.HasHandOn(this) && other.HoldCosts(this)) other.UseStamina(p, seconds);
        }

        /// <summary>The hands of <paramref name="captor"/> have no strength left for this one. In the middle of struggling, and nobody else has it: it tears itself
        /// out of them, which is getting free by its own doing (BreakFree), the harder the more it had built up. Else it is just not held any longer.</summary>
        void SlipsFrom(RagdollPawn captor, RagdollParams p)
        {
            if (State == PawnState.Active && sinceStruggleTap < JustStruggled && Captors() <= 1)
            {
                BreakFree(p, Flat(bodies[0].position - captor.Hips.position), p.struggleByForce >= 0.5f, 1f, Mathf.Lerp(TornOut, 1f, escapeProgress));
                return;
            }
            foreach (var hand in new[] { captor.handL, captor.handR })
                if (Holds(hand, this)) hand.Release();
        }

        const float JustStruggled = 0.5f;   // s since its last click
        const float TornOut = 0.5f;         // of the burst at the least

        /// <summary>A hand of <paramref name="captor"/> has let go of this pawn: over as it is, and nobody else has it, it falls just so. Not when it was
        /// thrown off (ReleaseHolders): a king that lay in a hand and took his step out of it was floored by his own skill.</summary>
        internal void NotifyLetGo(RagdollPawn captor)
        {
            if (NetworkPuppet || PoseOverride != null || captor.PoseOverride != null || State != PawnState.Active || grabImmune > 0f || launched || throwsOff) return;
            if (HipsTilt < P.heldFallTilt && !heldOver || Captors() > 0) return;
            heldTimer = 0f;
            KnockCause(captor, null);
            Knockdown("놓쳐서 넘어짐");
        }
    }
}
