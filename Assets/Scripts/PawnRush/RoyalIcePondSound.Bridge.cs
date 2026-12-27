using ChessFight.Gameplay;
using UnityEngine;
using T = ChessFight.PawnRush.RoyalIcePondTimes;

namespace ChessFight.PawnRush
{
    // R1120 12-27, sign 5: the glazed bridge (the list's A8, A9, B5, B6, C36 - C50), all but C40 read off the clock (T.Glaze*):
    //   the right cart: B5 its ice water stirs before it sets off - C36 the flap knocked open, C37 the slush pouring as it runs
    //   down, C38 the wave of ice coming down the deck, C39 the glaze setting behind it, C41 the flap shut, C49 what ran over
    //   the edge dripping into the water;
    //   the left cart: B6 its sand stirs - C46 the sand pouring, C47 the ice heaved up along the sand's front, C48 the plates
    //   knocking down, C50 the disc running down;
    //   both: C42 the wheels, C43 the stop at the foot, C44 the winch, C45 home at the top.
    //   C40  the wave takes a pawn's legs: judged where the pawns are simulated (GlazeBridge), heard on every PC.
    //   A8, A9  underfoot: ice while that spot is glazed, sand once the sand has been over it (CourseSurfaceSound.now).
    public sealed partial class RoyalIcePondSound
    {
        public const int HitWave = 132;            // CourseHitSound's kinds (GlazeBridge gives it)
        const float BridgeRun = (T.GlazeR1 - T.GlazeR0) / T.SheetV;      // s down the glaze: both carts, the wave, the sand
        const string SandStep = "PawnRushStepSfx/SandWalk", SandDown = "PawnRushStepSfx/SandLand";   // the shared sand's own, at its own levels
        const float SandStepGain = .35f, SandDownGain = .5f;

        GlazeBridge glaze;
        AudioSource cartRoll, cartWinch;
        CourseSurfaceSound glazed, sanded;
        float rollGain, winchGain;

        // For the check.
        public float CartRollLoud => rollGain;
        public float WinchLoud => winchGain;

        void FindBridge()
        {
            glaze = GetComponentInChildren<GlazeBridge>(true);
            if (glaze == null) return;
            cartRoll = Loop("IpGlazeRoll", OnGlaze(0f, 0f, .4f), 4f, 20f);
            cartWinch = Loop("IpGlazeWinch", OnGlaze(0f, 0f, .4f), 4f, 18f);
        }

        // A8, A9: two marks of its own (no colliders), and the deck asks which is under a spot now.
        void MarkBridge(Collider deck)
        {
            if (glazed == null)
            {
                glazed = Underfoot("Ice pond bridge: glazed", Folder + "IpIceStep", FloorSteps, FloorStepGain, Folder + "IpIceLand", FloorLands, LandGain);
                sanded = Underfoot("Ice pond bridge: sanded", SandStep, 6, SandStepGain, SandDown, 4, SandDownGain);
            }
            Mark(deck).now = spot =>
            {
                float down = T.GlazeR1 - T.Radius(frame.InverseTransformPoint(spot));
                return down < 0f || down > T.GlazeLen ? null : T.Glazed(ObstacleClock.Now, down) ? glazed : sanded;
            };
        }

        CourseSurfaceSound Underfoot(string name, string step, int steps, float stepGain, string land, int lands, float landGain)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var s = go.AddComponent<CourseSurfaceSound>();
            s.step = step; s.stepTakes = steps; s.stepGain = stepGain;
            s.land = land; s.landTakes = lands; s.landGain = landGain; s.flopGain = 0f;
            return s;
        }

        // `side` m to the right of whoever climbs, `down` m below the crown, `up` m over the deck there.
        Vector3 OnGlaze(float side, float down, float up) =>
            glaze.transform.TransformPoint(new Vector3(side, glaze.Rise * (T.GlazeLen - down) / T.GlazeLen + up, T.GlazeLen - down));

        Vector3 RightCart(double now) => OnGlaze(T.CartRail, T.CartAt(T.Mod(now, T.GlazeCycle), T.SheetV), .5f);
        Vector3 LeftCart(double now) => OnGlaze(-T.CartRail, T.CartAt(T.Mod(now - T.GlazeHold, T.GlazeCycle), T.SandV), .5f);

        void Bridge(double now, bool ticks, float dt)
        {
            if (glaze == null) return;
            const float cycle = T.GlazeCycle, sand = T.GlazeHold, len = T.GlazeR1 - T.GlazeR0, foot = BridgeRun, wound = BridgeRun + T.CartWait, home = wound + T.CartBack;
            float u = (float)T.Mod(now, cycle);
            // C42, C44: one loop each - the two carts never run, nor are wound up, at the same time
            bool right = u < foot, left = u >= sand && u < sand + foot, up = u >= wound && u < home, leftUp = u >= sand + wound && u < sand + home;
            rollGain = Mathf.MoveTowards(rollGain, right || left ? 1f : 0f, dt * 7f);
            winchGain = Mathf.MoveTowards(winchGain, up || leftUp ? 1f : 0f, dt * 4f);
            Hold(cartRoll, "IpGlazeRoll", u < sand - .5f ? RightCart(now) : LeftCart(now), rollGain);
            Hold(cartWinch, "IpGlazeWinch", u < sand + wound - .2f && u > .5f ? RightCart(now) : LeftCart(now), winchGain);
            if (!ticks) return;
            bool At(float s) => Beat(now, cycle, s);

            if (At(cycle - T.CartWarn)) Play("IpGlazeWarn", OnGlaze(T.CartRail, 0f, .8f), 5f, 26f);
            if (At(0f))
            {
                Play("IpFlapOpen", RightCart(now), 5f, 24f);
                Carry(Play("IpSlushPour", RightCart(now), 5f, 26f), () => RightCart(ObstacleClock.Now));
                Carry(Play("IpIceWave", OnGlaze(0f, 0f, .2f), 5f, 28f), () => OnGlaze(0f, Mathf.Min((float)T.Mod(ObstacleClock.Now, cycle) * T.SheetV, len), .2f));
            }
            if (At(.7f)) Play(Take("IpGlazeSet", 2), OnGlaze(Random.Range(-1f, 1f), 2.4f, 0f), 4f, 18f, Random.Range(.8f, 1f), Random.Range(.94f, 1.06f));
            if (At(1.5f)) Play(Take("IpGlazeSet", 2), OnGlaze(Random.Range(-1f, 1f), 6f, 0f), 4f, 18f, Random.Range(.8f, 1f), Random.Range(.94f, 1.06f));
            if (At(foot)) Play("IpGlazeStop", OnGlaze(T.CartRail, len, .3f), 4f, 18f);
            if (At(foot + .36f)) Play("IpFlapShut", OnGlaze(T.CartRail, len, .7f), 4f, 18f);
            if (At(foot + 1f))
            {
                Vector3 edge = OnGlaze(T.BridgeW * .5f + .4f, Random.Range(4f, 7f), 0f), other = OnGlaze(-T.BridgeW * .5f - .4f, Random.Range(4f, 7f), 0f);
                Play(Take("IpBridgeSpill", 2), OnWater(edge), 4f, 18f, Random.Range(.8f, 1f), Random.Range(.94f, 1.06f));
                After(Random.Range(.25f, .6f), Take("IpBridgeSpill", 2), OnWater(other), 4f, 18f, Random.Range(.6f, .8f), Random.Range(.94f, 1.06f));
            }
            if (At(home)) Play("IpGlazeHome", OnGlaze(T.CartRail, 0f, .3f), 4f, 14f);

            if (At(sand - T.CartWarn)) Play("IpSandWarn", OnGlaze(-T.CartRail, 0f, .8f), 5f, 26f);
            if (At(sand)) Carry(Play("IpSandPour", LeftCart(now), 5f, 24f), () => LeftCart(ObstacleClock.Now));
            for (int k = 0; k < 4; k++)
                if (At(sand + .05f + .38f * k)) Play(Take("IpIceHeave", 3), OnGlaze(Random.Range(-.8f, .8f), Mathf.Min((.05f + .38f * k) * T.SandV, len), .1f), 5f, 28f, 1f, Random.Range(.92f, 1.06f));
            for (int k = 0; k < 4; k++)
                if (At(sand + .6f + .45f * k)) After(Random.Range(0f, .25f), Take("IpPlateFall", 3), OnGlaze(Random.Range(-1.6f, 1.6f), Mathf.Clamp(.8f + 2f * k, 0f, len), 0f), 4f, 18f, Random.Range(.6f, 1f), Random.Range(.92f, 1.1f));
            if (At(sand + foot)) { Play("IpGlazeStop", OnGlaze(-T.CartRail, len, .3f), 4f, 18f, 1f, .94f); Play("IpDiscDown", OnGlaze(-T.CartRail, len, .4f), 3f, 12f); }
            if (At(sand + home)) Play("IpGlazeHome", OnGlaze(-T.CartRail, 0f, .3f), 4f, 14f, 1f, .95f);
        }

        Vector3 OnWater(Vector3 world)
        {
            var p = frame.InverseTransformPoint(world);
            p.y = T.WaterY;
            return frame.TransformPoint(p);
        }
    }
}
