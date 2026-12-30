using System;

namespace ChessFight.Network
{
    // The Royal Observatory's catch-up beat (R1233, the user 2026-12-30: "천문대 맵도 격차 줄이는 요소 도입 필요(대계단 현관홀의
    // 오징어게임 다리 같은 ...)", and the pick "망원경 덮개"): a cover shuts the great telescope. Seven star pads lie on the observing
    // stage, three of them real. Whoever stands on one has it read for ReadSeconds by the finder scope, and the finder reads ONE
    // pad at a time - so a whole team is no quicker at it than one pawn, and the team ahead pays for the search. A false star
    // goes dark, a real one stays lit, the third one opens the cover for everybody and for good.
    //
    // No Unity: the host steps it (TelescopeCover), the others are handed NetBytes of it, the tests play it through. Which pads
    // are real comes from the section's seed, so only what has been read is sent.
    public sealed class TelescopeCoverRules
    {
        public const int Pads = 7, Real = 3, NetBytes = 2;
        public const float ReadSeconds = 3f;
        // A pad left for less than this is still being read (a pawn hops, a ragdoll sways); after a pad is read the finder rests.
        public const float Grace = .3f, Rest = .4f;
        const int ProgressSteps = 31;

        readonly bool[] real = new bool[Pads], read = new bool[Pads];
        readonly float[] waited = new float[Pads];
        float left, rest;

        public int Reading { get; private set; } = -1;     // the pad the finder looks at (-1: none)
        public float Progress { get; private set; }        // 0 .. 1 of its reading
        public bool Relieved { get; private set; }

        public bool IsReal(int pad) => real[pad];
        public bool IsRead(int pad) => read[pad];
        public bool Lit(int pad) => read[pad] && real[pad];
        public bool Dark(int pad) => read[pad] && !real[pad];
        public int Found { get { int n = 0; for (int i = 0; i < Pads; i++) if (Lit(i)) n++; return n; } }
        public bool Open => Relieved || Found >= Real;

        // A new round: which three are real, and nothing read.
        public void Begin(uint seed)
        {
            var rng = new SeededRandom(seed);
            var order = new int[Pads];
            for (int i = 0; i < Pads; i++) { order[i] = i; real[i] = read[i] = false; waited[i] = 0f; }
            for (int i = 0; i < Real; i++)
            {
                int k = i + rng.Next(Pads - i);
                (order[i], order[k]) = (order[k], order[i]);
                real[order[i]] = true;
            }
            Reading = -1;
            Progress = left = rest = 0f;
            Relieved = false;
        }

        public void Relieve()
        {
            Relieved = true;
            Reading = -1;
            Progress = 0f;
        }

        // One step of the host's: which pads somebody stands on. Returns the pad that has just been read, or -1.
        public int Step(float dt, bool[] on)
        {
            if (Open) return -1;
            // Who has stood longest is read next.
            for (int i = 0; i < Pads; i++) waited[i] = on[i] && !read[i] ? waited[i] + dt : 0f;
            if (rest > 0f) { rest -= dt; return -1; }
            if (Reading >= 0)
            {
                left = on[Reading] ? 0f : left + dt;
                if (left > Grace) { Reading = -1; Progress = 0f; }
            }
            if (Reading < 0)
            {
                float most = 0f;
                for (int i = 0; i < Pads; i++) if (waited[i] > most) { most = waited[i]; Reading = i; }
                Progress = left = 0f;
                if (Reading < 0) return -1;
            }
            if (!on[Reading]) return -1;
            Progress = Math.Min(1f, Progress + dt / ReadSeconds);
            if (Progress < 1f) return -1;
            int done = Reading;
            read[done] = true;
            Reading = -1;
            Progress = 0f;
            rest = Rest;
            return done;
        }

        // A byte of what has been read (its top bit: relieved), a byte of the pad being read and how far.
        public void Write(ref NetBlock block)
        {
            int mask = Relieved ? 128 : 0;
            for (int i = 0; i < Pads; i++) if (read[i]) mask |= 1 << i;
            block.U8(mask);
            block.U8(Reading < 0 ? 0 : (Reading + 1) << 5 | (int)Math.Round(Progress * ProgressSteps));
        }

        public void Read(ref NetBlock block)
        {
            int mask = block.ReadU8(), now = block.ReadU8();
            // (relief is each PC's own to give as well, and is never taken back)
            Relieved |= (mask & 128) != 0;
            for (int i = 0; i < Pads; i++) read[i] = (mask & 1 << i) != 0;
            Reading = (now >> 5) - 1;
            Progress = Reading < 0 ? 0f : (now & 31) / (float)ProgressSteps;
            left = rest = 0f;
        }
    }
}
