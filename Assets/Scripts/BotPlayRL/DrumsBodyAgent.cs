// Compiled only where the ML-Agents package is present (asmdef versionDefines CF_MLAGENTS). RL_DRUMS_SPEC.md sections 3-6.
// One learned "body" per bot pawn on the drums of the royal water garden. The rule head (SmartBot) still picks the
// target; this agent only chooses steer offset, pace (stop / walk / sprint), jump and dive, under fixed human limits.
using ChessFight.RagdollLab;
using Unity.MLAgents;
using Unity.MLAgents.Actuators;
using Unity.MLAgents.Sensors;
using UnityEngine;

namespace ChessFight.BotPlay.RL
{
    public sealed class DrumsBodyAgent : Agent
    {
        public const string Behavior = "DrumsBody";
        public const int ObsSize = 44;
        public static readonly int[] Branches = { 5, 3, 2, 2 };            // steer, pace, jump, dive
        static readonly float[] SteerDeg = { -40f, -20f, 0f, 20f, 40f };

        // Human limits (section 5). Frames are the runner's fixed 1/30 s.
        const int DelayMin = 4, DelayMax = 7;                               // .14-.24 s of reaction delay
        const int BufferSize = 8;
        const float SteerNoiseDeg = 8f, HeightNoise = .05f, DiveGapMin = 1.0f, JumpBufferAir = .12f;
        const int PressLateMax = 2;                                         // a press lands 0-2 frames late

        // Reward (section 6).
        const float PerMetre = .02f, PerDecision = -.0015f, Finish = 1f, Fall = -1f, KnockedDown = -.1f;
        // bc3 (JY 12-18 "Yes, try it"; bc2 crossed in 18.5 s with no dives): the finish pays in full only from 19 s
        // (JY's band), 1 less a second faster, at least -.5; a dive started in the air pays while the crossing's dive
        // rate is still at or under 30 a minute. -botRLReward v1 gives bc2's rewards back.
        const float BandSeconds = 19f, FastPerSecond = 1f, FastFloor = -.5f, AirDive = .03f, DiveRateMax = 30f;
        public static bool RewardV1;
        const float EpisodeSeconds = 60f, StageMinX = -25.2f, StageMaxX = 25.2f, WaterY = -.3f, StartMinY = 1f;

        public enum EndKind { None, Finish, Fall, Timeout }

        public int Bot;
        public bool Crossing { get; private set; }
        public EndKind LastEnd { get; private set; }
        // Heuristic check: episodes, rewards and logs run, but the head's own keys go to the pawn unchanged.
        public bool Passthrough;
        // JY 12-17 ("Keep jumps, learn the rest"): the rule body's own jump presses go through unchanged and the jump
        // branch is masked off; the learned body keeps steer, pace and dive (bc1: a cloned jump never found its moment).
        public bool HeadJump = true;

        GardenModel garden;
        RagdollPawn pawn;
        System.Random rng;

        // Observation ring buffer: the agent sees the world DelayFrames late.
        readonly float[][] ring = new float[BufferSize][];
        int ringHead, ringFilled, delayFrames;

        // Pending action and its execution state.
        int steer = 2, pace = 1, jumpLate = -1, diveLate = -1;
        float steerNoise;
        float lastDive = -99f, airSince = -1f, crossStart, bestX, episodeReward;
        int lastDrum = -1;
        bool wasStunned, wasDiving, wasGrounded;

        // The head's keys since the last decision (record mode: Heuristic() turns them into this agent's actions).
        int headPace = 1;
        bool headJump, headDive;

        // A crossing's numbers for the spec's rows (section 9): frames, standing, moving on the ground with the sprint
        // key, dives and dives started in the air.
        public struct Stats { public int Frames, Stand, Moving, Sprint, Dives, DivesAir; }
        Stats st;

        public bool BoundTo(GardenModel g, RagdollPawn p) => garden == g && pawn == p && pawn != null;

        public void Bind(GardenModel g, RagdollPawn p, int seed)
        {
            Crossing = false;
            garden = g; pawn = p; rng = new System.Random(seed);
            for (int i = 0; i < BufferSize; i++) ring[i] ??= new float[ObsSize];
        }

        // ------------------------------------------------------------------ per frame, from DrumsBody.Body

        public PawnInput Drive(PawnInput head, float clock)
        {
            if (garden == null || pawn == null) return head;
            Vector3 local = garden.L(pawn.Hips.position);
            var stage = garden.StageAt(local);

            if (!Crossing)
            {
                // A crossing starts when the pawn steps from the west landing onto the drums' stretch, on its feet
                // (not while it floats in the lake before the runner's respawn: rl2h counted a fall a frame there).
                if (stage != GardenStage.Drums || local.x > StageMinX + 2f || local.y < StartMinY
                    || pawn.State != PawnState.Active) return head;
                Begin(local, clock);
            }

            Track(local, clock);
            if (!Crossing) return head;                                     // Track ended the episode

            Observe(local, head, clock);
            Push();
            Vector3 hm = head.move; hm.y = 0f;
            headPace = hm.sqrMagnitude < .01f ? 0 : head.sprint ? 2 : 1;
            headJump |= head.jump;
            headDive |= head.shove;
            var output = Passthrough ? head : Apply(head, clock);
            if (pawn.Grounded && output.move.sqrMagnitude > .01f) { st.Moving++; if (output.sprint) st.Sprint++; }
            return output;
        }

        void Begin(Vector3 local, float clock)
        {
            Crossing = true;
            crossStart = clock;
            bestX = local.x;
            episodeReward = 0f;
            st = default;
            headJump = headDive = false;
            lastDrum = -1;
            ringFilled = 0;
            delayFrames = rng.Next(DelayMin, DelayMax + 1);
            wasStunned = pawn.Stunned;
        }

        void Track(Vector3 local, float clock)
        {
            if (pawn.Grounded) airSince = -1f; else if (airSince < 0f) airSince = clock;
            if (pawn.Diving && !wasDiving)                                  // the game's own dive start, however it began
            {
                lastDive = clock;
                st.Dives++;
                if (!wasGrounded)
                {
                    st.DivesAir++;
                    float minutes = Mathf.Max(clock - crossStart, 1f) / 60f;
                    if (!RewardV1 && Crossing && st.Dives / minutes <= DiveRateMax) Reward(AirDive);
                }
            }
            wasDiving = pawn.Diving;
            wasGrounded = pawn.Grounded;
            st.Frames++;
            Vector3 hv = pawn.Hips.linearVelocity; hv.y = 0f;
            if (pawn.Grounded && pawn.State == PawnState.Active && hv.sqrMagnitude < .09f) st.Stand++;
            int d = garden.DrumUnder(local);
            if (d >= 0) lastDrum = d;

            if (local.x > bestX) { Reward(PerMetre * (local.x - bestX)); bestX = local.x; }
            if (pawn.Stunned && !wasStunned) Reward(KnockedDown);
            wasStunned = pawn.Stunned;

            if (local.x > StageMaxX && pawn.Grounded) End(EndKind.Finish, FinishReward(clock - crossStart), clock);
            else if (local.y < WaterY) End(EndKind.Fall, Fall, clock);
            else if (clock - crossStart > EpisodeSeconds) End(EndKind.Timeout, 0f, clock);
        }

        void End(EndKind kind, float reward, float clock)
        {
            Reward(reward);
            LastEnd = kind;
            DrumsBody.NoteEnd(Bot, kind, clock - crossStart, episodeReward, st);
            if (kind == EndKind.Timeout) EpisodeInterrupted(); else EndEpisode();
            Crossing = false;
        }

        // Cut without a verdict (a match's scene reload, a send back to the west landing).
        public void Cut()
        {
            if (!Crossing) return;
            LastEnd = EndKind.None;
            EpisodeInterrupted();
            Crossing = false;
        }

        // ------------------------------------------------------------------ observations (section 3)

        float[] Observe(Vector3 local, PawnInput head, float clock)
        {
            var o = ring[ringHead];
            int k = 0;
            Vector3 v = garden.LDir(pawn.Hips.linearVelocity);
            o[k++] = v.x / 8f; o[k++] = v.y / 8f; o[k++] = v.z / 8f;
            o[k++] = pawn.Grounded ? 1f : 0f;
            o[k++] = pawn.Diving ? 1f : 0f;
            o[k++] = pawn.State != PawnState.Active ? 1f : 0f;
            o[k++] = pawn.Stamina;
            o[k++] = pawn.Exhausted ? 1f : 0f;
            o[k++] = pawn.Sprinting ? 1f : 0f;
            o[k++] = Mathf.Min(clock - lastDive, 3f) / 3f;
            o[k++] = airSince < 0f ? 0f : Mathf.Min(clock - airSince, 3f) / 3f;

            // The head's wish: direction and how far its target is.
            Vector3 hd = garden.LDir(head.move); hd.y = 0f;
            float hl = hd.magnitude;
            o[k++] = hl > 1e-3f ? hd.x / hl : 0f; o[k++] = hl > 1e-3f ? hd.z / hl : 0f; o[k++] = hl;

            // The drum under the pawn (or none) and the next two, as a player sees them now.
            double t = GardenModel.Now;
            int cur = garden.DrumUnder(local);
            int next = (cur >= 0 ? cur : lastDrum) + 1;
            k = DrumObs(o, k, cur, local, t);
            k = DrumObs(o, k, next, local, t);
            k = DrumObs(o, k, next + 1, local, t);

            // The two nearest other pawns within 6 m.
            k = DrumsBody.NearestOthers(o, k, Bot, pawn, garden, 6f);

            o[k++] = Mathf.InverseLerp(StageMinX, StageMaxX, local.x);
            o[k++] = (local.z - 4.5f) / 6f;
            Debug.Assert(k == ObsSize);
            return o;
        }

        int DrumObs(float[] o, int k, int i, Vector3 local, double t)
        {
            var drums = garden.Drums;
            if (i < 0 || i >= drums.Length || drums[i] == null)
            {
                for (int n = 0; n < 6; n++) o[k++] = 0f;
                return k;
            }
            var d = drums[i];
            float top = d.Top(garden, t) + Noise(HeightNoise);
            float vy = (d.Top(garden, t) - d.Top(garden, t - .1)) / .1f;    // speed now, from the last .1 s (seen motion)
            float dx = d.Centre.x - local.x, dz = d.Centre.z - local.z;
            o[k++] = 1f;
            o[k++] = dx / 6f; o[k++] = dz / 6f;
            o[k++] = (top - local.y) / 2f;
            o[k++] = vy;
            o[k++] = (GardenModel.DrumRadius - Mathf.Sqrt(dx * dx + dz * dz)) / 3f;
            return k;
        }

        // Observe wrote ring[ringHead]; the newest frame is then at ringHead - 1.
        void Push()
        {
            ringHead = (ringHead + 1) % BufferSize;
            if (ringFilled < BufferSize) ringFilled++;
        }

        public override void CollectObservations(VectorSensor sensor)
        {
            // The frame delayFrames ago, or the oldest one there is at a crossing's start.
            int back = Mathf.Min(delayFrames, ringFilled - 1);
            int at = ((ringHead - 1 - back) % BufferSize + BufferSize) % BufferSize;
            sensor.AddObservation(ring[at]);
        }

        // ------------------------------------------------------------------ actions (section 4)

        public override void WriteDiscreteActionMask(IDiscreteActionMask mask)
        {
            float clock = DrumsBody.Clock;
            if (clock - lastDive < DiveGapMin) mask.SetActionEnabled(3, 1, false);
            if (HeadJump || (airSince >= 0f && clock - airSince > JumpBufferAir)) mask.SetActionEnabled(2, 1, false);
        }

        public override void OnActionReceived(ActionBuffers actions)
        {
            var a = actions.DiscreteActions;
            steer = a[0];
            pace = a[1];
            steerNoise = Noise(SteerNoiseDeg);
            if (a[2] == 1 && jumpLate < 0) jumpLate = rng.Next(0, PressLateMax + 1);
            // The mask's rule holds for heuristic actions too (they are not masked by ML-Agents).
            if (a[3] == 1 && diveLate < 0 && DrumsBody.Clock - lastDive >= DiveGapMin) diveLate = rng.Next(0, PressLateMax + 1);
            if (Crossing) Reward(PerDecision);
        }

        PawnInput Apply(PawnInput head, float clock)
        {
            var input = head;
            // Only what the body presses changes; the head's other keys are not pressed on the drums.
            input.grab = false; input.shoveHeld = false;
            input.ability = input.ability2 = input.ability3 = false;
            input.skill = input.skillHeld = false;

            Vector3 dir = head.move; dir.y = 0f;
            if (dir.sqrMagnitude < 1e-4f) dir = garden.WDir(Vector3.right);
            dir = Quaternion.AngleAxis(SteerDeg[steer] + steerNoise, Vector3.up) * dir.normalized;
            input.move = pace == 0 ? Vector3.zero : dir;
            input.sprint = pace == 2;

            input.jump = HeadJump && head.jump;
            if (jumpLate == 0 && !HeadJump) input.jump = true;
            if (jumpLate >= 0) jumpLate--;
            input.shove = false;
            if (diveLate == 0) { input.shove = true; lastDive = clock; }
            if (diveLate >= 0) diveLate--;
            return input;
        }

        // Heuristic: the head's own keys since the last decision, in this agent's action space (record mode: the rule
        // body under the same human limits, written as demonstrations). -botRL heuristic sets Passthrough instead.
        public override void Heuristic(in ActionBuffers actionsOut)
        {
            var a = actionsOut.DiscreteActions;
            a[0] = 2;
            a[1] = headPace;
            a[2] = headJump ? 1 : 0;
            a[3] = headDive ? 1 : 0;
            headJump = headDive = false;
        }

        void Reward(float r) { AddReward(r); episodeReward += r; }

        static float FinishReward(float seconds) =>
            RewardV1 || seconds >= BandSeconds ? Finish : Mathf.Max(FastFloor, Finish - FastPerSecond * (BandSeconds - seconds));

        float Noise(float amp) => amp * (float)(rng.NextDouble() * 2.0 - 1.0);
    }
}
