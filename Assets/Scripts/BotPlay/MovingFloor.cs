using System;
using System.Threading.Tasks;

namespace ChessFight.BotPlay
{
    // A floor that is somewhere else every moment, by a clock (R1152): where somebody who knows it by heart stands and waits, when
    // he goes, along which side, and when he leaps. Reckoned once a game, beside it, backwards from the far side: from every
    // place of it at every moment of its round the seconds it takes yet, and so the best next step from wherever a body is, also
    // after a shove. A person's piece over such a floor fits the one moment it was run in: at the wardrobe's shears twelve bots
    // fell eighteen times in a match, one of them three times running at the same place (12-25). No Unity in here
    // (Tools/BotBench/floor: the floors walked over a thousand times without a game).
    public abstract class MovingFloor
    {
        public enum Go : byte { Stay, Run, Hop, Throw }

        // How the floor lies at a moment: whatever its own Floor wants to know of it.
        public struct Pose { public float A, B, C, D, E, F; public ulong M, N; }

        // Someone else on it (its own frame, m), whom it had better not run into.
        public struct Other { public float X, Z; }

        public const float Dt = .1f, S = .2f;         // s and m from one state to the next
        public const float Pace = 3.1f;               // m/s it reckons with, between the run and the sprint...
        const float Late = .2f;                       // ...but every fifth step comes to nothing: who counts on the last moment misses it now and then
        public const float Foot = .3f;                // m round its middle a body stands by
        const float Room = .55f;                      // ...and where it stands at its ease
        const int Some = 3, Sure = 6, Full = 10;      // (Under) its middle is on it; three of four pairs of places on either side of it are floor: no nearer to an edge than .2 m, but a gap of .3 m is run over
        const float Air = .69f, Down = .8f;           // a leap: s in the air, s till it runs again
        // How far a leap goes, whatever it was meant to: 1.9 m off any step the right way, 2.1 to 2.2 m off a run - and 1.5 m from
        // standing, less than 1 m from a step back, so nobody leaps before he goes so fast (m/s; some 600 leaps measured, 12-25).
        // The wide one is reckoned off a full run only: from 2.2 m/s on already, twice as many fell (Tools/BotBench/floors.py).
        public const float HopNear = 1.85f, HopFar = 2.25f, HopRun = .5f, HopSprint = 3f, ThrowRun = 2.3f;
        const float Quick = 11f, Past = .1f;          // m/s² it gets up to speed with; m past an edge that it still takes off from
        const float Miss = .3f, Aside = .3f;          // m it comes down off its place, and a dive
        // A jump with a dive: it comes down after .8 s and slides on, and is up after 1.3 s with a step still in it. How far it is
        // when (fifty-two of them measured, 12-25), a seventh more or less.
        public static readonly float[] ThrowAt = { .8f, .95f, 1.1f, 1.25f }, ThrowM = { 4.35f, 5f, 5.5f, 5.9f };
        public const float ThrowUp = 1.3f, ThrowEnds = 6.2f;
        static readonly float[] Off = { 0f, -.075f, .075f, -.15f, .15f }, OffIs = { .22f, .19f, .19f, .1f, .1f };
        const float AsideIs = .1f;
        const float HopCost = .4f, ThrowCost = 2.5f;
        const float Forward = .006f;                  // of a second, a metre it has yet to go: whoever has time waits as far on as he can
        const float Brink = .6f, Edge = 2f;           // ...and not at an edge: least of all with half of itself over it, where a body can be for a moment, to leap off it or as it comes down
        const float Unit = .002f;
        const ushort No = ushort.MaxValue;
        const byte Hit = 128;                         // (on top of it, in `under`: struck there then)
        const int Ways = 16;
        static readonly float[] Wx = new float[Ways], Wz = new float[Ways];

        readonly float x0, z0;
        readonly int nx, nz, turns;
        readonly double cycle;
        readonly bool toZ1;
        byte[] under;                                 // [turn, z, x]: how much floor there is (Under)
        bool strikes;                                 // (something on it does)
        ushort[] left;                                // the seconds yet, in Units (No: whoever is there falls)
        Task task;

        static MovingFloor()
        {
            for (int i = 0; i < Ways; i++)
            {
                Wx[i] = (float)Math.Sin(i * 2.0 * Math.PI / Ways);
                Wz[i] = (float)Math.Cos(i * 2.0 * Math.PI / Ways);
            }
        }

        protected MovingFloor(double cycle, float x0, float x1, float z0, float z1)
        {
            this.cycle = cycle;
            this.x0 = x0;
            this.z0 = z0;
            nx = (int)Math.Round((x1 - x0) / S) + 1;
            nz = (int)Math.Round((z1 - z0) / S) + 1;
            turns = Math.Max(1, (int)Math.Round(cycle / Dt));
        }

        // ------------------------------------------------------------------ what a floor says of itself

        public abstract string Name { get; }          // (what a bot is said to do there)
        public abstract float Height { get; }         // of the floor, over the section's own
        public virtual float HeightAt(float x, float z) => Height;   // ...and where it slopes
        // The clock its round goes by at the game's time t, if it is one of its own.
        protected virtual double Own(double t) => t;
        // Where a place of the section's is in its own frame, if that is another; and a direction of the section's in it, or back.
        public virtual void From(float x, float z, out float own, out float on) { own = x; on = z; }
        public virtual void Turn(ref float x, ref float z, bool back) { }
        protected abstract Pose At(double t);
        // Is there floor at a place then, and how fast does it go there (m/s)?
        protected abstract bool Floor(in Pose p, float x, float z, out float vx, out float vz);
        // Across?
        public abstract bool Over(float x, float z);
        // Does something strike whoever is there then, in the air above it too?
        protected virtual bool Struck(in Pose p, float x, float z) => false;
        // Something stands in the way of a leap from here to there (a rail)?
        protected virtual bool Barred(float x, float z, float toX, float toZ) => false;
        // Metres yet, about.
        protected abstract float Yet(float x, float z);
        // The seconds a fall costs: the way back, and all of it over again.
        protected abstract float Fall { get; }

        // ------------------------------------------------------------------ the reckoning

        // Set going, once.
        public void Ask()
        {
            if (task == null) task = Task.Run(Reckon);
        }

        public bool Ready => task != null && task.IsCompleted && !task.IsFaulted;

        public string Fault => task != null && task.IsFaulted ? task.Exception.InnerException.ToString() : null;
        public int Rounds { get; private set; }

        public void Reckon()
        {
            int cells = nx * nz;
            var u = new byte[turns * cells];
            var v = new ushort[turns * cells];
            var poses = new Pose[turns];
            for (int k = 0; k < turns; k++)
            {
                var p = poses[k] = At(k * cycle / turns);
                for (int j = 0, c = k * cells; j < nz; j++)
                    for (int i = 0; i < nx; i++, c++)
                    {
                        float x = x0 + i * S, z = z0 + j * S;
                        u[c] = (byte)Under(p, x, z);
                        if (Struck(p, x, z)) { u[c] |= Hit; strikes = true; }
                        v[c] = Holds(u[c], Sure) && Over(x, z) ? (ushort)0 : No;
                    }
            }
            under = u;
            left = v;
            for (Rounds = 1; Rounds < 9; Rounds++)
            {
                bool more = false;
                for (int k = turns - 1; k >= 0; k--)
                    for (int j = 0, c = k * cells; j < nz; j++)
                        for (int i = 0; i < nx; i++, c++)
                        {
                            if (!Holds(u[c], Some) || v[c] == 0) continue;
                            float x = x0 + i * S, z = z0 + j * S;
                            float s = Least(poses[k], k, x, z) + Dt * (1f + Forward * Yet(x, z) + (u[c] < Sure ? Edge : Brink * (Full - u[c]) / Full));
                            if (s > 60f || s / Unit >= v[c] - 1) continue;
                            v[c] = (ushort)(s / Unit);
                            more = true;
                        }
                if (!more) break;
            }
        }

        // Two for each pair of places that is floor on both sides, one for the middle, one for room all round.
        int Under(in Pose p, float x, float z)
        {
            int n = (Floor(p, x, z, out _, out _) ? 1 : 0) + 2 * Pairs(p, x, z, Foot);
            return n == Full - 1 && Pairs(p, x, z, Room) == 4 ? Full : n;
        }

        int Pairs(in Pose p, float x, float z, float r)
        {
            float d = r * .70710678f;
            int n = 0;
            if (Floor(p, x + r, z, out _, out _) && Floor(p, x - r, z, out _, out _)) n++;
            if (Floor(p, x, z + r, out _, out _) && Floor(p, x, z - r, out _, out _)) n++;
            if (Floor(p, x + d, z + d, out _, out _) && Floor(p, x - d, z - d, out _, out _)) n++;
            if (Floor(p, x + d, z - d, out _, out _) && Floor(p, x - d, z + d, out _, out _)) n++;
            return n;
        }

        // The least that the steps from a state leave (without the step's own tenth of a second).
        float Least(in Pose p, int k, float x, float z)
        {
            Carry(p, x, z, out float vx, out float vz);
            float stays = Left(k + 1, x + vx * Dt, z + vz * Dt), best = stays;
            for (int i = 0; i < Ways; i++) best = Math.Min(best, Left(k + 1, x + (Wx[i] * Pace + vx) * Dt, z + (Wz[i] * Pace + vz) * Dt));
            for (int i = 0; i < Ways; i++)
            {
                // (where there is floor to run on nobody needs to leap)
                if (Stands(k + 3, x + Wx[i] * .8f + vx * .3f, z + Wz[i] * .8f + vz * .3f)) continue;
                best = Math.Min(best, Leap(k, x, z, vx, vz, Wx[i], Wz[i], 0f, HopSprint, true, out _, out _) - Dt);
            }
            return best > 1e8f ? best : best + Late * (Math.Min(stays, Fall + 20f) - best);
        }

        // The best leap that way: the seconds from now on. Each kind goes off once it is fast enough for it (`along`: how fast it goes
        // that way now), and only if there is still floor where that is: without the run in the table a bot looked for the best place
        // to dive from until it was too late to run up, and without the floor it ran over the edge (12-25). `top`: as fast as it can run -
        // whoever is out of breath never gets to a leap out of a sprint (12-27).
        float Leap(int k, float x, float z, float vx, float vz, float dx, float dz, float along, float top, bool dives, out Go how, out float far)
        {
            how = Go.Hop;
            far = HopNear;
            float best = 1e9f;
            for (int kind = 0; kind < (dives ? 3 : 2); kind++)
            {
                float want = kind == 0 ? HopRun : kind == 1 ? HopSprint : ThrowRun;
                if (want > top && along < want) continue;
                float s = Math.Max(0f, want - along) / Quick, m = (along + want) * .5f * s;
                int t = (int)Math.Round(s / Dt);
                float fx = x + dx * m + vx * t * Dt, fz = z + dz * m + vz * t * Dt;
                if (t > 0 && kind > 0 && !Stands(k + t, fx - dx * Past, fz - dz * Past, Some)) continue;
                s = t * Dt + (kind == 2 ? Thrown(k + t, fx, fz, vx, vz, dx, dz) : Hop(k + t, fx, fz, vx, vz, dx, dz, kind == 0 ? HopNear : HopFar));
                if (s >= best) continue;
                best = s;
                how = kind == 2 ? Go.Throw : Go.Hop;
                far = kind == 0 ? HopNear : kind == 1 ? HopFar : ThrowM[2];
            }
            return best;
        }

        // A leap comes down a little further or shorter than it was meant to, to one side, sooner or later: what all of that comes to.
        float Hop(int k, float x, float z, float vx, float vz, float dx, float dz, float far)
        {
            float tx = x + dx * far + vx * Air, tz = z + dz * far + vz * Air;
            int land = k + (int)Math.Round(Air / Dt);
            if (!Stands(land, tx, tz) || Barred(x, z, tx, tz) || Crossed(k, land, x, z, tx, tz)) return 1e9f;
            int up = k + (int)Math.Round(Down / Dt);
            return .3f * Lands(k, land, up, x, z, tx, tz) + .15f * (Lands(k, land, up, x, z, tx + dx * Miss, tz + dz * Miss) + Lands(k, land, up, x, z, tx - dx * Miss, tz - dz * Miss))
                + .15f * (Lands(k, land, up, x, z, tx + dz * Miss, tz - dx * Miss) + Lands(k, land, up, x, z, tx - dz * Miss, tz + dx * Miss))
                + .05f * (Lands(k - 1, land - 1, up - 1, x, z, tx, tz) + Lands(k + 1, land + 1, up + 1, x, z, tx, tz)) + Down + HopCost;
        }

        float Thrown(int k, float x, float z, float vx, float vz, float dx, float dz)
        {
            x += vx * Air;
            z += vz * Air;
            // (it slides on, and lies there: not on to something narrow)
            for (int i = 0; i < ThrowAt.Length; i++) if (!Stands(k + (int)Math.Round(ThrowAt[i] / Dt), x + dx * ThrowM[i], z + dz * ThrowM[i], Full - 1)) return 1e9f;
            if (Barred(x, z, x + dx * ThrowEnds, z + dz * ThrowEnds) || Caught(k, x, z, dx, dz, 1f)) return 1e9f;
            float sum = 0f;
            for (int i = 0; i < Off.Length; i++) sum += OffIs[i] * Slides(k, x, z, dx, dz, 1f + Off[i]);
            sum += AsideIs * (Slides(k, x + dz * Aside, z - dx * Aside, dx, dz, 1f) + Slides(k, x - dz * Aside, z + dx * Aside, dx, dz, 1f));
            return sum + ThrowUp + ThrowCost;
        }

        // What is left once it is up again, if there is floor under it all the way it slides.
        float Slides(int k, float x, float z, float dx, float dz, float more)
        {
            for (int i = 0; i < ThrowAt.Length; i++) if (!Stands(k + (int)Math.Round(ThrowAt[i] / Dt), x + dx * ThrowM[i] * more, z + dz * ThrowM[i] * more, Some)) return Fall;
            if (Caught(k, x, z, dx, dz, more)) return Fall;
            float s = Left(k + (int)Math.Round(ThrowUp / Dt), x + dx * ThrowEnds * more, z + dz * ThrowEnds * more);
            return s > 1e8f ? Fall : s;
        }

        float Lands(int k, int land, int up, float x, float z, float tx, float tz)
        {
            if (!Stands(land, tx, tz, Some) || Crossed(k, land, x, z, tx, tz)) return Fall;
            float s = Left(up, tx, tz);
            return s > 1e8f ? Fall : s;
        }

        int Turn(int k) => k >= turns ? k % turns : k < 0 ? (k % turns + turns) % turns : k;

        static bool Holds(byte under, int least) => under >= least && under < Hit;

        bool Stands(int k, float x, float z, int least = Sure)
        {
            int i = (int)Math.Round((x - x0) / S), j = (int)Math.Round((z - z0) / S);
            return i >= 0 && j >= 0 && i < nx && j < nz && Holds(under[(Turn(k) * nz + j) * nx + i], least);
        }

        // Is there floor to stand on, whatever strikes there?
        bool Bears(int k, float x, float z)
        {
            int i = (int)Math.Round((x - x0) / S), j = (int)Math.Round((z - z0) / S);
            return i >= 0 && j >= 0 && i < nx && j < nz && (under[(Turn(k) * nz + j) * nx + i] & ~Hit) >= Some;
        }

        // Is a leap struck on its way?
        bool Crossed(int from, int to, float x, float z, float tx, float tz)
        {
            if (!strikes) return false;
            for (int k = from + 1; k <= to; k++)
            {
                float w = (k - from) / (float)(to - from);
                if (IsHit(k, x + (tx - x) * w, z + (tz - z) * w)) return true;
            }
            return false;
        }

        // ...and a dive on its way, till it is up again?
        bool Caught(int k, float x, float z, float dx, float dz, float more)
        {
            if (!strikes) return false;
            float s = Dt, at = 0f, m = 0f;
            for (int n = 0, i = 1; s < ThrowUp + .01f; s += Dt, i++)
            {
                while (n < ThrowAt.Length && s > ThrowAt[n]) { at = ThrowAt[n]; m = ThrowM[n++]; }
                float to = n < ThrowAt.Length ? ThrowAt[n] : ThrowUp, far = (m + ((n < ThrowAt.Length ? ThrowM[n] : ThrowEnds) - m) * (s - at) / (to - at)) * more;
                if (IsHit(k + i, x + dx * far, z + dz * far)) return true;
            }
            return false;
        }

        bool IsHit(int k, float x, float z)
        {
            int i = (int)Math.Round((x - x0) / S), j = (int)Math.Round((z - z0) / S);
            return i >= 0 && j >= 0 && i < nx && j < nz && under[(Turn(k) * nz + j) * nx + i] >= Hit;
        }

        void Carry(in Pose p, float x, float z, out float vx, out float vz)
        {
            // (over a gap it goes with what is beside it)
            if (Floor(p, x, z, out vx, out vz) || Floor(p, x + .2f, z, out vx, out vz) || Floor(p, x - .2f, z, out vx, out vz) || Floor(p, x, z + .2f, out vx, out vz) || Floor(p, x, z - .2f, out vx, out vz)) return;
            vx = vz = 0f;
        }

        // The seconds yet from a place between the grid's (1e9: none).
        float Left(int k, float x, float z)
        {
            float gx = (x - x0) / S, gz = (z - z0) / S;
            int i = (int)Math.Floor(gx), j = (int)Math.Floor(gz);
            if (i < 0 || j < 0 || i >= nx - 1 || j >= nz - 1) return 1e9f;
            float fx = gx - i, fz = gz - j, sum = 0f, w = 0f;
            int o = (Turn(k) * nz + j) * nx + i;
            ushort a = left[o], b = left[o + 1], c = left[o + nx], d = left[o + nx + 1];
            float q;
            if (a != No) { q = (1f - fx) * (1f - fz); sum += a * q; w += q; }
            if (b != No) { q = fx * (1f - fz); sum += b * q; w += q; }
            if (c != No) { q = (1f - fx) * fz; sum += c * q; w += q; }
            if (d != No) { q = fx * fz; sum += d * q; w += q; }
            return w < .65f ? 1e9f : sum / w * Unit;
        }

        // ------------------------------------------------------------------ what a body asks

        int TurnOf(double t)
        {
            double u = Own(t) % cycle;
            if (u < 0.0) u += cycle;
            return (int)Math.Round(u / cycle * turns);
        }

        public bool Inside(float x, float z) => x > x0 && z > z0 && x < x0 + (nx - 1) * S && z < z0 + (nz - 1) * S;

        // The seconds yet from there then (1e9: it falls, whatever it does).
        public float Left(double t, float x, float z) => Left(TurnOf(t), x, z);

        // Nothing leads on from there for sure: the way out under which it is struck the shortest, or a leap on to what will be floor. ux,
        // uz: how fast it goes on the floor by itself.
        public void Save(double t, float x, float z, float ux, float uz, out Go how, out int way, out float far)
        {
            const float Flee = 3.6f, Blow = 5f;
            Carry(t, x, z, out float vx, out float vz);
            int k = TurnOf(t);
            how = Go.Stay;
            way = -1;
            far = 0f;
            float best = 1e9f;
            for (int i = -1; i < Ways; i++)
            {
                float dx = i < 0 ? 0f : Wx[i] * Flee, dz = i < 0 ? 0f : Wz[i] * Flee, s = 0f;
                for (int m = 1; m <= 12; m++)
                {
                    Glide(ux, uz, dx, dz, m * Dt, out float gx, out float gz);
                    float tx = x + gx + vx * m * Dt, tz = z + gz + vz * m * Dt;
                    if (!Bears(k + m, tx, tz)) { s = 1e9f; break; }
                    float yet = Left(k + m, tx, tz);
                    if (yet < 1e8f) { s += m * Dt + yet; break; }
                    s += IsHit(k + m, tx, tz) ? Blow : 0f;
                    if (m == 12) s += 60f;
                }
                if (s < best) { best = s; how = i < 0 ? Go.Stay : Go.Run; way = i; }
            }
            int land = k + (int)Math.Round(Air / Dt);
            for (int i = 0; i < Ways; i++)
                for (float d = 1f; d < 2.1f; d += .25f)
                {
                    float tx = x + Wx[i] * d + vx * Air, tz = z + Wz[i] * d + vz * Air;
                    if (!Bears(land, tx, tz) || Barred(x, z, tx, tz)) continue;
                    float s = Down + 1f, yet = Left(k + (int)Math.Round(Down / Dt), tx, tz);
                    for (int m = k + 1; m <= land; m++) if (IsHit(m, x + (tx - x) * (m - k) / (land - k), z + (tz - z) * (m - k) / (land - k))) s += Blow;
                    s += Math.Min(yet, 60f);
                    if (s < best) { best = s; how = Go.Hop; way = i; far = d; }
                }
        }

        // Is there none within so many metres of its middle then?
        public bool Bare(double t, float x, float z, float r)
        {
            var p = At(Own(t));
            return !Floor(p, x, z, out _, out _) && !Floor(p, x + r, z, out _, out _) && !Floor(p, x - r, z, out _, out _) && !Floor(p, x, z + r, out _, out _) && !Floor(p, x, z - r, out _, out _);
        }

        public void Carry(double t, float x, float z, out float vx, out float vz) => Carry(At(Own(t)), x, z, out vx, out vz);

        // What to do now: the kind, and the way (all of it in its own frame). `last`: the way it went last (-1: none), kept while another is hardly
        // better; `wary`: s that somebody in the way is worth; `lane`: s that those in the way of a dive that way cost (null: nobody
        // is); ux, uz: how fast it goes on the floor by itself; `top`: how fast it can. The seconds that leaves.
        public float Next(double t, float x, float z, float ux, float uz, float top, Other[] others, int n, int last, float wary, Func<int, float> lane, out Go how, out int way, out float far)
        {
            const float H = .3f;
            float pace = Math.Min(Pace, top);
            var p = At(Own(t));
            Carry(p, x, z, out float vx, out float vz);
            int k = TurnOf(t), k1 = k + (int)Math.Round(H / Dt);
            how = Go.Stay;
            way = -1;
            far = 0f;
            Glide(ux, uz, 0f, 0f, H, out float gx, out float gz);
            gx += x + vx * H;
            gz += z + vz * H;
            float best = Left(k1, gx, gz) + H + Met(others, n, gx, gz, wary);
            for (int i = 0; i < Ways; i++)
            {
                Glide(ux, uz, Wx[i] * pace, Wz[i] * pace, H, out gx, out gz);
                float tx = x + vx * H + gx, tz = z + vz * H + gz;
                float s = Left(k1, tx, tz);
                if (s > 1e8f || !Stands(k + 1, x + (tx - x) * .5f, z + (tz - z) * .5f, Some)) continue;
                int off = last < 0 ? 0 : Math.Abs((i - last + Ways + Ways / 2) % Ways - Ways / 2);
                s += H + .02f + .015f * off + Met(others, n, tx, tz, wary);
                if (s >= best) continue;
                best = s;
                how = Go.Run;
                way = i;
            }
            for (int i = 0; i < Ways; i++)
            {
                if (Stands(k + 3, x + Wx[i] * .8f + vx * .3f, z + Wz[i] * .8f + vz * .3f)) continue;
                float along = ux * Wx[i] + uz * Wz[i];
                float s = Leap(k, x, z, vx, vz, Wx[i], Wz[i], along, top, true, out var h, out float f);
                if (s < best && h == Go.Throw && lane != null)
                {
                    s += lane(i);
                    float other = Leap(k, x, z, vx, vz, Wx[i], Wz[i], along, top, false, out var g, out float r);
                    if (other < s) { s = other; h = g; f = r; }
                }
                if (s >= best) continue;
                s += Met(others, n, x + Wx[i] * f + vx * Air, z + Wz[i] * f + vz * Air, wary * 2f);
                if (s >= best) continue;
                best = s;
                how = h;
                way = i;
                far = f;
            }
            return best;
        }

        // Where it is after so many seconds that goes so fast now, and wants to go so fast.
        static void Glide(float ux, float uz, float wx, float wz, float h, out float x, out float z)
        {
            float dx = ux - wx, dz = uz - wz, turn = Math.Min(h, (float)Math.Sqrt(dx * dx + dz * dz) / 11f) * .5f;
            x = wx * h + dx * turn;
            z = wz * h + dz * turn;
        }

        public static void Way(int way, out float x, out float z) { x = way < 0 ? 0f : Wx[way]; z = way < 0 ? 0f : Wz[way]; }

        static float Met(Other[] others, int n, float x, float z, float wary)
        {
            float sum = 0f;
            for (int i = 0; i < n; i++)
            {
                float dx = others[i].X - x, dz = others[i].Z - z, d2 = dx * dx + dz * dz;
                if (d2 < 1f) sum += (1f - (float)Math.Sqrt(d2)) * wary;
            }
            return sum;
        }

        // How long it may stay where it is and still be over as soon (s, up to `most`).
        public float Spare(double t, float x, float z, float most)
        {
            float now = Left(t, x, z), s = 0f;
            if (now > 1e8f) return 0f;
            for (; s < most; s += .2f)
            {
                Carry(t + s, x, z, out float vx, out float vz);
                x += vx * .2f;
                z += vz * .2f;
                if (Left(t + s + .2, x, z) + s + .2f > now + .12f) break;
            }
            return s;
        }
    }
}
