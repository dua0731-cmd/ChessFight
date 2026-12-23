using System.Linq;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.Game
{
    // One local collection per record owner. Preview books in editor captures have no access to the save.
    public static class CourtCloset
    {
        static readonly string[] items =
        {
            "", "", "", "", "태엽 목마", "오리 둥둥",
            "물방울 스프레이", "한 칸 행진", "대포 카트", "체크메이트", "백기 투항",
            "주먹 불끈", "깡충깡충 춤", "눈 가리고 숨기", "땅 치며 울상", "직선 쿵쿵",
            "철벽 자랑", "성벽 축제", "와르르", "전면 포격", "ㄱ자 뜀",
            "한 판 붙자", "말발굽 탭댄스", "짚더미로 쏙", "불타는 질주", "대각선 미끄러짐",
            "한 수 아래", "종소리 지그재그", "들통", "벼락", "사방 회전",
            "부채 너머로", "여왕의 왈츠", "잠시 실례", "여왕의 진노",
            "옥새", "별자리", "서리 성채", "스테인드글라스", "갈래 번개",
            "백사자", "모르포 나비 날개", "청화백자 성채", "자수정 주교관", "천마의 날개",
            "일월오봉", "봉황과 모란", "해태와 성문", "학과 구름", "천리마",
        };
        static readonly string[] kinds = { "칼 스킨", "탈것", "스프레이", "감정표현" };
        // Everything, some of each kind first: a row of a sword, a ride, a spray and an emote.
        public static readonly int[] Order =
        {
            45, 5, 9, 11, 36, 8, 10, 12, 37, 4, 6, 13,
            40, 35, 41, 46, 42, 47, 38, 43, 48, 39, 44, 49,
            7, 14, 15, 16, 17, 18, 19, 20, 21, 22, 23, 24, 25, 26, 27, 28, 29, 30, 31, 32, 33, 34
        };
        static readonly int[][] shelves = new int[CourtInventory.Kinds][];

        /// <summary>What one kind's shelf shows, in its order: swords and emotes piece by piece (-1: everything).</summary>
        public static int[] Shelf(int kind)
        {
            if (kind < 0) return Order;
            return shelves[kind] ??= Order.Where(i => CourtInventory.Kind(i) == kind)
                .OrderBy(i => kind == CourtInventory.Blade ? (i - CourtInventory.Swords) % CourtInventory.SwordPieces * 100 + i : kind == CourtInventory.Emote ? CourtInventory.Index(i) : i).ToArray();
        }
        public const int Count = CourtInventory.Count, KindCount = CourtInventory.Kinds;
        const string Prefix = "ChessFight.Closet.v1.";
        static string owner;
        static bool preview;
        static RecordBook capture;
        static CourtInventory inventory, sandbox;
        public static bool InTest => sandbox != null;
        public static bool TestingEnabled
        {
            get
            {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                return true;
#else
                return false;
#endif
            }
        }

        public static void ToggleTest()
        {
            if (!TestingEnabled) return;
            Refresh();
            sandbox = sandbox == null ? inventory.TestCopy() : null;
            generation++;
        }
        static CourtInventory Active { get { var real = Current; return sandbox ?? real; } }
        static int generation;
        static int earnedInSession;
        static ulong pendingGifts;
        static string receiptOwner;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            inventory = sandbox = null;
            generation = 0;
            receiptOwner = null;
            pendingGifts = 0;
            earnedInSession = 0;
            owner = null;
            preview = false;
            capture = null;
        }

        static CourtInventory Current
        {
            get
            {
                if (inventory == null || owner != MatchRecords.Owner || preview != MatchRecords.Previewing || (preview && capture != MatchRecords.Book)) Refresh();
                return inventory;
            }
        }

        // Called only after a record is accepted. A rematch may finish before the player visits the lobby again.
        public static void OnMatchSaved()
        {
            var inv = Current;
            int before = inv.Balance;
            ulong got = 0;
            for (int i = 0; i < Count; ++i)
                if (CourtInventory.GoalFor(i) >= 0 && !inv.Owned(i)) got |= 1UL << i;
            Refresh();
            if (receiptOwner != owner)
            {
                earnedInSession = 0;
                pendingGifts = 0;
                receiptOwner = owner;
            }
            earnedInSession += Mathf.Max(0, inv.Balance - before);
            for (int i = 0; i < Count; ++i)
                if ((got & (1UL << i)) != 0 && inv.Owned(i)) pendingGifts |= 1UL << i;
        }

        public static bool TryTakeReceipt(out string line)
        {
            line = "";
            if (receiptOwner != MatchRecords.Owner || (earnedInSession == 0 && pendingGifts == 0)) return false;
            if (earnedInSession > 0) line = Loc.F("경기 완료 · 왕관 +{0}", earnedInSession);
            for (int id = 0; id < Count; ++id)
                if ((pendingGifts & (1UL << id)) != 0)
                    line += (line.Length == 0 ? "" : "   ·   ") + Loc.F("{0} 획득", Name(id));
            earnedInSession = 0;
            pendingGifts = 0;
            return true;
        }

        public static void Refresh()
        {
            if (inventory == null || owner != MatchRecords.Owner || preview != MatchRecords.Previewing || (preview && capture != MatchRecords.Book))
            {
                earnedInSession = 0;
                pendingGifts = 0;
                receiptOwner = null;
                owner = MatchRecords.Owner;
                preview = MatchRecords.Previewing;
                capture = preview ? MatchRecords.Book : null;
                sandbox = null;
                inventory = CourtInventory.Read(preview ? "" : PlayerPrefs.GetString(Prefix + owner, ""));
                generation++;
            }
            if (inventory.Reconcile(MatchRecords.Book)) Save();
        }

        static void Save()
        {
            generation++;
            if (preview) return;
            PlayerPrefs.SetString(Prefix + owner, inventory.Encode());
            PlayerPrefs.Save();
        }

        public static int Version { get { _ = Current; return generation; } }
        public static int Look => Active.Look;
        public static int Balance => Current.Balance;
        public static int Progress(int i) => Current.Progress(i);
        public static string Name(int item) => Loc.T(items[item]);
        public static string KindName(int kind) => Loc.T(kinds[kind]);
        public static int Kind(int item) => CourtInventory.Kind(item);
        public static bool Owned(int item) => Active.Owned(item);
        public static bool Worn(int item) => Active.Wearing(item);
        public static int WornIn(int kind) => Active.Equipped(kind);
        public static int NativeKey(PieceKind piece, int key) => Active.NativeKey(piece, key);
        public static int BoundTo(int item) => Active.BoundTo(item);
        public static int Slot(int item, int key) => CourtInventory.Show(CourtInventory.Page(item), NativeKey(CourtInventory.Performer(item), key));
        public static bool Assign(int item, int key)
        {
            if (!Active.Assign(item, key)) return false;
            if (InTest) generation++; else Save();
            return true;
        }
        // A spray's own picture, the one it leaves on the ground (Resources/CourtUI); null for anything else.
        public static Texture2D SprayPicture(int item) =>
            Kind(item) == CourtInventory.Spray ? Resources.Load<Texture2D>("CourtUI/gear" + item) : null;
        public static string Price(int item) => CourtInventory.Cost(item) == 1
            ? Loc.T("왕관 1개") : Loc.F("왕관 {0}개", CourtInventory.Cost(item));

        /// <summary>Whose it is: a sword skin and an emote are one piece's, a ride and a spray everyone's.</summary>
        public static bool PieceOf(int item, out PieceKind piece)
        {
            int kind = Kind(item);
            piece = kind == CourtInventory.Emote ? CourtInventory.Performer(item) : CourtInventory.Fighter(item);
            return kind == CourtInventory.Emote || kind == CourtInventory.Blade;
        }

        public static string Use(int item)
        {
            switch (Kind(item))
            {
                case CourtInventory.Blade: return Loc.T(ChessPieces.Name(CourtInventory.Fighter(item))) + "  ·  " + KindName(0);
                case CourtInventory.Ride: return Loc.T("연습장") + "  ·  " + KindName(1);
                case CourtInventory.Spray: return KindName(2);
                default: return Loc.T(ChessPieces.Name(CourtInventory.Performer(item))) + "  ·  " + KindName(3);
            }
        }

        public static bool Buy(int item)
        {
            if (InTest || !Current.Purchase(item)) return false;
            Save();
            return true;
        }

        public static bool Wear(int item)
        {
            if (!Active.Equip(item)) return false;
            if (InTest) generation++; else Save();
            return true;
        }
    }
}
