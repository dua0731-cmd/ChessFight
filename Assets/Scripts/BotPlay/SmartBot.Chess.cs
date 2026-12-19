using System.Collections.Generic;
using ChessFight.Network;
using ChessFight.ProtectKing;
using ChessFight.RagdollLab;
using UnityEngine;

namespace ChessFight.BotPlay
{
    // The royal library's giant chess board (GiantChessCourse, the study's last beat): an 8 x 8 board of 10 m squares on
    // which two giants replay a game. A piece fills its square (a body in the way); the square a flying piece will land on
    // lights red, then the squares the moved piece attacks light red and strike - whoever stands on one is thrown back
    // hard. A person crossing it watches the board: goes round the pieces, keeps off the red squares and runs off one that
    // lights under it. The bot reads the same plates the course shows (the red warning plates, the gold borders of the
    // squares a piece holds) and steers like that: of 16 ways, the one that goes on furthest with no piece in the next
    // 4.5 m and no red square ahead, and on a red square the one that leaves it soonest for a quiet square. Without this
    // the route walked straight down the board into the pieces (lib4, 12-18: no bot over the board in 100 s, 72 throws).
    public sealed partial class SmartBot
    {
        sealed class ChessBoard
        {
            public Transform Root;
            public float Tile;
            public readonly GameObject[] Red = new GameObject[64], Held = new GameObject[64];
        }

        static readonly List<ChessBoard> chessBoards = new List<ChessBoard>();
        static float chessBoardsAt = -999f;
        Vector3 chessWay = Vector3.forward;
        bool chessSprint;
        public int ChessFrames, ChessRedFrames, ChessWaits;

        static void FindChessBoards()
        {
            if (Time.time - chessBoardsAt < 2f && Time.time >= chessBoardsAt) return;
            chessBoardsAt = Time.time;
            chessBoards.Clear();
            foreach (var course in Object.FindObjectsByType<GiantChessCourse>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                // (the course makes, square by square from 0 to 63: the square, its red plate, its held border -
                // GiantChessCourse.Build; the plates are its own children, in that order)
                var b = new ChessBoard { Root = course.transform };
                int red = 0, held = 0;
                foreach (Transform t in course.transform)
                {
                    string n = t.name;
                    if ((n == "RlChessWarning (model)" || n == "Attack warning") && red < 64) b.Red[red++] = t.gameObject;
                    else if ((n == "RlChessOccupied (model)" || n == "Occupied square border") && held < 64) b.Held[held++] = t.gameObject;
                }
                if (red < 64 || held < 64) continue;
                // (square 0's plate stands at (-3.5, 7.5) squares, square 1's one square nearer: GiantChessCourse.SquareLocal)
                b.Tile = b.Red[0].transform.localPosition.z - b.Red[1].transform.localPosition.z;
                if (b.Tile < 1f) continue;
                chessBoards.Add(b);
            }
        }

        // The square under a point of the board's own space, or -1 (GiantChessCourse.BoardSquare).
        static int ChessSquare(ChessBoard b, Vector3 local)
        {
            int rank = Mathf.FloorToInt(local.x / b.Tile + 4), row = Mathf.FloorToInt(local.z / b.Tile);
            return rank >= 0 && rank < 8 && row >= 0 && row < 8 ? rank * 8 + 7 - row : -1;
        }

        // How far along d (board space) from p the square `here` ends, and the square just past that.
        static float ChessExit(ChessBoard b, Vector3 p, Vector3 d, int here, out int next)
        {
            float tile = b.Tile;
            int rank = here / 8, row = 7 - here % 8;
            float x0 = (rank - 4) * tile, x1 = x0 + tile, z0 = row * tile, z1 = z0 + tile;
            float tx = d.x > 1e-3f ? (x1 - p.x) / d.x : d.x < -1e-3f ? (x0 - p.x) / d.x : float.MaxValue;
            float tz = d.z > 1e-3f ? (z1 - p.z) / d.z : d.z < -1e-3f ? (z0 - p.z) / d.z : float.MaxValue;
            float exit = Mathf.Max(0f, Mathf.Min(tx, tz));
            next = ChessSquare(b, p + d * (exit + .6f));
            return exit;
        }

        // On a giant chess board: the input over it (true), else false (the route on).
        bool ChessStep(RagdollPawn pawn, out PawnInput input)
        {
            input = default;
            FindChessBoards();
            if (chessBoards.Count == 0) return false;
            var hips = pawn.Hips.position;
            foreach (var b in chessBoards)
            {
                if (b.Root == null) continue;
                Vector3 p = b.Root.InverseTransformPoint(hips);
                float tile = b.Tile, half = tile * 4f;
                if (p.z < -4f || p.z > tile * 8f + 2f || Mathf.Abs(p.x) > half + 2f || p.y < -3f || p.y > 6f) continue;
                p.y = 0f;
                int here = ChessSquare(b, p);
                bool hot = here >= 0 && b.Red[here].activeSelf;
                Vector3 bestWay = Vector3.forward;
                float bestScore = float.NegativeInfinity;
                for (int k = 0; k < 16; k++)
                {
                    var d = Quaternion.Euler(0f, k * 22.5f, 0f) * Vector3.forward;
                    float score = d.z * 2f + Vector3.Dot(d, chessWay) * .3f;
                    bool open = true;
                    for (float r = 1.5f; r <= 4.6f; r += 1.5f)
                    {
                        var f = p + d * r;
                        if (Mathf.Abs(f.x) > half - 1.2f) { open = false; break; }
                        int s = ChessSquare(b, f);
                        if (s < 0) continue;
                        if (b.Held[s].activeSelf) { open = false; break; }
                        if (s != here && b.Red[s].activeSelf) score -= 8f;
                    }
                    if (!open) continue;
                    if (hot)
                    {
                        float exit = ChessExit(b, p, d, here, out int next);
                        bool quiet = next < 0 || (!b.Red[next].activeSelf && !b.Held[next].activeSelf);
                        score += quiet ? 10f - exit * 2f : -4f;
                    }
                    if (score > bestScore) { bestScore = score; bestWay = d; }
                }
                // (nothing better than its quiet square: it waits for the red ahead to strike)
                bool wait = !hot && bestScore < -2f;
                float stamina = pawn.Stamina;
                if (chessSprint && stamina < .25f) chessSprint = false;
                else if (!chessSprint && stamina > .6f) chessSprint = true;
                chessWay = bestWay;
                var way = b.Root.TransformDirection(bestWay);
                way.y = 0f;
                way = way.sqrMagnitude > 1e-4f ? way.normalized : Flat(b.Root.forward).normalized;
                input.move = wait ? Vector3.zero : way;
                input.aim = way;
                input.sprint = !wait && (hot ? stamina > .02f : chessSprint);
                ChessFrames++;
                if (hot) ChessRedFrames++;
                if (wait) ChessWaits++;
                Intent = hot ? "빨간 칸에서 벗어나기" : wait ? "빨간 칸 앞에서 기다리기" : "체스판 건너기";
                return true;
            }
            return false;
        }
    }
}
