using System;

namespace ChessFight.Network
{
    // The identifiers below are persistent. Display order and localized labels are independent.
    public sealed class CourtInventory
    {
        public const int Blade = 0, Ride = 1, Spray = 2, Emote = 3, Kinds = 4, Count = 35;
        public const int Pages = 5, Buttons = 4;
        const int Welcome = 3;
        static readonly int[] family = { Blade, Blade, Blade, Blade, Ride, Ride, Spray, Emote, Ride, Spray, Spray };
        static readonly int[] prizes = { 10, 1, 9, 3 };
        static readonly int[] targets = { 1, 5, 10, 3 };
        static readonly PieceKind[] performers =
            { PieceKind.Pawn, PieceKind.Rook, PieceKind.Knight, PieceKind.Bishop, PieceKind.Queen };
        const ulong Starter = (1UL << 0) | (1UL << 4) | (1UL << 6);
        readonly int[] worn = { 0, -1, 6, -1 };
        // A cell stores the original animation's native slot (1..5), not the physical shortcut (1..4).
        // Zero always means empty, including for an owned performance that has never been assigned.
        readonly byte[] keys = new byte[Pages * Buttons];
        readonly int[] progress = new int[4];
        ulong unlocked = Starter;
        int earned;
        public int Version { get; private set; }

        public static int Kind(int id) => id < 0 || id >= Count ? -1 : id < family.Length ? family[id] : Emote;
        public static int Index(int item) => item == 7 ? 0 : item >= 11 && item < Count ? item - 10 : -1;
        public static int Show(int page, int native)
        {
            if (page < 0 || page >= Pages || native < 1 || native > EmoteSlots.PerPiece) return -1;
            int index = page * EmoteSlots.PerPiece + native - 1;
            return index == 0 ? 7 : 10 + index;
        }
        public static int Page(int item) => Index(item) < 0 ? -1 : Index(item) / EmoteSlots.PerPiece;
        public static PieceKind Performer(int item) => Page(item) < 0 ? PieceKind.King : performers[Page(item)];
        public static int Native(int item) => Index(item) < 0 ? 0 : 1 + Index(item) % EmoteSlots.PerPiece;
        public static int Cost(int id) => Kind(id) == Emote ? Native(id) == 1 ? 0 : 1
            : id == 2 || id == 5 ? 3 : id == 8 ? 5 : 0;

        public int NativeKey(PieceKind piece, int key)
        {
            int page = Array.IndexOf(performers, piece);
            return page < 0 || key < 1 || key > Buttons ? 0 : keys[page * Buttons + key - 1];
        }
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
            if (old > 0) keys[page * Buttons + old - 1] = 0;
            if (key > 0) keys[page * Buttons + key - 1] = (byte)Native(item);
            Version++;
            return true;
        }

        // This copy is never serialized. Testers do not change their real collection or wallet.
        public CourtInventory TestCopy()
        {
            var copy = Read(Encode());
            int extra = 0;
            for (int i = 0; i < Count; i++)
                if (!copy.Owned(i)) { copy.unlocked |= 1UL << i; extra += Cost(i); }
            copy.earned += extra;
            return copy;
        }

        public static int GoalFor(int id) => Array.IndexOf(prizes, id);
        public static int Prize(int goal) => prizes[goal];
        public static int Target(int goal) => targets[goal];
        public int Progress(int goal) => progress[goal];
        public bool Owned(int id) => Kind(id) >= 0 && (Native(id) == 1 || (unlocked & (1UL << id)) != 0);
        public int Equipped(int kind) => kind >= 0 && kind < Kinds ? worn[kind] : -1;
        public bool Wearing(int id) => Kind(id) == Emote ? BoundTo(id) != 0 : id >= 0 && Equipped(Kind(id)) == id;
        public int Balance
        {
            get
            {
                int n = Welcome + earned;
                for (int i = 0; i < Count; i++) if (Owned(i)) n -= Cost(i);
                return Math.Max(0, n);
            }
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
            var versions = GameModes.Versions(GameModes.KingRush.Key);
            if (versions == null) wins = book.Mode(GameModes.KingRush.Key).Wins + book.CustomMode(GameModes.KingRush.Key).Wins;
            else foreach (var v in versions) wins += book.Mode(v.Key).Wins + book.CustomMode(v.Key).Wins;
            int ko = book.Mode(GameModes.SwordFight.Key).Knockouts + book.CustomMode(GameModes.SwordFight.Key).Knockouts;
            var old = Version;
            if (earned < complete) { earned = complete; Version++; }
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
            int amount = Cost(id);
            if (amount <= 0 || Owned(id) || Balance < amount) return false;
            unlocked |= 1UL << id;
            Version++;
            return true;
        }

        // Unequipping restores the native sword or eagle. The two shortcuts can also be cleared.
        public bool Equip(int id)
        {
            if (!Owned(id) || Kind(id) == Emote) return false;
            int kind = Kind(id);
            int next = Wearing(id) ? (kind == Blade ? 0 : -1) : id;
            if (next == worn[kind]) return false;
            worn[kind] = next;
            Version++;
            return true;
        }

        // Four compact nibbles contain cosmetic choices only. Peers never receive progress or currency.
        public int Look
        {
            get
            {
                int bits = 0;
                for (int i = 0; i < Kinds; i++) bits |= (worn[i] + 1) << (4 * i);
                return bits;
            }
        }

        public static int Choice(int bits, int kind)
        {
            if (kind < 0 || kind >= Kinds || bits < 0 || bits > 65535) return -1;
            int id = ((bits >> (kind * 4)) & 15) - 1;
            return kind != Emote && Kind(id) == kind ? id : -1;
        }

        public string Encode()
        {
            var map = new char[keys.Length];
            for (int i = 0; i < map.Length; ++i) map[i] = (char)('0' + keys[i]);
            return FormattableString.Invariant($"3:{earned}:{unlocked}:{Look}:{progress[2]}:{progress[3]}:{new string(map)}");
        }

        public static CourtInventory Read(string data)
        {
            var inv = new CourtInventory();
            if (string.IsNullOrEmpty(data)) return inv;
            string[] f = data.Split(':');
            bool current = f.Length == 7 && f[0] == "3";
            bool legacy = f.Length == 6 && (f[0] == "1" || f[0] == "2");
            if ((!current && !legacy) || !int.TryParse(f[1], out int n) || n < 0 || n > 100000000
                || !ulong.TryParse(f[2], out ulong owned) || owned >= 1UL << Count
                || !int.TryParse(f[3], out int look) || look < 0 || look > 65535
                || !int.TryParse(f[4], out int wins) || !int.TryParse(f[5], out int ko)) return inv;
            inv.earned = n;
            inv.progress[0] = Math.Min(n, Target(0));
            inv.progress[1] = Math.Min(n, Target(1));
            inv.progress[2] = Math.Min(Target(2), Math.Max(0, wins));
            inv.progress[3] = Math.Min(Target(3), Math.Max(0, ko));
            for (int i = 0; i < prizes.Length; i++) if (inv.progress[i] == Target(i)) inv.unlocked |= 1UL << prizes[i];
            for (int i = 0; i < Count; i++)
                if ((owned & (1UL << i)) != 0 && Cost(i) > 0 && (current || Kind(i) != Emote)) inv.Purchase(i);
            for (int k = 0; k < Emote; k++)
            {
                int item = Choice(look, k);
                inv.worn[k] = inv.Owned(item) ? item : (k == Blade ? 0 : -1);
            }
            if (current && f[6].Length == inv.keys.Length)
                for (int i = 0; i < inv.keys.Length; ++i)
                {
                    int item = Show(i / Buttons, f[6][i] - '0');
                    if (item >= 0 && inv.Owned(item) && !inv.Wearing(item)) inv.Assign(item, i % Buttons + 1);
                }
            inv.Version = 0;
            return inv;
        }
    }
}
