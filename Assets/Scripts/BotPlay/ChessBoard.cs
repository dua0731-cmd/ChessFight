using System.Collections.Generic;
using ChessFight.RagdollLab;
using UnityEngine;

namespace ChessFight.BotPlay
{
    // The royal library's giant chess board, as whoever crosses it sees it (R1152, 12-25; SmartBot.Chess.cs goes over it): 8 x 8
    // squares of 10 m on which two giants replay a game, a move every 2.1 s. A piece fills its whole square like a wall. The
    // square a flying piece comes down on lights red for .6 s, then the squares the moved piece attacks light for a second and
    // strike: whoever is on one is thrown back hard.
    // So the board is a maze that changes with every move, and at a quarter of all moves of the forty games there is no way
    // across at all, for up to 97 s on end (their lists replayed, 12-25). Bots that looked 4.5 m ahead ran into a pocket of three
    // pieces: five of twelve stood in it for one to two minutes, seventy seconds of them with a way open round the outside. A
    // person looks over the whole board first. That is made here once for all of them, each time a piece goes up or comes down:
    // from every place, how far it is to the far edge and which way - through the piece that is least in the way if there is none.
    // And whoever knows chess reads off the piece in the air where it is going to strike, .6 s before those squares light.
    sealed class ChessBoard
    {
        public readonly Transform Root;
        public readonly float Tile;
        readonly GameObject[] red = new GameObject[64], held = new GameObject[64];

        // ------------------------------------------------------------------ the boards there are

        static readonly List<ChessBoard> boards = new List<ChessBoard>();
        static float boardsAt = -999f;

        public static List<ChessBoard> All
        {
            get
            {
                if (Time.time - boardsAt < 2f && Time.time >= boardsAt) return boards;
                boardsAt = Time.time;
                var were = new List<ChessBoard>(boards);
                boards.Clear();
                foreach (var course in Object.FindObjectsByType<GiantChessCourse>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                {
                    var b = were.Find(o => o.Root == course.transform && o.red[0] != null) ?? Of(course.transform);
                    if (b != null) boards.Add(b);
                }
                return boards;
            }
        }

        // (the course makes, square by square from 0 to 63: the square, its red plate, its held border - GiantChessCourse.Build;
        // the plates are its own children, in that order)
        static ChessBoard Of(Transform course)
        {
            var reds = new List<GameObject>();
            var helds = new List<GameObject>();
            foreach (Transform t in course)
            {
                string n = t.name;
                if ((n == "RlChessWarning (model)" || n == "Attack warning") && reds.Count < 64) reds.Add(t.gameObject);
                else if ((n == "RlChessOccupied (model)" || n == "Occupied square border") && helds.Count < 64) helds.Add(t.gameObject);
            }
            if (reds.Count < 64 || helds.Count < 64) return null;
            // (square 0's plate stands at (-3.5, 7.5) squares, square 1's one square nearer: GiantChessCourse.SquareLocal)
            float tile = reds[0].transform.localPosition.z - reds[1].transform.localPosition.z;
            if (tile < 1f) return null;
            var b = new ChessBoard(course, tile);
            reds.CopyTo(b.red);
            helds.CopyTo(b.held);
            return b;
        }

        ChessBoard(Transform root, float tile)
        {
            Root = root;
            Tile = tile;
            cell = tile / Fine;
            half = tile * 4f;
        }

        // ------------------------------------------------------------------ what it shows now

        int frame = -1;
        ulong lit, pieces, landing, foreseen;         // (landing: lit because a piece is on its way down there; foreseen: what it is going to strike then)
        double litAt, struckAt = double.NegativeInfinity;
        float strikes = 1f, lands = .6f;              // s from lighting up to the strike or the landing, as last seen
        const float Blow = .1f;                       // s the squares stay lit after it

        public void Look(double t)
        {
            if (frame == Time.frameCount) return;
            frame = Time.frameCount;
            ulong nowLit = 0, nowHeld = 0;
            for (int s = 0; s < 64; s++)
            {
                if (red[s].activeSelf) nowLit |= 1UL << s;
                if (held[s].activeSelf) nowHeld |= 1UL << s;
            }
            if (nowLit != lit)
            {
                float was = (float)(t - litAt);
                if (landing != 0) { if (was > .1f && was < 3f) lands = was; }
                else if (lit != 0 && was > .3f && was < 2.5f) { strikes = was - Blow; struckAt = t - Blow; }
                landing = nowLit != 0 && (pieces & ~nowHeld) != 0 ? nowLit : 0;
                foreseen = landing != 0 ? Foresee(pieces & ~nowHeld, landing, nowHeld) : 0;
                lit = nowLit;
                litAt = t;
            }
            pieces = nowHeld;
            Map();
        }

        static bool In(ulong squares, int s) => s >= 0 && (squares & (1UL << s)) != 0;

        // The squares nobody should be on when it comes, as far as one can tell now: where a piece comes down, what lights red, and
        // for one who knows chess what the piece in the air will strike. `eye`: s till he has seen it.
        public ulong Doomed(bool knows, float eye, double t)
        {
            float since = (float)(t - litAt);
            if (landing != 0) return since < eye ? 0 : landing | (knows ? foreseen : 0);
            if (since < eye && !knows) return 0;      // (who knows had seen it coming)
            return since < strikes || since > strikes + Blow + .05f ? lit : 0;
        }

        // Seconds till one of those is struck. (What stays lit longer than a strike takes is where a new game's pieces will stand:
        // nobody knows when.)
        public float Left(int s, double t)
        {
            float since = (float)(t - litAt);
            if (landing != 0) return Mathf.Max(0f, lands - since) + (In(landing, s) ? 0f : strikes);
            return since < strikes ? strikes - since : since < strikes + Blow + .05f ? 0f : .4f;
        }

        // Seconds till the next strike he can tell now (0: none).
        public float Next(bool knows, float eye, double t)
        {
            float since = (float)(t - litAt);
            if (landing != 0) return knows && since >= eye ? Mathf.Max(0f, lands - since) + strikes : 0f;
            return lit != 0 && since < strikes && (knows || since >= eye) ? strikes - since : 0f;
        }

        // Seconds since the last one; and nothing has moved for a while (before the game, and between two of them).
        public float Since(double t) => (float)(t - struckAt);
        public bool Calm(double t) => lit == 0 && t - struckAt > 2.5;

        // ------------------------------------------------------------------ what a flying piece will strike

        static readonly string[] Kinds = { "Pawn", "Rook", "Knight", "Bishop", "Queen", "King" };   // (GiantChessCourse.BuildPiece)
        static readonly int[] Straight = { 1, 0, -1, 0, 0, 1, 0, -1 }, Slanted = { 1, 1, 1, -1, -1, 1, -1, -1 },
            Leaps = { 1, 2, 2, 1, -1, 2, -2, 1, 1, -2, 2, -1, -1, -2, -2, -1 };

        // The squares it attacks from where it comes down, up to the first piece each way (so in each of the 3764 moves of the
        // forty games). `gone`: where it stood; square = 8 x rank + line.
        ulong Foresee(ulong gone, ulong down, ulong stay)
        {
            int from = -1, to = -1;
            for (int s = 0; s < 64; s++)
            {
                if (In(gone, s)) from = s;
                if (In(down, s) && (to < 0 || s % 8 == 2 || s % 8 == 6)) to = s;   // (castling lights two: the king's is on the c or the g line)
            }
            if (from < 0 || to < 0) return 0;
            string kind = null;
            float least = float.MaxValue;
            var was = new Vector3((from / 8 - 3.5f) * Tile, 0f, (7 - from % 8 + .5f) * Tile);
            foreach (Transform t in Root)
            {
                var p = t.localPosition;
                float far = p.y > .2f ? -1f : (p - was).sqrMagnitude;
                if (far >= least || System.Array.IndexOf(Kinds, t.name) < 0) continue;
                least = far;
                kind = t.name;
            }
            if (kind == "Pawn" && (to / 8 == 0 || to / 8 == 7)) kind = "Queen";
            switch (kind)
            {
                case "Pawn": return To(to, to / 8 > from / 8 ? 1 : -1, 1) | To(to, to / 8 > from / 8 ? 1 : -1, -1);
                case "Knight": return Lines(to, Leaps, stay, true);
                case "King": return Lines(to, Straight, stay, true) | Lines(to, Slanted, stay, true);
                case "Rook": return Lines(to, Straight, stay, false);
                case "Bishop": return Lines(to, Slanted, stay, false);
                case "Queen": return Lines(to, Straight, stay, false) | Lines(to, Slanted, stay, false);
                default: return 0;
            }
        }

        static ulong To(int s, int ranks, int lines)
        {
            int r = s / 8 + ranks, l = s % 8 + lines;
            return r < 0 || r > 7 || l < 0 || l > 7 ? 0 : 1UL << (r * 8 + l);
        }

        static ulong Lines(int s, int[] ways, ulong stay, bool once)
        {
            ulong all = 0;
            for (int k = 0; k < ways.Length; k += 2)
                for (int n = 1; n < 8; n++)
                {
                    ulong at = To(s, ways[k] * n, ways[k + 1] * n);
                    all |= at;
                    if (at == 0 || once || (stay & at) != 0) break;
                }
            return all;
        }

        bool Taken(int s) => s >= 0 && ((pieces | landing) & (1UL << s)) != 0;

        // ------------------------------------------------------------------ places

        const int Fine = 5, Side = 8 * Fine, Places = Side * Side;   // places along a square's side, along the board's
        readonly float cell, half;

        // On the board or just before it (board space).
        public bool Holds(Vector3 p) => p.z > -4f && p.z < Tile * 8f + 2f && Mathf.Abs(p.x) < half + 2f && p.y > -3f && p.y < 6f;

        // The square under a place, or -1 (GiantChessCourse.BoardSquare).
        public int Square(Vector3 p)
        {
            int rank = Mathf.FloorToInt(p.x / Tile + 4), row = Mathf.FloorToInt(p.z / Tile);
            return rank >= 0 && rank < 8 && row >= 0 && row < 8 ? rank * 8 + 7 - row : -1;
        }

        int PlaceAt(Vector3 p) =>
            Mathf.Clamp(Mathf.FloorToInt(p.z / cell), 0, Side - 1) * Side + Mathf.Clamp(Mathf.FloorToInt((p.x + half) / cell), 0, Side - 1);

        Vector3 Middle(int c) => new Vector3((c % Side + .5f) * cell - half, 0f, (c / Side + .5f) * cell);

        bool Wall(int c) => Taken(c % Side / Fine * 8 + 7 - c / Side / Fine);

        // ------------------------------------------------------------------ the way across

        const float Through = 25f;                    // what a metre through a piece's square counts for
        const float AtSide = 2f;                      // and one along the board's own sides, where it ends
        const float OutWide = 6f, OutOn = 15f;        // beyond the far edge the way goes on in the middle, so far to either side and on
        readonly float[] toGo = new float[Places];    // m
        readonly short[] next = new short[Places];
        readonly bool[] shut = new bool[Places];      // no way from there but through a piece
        ulong mappedFor;
        bool mapped;
        static readonly List<KeyValuePair<float, int>> heap = new List<KeyValuePair<float, int>>();

        void Map()
        {
            ulong walls = pieces | landing;
            if (mapped && walls == mappedFor) return;
            mapped = true;
            mappedFor = walls;
            for (int c = 0; c < Places; c++) { toGo[c] = float.MaxValue; next[c] = -1; shut[c] = false; }
            heap.Clear();
            for (int c = Places - Side; c < Places; c++)
            {
                float aside = Mathf.Max(0f, Mathf.Abs(Middle(c).x) - OutWide);
                shut[c] = Wall(c);
                toGo[c] = Mathf.Sqrt(aside * aside + OutOn * OutOn) + (shut[c] ? Through * cell : 0f);
                Push(toGo[c], c);
            }
            while (heap.Count > 0)
            {
                var top = Pop();
                int c = top.Value, x = c % Side, z = c / Side;
                if (top.Key > toGo[c]) continue;
                bool own = Wall(c);
                for (int dz = -1; dz <= 1; dz++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        int nx = x + dx, nz = z + dz;
                        if (dx == 0 && dz == 0 || nx < 0 || nz < 0 || nx >= Side || nz >= Side) continue;
                        int n = nz * Side + nx;
                        bool wall = own || Wall(n), across = dx != 0 && dz != 0;
                        if (across && (wall || Wall(z * Side + nx) || Wall(nz * Side + x))) continue;
                        float far = toGo[c] + cell * (across ? 1.4142f : 1f) * (wall ? Through : nx == 0 || nx == Side - 1 ? AtSide : 1f);
                        if (far >= toGo[n]) continue;
                        toGo[n] = far;
                        next[n] = (short)c;
                        shut[n] = shut[c] || wall;
                        Push(far, n);
                    }
            }
        }

        static void Push(float key, int value)
        {
            heap.Add(new KeyValuePair<float, int>(key, value));
            int i = heap.Count - 1;
            while (i > 0)
            {
                int up = (i - 1) / 2;
                if (heap[up].Key <= heap[i].Key) break;
                (heap[up], heap[i]) = (heap[i], heap[up]);
                i = up;
            }
        }

        static KeyValuePair<float, int> Pop()
        {
            var top = heap[0];
            int last = heap.Count - 1;
            heap[0] = heap[last];
            heap.RemoveAt(last);
            for (int i = 0; ;)
            {
                int a = 2 * i + 1, b = a + 1, least = i;
                if (a < last && heap[a].Key < heap[least].Key) least = a;
                if (b < last && heap[b].Key < heap[least].Key) least = b;
                if (least == i) return top;
                (heap[least], heap[i]) = (heap[i], heap[least]);
                i = least;
            }
        }

        // Metres to go from there.
        public float ToGo(Vector3 p) => toGo[PlaceAt(p)];

        // Where to make for: the furthest place of the way on that is straight ahead, or, with no way, the place to wait before
        // the piece that is least in the way (closed).
        public Vector3 Aim(Vector3 p, out bool closed)
        {
            int c = Beside(PlaceAt(p));
            closed = shut[c];
            var best = Middle(c);
            int before = c, missed = 0;
            for (int at = c, n = 0; n < Side; n++)
            {
                int on = next[at];
                if (on >= 0 && Wall(on)) return closed && best == Middle(at) ? Middle(before) : best;
                var to = on >= 0 ? Middle(on) : Middle(at) + Vector3.forward * 4f;
                if (Sees(p, to)) { best = to; missed = 0; }
                else if (++missed > 4) break;
                if (on < 0) break;
                before = at;
                at = on;
            }
            return best;
        }

        // (its own place, or the nearest free one of one that a piece has just taken)
        int Beside(int c)
        {
            if (!Wall(c)) return c;
            int best = c;
            float least = float.MaxValue;
            for (int dz = -Fine; dz <= Fine; dz++)
                for (int dx = -Fine; dx <= Fine; dx++)
                {
                    int x = c % Side + dx, z = c / Side + dz;
                    if (x < 0 || z < 0 || x >= Side || z >= Side || Wall(z * Side + x)) continue;
                    float far = Mathf.Sqrt(dx * dx + dz * dz) * cell * 4f + toGo[z * Side + x];
                    if (far >= least) continue;
                    least = far;
                    best = z * Side + x;
                }
            return best;
        }

        const float Body = .5f;                       // m a body keeps off a piece's square

        // Does a body get by the pieces, straight from one place to the other?
        bool Sees(Vector3 a, Vector3 b)
        {
            var way = b - a;
            float far = way.magnitude;
            for (float d = .4f; d < far; d += .4f) if (Blocked(a + way * (d / far), Mathf.Min(Body, .1f + d * .4f))) return false;
            return !Blocked(b, Body);
        }

        bool Blocked(Vector3 p, float r) => Blocked(p, r, pieces | landing);

        bool Blocked(Vector3 p, float r, ulong walls)
        {
            for (int k = 0; k < 4; k++)
            {
                int s = Square(new Vector3(p.x + (k % 2 == 0 ? r : -r), 0f, p.z + (k < 2 ? r : -r)));
                if (s >= 0 && (walls & (1UL << s)) != 0) return true;
            }
            return Mathf.Abs(p.x) > half - .6f;
        }

        // ------------------------------------------------------------------ the red squares

        // Is a place on one of those squares?
        public bool On(ulong red, Vector3 p) => In(red, Square(p));

        // Metres that way to the first of those squares, itself on none (`most`: none so near).
        public float ToRed(ulong red, Vector3 p, Vector3 way, float most)
        {
            for (float d = .25f; d < most; d += .25f) if (On(red, p + way * d)) return d;
            return most;
        }

        // Metres that way till it is off them, from one or on over them (infinite: a piece or the side is before that).
        public float OffRed(ulong red, Vector3 p, Vector3 way, float from)
        {
            for (float d = from; d < from + 16f; d += .25f)
            {
                var f = p + way * d;
                if (Blocked(f, Mathf.Min(Body, .1f + d * .4f), pieces)) return float.PositiveInfinity;
                if (!On(red, f)) return d;
            }
            return float.PositiveInfinity;
        }

        // Metres that way free of pieces and of those squares.
        public float Free(ulong red, Vector3 p, Vector3 way, float most)
        {
            for (float d = .25f; d <= most; d += .25f)
            {
                var f = p + way * d;
                if (Blocked(f, Mathf.Min(Body, .1f + d * .4f)) || On(red, f)) return d - .25f;
            }
            return most;
        }

        // Does a body thrown that way over `far` metres get by the pieces?
        public bool Clear(Vector3 p, Vector3 way, float far) => Sees(p, p + way * far);
    }
}
