using ChessFight.RagdollLab;
using UnityEngine;
using PawnState = ChessFight.RagdollLab.PawnState;

namespace ChessFight.BotPlay
{
    // A person's seat among the bots (-botSeat, 2026-12-14; human_ref/RECORD_FORMAT.md). The seat's pawn is played from
    // the keyboard and mouse; this SmartBot only stands for it in the bots' world, so every loop that looks over
    // world.Bots (who is near, who to dive at, who to dodge, who is on a boat, who leads, who holds a teammate) sees the
    // person as it sees a bot. It decides nothing: Observe fills what the others read (Pawn, Local, LocalVel, Stage,
    // Riding, its best stage, a dive it started and whom it knocked over) and leaves every plan of its own empty.
    public sealed partial class SmartBot
    {
        /// <summary>A person plays this pawn; this object only mirrors it for the bots (never Step).</summary>
        public bool Seat { get; private set; }

        bool seatDiving;

        public static SmartBot ForSeat(BotWorld world, string name, int team, int slot, int index, BotPersona persona, int seed)
        {
            // (it never gangs up, never takes a raider's role and keeps no obstacle memory: those are a bot's choices)
            persona.GangJoin = 0f;
            persona.Aggression = 0f;
            var s = new SmartBot(world, name, team, slot, index, persona, new BotMemory(name), seed) { Seat = true };
            s.Intent = "사람";
            return s;
        }

        // Every frame, before or among the bots' steps: where the person's pawn is and what it is doing, in the garden frame.
        public void Observe(RagdollPawn pawn, float clock, float dt)
        {
            Pawn = pawn;
            this.clock = clock;
            stepDt = dt;
            g = world.Garden;
            T = GardenModel.Now;
            if (g == null || pawn == null || pawn.Hips == null) { Stage = GardenStage.None; Riding = null; return; }
            pL = g.L(pawn.Hips.position);
            vL = g.LDir(pawn.Hips.linearVelocity);
            feetY = pL.y - HipHeight;
            Local = pL;
            LocalVel = vL;
            SeatStage(g.StageAt(pL));
            if (Stage == GardenStage.Quay || Stage == GardenStage.Boats) { LaneHere(out var on); Riding = on; }
            else Riding = null;
            SeatDive(pawn);
            lastState = pawn.State;
        }

        // As NoteStage, without a bot's plans: the stage lines and the garden's in / out times, its best stage.
        void SeatStage(GardenStage stage)
        {
            if (stage == Stage) return;
            if (Stage == GardenStage.None && stage != GardenStage.None && GardenIn < 0f) GardenIn = clock;
            if (stage == GardenStage.Exit && GardenOut < 0f)
            {
                GardenOut = clock;
                world.Line("garden_done")?.S("bot", Name).I("team", Team).S("persona", "seat")
                     .F("seconds", GardenOut - Mathf.Max(0f, GardenIn), "0.#").I("fails", Fails).I("dives", Dives).End();
            }
            world.Line("bot_stage")?.S("bot", Name).S("from", Stage.ToString()).S("to", stage.ToString()).V("pos", pL).End();
            if ((int)stage > bestStage) bestStage = (int)stage;
            Stage = stage;
        }

        // A dive the person starts: aimed at the nearest opponent in front within 2.6 m (as a bot's diveAt), so the bots
        // know who dived at them (Social's "who hurt me"), and a knock-down within 0.8 s is the person's tackle (credit for
        // a knock-off into the water, BotWorld.NoteFall).
        void SeatDive(RagdollPawn pawn)
        {
            bool diving = pawn.Diving;
            // (a course dive throws the body: its state is Ragdoll while it flies, so the start is the Diving flag's rise alone)
            if (diving && !seatDiving)
            {
                Dives++;
                divedAt = T;
                diveAt = null;
                var face = Flat(g.LDir(pawn.Facing));
                face = face.sqrMagnitude > 1e-4f ? face.normalized : Vector3.forward;
                float best = 2.6f;
                foreach (var o in world.Bots)
                {
                    if (o == this || o.Team == Team || o.Pawn == null || o.Pawn.State != PawnState.Active) continue;
                    var rel = Flat(o.Local - pL);
                    float d = rel.magnitude;
                    if (d < best && (d < .8f || Vector3.Dot(face, rel / d) > .5f) && Mathf.Abs(o.Local.y - pL.y) < 1.2f) { best = d; diveAt = o; }
                }
                world.Line("seat_dive")?.S("bot", Name).S("victim", diveAt?.Name).S("stage", Stage.ToString()).End();
            }
            seatDiving = diving;
            if (diveAt != null && T - divedAt < .8 && diveAt.Pawn != null && diveAt.Pawn.State == PawnState.Ragdoll
                && Flat(diveAt.Local - pL).magnitude < 1.8f)
            {
                Tackles++;
                diveAt.TackledBy = this;
                diveAt.TackledAt = T;
                diveAt.TouchedNow(this, "tackle");
                world.Line("bot_tackle")?.S("bot", Name).S("victim", diveAt.Name).S("stage", diveAt.Stage.ToString())
                     .B("busy", diveAt.Maneuvering()).End();
                diveAt = null;
            }
            if (diveAt != null && T - divedAt >= .8) diveAt = null;
        }

        // The runner's fall and respawn for the seat: the bots' bookkeeping only (whoever knocked it in gets the credit).
        public void SeatFall(string cause)
        {
            // (SocialFall's credit part only: its cool-downs, grudges and taunts are a bot's own and would only log noise)
            var by = TouchedBy;
            if (g != null && by != null && by.Team != Team && T - touchedAt < 4.0) by.Dunked(this, touchKind);
            TouchedBy = null;
            Fails++;
            world.NoteFall(this, T);
            Riding = null;
        }

        public void SeatRespawn()
        {
            respawnedAt = T;
            Riding = null;
        }
    }
}
