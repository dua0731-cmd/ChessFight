using System;
using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>The numbers of the rook's build mode (R1260), by hand: Claude's, none confirmed by the user. A block is as tall as a
    /// pawn (dy 2026-12-31: "각각의 블럭이 더 컸으면 좋겠어"; it was 0.7 m): too high for a jump, so one put under the rook's own feet
    /// carries it up.</summary>
    public static class RookBuildFeel
    {
        /// <summary>A block's edge (m).</summary>
        public const float Size = 1.2f;
        /// <summary>How many a mode has, how long the mode lasts, the skill's cooldown from its end (s).</summary>
        public static int Blocks = 24;
        public static float ModeSeconds = 20f, Cooldown = 20f;
        /// <summary>How long a block stands (s), the last of it shaking and cracked; how long at most once it has come down.</summary>
        public static float BlockLife = 20f, BlockLast = 2f, FallenLife = 8f;
        /// <summary>The grid before the rook: a wall of cells so far ahead (m), a roof so many blocks over the floor it stands on.</summary>
        public static float GridAhead = 3f;
        public static int GridRoof = 2;
        /// <summary>From the chest to a cell's middle (m).</summary>
        public static float Reach = 7.5f;
        /// <summary>The left click held: one every so long, under its own feet every so long (s).</summary>
        public static float PlaceEvery = 0.12f, RiseEvery = 0.35f;
        /// <summary>How fast a block under its own feet carries the rook up (m/s).</summary>
        public static float RiseSpeed = 10f;
        /// <summary>The foot of a block at most this high over a real floor (m: four blocks, a wall to climb but no way out of the
        /// course), or, over a drop, this many blocks from one.</summary>
        public static float HighOver = 3.7f;
        public static int OverVoid = 3;
        /// <summary>Broken by an enemy pressing against it so long, by a team mate (s), at once by whoever meets it faster than this (m/s:
        /// a dive, a charge, someone thrown).</summary>
        public static float PushFoe = 0.55f, PushMate = 1.1f, HardSpeed = 7.5f;
        /// <summary>It trembles, then falls: that long (s), the pull (m/s²) and the most it gets to (m/s).</summary>
        public static float FallShake = 0.12f, FallPull = 25f, FallMost = 22f;
        /// <summary>Under it: the hips this near its middle, each way (m).</summary>
        public static float CrushNear = 0.75f;
        /// <summary>The thud: enemies this near stagger (m, s).</summary>
        public static float ThudNear = 1.9f, ThudStagger = 0.25f;
        /// <summary>Pressed into the floor: in all (s), pressed down in (s), the blocks on it (s), popping out (s); then not again for (s).</summary>
        public static float PrintSeconds = 2.4f, PrintPress = 0.08f, PrintUnder = 0.9f, PrintPop = 0.16f, PrintAgain = 3f;
        /// <summary>How deep the hips' middle lies under the floor (less than nothing: over it, so that the hands and the face still look
        /// out of the hole), how high it pops (m), with what speed (m/s).</summary>
        public static float PrintDeep = -0.03f, PrintLift = 0.35f, PrintUp = 2.4f;
        /// <summary>How far the camera comes in over the shoulder while building (0 not at all .. 1 as for the bishop's rope).</summary>
        public static float CameraIn = 0.35f;
    }

    /// <summary>One stone block: its column, its foot, what it is doing. The host's list is the match's (<see cref="RookBlocks"/>).</summary>
    public sealed class RookBlock
    {
        public const byte Stands = 0, Shakes = 1, Falls = 2;

        public ushort uid;
        public RagdollPawn owner;
        /// <summary>The black team's basalt, or the white team's limestone.</summary>
        public bool black;
        public int x, z;
        public float y;
        public byte state;
        /// <summary>Its builder's own number for it: the one that PC has drawn already is this one.</summary>
        public byte tag;
        public float age, stateT, speed;
        /// <summary>0 whole .. 1 breaking (an enemy leaning on it).</summary>
        public float crack;

        /// <summary>Its rook has given its blocks their weight: it falls again whenever what is under it goes.</summary>
        public bool heavy;

        // Only on the host.
        public float fallAt = -1f, breakAt = -1f, looked;
        public readonly HashSet<RagdollPawn> met = new HashSet<RagdollPawn>();
        public readonly List<RagdollPawn> through = new List<RagdollPawn>();
        public float throughAt;

        // Only on a PC that is told.
        public bool mine;
        public float mineUntil;
        public float landY = float.NaN;
        /// <summary>Its rook has asked for it to come down: it trembles till then (Time.time).</summary>
        public float askedUntil;

        public GameObject go;
        public BoxCollider box;
        public object look;

        public Vector3 Centre => RookBlocks.CentreOf(x, y, z);
        public float Top => y + RookBuildFeel.Size;
        /// <summary>0..1, how broken it looks: leant on, or its time running out.</summary>
        public float Worn => Mathf.Max(crack, Mathf.Clamp01((age - (RookBuildFeel.BlockLife - RookBuildFeel.BlockLast)) / RookBuildFeel.BlockLast));
    }

    /// <summary>Somebody pressed into the floor by a block: where, and which way the head lies.</summary>
    public sealed class RookPrint
    {
        public RagdollPawn who;
        public Vector3 at, head;
        public float age;
        public object look;
    }

    public enum RookMoment { Placed, Shakes, Landed, Broken, Gone }

    /// <summary>
    /// The rook's stone blocks (R1260, dy 2026-12-30: "건축 모드. 이건 딱 마인크래프트야. 석재 블록같은걸 챱 소리나며 쌓는건데 기본은
    /// 중력의 영향을 안받지만 우클릭하면 무겁게 떨어져"; 2026-12-31: "블록을 공중에다가도 설치 가능해야 하는데 그리드가 생겨서 우클릭을
    /// 하면 설치한 벽들이 한꺼번에 중력이 생겨가지고 떨어지는"). They stand on a grid of <see cref="RookBuildFeel.Size"/> in the course,
    /// hang in the air as they are put, and all fall at once when their rook says so. The PC that runs the skills decides all of it:
    /// where one may go, what breaks it, who is under it as it comes down (RagdollPawn.RookBuild.cs presses them into the floor). The others are told the
    /// whole list (<see cref="Write"/>) as it changes and twice a second besides, so one who comes in late and one who takes the match
    /// over have it too; a rook's own PC stands its block at once and the host's word settles it.
    /// </summary>
    [DefaultExecutionOrder(41)]
    public sealed class RookBlocks : MonoBehaviour
    {
        public const float S = RookBuildFeel.Size;
        /// <summary>The most there are at once (one packet: RagdollWire.MaxBytes); the oldest goes for one more.</summary>
        public const int Most = 56;

        public static readonly List<RookBlock> All = new List<RookBlock>();
        public static readonly List<RookPrint> Prints = new List<RookPrint>();
        public static RookBlocks Current { get; private set; }
        /// <summary>This PC only draws what the host tells it.</summary>
        public static bool Follows;
        /// <summary>How far behind the host this PC draws the pieces (s): a block falls onto them, so it falls that much later.</summary>
        public static float Behind;
        /// <summary>The list has changed since it was last sent.</summary>
        public static bool Changed;
        /// <summary>Another PC's rook asks its host: what (Ask*), the cell, the block's tag (RookBlocks.Place / DropAll on the host).</summary>
        public static Action<byte, int, float, int, ushort, byte> Asks;
        /// <summary>The camera the player looks through (the effects set it).</summary>
        public static Camera Eye;
        /// <summary>What just happened to a block, on every PC (sounds and dust).</summary>
        public static event Action<RookMoment, RookBlock> Happened;

        public const byte AskPlace = 1, AskDropAll = 4;

        static readonly Dictionary<Collider, RookBlock> of = new Dictionary<Collider, RookBlock>();
        static readonly RaycastHit[] hits = new RaycastHit[48];
        static readonly Collider[] overlap = new Collider[64];
        static ushort nextUid;
        static byte nextTag;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            All.Clear();
            Prints.Clear();
            of.Clear();
            Current = null;
            Follows = Changed = false;
            Behind = 0f;
            Asks = null;
            Eye = null;
            Happened = null;
            nextUid = 0;
            nextTag = 0;
        }

        void Awake()
        {
            Current = this;
            Follows = false;
            Asks = null;
            Behind = 0f;
            Forget();
        }

        void OnDestroy()
        {
            if (Current != this) return;
            Current = null;
            Asks = null;
            Forget();
        }

        static void Forget()
        {
            foreach (var b in All) if (b.go != null) Destroy(b.go);
            All.Clear();
            Prints.Clear();
            of.Clear();
        }

        // ---------------------------------------------------------------- the grid

        public static int CellOf(float v) => Mathf.FloorToInt(v / S);
        public static Vector3 CentreOf(int x, float y, int z) => new Vector3((x + 0.5f) * S, y + S * 0.5f, (z + 0.5f) * S);
        public static RookBlock BlockOf(Collider c) => c != null && of.TryGetValue(c, out var b) ? b : null;

        public static RookBlock Find(ushort uid)
        {
            foreach (var b in All) if (!b.mine && b.uid == uid) return b;
            return null;
        }

        /// <summary>The block standing in that cell (null: none).</summary>
        public static RookBlock At(int x, float y, int z, float near = 0.03f)
        {
            foreach (var b in All)
                if (b.x == x && b.z == z && b.state != RookBlock.Falls && Mathf.Abs(b.y - y) < S - near) return b;
            return null;
        }

        /// <summary>A wall, a floor, a machine: not a piece, not a loose thing, not one of these blocks.</summary>
        public static bool World(Collider c)
        {
            if (c == null || c.isTrigger || RagdollPawn.ColliderOwner.ContainsKey(c) || of.ContainsKey(c)) return false;
            var rb = c.attachedRigidbody;
            return rb == null || rb.isKinematic;
        }

        const float Out = 0.385f * S;
        static readonly Vector2[] Corners = { new Vector2(0f, 0f), new Vector2(Out, Out), new Vector2(-Out, Out), new Vector2(Out, -Out), new Vector2(-Out, -Out) };

        /// <summary>The highest floor under a cell's five spots, looked for from <paramref name="from"/> down so far.
        /// <paramref name="blocks"/>: a block's top is one too (but not <paramref name="not"/>'s).</summary>
        public static bool FloorAt(int x, int z, float from, float down, bool blocks, out float y, RookBlock not = null)
        {
            Vector3 c = CentreOf(x, 0f, z);
            y = float.NegativeInfinity;
            foreach (var at in Corners)
            {
                int n = Physics.RaycastNonAlloc(new Vector3(c.x + at.x, from, c.z + at.y), Vector3.down, hits, down, ~0, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < n; i++)
                {
                    var h = hits[i];
                    if (h.normal.y < 0.5f || h.point.y <= y) continue;
                    var b = BlockOf(h.collider);
                    if (b != null ? !blocks || b == not : !World(h.collider)) continue;
                    y = h.point.y;
                }
            }
            return y > float.NegativeInfinity;
        }

        /// <summary>The floor of the course a cell with its foot at <paramref name="y"/> is to stand on: from <paramref name="under"/> below
        /// to three quarters of a block above it, but not what lies over a ceiling.</summary>
        public static bool Settles(int x, float y, int z, float under, out float floor)
        {
            float over = S * 0.75f;
            if (!FloorAt(x, z, y + over, over + under, false, out floor)) return false;
            if (floor < y + 0.05f) return true;
            Vector3 c = CentreOf(x, y, z);
            float roof = floor;
            int n = Physics.RaycastNonAlloc(new Vector3(c.x, y + 0.04f, c.z), Vector3.up, hits, floor - y, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++) if (hits[i].normal.y < -0.5f && World(hits[i].collider)) roof = Mathf.Min(roof, hits[i].point.y);
            return roof >= floor || FloorAt(x, z, roof - 0.03f, roof - 0.03f - y + under, false, out floor);
        }

        /// <summary>The floor right under a spot (a block's top is one too).</summary>
        public static bool Ground(Vector3 from, float down, out float y)
        {
            y = float.NegativeInfinity;
            int n = Physics.RaycastNonAlloc(from, Vector3.down, hits, down, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
                if (hits[i].normal.y > 0.5f && hits[i].point.y > y && (BlockOf(hits[i].collider) != null || World(hits[i].collider))) y = hits[i].point.y;
            return y > float.NegativeInfinity;
        }

        /// <summary>That height on the rows of the blocks round about, if it is nearly one of them (walls put from here and from there
        /// fit together).</summary>
        public static float Even(int x, float y, int z)
        {
            float best = S * 0.3f, to = y;
            foreach (var b in All)
            {
                if (b.state == RookBlock.Falls || Mathf.Abs(b.x - x) > 5 || Mathf.Abs(b.z - z) > 5) continue;
                float even = b.y + Mathf.Round((y - b.y) / S) * S, off = Mathf.Abs(even - y);
                if (off >= best) continue;
                best = off;
                to = even;
            }
            return to;
        }

        public enum Why : byte { Fine, Far, Taken, Somebody, Wall, Buried, High, None }

        /// <summary>May <paramref name="by"/> put one there? <paramref name="slack"/>: how much farther than the reach (the host, who hears it
        /// a moment later); how much lower than the cell's foot its own feet may be, if it is to be carried up by it.</summary>
        public static Why Check(RagdollPawn by, int x, float y, int z, float slack)
        {
            Vector3 c = CentreOf(x, y, z);
            if ((c - by.BuildChest).magnitude > RookBuildFeel.Reach + slack) return Why.Far;
            if (At(x, y, z) != null) return Why.Taken;
            // A piece anywhere in it; the course may be partly in it (Filled).
            int n = Physics.OverlapBoxNonAlloc(c + Vector3.up * 0.05f, new Vector3(S * 0.45f, S * 0.42f, S * 0.45f), overlap, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);
            bool own = false;
            for (int i = 0; i < n; i++)
            {
                if (!RagdollPawn.ColliderOwner.TryGetValue(overlap[i], out var who)) continue;
                if (who != by || by.BuildFeet < y - 0.15f - slack * 0.3f) return Why.Somebody;
                own = true;
            }
            if (Filled(c, 0.28f, 0.36f)) return Why.Buried;
            if (own && !Headroom(by, y + S)) return Why.Buried;
            // A real floor not far under it, or not far beside it: neither a stair to the sky nor a bridge over the abyss.
            if (!FloorAt(x, z, y + S * 0.5f, RookBuildFeel.HighOver + S * 0.5f, false, out _))
            {
                bool near = false;
                for (int k = 1; k <= RookBuildFeel.OverVoid && !near; k++)
                    near = Beside(x + k, y, z) || Beside(x - k, y, z) || Beside(x, y, z + k) || Beside(x, y, z - k);
                if (!near) return Why.High;
            }
            // (To its middle, or to what of it is nearest: along a narrow way the middle may be in the wall.)
            Vector3 head = by.BuildHead, side = new Vector3(Mathf.Clamp(head.x, c.x - S * 0.4f, c.x + S * 0.4f), c.y, Mathf.Clamp(head.z, c.z - S * 0.4f, c.z + S * 0.4f));
            if (!Clear(head, c, S * 0.45f) && !Clear(head, side, 0.1f) && !Clear(head + Vector3.up * 1.1f, c, S * 0.45f)) return Why.Wall;
            return Why.Fine;
        }

        /// <summary>The course is in its heart, and in the hearts of all four halves too: beside a wall, or in a way narrower than two of
        /// them, one goes partly into the wall.</summary>
        static bool Filled(Vector3 c, float wide, float tall)
        {
            if (!Part(c, wide, wide, tall)) return false;
            const float Off = 0.27f;
            for (int k = -1; k <= 1; k += 2)
                if (!Part(c + new Vector3(k * S * Off, 0f, 0f), wide * 0.6f, wide, tall) || !Part(c + new Vector3(0f, 0f, k * S * Off), wide, wide * 0.6f, tall)) return false;
            return true;
        }

        static bool Part(Vector3 c, float x, float z, float tall)
        {
            int n = Physics.OverlapBoxNonAlloc(c + Vector3.up * 0.08f, new Vector3(S * x, S * tall, S * z), overlap, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++) if (World(overlap[i])) return true;
            return false;
        }

        /// <summary>Room for it to stand on that height where it is.</summary>
        static bool Headroom(RagdollPawn by, float y)
        {
            Vector3 hips = by.Hips.position;
            int n = Physics.OverlapBoxNonAlloc(new Vector3(hips.x, y + 0.6f, hips.z), new Vector3(0.2f, 0.45f, 0.2f), overlap, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++) if (World(overlap[i]) || of.ContainsKey(overlap[i])) return false;
            return true;
        }

        // (From its top on: one put against the edge of a floor, level with it, is a bridge's first.)
        static bool Beside(int x, float y, int z) => FloorAt(x, z, y + S + 0.1f, RookBuildFeel.HighOver + S, false, out _);

        /// <summary>Nothing of the course between the two (a block there is no matter).</summary>
        static bool Clear(Vector3 from, Vector3 to, float but)
        {
            Vector3 way = to - from;
            float d = way.magnitude - but;
            if (d <= 0.05f) return true;
            int n = Physics.RaycastNonAlloc(from, way.normalized, hits, d, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++) if (World(hits[i].collider)) return false;
            return true;
        }

        // ---------------------------------------------------------------- the host: placing, dropping, breaking

        /// <summary>The host's: one more block (the caller has checked).</summary>
        public static RookBlock Place(RagdollPawn by, int x, float y, int z, byte tag)
        {
            if (Current == null || Follows) return null;
            int stand = 0;
            RookBlock oldest = null;
            foreach (var each in All)
            {
                stand++;
                if (each.state == RookBlock.Stands && (oldest == null || each.age > oldest.age)) oldest = each;
            }
            if (stand >= Most && oldest != null) Break(oldest);
            if (++nextUid == 0) nextUid = 1;
            var b = new RookBlock { uid = nextUid, owner = by, black = by.Team == Teams.Black, x = x, y = y, z = z, tag = tag, looked = UnityEngine.Random.value * 0.1f };
            Stand(b);
            All.Add(b);
            Changed = true;
            Happened?.Invoke(RookMoment.Placed, b);
            return b;
        }

        static void Stand(RookBlock b)
        {
            var go = new GameObject("Rook block");
            if (Current != null) go.transform.SetParent(Current.transform, false);
            go.transform.SetPositionAndRotation(b.Centre, Quaternion.identity);
            b.go = go;
            b.box = go.AddComponent<BoxCollider>();
            b.box.size = Vector3.one * S;
            of[b.box] = b;
        }

        /// <summary>Something under it that holds it: the course, or a block that hangs there itself.</summary>
        public static bool Rests(RookBlock b) => FloorAt(b.x, b.z, b.y + 0.2f, 0.27f, true, out _, b);

        /// <summary>The host's: down with it.</summary>
        static void Drop(RookBlock b)
        {
            if (Follows || b == null || b.state != RookBlock.Stands || b.fallAt >= 0f) return;
            b.fallAt = 0f;
        }

        static readonly List<RookBlock> hanging = new List<RookBlock>(), mine = new List<RookBlock>();

        /// <summary>That rook's blocks which hang in the air (on nothing, or on others of them), from the lowest up: what a right click
        /// brings down (any PC; the list is used again by the next call).</summary>
        public static List<RookBlock> Hanging(RagdollPawn by)
        {
            hanging.Clear();
            mine.Clear();
            foreach (var b in All) if (b.owner == by && b.state == RookBlock.Stands) mine.Add(b);
            mine.Sort((p, q) => p.y.CompareTo(q.y));
            foreach (var b in mine)
            {
                if (FloorAt(b.x, b.z, b.y + 0.2f, 0.27f, false, out _)) continue;
                bool held = false;
                foreach (var under in All)
                    if (under != b && under.state != RookBlock.Falls && under.x == b.x && under.z == b.z && !hanging.Contains(under) && Mathf.Abs(under.Top - b.y) < 0.07f) { held = true; break; }
                if (!held) hanging.Add(b);
            }
            return hanging;
        }

        /// <summary>The host's: all that rook has put gets its weight, and what hangs comes down at once.</summary>
        public static int DropAll(RagdollPawn by)
        {
            if (Follows) return 0;
            var down = Hanging(by);
            foreach (var b in down) Drop(b);
            foreach (var b in mine) b.heavy = true;
            if (down.Count > 0) Changed = true;
            return down.Count;
        }

        /// <summary>Gone, in bits (the host's word; on the other PCs when it is told).</summary>
        public static void Break(RookBlock b, bool quiet = false)
        {
            if (b == null || !All.Remove(b)) return;
            foreach (var p in b.through) if (p != null && b.box != null) p.IgnoreBody(b.box, false);
            if (b.box != null) of.Remove(b.box);
            Changed = true;
            Happened?.Invoke(quiet ? RookMoment.Gone : RookMoment.Broken, b);
            if (b.go != null) Destroy(b.go);
        }

        void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime;
            for (int i = Prints.Count - 1; i >= 0; i--)
            {
                var p = Prints[i];
                p.age += dt;
                if (!Follows ? p.who == null || !p.who.RookPrinted : p.age > RookBuildFeel.PrintSeconds + 1f)
                {
                    Prints.RemoveAt(i);
                    Changed = true;
                }
            }
            for (int i = All.Count - 1; i >= 0; i--)
            {
                if (i >= All.Count) continue;
                var b = All[i];
                b.age += dt;
                if (b.state != RookBlock.Stands) FallStep(b, dt);
                else if (!Follows) StandStep(b, dt);
                else if (b.mine && Time.time > b.mineUntil) Break(b, true);   // (the host has not taken it)
            }
        }

        void StandStep(RookBlock b, float dt)
        {
            if (b.fallAt >= 0f && (b.fallAt -= dt) < 0f)
            {
                b.fallAt = -1f;
                b.state = RookBlock.Shakes;
                b.stateT = 0f;
                Changed = true;
                Happened?.Invoke(RookMoment.Shakes, b);
                return;
            }
            if (b.age >= RookBuildFeel.BlockLife || b.breakAt >= 0f && b.age >= b.breakAt)
            {
                Break(b);
                return;
            }
            LeanStep(b, dt);
        }

        /// <summary>Who leans on it, runs into it, is in it; what of the course has come into it.</summary>
        void LeanStep(RookBlock b, float dt)
        {
            Vector3 c = b.Centre;
            float half = S * 0.5f, press = 0f;
            bool gone = false;
            foreach (var p in RagdollPawn.All)
            {
                if (p == null || p.bodies == null || p.RookPrinted) continue;
                Vector3 hips = p.Hips.position;
                float dx = Mathf.Max(0f, Mathf.Abs(hips.x - c.x) - half), dz = Mathf.Max(0f, Mathf.Abs(hips.z - c.z) - half);
                float big = p.GiantNow ? p.GiantScale : 1f;
                float near = Mathf.Sqrt(dx * dx + dz * dz);
                if (near > 0.45f * big + 0.35f) continue;
                // (Standing or lying on it, jumping over it, or under it: not at it.)
                if (hips.y - 0.1f * big > b.Top || Mathf.Max(hips.y + 0.25f, p.BuildHead.y + 0.19f * big) < b.y + 0.03f) continue;
                if (p.GiantNow)
                {
                    gone = true;
                    break;
                }
                if (b.through.Contains(p)) continue;
                // In it: where it was put back by its checkpoint, or pressed in by something heavier.
                if (Mathf.Abs(hips.x - c.x) < half - 0.1f && Mathf.Abs(hips.z - c.z) < half - 0.1f && hips.y > b.y + 0.05f && hips.y < b.Top - 0.1f)
                {
                    gone = true;
                    break;
                }
                Vector3 to = new Vector3(c.x - hips.x, 0f, c.z - hips.z);
                Vector3 v = p.Hips.linearVelocity;
                float into = to.sqrMagnitude > 1e-4f ? Vector3.Dot(new Vector3(v.x, 0f, v.z), to.normalized) : 0f;
                if (into > RookBuildFeel.HardSpeed || p.Diving && into > 2f && !(p == b.owner && p.RookBuilding))
                {
                    gone = true;
                    break;
                }
                if (near > 0.42f || p.Climbing || p.State != PawnState.Active) continue;
                Vector3 keys = p.GivenMove;
                keys.y = 0f;
                // (Towards its nearest face, not its middle: along a wall of them only the one walked into gives way.)
                Vector3 face = new Vector3(Mathf.Clamp(hips.x, c.x - half, c.x + half) - hips.x, 0f, Mathf.Clamp(hips.z, c.z - half, c.z + half) - hips.z);
                if (keys.sqrMagnitude < 0.1f || face.sqrMagnitude < 1e-5f || Vector3.Dot(keys.normalized, face.normalized) < 0.5f) continue;
                if (p == b.owner && p.RookBuilding) continue;
                bool foe = b.owner == null || Teams.AreEnemies(b.owner.Team, p.Team);
                press += dt / (foe ? RookBuildFeel.PushFoe : RookBuildFeel.PushMate);
            }
            if (!gone && (b.looked -= dt) <= 0f)
            {
                b.looked = 0.1f;
                gone = Filled(c, 0.24f, 0.3f);   // (a machine of the course has moved into it)
                LetThrough(b);
                if (!gone && b.heavy && !Rests(b)) Drop(b);
            }
            if (gone)
            {
                Break(b);
                return;
            }
            int was = Stage(b.crack);
            b.crack = press > 0f ? b.crack + press : Mathf.Max(0f, b.crack - dt * 0.8f);
            if (b.crack >= 1f) Break(b);
            else if (Stage(b.crack) != was) Changed = true;
        }

        public static int Stage(float worn) => Mathf.Clamp(Mathf.FloorToInt(worn * 4f), 0, 3);

        /// <summary>A team mate it came down on is let out of it before it is solid to them again.</summary>
        static void LetThrough(RookBlock b)
        {
            for (int i = b.through.Count - 1; i >= 0; i--)
            {
                var p = b.through[i];
                if (p != null && p.bodies != null)
                {
                    Vector3 hips = p.Hips.position, c = b.Centre;
                    bool clear = Mathf.Abs(hips.x - c.x) > S * 0.5f + 0.3f || Mathf.Abs(hips.z - c.z) > S * 0.5f + 0.3f || hips.y > b.Top + 0.2f;
                    if (!clear)
                    {
                        if (b.age - b.throughAt < 1.2f) continue;
                        b.breakAt = b.age;   // (cannot get out: it gives way)
                    }
                    p.IgnoreBody(b.box, false);
                }
                b.through.RemoveAt(i);
            }
        }

        // ---------------------------------------------------------------- the fall

        void FallStep(RookBlock b, float dt)
        {
            b.stateT += dt;
            if (b.state == RookBlock.Shakes)
            {
                if (b.stateT < RookBuildFeel.FallShake + (Follows ? Behind : 0f)) return;
                // (Told a little late, another PC's is that much further on its way.)
                float on = Follows ? Mathf.Clamp(b.stateT - RookBuildFeel.FallShake - Behind, 0f, 0.1f) : 0f;
                b.state = RookBlock.Falls;
                b.stateT = 0f;
                b.speed = 1.5f + RookBuildFeel.FallPull * on;
                b.y -= (1.5f + 0.5f * RookBuildFeel.FallPull * on) * on;
                if (b.box != null) b.box.enabled = false;
                Changed = true;
            }
            b.speed = Mathf.Min(RookBuildFeel.FallMost, b.speed + RookBuildFeel.FallPull * dt);
            float was = b.y, to = b.y - b.speed * dt, floor;
            bool land = false;
            if (Follows && !float.IsNaN(b.landY)) land = to <= (floor = b.landY);
            else if (FloorAt(b.x, b.z, was + 0.25f, 0.25f + (was - to), true, out floor, b)) land = to <= floor;
            if (!Follows && Crush(b, was, land ? floor : to))
            {
                Break(b);
                return;
            }
            if (land)
            {
                b.y = floor;
                b.state = RookBlock.Stands;
                b.stateT = b.speed = 0f;
                b.landY = float.NaN;
                if (b.box != null) b.box.enabled = true;
                Move(b);
                b.age = Mathf.Max(b.age, RookBuildFeel.BlockLife - RookBuildFeel.FallenLife);
                Changed = true;
                Happened?.Invoke(RookMoment.Landed, b);
                if (!Follows) Thud(b);
                return;
            }
            b.y = to;
            Move(b);
            if (b.stateT > 4f) Break(b, true);   // (into the abyss)
        }

        static void Move(RookBlock b)
        {
            if (b.go != null) b.go.transform.position = b.Centre;
        }

        /// <summary>Who is under it this step: an enemy goes into the floor in the shape it is in, a team mate is shouldered aside. True:
        /// it broke on somebody (a giant).</summary>
        static bool Crush(RookBlock b, float was, float to)
        {
            Vector3 c = b.Centre;
            foreach (var p in RagdollPawn.All)
            {
                if (p == null || p.bodies == null || b.met.Contains(p) || p.RookPrinted) continue;
                Vector3 hips = p.Hips.position;
                float big = p.GiantNow ? p.GiantScale : 1f, near = RookBuildFeel.CrushNear + (big - 1f) * 0.3f;
                if (Mathf.Abs(hips.x - c.x) > near || Mathf.Abs(hips.z - c.z) > near) continue;
                float head = Mathf.Max(hips.y + 0.25f * big, p.BuildHead.y + 0.19f * big), feet = hips.y - 0.35f * big;
                if (to > head || was + 0.3f < feet) continue;
                b.met.Add(p);
                if (p.GiantNow) return true;
                bool foe = b.owner == null || b.owner != p && Teams.AreEnemies(b.owner.Team, p.Team);
                if (foe && p.RookPress(b.owner, c)) continue;
                p.RookShoulder(c, foe);
                if (!b.through.Contains(p))
                {
                    p.IgnoreBody(b.box, true);
                    b.through.Add(p);
                    b.throughAt = b.age;
                }
            }
            return false;
        }

        static void Thud(RookBlock b)
        {
            // Whatever lies over somebody in the floor goes to bits in a moment, so that the print is seen and the way out is open.
            foreach (var p in Prints)
            {
                if (p.who == null || Mathf.Abs(b.y - p.at.y) > S * 4f) continue;
                Vector3 c = b.Centre;
                bool over = false;
                for (float along = -0.45f; along < 0.9f && !over; along += 0.3f)
                {
                    Vector3 q = p.at + p.head * along;
                    over = Mathf.Abs(q.x - c.x) < S * 0.5f + 0.2f && Mathf.Abs(q.z - c.z) < S * 0.5f + 0.2f;
                }
                if (over) b.breakAt = b.age + Mathf.Max(0.12f, RookBuildFeel.PrintUnder - p.age);
            }
            foreach (var p in RagdollPawn.All)
            {
                if (p == null || p.bodies == null || p.NetworkPuppet || p.RookPrinted || !p.Grounded || p.State != PawnState.Active) continue;
                if (b.owner == null || !Teams.AreEnemies(b.owner.Team, p.Team) || p.SkillUntargetable) continue;
                Vector3 to = p.FeetPoint - new Vector3(b.Centre.x, b.y, b.Centre.z);
                if (Mathf.Abs(to.y) > 0.6f || new Vector3(to.x, 0f, to.z).magnitude > RookBuildFeel.ThudNear) continue;
                p.Stagger(RookBuildFeel.ThudStagger);
            }
            b.met.Clear();
        }

        // ---------------------------------------------------------------- another PC's own rook

        /// <summary>Another PC: its rook's block stands here at once; the host's word on it is on its way.</summary>
        public static RookBlock Guess(RagdollPawn by, int x, float y, int z)
        {
            if (Current == null) return null;
            if (++nextTag == 0) nextTag = 1;
            var b = new RookBlock { owner = by, black = by.Team == Teams.Black, x = x, y = y, z = z, tag = nextTag, mine = true, mineUntil = Time.time + 1f };
            Stand(b);
            All.Add(b);
            Happened?.Invoke(RookMoment.Placed, b);
            return b;
        }

        /// <summary>This PC runs the match now: what it was told of goes on here.</summary>
        public static void TakeOver()
        {
            if (!Follows) return;
            Follows = false;
            Behind = 0f;
            for (int i = All.Count - 1; i >= 0; i--) if (All[i].mine) Break(All[i], true);
            foreach (var p in RagdollPawn.All) if (p != null) p.RookBuildTaken();
            foreach (var p in Prints) if (p.who != null) p.who.RookPrintTaken(p.at);
            Prints.Clear();
            Changed = true;
        }

        // ---------------------------------------------------------------- the wire

        const int Head = 4, BlockBytes = 14, BuilderBytes = 3, PrintBytes = 16;
        const int BuildersMost = 10, PrintsMost = 8;
        const float StateStep = 200f;   // (a second)

        static void Put(byte[] b, ref int at, int v)
        {
            b[at++] = (byte)(v & 0xFF);
            b[at++] = (byte)((v >> 8) & 0xFF);
        }

        static short Take(byte[] b, ref int at)
        {
            short v = (short)(b[at] | (b[at + 1] << 8));
            at += 2;
            return v;
        }

        static void Put(byte[] b, ref int at, float v)
        {
            Buffer.BlockCopy(BitConverter.GetBytes(v), 0, b, at, 4);
            at += 4;
        }

        static float TakeFloat(byte[] b, ref int at)
        {
            float v = BitConverter.ToSingle(b, at);
            at += 4;
            return float.IsNaN(v) || float.IsInfinity(v) ? 0f : v;
        }

        /// <summary>Everything there is, after the packet's number: the blocks, who builds, who is pressed into the floor.
        /// <paramref name="numberOf"/>: a piece's number in the match (255: none).</summary>
        public static byte[] Write(byte number, IReadOnlyList<RagdollPawn> pawns, Func<RagdollPawn, int> numberOf)
        {
            int blocks = Mathf.Min(All.Count, Most), builders = 0, prints = Mathf.Min(Prints.Count, PrintsMost);
            foreach (var p in pawns) if (p != null && p.RookBuilding && builders < BuildersMost) builders++;
            var b = new byte[Head + blocks * BlockBytes + builders * BuilderBytes + prints * PrintBytes];
            byte Of(RagdollPawn p)
            {
                int n = p != null ? numberOf(p) : 255;
                return (byte)(n >= 0 && n < 255 ? n : 255);
            }
            int at = 0;
            b[at++] = number;
            b[at++] = (byte)blocks;
            b[at++] = (byte)builders;
            b[at++] = (byte)prints;
            for (int i = 0; i < blocks; i++)
            {
                var t = All[i];
                Put(b, ref at, (int)t.uid);
                b[at++] = Of(t.owner);
                b[at++] = (byte)(t.state | (Stage(t.crack) << 2) | (t.black ? 16 : 0) | (t.heavy ? 32 : 0));
                b[at++] = t.tag;
                Put(b, ref at, t.x);
                Put(b, ref at, t.z);
                Put(b, ref at, t.y);
                // (How old it is; one on its way down says how long it has been in that state instead.)
                b[at++] = (byte)Mathf.Clamp(Mathf.RoundToInt(t.state == RookBlock.Stands ? t.age * 10f : t.stateT * StateStep), 0, 255);
            }
            foreach (var p in pawns)
            {
                if (p == null || !p.RookBuilding || builders-- <= 0) continue;
                b[at++] = Of(p);
                b[at++] = (byte)Mathf.Clamp(p.RookBuildBlocks, 0, 255);
                b[at++] = (byte)Mathf.Clamp(Mathf.CeilToInt(p.RookBuildLeft * 10f), 1, 255);
            }
            for (int i = 0; i < prints; i++)
            {
                var t = Prints[i];
                b[at++] = Of(t.who);
                b[at++] = (byte)Mathf.Clamp(Mathf.RoundToInt(t.age * 50f), 0, 255);
                Put(b, ref at, t.at.x);
                Put(b, ref at, t.at.y);
                Put(b, ref at, t.at.z);
                Put(b, ref at, Mathf.RoundToInt(Mathf.Atan2(t.head.x, t.head.z) * 1000f));
            }
            return b;
        }

        static readonly HashSet<ushort> told = new HashSet<ushort>();

        /// <summary>The host's list taken over (another PC). False for a packet that does not hold together (nothing changed then).
        /// <paramref name="self"/>: the piece played here.</summary>
        public static bool Read(byte[] b, IReadOnlyList<RagdollPawn> pawns, Func<int, RagdollPawn> pawnOf, RagdollPawn self)
        {
            if (Current == null || b == null || b.Length < Head) return false;
            int blocks = b[1], builders = b[2], prints = b[3];
            if (blocks > Most || builders > BuildersMost || prints > PrintsMost
                || b.Length != Head + blocks * BlockBytes + builders * BuilderBytes + prints * PrintBytes) return false;
            int at = Head;
            told.Clear();
            for (int i = 0; i < blocks; i++)
            {
                ushort uid = (ushort)Take(b, ref at);
                var owner = pawnOf(b[at++]);
                byte flags = b[at++], tag = b[at++];
                int x = Take(b, ref at), z = Take(b, ref at);
                float y = TakeFloat(b, ref at), time = b[at++];
                byte state = (byte)Mathf.Min(flags & 3, RookBlock.Falls);
                float age = state == RookBlock.Stands ? time / 10f : 0f;
                told.Add(uid);
                var t = Find(uid);
                if (t == null && tag != 0 && self != null && owner == self)
                    foreach (var each in All) if (each.mine && each.tag == tag) { t = each; break; }
                if (t == null)
                {
                    t = new RookBlock { uid = uid, owner = owner, black = (flags & 16) != 0, x = x, y = y, z = z, tag = tag, age = age };
                    Stand(t);
                    All.Add(t);
                    if (age < 0.7f) Happened?.Invoke(RookMoment.Placed, t);
                }
                else if (t.mine)
                {
                    t.mine = false;
                    t.uid = uid;
                }
                if (uid > nextUid || nextUid - uid > 30000) nextUid = uid;
                t.owner = owner;
                t.heavy = (flags & 32) != 0;
                if (state == RookBlock.Stands && Mathf.Abs(t.age - age) > 0.3f) t.age = age;
                t.crack = ((flags >> 2) & 3) / 4f + 0.01f;
                if ((flags & 12) == 0) t.crack = 0f;
                if (state != RookBlock.Stands)
                {
                    if (t.state == RookBlock.Stands)
                    {
                        t.state = RookBlock.Shakes;
                        t.stateT = time / StateStep + (state == RookBlock.Falls ? RookBuildFeel.FallShake : 0f);
                        t.landY = float.NaN;
                        Happened?.Invoke(RookMoment.Shakes, t);
                    }
                }
                else if (t.state != RookBlock.Stands) t.landY = y;
                else if (t.x != x || t.z != z || Mathf.Abs(t.y - y) > 0.002f)
                {
                    // (Its fall never came here: down it goes now.)
                    bool fell = t.x == x && t.z == z && t.y - y > 0.05f;
                    t.x = x;
                    t.z = z;
                    if (fell)
                    {
                        t.state = RookBlock.Falls;
                        t.stateT = 0f;
                        t.speed = 6f;
                        t.landY = y;
                        if (t.box != null) t.box.enabled = false;
                    }
                    else
                    {
                        t.y = y;
                        Move(t);
                    }
                }
            }
            for (int i = All.Count - 1; i >= 0; i--)
                if (!All[i].mine && !told.Contains(All[i].uid)) Break(All[i]);
            foreach (var p in pawns) if (p != null) p.SeeRookBuild(false, 0, 0f);
            for (int i = 0; i < builders; i++)
            {
                var p = pawnOf(b[at]);
                if (p != null) p.SeeRookBuild(true, b[at + 1], b[at + 2] / 10f);
                at += BuilderBytes;
            }
            for (int i = 0; i < prints; i++)
            {
                var who = pawnOf(b[at++]);
                float age = b[at++] / 50f;
                var spot = new Vector3(TakeFloat(b, ref at), TakeFloat(b, ref at), TakeFloat(b, ref at));
                float turn = Take(b, ref at) / 1000f;
                if (who == null) continue;
                RookPrint t = null;
                foreach (var each in Prints) if (each.who == who && (each.at - spot).sqrMagnitude < 0.01f) { t = each; break; }
                if (t == null) Prints.Add(t = new RookPrint { who = who, at = spot });
                t.head = new Vector3(Mathf.Sin(turn), 0f, Mathf.Cos(turn));
                t.age = age;
            }
            return true;
        }
    }
}
