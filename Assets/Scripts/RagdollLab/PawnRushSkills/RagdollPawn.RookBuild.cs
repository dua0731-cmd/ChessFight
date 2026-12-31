using System.Collections.Generic;
using ChessFight.Game;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>What the building rook looks at, found every frame on its player's own PC.</summary>
    public struct RookAim
    {
        /// <summary>There is a cell to speak of; may a block go there.</summary>
        public bool on;
        public int x, z;
        public float y;
        public RookBlocks.Why why;
        /// <summary>Under its own feet: it goes up with it.</summary>
        public bool under;
        /// <summary>Where the look met it (of a blocks' top, not of the cell under it).</summary>
        public Vector3 at;
        /// <summary>Against a block's face (0 no, 1 its top or its foot, or the floor going on over a drop, 2 a side): a held click goes on
        /// in that plane.</summary>
        public byte face;
        public int faceAxis;
        /// <summary>Over a drop, level with the floor it stands on.</summary>
        public bool bridge;
    }

    /// <summary>The grid before the building rook: a wall of cells across the way it looks, a roof over that, both on the rows of the floor
    /// it stands on.</summary>
    public struct RookGrid
    {
        public bool on;
        /// <summary>0: the wall stands across x, 2: across z; the side the rook looks to; the wall's cells there.</summary>
        public int axis, side, cell;
        /// <summary>The foot of the lowest row; how many rows up the roof is.</summary>
        public float foot;
        public int roof;
        public float RoofAt => foot + roof * RookBlocks.S;
        /// <summary>The wall's face towards the rook.</summary>
        public float WallAt => (cell + (side > 0 ? 0 : 1)) * RookBlocks.S;
    }

    /// <summary>
    /// The rook's build mode (R1260; dy 2026-12-30 and 12-31, the words are in Docs/Project/REQUIREMENTS.md). The skill key: for a
    /// while a grid stands before it, a wall of cells and a roof, and the left click puts a stone block into the cell it looks at
    /// ("챱"), in the empty air as well, or against the face of another as in Minecraft; held, it goes on along the way it looks and
    /// walks. The right click gives all of them their weight: whatever hangs comes down at once. The blocks are RookBlocks'; this is
    /// the hand that puts them, and what becomes of an enemy one of them lands on: not flat (that is the knight's alone) but pressed
    /// into the floor in the shape it was in, stuck there, and out again with a pop.
    /// </summary>
    public partial class RagdollPawn
    {
        // The mode, on the PC that runs the skills.
        bool rbOn;
        float rbLeft, rbIdle, rbTokens;
        int rbBlocks, rbSlot;
        // ... and as another PC is told of it (RookBlocks.Read).
        bool rbSeenOn;
        float rbSeenLeft;
        int rbSeenBlocks;

        public Vector3 BuildChest => bodies[(int)BodyId.Chest].position;
        public Vector3 BuildHead => bodies[(int)BodyId.Head].position;
        /// <summary>Its own feet, not the floor under them.</summary>
        public float BuildFeet => bodies[0].position.y - standHeight;

        /// <summary>In the build mode (any PC); the time and the blocks it has left.</summary>
        public bool RookBuilding => NetworkPuppet ? rbSeenOn : rbOn;
        public float RookBuildLeft => NetworkPuppet ? rbSeenLeft : rbLeft;
        public int RookBuildBlocks
        {
            get
            {
                if (!NetworkPuppet) return rbBlocks;
                int own = rbSeenBlocks;
                foreach (var b in RookBlocks.All) if (b.mine && b.owner == this) own--;
                return Mathf.Max(0, own);
            }
        }

        public void SeeRookBuild(bool on, int blocks, float left)
        {
            rbSeenOn = on;
            rbSeenBlocks = blocks;
            rbSeenLeft = left;
        }

        void UpdateRookBuild(PawnRushSkillParams s, bool press, float dt)
        {
            if (!press) return;
            if (rbOn)
            {
                if (rbLeft < RookBuildFeel.ModeSeconds - 0.4f) RookBuildEnd(s);
                return;
            }
            if (RookBlocks.Current == null || planPhase != PlanPhase.None || !CanStartSkill(true)) return;
            SkillUses++;
            rbOn = true;
            rbSlot = cdSlot;
            rbLeft = RookBuildFeel.ModeSeconds;
            rbBlocks = RookBuildFeel.Blocks;
            rbIdle = 0f;
            rbTokens = 3f;
            LetGo(0.2f);
            SkillDetail = Loc.T("건축 모드");
            RookBlocks.Changed = true;
        }

        /// <summary>Every step, the host's (UpdateSetFourStates).</summary>
        void StepRookBuild(PawnRushSkillParams s, float dt)
        {
            RookRiseStep(dt);
            if (!rbOn) return;
            rbLeft -= dt;
            rbTokens = Mathf.Min(4f, rbTokens + dt * 10f);
            rbIdle = rbBlocks > 0 ? 0f : rbIdle + dt;
            // (All put: a moment more, for the right click.)
            if (rbLeft <= 0f || rbIdle > 4f || Floating || skillGuardLeft > 0f || piece != PieceKind.Rook || planPhase != PlanPhase.None) RookBuildEnd(s);
        }

        void RookBuildEnd(PawnRushSkillParams s)
        {
            if (!rbOn) return;
            rbOn = false;
            if (s != null) KrCooldown(rbSlot, PawnRushSkillIds.RookBuild, s);
            RookBlocks.Changed = true;
        }

        /// <summary>Before the run (SetFourKeys): both clicks are the builder's, no dive and no grab.</summary>
        void RookBuildKeys()
        {
            if (!rbOn) return;
            input.shove = input.shoveHeld = input.grab = false;
        }

        void ClearRookBuild()
        {
            if (rbOn) RookBlocks.Changed = true;
            rbOn = rbSeenOn = false;
            rbHere = false;
            rbRise = null;
        }

        // ---------------------------------------------------------------- the player's own PC: looking and clicking

        bool rbHere, rbLeftWas, rbRightWas;
        float rbNextPlace, rbHangLook;
        RookAim rbAim;
        RookGrid rbGrid;
        // A held click: how it goes on (0 over the grid and the floor, 1 on the level, 2 in the plane it began in, 3 up under its own
        // feet), and what it has gone over.
        byte rbStroke;
        int rbStrokeAxis, rbStrokeCell;
        float rbStrokeY, rbStrokeAt;
        readonly List<(int x, float y, int z)> rbQueue = new List<(int x, float y, int z)>();

        /// <summary>What it looks at now, and the grid it looks through (its player's PC only).</summary>
        public RookAim RookLooks => rbHere ? rbAim : default;
        public RookGrid RookLattice => rbHere ? rbGrid : default;
        /// <summary>How many of its blocks a right click would bring down (its player's PC, looked up five times a second).</summary>
        public int RookHangs { get; private set; }
        /// <summary>When a click last did something, or could not (Time.time; the crosshair).</summary>
        public float RookClickAt { get; private set; } = -10f;
        public float RookDeniedAt { get; private set; } = -10f;

        /// <summary>Every frame on the PC of the one who plays it, with the keys as given: what the clicks do in the build mode. A PC
        /// that does not run the match draws its block at once and asks the host.</summary>
        public void RookBuildLocal(PawnInput now)
        {
            if (!RookBuilding || RookBlocks.Current == null || bodies == null)
            {
                rbHere = false;
                return;
            }
            bool left = now.shove || now.shoveHeld, right = now.grab;
            if (!rbHere)
            {
                // (Buttons down since before are not the builder's.)
                rbHere = true;
                rbGrid.on = false;
                rbLeftWas = left;
                rbRightWas = right;
                rbNextPlace = left ? float.MaxValue : 0f;
                rbQueue.Clear();
                RookHangs = 0;
            }
            float t = Time.time;
            bool able = State == PawnState.Active && !Climbing && !Floating && !RookPrinted && CurrentCc != Cc4.Frozen && !BeingHeld;
            bool pressed = left && !rbLeftWas, on = left && !pressed && rbNextPlace < float.MaxValue;
            if (!left && rbLeftWas && rbNextPlace == float.MaxValue) rbNextPlace = 0f;
            if (!on) rbStroke = 0;
            RookLattices();
            rbAim = RookLook(on);
            if (!able) rbQueue.Clear();
            else if (pressed)
            {
                if (rbAim.on && rbAim.why == RookBlocks.Why.Fine)
                {
                    rbStroke = rbAim.under ? (byte)3 : rbAim.face;
                    rbStrokeAxis = rbAim.faceAxis;
                    rbStrokeCell = rbAim.faceAxis == 0 ? rbAim.x : rbAim.z;
                    rbStrokeY = rbAim.y;
                    rbStrokeAt = rbAim.at.y;
                    // (A held click on its own feet goes up block by block, a slow one is one.)
                    float next = t + (rbAim.under ? RookBuildFeel.RiseEvery : RookBuildFeel.PlaceEvery);
                    RookAsk(RookBlocks.AskPlace, rbAim.x, rbAim.y, rbAim.z, 0);
                    rbNextPlace = next;
                }
                else
                {
                    RookDeniedAt = t;
                    rbNextPlace = t + RookBuildFeel.PlaceEvery;
                }
            }
            else
            {
                // Over how many cells it sweeps, they come one after another.
                if (on && rbAim.on && rbAim.why == RookBlocks.Why.Fine)
                {
                    if (rbAim.under)
                    {
                        if (t >= rbNextPlace)
                        {
                            RookAsk(RookBlocks.AskPlace, rbAim.x, rbAim.y, rbAim.z, 0);
                            rbNextPlace = t + RookBuildFeel.RiseEvery;
                        }
                    }
                    else if (rbQueue.Count < 8 && !RookQueued(rbAim)) rbQueue.Add((rbAim.x, rbAim.y, rbAim.z));
                }
                while (rbQueue.Count > 0 && t >= rbNextPlace)
                {
                    var q = rbQueue[0];
                    rbQueue.RemoveAt(0);
                    if (RookBuildBlocks <= 0 || RookBlocks.Check(this, q.x, q.y, q.z, 0.4f) != RookBlocks.Why.Fine) continue;
                    RookAsk(RookBlocks.AskPlace, q.x, q.y, q.z, 0);
                    rbNextPlace = t + RookBuildFeel.PlaceEvery;
                }
            }
            if (t >= rbHangLook || right && !rbRightWas)
            {
                rbHangLook = t + 0.2f;
                RookHangs = RookBlocks.Hanging(this).Count;
            }
            if (right && !rbRightWas && able)
            {
                if (RookHangs > 0) RookAsk(RookBlocks.AskDropAll, 0, 0f, 0, 0);
                else RookDeniedAt = t;
            }
            rbLeftWas = left;
            rbRightWas = right;
        }

        bool RookQueued(RookAim a)
        {
            foreach (var q in rbQueue) if (q.x == a.x && q.z == a.z && Mathf.Abs(q.y - a.y) < 0.5f) return true;
            return false;
        }

        void RookAsk(byte what, int x, float y, int z, ushort uid)
        {
            RookClickAt = Time.time;
            if (!NetworkPuppet)
            {
                RookAsked(what, x, y, z, 0, 0.1f);
                return;
            }
            byte tag = 0;
            if (what == RookBlocks.AskPlace)
            {
                var b = RookBlocks.Guess(this, x, y, z);
                if (b == null) return;
                tag = b.tag;
            }
            else foreach (var b in RookBlocks.Hanging(this)) b.askedUntil = Time.time + 0.8f;
            RookBlocks.Asks?.Invoke(what, x, y, z, uid, tag);
        }

        /// <summary>The host's: its player asks for this (<see cref="RookBlocks.AskPlace"/>, <see cref="RookBlocks.AskDropAll"/>).
        /// <paramref name="slack"/>: how late it may be heard (RookBlocks.Check).</summary>
        public void RookAsked(byte what, int x, float y, int z, byte tag, float slack)
        {
            if (NetworkPuppet || !rbOn || bodies == null || State != PawnState.Active || Climbing || CurrentCc == Cc4.Frozen) return;
            if (what == RookBlocks.AskDropAll)
            {
                if (RookBlocks.DropAll(this) > 0) RookHandTo(BuildChest + Vector3.down + 0.3f * facing);
                return;
            }
            if (what != RookBlocks.AskPlace || rbBlocks <= 0 || rbTokens < 1f || RookBlocks.Check(this, x, y, z, slack) != RookBlocks.Why.Fine) return;
            rbTokens -= 1f;
            rbBlocks--;
            var b = RookBlocks.Place(this, x, y, z, tag);
            if (b == null) return;
            RookHandTo(b.Centre);
            RookOnto(b);
        }

        /// <summary>The right hand goes out to where the block went; standing still, it turns there.</summary>
        void RookHandTo(Vector3 at)
        {
            Vector3 to = at - BuildChest;
            if (Flat(givenMove).sqrMagnitude < 0.04f && Flat(to).sqrMagnitude > 0.2f) Face(Flat(to));
            var hand = bodies[(int)BodyId.HandR];
            if (!hand.isKinematic) hand.linearVelocity += to.normalized * 5f + Vector3.up * 1.5f;
        }

        RookBlock rbRise;
        float rbRiseT;

        /// <summary>A block under its own feet: it comes up out of the floor with the rook on it.</summary>
        void RookOnto(RookBlock b)
        {
            Vector3 hips = bodies[0].position, c = b.Centre;
            float near = RookBlocks.S * 0.5f + 0.22f;
            if (Mathf.Abs(hips.x - c.x) > near || Mathf.Abs(hips.z - c.z) > near || BuildFeet > b.Top || BuildFeet < b.y - 0.6f) return;
            rbRise = b;
            rbRiseT = 0f;
            // (Not solid to it till it stands on it: RookBlocks.LetThrough.)
            IgnoreBody(b.box, true);
            b.through.Add(this);
            b.throughAt = b.age;
        }

        void RookRiseStep(float dt)
        {
            var b = rbRise;
            if (b == null) return;
            float up = b.Top + 0.02f - BuildFeet;
            if (up <= 0.003f || b.go == null || b.state != RookBlock.Stands || State != PawnState.Active || (rbRiseT += dt) > 0.6f)
            {
                rbRise = null;
                return;
            }
            up = Mathf.Min(up, RookBuildFeel.RiseSpeed * dt);
            foreach (var rb in bodies)
            {
                rb.position += Vector3.up * up;
                if (!rb.isKinematic && rb.linearVelocity.y < 0f) rb.linearVelocity = Flat(rb.linearVelocity);
            }
            anchorPos += Vector3.up * up;
            anchor.position = anchorPos;
        }

        // ---------------------------------------------------------------- where it looks

        static readonly RaycastHit[] rbHits = new RaycastHit[48];

        void RookEye(out Vector3 from, out Vector3 way)
        {
            var cam = RookBlocks.Eye;
            if (cam != null && IsSelf)
            {
                from = cam.transform.position;
                way = cam.transform.forward;
            }
            else
            {
                way = AimDir();
                from = DriveEye(this, way);
            }
        }

        /// <summary>The grid before it: the wall across the way it looks (it turns with the look, not at each small sway), the rows from
        /// the floor under it - or from the blocks round about, if they are nearly the same.</summary>
        void RookLattices()
        {
            RookEye(out _, out Vector3 way);
            const float S = RookBlocks.S;
            float ax = Mathf.Abs(way.x), az = Mathf.Abs(way.z);
            int axis = !rbGrid.on ? (ax > az ? 0 : 2) : rbGrid.axis == 0 ? (az > ax * 1.25f ? 2 : 0) : ax > az * 1.25f ? 0 : 2;
            int side = (axis == 0 ? way.x : way.z) >= 0f ? 1 : -1;
            Vector3 hips = bodies[0].position;
            float to = (axis == 0 ? hips.x : hips.z) + side * RookBuildFeel.GridAhead;
            if (!rbGrid.on || axis != rbGrid.axis || side != rbGrid.side || Mathf.Abs((rbGrid.cell + 0.5f) * S - to) > S * 0.62f) rbGrid.cell = RookBlocks.CellOf(to);
            rbGrid.axis = axis;
            rbGrid.side = side;
            bool found = RookBlocks.Ground(hips + Vector3.up * 0.1f, standHeight + 0.45f, out float floor);
            if (found || !rbGrid.on)
            {
                if (!found) floor = BuildFeet;
                rbGrid.foot = RookBlocks.Even(RookBlocks.CellOf(hips.x), floor, RookBlocks.CellOf(hips.z));
            }
            rbGrid.roof = RookBuildFeel.GridRoof;
            rbGrid.on = true;
        }

        RookAim RookLook(bool held)
        {
            var aim = new RookAim();
            const float S = RookBlocks.S, Far = 14f;
            RookEye(out Vector3 from, out Vector3 way);
            // From beside the rook on: what stands between it and the camera is not looked at.
            from += way * Mathf.Max(0f, Vector3.Dot(BuildHead - from, way) - 0.1f);

            if (held && rbStroke == 3)
            {
                aim.at = bodies[0].position;
                aim.x = RookBlocks.CellOf(aim.at.x);
                aim.y = rbGrid.foot;
                aim.z = RookBlocks.CellOf(aim.at.z);
                return RookSure(aim, false, true);
            }
            if (held && rbStroke != 0)
            {
                // It goes on in the plane of the face it began on.
                float up = rbStroke == 1 ? rbStrokeAt - from.y : 0f, along = rbStroke == 1 ? way.y : rbStrokeAxis == 0 ? way.x : way.z;
                if (rbStroke == 2) up = (rbStrokeCell + (along > 0f ? 0 : 1)) * S - (rbStrokeAxis == 0 ? from.x : from.z);
                float d = Mathf.Abs(along) > 0.03f ? up / along : -1f;
                if (d <= 0f || d > Far) return aim;
                aim.at = from + way * d;
                aim.x = rbStroke == 2 && rbStrokeAxis == 0 ? rbStrokeCell : RookBlocks.CellOf(aim.at.x);
                aim.z = rbStroke == 2 && rbStrokeAxis == 2 ? rbStrokeCell : RookBlocks.CellOf(aim.at.z);
                aim.y = rbStroke == 1 ? rbStrokeY : rbStrokeY + Mathf.Floor((aim.at.y - rbStrokeY) / S) * S;
                return RookSure(aim, false, false);
            }

            // The nearest of: the course, a block (a held click goes past those), the grid's wall, its roof, and over a drop its floor.
            int n = Physics.RaycastNonAlloc(from, way, rbHits, Far, ~0, QueryTriggerInteraction.Ignore);
            float best = Far;
            int what = 0;
            RaycastHit hit = default;
            for (int i = 0; i < n; i++)
            {
                var h = rbHits[i];
                if (h.distance >= best || (RookBlocks.BlockOf(h.collider) != null ? held : !RookBlocks.World(h.collider))) continue;
                best = h.distance;
                hit = h;
                what = 1;
            }
            float ahead = (rbGrid.axis == 0 ? way.x : way.z) * rbGrid.side;
            if (ahead > 0.05f)
            {
                float d = (rbGrid.WallAt - (rbGrid.axis == 0 ? from.x : from.z)) * rbGrid.side / ahead;
                // (The front of a block that stands in it is the block's.)
                if (d > 0f && d < best - 0.03f) { best = d; what = 2; }
            }
            if (way.y > 0.03f)
            {
                float d = (rbGrid.RoofAt - from.y) / way.y;
                if (d > 0f && d < best - 0.03f) { best = d; what = 3; }
            }
            if (way.y < -0.03f)
            {
                float d = (rbGrid.foot - from.y) / way.y;
                Vector3 p = from + way * d;
                if (d > 0f && d < best - 0.03f && !RookBlocks.FloorAt(RookBlocks.CellOf(p.x), RookBlocks.CellOf(p.z), p.y + 0.3f, 0.72f, true, out _)) { best = d; what = 4; }
            }
            if (what == 0) return aim;
            aim.at = from + way * best;
            if (what == 4)
            {
                aim.x = RookBlocks.CellOf(aim.at.x);
                aim.z = RookBlocks.CellOf(aim.at.z);
                aim.y = rbGrid.foot - S;
                aim.bridge = true;
                aim.face = 1;
                return RookSure(aim, false, !held);
            }
            if (what == 2)
            {
                aim.x = rbGrid.axis == 0 ? rbGrid.cell : RookBlocks.CellOf(aim.at.x);
                aim.z = rbGrid.axis == 2 ? rbGrid.cell : RookBlocks.CellOf(aim.at.z);
                aim.y = rbGrid.foot + Mathf.Clamp(Mathf.FloorToInt((aim.at.y - rbGrid.foot) / S), -3, rbGrid.roof) * S;
                return RookSure(aim, true, !held);
            }
            if (what == 3)
            {
                aim.x = RookBlocks.CellOf(aim.at.x);
                aim.z = RookBlocks.CellOf(aim.at.z);
                aim.y = rbGrid.RoofAt;
                return RookSure(aim, true, !held);
            }
            var block = RookBlocks.BlockOf(hit.collider);
            Vector3 face = hit.normal;
            if (block != null)
            {
                aim.x = block.x;
                aim.y = block.y;
                aim.z = block.z;
                aim.face = (byte)(Mathf.Abs(face.y) > 0.5f ? 1 : 2);
                Vector3 h = bodies[0].position, before = block.Centre + face * S;
                if (face.y > 0.5f) aim.y += S;
                else if (face.y < -0.5f) aim.y -= S;
                // (Right before it, no room for one between: on top of that one.)
                else if (Mathf.Abs(h.x - before.x) < S * 0.5f + 0.2f && Mathf.Abs(h.z - before.z) < S * 0.5f + 0.2f && BuildFeet < block.Top - 0.1f)
                {
                    for (int k = 0; k < 3 && RookBlocks.At(aim.x, aim.y, aim.z) != null; k++) aim.y += S;
                    aim.face = 0;
                }
                else if (Mathf.Abs(face.x) > Mathf.Abs(face.z)) aim.x += face.x > 0f ? 1 : -1;
                else
                {
                    aim.z += face.z > 0f ? 1 : -1;
                    aim.faceAxis = 2;
                }
                return RookSure(aim, face.y <= 0.5f, !held);
            }
            if (face.y > 0.5f)
            {
                aim.x = RookBlocks.CellOf(aim.at.x);
                aim.z = RookBlocks.CellOf(aim.at.z);
                aim.y = RookBlocks.FloorAt(aim.x, aim.z, aim.at.y + 0.5f, 0.7f, false, out float top) ? top : aim.at.y;
                // (On one that lies there already, not in it.)
                var there = RookBlocks.At(aim.x, aim.y, aim.z);
                if (there != null && !held) aim.y = there.Top;
                return RookSure(aim, false, !held);
            }
            if (face.y < -0.5f)
            {
                aim.x = RookBlocks.CellOf(aim.at.x);
                aim.z = RookBlocks.CellOf(aim.at.z);
                aim.y = rbGrid.foot + Mathf.Floor((aim.at.y + 0.15f - S - rbGrid.foot) / S) * S;
                return RookSure(aim, true, !held);
            }
            // Against a wall: the nearest cell that is clear of it.
            Vector3 off = Flat(face).normalized;
            for (int k = 0; k < 3; k++)
            {
                Vector3 p = aim.at + off * (S * (k == 0 ? 0.3f : k == 1 ? 0.6f : 1f));
                aim.x = RookBlocks.CellOf(p.x);
                aim.z = RookBlocks.CellOf(p.z);
                aim.y = rbGrid.foot + Mathf.Floor((aim.at.y - rbGrid.foot) / S) * S;
                aim = RookSure(aim, true, !held);
                if (aim.why != RookBlocks.Why.Buried && aim.why != RookBlocks.Why.Wall) break;
            }
            return aim;
        }

        /// <summary>A cell found: onto the floor or the block it nearly stands on, a little lower under a low roof; under its own feet,
        /// the column it stands in (<paramref name="feet"/>); and whether one may go there.</summary>
        RookAim RookSure(RookAim aim, bool settle, bool feet)
        {
            const float S = RookBlocks.S;
            aim.on = true;
            if (settle)
            {
                if (RookBlocks.Settles(aim.x, aim.y, aim.z, 0.42f, out float floor)) aim.y = floor;
                var t = RookBlocks.At(aim.x, aim.y, aim.z);
                if (t != null && t.Top < aim.y + S * 0.8f && aim.at.y > t.Top - 0.02f) aim.y = t.Top;
            }
            Vector3 hips = bodies[0].position, c = RookBlocks.CentreOf(aim.x, aim.y, aim.z);
            float own = S * 0.5f + 0.2f;
            if (feet && Mathf.Abs(hips.x - c.x) < own && Mathf.Abs(hips.z - c.z) < own && aim.y < BuildFeet + 0.25f)
            {
                aim.under = true;
                aim.face = 0;
                aim.x = RookBlocks.CellOf(hips.x);
                aim.z = RookBlocks.CellOf(hips.z);
                aim.y = RookBlocks.Ground(hips + Vector3.up * 0.1f, 2.6f, out float under) ? under : BuildFeet - S;
            }
            if (RookBuildBlocks <= 0)
            {
                aim.why = RookBlocks.Why.None;
                return aim;
            }
            aim.why = RookBlocks.Check(this, aim.x, aim.y, aim.z, 0f);
            for (float lower = 0.2f; settle && aim.why == RookBlocks.Why.Buried && aim.y > rbGrid.foot + S * 0.5f && lower < 0.65f; lower += 0.2f)
            {
                var why = RookBlocks.Check(this, aim.x, aim.y - lower, aim.z, 0f);
                if (why == RookBlocks.Why.Buried) continue;
                aim.y -= lower;
                aim.why = why;
            }
            return aim;
        }

        // ---------------------------------------------------------------- under a falling block

        bool rbPrinting, rbPrinted, rbPrintPosed;
        float rbPrintT, rbPrintPress, rbPrintAgain = -10f;
        Vector3 rbPrintAt, rbPrintHead, rbPrintUp, rbPrintLast;
        Transform rbPrintOn;
        Vector3 rbPrintLocal;
        readonly Quaternion[] rbPrintRot = new Quaternion[Count], rbPopRot = new Quaternion[Count];

        /// <summary>Pressed into the floor by a rook's block (any PC).</summary>
        public bool RookPrinted
        {
            get
            {
                if (!NetworkPuppet) return rbPrinting || rbPrinted && ccLeft > 0f && cc == Cc4.Frozen;
                foreach (var p in RookBlocks.Prints) if (p.who == this) return p.age < RookBuildFeel.PrintSeconds + 0.3f;
                return false;
            }
        }

        /// <summary>How it lies, as this PC draws it: x to its side, y towards its head, z its front.</summary>
        public Quaternion RookLies => bodies[0].transform.rotation * Quaternion.Inverse(bindRot[0]);

        /// <summary>The host's: an enemy rook's block comes down on it. The body stops as it is, limbs and all, and goes into the floor
        /// in that shape (its own hindrance: 멈춤 underneath, so nothing else takes meanwhile). False: it is guarded, or no floor is
        /// under it.</summary>
        public bool RookPress(RagdollPawn by, Vector3 middle)
        {
            if (NetworkPuppet || by == null || bodies == null || Time.time < rbPrintAgain || SkillUntargetable || Floating) return false;
            if (CurrentCc == Cc4.Frozen) return false;
            Vector3 hips = bodies[0].position;
            const float Within = RookBlocks.S * 0.5f - 0.2f;
            var spot = new Vector3(middle.x + Mathf.Clamp(hips.x - middle.x, -Within, Within), hips.y, middle.z + Mathf.Clamp(hips.z - middle.z, -Within, Within));
            if (!SolidRay(spot + Vector3.up * 0.1f, Vector3.down, 3.4f, out var floor) || floor.normal.y < 0.6f) return false;
            LetGo(0.3f);
            ReleaseHolders(0.5f);
            rbPrinting = true;
            bool took = GiveCc(Cc4.Frozen, RookBuildFeel.PrintSeconds, by, floor.point, PawnRushSkillIds.RookBuild);
            rbPrinting = false;
            if (!took) return false;
            rbPrinted = true;
            rbPrintPosed = false;
            rbPrintT = 0f;
            rbPrintPress = Mathf.Max(RookBuildFeel.PrintPress, (hips.y - floor.point.y - standHeight) / RookBuildFeel.FallMost);
            rbPrintAt = floor.point;
            rbPrintUp = floor.normal;
            rbPrintHead = RookRoom(floor.point, Flat(hips - by.bodies[0].position));
            // (A floor that moves takes it along.)
            rbPrintOn = floor.collider.attachedRigidbody != null || groundSurface != null ? floor.collider.transform : null;
            if (rbPrintOn != null) rbPrintLocal = rbPrintOn.InverseTransformPoint(rbPrintAt);
            foreach (var o in All) if (o != null && o != this) IgnorePiece(o, true);
            RookBlocks.Prints.Add(new RookPrint { who = this, at = rbPrintAt, head = rbPrintHead });
            RookBlocks.Changed = true;
            LastSkillHit = "건축 모드: 바닥에 찍힘";
            by.Log($"돌 블록 → {DisplayName}: 바닥에 찍힘");
            return true;
        }

        /// <summary>Which way the head goes: away from the rook if the floor is long enough there, else the way it is.</summary>
        Vector3 RookRoom(Vector3 floor, Vector3 away)
        {
            Vector3 first = away.sqrMagnitude > 0.01f ? away.normalized : -FlatDir(facing);
            foreach (float turn in new[] { 0f, 30f, -30f, 60f, -60f, 90f, -90f, 130f, -130f, 180f })
            {
                Vector3 way = Quaternion.AngleAxis(turn, Vector3.up) * first;
                if (Lies(way, 0.75f) && Lies(-way, 0.45f)) return way;
            }
            return first;

            bool Lies(Vector3 way, float far) =>
                !SolidRay(floor + Vector3.up * 0.3f, way, far, out _)
                && SolidRay(floor + way * far + Vector3.up * 0.3f, Vector3.down, 0.6f, out var under) && Mathf.Abs(under.point.y - floor.y) < 0.25f;
        }

        /// <summary>The shape it is cast in: on its back, the arms and legs as they were that moment, laid into the floor's plane - an arm
        /// that swung forward lies out that far.</summary>
        void RookPrintPose()
        {
            Vector3 up = rbPrintUp, head = Vector3.ProjectOnPlane(rbPrintHead, up).normalized;
            Quaternion lie = Quaternion.LookRotation(up, head), inv = Quaternion.Inverse(frozenRot[0]);
            float lean = 0f;
            Vector3 spine = inv * (frozenPos[(int)BodyId.Head] - frozenPos[0]);
            if (spine.sqrMagnitude > 1e-4f) lean = Mathf.Clamp(-Mathf.Atan2(spine.x, Mathf.Max(0.05f, spine.y)) * Mathf.Rad2Deg, -16f, 16f);
            Quaternion body = Quaternion.AngleAxis(lean, Vector3.forward);
            rbPrintRot[0] = lie * bindRot[0];
            rbPrintRot[(int)BodyId.Chest] = lie * Quaternion.Slerp(Quaternion.identity, body, 0.6f) * bindRot[(int)BodyId.Chest];
            rbPrintRot[(int)BodyId.Head] = lie * body * Quaternion.AngleAxis(lean * 0.8f, Vector3.forward) * bindRot[(int)BodyId.Head];
            for (int side = 0; side < 2; side++)
            {
                float s = side == 0 ? -1f : 1f;
                int arm = (int)(side == 0 ? BodyId.ArmL : BodyId.ArmR), thigh = (int)(side == 0 ? BodyId.ThighL : BodyId.ThighR);
                Vector3 a = inv * (frozenPos[arm + 1] - frozenPos[arm]);
                float raised = a.sqrMagnitude > 1e-5f ? Mathf.Acos(Mathf.Clamp(-a.normalized.y, -1f, 1f)) * Mathf.Rad2Deg : 70f;
                raised = Mathf.Clamp(raised, 48f, 155f);
                Vector3 out2 = new Vector3(s * Mathf.Sin(raised * Mathf.Deg2Rad), -Mathf.Cos(raised * Mathf.Deg2Rad), 0f);
                Quaternion turn = Quaternion.FromToRotation(new Vector3(s, 0f, 0f), out2);
                rbPrintRot[arm] = lie * turn * bindRot[arm];
                rbPrintRot[arm + 1] = lie * turn * bindRot[arm + 1];
                Vector3 l = inv * (frozenPos[thigh + 1] - frozenPos[thigh]);
                float astride = l.sqrMagnitude > 1e-5f ? Mathf.Acos(Mathf.Clamp(-l.normalized.y, -1f, 1f)) * Mathf.Rad2Deg : 20f;
                astride = Mathf.Clamp(astride, 16f, 48f);
                Quaternion leg = Quaternion.AngleAxis(s * astride, Vector3.forward);
                rbPrintRot[thigh] = lie * leg * bindRot[thigh];
                rbPrintRot[thigh + 1] = lie * leg * Quaternion.AngleAxis(s * 50f, Vector3.up) * bindRot[thigh + 1];
            }
            // Out it comes upright, arms up.
            Quaternion stand = Quaternion.LookRotation(FlatDir(facing), Vector3.up);
            for (int i = 0; i < Count; i++) rbPopRot[i] = stand * bindRot[i];
            for (int side = 0; side < 2; side++)
            {
                float s = side == 0 ? -1f : 1f;
                int arm = (int)(side == 0 ? BodyId.ArmL : BodyId.ArmR);
                Quaternion turn = Quaternion.FromToRotation(new Vector3(s, 0f, 0f), new Vector3(s * 0.7f, 0.7f, 0f));
                rbPopRot[arm] = stand * turn * bindRot[arm];
                rbPopRot[arm + 1] = stand * turn * bindRot[arm + 1];
            }
        }

        /// <summary>One step of it (FrozenStep, in place of holding it still): down into the floor, stuck there, and out at the end.</summary>
        void RookPrintStep(float dt)
        {
            if (!rbPrintPosed)
            {
                rbPrintPosed = true;
                RookPrintPose();
                foreach (var rb in bodies) rb.isKinematic = true;
            }
            rbPrintT += dt;
            Vector3 at = rbPrintOn != null ? rbPrintOn.TransformPoint(rbPrintLocal) : rbPrintAt;
            float down = Mathf.Clamp01(rbPrintT / rbPrintPress), pop = Mathf.Clamp01(1f - ccLeft / RookBuildFeel.PrintPop);
            down *= down;
            pop = 1f - (1f - pop) * (1f - pop);
            Vector3 lies = at - rbPrintUp * RookBuildFeel.PrintDeep;
            // (Its middle a little towards its feet, so that the block's middle is the belly's.)
            lies -= rbPrintHead * 0.12f;
            Vector3 hips = Vector3.Lerp(frozenPos[0], lies, down);
            if (pop > 0f) hips = Vector3.Lerp(hips, at + Vector3.up * (standHeight + RookBuildFeel.PrintLift), pop);
            poseScratch[0] = rbPrintLast = hips;
            for (int i = 0; i < Count; i++)
            {
                Quaternion rot = Quaternion.Slerp(frozenRot[i], rbPrintRot[i], down);
                poseRot[i] = pop > 0f ? Quaternion.Slerp(rot, rbPopRot[i], pop) : rot;
                if (i > 0) poseScratch[i] = poseScratch[ParentOf[i]] + poseRot[ParentOf[i]] * jointOffset[i];
            }
            for (int i = 0; i < Count; i++)
            {
                bodies[i].MovePosition(poseScratch[i]);
                bodies[i].MoveRotation(poseRot[i]);
            }
        }

        /// <summary>Let go (ReleaseFrozen4): its time over, out with a hop; a respawn or the water takes it as it is.</summary>
        void RookPrintOut()
        {
            bool done = ccLeft <= 0f;
            rbPrinted = rbPrinting = false;
            rbPrintAgain = Time.time + RookBuildFeel.PrintAgain;
            RookBlocks.Changed = true;
            foreach (var o in All) if (o != null && o != this) IgnorePiece(o, false);
            if (!rbPrintPosed || bodies == null || NetworkPuppet) return;
            rbPrintPosed = false;
            foreach (var rb in bodies)
            {
                rb.isKinematic = false;
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
            }
            if (done && !Floating && skillGuardLeft <= 0f) RookSetUp(rbPrintLast);
        }

        void RookSetUp(Vector3 hips)
        {
            anchorPos = hips;
            anchor.position = hips;
            anchorVel = Vector3.zero;
            if (State == PawnState.Ragdoll) StandUp();
            Launch(Vector3.up * RookBuildFeel.PrintUp);
        }

        /// <summary>This PC has just taken the match over: its build mode goes on as it was told of it.</summary>
        public void RookBuildTaken()
        {
            rbOn = rbSeenOn;
            rbLeft = rbSeenLeft;
            rbBlocks = rbSeenBlocks;
            rbSlot = 1;
            rbIdle = 0f;
            rbTokens = 3f;
            rbPrinted = rbPrinting = rbPrintPosed = false;
        }

        /// <summary>This PC has just taken the match over while it lay in the floor: out it comes.</summary>
        public void RookPrintTaken(Vector3 at)
        {
            if (NetworkPuppet || bodies == null || (bodies[0].position - at).sqrMagnitude > 1f) return;
            EndCc();
            Vector3 up = at + Vector3.up * (standHeight + RookBuildFeel.PrintLift) - bodies[0].position;
            Quaternion stand = Quaternion.LookRotation(FlatDir(facing), Vector3.up);
            Vector3 hips = bodies[0].position + up;
            for (int i = 0; i < Count; i++)
            {
                var pos = hips + stand * bindPos[i];
                bodies[i].transform.SetPositionAndRotation(pos, stand * bindRot[i]);
                bodies[i].position = pos;
                bodies[i].rotation = stand * bindRot[i];
            }
            RookSetUp(hips);
        }

        /// <summary>A block came down on it and it is not pressed in (a team mate, one just out, one guarded): it slides off to the side.</summary>
        public void RookShoulder(Vector3 middle, bool foe)
        {
            if (NetworkPuppet || bodies == null || foe && SkillUntargetable) return;
            Vector3 away = Flat(bodies[0].position - middle);
            away = away.sqrMagnitude > 0.003f ? away.normalized : FlatDir(facing);
            if (State == PawnState.Active && !Climbing) Launch(away * 3.6f + Vector3.up * 1.4f);
            else AddVelocity(away * 3f);
        }
    }
}
