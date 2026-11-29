using System.Collections.Generic;
using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.PawnRush
{
<<<<<<< HEAD
    // B, laying the plank bridge: a 10 m chasm across the station (u 6..16) and ten 2.5 x 2 m planks
    // to lay in two columns of five rows (v -2.5..2.5), nearest row first. Stand at a plank pile
    // (u 3, v +-8, five each) for 1 s to pick one up; stand at the end of the bridge so far for
    // 1.5 s to lay it. A carrier that is knocked over, falls or respawns drops it, and the plank is
    // back on its pile 5 s later. At most four of a team carry at once. Laid planks stay.
    //
    // Carried planks are pictures over the carrier's head, laid ones fixed boxes: no physics props
    // (mini-game spec: at most ten moving props per game, and twenty planks a plaza would be more).
    //
    // Online (R126): the block carries who is carrying (their roster seats), so every PC draws the plank
    // over the carrier's head - before R126 only the host saw them, and on every other screen the pawns
    // walked from the pile to the bridge empty-handed.
    public sealed class MgPlanks : MiniGameBase, IProgressCount
    {
        public const int Rows = 5, Columns = 2, PerPile = 5;
        public const float PickSeconds = 1f, LaySeconds = 1.5f, ReturnSeconds = 5f;
        public const float Chasm0 = 6f, Row = 2f, PlankWidth = 2.5f;
        static readonly float[] PileX = { -8f, 8f };
        const float PileZ = 3f;

        [SerializeField] MissionStation station;
        [Tooltip("Row by row, west column first: hidden until laid.")]
        [SerializeField] GameObject[] slots = new GameObject[Rows * Columns];
        [SerializeField] GameObject[] pileBoards = new GameObject[2 * PerPile];

        sealed class Carry
        {
            public GameObject Board;
            public int Pile;
            public Vector3 Velocity;
        }

        readonly bool[] laid = new bool[Rows * Columns];
        readonly int[] stock = { PerPile, PerPile };
        readonly Dictionary<ICharacterDriver, Carry> carriers = new Dictionary<ICharacterDriver, Carry>();
        readonly Dictionary<ICharacterDriver, float> picking = new Dictionary<ICharacterDriver, float>();
        readonly Dictionary<ICharacterDriver, float> laying = new Dictionary<ICharacterDriver, float>();
        readonly List<float> returnAt = new List<float>();
        readonly List<int> returnPile = new List<int>();
        readonly HashSet<ICharacterDriver> present = new HashSet<ICharacterDriver>();
        readonly List<ICharacterDriver> dropped = new List<ICharacterDriver>();
        int count;

        public int Laid => count;
        public int Done => count;
        public int Total => Rows * Columns;
=======
    // B, laying the plank bridge: a 10 m chasm across the station (u 6..16) and ten 2.5 x 2 m slots over it in two
    // columns of five rows (v -2.5..2.5), and the team's own ten planks on two piles (u 3.5, v +-8, five each). The
    // numbers and the rules are Core's PlankBridge; this plays them with the pawns.
    //
    // R528 (user 11-09 list 2: "나무판자는 잡기로 잡아 옮길 수 있게, 상대방 것도 가능, 일정 미니게임 지역 이탈 시 자동으로 원래 자리로
    // 복구, 나무 판자 색 구분 가능하도록 양 팀이 다르게, 잡아서 판자 설치해야하는 자리에 놓으면 자동 건설되도록. 판정은 적당히"):
    //   - take: the grab button down and a hand within PickReach of a pile or of a plank lying on the floor (the hands of
    //     a standing pawn do not reach a floor plank, so the game reaches for them). Anyone may, the other team too.
    //   - carry: the plank rides in front of the pawn, its near edge over the hands that reach forward while the button
    //     is down (CarryAhead, CarryUp); the hands grip and climb nothing meanwhile (MiniGameHooks.HandsFull).
    //   - lay: put down (button up) or held for HoverSeconds with its centre near a free slot (SnapAcross / SnapAlong):
    //     the slot is laid. Put down anywhere else on a floor it lies there, flat and square to the room, for anyone to
    //     take again; over the chasm it falls and goes back on its own pile, as it does when it leaves the station
    //     (carried out, or with a carrier who fell, respawned or left). Knocked over or diving, the carrier puts it down.
    //   - the teams' planks look different: white's pale maple, black's dark ebony, both banded at the ends in the team
    //     colour.
    //
    // No physics props (mini-game spec v1.0 §1.2): a plank is kinematic, moved by the host's numbers; a carried one is
    // a picture with no collider (nothing to shove pawns with), a lying one a 0.12 m board to walk over.
    //
    // Online: the block is a PlankBoard (every plank's state, the carrier's seat or where it lies, the laid slots,
    // 31 bytes at most). Every PC draws a carried plank in front of the carrier it draws.
    //
    // R543 (user 11-11: "판자 다리는 옮겨야하는 판자의 개수를 조절해줘"): two planks a player (PlankLayout, Core). The chasm
    // stays 10 m: three and four a side find its far rows laid already (six and eight planks to carry), six a side
    // lay six rows of shorter planks (twelve). Five a side is the bridge described above.
    public sealed class MgPlanks : MiniGameBase, IProgressCount
    {
        public const int Columns = PlankBridge.Columns;
        public const float Chasm0 = PlankBridge.Chasm0, PlankWidth = PlankBridge.PlankWidth;
        // The carried plank's centre above the hips (its underside on the hands, which reach forward 0.4 .. 0.48 m up
        // while the grab button is down; hips 0.25) and in front of them: its near edge 0.2 m ahead, just past the belly
        // (CarryAhead: 1.2 m for a 2 m plank).
        public const float CarryUp = .28f, CarryGap = .2f;
        const float EaseSeconds = .25f;

        [SerializeField] MissionStation station;
        [Tooltip("Row by row, west column first: hidden until laid.")]
        [SerializeField] GameObject[] slots = new GameObject[PlankBridge.Slots];
        [SerializeField] GameObject[] pileBoards = new GameObject[PlankBridge.Planks];
        [Tooltip("Each pile's solid stack (held, never climbed), as high as the planks on it.")]
        [SerializeField] BoxCollider[] pileBlocks = new BoxCollider[PlankBridge.Piles];
        [Tooltip("The bridge's rows and how many of the far ones are laid from the start (PlankLayout for the team's size).")]
        [SerializeField] int rows = PlankBridge.Rows;
        [SerializeField] int preLaidRows;

        PlankLayout layout;
        // This bridge's numbers (a game saved before R543 has five rows and none laid: the baseline).
        public PlankLayout Layout => layout ?? (layout = rows == PlankBridge.Rows && preLaidRows == 0 ? PlankLayout.Baseline : new PlankLayout(rows, preLaidRows));
        float Row => Layout.Row;
        int PerPile => Layout.PerPile;
        float PileHeight => PerPile * PlankBridge.PileStep;
        float CarryAhead => CarryGap + Row * .5f;

        // A plank of the team: one body (kinematic, held only), its collider on only while it lies on a floor, and its
        // picture, which eases into place after every change.
        sealed class Plank
        {
            public GameObject Root;
            public BoxCollider Collider;
            public Rigidbody Body;
            public Transform Look;
            public Vector3 FromPosition;
            public Quaternion FromRotation;
            public float Eased = 1f;
            public PlankState Shown = PlankState.Pile;
        }

        PlankBoard made, incomingMade;
        PlankBoard board => made ?? (made = new PlankBoard(Layout));
        PlankBoard incoming => incomingMade ?? (incomingMade = new PlankBoard(Layout));
        // Host: who carries each plank. Every PC: how the carried plank faces (degrees in the game's frame, eased) and
        // how long it has hovered over a free slot.
        readonly ICharacterDriver[] carrier = new ICharacterDriver[PlankBridge.MaxPlanks];
        readonly float[] yaw = new float[PlankBridge.MaxPlanks];
        readonly float[] hover = new float[PlankBridge.MaxPlanks];
        readonly Vector3[] lastHips = new Vector3[PlankBridge.MaxPlanks];
        // Pawns whose plank was sent home under them (carried out of the station, a fall, a respawn): they take nothing
        // until they let go of the grab button, or the next step would take one off the pile beside them and send it
        // home again, every step.
        readonly HashSet<ICharacterDriver> letGoFirst = new HashSet<ICharacterDriver>();
        readonly List<ICharacterDriver> letGo = new List<ICharacterDriver>();
        Plank[] planks;
        int count;
        static readonly List<MgPlanks> live = new List<MgPlanks>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => live.Clear();

        // The planks the team has laid itself, of the planks it has to carry.
        public int Laid => count;
        public int Done => count;
        public int Total => Layout.Planks;
>>>>>>> main

        public static MgPlanks Build(CourseBuilder b, MissionStation station)
        {
            var k = b.kit;
<<<<<<< HEAD
            MissionGames.Floor(b, 0f, Chasm0);
            MissionGames.Floor(b, Chasm0 + Rows * Row, 20f);
            var slots = new GameObject[Rows * Columns];
            for (int r = 0; r < Rows; r++)
                for (int c = 0; c < Columns; c++)
                {
                    float x0 = c == 0 ? -PlankWidth : 0f, z0 = Chasm0 + r * Row;
                    // Where a plank goes: a gold outline over the chasm (no collider).
                    b.Box("Plank place", MissionGames.V(x0 + .05f, -.05f, z0 + .05f), MissionGames.V(x0 + PlankWidth - .05f, -.02f, z0 + Row - .05f),
                          k.rankGold, false, false);
                    var plank = b.Box("Plank (laid)", MissionGames.V(x0, -.3f, z0), MissionGames.V(x0 + PlankWidth, 0f, z0 + Row), k.boardDark);
                    plank.AddComponent<CourseFloor>();
                    plank.SetActive(false);
                    slots[r * Columns + c] = plank;
                }
            var boards = new GameObject[2 * PerPile];
            for (int p = 0; p < 2; p++)
                for (int i = 0; i < PerPile; i++)
                    boards[p * PerPile + i] = b.Box("Pile plank", MissionGames.V(PileX[p] - 1.25f, i * .14f, PileZ - 1f),
                                                    MissionGames.V(PileX[p] + 1.25f, i * .14f + .12f, PileZ + 1f), k.boardDark, false, false);
=======
            var layout = PlankLayout.For(station.TeamSize);
            float row = layout.Row;
            int perPile = layout.PerPile;
            MissionGames.Floor(b, 0f, Chasm0);
            MissionGames.Floor(b, layout.Chasm1, 20f);
            var slots = new GameObject[layout.Slots];
            for (int r = 0; r < layout.Rows; r++)
                for (int c = 0; c < Columns; c++)
                {
                    float x0 = c == 0 ? -PlankWidth : 0f, z0 = Chasm0 + r * row;
                    // Where a plank goes: a gold outline over the chasm (no collider).
                    b.Box("Plank place", MissionGames.V(x0 + .05f, -.05f, z0 + .05f), MissionGames.V(x0 + PlankWidth - .05f, -.02f, z0 + row - .05f),
                          k.rankGold, false, false);
                    var plank = b.Box("Plank (laid)", MissionGames.V(x0, -.3f, z0), MissionGames.V(x0 + PlankWidth, 0f, z0 + row), k.boardDark);
                    plank.AddComponent<CourseFloor>();
                    // R543: a row laid from the start is there when the game starts
                    plank.SetActive(layout.IsLaid(layout.PreLaid, r * Columns + c));
                    slots[r * Columns + c] = plank;
                }
            var boards = new GameObject[layout.Planks];
            var blocks = new BoxCollider[PlankBridge.Piles];
            for (int p = 0; p < PlankBridge.Piles; p++)
            {
                float px = PlankBridge.PileCentreX(p), pz = PlankBridge.PileZ;
                for (int i = 0; i < perPile; i++)
                    boards[p * perPile + i] = b.Box("Pile plank", MissionGames.V(px - PlankWidth * .5f, i * PlankBridge.PileStep, pz - row * .5f),
                                                    MissionGames.V(px + PlankWidth * .5f, i * PlankBridge.PileStep + PlankBridge.Thickness, pz + row * .5f), k.boardDark, false, false);
                // The stack is solid (a pawn walks into it, not through it) and held, never climbed; the boards draw it.
                var block = b.Box("Plank pile", MissionGames.V(px - PlankWidth * .5f, 0f, pz - row * .5f),
                                  MissionGames.V(px + PlankWidth * .5f, perPile * PlankBridge.PileStep, pz + row * .5f), null);
                block.GetComponent<Renderer>().enabled = false;
                block.AddComponent<GrabOnlySurface>();
                blocks[p] = block.GetComponent<BoxCollider>();
            }
>>>>>>> main
            var game = b.parent.gameObject.AddComponent<MgPlanks>();
            game.station = station;
            game.slots = slots;
            game.pileBoards = boards;
<<<<<<< HEAD
            return game;
        }

        int FrontRow()
        {
            for (int r = 0; r < Rows; r++)
                for (int c = 0; c < Columns; c++)
                    if (!laid[r * Columns + c]) return r;
            return Rows;
        }

        // The block: laid slots (2 bytes), the piles' stock (1), then the carriers' seats (a count and one
        // byte each, at most WorkerCap).
        public override void WriteNet(ref NetBlock block)
        {
            int bits = 0;
            for (int i = 0; i < laid.Length; i++) if (laid[i]) bits |= 1 << i;
            block.U16(bits);
            block.U8((stock[0] & 7) | (stock[1] & 7) << 3);
            int n = 0;
            foreach (var kv in carriers) if (Seat(kv.Key) != NoSeat) n++;
            n = Mathf.Min(n, PawnRushMissions.WorkerCap);
            block.U8(n);
            foreach (var kv in carriers)
            {
                byte seat = Seat(kv.Key);
                if (seat == NoSeat || n-- <= 0) continue;
                block.U8(seat);
            }
        }

        readonly HashSet<ICharacterDriver> heldNow = new HashSet<ICharacterDriver>();

        public override void ReadNet(ref NetBlock block)
        {
            int bits = block.ReadU16();
            count = 0;
            for (int i = 0; i < laid.Length; i++)
            {
                laid[i] = (bits >> i & 1) != 0;
                if (laid[i]) count++;
                if (slots[i] != null && slots[i].activeSelf != laid[i]) slots[i].SetActive(laid[i]);
            }
            int piles = block.ReadU8();
            stock[0] = piles & 7;
            stock[1] = piles >> 3 & 7;
            ShowPiles();
            // Whoever carries now gets a plank over the head; whoever stopped loses theirs.
            heldNow.Clear();
            int n = Mathf.Min(block.ReadU8(), PawnRushMissions.WorkerCap);
            for (int i = 0; i < n; i++)
            {
                var who = Driver((byte)block.ReadU8());
                if (who == null) continue;
                heldNow.Add(who);
                if (!carriers.ContainsKey(who)) carriers[who] = new Carry { Board = MakeBoard(), Pile = 0 };
            }
            dropped.Clear();
            foreach (var kv in carriers) if (!heldNow.Contains(kv.Key)) dropped.Add(kv.Key);
            foreach (var d in dropped)
            {
                if (carriers[d].Board != null) Destroy(carriers[d].Board);
                carriers.Remove(d);
            }
=======
            game.pileBlocks = blocks;
            game.rows = layout.Rows;
            game.preLaidRows = layout.PreLaidRows;
            game.layout = layout;
            return game;
        }

        void OnEnable()
        {
            if (!live.Contains(this)) live.Add(this);
            MiniGameHooks.HandsFull = HandsFull;
        }

        void OnDisable()
        {
            live.Remove(this);
            if (live.Count == 0 && MiniGameHooks.HandsFull == (System.Func<ICharacterDriver, bool>)HandsFull) MiniGameHooks.HandsFull = null;
        }

        void Start()
        {
            DressTeams();
            ShowPiles();
        }

        // A pawn carrying a plank of any B game has its hands full (the host and offline, where pawns are simulated).
        static bool HandsFull(ICharacterDriver driver)
        {
            if (driver == null) return false;
            foreach (var game in live)
                if (game != null && game.Carries(driver) >= 0) return true;
            return false;
        }

        int Carries(ICharacterDriver driver)
        {
            for (int i = 0; i < board.Planks; i++)
                if (board.State[i] == PlankState.Carried && ReferenceEquals(carrier[i], driver)) return i;
            return -1;
        }

        int Team => station != null ? station.Team : Teams.White;

        // ---------------------------------------------------------------- the host

        public override void WriteNet(ref NetBlock block) => board.Write(ref block);

        public override void ReadNet(ref NetBlock block)
        {
            incoming.Read(ref block);
            board.CopyFrom(incoming);
            count = board.Carried;
            ShowSlots();
            ShowPiles();
>>>>>>> main
        }

        void FixedUpdate()
        {
<<<<<<< HEAD
            if (Completed || station == null || Remote) return;
            float dt = Time.fixedDeltaTime;
            for (int i = returnAt.Count - 1; i >= 0; i--)
            {
                if (Time.time < returnAt[i]) continue;
                stock[returnPile[i]]++;
                returnAt.RemoveAt(i);
                returnPile.RemoveAt(i);
                ShowPiles();
            }

            var pawns = station.Pawns();
            present.Clear();
            foreach (var p in pawns) present.Add(p.Driver);
            // Carriers that fell, left, respawned or were knocked over drop their plank.
            dropped.Clear();
            foreach (var kv in carriers)
            {
                bool here = false;
                foreach (var p in pawns)
                {
                    if (p.Driver != kv.Key) continue;
                    here = p.Local.y > -1.5f;
                    if ((p.Velocity - kv.Value.Velocity).magnitude > 7f) here = false;   // knocked over
                    kv.Value.Velocity = p.Velocity;
                }
                if (!here || (kv.Key is Object o && o == null)) dropped.Add(kv.Key);
            }
            foreach (var d in dropped) Drop(d);

            int front = FrontRow();
            foreach (var p in pawns)
            {
                if (!p.Own) continue;
                if (carriers.TryGetValue(p.Driver, out var carry))
                {
                    // At the end of the bridge so far, in the bridge's width.
                    float edge = Chasm0 + front * Row;
                    bool atEdge = front < Rows && p.Local.z > edge - 1.6f && p.Local.z < edge + .4f && Mathf.Abs(p.Local.x) <= PlankWidth + .7f
                                  && p.Local.y > -.5f && p.Local.y < 2f;
                    float t = atEdge ? Tick(laying, p.Driver, dt) : Clear(laying, p.Driver);
                    if (t >= LaySeconds) Lay(p.Driver, carry, front, p.Local.x);
                }
                else if (carriers.Count < PawnRushMissions.WorkerCap)
                {
                    int pile = -1;
                    for (int i = 0; i < 2; i++)
                        if (stock[i] > 0 && new Vector2(p.Local.x - PileX[i], p.Local.z - PileZ).magnitude < 1.9f && p.Local.y < 2f) pile = i;
                    float t = pile >= 0 ? Tick(picking, p.Driver, dt) : Clear(picking, p.Driver);
                    if (pile >= 0 && t >= PickSeconds) Pick(p.Driver, pile, p.Velocity);
                }
            }
            Progress01 = count / (float)(Rows * Columns);
            if (count >= Rows * Columns) Complete();
        }

        static float Tick(Dictionary<ICharacterDriver, float> timers, ICharacterDriver who, float dt)
        {
            timers.TryGetValue(who, out float t);
            timers[who] = t + dt;
            return t + dt;
        }

        static float Clear(Dictionary<ICharacterDriver, float> timers, ICharacterDriver who)
        {
            timers.Remove(who);
            return 0f;
        }

        void Pick(ICharacterDriver who, int pile, Vector3 velocity)
        {
            stock[pile]--;
            ShowPiles();
            picking.Remove(who);
            carriers[who] = new Carry { Board = MakeBoard(), Pile = pile, Velocity = velocity };
        }

        // A plank over a carrier's head: a picture (no collider, nothing to push other pawns with).
        GameObject MakeBoard()
        {
            var board = GameObject.CreatePrimitive(PrimitiveType.Cube);
            board.name = "Plank (carried)";
            DestroyImmediate(board.GetComponent<Collider>());
            board.transform.SetParent(transform, false);
            board.transform.localScale = new Vector3(PlankWidth, .12f, Row);
            board.GetComponent<Renderer>().sharedMaterial = station.Kit.boardDark;
            return board;
        }

        void Lay(ICharacterDriver who, Carry carry, int row, float x)
        {
            int c = laid[row * Columns] ? 1 : laid[row * Columns + 1] ? 0 : x < 0f ? 0 : 1;
            int slot = row * Columns + c;
            laid[slot] = true;
            count++;
            if (slots[slot] != null) slots[slot].SetActive(true);
            Destroy(carry.Board);
            carriers.Remove(who);
            laying.Remove(who);
        }

        void Drop(ICharacterDriver who)
        {
            if (!carriers.TryGetValue(who, out var carry)) return;
            if (carry.Board != null) Destroy(carry.Board);
            carriers.Remove(who);
            laying.Remove(who);
            returnAt.Add(Time.time + ReturnSeconds);
            returnPile.Add(carry.Pile);
=======
            if (station == null || Remote) return;
            float dt = Time.fixedDeltaTime;
            var pawns = station.Pawns();
            for (int i = 0; i < board.Planks; i++)
                if (board.State[i] == PlankState.Carried) Carry(i, pawns, dt);
            letGo.Clear();
            foreach (var d in letGoFirst)
                if (d == null || d is Object o && o == null || !(d is IMiniGamePawn m) || !m.GrabHeld) letGo.Add(d);
            foreach (var d in letGo) letGoFirst.Remove(d);
            if (!Completed)
                foreach (var p in pawns) TryTake(p);
            count = board.Carried;
            Progress01 = count / (float)Layout.Planks;
            if (count >= Layout.Planks) Complete();
        }

        void Carry(int i, List<MissionStation.Pawn> pawns, float dt)
        {
            var who = carrier[i];
            bool here = false;
            foreach (var p in pawns) if (ReferenceEquals(p.Driver, who)) here = true;
            var target = who != null && !(who is Object o && o == null) ? who.FollowTarget : null;
            if (!here || target == null) { SendHome(i); return; }
            var hips = transform.InverseTransformPoint(target.position);
            // A respawn or a throw across the room is no walk: the plank goes home.
            if ((hips - lastHips[i]).sqrMagnitude > 9f || hips.y < -1.5f) { SendHome(i); return; }
            lastHips[i] = hips;
            yaw[i] = Mathf.LerpAngle(yaw[i], Facing(target, yaw[i]), 1f - Mathf.Exp(-12f * dt));
            var c = Centre(hips, yaw[i]);
            if (!PlankBridge.InCarryArea(c.x, c.z)) { SendHome(i); return; }
            var mg = who as IMiniGamePawn;
            if (mg != null && (!mg.GrabHeld || mg.Down || mg.Diving)) { PutDown(i, c, yaw[i]); return; }
            if (Layout.Snap(c.x, c.z, board.Laid) >= 0)
            {
                hover[i] += dt;
                if (hover[i] >= PlankBridge.HoverSeconds) PutDown(i, c, yaw[i]);
            }
            else hover[i] = 0f;
        }

        // Let go of at `c` (the game's frame): laid in the free slot there, back on its pile if it falls into the chasm,
        // leaves the station or lands on a pile, else lying on the floor, square to the room.
        void PutDown(int i, Vector3 c, float facing)
        {
            int slot = Layout.Snap(c.x, c.z, board.Laid);
            if (slot >= 0)
            {
                board.Laid |= 1 << slot;
                board.State[i] = PlankState.Laid;
                Free(i);
                ShowSlots();
                return;
            }
            if (!PlankBridge.InArea(c.x, c.z) || Layout.OverChasm(c.x, c.z, board.Laid) || Layout.OnPile(c.x, c.z)) { Return(i); return; }
            board.State[i] = PlankState.Lying;
            board.X[i] = PlankBoard.GridX(c.x);
            board.Z[i] = PlankBoard.GridZ(c.z);
            board.Turned[i] = Mathf.Abs(Mathf.Sin(facing * Mathf.Deg2Rad)) > .7071f;
            Free(i);
        }

        // Home while still in the carrier's hands: the carrier lets go of the button before taking another.
        void SendHome(int i)
        {
            if (carrier[i] != null) letGoFirst.Add(carrier[i]);
            Return(i);
        }

        void Return(int i)
        {
            board.State[i] = PlankState.Pile;
            board.Turned[i] = false;
            Free(i);
            ShowPiles();
        }

        void Free(int i)
        {
            carrier[i] = null;
            board.Seat[i] = PlankBoard.NoSeat;
            hover[i] = 0f;
        }

        // The grab button down, the hands free and one of them within reach of a pile or a lying plank: it is taken.
        void TryTake(MissionStation.Pawn p)
        {
            var who = p.Driver;
            if (!(who is IMiniGamePawn mg) || !mg.GrabHeld || mg.Down || mg.Diving || HandsFull(who) || letGoFirst.Contains(who)) return;
            for (int hand = 0; hand < 2; hand++)
            {
                var held = mg.Held(hand);
                if (held != null && !held.transform.IsChildOf(transform)) return;   // that hand holds a pawn, a wall, a rope
            }
            int take = -1;
            float best = PlankBridge.PickReach;
            for (int hand = 0; hand < 2; hand++)
            {
                var at = transform.InverseTransformPoint(mg.HandPosition(hand));
                for (int pile = 0; pile < PlankBridge.Piles; pile++)
                {
                    int n = board.Stock(pile);
                    if (n == 0) continue;
                    float h = n * PlankBridge.PileStep * .5f;
                    float d = BoxDistance(at, new Vector3(PlankBridge.PileCentreX(pile), h, PlankBridge.PileZ), new Vector3(PlankWidth * .5f, h, Row * .5f));
                    if (d < best) { best = d; take = board.TopOf(pile); }
                }
                for (int i = 0; i < board.Planks; i++)
                {
                    if (board.State[i] != PlankState.Lying) continue;
                    var half = board.Turned[i] ? new Vector3(Row * .5f, PlankBridge.Thickness * .5f, PlankWidth * .5f)
                                               : new Vector3(PlankWidth * .5f, PlankBridge.Thickness * .5f, Row * .5f);
                    float d = BoxDistance(at, new Vector3(board.X[i], LyingY(i), board.Z[i]), half);
                    if (d < best) { best = d; take = i; }
                }
            }
            if (take < 0) return;
            board.State[take] = PlankState.Carried;
            board.Turned[take] = false;
            carrier[take] = who;
            board.Seat[take] = Seat(who);
            hover[take] = 0f;
            lastHips[take] = transform.InverseTransformPoint(who.FollowTarget.position);
            yaw[take] = Facing(who.FollowTarget, 0f);
            ShowPiles();
        }

        static float BoxDistance(Vector3 p, Vector3 centre, Vector3 half)
        {
            var d = p - centre;
            d = new Vector3(Mathf.Max(0f, Mathf.Abs(d.x) - half.x), Mathf.Max(0f, Mathf.Abs(d.y) - half.y), Mathf.Max(0f, Mathf.Abs(d.z) - half.z));
            return d.magnitude;
        }

        // Which way a pawn faces, in degrees about the game's up (its hips' forward), or `fallback` when they point up.
        float Facing(Transform hips, float fallback)
        {
            var f = transform.InverseTransformDirection(hips.forward);
            f.y = 0f;
            return f.sqrMagnitude < 1e-4f ? fallback : Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg;
        }

        Vector3 Centre(Vector3 hips, float facing) => hips + Quaternion.Euler(0f, facing, 0f) * new Vector3(0f, CarryUp, CarryAhead);

        // Planks lying on top of each other differ by 4 mm, so their faces never share a plane.
        static float LyingY(int i) => PlankBridge.Thickness * .5f + i * .004f;

        // ---------------------------------------------------------------- what every PC draws

        void LateUpdate()
        {
            if (station == null) return;
            MakePlanks();
            for (int i = 0; i < board.Planks; i++) Draw(i);
        }

        void Draw(int i)
        {
            var plank = planks[i];
            var state = board.State[i];
            ICharacterDriver who = null;
            if (state == PlankState.Carried)
            {
                who = Remote ? Driver(board.Seat[i]) : carrier[i];
                if (who is Object o && o == null) who = null;
                if (who == null || who.FollowTarget == null) state = PlankState.Pile;   // a carrier this PC cannot draw
            }
            if (state != plank.Shown)
            {
                // The picture starts where it was drawn and eases to its new place (picked up, put down).
                bool from = plank.Root.activeSelf && plank.Look != null;
                plank.FromPosition = from ? plank.Look.position : PileTop(Layout.PileOf(i));
                plank.FromRotation = from ? plank.Look.rotation : transform.rotation;
                plank.Eased = state == PlankState.Carried || state == PlankState.Lying ? 0f : 1f;
                plank.Shown = state;
                bool on = state == PlankState.Carried || state == PlankState.Lying;
                if (plank.Root.activeSelf != on) plank.Root.SetActive(on);
                plank.Collider.enabled = state == PlankState.Lying;
                if (state == PlankState.Carried && who != null) yaw[i] = Facing(who.FollowTarget, yaw[i]);
                if (state == PlankState.Lying)
                {
                    plank.Root.transform.SetPositionAndRotation(transform.TransformPoint(new Vector3(board.X[i], LyingY(i), board.Z[i])),
                        transform.rotation * Quaternion.Euler(0f, board.Turned[i] ? 90f : 0f, 0f));
                    plank.Body.position = plank.Root.transform.position;
                    plank.Body.rotation = plank.Root.transform.rotation;
                }
            }
            if (state == PlankState.Carried)
            {
                var hips = transform.InverseTransformPoint(who.FollowTarget.position);
                if (Remote) yaw[i] = Mathf.LerpAngle(yaw[i], Facing(who.FollowTarget, yaw[i]), 1f - Mathf.Exp(-12f * Time.deltaTime));
                plank.Root.transform.SetPositionAndRotation(transform.TransformPoint(Centre(hips, yaw[i])), transform.rotation * Quaternion.Euler(0f, yaw[i], 0f));
            }
            if (plank.Look == null || plank.Eased >= 1f) return;
            plank.Eased = Mathf.Min(1f, plank.Eased + Time.deltaTime / EaseSeconds);
            float k = 1f - (1f - plank.Eased) * (1f - plank.Eased);
            plank.Look.SetPositionAndRotation(Vector3.Lerp(plank.FromPosition, plank.Root.transform.position, k),
                Quaternion.Slerp(plank.FromRotation, plank.Root.transform.rotation, k));
            if (plank.Eased >= 1f) plank.Look.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
        }

        void MakePlanks()
        {
            if (planks != null) return;
            planks = new Plank[board.Planks];
            for (int i = 0; i < planks.Length; i++)
            {
                var root = new GameObject("Plank " + (i + 1));
                root.transform.SetParent(transform, false);
                var body = root.AddComponent<Rigidbody>();
                body.isKinematic = true;
                body.useGravity = false;
                body.interpolation = RigidbodyInterpolation.None;
                var box = root.AddComponent<BoxCollider>();
                box.size = new Vector3(PlankWidth, PlankBridge.Thickness, Row);
                box.enabled = false;
                root.AddComponent<GrabOnlySurface>();
                var look = MakeLook(root.transform, "Plank (board)");
                root.SetActive(false);
                planks[i] = new Plank { Root = root, Collider = box, Body = body, Look = look.transform };
            }
        }

        // A plank's picture: a 2.5 x 0.12 x 2 box (the walnut model inside it when the B art is installed), the team's
        // wood and its colour bands. No collider.
        GameObject MakeLook(Transform parent, string name)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localScale = new Vector3(PlankWidth, PlankBridge.Thickness, Row);
            go.GetComponent<Renderer>().sharedMaterial = station.Kit.boardDark;
            MiniGameModels.DressPlank(go);   // the walnut plank model when the B art is installed (R503)
            DressTeam(go, true);
            return go;
        }

        public Vector3 PileTop(int pile) =>
            transform.TransformPoint(new Vector3(PlankBridge.PileCentreX(pile), board.Stock(pile) * PlankBridge.PileStep + PlankBridge.Thickness * .5f, PlankBridge.PileZ));

        void ShowSlots()
        {
            for (int s = 0; s < Layout.Slots && s < slots.Length; s++)
            {
                bool on = Layout.IsLaid(board.Laid, s);
                if (slots[s] != null && slots[s].activeSelf != on) slots[s].SetActive(on);
            }
>>>>>>> main
        }

        void ShowPiles()
        {
<<<<<<< HEAD
            for (int p = 0; p < 2; p++)
                for (int i = 0; i < PerPile; i++)
                    if (pileBoards[p * PerPile + i] != null) pileBoards[p * PerPile + i].SetActive(i < stock[p]);
        }

        // The carried planks ride over their carriers' heads.
        void LateUpdate()
        {
            foreach (var kv in carriers)
            {
                if (kv.Value.Board == null || kv.Key is Object o && o == null || kv.Key.FollowTarget == null) continue;
                kv.Value.Board.transform.position = kv.Key.FollowTarget.position + Vector3.up * 1.1f;
                kv.Value.Board.transform.rotation = transform.rotation;
            }
=======
            for (int p = 0; p < PlankBridge.Piles; p++)
            {
                int n = board.Stock(p);
                for (int i = 0; i < PerPile && p * PerPile + i < pileBoards.Length; i++)
                    if (pileBoards[p * PerPile + i] != null) pileBoards[p * PerPile + i].SetActive(i < n);
                var block = p < pileBlocks.Length ? pileBlocks[p] : null;
                if (block == null) continue;
                block.enabled = n > 0;
                // the box is the full stack's size (scale); the collider is the part that has planks on it
                float f = n / (float)PerPile;
                block.size = new Vector3(1f, Mathf.Max(.01f, f), 1f);
                block.center = new Vector3(0f, -.5f + f * .5f, 0f);
            }
        }

        // ---------------------------------------------------------------- the teams' planks

        static readonly Dictionary<(Material, int), Material> tinted = new Dictionary<(Material, int), Material>();
        static readonly HashSet<Material> tints = new HashSet<Material>();
        // Black's dark ebony over the plank model's walnut texture (multiplied). White's pale maple is its own copy of the
        // atlas (PR_Mid_WoodKit_Maple, ArtSource/PawnRush/MiniGames/Mid/b_plank_maple.py: a multiply cannot lighten a
        // dark texture); PaleWood only stands in without it. The flat box without a model takes plain woods.
        static readonly Color PaleWood = new Color(1.55f, 1.38f, 1.12f), DarkWood = new Color(.36f, .29f, .26f);
        const string MapleMaterial = "PawnRushMiniGames/Materials/PR_Mid_WoodKit_Maple";

        // The laid slots and the piles' boards in the team's wood (MiniGameModels dresses them first; Start and the
        // B art call this), and the piles' boards banded in the team's colour.
        public void DressTeams()
        {
            foreach (var s in slots) if (s != null) DressTeam(s, false);
            foreach (var p in pileBoards) if (p != null) DressTeam(p, true);
        }

        void DressTeam(GameObject box, bool banded)
        {
            int team = Team;
            var own = box.GetComponent<Renderer>();
            if (own != null && own.enabled && !tints.Contains(own.sharedMaterial))
            {
                own.sharedMaterial = Arena.Lit(team == Teams.Black ? "M_PlankEbony" : "M_PlankMaple",
                                               team == Teams.Black ? Arena.Hex("#3A2C25") : Arena.Hex("#D9B98A"), 0f, .7f);
                tints.Add(own.sharedMaterial);
            }
            var model = box.transform.Find("MODEL_Ride");
            if (model != null)
                foreach (var r in model.GetComponentsInChildren<Renderer>(true))
                {
                    var mats = r.sharedMaterials;
                    bool changed = false;
                    for (int m = 0; m < mats.Length; m++)
                    {
                        if (mats[m] == null || tints.Contains(mats[m])) continue;
                        mats[m] = Tint(mats[m], team);
                        changed = true;
                    }
                    if (changed) r.sharedMaterials = mats;
                }
            if (banded && box.transform.Find("Team band") == null)
            {
                // Two bands across the plank near its ends, standing a little proud of every face (no shared planes).
                var paint = Arena.Lit("M_PlankTeamBand", station != null ? station.Accent(team) : Arena.TeamColor(team), .35f, .5f);
                foreach (float z in new[] { -.4f, .4f })
                {
                    var band = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    band.name = "Team band";
                    DestroyImmediate(band.GetComponent<Collider>());
                    band.transform.SetParent(box.transform, false);
                    band.transform.localPosition = new Vector3(0f, 0f, z);
                    band.transform.localScale = new Vector3(1.012f, 1.12f, .07f);
                    var r = band.GetComponent<Renderer>();
                    r.sharedMaterial = paint;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
            }
        }

        static Material Tint(Material source, int team)
        {
            if (tinted.TryGetValue((source, team), out var m) && m != null) return m;
            if (team != Teams.Black && source.name == "PR_Mid_WoodKit")
            {
                m = Resources.Load<Material>(MapleMaterial);
                if (m != null)
                {
                    tinted[(source, team)] = m;
                    tints.Add(m);
                    return m;
                }
            }
            m = new Material(source) { name = source.name + (team == Teams.Black ? " (ebony)" : " (maple)") };
            var wood = team == Teams.Black ? DarkWood : PaleWood;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", m.GetColor("_BaseColor") * wood);
            else if (m.HasProperty("_Color")) m.SetColor("_Color", m.GetColor("_Color") * wood);
            tinted[(source, team)] = m;
            tints.Add(m);
            return m;
        }

        // ---------------------------------------------------------------- for the effects (MiniGamePlankFx)

        public PlankBoard Board => board;

        // The picture of plank i (null until the planks are made).
        public Transform PlankLook(int i) => planks != null && i >= 0 && i < planks.Length ? planks[i].Look : null;

        public bool OverChasm(Vector3 world)
        {
            var at = transform.InverseTransformPoint(world);
            return Layout.OverChasm(at.x, at.z, board.Laid);
        }

        // Where a carried plank would be laid: the slot, and how sure (1 laid now, about .5 within reach, .3 nearly).
        public int Preview(int i, out float strength)
        {
            strength = 0f;
            if (planks == null || board.State[i] != PlankState.Carried || !planks[i].Root.activeSelf) return -1;
            var c = transform.InverseTransformPoint(planks[i].Root.transform.position);
            int slot = Layout.Snap(c.x, c.z, board.Laid);
            if (slot >= 0)
            {
                strength = .55f + .45f * Mathf.Clamp01(hover[i] / PlankBridge.HoverSeconds);
                return slot;
            }
            slot = Layout.Snap(c.x, c.z, board.Laid, 1.7f);
            if (slot >= 0) strength = .3f;
            return slot;
>>>>>>> main
        }

        public override void ResetGame()
        {
            base.ResetGame();
<<<<<<< HEAD
            foreach (var kv in carriers) if (kv.Value.Board != null) Destroy(kv.Value.Board);
            carriers.Clear();
            picking.Clear();
            laying.Clear();
            returnAt.Clear();
            returnPile.Clear();
            count = 0;
            stock[0] = stock[1] = PerPile;
            for (int i = 0; i < laid.Length; i++)
            {
                laid[i] = false;
                if (slots[i] != null) slots[i].SetActive(false);
            }
=======
            board.Reset();
            for (int i = 0; i < board.Planks; i++) Free(i);
            letGoFirst.Clear();
            count = 0;
            ShowSlots();
>>>>>>> main
            ShowPiles();
        }
    }
}
