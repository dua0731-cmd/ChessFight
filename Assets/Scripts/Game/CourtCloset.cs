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
        /// <summary>The kinds as 꾸미기 shows them (the user 2026-12-23: "칼 스킨 감정표현 탈 것 스프레이 순으로"); their numbers are the save's.</summary>
        public static readonly int[] KindOrder = { CourtInventory.Blade, CourtInventory.Emote, CourtInventory.Ride, CourtInventory.Spray };
        static readonly int[][] shelves = Enumerable.Range(0, CourtInventory.Kinds).Select(Sorted).ToArray();
        /// <summary>Everything there is, kind after kind.</summary>
        public static readonly int[] Order = KindOrder.SelectMany(kind => shelves[kind]).ToArray();

        /// <summary>What one kind's shelf shows, in its order: swords and emotes piece by piece (-1: everything).</summary>
        public static int[] Shelf(int kind) => kind < 0 ? Order : shelves[kind];

        static int[] Sorted(int kind) => Enumerable.Range(0, CourtInventory.Count).Where(i => CourtInventory.Kind(i) == kind)
            .OrderBy(i => kind == CourtInventory.Blade ? (i - CourtInventory.Swords) % CourtInventory.SwordPieces * 100 + i : kind == CourtInventory.Emote ? CourtInventory.Index(i) : i).ToArray();
        public const int Count = CourtInventory.Count, KindCount = CourtInventory.Kinds;
        // v1 is a collection from before 왕관 길 (R1262): read once, for a player who has no newer one, and left as it is for a build of
        // then on the same PC.
        static readonly string Prefix = SteamEdition.SavedKey("ChessFight.Closet.v2."), FirstPrefix = SteamEdition.SavedKey("ChessFight.Closet.v1.");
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
        static CrownWalk lastWalk;
        static float lastWalkAt = -1000f;
        const float WalkStays = 90f;
        static string receiptOwner;
        // R1142: what the matches did for the challenges, until the lobby has told it, and which of those reached have not been looked
        // at since (a bit each; kept, so the menu's dot is there the next day too).
        static readonly GoalNews news = new GoalNews();
        static readonly string UnseenPrefix = SteamEdition.SavedKey("ChessFight.Closet.Unseen.v1.");
        static int unseen;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            inventory = sandbox = null;
            generation = 0;
            receiptOwner = null;
            earnedInSession = 0;
            lastWalkAt = -1000f;
            news.Clear();
            unseen = 0;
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
        // R1262: the pawn walks for it (CourtInventory.Finish); `idle`: this player sat through it (MatchRecords).
        public static void OnMatchSaved(MatchRecord record, bool idle = false)
        {
            var inv = Current;
            var was = GoalNews.Read(inv);
            lastWalk = inv.Finish(MatchRecords.Book, record, idle);
            lastWalkAt = Time.realtimeSinceStartup;
            Save();
            if (receiptOwner != owner)
            {
                earnedInSession = 0;
                news.Clear();
                receiptOwner = owner;
            }
            earnedInSession += lastWalk.Crowns;
            news.Note(was, inv);
            int fresh = unseen;
            for (int i = 0; i < CourtInventory.Goals; i++)
                if (was[i] < CourtInventory.Target(i) && inv.Progress(i) >= CourtInventory.Target(i)) fresh |= 1 << i;
            SetUnseen(fresh);
        }

        /// <summary>R1262: what the match that has just ended did on the road (null: it was a while ago), for its result screen.</summary>
        public static CrownWalk? WalkNow => Time.realtimeSinceStartup - lastWalkAt < WalkStays ? lastWalk : (CrownWalk?)null;
        /// <summary>Where the pawn stands on it (왕관 길).</summary>
        public static CrownRoad Road => Current.Road;

        /// <summary>What the lobby has yet to tell of the challenges (NetworkHudView.GoalShow.cs); null: nothing.</summary>
        public static GoalNews News => receiptOwner != null && receiptOwner == MatchRecords.Owner ? news : null;

        /// <summary>A challenge's prize won and not looked at yet: the dot by 도전과제.</summary>
        public static bool UnseenNews { get { _ = Current; return unseen != 0; } }

        /// <summary>That one's prize was looked at (-1: all of them).</summary>
        public static void SeenNews(int goal = -1)
        {
            _ = Current;
            SetUnseen(goal < 0 ? 0 : unseen & ~(1 << goal));
        }

        static void SetUnseen(int goals)
        {
            if (unseen == goals) return;
            unseen = goals;
            if (preview) return;
            PlayerPrefs.SetInt(UnseenPrefix + owner, unseen);
            PlayerPrefs.Save();
        }

        public static bool TryTakeReceipt(out string line)
        {
            line = "";
            if (receiptOwner != MatchRecords.Owner || earnedInSession == 0) return false;
            line = Loc.F("경기 보상으로 왕관 {0}개를 받았어요", earnedInSession);
            earnedInSession = 0;
            return true;
        }

        public static void Refresh()
        {
            if (inventory == null || owner != MatchRecords.Owner || preview != MatchRecords.Previewing || (preview && capture != MatchRecords.Book))
            {
                earnedInSession = 0;
                news.Clear();
                receiptOwner = null;
                owner = MatchRecords.Owner;
                preview = MatchRecords.Previewing;
                capture = preview ? MatchRecords.Book : null;
                sandbox = null;
                inventory = CourtInventory.Read(preview ? "" : PlayerPrefs.GetString(Prefix + owner, PlayerPrefs.GetString(FirstPrefix + owner, "")));
                unseen = preview ? 0 : PlayerPrefs.GetInt(UnseenPrefix + owner, 0);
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
        public static int[] Wheel(PieceKind piece) => Active.Wheel(piece);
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
                case CourtInventory.Blade: return Loc.F("{0} 칼 스킨", Loc.T(ChessPieces.Name(CourtInventory.Fighter(item))));
                case CourtInventory.Ride: return Loc.T("연습장 탈것");
                case CourtInventory.Spray: return KindName(2);
                default: return Loc.F("{0} 감정표현", Loc.T(ChessPieces.Name(CourtInventory.Performer(item))));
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
