using System.Collections.Generic;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    // R1155 (12-26, dy: "적을 붙잡을 때 팔이 적에 닿아있는게 아니라 너무 공중에 떠있는 모습"): a mitten that holds a piece lies on it.
    // The arms are stubs, and two pieces side by side touch at their bases and heads long before a stub's end is at the other's waist: drawn as
    // the bodies stand, a holding mitten hung 3 to 28 cm off the one it held. Drawing the arms out to it (the first try) made sticks of them -
    // dy: "팔을 저따구로 늘리면 어떡해 기괴하게 판정을 바꾸던가 아니면 그냥 그대로 있는 게 낫지". So an arm keeps its length, and the one that holds is drawn
    // as somebody who takes hold with a short arm: a step nearer, the shoulder of the holding hand ahead, leaning in as far as the two
    // bodies leave room (FindStance: among many stances when a hand takes hold, then among the ones next to it). Where even that does not
    // reach, the mitten stops short.
    // Drawing only, the same on every screen: the bodies, their joints and what they weigh on each other are untouched.
    public partial class RagdollVisualSync
    {
        const float GripEase = 0.1f;       // s that a mitten takes onto the body
        const float GripBack = 0.2f;       // s back to its own place
        const float GripSweep = 60f;       // degrees that an arm may turn in that time; for more of them it takes the longer
        const float GripPress = 0.01f;     // m that it is pressed in, so that it touches from every side
        const float ArmMost = 1.1f, ArmLeast = 0.85f;   // times its own length: no longer and no shorter than this is an arm drawn
        const float GripStray = 0.05f;     // m that a spot may get out of reach before the hand takes another
        const float HeadStray = 0.2f;      // m that a head may, which the hand has got: coming down from a leap it pulls that down after it
        const float HeadTop = 0.93f;       // of a head's places are lower than the one at which the hand has it once it is all the way down (a cross, a ball sticks out)
        const float HeadDownFrom = 30f, HeadDownMost = 65f;   // degrees that a body is bent toward the hand, from which on and until which its head comes up through that
        const float HeadTurns = 15f;       // degrees that it has to come back from there, or go down again, to count as doing so
        const float GripPause = 0.1f;      // s between two looks for a spot, while there is none within reach
        const float SpotApart = 0.045f;    // m between two spots of a body

        /// <summary>One mitten of a mesh, and the arm stub it is on.</summary>
        sealed class Mitten
        {
            public Vector3 ball;                   // its middle, in its bone's space
            public float radius;                   // m
            public float stub;                     // m from the shoulder to the stub's end
            public float reach;                    // m from the shoulder to its middle: how long the arm is
        }

        sealed class Grip
        {
            public int arm = -1, hand = -1;        // this side's entries
            public Mesh worn;                      // the mesh that the mitten belongs to
            public Mitten mitten;
            public int spot = -1;                  // the one it lies on (-1: none)
            public float lift;                     // m that the mitten is kept off the spot, so that nothing beside it sinks in
            public float look;                     // Time.time of the next look for a spot
            public float eased = 1f;               // 0..1: how far it has come from there to where it goes now
            public Vector3 from;                   // where it came from, in the chest body's space
            public Vector3 drawn;                  // where it was drawn last, in the chest body's space
            public bool rests = true;              // it is on its way back to its own place, or there
            public Vector3 went, pace, calm;       // where it was to go last, how fast that has gone lately (m/s), and where it is of late: in the chest body's space
        }

        readonly Grip[] grips = { new Grip(), new Grip() };
        int drawnIn = -1;                          // the frame that it was drawn in last

        // The stance of one that holds: degrees that the shoulder of the holding hand is ahead, degrees that it leans in (below 0: back), m that
        // it is nearer, and the share of its turn that the head turns back, to look at the one it holds.
        struct Stance
        {
            public float turn, lean, step, look;
            public Stance(float turn, float lean, float step, float look) { this.turn = turn; this.lean = lean; this.step = step; this.look = look; }
        }

        RagdollPawn holds;                         // the one it holds
        int lead;                                  // by this hand (0 left, 1 right)
        Stance stance, stanceNow;
        float stanceAge, stanceNext;               // s that it holds; Time.time of the next look for a better stance
        float close;                               // 0..1: how far into the stance
        Vector3 toward = Vector3.forward;          // along the floor to the one it holds
        Vector3 raised = Vector3.up;               // what the stance takes for up
        bool settled;                              // its mitten has come to lie on that one: from then on that is where its hand is
        bool shifts;                               // that mitten is on its way to another place on the same one
        bool byHead;                               // it came from above and took that one by the head: there it holds it
        bool offHead;                              // this one's head has come out of that hand: it does not go there again
        bool rises;                                // that one gets up again, bent toward this one, which stands back from it as long as that takes
        int riseSpot = -1;                         // the place on it where the hand is drawn meanwhile (-1: not found yet)
        float riseLift, riseNext;                  // how far off that, and Time.time of the next look for one
        float headNext;                            // Time.time of the next look at how far that head has come down
        float misses;                              // s that a mitten that had settled has been short of its spot
        bool low;                                  // it settled on one that was over
        float risen;                               // s that this one has been on its feet since
        Vector3 layAt;                             // where it lay when it had settled, in the chest body's space
        float layHigh;                             // and how high up on the one held (at rest)
        float headHigh;                            // and where that head was taken: there the hand has it again once it is up
        bool headRises;                            // that head is on its way up again
        float headTurned;                          // degrees that it was down at the most before that, or at the least since
        Vector3 goesRound;                         // m along the skin from its spot to where it lies
        Vector3 headed, stood;                     // toward and raised at that time, in the chest body's space
        Vector3 nudge;                             // m along the floor on top of the stance's step, so that the arm reaches the spot
        const float CloseEase = 0.14f, OpenEase = 0.2f;   // s into it and out of it
        const float StanceNew = 0.5f, StanceSoon = 0.03f, StanceLate = 0.12f;   // s after a hand took hold; s between two looks until then, and later

        /// <summary>This one's skeleton for this frame: its own turn, or earlier for one who holds it.</summary>
        void Draw()
        {
            if (drawnIn == Time.frameCount || !isActiveAndEnabled) return;
            // A per-screen hit stop (R111, online): the picture holds still while the bodies go on.
            if (pawn.VisualHeld)
            {
                // R1237: a cut piece is knocked back in the held picture already (RagdollVisualSync.Flinch.cs)
                if (!DrawFlinch(true)) return;
                drawnIn = Time.frameCount;
                Posed?.Invoke();
                return;
            }
            drawnIn = Time.frameCount;
            ReadyGrips();
            Pose();
            DrawAsked();
            DrawGrip();
            DrawFlinch(false);
            Posed?.Invoke();
        }

        /// <summary>After it is posed: the stance of one that holds somebody, and its mittens on the one it holds.</summary>
        void DrawGrip()
        {
            RagdollPawn on = pawn.GripOf(holds != null ? lead : -1, holds, out int hand);
            bool again = false;
            RagdollVisualSync body = on != null ? on.VisualSync : null;
            if (body == null && close <= 0f && grips[0].rests && grips[1].rests && grips[0].eased >= 1f && grips[1].eased >= 1f)
            {
                holds = null;
                return;
            }
            if (!Measure(grips[0], 0) || !Measure(grips[1], 1)) return;
            if (body != null)
            {
                body.Draw();
                if (on != holds || hand != lead) settled = false;
            }
            risen = settled && low && body != null && body.Bent() < GripStands ? risen + Time.deltaTime : 0f;
            if (risen > GripRisen)
            {
                // Held where it lay it is up now, and the one that holds still bends down to it, head in head: that takes hold as of any other.
                settled = shifts = false;
                again = true;
            }
            else if (settled && body != null && body.spots != null && grips[lead].spot >= 0 && Slips(on, body, body.spots.head[grips[lead].spot]))
            {
                // Held by its head, one that runs off or gets up pulls that out of the hand: that goes down over it to its body, and has hold of it all the
                // way. Hanging on up there the hand had it leaning back, and was pulled up on top of it.
                if (body.spots.head[grips[lead].spot]) { offHead = true; shifts = false; layHigh = body.spots.high[grips[lead].spot]; }
                else { settled = shifts = false; again = true; }
            }
            else if (offHead && settled && body != null && grips[lead].spot >= 0 && body.spots.head[grips[lead].spot] && !pawn.NetworkPuppet && !pawn.HeadSlips(on))
                offHead = false;   // it did not get away
            // The head that this one has goes down, or comes up, right in front of its own: that makes room at once.
            bool crowds = settled && body != null && (byHead || offHead) && body.Bent() > HeadUpAt && (offHead || body.Bent() < HeadIsDown);
            // Coming up it is bent toward this one, its head ahead of the place on its body where the grip goes: as near as the arm needs for that, the two
            // heads went through each other for half a second. Until it is upright this one stands back, and the hand has what comes up under it.
            if (rises != (crowds && offHead))
            {
                rises = !rises;
                riseSpot = -1;
                riseNext = 0f;
                if (body != null && grips[lead].spot >= 0) Turn(grips[lead], false, grips[lead].drawn);
            }
            if (settled)
            {
                // The grip goes with the chest (RagdollPawn.GrabHold), so the whole drawn body does: about the chest's own up, however the one
                // that holds leans or is pulled over. About the world's up its shoulder went 8 cm off the hand's place, and no arm reached it.
                Transform chest = pawn.bodies[(int)BodyId.Chest].transform;
                toward = chest.TransformDirection(headed);
                raised = chest.TransformDirection(stood);
            }
            else if (body != null)
            {
                Vector3 way = Vector3.ProjectOnPlane(on.Hips.transform.position - pawn.Hips.transform.position, Vector3.up);
                // Back from the chest's up to the world's: at once that threw the whole drawn body over in a single frame.
                float most = holds == null ? Mathf.PI : Rights * Mathf.Deg2Rad * Time.deltaTime;
                if (way.sqrMagnitude > 1e-4f) toward = Vector3.RotateTowards(toward, way.normalized, most, 0f);
                raised = Vector3.RotateTowards(raised, Vector3.up, most, 0f);
            }
            if (on != null)
            {
                bool fresh = holds == null, other = on != holds || hand != lead;
                if (other)
                {
                    holds = on;
                    lead = hand;
                    stanceAge = 0f;
                    stanceNext = 0f;
                    shifts = offHead = false;
                    away = askFor = Vector2.zero;
                    byHead = pawn.TookHead(on);
                    headRises = false;
                    headTurned = 0f;
                    foreach (Grip g in grips) { g.spot = -1; g.look = 0f; }
                }
                else if (again)
                {
                    stanceNext = 0f;
                    Turn(grips[lead], false, grips[lead].drawn);
                    grips[lead].spot = -1;
                    grips[lead].look = 0f;
                }
                stanceAge += Time.deltaTime;
                if (Time.time >= stanceNext || crowds && stanceNext > Time.time + StanceSoon)
                {
                    stanceNext = Time.time + (stanceAge < StanceNew || crowds ? StanceSoon : StanceLate);
                    FindStance(body, other || again);
                    if (fresh) stanceNow = stance;
                }
            }
            else holds = null;
            close = Mathf.MoveTowards(close, on != null ? 1f : 0f, Time.deltaTime / (on != null ? CloseEase : OpenEase));
            float dt = Time.deltaTime;
            stanceNow = new Stance(Mathf.MoveTowards(stanceNow.turn, stance.turn, 150f * dt), Mathf.MoveTowards(stanceNow.lean, stance.lean, (crowds ? 150f : 45f) * dt),
                Mathf.MoveTowards(stanceNow.step, stance.step, (crowds ? 1f : 0.5f) * dt), Mathf.MoveTowards(stanceNow.look, stance.look, 3f * dt));
            Nudge(on != null && close >= 1f && !rises ? body : null, crowds);
            awayNow = Vector2.MoveTowards(awayNow, on != null ? away : Vector2.zero, (crowds ? 2f : 1f) * AwayRate * dt);
            if (body != null) body.AskAway(askFor, -toward, crowds);
            if (close > 0f) TakeStance(Ease(close));
            DrawMitten(lead, body, -1);
            DrawMitten(1 - lead, body, lead);
            if (on != null && close >= 1f)
            {
                if (!settled || shifts) Settle(on, body);
                if (settled && !shifts && body != null && body.SpotAt(grips[lead].spot, out Vector3 at, out Vector3 normal))
                    pawn.GripSlides(lead, on, body.PartOf(grips[lead].spot), at + normal * (grips[lead].mitten.radius - GripPress + grips[lead].lift) + goesRound);
            }
        }

        const float GripMisses = 0.1f, GripRisen = 0.2f;   // s
        const float Rights = 180f;                         // degrees/s
        const float HeadUpAt = 12f, HeadIsDown = 80f;      // degrees that one is bent, from which on its head is no more up, and is down
        const float GripStands = 22f, GripDown = 35f;      // degrees that the chest of one that is up is bent at the most, and of one that is down at the least

        /// <summary>
        /// The hand takes hold anew. A PC that only draws the two is not told why: there it does once it has been short of its spot for a moment,
        /// for then the one on the host has.
        /// </summary>
        bool Slips(RagdollPawn on, RagdollVisualSync body, bool head) =>
            pawn.NetworkPuppet ? misses > GripMisses && Upright() && body.Upright() : head && !offHead && pawn.HeadSlips(on);

        /// <summary>
        /// The mitten of the hand that holds has come to lie on the one held: the body underneath takes hold there (RagdollPawn.GrabHold), and
        /// its place on the holder's chest stays that for as long as it does; the stance is one in which the arm reaches it. A place that turns
        /// away from the hand - the muzzle of a knight that looks round - is given up for one within reach, and the body takes hold there.
        /// </summary>
        void Settle(RagdollPawn on, RagdollVisualSync body)
        {
            Grip g = grips[lead];
            if (g.rests || g.eased < 1f || g.spot < 0 || body == null || !body.SpotAt(g.spot, out Vector3 at, out Vector3 normal)) return;
            Transform chest = pawn.bodies[(int)BodyId.Chest].transform;
            Vector3 middle = chest.TransformPoint(g.drawn);
            if ((at + normal * (g.mitten.radius - GripPress + g.lift) - middle).sqrMagnitude > GripLies * GripLies) return;
            shifts = false;
            layAt = g.drawn;
            layHigh = body.spots.high[g.spot];
            headHigh = settled ? Mathf.Min(headHigh, layHigh) : layHigh;
            if (!settled)
            {
                settled = true;
                low = body.Bent() > GripDown;
                headed = chest.InverseTransformDirection(toward);
                stood = chest.InverseTransformDirection(raised);
            }
            pawn.GripDrawn(lead, on, body.PartOf(g.spot), middle);
        }

        const float NudgeMost = 0.12f, NudgeRate = 1f;   // m; m/s
        const float NudgeSoon = 0.05f;     // s that it takes to go along
        const float NudgeRoom = 0.05f;     // of an arm's length that it goes along farther than need be: then the arm has room, and the body stands still
        const float NudgeBack = 0.25f;     // m/s at which it goes back again, as far as the arm lets it

        /// <summary>
        /// As the two move, the spot goes nearer to the shoulder and farther from it: the one that holds goes along, so that its arm reaches it as long
        /// as it is. Only when it does not: with a step worked out anew every frame the whole drawn body trembled with the skin of the one it held.
        /// </summary>
        void Nudge(RagdollVisualSync body, bool crowds)
        {
            Vector3 want = Vector3.zero;
            Grip g = grips[lead];
            if (body != null && g.spot >= 0 && body.SpotAt(g.spot, out Vector3 at, out Vector3 normal))
            {
                Vector3 floor = Floor();
                StanceMove(stanceNow, floor, out Quaternion turn, out Vector3 to);
                Vector3 way = at + normal * (g.mitten.radius - GripPress + g.lift) + goesRound - (turn * (stretch[g.arm].position - floor) + to);
                float high = way.y, least = g.mitten.reach * ArmLeast, most = g.mitten.reach * ArmMost, room = crowds ? 0f : g.mitten.reach * NudgeRoom;
                way.y = 0f;
                float Long(Vector3 step) => Mathf.Sqrt((way - step).sqrMagnitude + high * high);
                float now = Long(nudge);
                want = nudge;
                if (now > most || now < least)
                {
                    float aim = now > most ? most - room : least + room;
                    Vector3 left = way - nudge;
                    if (left.sqrMagnitude > 1e-4f) want = Vector3.ClampMagnitude(way - left.normalized * Mathf.Sqrt(Mathf.Max(0f, aim * aim - high * high)), NudgeMost);
                }
                else
                {
                    Vector3 back = Vector3.MoveTowards(nudge, Vector3.zero, (crowds ? NudgeRate : NudgeBack) * Time.deltaTime);
                    float then = Long(back);
                    if (then < most - room && then > least + room) { nudge = back; return; }
                }
            }
            nudge += Vector3.ClampMagnitude((want - nudge) * (1f - Mathf.Exp(-Time.deltaTime / NudgeSoon)), NudgeRate * Time.deltaTime);
        }

        const float GripLies = 0.015f;   // m off its spot at which a mitten still lies on it

        /// <summary>The body that a spot moves with.</summary>
        BodyId PartOf(int spot)
        {
            Transform bone = spotBones[spots.weights[spot * 3].boneIndex0];
            foreach (Entry e in entries)
                if (e.bone == bone) return (BodyId)(e.driverB >= 0 && e.blend >= 0.5f ? e.driverB : e.driverA);
            return BodyId.Chest;
        }

        static float Ease(float t) => t * t * (3f - 2f * t);

        /// <summary>One mitten: onto the best spot that its arm reaches at its own length; else as near as it comes; nobody held, back to its place.</summary>
        void DrawMitten(int side, RagdollVisualSync body, int beside)
        {
            Grip g = grips[side];
            Transform arm = stretch[g.arm], hand = entries[g.hand].bone, chest = pawn.bodies[(int)BodyId.Chest].transform;
            Vector3 shoulder = arm.position, free = hand.TransformPoint(g.mitten.ball), goal = free;
            float longest = g.mitten.reach * ArmMost, missed = 0f;
            if (body != null)
            {
                Vector3 at = default, normal = default, along = Vector3.zero;
                bool round = side == lead && settled && !shifts && g.spot >= 0 && (offHead || !body.spots.head[g.spot]);
                if (round)
                {
                    // The pieces are turned on a lathe: one that turns about turns in the hand, which stays where it is.
                    Vector3 lay = chest.TransformPoint(layAt);
                    // One that gets up out of the hand that had its head is bent down to that. It goes down over head and neck and body until it has hold of
                    // that where it is itself, and lets it straighten up.
                    if (offHead) layHigh = Mathf.MoveTowards(layHigh, Mathf.Clamp(lay.y - Floor().y, RestHips, layHigh), HandDown * Time.deltaTime);
                    if (body.RoundTo(lay, layHigh, offHead, g, out int next, out float off))
                    {
                        Turn(g, false, g.drawn);
                        g.spot = next;
                        g.lift = off;
                    }
                    if (body.SpotAt(g.spot, out at, out normal)) along = body.Round(g.spot, at + normal * (g.mitten.radius - GripPress + g.lift), lay);
                }
                else if (side == lead && settled && !shifts && byHead && !offHead && g.spot >= 0 && Time.time >= headNext)
                {
                    headNext = Time.time + StanceSoon;
                    if (body.HeadThrough(chest.TransformPoint(layAt), headHigh, HeadDown(body), g, out int next, out float off))
                    {
                        Turn(g, false, g.drawn);
                        g.spot = next;
                        g.lift = off;
                    }
                }
                bool lies = g.spot >= 0 && body.SpotAt(g.spot, out at, out normal)
                            && Vector3.Distance(shoulder, at + normal * (g.mitten.radius - GripPress + g.lift)) < longest + (side == lead && settled && body.spots.head[g.spot] ? HeadStray : GripStray);
                if (!lies && Time.time >= g.look)
                {
                    g.look = Time.time + GripPause;
                    bool kept = side == lead && settled && g.spot >= 0;
                    Vector3 other = beside >= 0 && grips[beside].spot >= 0 ? chest.TransformPoint(grips[beside].drawn) : Vector3.positiveInfinity;
                    if (body.BestSpot(shoulder, g.mitten, other, side == lead && offHead, byHead && !offHead, out int spot, out float lift) && (spot != g.spot || g.rests)
                        && (!kept || body.SpotAt(spot, out at, out normal) && Vector3.Distance(shoulder, at + normal * (g.mitten.radius - GripPress + lift)) < longest))
                    {
                        shifts |= kept;
                        Turn(g, false, g.rests && g.eased >= 1f ? chest.InverseTransformPoint(free) : g.drawn);
                        g.spot = spot;
                        g.lift = lift;
                    }
                    lies = g.spot >= 0 && body.SpotAt(g.spot, out at, out normal);
                }
                else if (!lies) lies = g.spot >= 0 && body.SpotAt(g.spot, out at, out normal);
                if (side == lead) goesRound = lies ? along : Vector3.zero;
                if (lies)
                {
                    goal = at + normal * (g.mitten.radius - GripPress + g.lift) + along;
                    if (side == lead && rises && body.RisesUnder(this, shoulder, g, chest.TransformPoint(g.drawn), out Vector3 there)) goal = there;
                    Vector3 way = goal - shoulder;
                    float far = way.magnitude, off = far - longest;
                    if (off > GripLies) missed = misses + Time.deltaTime;
                    if (off > 0f)
                    {
                        // Out of reach: it points there, the less the farther off it is, and keeps its length. One that has hold does so altogether as long
                        // as it is only just short of it: there it shook with its own free arm.
                        float still = Mathf.Clamp01(1f - (side == lead && settled ? off - GripStray : off) / FarOff);
                        goal = shoulder + Vector3.Slerp((free - shoulder).normalized, way / far, 0.4f + 0.6f * still) * Mathf.Lerp(g.mitten.reach, longest, still);
                    }
                    if (side != lead) goal = chest.TransformPoint(Calm(g, chest.InverseTransformPoint(PastOwn(g, shoulder, goal, Mathf.Clamp01(off / GripStray)))));
                }
            }
            else if (!g.rests) Turn(g, true, g.drawn);
            if (side == lead) misses = settled ? missed : 0f;
            // About the shoulder: straight from one place to the other a mitten went by next to that, and the arm flew round in a single frame.
            Vector3 left = chest.TransformPoint(g.from) - shoulder, right = goal - shoulder;
            float sweep = g.eased < 1f ? Mathf.Max(1f, Vector3.Angle(left, right) / GripSweep) : 1f;
            g.eased = Mathf.MoveTowards(g.eased, 1f, Time.deltaTime / ((g.rests ? GripBack : GripEase) * sweep));
            if (g.rests && g.eased >= 1f) return;
            Vector3 middle = g.eased < 1f ? shoulder + Vector3.Slerp(left, right, Ease(g.eased)) : goal;
            DrawArmTo(g, arm, hand, free, ref middle, side == 0 ? -1f : 1f);
            g.drawn = chest.InverseTransformPoint(middle);
        }

        const float FarOff = 0.12f;   // m out of reach at which an arm only half points at the one it holds
        const float HandDown = 1f;    // m/s at which a hand that had the head goes down the body

        int chestEntry = -1;
        const float OwnShows = 0.6f;    // of a mitten's radius that its middle is out of its owner's body at the least
        const float OwnHides = 0.02f;   // m that the middle of an arm may be in it

        /// <summary>
        /// The other arm hangs at the side that is turned away, and a wide body (a rook's) is between it and the one held: reaching for that one it
        /// went right through its own. It turns ahead only so far that it stays out of it.
        /// </summary>
        Vector3 PastOwn(Grip g, Vector3 shoulder, Vector3 goal, float shows)
        {
            if (!HasSpots()) return goal;
            for (int i = 0; i < entries.Length && chestEntry < 0; i++)
                if (entries[i].driverA == (int)BodyId.Chest && entries[i].setPosition) chestEntry = i;
            if (chestEntry < 0) return goal;
            Quaternion own = entries[chestEntry].bone.rotation * Quaternion.Inverse(entries[chestEntry].rotationOffset);
            Vector3 joint = restAt[g.arm] + pieceShift[g.arm], way = Quaternion.Inverse(own) * (goal - shoulder);
            Vector2 from = new Vector2(joint.x, joint.z), arm = new Vector2(way.x, way.z);
            float off = from.magnitude, along = arm.magnitude;
            if (off < 0.01f || along < 0.01f) return goal;
            // Seen from above the arm goes round the shoulder, and the body's wall round its middle: how far from straight inward the arm has to be.
            float most = Inward(spots.WideAt(joint.y + 0.5f * way.y) - OwnHides, off, 0.5f * along);
            // One that does not lie on the other keeps its mitten out of it too, the more the farther off that is: from one to the other it slides.
            if (shows > 0f) most = Mathf.Lerp(most, Mathf.Min(most, Inward(spots.WideAt(joint.y + way.y) + OwnShows * g.mitten.radius, off, along)), shows);
            Vector2 inward = -from / off, ahead = from.x < 0f ? new Vector2(-inward.y, inward.x) : new Vector2(inward.y, -inward.x);
            if (Vector2.Dot(arm, inward) <= most * along) return goal;
            arm = (inward * most + ahead * Mathf.Sqrt(1f - most * most)) * along;
            return shoulder + own * new Vector3(arm.x, way.y, arm.y);
        }

        /// <summary>The cosine of the angle from straight inward at which a point so far along an arm is just out of a round body.</summary>
        static float Inward(float wide, float shoulder, float along) =>
            Mathf.Clamp((along * along + shoulder * shoulder - wide * Mathf.Max(0f, wide)) / (2f * along * shoulder), -1f, 1f);

        const float CalmPace = 2.5f, CalmLeast = 2.5f, CalmMore = 18f;   // Hz, and Hz more for every m/s

        /// <summary>
        /// The other arm holds nobody: half pointing at the one held it shook with every step of the two. What goes to and fro is smoothed away, and
        /// what goes one way is followed the closer the faster it goes.
        /// </summary>
        static Vector3 Calm(Grip g, Vector3 to)
        {
            float dt = Mathf.Max(1e-4f, Time.deltaTime);
            if (g.eased <= 0f) { g.went = g.calm = to; g.pace = Vector3.zero; }
            g.pace = Vector3.Lerp(g.pace, (to - g.went) / dt, Within(CalmPace, dt));
            g.went = to;
            return g.calm = Vector3.Lerp(g.calm, to, Within(CalmLeast + CalmMore * g.pace.magnitude, dt));
        }

        static float Within(float hertz, float dt) => 1f - Mathf.Exp(-2f * Mathf.PI * hertz * dt);

        static void Turn(Grip g, bool rests, Vector3 from)
        {
            g.rests = rests;
            if (rests) g.spot = -1;
            g.from = from;
            g.eased = 0f;
        }

        /// <summary>The drawn arm turned about its shoulder so that its mitten's middle is at a place, at its own length (ArmLeast to ArmMost of it).</summary>
        void DrawArmTo(Grip g, Transform arm, Transform hand, Vector3 now, ref Vector3 to, float outward)
        {
            Vector3 shoulder = arm.position, way = to - shoulder;
            float reach = Mathf.Clamp(way.magnitude, g.mitten.reach * ArmLeast, g.mitten.reach * ArmMost);
            if (way.sqrMagnitude < 1e-6f) return;
            to = shoulder + way.normalized * reach;
            // The stub is stretched along the arm body's own X: how much longer, so that the mitten is that far from the shoulder?
            Vector3 along = arm.rotation * new Vector3(outward, 0f, 0f), rest = now - shoulder;
            float ahead = Vector3.Dot(rest, along);
            float longer = -ahead + Mathf.Sqrt(Mathf.Max(0f, reach * reach - rest.sqrMagnitude + ahead * ahead));
            Quaternion turn = Quaternion.FromToRotation(rest + along * longer, way);
            Vector3 handAt = shoulder + turn * (hand.position - shoulder + along * longer);
            hand.SetPositionAndRotation(handAt, turn * hand.rotation);
            arm.rotation = turn * arm.rotation;
            Vector3 scale = arm.localScale;
            arm.localScale = new Vector3(Mathf.Max(0.1f, scale.x + longer / Mathf.Max(0.02f, g.mitten.stub)), scale.y, scale.z);
        }

        // ------------------------------------------------------------------ the stance

        const float HeadUp = 0.6f, RookHeadUp = 0.25f;   // share of what the body leans that the head is held up again (a rook is a tower: it hardly bends)
        const float RestHips = 0.25f;      // m from the floor to the hips of one that stands

        /// <summary>The way that a stance moves the drawn body: turned about its up, leaned over the floor under it, a step on.</summary>
        void StanceMove(Stance s, Vector3 floor, out Quaternion turn, out Vector3 to)
        {
            turn = Quaternion.AngleAxis(s.lean, Vector3.Cross(raised, toward)) * Quaternion.AngleAxis(lead == 0 ? s.turn : -s.turn, raised);
            to = floor + toward * s.step;
        }

        /// <summary>What the head does after that, about its neck: it turns back to the one held, and up again from the body's lean.</summary>
        Quaternion HeadMove(Stance s, Quaternion turn, Vector3 up, float share)
        {
            Quaternion back = Quaternion.AngleAxis((lead == 0 ? -s.turn : s.turn) * s.look, turn * raised);
            return Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(back * (turn * up), Vector3.up), (pawn.Piece == PieceKind.Rook ? RookHeadUp : HeadUp) * share) * back;
        }

        Vector3 Floor() => pawn.Hips.transform.position - raised * RestHips;

        Vector3[] wasAt;
        Quaternion[] wasTurned;
        int headEntry = -1;

        /// <summary>The drawn head's bone: where its neck is, and which way is up for it.</summary>
        void Neck(out Vector3 at, out Vector3 up)
        {
            if (headEntry < 0)
                for (int i = 0; i < entries.Length && headEntry < 0; i++)
                    if (entries[i].driverA == (int)BodyId.Head && entries[i].setPosition) headEntry = i;
            Entry e = entries[Mathf.Max(0, headEntry)];
            at = e.bone.position;
            up = e.bone.rotation * Quaternion.Inverse(e.rotationOffset) * Vector3.up;
        }

        /// <summary>The whole drawn body but the legs, moved into the stance (the feet take the step only); then the head.</summary>
        void TakeStance(float share)
        {
            if (wasAt == null) { wasAt = new Vector3[entries.Length]; wasTurned = new Quaternion[entries.Length]; }
            Vector3 floor = Floor();
            var now = new Stance(stanceNow.turn * share, stanceNow.lean * share, stanceNow.step * share, stanceNow.look);
            StanceMove(now, floor, out Quaternion turn, out Vector3 to);
            Vector3 aside = nudge * share;
            to += aside;
            Neck(out Vector3 neck, out Vector3 up);
            Quaternion nod = Away(awayNow * share, toward) * HeadMove(now, turn, up, share);
            for (int i = 0; i < entries.Length; i++)
            {
                Transform bone = stretch[i] != null ? stretch[i] : entries[i].bone;
                if (bone != null) bone.GetPositionAndRotation(out wasAt[i], out wasTurned[i]);
            }
            for (int i = 0; i < entries.Length; i++)
            {
                Entry e = entries[i];
                Transform bone = stretch[i] != null ? stretch[i] : e.bone;
                if (bone == null) continue;
                if (e.driverA >= (int)BodyId.ThighL)
                {
                    if (e.setPosition) bone.SetPositionAndRotation(wasAt[i] + toward * now.step + aside, wasTurned[i]);
                    else bone.rotation = wasTurned[i];
                    continue;
                }
                Quaternion turned = turn * wasTurned[i];
                if (e.driverA == (int)BodyId.Head) turned = nod * turned;
                if (e.setPosition || stretch[i] != null) bone.SetPositionAndRotation(turn * (wasAt[i] - floor) + to, turned);
                else bone.rotation = turned;
            }
        }

        // The stances that are tried: every one of the coarse ones when a hand takes hold, then the ones next to the present one.
        static readonly float[] Turns = { 15f, 25f, 35f, 45f, 55f }, Leans = { -20f, -16f, -12f, -8f, -4f, 0f, 4f, 8f, 12f, 18f, 24f }, Steps = { -0.12f, -0.09f, -0.06f, -0.03f, 0f, 0.03f, 0.06f, 0.09f, 0.12f }, Looks = { 0.7f, 0.35f, 0f, -0.5f, -1f };
        int turnAt, leanAt, stepAt, lookAt;
        const int LooksAt = 3;                               // so many of them look at the one held: over the other two it looks away from a head in its hand
        const int StepHere = 4;                              // the ones before it step back: only from one that gets up
        const int LeansUp = 9;                               // so many of them for one that stands: over the other two it bends down to one that lies
        int leans = LeansUp;
        float tilt;                                // degrees that the body leans toward the one it holds, before the stance

        // What a stance costs: what is done to the pose, what the mitten stops short, and how deep the two drawn bodies meet.
        const float StanceTilt = 0.05f, TiltBest = 6f;       // a degree that the body, the pose's own lean counted in, leans more or less than that
        const float StanceShort = 40f;                       // a m that the mitten stops short
        const float SunkHead = 30f, SunkBody = 15f;          // a m that the head, the body is in the held one's
        const float SunkHeadFree = 0.015f, SunkBodyFree = 0.03f;   // m that nobody sees
        const float StanceKeep = 0.12f;                      // it changes only for one that is better by this

        static Stance StanceOf(int turn, int lean, int step, int look) => new Stance(Turns[turn], Leans[lean], Steps[step], Looks[look]);

        /// <summary>
        /// The stance in which the holding mitten, on an arm of its own length, is on the body of the one held, with the least done to the pose and
        /// the two drawn bodies no deeper in one another than need be.
        /// </summary>
        void FindStance(RagdollVisualSync body, bool anew)
        {
            bool stands = body != null && body.HasBones() && body.Upright();
            if (body == null || !HasBones() || !body.HasBones() || !Upright() || !stands && settled && !byHead)
            {
                if (settled) return;   // over: as it stood
                stance = new Stance(0f, 0f, 0f, 0f);
                turnAt = 0; leanAt = 5; stepAt = StepHere; lookAt = 0;
                away = askFor = Vector2.zero;
                return;
            }
            leans = stands || byHead ? LeansUp : Leans.Length;
            PlaceAll();
            body.PlaceAll();
            body.Slice();
            Vector3 shoulder = stretch[grips[lead].arm].position, floor = Floor();
            Neck(out Vector3 neck, out Vector3 up);
            Vector3 spine = neck - pawn.Hips.transform.position;
            tilt = Mathf.Atan2(Vector3.Dot(spine, toward), spine.y) * Mathf.Rad2Deg;
            float best;
            if (anew)
            {
                best = float.MaxValue;
                for (int a = 0; a < Turns.Length; a += 2)
                    for (int b = 1; b < leans; b += 2)   // -16, -8, 0, 8 (18)
                        for (int c = StepHere; c < Steps.Length; c += 2)
                            Try(a, b, c, 0, body, shoulder, floor, neck, up, ref best);
            }
            else best = Weigh(StanceOf(turnAt, leanAt, stepAt, lookAt), body, shoulder, floor, neck, up, float.MaxValue) - StanceKeep;
            int turn = turnAt, lean = leanAt, step = stepAt, look = lookAt;
            for (int side = -1; side <= 1; side += 2)
            {
                Try(turn + side, lean, step, look, body, shoulder, floor, neck, up, ref best);
                Try(turn, lean + side, step, look, body, shoulder, floor, neck, up, ref best);
                Try(turn, lean, step + side, look, body, shoulder, floor, neck, up, ref best);
                Try(turn, lean, step, look + side, body, shoulder, floor, neck, up, ref best);
                Try(turn, lean + side, step + side, look, body, shoulder, floor, neck, up, ref best);
                Try(turn, lean + side, step - side, look, body, shoulder, floor, neck, up, ref best);
                Try(turn + side, lean, step - side, look, body, shoulder, floor, neck, up, ref best);
            }
            stance = StanceOf(turnAt, leanAt, stepAt, lookAt);
            FindAway(body, floor, neck, up);
        }

        void Try(int turn, int lean, int step, int look, RagdollVisualSync body, Vector3 shoulder, Vector3 floor, Vector3 neck, Vector3 up, ref float best)
        {
            if (turn < 0 || turn >= Turns.Length || lean < 0 || lean >= leans && lean > leanAt || lean >= Leans.Length || step < 0 || step < StepHere && step < stepAt && !rises || step >= Steps.Length || look < 0 || look >= (byHead ? Looks.Length : LooksAt)) return;
            float cost = Weigh(StanceOf(turn, lean, step, look), body, shoulder, floor, neck, up, best);
            if (cost >= best) return;
            best = cost;
            turnAt = turn; leanAt = lean; stepAt = step; lookAt = look;
        }

        /// <summary>What a stance costs (at least <paramref name="most"/>: as soon as it is known to be that much).</summary>
        float Weigh(Stance s, RagdollVisualSync body, Vector3 shoulder, Vector3 floor, Vector3 neck, Vector3 up, float most)
        {
            float cost = s.turn / 45f + StanceTilt * Mathf.Abs(tilt + s.lean - TiltBest) + 0.5f * Mathf.Abs(s.step) / 0.1f + 0.4f * (Looks[0] - s.look);
            if (cost >= most) return cost;
            Mitten mitten = grips[lead].mitten;
            StanceMove(s, floor, out Quaternion turn, out Vector3 to);
            Vector3 from = turn * (shoulder - floor) + to;
            bool lays = settled && !rises;
            float far = lays ? Vector3.Distance(from, pawn.bodies[(int)BodyId.Chest].transform.TransformPoint(layAt)) : body.NearestTo(from, mitten.radius, offHead && !rises, byHead && !offHead);
            cost += StanceShort * Mathf.Max(0f, Mathf.Max(far - mitten.reach * ArmMost, lays ? mitten.reach * ArmLeast - far : 0f));
            if (cost >= most) return cost;
            Quaternion nod = Away(away, toward) * HeadMove(s, turn, up, 1f);
            Vector3 joint = turn * (neck - floor) + to;
            int skip = Mathf.Max(1, spots.count / 240);
            float head = SunkHeadFree, rest = SunkBodyFree;
            for (int i = 0; i < spots.count; i += skip)
            {
                Vector3 at = turn * (placeAt[i] - floor) + to;
                if (spots.head[i]) head = Mathf.Max(head, body.DepthAt(joint + nod * (at - joint)));
                else rest = Mathf.Max(rest, body.DepthAt(at));
            }
            return cost + SunkHead * (head - SunkHeadFree) + SunkBody * (rest - SunkBodyFree);
        }

        bool Upright() => pawn.bodies[(int)BodyId.Chest].transform.up.y > 0.6f;
        float Bent() => Vector3.Angle(pawn.bodies[(int)BodyId.Chest].transform.up, Vector3.up);

        // This frame's body, cut level every SliceHigh: its middle there, and how far it goes out from it on each side.
        const float SliceHigh = 0.03f;
        const int SliceSides = 24, SliceMost = 64;
        float sliceFrom;
        int slices;
        Vector2[] sliceMiddle, sliceLeast, sliceFar;
        float[] sliceOut;

        void Slice()
        {
            float low = float.MaxValue, high = float.MinValue;
            for (int i = 0; i < spots.count; i++) { low = Mathf.Min(low, placeAt[i].y); high = Mathf.Max(high, placeAt[i].y); }
            sliceFrom = low;
            slices = Mathf.Min(SliceMost, Mathf.FloorToInt((high - low) / SliceHigh) + 1);
            if (sliceMiddle == null)
            {
                sliceMiddle = new Vector2[SliceMost];
                sliceLeast = new Vector2[SliceMost];
                sliceFar = new Vector2[SliceMost];
                sliceOut = new float[SliceMost * SliceSides];
            }
            for (int k = 0; k < slices; k++)
            {
                sliceLeast[k] = new Vector2(float.MaxValue, float.MaxValue);
                sliceFar[k] = -sliceLeast[k];
            }
            for (int i = 0; i < spots.count; i++)
            {
                var at = new Vector2(placeAt[i].x, placeAt[i].z);
                Cuts(placeAt[i].y, out int from, out int to);
                for (int k = from; k <= to; k++)
                {
                    sliceLeast[k] = Vector2.Min(sliceLeast[k], at);
                    sliceFar[k] = Vector2.Max(sliceFar[k], at);
                }
            }
            for (int k = 0; k < slices; k++) sliceMiddle[k] = sliceLeast[k].x <= sliceFar[k].x ? 0.5f * (sliceLeast[k] + sliceFar[k]) : k > 0 ? sliceMiddle[k - 1] : Vector2.zero;
            System.Array.Clear(sliceOut, 0, slices * SliceSides);
            for (int i = 0; i < spots.count; i++)
            {
                var at = new Vector2(placeAt[i].x, placeAt[i].z);
                Cuts(placeAt[i].y, out int from, out int to);
                for (int k = from; k <= to; k++)
                {
                    Vector2 way = at - sliceMiddle[k];
                    int side = k * SliceSides + Side(way);
                    sliceOut[side] = Mathf.Max(sliceOut[side], way.magnitude);
                }
            }
            // A side without a spot of its own: as far as the sides next to it.
            for (int k = 0; k < slices; k++)
                for (int pass = 0; pass < 2; pass++)
                    for (int a = 0; a < SliceSides; a++)
                        if (sliceOut[k * SliceSides + a] <= 0f)
                            sliceOut[k * SliceSides + a] = Mathf.Max(sliceOut[k * SliceSides + (a + 1) % SliceSides], sliceOut[k * SliceSides + (a + SliceSides - 1) % SliceSides]);
        }

        /// <summary>The cuts that a spot at this height counts for: spots are SpotApart from one another, so a cut takes the ones from a little under and over it.</summary>
        void Cuts(float y, out int from, out int to)
        {
            float at = (y - sliceFrom) / SliceHigh - 0.5f, wide = SpotApart * 0.75f / SliceHigh;
            from = Mathf.Max(0, Mathf.CeilToInt(at - wide));
            to = Mathf.Min(slices - 1, Mathf.FloorToInt(at + wide));
        }

        static int Side(Vector2 way) => Mathf.FloorToInt((Mathf.Atan2(way.y, way.x) / (2f * Mathf.PI) + 1f) * SliceSides) % SliceSides;

        /// <summary>How deep a place is in this body, level (below 0: off it).</summary>
        float DepthAt(Vector3 at)
        {
            int k = Mathf.FloorToInt((at.y - sliceFrom) / SliceHigh);
            if (k < 0 || k >= slices) return -1f;
            Vector2 way = new Vector2(at.x, at.z) - sliceMiddle[k];
            return sliceOut[k * SliceSides + Side(way)] - way.magnitude;
        }

        /// <summary>
        /// From a shoulder to the nearest middle of a mitten that lies on this body. A place over the shoulder counts as farther than it is:
        /// the muzzle of a knight is near, but a hand up there is in front of the holder's own face.
        /// </summary>
        float NearestTo(Vector3 shoulder, float radius, bool noHead, bool headOnly)
        {
            float near = float.MaxValue;
            for (int i = 0; i < spots.count; i++)
            {
                Vector3 way = placeAt[i] + placeNormal[i] * (radius - GripPress) - shoulder;
                if (Vector3.Dot(placeNormal[i], way) < 0f && !(spots.head[i] ? noHead : headOnly))
                    near = Mathf.Min(near, way.magnitude + (headOnly ? 0f : GripOverhead * Mathf.Max(0f, way.y - GripTop) + (spots.head[i] ? GripByHead : 0f)));
            }
            return near;
        }

        static readonly Dictionary<Mesh, Mitten>[] mittensOf = { new Dictionary<Mesh, Mitten>(), new Dictionary<Mesh, Mitten>() };

        /// <summary>This side's mitten on the mesh that is worn now (false: it has none that can be measured).</summary>
        bool Measure(Grip g, int side)
        {
            SkinnedMeshRenderer skin = pawn.skin;
            Mesh mesh = skin != null && skin.enabled ? skin.sharedMesh : null;
            if (mesh == null || !mesh.isReadable) return false;
            if (g.worn == mesh) return g.mitten != null;
            g.worn = mesh;
            BodyId body = side == 0 ? BodyId.ArmL : BodyId.ArmR;
            for (int i = 0; i < entries.Length; i++)
            {
                if (entries[i].driverA == (int)body && stretch[i] != null) g.arm = i;
                if (entries[i].driverA == (int)body + 1 && IsHand(entries[i])) g.hand = i;
            }
            if (!mittensOf[side].TryGetValue(mesh, out g.mitten)) mittensOf[side][mesh] = g.mitten = MakeMitten(g, side, skin, mesh);
            return g.mitten != null;
        }

        /// <summary>Measured at rest, in the pawn's own space: a ball with a cuff, as thick as it is across the arm, at the arm's end.</summary>
        Mitten MakeMitten(Grip g, int side, SkinnedMeshRenderer skin, Mesh mesh)
        {
            if (g.arm < 0 || g.hand < 0) return null;
            Transform[] bones = skin.bones;
            int hand = System.Array.IndexOf(bones, entries[g.hand].bone), arm = System.Array.IndexOf(bones, entries[g.arm].bone);
            if (hand < 0 || arm < 0) return null;
            Matrix4x4 toPawn = transform.worldToLocalMatrix * skin.transform.localToWorldMatrix;
            Vector3[] vertices = mesh.vertices;
            BoneWeight[] weights = mesh.boneWeights;
            float outward = side == 0 ? -1f : 1f, shoulder = restAt[g.arm].x + pieceShift[g.arm].x, end = float.MinValue;
            Bounds mitten = default;
            bool any = false;
            for (int i = 0; i < weights.Length; i++)
            {
                if (weights[i].weight0 < 0.5f || weights[i].boneIndex0 != hand && weights[i].boneIndex0 != arm) continue;
                Vector3 at = toPawn.MultiplyPoint3x4(vertices[i]);
                if (weights[i].boneIndex0 == arm) end = Mathf.Max(end, (at.x - shoulder) * outward);
                else if (any) mitten.Encapsulate(at);
                else { mitten = new Bounds(at, Vector3.zero); any = true; }
            }
            if (!any || end <= 0f) return null;
            float radius = 0.25f * (mitten.size.y + mitten.size.z);
            Vector3 middle = mitten.center + new Vector3(outward * (mitten.extents.x - radius), 0f, 0f);
            Vector3 joint = restAt[g.arm] + pieceShift[g.arm];
            return new Mitten { ball = mesh.bindposes[hand].MultiplyPoint3x4(toPawn.inverse.MultiplyPoint3x4(middle)), radius = radius, stub = end, reach = (middle - joint).magnitude };
        }

        // ------------------------------------------------------------------ the body that is held

        /// <summary>Where a mitten may lie on a mesh: places on its faces about SpotApart from one another, on the body alone (hips
        /// to head; no arm, hand, foot or tuft of a mane). A place is what its face's three corners are, by these shares.</summary>
        sealed class Spots
        {
            public int count;
            public Vector3[] share;          // one a spot
            public Vector3[] at, normal;     // three a spot, in the mesh's space
            public BoneWeight[] weights;
            public Matrix4x4[] bind;
            public int[] bones;              // the ones that these weights name
            public bool[] head;              // one a spot: it is on the head
            public float[] high;             // one a spot: how high up it is on a body at rest (m)
            public Vector3[] middle;         // one a spot: the body's middle at that height, in the mesh's space
            public float top;                // where a hand has a head by its top (HeadTop)
            public float[] wide;             // how far out the body (not the head) goes at rest, one every SliceHigh from the floor up (m)

            public float WideAt(float high)
            {
                float at = high / SliceHigh - 0.5f;
                int k = Mathf.FloorToInt(at);
                return wide.Length == 0 ? 0f : Mathf.Lerp(wide[Mathf.Clamp(k, 0, wide.Length - 1)], wide[Mathf.Clamp(k + 1, 0, wide.Length - 1)], at - k);
            }
        }

        static readonly Dictionary<Mesh, Spots> spotsOf = new Dictionary<Mesh, Spots>();
        Mesh spotMesh;
        Spots spots;
        Transform[] spotBones;

        /// <summary>What a mesh needs measured for its grips is measured once, when a pawn first wears it, not in the middle of a grab.
        /// Every frame looks, as others change what is worn: a piece put on, its smooth copy a moment later (GameCharacters).</summary>
        void ReadyGrips()
        {
            if (pawn.skin == null || pawn.skin.sharedMesh == spotMesh) return;
            HasSpots();
            for (int side = 0; side < 2; side++) Measure(grips[side], side);
        }

        bool HasSpots()
        {
            SkinnedMeshRenderer skin = pawn.skin;
            Mesh mesh = skin != null && skin.enabled ? skin.sharedMesh : null;
            if (mesh == null || !mesh.isReadable) return false;
            if (spotMesh == mesh) return spots != null;
            spotMesh = mesh;
            spotBones = skin.bones;
            if (!spotsOf.TryGetValue(mesh, out spots)) spotsOf[mesh] = spots = MakeSpots(mesh, spotBones, transform.worldToLocalMatrix * skin.transform.localToWorldMatrix);
            return spots != null;
        }

        static bool IsBody(Transform bone)
        {
            if (bone == null) return false;
            string name = bone.name;
            foreach (string part in BodyBones) if (name.EndsWith(part, System.StringComparison.Ordinal)) return true;
            return false;
        }

        static readonly string[] BodyBones = { "Hips", "Spine", "Spine1", "Spine2", "Neck", "Head" };

        static Spots MakeSpots(Mesh mesh, Transform[] bones, Matrix4x4 toPawn)
        {
            Vector3[] vertices = mesh.vertices, normals = mesh.normals;
            BoneWeight[] weights = mesh.boneWeights;
            Matrix4x4[] bind = mesh.bindposes;
            int[] faces = mesh.triangles;
            if (normals.Length != vertices.Length || weights.Length != vertices.Length || bones.Length < bind.Length) return null;
            var body = new bool[bones.Length];
            for (int i = 0; i < bones.Length; i++) body[i] = IsBody(bones[i]);
            var taken = new HashSet<Vector3Int>();
            var shares = new List<Vector3>();
            var high = new List<float>();
            var outs = new List<float>();
            var corners = new List<int>();
            void Take(Vector3 at, Vector3 share, int i, int j, int k)
            {
                Vector3 cell = at / SpotApart;
                if (!taken.Add(new Vector3Int(Mathf.FloorToInt(cell.x), Mathf.FloorToInt(cell.y), Mathf.FloorToInt(cell.z)))) return;
                shares.Add(share);
                high.Add(at.y);
                outs.Add(new Vector2(at.x, at.z).magnitude);
                corners.Add(i);
                corners.Add(j);
                corners.Add(k);
            }
            // Its corners first; then the inside of the faces that are larger than two spots are apart (a low-poly body's are).
            var place = new Vector3[vertices.Length];
            for (int i = 0; i < vertices.Length; i++)
            {
                if (!body[weights[i].boneIndex0]) continue;
                place[i] = toPawn.MultiplyPoint3x4(vertices[i]);
                Take(place[i], new Vector3(1f, 0f, 0f), i, i, i);
            }
            for (int f = 0; f + 2 < faces.Length; f += 3)
            {
                int i = faces[f], j = faces[f + 1], k = faces[f + 2];
                if (!body[weights[i].boneIndex0] || !body[weights[j].boneIndex0] || !body[weights[k].boneIndex0]) continue;
                Vector3 a = place[i], b = place[j], c = place[k];
                float longest = Mathf.Max((a - b).sqrMagnitude, Mathf.Max((b - c).sqrMagnitude, (c - a).sqrMagnitude));
                if (longest <= SpotApart * SpotApart) continue;
                int parts = Mathf.Min(32, Mathf.CeilToInt(Mathf.Sqrt(longest) / SpotApart));
                for (int u = 0; u <= parts; u++)
                    for (int v = 0; u + v <= parts; v++)
                    {
                        Vector3 share = new Vector3(u, v, parts - u - v) / parts;
                        Take(a * share.x + b * share.y + c * share.z, share, i, j, k);
                    }
            }
            if (shares.Count == 0) return null;
            var made = new Spots
            {
                count = shares.Count, share = shares.ToArray(), high = high.ToArray(), bind = bind,
                at = new Vector3[corners.Count], normal = new Vector3[corners.Count], weights = new BoneWeight[corners.Count],
            };
            var moved = new SortedSet<int>();
            for (int c = 0; c < corners.Count; c++)
            {
                made.at[c] = vertices[corners[c]];
                made.normal[c] = normals[corners[c]];
                BoneWeight w = made.weights[c] = weights[corners[c]];
                if (w.weight0 > 0f) moved.Add(w.boneIndex0);
                if (w.weight1 > 0f) moved.Add(w.boneIndex1);
                if (w.weight2 > 0f) moved.Add(w.boneIndex2);
                if (w.weight3 > 0f) moved.Add(w.boneIndex3);
            }
            Matrix4x4 toMesh = toPawn.inverse;
            made.middle = new Vector3[made.count];
            for (int i = 0; i < made.count; i++) made.middle[i] = toMesh.MultiplyPoint3x4(new Vector3(0f, made.high[i], 0f));
            made.head = new bool[made.count];
            for (int i = 0; i < made.count; i++) made.head[i] = bones[made.weights[i * 3 + (made.share[i].x > 0f ? 0 : made.share[i].y > 0f ? 1 : 2)].boneIndex0].name.EndsWith("Head", System.StringComparison.Ordinal);
            var heads = new List<float>();
            for (int i = 0; i < made.count; i++) if (made.head[i]) heads.Add(made.high[i]);
            heads.Sort();
            made.top = heads.Count > 0 ? heads[Mathf.FloorToInt(HeadTop * (heads.Count - 1))] : 0f;
            var wide = new List<float>();
            for (int i = 0; i < made.count; i++)
            {
                if (made.head[i]) continue;
                int k = Mathf.Max(0, Mathf.FloorToInt(made.high[i] / SliceHigh));
                while (wide.Count <= k) wide.Add(0f);
                wide[k] = Mathf.Max(wide[k], outs[i]);
            }
            for (int k = 1; k < wide.Count; k++) if (wide[k] <= 0f) wide[k] = wide[k - 1];
            made.wide = wide.ToArray();
            made.bones = new List<int>(moved).ToArray();
            foreach (int bone in made.bones) if (bone >= bind.Length || bones[bone] == null) return null;
            return made;
        }

        // This frame's bones as the mesh moves by them; filled by HasBones, before one or all of the spots are looked at.
        Matrix4x4[] spotSkin;

        bool HasBones()
        {
            if (!HasSpots()) return false;
            if (spotSkin == null || spotSkin.Length != spots.bind.Length) spotSkin = new Matrix4x4[spots.bind.Length];
            foreach (int bone in spots.bones)
            {
                if (spotBones[bone] == null) return false;
                spotSkin[bone] = spotBones[bone].localToWorldMatrix * spots.bind[bone];
            }
            return true;
        }

        /// <summary>A spot of this one as it is drawn now, and the way out from the body there.</summary>
        bool SpotAt(int spot, out Vector3 at, out Vector3 normal)
        {
            at = normal = default;
            if (spot < 0 || !HasBones() || spot >= spots.count) return false;
            Place(spot, out at, out normal);
            return true;
        }

        /// <summary>The body's middle at that spot's height as it is drawn now: moved as the spot's largest corner is.</summary>
        Vector3 Middle(int spot)
        {
            Vector3 share = spots.share[spot], at = Vector3.zero;
            BoneWeight w = spots.weights[spot * 3 + (share.x >= share.y && share.x >= share.z ? 0 : share.y >= share.z ? 1 : 2)];
            if (w.weight0 > 0f) at += w.weight0 * spotSkin[w.boneIndex0].MultiplyPoint3x4(spots.middle[spot]);
            if (w.weight1 > 0f) at += w.weight1 * spotSkin[w.boneIndex1].MultiplyPoint3x4(spots.middle[spot]);
            if (w.weight2 > 0f) at += w.weight2 * spotSkin[w.boneIndex2].MultiplyPoint3x4(spots.middle[spot]);
            if (w.weight3 > 0f) at += w.weight3 * spotSkin[w.boneIndex3].MultiplyPoint3x4(spots.middle[spot]);
            return at;
        }

        void Place(int spot, out Vector3 at, out Vector3 normal)
        {
            at = normal = default;
            Vector3 share = spots.share[spot];
            for (int c = 0; c < 3; c++)
            {
                if (share[c] <= 0f) continue;
                int corner = spot * 3 + c;
                BoneWeight w = spots.weights[corner];
                if (w.weight0 > 0f) Skin(w.boneIndex0, w.weight0 * share[c], corner, ref at, ref normal);
                if (w.weight1 > 0f) Skin(w.boneIndex1, w.weight1 * share[c], corner, ref at, ref normal);
                if (w.weight2 > 0f) Skin(w.boneIndex2, w.weight2 * share[c], corner, ref at, ref normal);
                if (w.weight3 > 0f) Skin(w.boneIndex3, w.weight3 * share[c], corner, ref at, ref normal);
            }
            normal = normal.normalized;
        }

        void Skin(int bone, float weight, int corner, ref Vector3 at, ref Vector3 normal)
        {
            at += spotSkin[bone].MultiplyPoint3x4(spots.at[corner]) * weight;
            normal += spotSkin[bone].MultiplyVector(spots.normal[corner]).normalized * weight;
        }

        // While a spot or a stance is looked for: where all of this one's are, and what each would cost.
        Vector3[] placeAt, placeNormal;
        float[] placeCost;
        const int GripTries = 12;

        void PlaceAll()
        {
            if (placeAt == null || placeAt.Length < spots.count)
            {
                placeAt = new Vector3[spots.count];
                placeNormal = new Vector3[spots.count];
                placeCost = new float[spots.count];
            }
            for (int i = 0; i < spots.count; i++) Place(i, out placeAt[i], out placeNormal[i]);
        }

        // Which spot a hand takes: one that an arm of its own length just reaches, a little under the shoulder, off the other mitten.
        const float GripFit = 1.2f, GripOver = 5f, GripHigh = 0.35f, GripBelow = 0.08f, GripBeside = 2f;
        const float GripTop = 0.04f, GripOverhead = 0.7f;   // m over the shoulder from which a place counts as farther, and by how much
        const float GripByHead = 0.06f;    // m that a place on the head counts as farther: heads turn about, out of the hand

        /// <summary>
        /// The spot of this one that a hand takes, and how far off it a mitten must be kept so that nothing beside it - the flare of a skirt,
        /// a collar - sinks into it deeper than the spot does.
        /// </summary>
        bool BestSpot(Vector3 shoulder, Mitten mitten, Vector3 other, bool noHead, bool headOnly, out int spot, out float lift)
        {
            spot = -1;
            lift = 0f;
            if (!HasBones()) return false;
            PlaceAll();
            float radius = mitten.radius, longest = mitten.reach * ArmMost;
            bool beside = other.x < float.MaxValue;
            for (int i = 0; i < spots.count; i++)
            {
                Vector3 middle = placeAt[i] + placeNormal[i] * (radius - GripPress), way = middle - shoulder;
                float far = way.magnitude;
                if (Vector3.Dot(placeNormal[i], way) > -0.1f * far || (spots.head[i] ? noHead : headOnly))
                {
                    placeCost[i] = float.MaxValue;
                    continue;
                }
                placeCost[i] = GripFit * Mathf.Abs(far - mitten.reach) + GripOver * Mathf.Max(0f, far - longest)
                               + (headOnly ? 0f : GripHigh * Mathf.Abs(way.y + GripBelow) + GripOver * GripOverhead * Mathf.Max(0f, way.y - GripTop)
                                                  + (spots.head[i] ? GripOver * GripByHead : 0f))
                               + (beside ? GripBeside * Mathf.Max(0f, 2f * radius - Vector3.Distance(middle, other)) : 0f);
            }
            float best = float.MaxValue;
            for (int k = 0; k < GripTries; k++)
            {
                int next = -1;
                for (int i = 0; i < spots.count; i++)
                    if (placeCost[i] < float.MaxValue && (next < 0 || placeCost[i] < placeCost[next])) next = i;
                if (next < 0) break;
                float off = Lift(next, radius), cost = placeCost[next] + off;
                placeCost[next] = float.MaxValue;
                if (cost >= best) continue;
                best = cost;
                spot = next;
                lift = off;
            }
            return spot >= 0;
        }

        /// <summary>
        /// This one gets up out of the hand that had its head, and the one that holds it stands back: where that hand is drawn meanwhile (the middle of
        /// the mitten). On what comes up under it at its arm's length, the head itself first; a place is not left for one that is hardly better.
        /// </summary>
        bool RisesUnder(RagdollVisualSync holder, Vector3 shoulder, Grip g, Vector3 now, out Vector3 middle)
        {
            middle = default;
            float radius = g.mitten.radius, reach = g.mitten.reach;
            if (Time.time >= holder.riseNext || holder.riseSpot < 0)
            {
                if (!HasBones()) return false;
                holder.riseNext = Time.time + StanceSoon;
                PlaceAll();
                int best = -1;
                float least = float.MaxValue;
                for (int i = 0; i < spots.count; i++)
                {
                    Vector3 at = placeAt[i] + placeNormal[i] * (radius - GripPress), way = at - shoulder;
                    float far = way.magnitude;
                    if (Vector3.Dot(placeNormal[i], way) > -0.1f * far) continue;
                    float cost = GripFit * Mathf.Abs(far - reach) + GripOver * Mathf.Max(0f, far - reach * ArmMost) + GripOver * Mathf.Max(0f, reach * ArmLeast - far) + RiseStay * (at - now).magnitude;
                    if (cost < least) { least = cost; best = i; }
                }
                if (best < 0) return false;
                if (best != holder.riseSpot)
                {
                    if (holder.riseSpot >= 0) Turn(g, false, g.drawn);
                    holder.riseSpot = best;
                    holder.riseLift = Lift(best, radius);
                }
            }
            if (!SpotAt(holder.riseSpot, out Vector3 place, out Vector3 normal)) return false;
            middle = place + normal * (radius - GripPress + holder.riseLift);
            return true;
        }

        const float RiseStay = 0.5f;       // a m that a place is from where the hand is

        const float RoundMost = 45f;       // degrees from its spot that a hand is round the body
        const float RoundKeep = 0.5f;      // it goes to another one only if that is nearer by so much (squares): half-way between two it went back and forth

        /// <summary>From a place off one of its spots round this body, a piece turned on a lathe, to the side where the hand is: m on top of that place.</summary>
        Vector3 Round(int spot, Vector3 from, Vector3 hand)
        {
            Vector3 up = pawn.bodies[(int)BodyId.Chest].transform.up, middle = Middle(spot);
            Vector3 was = Vector3.ProjectOnPlane(from - middle, up), way = Vector3.ProjectOnPlane(hand - middle, up);
            float far = was.magnitude;
            if (far < 0.01f || way.sqrMagnitude < 1e-4f) return Vector3.zero;
            float most = spots.head[spot] ? Mathf.Min(RoundMost, SpotApart / far * Mathf.Rad2Deg) : RoundMost;   // a head is not that round
            return Quaternion.AngleAxis(Mathf.Clamp(Vector3.SignedAngle(was, way, up), -most, most), up) * was - was;
        }

        /// <summary>The spot as high up on this one as the hand has it, that is nearest to where the hand is now (false: it is on it already).</summary>
        bool RoundTo(Vector3 lay, float high, bool down, Grip g, out int spot, out float lift)
        {
            spot = g.spot;
            lift = g.lift;
            float radius = g.mitten.radius;
            if (!SpotAt(spot, out Vector3 at, out Vector3 normal)) return false;
            Vector3 up = pawn.bodies[(int)BodyId.Chest].transform.up;
            if (Mathf.Abs(Vector3.Dot(lay - at, Vector3.Cross(normal, up).normalized)) < SpotApart * 0.6f && (!down || spots.high[spot] - high < SpotApart * 0.6f)) return false;
            if (!down && Time.time < g.look) return false;
            g.look = Time.time + StanceSoon;
            PlaceAll();
            float Cost(int i) => (placeAt[i] + placeNormal[i] * radius - lay).sqrMagnitude + 4f * (spots.high[i] - high) * (spots.high[i] - high);
            float best = down ? float.MaxValue : RoundKeep * Cost(spot);
            for (int i = 0; i < spots.count; i++)
            {
                if (spots.head[i] && !(down && spots.head[g.spot]) || Mathf.Abs(spots.high[i] - high) > SpotApart) continue;
                float cost = Cost(i);
                if (cost >= best) continue;
                best = cost;
                spot = i;
            }
            if (spot == g.spot) return false;
            lift = Lift(spot, radius);
            return true;
        }

        /// <summary>How far the one it has by the head is down (0..1). One that gets up is taken for up from the start: with the hand at its top it
        /// could not get its head over that, and went over again.</summary>
        float HeadDown(RagdollVisualSync body)
        {
            Vector3 up = body.pawn.bodies[(int)BodyId.Chest].transform.up;
            float down = Mathf.Atan2(-Vector3.Dot(up, toward), up.y) * Mathf.Rad2Deg;
            if (headRises ? down > headTurned + HeadTurns : down < headTurned - HeadTurns)
            {
                headRises = !headRises;
                headTurned = down;
            }
            headTurned = headRises ? Mathf.Min(headTurned, down) : Mathf.Max(headTurned, down);
            return headRises ? 0f : Mathf.InverseLerp(HeadDownFrom, HeadDownMost, down);
        }

        /// <summary>
        /// A head that is pulled down comes up through the hand that has it, from where that took it to its top. Held at the face all the time,
        /// what a tall piece has over that - a crown and its cross - went into the holder's own face.
        /// </summary>
        bool HeadThrough(Vector3 lay, float high, float share, Grip g, out int spot, out float lift)
        {
            spot = g.spot;
            lift = g.lift;
            if (!HasBones() || spot >= spots.count) return false;
            float want = Mathf.Lerp(high, Mathf.Max(high, spots.top), share);
            if (Mathf.Abs(spots.high[spot] - want) < SpotApart * 0.6f) return false;
            PlaceAll();
            float best = float.MaxValue, radius = g.mitten.radius;
            for (int i = 0; i < spots.count; i++)
            {
                if (!spots.head[i]) continue;
                float off = spots.high[i] - want;
                if (Mathf.Abs(off) > SpotApart) continue;
                float cost = (placeAt[i] + placeNormal[i] * radius - lay).sqrMagnitude + 4f * off * off - HeadFromAbove * share * placeNormal[i].y;
                if (cost >= best) continue;
                best = cost;
                spot = i;
            }
            if (spot == g.spot) return false;
            lift = Lift(spot, radius);
            return true;
        }

        const float HeadFromAbove = 0.06f;   // m2 that a place on its upper side counts as nearer: from under it the hand holds it up, into the holder's face

        float Lift(int spot, float radius)
        {
            float lift = 0f;
            for (int k = 0; k < 3; k++)
            {
                Vector3 middle = placeAt[spot] + placeNormal[spot] * (radius - GripPress + lift);
                float nearest = float.MaxValue;
                for (int i = 0; i < spots.count; i++) nearest = Mathf.Min(nearest, (placeAt[i] - middle).sqrMagnitude);
                float sunk = radius - Mathf.Sqrt(nearest) - GripPress;
                if (sunk < 0.002f) break;
                lift += sunk;
            }
            return lift;
        }
    }
}
