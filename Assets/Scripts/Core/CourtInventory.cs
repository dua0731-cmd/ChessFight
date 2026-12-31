using System;

namespace ChessFight.Network
{
    // The identifiers below are persistent. Display order and localized labels are independent.
    public sealed class CourtInventory
    {
        public const int Blade = 0, Ride = 1, Spray = 2, Emote = 3, Kinds = 4;
        // The sword skins (R1135; the user 2026-12-23: "칼 스킨은 승테스트에 있는 칼 스킨 꺼내서 적용 시켜"): each is one piece's own, five a set, a
        // new set at the end. 0-3 were swords for every piece, before these and never released: numbers no longer used.
        public const int Swords = 35, SwordPieces = 5, SwordSets = 3, Count = Swords + SwordPieces * SwordSets;
        static readonly PieceKind[] fighters =
            { PieceKind.King, PieceKind.Queen, PieceKind.Rook, PieceKind.Bishop, PieceKind.Knight };
        public const int Pages = 5, Buttons = EmoteSlots.PerPiece, Goals = 4;   // a key for each of a piece's emotes
        const int Gone = -1;
        static readonly int[] family = { Gone, Gone, Gone, Gone, Ride, Ride, Spray, Emote, Ride, Spray, Spray };
        static readonly int[] prizes = { 10, 37, 9, 39 };
        static readonly int[] targets = { 1, 5, 10, 3 };
        static readonly PieceKind[] performers =
            { PieceKind.Pawn, PieceKind.Rook, PieceKind.Knight, PieceKind.Bishop, PieceKind.Queen };
        const ulong Starter = (1UL << 4) | (1UL << 6);
        readonly int[] worn = { -1, -1, 6, -1 };       // the ride and the spray
        readonly int[] swords = { -1, -1, -1, -1, -1 };   // each fighter's skin, -1 its own sword
        // A cell stores the original animation's native slot (1..5), not the key it sits on.
        // Zero always means empty. R1135: a new collection starts with each piece's free one on Ctrl+1, so an emote plays before
        // anyone has opened 꾸미기, and one just bought goes on its piece's first empty key by itself.
        readonly byte[] keys = FreshKeys();
        readonly int[] progress = new int[4];
        ulong unlocked = Starter;
        // R1262: the crowns come from the road (왕관 길), and what was paid stays paid, whatever a thing costs later.
        CrownRoad road = new CrownRoad();
        int spent;
        public CrownRoad Road => road;
        public int Version { get; private set; }

        static byte[] FreshKeys()
        {
            var fresh = new byte[Pages * Buttons];
            for (int page = 0; page < Pages; page++) fresh[page * Buttons] = 1;
            return fresh;
        }

        public static int Kind(int id) => id < 0 || id >= Count ? Gone : id < family.Length ? family[id] : id < Swords ? Emote : Blade;
        public static int Index(int item) => item == 7 ? 0 : item >= 11 && item < Swords ? item - 10 : -1;
        public static int Show(int page, int native)
        {
            if (page < 0 || page >= Pages || native < 1 || native > EmoteSlots.PerPiece) return -1;
            int index = page * EmoteSlots.PerPiece + native - 1;
            return index == 0 ? 7 : 10 + index;
        }
        public static int Page(int item) => Index(item) < 0 ? -1 : Index(item) / EmoteSlots.PerPiece;
        public static PieceKind Performer(int item) => Page(item) < 0 ? PieceKind.King : performers[Page(item)];
        public static int Native(int item) => Index(item) < 0 ? 0 : 1 + Index(item) % EmoteSlots.PerPiece;
        /// <summary>In crowns, 0 for what is not for sale (the prices: CrownRules).</summary>
        public static int Cost(int id)
        {
            switch (Kind(id))
            {
                case Emote: return Native(id) == 1 ? 0 : CrownRules.Emote;
                case Blade: return GoalFor(id) >= 0 ? 0 : CrownRules.Sword(Set(id));
                default: return CrownRules.Ride(id);
            }
        }
        // What was paid before R1262, when every finished match gave a crown (Read, for a save from then).
        const int FirstWelcome = 3;
        static int FirstCost(int id) => Cost(id) == 0 ? 0 : Kind(id) == Emote ? 1 : Kind(id) == Blade ? 3 + Set(id) : id == 5 ? 3 : id == 8 ? 5 : 0;

        /// <summary>The piece a sword skin belongs to (the king for anything else).</summary>
        public static PieceKind Fighter(int item) => Kind(item) == Blade ? fighters[(item - Swords) % SwordPieces] : PieceKind.King;
        /// <summary>The set a sword skin came in, from 0 (-1 for anything else).</summary>
        public static int Set(int item) => Kind(item) == Blade ? (item - Swords) / SwordPieces : -1;
        /// <summary>A piece's skin of a set; -1 for none, as for the pawn, which plays no Sword Fight.</summary>
        public static int Sword(PieceKind piece, int set)
        {
            int p = Array.IndexOf(fighters, piece);
            return p < 0 || set < 0 || set >= SwordSets ? -1 : Swords + set * SwordPieces + p;
        }

        public int NativeKey(PieceKind piece, int key)
        {
            int page = Array.IndexOf(performers, piece);
            return page < 0 || key < 1 || key > Buttons ? 0 : keys[page * Buttons + key - 1];
        }
        /// <summary>R1220: the emote (native slot, 0 for none) in each place of the piece's wheel: what its Ctrl keys play, in
        /// their order, and in the empty places the ones it owns that are on no key.</summary>
        public int[] Wheel(PieceKind piece)
        {
            var places = new int[Buttons];
            int page = Array.IndexOf(performers, piece);
            if (page < 0) return places;
            for (int k = 0; k < Buttons; k++) places[k] = keys[page * Buttons + k];
            for (int native = 1; native <= EmoteSlots.PerPiece; native++)
            {
                if (!Owned(Show(page, native)) || Array.IndexOf(places, native) >= 0) continue;
                int free = Array.IndexOf(places, 0);
                if (free >= 0) places[free] = native;
            }
            return places;
        }
        public static int PageOf(PieceKind piece) => Array.IndexOf(performers, piece);
        public int BoundTo(int item)
        {
            int page = Page(item);
            if (page >= 0)
                for (int k = 0; k < Buttons; k++)
                    if (keys[page * Buttons + k] == Native(item)) return k + 1;
            return 0;
        }
        public bool Assign(int item, int key)
        {
            int page = Page(item);
            if (page < 0 || !Owned(item) || key < 0 || key > Buttons) return false;
            int old = BoundTo(item);
            if (old == key) return false;
            // What was on that key goes where this one came from: the two change places.
            if (old > 0) keys[page * Buttons + old - 1] = key > 0 ? keys[page * Buttons + key - 1] : (byte)0;
            if (key > 0) keys[page * Buttons + key - 1] = (byte)Native(item);
            Version++;
            return true;
        }

        // This copy is never serialized. Testers do not change their real collection or wallet.
        public CourtInventory TestCopy()
        {
            var copy = Read(Encode());
            for (int i = 0; i < Count; i++) if (Kind(i) >= 0) copy.unlocked |= 1UL << i;
            return copy;
        }

        public static int GoalFor(int id) => Array.IndexOf(prizes, id);
        public static int Prize(int goal) => prizes[goal];
        public static int Target(int goal) => targets[goal];
        public int Progress(int goal) => progress[goal];
        public bool Owned(int id) => Kind(id) >= 0 && (Native(id) == 1 || (unlocked & (1UL << id)) != 0);
        /// <summary>The ride or the spray in use, -1 for none.</summary>
        public int Equipped(int kind) => kind == Ride || kind == Spray ? worn[kind] : -1;
        public bool Wearing(int id)
        {
            int kind = Kind(id);
            return kind == Emote ? BoundTo(id) != 0 : kind == Blade ? swords[(id - Swords) % SwordPieces] == id : kind >= 0 && worn[kind] == id;
        }
        public int Balance => Math.Max(0, road.Crowns - spent);

        /// <summary>R1262: a match that has just gone into the book: the pawn walks (CrownRoad.Walk), the challenges come on.</summary>
        public CrownWalk Finish(RecordBook book, MatchRecord match, bool idle = false)
        {
            var walk = road.Walk(book, match, idle);
            Version++;
            Reconcile(book);
            return walk;
        }

        // Read lifetime totals, never the bounded list of recent matches. A held/leaver
        // record is not a completion. Rejoin replaces that record, never pays it twice.
        public bool Reconcile(RecordBook book)
        {
            if (book == null) return false;
            var a = book.All;
            var b = book.CustomAll;
            int complete = Math.Max(0, a.Games - a.Left + b.Games - b.Left);
            int wins = 0;
            // Every version of 폰 러쉬, those this build does not offer too (R1197: 추가판 is only in the team's test builds, and
            // what was won in it stays won).
            foreach (var v in GameModes.PawnRushVersions) wins += book.Mode(v.Key).Wins + book.CustomMode(v.Key).Wins;
            int ko = book.Mode(GameModes.SwordFight.Key).Knockouts + book.CustomMode(GameModes.SwordFight.Key).Knockouts;
            var old = Version;
            if (road.Settle(book)) Version++;
            for (int i = 0; i < prizes.Length; i++)
            {
                int n = i == 2 ? wins : i == 3 ? ko : complete;
                int current = Math.Min(Target(i), Math.Max(progress[i], n));
                if (current != progress[i]) { progress[i] = current; Version++; }
                if (current == Target(i) && !Owned(prizes[i])) { unlocked |= 1UL << prizes[i]; Version++; }
            }
            return old != Version;
        }

        public bool Purchase(int id)
        {
            if (!Take(id)) return false;
            if (Kind(id) == Emote)
                for (int key = 1; key <= Buttons; key++)
                    if (NativeKey(Performer(id), key) == 0) { Assign(id, key); break; }
            return true;
        }

        bool Take(int id)
        {
            int amount = Cost(id);
            if (amount <= 0 || Owned(id) || Balance < amount) return false;
            unlocked |= 1UL << id;
            spent += amount;
            Version++;
            return true;
        }

        // Once more takes it off: the piece's own sword again, or the eagle.
        public bool Equip(int id)
        {
            if (!Owned(id) || Kind(id) == Emote) return false;
            var slots = Kind(id) == Blade ? swords : worn;
            int slot = Kind(id) == Blade ? (id - Swords) % SwordPieces : Kind(id);
            slots[slot] = slots[slot] == id ? -1 : id;
            Version++;
            return true;
        }

        // What others see, four bits each: the ride and the spray (their numbers + 1), then each fighter's sword (its set + 1); 0 is
        // none. Cosmetic choices only: peers never receive progress or currency.
        public const int LookBits = 8 + 4 * SwordPieces;

        public int Look
        {
            get
            {
                int bits = (worn[Ride] + 1) | (worn[Spray] + 1) << 4;
                for (int p = 0; p < SwordPieces; p++) bits |= (Set(swords[p]) + 1) << (8 + 4 * p);
                return bits;
            }
        }

        static bool Sane(int look) => look >= 0 && look >> LookBits == 0;

        /// <summary>The ride or the spray of a look; -1 for none, or nonsense.</summary>
        public static int Choice(int look, int kind)
        {
            if (!Sane(look) || (kind != Ride && kind != Spray)) return -1;
            int id = ((look >> (kind == Ride ? 0 : 4)) & 15) - 1;
            return Kind(id) == kind ? id : -1;
        }

        /// <summary>The skin that piece's sword wears in a look; -1 for its own sword.</summary>
        public static int SwordOf(int look, PieceKind piece)
        {
            int p = Array.IndexOf(fighters, piece);
            return p < 0 || !Sane(look) ? -1 : Sword(piece, ((look >> (8 + 4 * p)) & 15) - 1);
        }

        public string Encode()
        {
            var map = new char[keys.Length];
            for (int i = 0; i < map.Length; ++i) map[i] = (char)('0' + keys[i]);
            // A piece whose keys the player emptied says so (9 is no slot): nothing but zeros is a save from before the free one
            // had a key, and gets it.
            for (int page = 0; page < Pages; page++) if (Bare(page)) map[page * Buttons] = Emptied;
            return FormattableString.Invariant($"5:{spent}:{unlocked}:{Look}:{progress[2]}:{progress[3]}:{new string(map)}:{progress[1]}:{road.Encode()}");
        }

        const char Emptied = '9';

        bool Bare(int page)
        {
            for (int k = 0; k < Buttons; k++) if (keys[page * Buttons + k] != 0) return false;
            return true;
        }

        public static CourtInventory Read(string data)
        {
            var inv = new CourtInventory();
            if (string.IsNullOrEmpty(data)) return inv;
            string[] f = data.Split(':');
            // 5 (R1262): the crowns paid, the things, the look, the challenges' wins and knockouts, the keys, the matches of theirs,
            // the road. Before it the first number was the matches finished, which were the crowns earned.
            bool walks = f.Length == 9 && f[0] == "5";
            bool current = walks || f.Length == 7 && (f[0] == "4" || f[0] == "3");
            bool legacy = f.Length == 6 && (f[0] == "1" || f[0] == "2");
            CrownRoad road = null;
            int matches = 0;
            if ((!current && !legacy) || !int.TryParse(f[1], out int n) || n < 0 || n > 100000000
                || !ulong.TryParse(f[2], out ulong owned) || (!walks && owned >= 1UL << Count)
                || !int.TryParse(f[3], out int look) || !Sane(look)
                || !int.TryParse(f[4], out int wins) || !int.TryParse(f[5], out int ko)
                || (walks && (!int.TryParse(f[7], out matches) || matches < 0 || (road = CrownRoad.Read(f[8])) == null))) return inv;
            if (!walks) matches = n;
            inv.road = road ?? CrownRoad.From(FirstWelcome + n);
            inv.progress[0] = Math.Min(matches, Target(0));
            inv.progress[1] = Math.Min(matches, Target(1));
            inv.progress[2] = Math.Min(Target(2), Math.Max(0, wins));
            inv.progress[3] = Math.Min(Target(3), Math.Max(0, ko));
            for (int i = 0; i < prizes.Length; i++) if (inv.progress[i] == Target(i)) inv.unlocked |= 1UL << prizes[i];
            if (walks)
            {
                inv.spent = n;
                // Everything bought, what a newer build sells too (not shown here, and not lost): a prize goes by its challenge.
                foreach (int prize in prizes) owned &= ~(1UL << prize);
                inv.unlocked |= owned;
            }
            else
                for (int i = 0; i < Count; i++)
                {
                    int paid = FirstCost(i);
                    if ((owned & (1UL << i)) == 0 || paid <= 0 || (legacy && Kind(i) == Emote) || inv.Balance < paid) continue;
                    inv.unlocked |= 1UL << i;
                    inv.spent += paid;
                }
            // Before 4 a look began with the one sword every piece held.
            if (!walks && f[0] != "4") look >>= 4;
            for (int k = Ride; k <= Spray; k++) inv.worn[k] = inv.Owned(Choice(look, k)) ? Choice(look, k) : -1;
            for (int p = 0; p < SwordPieces; p++) inv.swords[p] = inv.Owned(SwordOf(look, fighters[p])) ? SwordOf(look, fighters[p]) : -1;
            int row = current ? f[6].Length / Pages : 0;   // four keys a piece in JY-steam's saves
            if (row >= 4 && row <= Buttons && f[6].Length == row * Pages)
                for (int page = 0; page < Pages; page++)
                {
                    string cells = f[6].Substring(page * row, row);
                    if (cells == new string('0', row)) continue;
                    inv.keys[page * Buttons] = 0;
                    for (int k = 0; k < row; k++)
                    {
                        int item = Show(page, cells[k] - '0');
                        if (item >= 0 && inv.Owned(item) && !inv.Wearing(item)) inv.Assign(item, k + 1);
                    }
                }
            inv.Version = 0;
            return inv;
        }
    }
}
