using System;
using System.Collections.Generic;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // The section prefabs a round may draw, slot by slot (Assets/Settings/PawnRushSections.asset): seven slots
    // in the round's order (PawnRushSections: obstacle, mini-game, obstacle, mini-game, obstacle, mini-game,
    // final), each a list of section prefabs (roots carry PawnRushSection). Add a new section by dropping its
    // prefab into its slot's list. A prefab listed in several slots (a mini-game that may come in any of the
    // three) is drawn at most once a round while its slot has another.
    [CreateAssetMenu(menuName = "ChessFight/Pawn Rush/Section Set", fileName = "PawnRushSections")]
    public sealed class PawnRushSectionSet : ScriptableObject
    {
        [Serializable]
        public sealed class Slot
        {
            public string name;
            public PawnRushSection.SlotKind kind;
            public GameObject[] prefabs = new GameObject[0];
            // R712: sections still being designed (a graybox). The course prefab test lists them after the slot's own
            // and the section check looks at them; a round never draws one (Options reads `prefabs` only), so adding
            // or taking away a draft changes no round and no protocol.
            public GameObject[] drafts = new GameObject[0];
        }

        [SerializeField] Slot[] slots = DefaultSlots();

        public int SlotCount => slots.Length;
        public Slot this[int i] => slots[i];

        // For the Core draw: every distinct prefab gets one id (its index in `prefabs`), every slot the ids it
        // may take.
        public int[][] Options(List<GameObject> prefabs)
        {
            prefabs.Clear();
            var options = new int[slots.Length][];
            for (int s = 0; s < slots.Length; s++)
            {
                var ids = new List<int>();
                var list = slots[s] != null ? slots[s].prefabs : null;
                if (list != null)
                    foreach (var prefab in list)
                    {
                        // R1226: the Steam submission's rounds draw its own maps only, as the course table lists them.
                        if (prefab == null || !SteamEdition.Offers(s, prefab.name, false)) continue;
                        int id = prefabs.IndexOf(prefab);
                        if (id < 0)
                        {
                            id = prefabs.Count;
                            prefabs.Add(prefab);
                        }
                        if (!ids.Contains(id)) ids.Add(id);
                    }
                options[s] = ids.ToArray();
            }
            return options;
        }

        // R1117: what a room a player made may pick for a slot (PawnRushCoursePicks): the slot's prefabs, then its drafts -
        // but not the ending slot's (R1042: hall E is the one ending; halls A-D are drafts kept for the course prefab test),
        // except the trials of its last stair (R1215, ThroneTrialSection), which are there to be played.
        // The course table (PawnRushCourseTableWriter) writes the same list, so the reveal and the round agree.
        // R1226: the Steam submission leaves out what it does not ship, here and as it reads the table; the table itself is
        // written whole on every branch (`everything`).
        public List<GameObject> RoomList(int slot, bool everything = false)
        {
            var list = new List<GameObject>();
            var s = slot >= 0 && slot < slots.Length ? slots[slot] : null;
            if (s == null) return list;
            if (s.prefabs != null)
                foreach (var p in s.prefabs)
                    if (p != null && !list.Contains(p) && (everything || SteamEdition.Offers(slot, p.name, false))) list.Add(p);
            if (s.drafts != null)
                foreach (var p in s.drafts)
                    if (p != null && !list.Contains(p) && (s.kind != PawnRushSection.SlotKind.Final || p.GetComponent<ThroneTrialSection>() != null)
                        && (everything || SteamEdition.Offers(slot, p.name, true))) list.Add(p);
            return list;
        }

        // R1117: every slot's RoomList as ids, numbered on from Options' (call Options first with the same list).
        public int[][] RoomChoices(List<GameObject> prefabs)
        {
            var lists = new IReadOnlyList<GameObject>[slots.Length];
            for (int s = 0; s < slots.Length; s++) lists[s] = RoomList(s);
            return PawnRushCoursePicks.Choices(prefabs, lists);
        }

        public static Slot[] DefaultSlots()
        {
            var list = new Slot[PawnRushSections.SlotCount];
            for (int i = 0; i < list.Length; i++)
                list[i] = new Slot
                {
                    name = PawnRushSections.SlotNames[i],
                    kind = (PawnRushSection.SlotKind)PawnRushSections.Kind[i],
                };
            return list;
        }
    }
}
