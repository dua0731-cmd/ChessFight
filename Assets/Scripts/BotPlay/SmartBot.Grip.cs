using ChessFight.RagdollLab;
using UnityEngine;

namespace ChessFight.BotPlay
{
    // What a bot knows of the grab as it is since R1155 (dy, 12-26 to 12-28; Docs/Player/RAGDOLL.md):
    //   - Holding somebody takes the captor's breath, faster the harder he holds out (clicks, walking, running, leaping the other way). With
    //     none left its hands open, and they take nobody until a third of the bar is back. So it goes for nobody with its hands when it has
    //     just run itself dry, and whoever is good at this throws while there still is something to throw with.
    //   - Taken by the head, out of a leap, and pulled back, he is bent down and goes over; let go of like that he falls just so. By the body he
    //     comes along on his feet at a walk, and loses them when the captor runs and leaps.
    //   - The one held gets away sooner when he runs and leaps from the hand; gone over he gets his feet under him again when he steps along with
    //     it, and never as long as he pulls against it.
    // How well one does all that is its skill.
    public sealed partial class SmartBot
    {
        bool Good => P.Skill == "good";
        bool Novice => P.Skill == "novice";

        // ------------------------------------------------------------------ has it the breath

        // Of the bar, to begin a hold with: a novice finds out when nothing happens.
        float GripNeeds => Good ? .4f : Novice ? 0f : .28f;
        bool Winded(RagdollPawn pawn) => pawn.Exhausted || pawn.Stamina < GripNeeds;

        // It goes for him with its hands, and has not got its breath back by the time that it is beside him: with its body, then.
        bool TooTired(RagdollPawn pawn, float d) => wsGrab && gripLeapt < 0 && d < 1.6f && Winded(pawn);

        // Run after him with what breath is over: up to a step from him, and to him if he walks off.
        bool HandsRun(RagdollPawn pawn, SmartBot x, Vector3 dir, float d) =>
            pawn.Stamina > GripNeeds + .1f && (d > 1.6f || d > .9f && Vector3.Dot(Flat(x.Pawn.Hips.linearVelocity), dir) > 1f);

        // ------------------------------------------------------------------ at his head

        // How often one that goes for somebody with its hands leaps at his head.
        float HeadSkill => Good ? .6f : Novice ? .08f : .35f;
        const float LeapReach = .6f;                      // m between the two when the hands close
        const float LeapTime = .42f;                      // s of the leap until then: a tenth of a second on it is down to his waist
        const float LeapKeeps = .8f;                      // of its run it keeps in the air
        const float LeapSlows = 1.6f;                     // m/s of it that it can lose there when it is too near for all of it
        const double LeapHands = .07, LeapLasts = .9;     // s after the jump that the hands go out; that it takes at the most
        bool gripHead;                                    // this chase ends in one
        double gripLeapt = -1;
        public int HeadLeaps, HeadHolds, GripFells;

        // Run at him, off the floor as far before him as the run carries it over, hands out on the way up. False: only the run, as in any chase.
        bool HeadLeap(RagdollPawn pawn, SmartBot x, ref PawnInput input)
        {
            if (!gripHead) return false;
            double since = gripLeapt >= 0 ? T - gripLeapt : 0;
            if (gripLeapt >= 0 && since >= .12 && (pawn.Grounded || since > LeapLasts))
            {
                gripLeapt = -1;                           // (down again with nothing in its hands: by the body, then)
                gripHead = false;
                return false;
            }
            var to = Flat(x.Pawn.Hips.position + Flat(x.Pawn.Hips.linearVelocity) * Mathf.Max(0f, LeapTime - (float)since) - pawn.Hips.position);
            float far = to.magnitude;
            if (far > .01f) to /= far;
            if (gripLeapt < 0)
            {
                float own = Vector3.Dot(Flat(pawn.Hips.linearVelocity), to), needs = (far - LeapReach) / LeapTime;
                if (needs < own - LeapSlows || needs < 0f) { gripHead = false; return false; }   // (it would go over him)
                if (!pawn.Grounded || !x.Pawn.Grounded || needs > own * LeapKeeps || Vector3.Angle(Flat(pawn.Facing), to) > 25f) return false;
                gripLeapt = T;
                HeadLeaps++;
                world.Line("way_headleap")?.S("bot", Name).S("on", x.Name).F("d", WsDist(x), "0.##").F("own", own, "0.#").End();
            }
            input = default;
            input.jump = since <= 0;
            input.grab = since >= LeapHands;
            input.move = to * Mathf.Clamp01((far - LeapReach * .7f) / Mathf.Max(.1f, LeapTime - (float)since) / 2.7f);
            input.aim = to;
            Intent = "머리를 노리고 뛰기";
            return true;
        }

        // ------------------------------------------------------------------ with him in its hands

        const float GripOver = 50f;                       // degrees that he leans: over (RagdollParams.heldFallTilt)
        const float GripLane = 1.5f;                      // m of floor that it wants before it on the way it hauls him
        static readonly float[] GripTurns = { 0f, 40f, -40f, 80f, -80f };
        double gripAt, gripOver, gripLook, gripHop;
        bool gripSnatch;

        static bool OnHead(PawnHand hand, SmartBot x) => hand != null && hand.IsHolding && hand.HeldBody == x.Pawn.bodies[(int)BodyId.Head];

        // It has hold of him: where to with him, how, and for how long.
        void GripBegins(RagdollPawn pawn, SmartBot x)
        {
            gripAt = T;
            gripOver = -1;
            gripLook = gripHop = 0;
            bool head = OnHead(pawn.handL, x) || OnHead(pawn.handR, x);
            if (head) HeadHolds++;
            gripHead = false;
            gripLeapt = -1;
            gripSnatch = !head && pawn.Stamina > .45f && rng.NextDouble() < (Good ? .85f : Novice ? .15f : .5f);
            wsThrow = true;
            wsHoldUntil = T + 1.1 + 1.5 * rng.NextDouble() + (Novice ? 0.0 : .4) + (wsOver ? .6 : 0.0);
            world.Line("way_grip")?.S("bot", Name).S("on", x.Name).B("head", head).B("snatch", gripSnatch).F("sta", pawn.Stamina, "0.##").End();
        }

        // Its breath is nearly gone, or he is nearly out of its hands: now, or he is thrown by nobody.
        bool GripFails(RagdollPawn pawn, SmartBot x) =>
            !Novice && (pawn.Stamina < (Good ? .12f : .06f) || T - gripAt > .3 && x.Pawn.EscapeProgress > (Good ? .8f : .9f));

        // Back with him the way it stands, on floor that goes on; else where there is some.
        Vector3 GripWay(RagdollPawn pawn, Vector3 dir)
        {
            var me = pawn.Hips.position;
            foreach (float turn in GripTurns)
            {
                var w = Quaternion.AngleAxis(turn, Vector3.up) * -dir;
                if (Roomy ? RoomLane(me, w, GripLane) : wayPilot != null && wayPilot.ShortClear(me, w, GripLane, T, .8)) return w;
            }
            return Vector3.zero;
        }

        // Hauled off till he is over, dragged on for a while, and let go of: he falls as he is. One who keeps his feet is thrown.
        bool GripHaul(RagdollPawn pawn, SmartBot x, ref PawnInput input)
        {
            if (flingAt >= 0) return WsFling(pawn, x, ref input);
            bool over = x.Pawn.HipsTilt > GripOver;
            if (!over) gripOver = -1;
            else if (gripOver < 0) gripOver = T;
            if (T >= wsHoldUntil || GripFails(pawn, x))
            {
                wsThrow = !over;
                if (over) GripFells++;
                return WsFling(pawn, x, ref input);
            }
            var dir = Flat(x.Pawn.Hips.position - pawn.Hips.position).normalized;
            if (T >= gripLook) { gripLook = T + .12; wsPull = GripWay(pawn, dir); }
            input = default;
            input.grab = true;
            input.move = wsPull;
            input.aim = dir;
            input.sprint = pawn.Stamina > .3f;
            if (gripSnatch && !over && pawn.Grounded && T >= gripHop && wsPull != Vector3.zero) { gripHop = T + .3; input.jump = true; }
            Intent = "붙잡고 끌기";
            return true;
        }

        // ------------------------------------------------------------------ in somebody's

        const float HeldUpright = 25f;                    // degrees: on its feet again
        double heldOver = -1;                             // it has been over since

        // Gone over, it goes along with the hand till it stands: once it has seen that pulling gets it nowhere. A novice never does.
        bool HeldGetsUp(RagdollPawn pawn)
        {
            float lean = pawn.HipsTilt;
            if (lean < HeldUpright) heldOver = -1;
            else if (lean > GripOver && heldOver < 0) heldOver = T;
            return !Novice && heldOver >= 0 && T - heldOver > (Good ? 1.5 : 3.0) * P.Reaction;
        }
    }
}
