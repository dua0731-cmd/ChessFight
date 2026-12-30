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
        /// <summary>Under its own feet: a jump away.</summary>
        public bool under;
        /// <summary>Its own block it looks at, and whether that hangs in the air (a right click brings it down).</summary>
        public RookBlock looked;
        public bool hangs;
        /// <summary>An enemy it points at, and the cell over that one's head.</summary>
        public RagdollPawn foe;
        public int fx, fz;
        public float fy;
        public RookBlocks.Why fwhy;
    }

    /// <summary>
    /// The rook's build mode (R1260; dy 2026-12-30, the words are in Docs/Project/REQUIREMENTS.md). The skill key: for a while the
    /// left click puts stone blocks where it looks ("챱"), as in Minecraft - on a face of another, on the floor, in the empty air,
    /// under its own feet in a jump - and the right click brings the one looked at down, or drops a new one from above; held, all of
    /// them. The blocks are RookBlocks'; this is the hand that puts them, and what becomes of an enemy one of them lands on: not flat
    /// (that is the knight's alone) but pressed into the floor in the shape it was in, stuck there, and out again with a pop.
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
            if (!rbOn) return;
            rbLeft -= dt;
            rbTokens = Mathf.Min(3f, rbTokens + dt * 7f);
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
        }

        // ---------------------------------------------------------------- the player's own PC: looking and clicking

        bool rbHere, rbLeftWas, rbRightWas, rbAllDone;
        float rbNextPlace, rbNextDrop, rbRightFor;
        RookAim rbAim;
        RagdollPawn rbFoe;
        Vector3 rbFoeAt, rbFoeVel;
        float rbFoeSeen;

        /// <summary>What it looks at now (its player's PC only).</summary>
        public RookAim RookLooks => rbHere ? rbAim : default;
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
                rbLeftWas = left;
                rbRightWas = right;
                rbNextPlace = left ? float.MaxValue : 0f;
                rbNextDrop = 0f;
                rbAllDone = true;
            }
            rbAim = RookLook();
            float t = Time.time;
            bool able = State == PawnState.Active && !Climbing && !Floating && !RookPrinted && CurrentCc != Cc4.Frozen && !BeingHeld;
            if (!left && rbLeftWas) rbNextPlace = Mathf.Min(rbNextPlace, t + 0.05f);
            if (left && able)
            {
                if (!rbLeftWas) rbNextPlace = Mathf.Min(rbNextPlace, t + 0.05f);
                if (!rbLeftWas || t >= rbNextPlace)
                {
                    if (rbAim.on && rbAim.why == RookBlocks.Why.Fine)
                    {
                        RookAsk(RookBlocks.AskPlace, rbAim.x, rbAim.y, rbAim.z, null);
                        // (The first of a held click a little longer, so a slow click is one block.)
                        rbNextPlace = t + (rbLeftWas ? RookBuildFeel.PlaceEvery : RookBuildFeel.PlaceEvery + 0.1f);
                    }
                    else if (!rbLeftWas) RookDeniedAt = t;
                }
            }
            if (right && able)
            {
                if (!rbRightWas)
                {
                    rbRightFor = 0f;
                    rbAllDone = false;
                    if (t >= rbNextDrop && RookDropClick()) rbNextDrop = t + RookBuildFeel.DropEvery;
                    else RookDeniedAt = t;
                }
                else if (!rbAllDone && (rbRightFor += Time.deltaTime) >= RookBuildFeel.DropHold)
                {
                    rbAllDone = true;
                    RookAsk(RookBlocks.AskDropAll, 0, 0f, 0, null);
                }
            }
            rbLeftWas = left;
            rbRightWas = right;
        }

        /// <summary>The right click: the hanging block it looks at comes down; pointing at an enemy, a new one over the head; else a new
        /// one from as high over the spot as there is room.</summary>
        bool RookDropClick()
        {
            if (rbAim.looked != null && rbAim.hangs)
            {
                RookAsk(RookBlocks.AskDrop, 0, 0f, 0, rbAim.looked);
                return true;
            }
            if (rbAim.foe != null && rbAim.fwhy == RookBlocks.Why.Fine)
            {
                RookAsk(RookBlocks.AskPlaceDrop, rbAim.fx, rbAim.fy, rbAim.fz, null);
                return true;
            }
            if (!rbAim.on || rbAim.under || RookBuildBlocks <= 0) return false;
            for (int up = 3; up >= 0; up--)
            {
                float y = rbAim.y + up * RookBlocks.S;
                if (RookBlocks.Check(this, rbAim.x, y, rbAim.z, up * 0.5f, 0f) != RookBlocks.Why.Fine) continue;
                RookAsk(RookBlocks.AskPlaceDrop, rbAim.x, y, rbAim.z, null);
                return true;
            }
            return false;
        }

        void RookAsk(byte what, int x, float y, int z, RookBlock which)
        {
            RookClickAt = Time.time;
            if (!NetworkPuppet)
            {
                RookAsked(what, x, y, z, which != null ? which.uid : (ushort)0, 0, 0.1f, 0.16f);
                return;
            }
            byte tag = 0;
            if (what == RookBlocks.AskPlace || what == RookBlocks.AskPlaceDrop)
            {
                var b = RookBlocks.Guess(this, x, y, z);
                if (b == null) return;
                tag = b.tag;
                if (what == RookBlocks.AskPlaceDrop) b.askedUntil = Time.time + 0.8f;
            }
            else if (which != null)
            {
                which.askedUntil = Time.time + 0.8f;
                if (which.mine) return;   // (the host has not even heard of it yet)
            }
            RookBlocks.Asks?.Invoke(what, x, y, z, which != null ? which.uid : (ushort)0, tag);
        }

        /// <summary>The host's: its player asks for this (<see cref="RookBlocks.AskPlace"/>...). <paramref name="slack"/>, <paramref name="lift"/>:
        /// how late it may be heard (RookBlocks.Check).</summary>
        public void RookAsked(byte what, int x, float y, int z, ushort uid, byte tag, float slack, float lift)
        {
            if (NetworkPuppet || !rbOn || bodies == null || State != PawnState.Active || Climbing || CurrentCc == Cc4.Frozen) return;
            switch (what)
            {
                case RookBlocks.AskPlace:
                case RookBlocks.AskPlaceDrop:
                    if (rbBlocks <= 0 || rbTokens < 1f) return;
                    bool drop = what == RookBlocks.AskPlaceDrop;
                    if (RookBlocks.Check(this, x, y, z, slack + (drop ? 1.6f : 0f), lift) != RookBlocks.Why.Fine) return;
                    rbTokens -= 1f;
                    rbBlocks--;
                    var b = RookBlocks.Place(this, x, y, z, tag, drop);
                    if (b == null) return;
                    RookHandTo(b.Centre);
                    RookOnto(b);
                    break;
                case RookBlocks.AskDrop:
                    var own = RookBlocks.Find(uid);
                    if (own == null || own.owner != this || RookBlocks.Rests(own)) return;
                    RookBlocks.Drop(own, 0f);
                    break;
                case RookBlocks.AskDropAll:
                    RookBlocks.DropAll(this);
                    break;
            }
        }

        /// <summary>The right hand goes out to where the block went; standing still, it turns there.</summary>
        void RookHandTo(Vector3 at)
        {
            Vector3 to = at - BuildChest;
            if (Flat(givenMove).sqrMagnitude < 0.04f && Flat(to).sqrMagnitude > 0.2f) Face(Flat(to));
            var hand = bodies[(int)BodyId.HandR];
            if (!hand.isKinematic) hand.linearVelocity += to.normalized * 5f + Vector3.up * 1.5f;
        }

        /// <summary>A block under its own feet: it stands on it, not in it.</summary>
        void RookOnto(RookBlock b)
        {
            Vector3 hips = bodies[0].position, c = b.Centre;
            float near = RookBlocks.S * 0.5f + 0.22f;
            if (Mathf.Abs(hips.x - c.x) > near || Mathf.Abs(hips.z - c.z) > near) return;
            float up = b.Top + 0.02f - BuildFeet;
            if (up <= 0f || up > 0.6f) return;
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

        RookAim RookLook()
        {
            var aim = new RookAim();
            var cam = RookBlocks.Eye;
            Vector3 from, way;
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
            // From beside the rook on: what stands between it and the camera is not looked at.
            from += way * Mathf.Max(0f, Vector3.Dot(BuildHead - from, way) - 0.1f);

            RookFoeLook(from, way, ref aim);

            const float Look = 9f;
            int n = Physics.RaycastNonAlloc(from, way, rbHits, Look, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            RaycastHit hit = default;
            for (int i = 0; i < n; i++)
            {
                var h = rbHits[i];
                if (h.distance >= best || RookBlocks.BlockOf(h.collider) == null && !RookBlocks.World(h.collider)) continue;
                best = h.distance;
                hit = h;
            }
            const float S = RookBlocks.S;
            var block = best < float.MaxValue ? RookBlocks.BlockOf(hit.collider) : null;
            if (block != null && block.owner == this && block.state == RookBlock.Stands)
            {
                aim.looked = block;
                aim.hangs = !RookBlocks.Rests(block);
            }
            Vector3 hips = bodies[0].position;
            if (best < float.MaxValue && (hit.point - BuildChest).magnitude <= RookBuildFeel.Reach + 0.4f)
            {
                aim.on = true;
                if (block != null)
                {
                    Vector3 side = hit.normal;
                    aim.x = block.x;
                    aim.y = block.y;
                    aim.z = block.z;
                    if (side.y > 0.5f) aim.y += S;
                    else if (side.y < -0.5f) aim.y -= S;
                    else if (Mathf.Abs(side.x) > Mathf.Abs(side.z)) aim.x += side.x > 0f ? 1 : -1;
                    else aim.z += side.z > 0f ? 1 : -1;
                    // (A block that stands nearly on the floor there stands on it.)
                    if (side.y <= 0.5f) RookSettle(ref aim, 0.2f);
                }
                else if (hit.normal.y > 0.5f)
                {
                    aim.x = RookBlocks.CellOf(hit.point.x);
                    aim.z = RookBlocks.CellOf(hit.point.z);
                    aim.y = RookBlocks.FloorAt(aim.x, aim.z, hit.point.y + 0.45f, 0.6f, true, out float top) ? top : hit.point.y;
                }
                else if (hit.normal.y < -0.5f)
                {
                    aim.x = RookBlocks.CellOf(hit.point.x);
                    aim.z = RookBlocks.CellOf(hit.point.z);
                    aim.y = RookBlocks.Even(aim.x, hit.point.y - S - 0.02f, aim.z);
                }
                else
                {
                    // Against a wall: the nearest cell that is clear of it.
                    Vector3 off = Flat(hit.normal).normalized;
                    for (int k = 0; k < 2; k++)
                    {
                        Vector3 p = hit.point + off * (S * (0.55f + 0.45f * k));
                        aim.x = RookBlocks.CellOf(p.x);
                        aim.z = RookBlocks.CellOf(p.z);
                        aim.y = RookBlocks.Even(aim.x, hit.point.y - S * 0.5f, aim.z);
                        RookSettle(ref aim, 0.35f);
                        if (RookBlocks.Check(this, aim.x, aim.y, aim.z, 0f, 0f) != RookBlocks.Why.Buried) break;
                    }
                }
            }
            else
            {
                // Nothing within reach: it hangs in the air where it looks.
                Vector3 p = from + way * RookBuildFeel.AirReach;
                aim.on = true;
                aim.x = RookBlocks.CellOf(p.x);
                aim.z = RookBlocks.CellOf(p.z);
                aim.y = RookBlocks.Even(aim.x, p.y - S * 0.5f, aim.z);
                RookSettle(ref aim, 0.35f);
            }
            // At its own feet: the one it can jump onto.
            Vector3 c = RookBlocks.CentreOf(aim.x, aim.y, aim.z);
            float own = S * 0.5f + 0.2f;
            if (Mathf.Abs(hips.x - c.x) < own && Mathf.Abs(hips.z - c.z) < own && aim.y < BuildFeet + 0.2f)
            {
                aim.under = true;
                aim.x = RookBlocks.CellOf(hips.x);
                aim.z = RookBlocks.CellOf(hips.z);
                aim.y = RookBlocks.FloorAt(aim.x, aim.z, BuildFeet + 0.25f, 2.6f, true, out float top) ? top : BuildFeet - S - 0.3f;
            }
            aim.why = RookBuildBlocks <= 0 ? RookBlocks.Why.None : RookBlocks.Check(this, aim.x, aim.y, aim.z, 0f, 0.14f);
            return aim;
        }

        static void RookSettle(ref RookAim aim, float near)
        {
            if (RookBlocks.FloorAt(aim.x, aim.z, aim.y + 0.3f, 0.3f + near, false, out float floor)) aim.y = floor;
        }

        /// <summary>The enemy it points at, near enough to the line, and the cell over that one's head, where it will be in a moment.</summary>
        void RookFoeLook(Vector3 from, Vector3 way, ref RookAim aim)
        {
            float best = float.MaxValue;
            RagdollPawn foe = null;
            foreach (var p in All)
            {
                if (p == null || p == this || p.bodies == null || !IsEnemyOf(p) || p.Floating || p.RookPrinted) continue;
                Vector3 mid = p.bodies[0].position + Vector3.up * 0.25f, to = mid - from;
                float along = Vector3.Dot(to, way);
                if (along < 0f || along > RookBuildFeel.Reach + 3f || along >= best) continue;
                if ((to - way * along).magnitude > 0.5f + 0.02f * along) continue;
                if ((mid - BuildChest).magnitude > RookBuildFeel.Reach + 0.5f) continue;
                best = along;
                foe = p;
            }
            float t = Time.time;
            if (foe != rbFoe || t - rbFoeSeen > 0.3f) rbFoeVel = Vector3.zero;
            else if (foe != null && t > rbFoeSeen) rbFoeVel = Vector3.Lerp(rbFoeVel, Flat(foe.bodies[0].position - rbFoeAt) / (t - rbFoeSeen), 0.35f);
            rbFoe = foe;
            if (foe == null) return;
            rbFoeAt = foe.bodies[0].position;
            rbFoeSeen = t;
            Vector3 there = rbFoeAt + Vector3.ClampMagnitude(rbFoeVel, 8f) * RookBuildFeel.Lead;
            aim.foe = foe;
            aim.fx = RookBlocks.CellOf(there.x);
            aim.fz = RookBlocks.CellOf(there.z);
            float head = Mathf.Max(foe.BuildHead.y + 0.19f, rbFoeAt.y + 0.3f);
            aim.fwhy = RookBlocks.Why.None;
            if (RookBuildBlocks <= 0) return;
            // Under a low roof as high as there is room.
            for (float up = RookBuildFeel.OverHead; up > 0f; up -= 0.17f)
            {
                aim.fy = head + up;
                aim.fwhy = RookBlocks.Check(this, aim.fx, aim.fy, aim.fz, 1.2f, 0f);
                if (aim.fwhy != RookBlocks.Why.Buried && aim.fwhy != RookBlocks.Why.Taken) break;
            }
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

        /// <summary>The host's: an enemy rook's block comes down on it. The body stops as it is, limbs and all, and goes into the floor
        /// in that shape (its own hindrance: 멈춤 underneath, so nothing else takes meanwhile). False: it is guarded, or no floor is
        /// under it.</summary>
        public bool RookPress(RagdollPawn by, Vector3 middle)
        {
            if (NetworkPuppet || by == null || bodies == null || Time.time < rbPrintAgain || SkillUntargetable || Floating) return false;
            if (CurrentCc == Cc4.Frozen) return false;
            Vector3 hips = bodies[0].position;
            var spot = new Vector3(middle.x + Mathf.Clamp(hips.x - middle.x, -0.16f, 0.16f), hips.y, middle.z + Mathf.Clamp(hips.z - middle.z, -0.16f, 0.16f));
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
