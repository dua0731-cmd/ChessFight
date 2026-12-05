using System.Text;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// Each skill's own cooldown and its charges, on a piece's slots (2026-12-05; the table and its arithmetic are
    /// PawnRushSkillTiming's, in Core). The selected bundle may give a skill its own seconds in place of its grade's, and
    /// charges: so many uses kept, coming back one at a time, a use spending one. The default bundle (지금(R965)) is empty,
    /// and with one charge every function here gives what the slot gave before.
    ///
    /// A slot's cooldown stays one number (slotCd): with charges it is the time until every charge is back, slotCdTotal
    /// one charge's seconds. So the host's skill state carries charges as it carried cooldowns (no new field: the protocol
    /// as it was). Where the code asked "cooldown over?" (CanStartSkill, the hand feel's early press) it asks
    /// <see cref="ChargeReady"/> now; StartCooldown spends a charge (<see cref="ChargedLeft"/>). Only the host runs it; a
    /// client draws its puppets' charges from the cooldown it is sent and the table (<see cref="SeeChargedCooldown"/>).
    /// Not seen in Unity by anyone yet.
    /// </summary>
    public partial class RagdollPawn
    {
        // This use of a slot has spent its charge already: a skill that starts its cooldown at its throw and again when it
        // is knocked down later restarts that charge rather than spending another. Cleared each step the slots look at
        // their keys with no skill under way (RunSlots, ChargeUsesClose).
        readonly bool[] chargeSpent = new bool[PawnRushLoadout.Slots];
        readonly float[] chargeSpentSeconds = new float[PawnRushLoadout.Slots];

        /// <summary>How many charges this slot's skill keeps: 1 (the cooldown as it always was) unless the playing bundle
        /// gives it more; an ultimate on its gauge has 1.</summary>
        public int SlotChargesMax(int slot)
        {
            if (!PawnRushSkillTiming.AnyCharges || slot < 0 || slot >= slotCd.Length || UltSlotOnGauge(slot)) return 1;
            return PawnRushSkillTiming.Charges(SlotSkill(slot));
        }

        /// <summary>The charges in this slot now (one charge: 1 once its cooldown is over, else 0).</summary>
        public int SlotCharges(int slot) =>
            slot < 0 || slot >= slotCd.Length ? 0 : PawnRushSkillTiming.ChargesLeft(slotCd[slot], slotCdTotal[slot], SlotChargesMax(slot));

        /// <summary>Seconds until the charge being filled is back (0: every charge is there). One charge: its cooldown.</summary>
        public float SlotChargeCooldown(int slot) =>
            slot < 0 || slot >= slotCd.Length ? 0f : PawnRushSkillTiming.NextIn(slotCd[slot], slotCdTotal[slot], SlotChargesMax(slot));

        /// <summary>Seconds until this slot can go again, not below 0 (the key cards'): one charge, <see cref="SlotCooldown"/>;
        /// with charges, 0 while one is there, else until the first is back.</summary>
        public float SlotReadyIn(int slot) => SlotChargesMax(slot) <= 1 ? SlotCooldown(slot) : Mathf.Max(0f, ChargeWait(slot));

        /// <summary>Seconds until this slot can go again (0 or below: a charge is there). One charge: its cooldown as before.</summary>
        float ChargeWait(int slot) =>
            slot < 0 || slot >= slotCd.Length ? 0f : PawnRushSkillTiming.ReadyIn(slotCd[slot], slotCdTotal[slot], SlotChargesMax(slot));

        /// <summary>This slot may start its skill as far as its cooldown goes (one charge: the cooldown is over).</summary>
        bool ChargeReady(int slot) => ChargeWait(slot) <= 0f;

        /// <summary>StartCooldown's seconds for a skill: the playing bundle's own seconds for it, else what the skill's code
        /// gave times a set's variant's scale (as before).</summary>
        float TimedSeconds(int id, float seconds) =>
            PawnRushSkillTiming.TrySeconds(id, out float own) ? own : seconds * VariantCooldownScale(id);

        /// <summary>StartCooldown's last word: the slot's cooldown once this use has spent a charge. One charge:
        /// <paramref name="perCharge"/>, as before.</summary>
        float ChargedLeft(int slot, float perCharge)
        {
            int charges = SlotChargesMax(slot);
            if (charges <= 1 || slot < 0 || slot >= slotCd.Length) return perCharge;
            float left = PawnRushSkillTiming.AfterUse(slotCd[slot], perCharge, charges, chargeSpent[slot] ? chargeSpentSeconds[slot] : -1f);
            chargeSpent[slot] = true;
            chargeSpentSeconds[slot] = perCharge;
            return left;
        }

        /// <summary>RunSlots, with no skill under way: the next start of any slot is a new use (a charge of its own).</summary>
        void ChargeUsesClose()
        {
            for (int k = 0; k < chargeSpent.Length; k++) chargeSpent[k] = false;
        }

        /// <summary>RunSlots' "the key started a use at once" (the hand feel's press): one charge as before (its cooldown
        /// begun from nothing); with charges, a charge was there and the cooldown grew.</summary>
        bool CooldownBegunAtOnce(int slot, float cdBefore)
        {
            int charges = SlotChargesMax(slot);
            if (charges <= 1) return cdBefore <= 0f && slotCd[slot] > 0f;
            return PawnRushSkillTiming.ReadyIn(cdBefore, slotCdTotal[slot], charges) <= 0f && slotCd[slot] > Mathf.Max(0f, cdBefore);
        }

        /// <summary>Client (SeeSlotCooldown, the E, R and Q slots): a charged slot's one-charge seconds are worked out here
        /// from the table, as the host works them out - the packet carries only the F slot's. False for one charge (as before).</summary>
        bool SeeChargedCooldown(int slot, float left)
        {
            if (SlotChargesMax(slot) <= 1) return false;
            slotCd[slot] = left;
            slotCdTotal[slot] = ChargeSecondsHere(slot);
            return true;
        }

        /// <summary>One charge's seconds of this slot's skill as StartCooldown would make them (the table or the skill's grade,
        /// the test's flat cooldown, the growing stage, the room's option). An older skill (1..5) with charges needs its seconds
        /// in the table: its own number is its code's, not known here.</summary>
        float ChargeSecondsHere(int slot)
        {
            var s = PawnRushSkills;
            int id = SlotSkill(slot);
            if (s == null || id == 0) return 0f;
            float seconds = TimedSeconds(id, NewSkillCooldown(PawnRushSkillIds.BaseOf(id), s));
            if (s.testCooldown > 0f) seconds = s.testCooldown;
            seconds *= StageCooldown;
            if (Loadout != null) seconds *= Loadout.CooldownFactor;
            return Mathf.Max(0f, seconds);
        }

        /// <summary>For a person testing (the editor's console, a probe): each slot's skill, its charges and seconds, and the
        /// playing bundle.</summary>
        public string SkillTimingReport()
        {
            var text = new StringBuilder();
            text.Append(DisplayName).Append(" · 묶음 ").Append(PawnRushSkillTiming.Current.Name);
            for (int k = 0; k < slotCd.Length; k++)
            {
                int id = SlotSkill(k);
                if (id == 0) continue;
                int charges = SlotChargesMax(k);
                text.Append("\n  ").Append(k == 0 ? "F" : k == 1 ? "E" : k == 2 ? "R" : "Q").Append(' ').Append(PawnRushSkillBook.Name(id))
                    .Append(": 한 번 ").Append(slotCdTotal[k].ToString("0.0")).Append("초, 충전 ").Append(SlotCharges(k)).Append('/').Append(charges)
                    .Append(", 다음 ").Append(SlotChargeCooldown(k).ToString("0.0")).Append("초, 다 차기까지 ").Append(Mathf.Max(0f, slotCd[k]).ToString("0.0")).Append('초');
            }
            return text.ToString();
        }
    }
}
