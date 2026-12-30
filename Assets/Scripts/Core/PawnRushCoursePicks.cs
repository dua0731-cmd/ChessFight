namespace ChessFight.Network
{
    // R1117 (the user 2026-12-18: "방생성에서 현재 있는 모든 코스 맵이랑 미니게임을 선택 할 수 있게 해줘서 그게 실제로 나오게
    // 해"): the sections a room a player made plays, slot by slot, as its manager picks them on the room's settings window.
    // One number in room data "course" (the manager's ask "course"), four bits a slot:
    //   0     the slot is drawn from the round's seed, as every round has been (the first choice; a room that says
    //         nothing and a random match read it).
    //   n     the slot's n-th section on the room's list: the slot's own prefabs in the section set's order, then its
    //         drafts (the new maps still gray boxes - a round never draws them, a room may pick them). The ending slot
    //         lists the game's own hall and the throne rooms to be compared by playing (R1215): 0 and 1 are the same hall there.
    // Both the round (PawnRushRound, from the section set) and the entrance screen's course reveal (PawnRushCourseTable)
    // number the slot's list alike and pin it before the draw (Pin), so the reveal names what the round builds.
    // Core: no Unity, no Steam.
    public static class PawnRushCoursePicks
    {
        public const int Random = 0;
        const int Bits = 4, Mask = (1 << Bits) - 1;
        // The most sections a slot's list may offer a room (four bits, 0 being the draw).
        public const int MaxChoice = Mask;

        // What the running round plays: the match link sets it from the room before the round is built; offline it stays
        // as it is (0: every slot drawn), and the match's end puts it back.
        public static int Current;

        // The slot's pick in a packed number: 0 drawn, 1..MaxChoice a section on its list.
        public static int Get(int packed, int slot) =>
            packed <= 0 || slot < 0 || slot >= PawnRushSections.SlotCount ? Random : (packed >> (slot * Bits)) & Mask;

        // The packed number with the slot's pick changed (a pick out of range reads as the draw).
        public static int With(int packed, int slot, int choice)
        {
            packed = Clean(packed);
            if (slot < 0 || slot >= PawnRushSections.SlotCount) return packed;
            if (choice < 0 || choice > MaxChoice) choice = Random;
            int shift = slot * Bits;
            return (packed & ~(Mask << shift)) | (choice << shift);
        }

        // Only the slots' bits, never below 0 (what the room stores and every PC reads).
        public static int Clean(int packed) => packed <= 0 ? 0 : packed & ((1 << (PawnRushSections.SlotCount * Bits)) - 1);

        public static bool Any(int packed) => Clean(packed) != 0;

        // Pins the room's picks into the draw's options: a slot picked n takes the n-th id of choices[slot] and nothing
        // else, and a section pinned somewhere is taken off every slot left to the draw that has another option (so a
        // mini-game listed in both mini-game slots does not come twice). A pick past the end of its slot's list (a list
        // that has shrunk since the room was set) leaves the slot to the draw. Called before PawnRushSections.Choose,
        // alike on every PC: the draw then still takes one number from the seed for each slot, pinned or not.
        public static void Pin(int[][] options, int[][] choices, int packed)
        {
            if (options == null || choices == null || !Any(packed)) return;
            int slots = System.Math.Min(options.Length, choices.Length);
            var pinned = new bool[options.Length];
            var taken = new System.Collections.Generic.List<int>();
            for (int s = 0; s < slots; s++)
            {
                int pick = Get(packed, s);
                var list = choices[s];
                if (pick == Random || list == null || pick > list.Length) continue;
                options[s] = new[] { list[pick - 1] };
                pinned[s] = true;
                taken.Add(list[pick - 1]);
            }
            if (taken.Count == 0) return;
            for (int s = 0; s < options.Length; s++)
            {
                if (pinned[s] || options[s] == null) continue;
                var rest = new System.Collections.Generic.List<int>();
                foreach (int id in options[s]) if (!taken.Contains(id)) rest.Add(id);
                if (rest.Count > 0 && rest.Count < options[s].Length) options[s] = rest.ToArray();
            }
        }

        // The ids of each slot's list for Pin, numbered as the draw's options are: a section the draw already knows
        // (`distinct`, as PawnRushSectionSet.Options or PawnRushCourseTable.Options left it) keeps its id, a draft gets the
        // next one, slot after slot. The round (prefabs) and the course table (keys) both number through here.
        public static int[][] Choices<T>(System.Collections.Generic.List<T> distinct, System.Collections.Generic.IReadOnlyList<T>[] lists)
        {
            var choices = new int[lists == null ? 0 : lists.Length][];
            for (int s = 0; s < choices.Length; s++)
            {
                var list = lists[s];
                var ids = new System.Collections.Generic.List<int>();
                if (list != null)
                    foreach (var item in list)
                    {
                        if (item == null) continue;
                        int id = distinct.IndexOf(item);
                        if (id < 0)
                        {
                            id = distinct.Count;
                            distinct.Add(item);
                        }
                        if (!ids.Contains(id)) ids.Add(id);
                    }
                choices[s] = ids.ToArray();
            }
            return choices;
        }

        // One line for the log: "1 = 2 · 3 = 5" (slot = pick, the drawn slots left out), or "무작위".
        public static string Describe(int packed)
        {
            var text = new System.Text.StringBuilder();
            for (int s = 0; s < PawnRushSections.SlotCount; s++)
            {
                int pick = Get(packed, s);
                if (pick == Random) continue;
                if (text.Length > 0) text.Append(" · ");
                text.Append(s + 1).Append(" = ").Append(pick);
            }
            return text.Length == 0 ? "무작위" : text.ToString();
        }
    }
}
