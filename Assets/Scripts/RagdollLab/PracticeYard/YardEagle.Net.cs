using System;
using ChessFight.Game;
using ChessFight.Network;
using UnityEngine;
using L = ChessFight.RagdollLab.PracticeYardLayout;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// The practice yard's eagle on a PC that does not simulate it (R895, the online yard): one PC flies every eagle
    /// (PracticeYardCourse.Remote is false there) and sends what moves its body (<see cref="EagleNet"/>); the others set
    /// those numbers each frame, between two packets, and pose the bones from them with the same code (YardEagle.Anim.cs),
    /// so the wings, the skim, the shadow and the wing sounds come out the same. What happens once - a surge, a cry, a
    /// bump, a landing, a catch - travels as a count that goes up. The lines a rider reads go to the rider's own PC
    /// (<see cref="Say"/>: here when the rider is at this PC, else through PracticeYardCourse.Tell).
    /// </summary>
    public sealed partial class YardEagle
    {
        byte surgeCount, cryCount, bumpCount, settleCount;
        bool netSeen;

        /// <summary>The share of the getting-off hold done (0..1).</summary>
        public float DismountShare => Mathf.Clamp01(dismountFor / L.DismountHold);

        /// <summary>A line on its rider's screen (the local player's when nobody rides it).</summary>
        void Say(YardSeat to, int code)
        {
            if (code == 0 || course == null) return;
            if (to == null) to = course.Local;
            if (to.Local) PracticeYardHud.Current?.Notice(Line(code), LineSeconds(code));
            else course.Tell?.Invoke(to, code);
        }

        public static string Line(int code)
        {
            switch (code)
            {
                case 1: return Loc.T("높아서 횃대로 돌아가 내려 줄게요");
                case 2: return Loc.T("독수리에서 내렸어요");
                case 3: return Loc.T("더 가까이 가세요");
                case 4: return Loc.T("먹잇감을 찾으세요");
                case 5: return Loc.T("낚아챘어요! 누르고 있는 동안 들고 가요");
                case 6: return Loc.T("상대가 버둥거려 빠져나갔어요");
                case 7: return Loc.T("내려놓았어요");
                case 8: return Loc.T("오래 들고 있어 놓쳤어요");
                default: return "";
            }
        }

        public static float LineSeconds(int code) => code == 1 ? 2.5f : code == 2 ? 2f : code == 5 ? 2.2f : code <= 4 ? 1.4f : 1.6f;

        /// <summary>The pawn of this seat stands where the ring takes it.</summary>
        bool InRing(YardSeat s)
        {
            var pawn = s != null ? s.Pawn : null;
            if (pawn == null || pawn.Hips == null || pawn.State != PawnState.Active || pawn.Climbing) return false;
            Vector3 off = pawn.Hips.position - RingCentre;
            float up = off.y;
            off.y = 0f;
            return off.magnitude <= L.RingRadius + L.MountSlack && up > -0.4f && up < 1.6f;
        }

        /// <summary>Its rider is gone from the yard (left, or the room closed): it flies home empty.</summary>
        public void Unseat()
        {
            if (Rider == null && seat == null) return;
            var was = DropRider();
            if (was != null && was.Ridden == this) was.Ridden = null;
            if (Now != Mode.Perched) { Now = Mode.Returning; modeAt = Time.time; }
        }

        // ------------------------------------------------------------------ what the other PCs draw it from

        public EagleNet CaptureNet(Func<RagdollPawn, ulong> idOf)
        {
            float now = Time.time;
            return new EagleNet
            {
                mode = (byte)Now,
                flags = (byte)((overWater ? EagleNet.OverWater : 0) | (DiveHeld ? EagleNet.Dive : 0) | (windowOpen ? EagleNet.Open : 0) | (PawnInReach ? EagleNet.InReach : 0)),
                surges = surgeCount, cries = cryCount, bumps = bumpCount, settles = settleCount,
                catches = (ushort)Catches, misses = (ushort)Misses,
                dismount = (byte)Mathf.RoundToInt(DismountShare * 255f),
                modeAge = now - modeAt, carriedAge = Carried != null ? now - carriedSince : 0f,
                pos = pos, velocity = velocity, riderOffset = riderOffset,
                yaw = yaw, speed = speed, climb = climb, vy = vy, boost = boost, lateral = lateral, turnRate = turnRate,
                beatPhase = beatPhase, beatWeight = beatWeight, fold = fold, reach = reach, hover = hover, effort = effort, skim = skim, drag = drag,
                riderLean = riderLean, riderArms = riderArms, riderLook = riderLook, riderDrop = riderDrop,
                rider = Rider != null && idOf != null ? idOf(Rider) : 0UL,
                carried = Carried != null && idOf != null ? idOf(Carried) : 0UL,
            };
        }

        /// <summary>Drawn between two packets (<paramref name="t"/> 0..1 from a to b). pawnOf: a player's or a practice
        /// bot's pawn by its number (null while it is not here yet).</summary>
        public void ApplyNet(in EagleNet a, in EagleNet b, float t, Func<ulong, RagdollPawn> pawnOf)
        {
            if (rig == null) return;
            float now = Time.time;
            bool jump = !netSeen || a.mode != b.mode || a.Short != b.Short || (a.pos - b.pos).sqrMagnitude > 64f;
            float u = jump ? 1f : Mathf.Clamp01(t);
            var mode = (Mode)Mathf.Min(b.mode, (int)Mode.Boarding);
            if (mode != Now)
            {
                if (netSeen && Now == Mode.Boarding && mode == Mode.TakeOff) Play(cryClip, CryVolume);
                Now = mode;
            }
            modeAt = now - (jump ? b.modeAge : Mathf.Lerp(a.modeAge, b.modeAge, u));
            if (b.Short)
            {
                pos = Home;
                yaw = Mathf.MoveTowardsAngle(yaw, Perch.yaw, 120f * Time.deltaTime);
                velocity = Vector3.zero;
                speed = vy = lateral = boost = turnRate = 0f;
                riderOffset = Vector3.zero;
            }
            else
            {
                pos = Vector3.Lerp(a.pos, b.pos, u);
                yaw = Mathf.LerpAngle(a.yaw, b.yaw, u);
                velocity = Vector3.Lerp(a.velocity, b.velocity, u);
                speed = Mathf.Lerp(a.speed, b.speed, u); climb = Mathf.Lerp(a.climb, b.climb, u); vy = Mathf.Lerp(a.vy, b.vy, u);
                boost = Mathf.Lerp(a.boost, b.boost, u); lateral = Mathf.Lerp(a.lateral, b.lateral, u); turnRate = Mathf.Lerp(a.turnRate, b.turnRate, u);
                beatPhase = jump || Mathf.Abs(b.beatPhase - a.beatPhase) > 4f ? b.beatPhase : Mathf.Lerp(a.beatPhase, b.beatPhase, u);
                beatWeight = Mathf.Lerp(a.beatWeight, b.beatWeight, u); fold = Mathf.Lerp(a.fold, b.fold, u); reach = Mathf.Lerp(a.reach, b.reach, u);
                hover = Mathf.Lerp(a.hover, b.hover, u); effort = Mathf.Lerp(a.effort, b.effort, u);
                skim = Mathf.Lerp(a.skim, b.skim, u); drag = Mathf.Lerp(a.drag, b.drag, u);
                riderOffset = Vector3.Lerp(a.riderOffset, b.riderOffset, u);
                riderLean = Mathf.Lerp(a.riderLean, b.riderLean, u); riderArms = Mathf.Lerp(a.riderArms, b.riderArms, u);
                riderLook = Mathf.Lerp(a.riderLook, b.riderLook, u); riderDrop = Mathf.Lerp(a.riderDrop, b.riderDrop, u);
            }
            flat = new Vector3(velocity.x, 0f, velocity.z);
            overWater = (b.flags & EagleNet.OverWater) != 0;
            DiveHeld = (b.flags & EagleNet.Dive) != 0;
            windowOpen = (b.flags & EagleNet.Open) != 0;
            PawnInReach = (b.flags & EagleNet.InReach) != 0;
            if (Now == Mode.Perched || Now == Mode.Boarding) HeightAboveFloor = 0f;
            else HeightAboveFloor = pos.y - FloorUnder(pos);

            // What happened once since the last look.
            if (netSeen)
            {
                if (b.surges != surgeCount) surgeAt = now;
                if (b.cries != cryCount) { cryAt = now; Play(cryClip, CryVolume); }
                if (b.bumps != bumpCount) bumpAt = now;
                if (b.settles != settleCount) settleAt = now;
                // a catch, a miss, a surge, a bump, a landing: heard by Listen (YardEagle.cs) from the counts below
            }
            surgeCount = b.surges; cryCount = b.cries; bumpCount = b.bumps; settleCount = b.settles;
            Catches = b.catches; Misses = b.misses;
            if (!netSeen) HeardAll();   // R899: what happened before this PC looked is not played now
            netSeen = true;

            // Who is on it and who hangs under it (a pawn not here yet is asked for again next frame).
            var rider = b.rider != 0 && pawnOf != null ? pawnOf(b.rider) : null;
            if (rider != Rider)
            {
                var was = seat;
                Rider = null;
                seat = null;
                if (was != null && was.Ridden == this) course.NetUnride(was, this);
                Rider = rider;
                seat = rider != null ? course.SeatOf(rider) : null;
                if (seat != null) course.NetRide(seat, this);
            }
            var carried = b.carried != 0 && pawnOf != null ? pawnOf(b.carried) : null;
            if (carried != Carried) Carried = carried;
            carriedSince = now - b.carriedAge;

            // The local rider's getting-off bar, as far as the simulating PC has counted it.
            if (seat != null && seat.Local)
            {
                bool hold = b.dismount > 0;
                var hud = PracticeYardHud.Current;
                if (hold) hud?.Hold(b.dismount / 255f, Loc.T("내리는 중"));
                else if (holdShown) hud?.Hold(-1f, "");
                holdShown = hold;
            }
        }

        // Every frame on a PC that only draws it: the ring's offer to this PC's own pawn (the key itself goes to the
        // simulating PC with the rest of the keys).
        void NetStep(float dt)
        {
            if (Now != Mode.Perched || Rider != null) return;
            var mine = course.Local;
            if (mine.Ridden == null && InRing(mine))
                PracticeYardHud.Current?.Notice(Loc.F("{0} 키를 눌러 독수리에 올라타세요", "[" + GameSettings.KeyCap(GameKey.Use) + "]"), 0.25f);
        }

        /// <summary>This PC simulates it from here on, as it was last drawn (the PC that did has left the yard, or
        /// another one came that goes first).</summary>
        public void NetTakeOver()
        {
            netSeen = false;
            // Whoever hung in the talons falls: the joint was the other PC's.
            Carried = null;
            claw = null;
            clawPart = null;
            windowOpen = false;
            grabWas = jumpWas = shoveWas = true;
            useFresh = false;
            dismountFor = 0f;
            Solid(true);
            seat = Rider != null ? course.SeatOf(Rider) : null;
            if (Rider != null && seat == null) Rider = null;
            if (Rider != null)
            {
                seat.Ridden = this;
                passing = Rider;
                Pass(Rider, true);
            }
            else if (Now == Mode.Flying || Now == Mode.TakeOff || Now == Mode.Boarding) { Now = Mode.Returning; modeAt = Time.time; }
        }

        /// <summary>Another PC simulates it from here on: what only the simulating PC holds is let go.</summary>
        public void NetGiveUp()
        {
            netSeen = false;
            if (claw != null) Destroy(claw);
            claw = null;
            clawPart = null;
            Carried = null;
            loosed = null;
            Solid(true);
        }
    }
}
