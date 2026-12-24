using System;
using System.Collections.Generic;
using UnityEngine;
using RC = ChessFight.Network.RoyalChapelRules;

namespace ChessFight.PawnRush
{
    // The shape of a wave of water (ChapelWave) at a moment, as the points and faces of one mesh in the section's frame (R1131 v7, 12-24,
    // "높은 파도로 바꿔"; v8, 12-25: water, no longer wax, and drawn see-through). Where the water is the Rules say (RoyalChapelRules.Stair);
    // what is only looks: the curl of its front, the drops, the foam (Tone.r: how much of a place is foam; Tone.a: how low it stands).
    //   the face     from the grating's side: up its curled front, over the crest, down its long back. Over a shell's hollow the water
    //                hangs in the air: there the face ends where it would dip under the hollow's roof (WaveRoof).
    //   the curtains that roof itself, a bow from each shell's rim down to the steps, seen by whoever sits under it.
    //   the rail     over the balustrade the water leans out, runs over and falls on the rim outside, where nobody is.
    //   the drops    thrown up where it breaks on a shell, and flecks off its lip.
    // Points lie a hand's width apart, but where the water ends is told to the pixel: Uv.z is how far inside the water a point is, and the
    // shader draws nothing where it falls below 0 (up to v6 such points sank under the steps, and the faces between a sunk point and its
    // neighbour stood up as orange spikes in the hollows: PITFALLS 177).
    public sealed class ChapelWaveSheet
    {
        // The front's outline, metres behind its foot and parts of the crest's height: hollow, with a lip that leans out over the steps.
        static readonly double[] CurlBehind = { 0, .07, .15, .21, .25, .26, .23, .15, .04, -.09, -.18, -.20, -.15, -.05, .08, .21, .35 };
        static readonly double[] CurlHigh = { 0, .06, .14, .24, .36, .49, .62, .74, .83, .885, .915, .94, .965, .985, .996, 1, 1 };
        // How much of each of these points is foam: the front's foot, and its lip and crest.
        static readonly double[] CurlFoam = { .95, .6, .28, .14, .10, .12, .22, .45, .8, 1, 1, 1, 1, 1, .92, .82, .72 };
        const int Ease = 5, Rest = 34, Across = 32, LeeRows = 9, LeeAcross = 16, RailAcross = 5, FallRows = 76, FallAcross = 6, Splash = 14, Flecks = 18;
        const double RowStep = .12, FallFrom = 1.9, FallTo = 17.0;
        const float Sunk = .16f;
        // So far before the middle of a shell's back the water before it ends: at the back one sees.
        public const double ShortOfShells = .03;
        // The balustrade's top, over which it runs.
        const double RailTop = RC.RailTall + .07;

        // The face's points lie first, in rows across the stair: CurlRows of its curled front, the rest behind the crest. The first Skirt
        // columns are its side towards the pool. Its faces come first too.
        public const int Skirt = 2, FaceColumns = Across + Skirt;
        public static int CurlRows => CurlBehind.Length;
        public static int FaceRows => CurlRows + Ease + Rest;
        public static int FaceFaces => (FaceRows - 1) * (FaceColumns - 1) * 2;
        public readonly Vector3[] At, Facing, Uv;
        public readonly Color32[] Tone;
        public readonly int[] Faces;

        struct Patch
        {
            public int First, Rows, Columns;
        }

        readonly Patch face, rail, fall;
        readonly Patch[] lees = new Patch[RC.ScallopCount];
        readonly int drops;                                   // the first drop's first point
        const int Drops = 2 * Splash + Flecks;                // (a shell's drops are down before the next but one is struck)
        readonly double[] feet = new double[FaceColumns], crests = new double[FaceColumns], sizes = new double[FaceColumns];
        readonly double[] curlLong;                           // how far along the outline each of its points lies, for a crest WaveTall high

        public ChapelWaveSheet()
        {
            int points = 0;
            var faces = new List<int>();
            Patch Lay(int rows, int columns)
            {
                var p = new Patch { First = points, Rows = rows, Columns = columns };
                for (int i = 0; i + 1 < rows; i++)
                    for (int k = 0; k + 1 < columns; k++)
                    {
                        int q = points + i * columns + k, u = q + columns;
                        faces.Add(q); faces.Add(u); faces.Add(u + 1); faces.Add(q); faces.Add(u + 1); faces.Add(q + 1);
                    }
                points += rows * columns;
                return p;
            }
            face = Lay(FaceRows, FaceColumns);
            rail = Lay(FaceRows, RailAcross);
            for (int k = 0; k < lees.Length; k++) lees[k] = Lay(LeeRows, LeeAcross);
            fall = Lay(FallRows, FallAcross);
            drops = points;
            for (int n = 0; n < Drops; n++, points += Round.Length)
                foreach (int k in RoundFaces) faces.Add(points + k);
            At = new Vector3[points];
            Facing = new Vector3[points];
            Uv = new Vector3[points];
            Tone = new Color32[points];
            Faces = faces.ToArray();
            curlLong = new double[CurlBehind.Length];
            for (int i = 1; i < curlLong.Length; i++)
            {
                double b = CurlBehind[i] - CurlBehind[i - 1], h = (CurlHigh[i] - CurlHigh[i - 1]) * RC.WaveTall;
                curlLong[i] = curlLong[i - 1] + Math.Sqrt(b * b + h * h);
            }
        }

        // The wave `since` seconds after it came down on the steps, the `number`th.
        public void Fill(double since, long number)
        {
            Face(since);
            for (int k = 0; k < lees.Length; k++) Lee(k, since);
            Falls(since, number);
            Spray(since, number);
        }

        // A drop: a ball, its top, DropRings rings of DropSides points and its foot.
        const int DropSides = 10, DropRings = 3;
        static readonly Vector3[] Round = Ball();
        static readonly int[] RoundFaces = BallFaces();

        static Vector3[] Ball()
        {
            var ball = new Vector3[DropSides * DropRings + 2];
            ball[0] = Vector3.up;
            ball[ball.Length - 1] = Vector3.down;
            for (int i = 0; i < DropRings; i++)
                for (int k = 0; k < DropSides; k++)
                {
                    double low = Math.PI * (i + 1) / (DropRings + 1), round = 2 * Math.PI * (k + i * .5) / DropSides;
                    ball[1 + i * DropSides + k] = new Vector3((float)(Math.Sin(low) * Math.Sin(round)), (float)Math.Cos(low), (float)(Math.Sin(low) * Math.Cos(round)));
                }
            return ball;
        }

        static int[] BallFaces()
        {
            var ball = new List<int>();
            int last = DropSides * DropRings + 1;
            for (int k = 0; k < DropSides; k++)
            {
                int next = (k + 1) % DropSides;
                ball.AddRange(new[] { 0, 1 + k, 1 + next, last, last - DropSides + next, last - DropSides + k });
                for (int i = 0; i + 1 < DropRings; i++)
                {
                    int up = 1 + i * DropSides, down = up + DropSides;
                    ball.AddRange(new[] { up + k, down + k, up + next, up + next, down + k, down + next });
                }
            }
            return ball.ToArray();
        }

        static double Hash(double n)
        {
            double x = Math.Sin(n * 12.9898 + 4.1) * 43758.5453;
            return x - Math.Floor(x);
        }

        static Vector3 Point(double sin, double cos, double r, double y) => new Vector3((float)(RC.FontX + r * sin), (float)y, (float)(RC.FontZ + r * cos));

        static Color32 Shown(double high, double foam) => new Color32((byte)(255 * RC.Clamp01(foam)), 255, 255, (byte)(255 - 255 * RC.Clamp01(high / RC.WaveTall)));

        // Behind the crest the foam thins out, and there is some again where the water runs out.
        static double Foam(double behind, double high) => Math.Max(.72 * RC.Clamp01(1 - (behind - .35) / 1.1) + .08, .55 * RC.Clamp01(1 - high / .5));

        // The normals of a patch from its points: whichever side one sees is lit as that side (the shader turns them).
        void Turn(Patch p, int from = 0)
        {
            for (int i = 0; i < p.Rows; i++)
                for (int k = from; k < p.Columns; k++)
                {
                    int q = p.First + i * p.Columns + k;
                    Vector3 row = At[i + 1 < p.Rows ? q + p.Columns : q] - At[i > 0 ? q - p.Columns : q], column = At[k + 1 < p.Columns ? q + 1 : q] - At[k > from ? q - 1 : q];
                    Facing[q] = Vector3.Cross(row, column).normalized;
                }
        }

        void Face(double since)
        {
            double front = RC.WaveFront(since), over = front + CurlBehind[CurlBehind.Length - 1], rest = Math.Floor((over + RC.WaveBow + RC.WaveHeld) / RowStep + 1) * RowStep, crestLong = curlLong[curlLong.Length - 1];
            int curl = CurlBehind.Length;
            double wallAtFront = RC.WallAt(RC.StairAngle(front));
            // Where along the stair the front stands and the crest behind it, in each column, and how high that is, by the crest's full height.
            for (int k = 1; k < face.Columns; k++)
            {
                feet[k] = Place(front, 0, k, wallAtFront, out double r, out double wall);
                crests[k] = Place(front, CurlBehind[curl - 1], k, wallAtFront, out _, out _);
                sizes[k] = RC.Clamp01(RC.WaveCrest(feet[k] + .2, r, wall) / RC.WaveTall);
            }
            for (int i = 0; i < face.Rows; i++)
            {
                bool fixed1 = i >= curl + Ease;
                int row = fixed1 ? (int)Math.Round(rest / RowStep) + i - curl - Ease - StillFrom : 0;
                for (int k = 1; k < face.Columns; k++)
                {
                    int q = face.First + i * face.Columns + k, column = Math.Max(0, k - Skirt);
                    double share, along, foam;
                    Spot at;
                    if (fixed1)
                    {
                        at = still[row * Across + column];
                        double behind = RC.WaveBehind(at.S - front, at.Bowed, at.Held);
                        share = RC.WaveShare(behind);
                        along = crestLong + at.S - front - CurlBehind[curl - 1];
                        foam = Foam(behind, share * at.Crest);
                    }
                    else
                    {
                        // The curl is as large as the crest is high there, its lip longer and shorter along it.
                        double foot = feet[k], size = sizes[k], near = RC.StairIn + .02 + (wallAtFront - RC.StairIn - .02) * column / (Across - 1.0);
                        int c = Math.Min(i, curl - 1);
                        double behind = CurlBehind[c];
                        if (behind < .05 && c > 6) behind = .05 + (behind - .05) * (.75 + .45 * Math.Sin(near * 2.3 + since * 1.7) + .3 * Math.Sin(near * 5.9 - since * 4.1));
                        double s = foot + behind * (behind > 0 ? (crests[k] - foot) / CurlBehind[curl - 1] : .3 + .7 * size);
                        share = CurlHigh[c];
                        foam = CurlFoam[c];
                        along = curlLong[c] * size;
                        if (i >= curl) s += (rest - s) * (i - curl + 1) / (Ease + 1.0);
                        at = new Spot(s, column);
                        if (i >= curl)
                        {
                            double after = RC.WaveBehind(s - front, at.Bowed, at.Held);
                            share = RC.WaveShare(after);
                            along = crestLong * size + s - foot - CurlBehind[c];
                            foam = Foam(after, share * at.Crest);
                        }
                    }
                    double high = share * at.Crest * (share > .6 ? 1 + (share - .6) * at.Wobble : 1);
                    At[q] = new Vector3(at.X, (float)(at.Floor + high), at.Z);
                    Uv[q] = new Vector3((float)at.R, (float)along, (float)at.Inside(high));
                    Tone[q] = Shown(high, foam);
                }
            }
            Turn(face, 1);
            // Its side towards the pool: a skirt down to the steps, seen between the balusters, and over the rail what leans out.
            for (int i = 0; i < face.Rows; i++)
            {
                int foot = face.First + i * face.Columns, head = foot + 1;
                Vector3 top = At[head];
                double px = top.x - RC.FontX, pz = top.z - RC.FontZ, r = Math.Sqrt(px * px + pz * pz), sin = px / r, cos = pz / r, floor = RC.StairY(Math.Atan2(sin, cos) * RC.Rad), high = top.y - floor;
                At[foot] = new Vector3(top.x, (float)floor - Sunk, top.z);
                Uv[foot] = new Vector3(Uv[head].x - (float)high - Sunk, Uv[head].y, Uv[head].z);
                Tone[foot] = Shown(0, .3);
                Facing[foot] = Facing[head] = new Vector3((float)-sin, 0f, (float)-cos);
                double out1 = Math.Max(0, high - RailTop);
                for (int j = 0; j < rail.Columns; j++)
                {
                    int q = rail.First + i * rail.Columns + j;
                    double part = j / (rail.Columns - 1.0);       // from the rail's outer edge up to the face's own
                    At[q] = Point(sin, cos, r - .34 * Math.Pow(1 - part, .6), floor + RailTop - .04 + (out1 + .04) * Math.Pow(part, .6));
                    Uv[q] = new Vector3((float)(r - (1 - part) * (.34 + out1)), Uv[head].y, (float)Math.Min(Uv[head].z, high - RailTop - .02));
                    Tone[q] = Shown(high * part, .75);
                }
            }
            Turn(rail);
        }

        // WavePlace in a column of the face, its place across the stair by the wall where it comes out (the wall comes and goes in the room's
        // corners).
        static double Place(double front, double behind, int k, double wallAtFront, out double r, out double wall)
        {
            double part = Math.Max(0, k - Skirt) / (Across - 1.0), s = front;
            wall = wallAtFront;
            r = 0;
            for (int turn = 0; turn < 2; turn++)
            {
                if (turn > 0) wall = RC.WallAt(RC.StairAngle(s));
                r = RC.StairIn + .02 + (wall - RC.StairIn - .02) * part;
                s = RC.WavePlace(front, behind, r, wall);
            }
            return s;
        }

        // What there is to know of a place of the face but for the time: `column` of Across across the stair, S up it. Behind its crest the
        // face's rows lie on fixed places of the stair, so theirs are worked out once.
        struct Spot
        {
            public double S, R, Floor, Crest, Wobble, Bowed, Held;
            public float X, Z;
            bool shell;
            double before, lean, rim, roof;

            public Spot(double s, int column)
            {
                double a = RC.StairAngle(s), wall = RC.WallAt(a);
                S = s;
                R = RC.StairIn + .02 + (wall - RC.StairIn - .02) * column / (Across - 1.0);
                Floor = RC.StairY(a);
                Crest = RC.WaveCrest(s, R, wall);
                Wobble = .07 * Math.Sin(R * 3.1 + s * 1.3) + .05 * Math.Sin(R * 7.3 - s * 2.1);
                Bowed = RC.WaveBowed(R, wall);
                Held = RC.WaveHeldUp(s, R);
                X = (float)(RC.FontX + R * RC.Sin(a));
                Z = (float)(RC.FontZ + R * RC.Cos(a));
                shell = false;
                before = lean = rim = roof = 0;
                int over = (int)Math.Floor(s / RC.ScallopGap);
                for (int k = over; k >= Math.Max(0, over - 1) && !shell; k--)
                {
                    if (k >= RC.ScallopCount) continue;
                    RC.ByScallop(k, s, R, out double c, out double d);
                    if (c > RC.ScallopHalf || d > 1.2) continue;
                    shell = true;
                    double slant = RC.ScallopSlant(c), cup = RC.ScallopCup(c);
                    RC.ScallopRim(c, out rim, out _);
                    before = (cup - d) / slant - ShortOfShells;
                    lean = RC.ScallopLean / slant;
                    roof = d > cup ? RC.WaveRoof(s, R) : rim;
                }
            }

            // How far inside the water a point here is, `high` over the steps: over them, before a shell's back or over its hollow's roof. None
            // is told deeper than Deep in or out, and what is past the back counts at once as well out: so the face ends about half way
            // between a point in the water and its neighbour in the hollow, and never far inside that.
            const double Deep = .2;
            public double Inside(double high)
            {
                double inside = Math.Min(Deep, high - .015);
                if (!shell) return inside;
                double leans = Math.Max(0, Math.Min(high, rim) - RC.ScallopLeans), way = before + lean * leans * leans;
                return Math.Min(inside, way > 0 ? way : Math.Max(Math.Max(-Deep, way * 4), high - roof));
            }
        }

        const int StillFrom = -30, StillRows = 230;
        static readonly Spot[] still = Still();

        static Spot[] Still()
        {
            var all = new Spot[StillRows * Across];
            for (int i = 0; i < StillRows; i++)
                for (int k = 0; k < Across; k++) all[i * Across + k] = new Spot((StillFrom + i) * RowStep, k);
            return all;
        }

        // Under the water over shell k's hollow, as far as there is any over it.
        void Lee(int k, double since)
        {
            var p = lees[k];
            double front = RC.WaveFront(since), middle = RC.ScallopS(k);
            bool idle = front > middle + RC.ScallopBack + .2 || front < middle - 1.4 - RC.WaveFilm;
            for (int j = 0; j < p.Columns; j++)
            {
                double c = -RC.ScallopHalf - .07 + (2 * RC.ScallopHalf + .09) * j / (p.Columns - 1), up = 0, lip = 0, foot = 0;
                if (!idle)
                {
                    RC.ScallopRim(c, out up, out lip);
                    foot = RC.LeeFoot(c);
                }
                for (int i = 0; i < p.Rows; i++)
                {
                    int q = p.First + i * p.Columns + j;
                    if (idle) { Nowhere(q); continue; }
                    double u = i / (p.Rows - 1.0), roof = up * (1 - u * u);
                    RC.FromScallop(k, c, lip + (foot - lip) * u, out double s, out double r);
                    double a = RC.StairAngle(s);
                    At[q] = Point(RC.Sin(a), RC.Cos(a), r, RC.StairY(a) + roof);
                    Uv[q] = new Vector3((float)c, (float)(u * 1.6), (float)(RC.WaveHeight(since, s, r) - roof - .01));
                    Tone[q] = Shown(.45 * RC.WaveTall * (1 - u), .25 + .55 * u * u);
                }
            }
            if (!idle) Turn(p);
        }

        // A point that is not there: with its like it makes faces without a size, and the shader leaves them out besides.
        void Nowhere(int q)
        {
            At[q] = new Vector3((float)RC.FontX, -1f, (float)(RC.FontZ + RC.StairMid));
            Uv[q] = new Vector3(0f, 0f, -1f);
            Facing[q] = Vector3.up;
            Tone[q] = new Color32(255, 255, 255, 255);
        }

        // How far the water has fallen `t` seconds after it left the rail.
        static double Fallen(double t) => t <= 0 ? 0 : .9 * t + 4.9 * t * t;

        // What runs over the balustrade: at each place, as long as the wave stands over the rail there, it pours; then it falls off, in tongues.
        void Falls(double since, long number)
        {
            double front = RC.WaveFront(since);
            for (int i = 0; i < fall.Rows; i++)
            {
                double s = FallFrom + (FallTo - FallFrom) * i / (fall.Rows - 1), a = RC.StairAngle(s), sin = RC.Sin(a), cos = RC.Cos(a), r = RC.StairIn + .02, behind = s - front - RC.WaveBow;
                double crest = RC.WaveCrest(s, r, RC.WallAt(a)), need = crest > 0 ? (RailTop + .1) / crest : 1, floor = RC.StairY(a), room = floor + RailTop - RC.RimY + .05;
                double head = 0, tail = 0;
                if (behind > .25 && need < .97)
                {
                    const double low = RC.WaveTail / RC.WaveTall;
                    double till = RC.WaveRise + (RC.WaveLong - RC.WaveRise) * (1 - Math.Pow((need - low) / (1 - low), 1 / RC.WaveBack));
                    head = Fallen((behind - .25) / RC.WaveSpeed);
                    tail = Fallen((behind - till) / RC.WaveSpeed);
                }
                double tongue = .5 + .28 * Math.Sin(s * 6.7 + number * 1.9) + .22 * Math.Sin(s * 10.3 - number);
                for (int j = 0; j < fall.Columns; j++)
                {
                    int q = fall.First + i * fall.Columns + j;
                    double part = j / (fall.Columns - 1.0), far = tail + (head * (.65 + .35 * tongue) - tail) * part;
                    bool there = head > .02 && tail < room && far >= tail;
                    far = Math.Min(room, Math.Max(0, far));
                    At[q] = Point(sin, cos, r - .33 - .22 * Math.Sqrt(far), floor + RailTop - .02 - far);
                    Uv[q] = new Vector3((float)s, (float)(-far * 1.4), there ? (float)(.35 + .65 * tongue - .30 * far - (part > .99 ? .3 : 0)) : -1f);
                    Tone[q] = Shown(.35 * RC.WaveTall * (1 - part), .55 + .4 * part);
                }
            }
            Turn(fall);
        }

        void Spray(double since, long number)
        {
            int n = 0;
            for (int slot = 0; slot < 2; slot++)
            {
                // The shell of this slot that was struck last.
                int k = -1;
                double t = -1;
                for (int j = slot; j < RC.ScallopCount; j += 2)
                {
                    double after = since - (RC.WaveS0 - RC.ScallopS(j) - RC.ScallopBack) / RC.WaveSpeed - .02;
                    if (after > 0 && (k < 0 || after < t)) { k = j; t = after; }
                }
                for (int i = 0; i < Splash; i++, n++)
                {
                    double id = n + k * 57 + (number % 97) * 131, life = .38 + .3 * Hash(id + .1), c = (Hash(id + .2) * 2 - 1) * .85;
                    if (k < 0 || t >= life) { Drop(n, 0, 0, 0, 0); continue; }
                    double up = 1.6 + 2.4 * Hash(id + .3) * (1 - .5 * Math.Abs(c)), down = 3.5 + 3.5 * Hash(id + .4), aside = 1.6 * (Hash(id + .5) - .5) + c;
                    RC.FromScallop(k, c + aside * t, RC.ScallopCup(c) + down * t, out double s, out double r);
                    double a = RC.StairAngle(s), from = RC.StairY(RC.StairAngle(RC.ScallopS(k) - RC.ScallopCup(c))) + .97 * RC.WaveCrest(RC.ScallopS(k) - RC.ScallopCup(c), RC.ScallopR(k), RC.WallAt(a));
                    Drop(n, a, Math.Min(r, RC.WallAt(a) - .15), from + up * t - 4.9 * t * t, (.035 + .055 * Hash(id + .6)) * Math.Min(1, (life - t) * 5));
                }
            }
            double front = RC.WaveFront(since);
            for (int i = 0; i < Flecks; i++, n++)
            {
                double beat = since * (1.7 + .8 * Hash(i + .7)) + Hash(i + .8), t = beat - Math.Floor(beat), id = i * 7 + Math.Floor(beat) * 31 + (number % 97) * 13;
                double a0 = RC.StairAngle(front), wall = RC.WallAt(a0), r = RC.StairIn + .3 + (wall - RC.StairIn - .6) * Hash(id + .1), s = RC.WavePlace(front, 0, r, wall) - .1 - (.3 + .6 * Hash(id + .2)) * t;
                double crest = RC.WaveCrest(s, r, wall);
                if (crest < 1 || s > RC.WaveS0 - .5) { Drop(n, 0, 0, 0, 0); continue; }
                double a = RC.StairAngle(s);
                Drop(n, a, r, RC.StairY(a) + crest * .93 + (.8 + 1.4 * Hash(id + .3)) * t - 2.6 * t * t, (.025 + .035 * Hash(id + .4)) * Math.Min(1, Math.Min(t, 1 - t) * 6));
            }
        }

        // Drop n, `size` round (0: not there).
        void Drop(int n, double a, double r, double y, double size)
        {
            int q = drops + n * Round.Length;
            if (size <= 0)
            {
                for (int k = 0; k < Round.Length; k++) Nowhere(q + k);
                return;
            }
            var at = Point(RC.Sin(a), RC.Cos(a), r, y);
            float big = (float)size;
            for (int k = 0; k < Round.Length; k++)
            {
                var way = Round[k];
                At[q + k] = at + new Vector3(way.x, way.y * 1.2f, way.z) * big;
                Facing[q + k] = way;
                Uv[q + k] = new Vector3(n * .37f + way.x * big, way.y * big, 1f);
                Tone[q + k] = Shown(.62 * RC.WaveTall, .85);
            }
        }
    }
}
