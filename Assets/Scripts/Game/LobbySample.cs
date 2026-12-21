using System.Collections.Generic;
using System.Globalization;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.Game
{
    // R1129: the approved lobby's goods (05_Claude_UI_Handoff interactions.js: items, cats, families, prices, order, tones,
    // and the first state's owned and worn). They are the mockup's test examples, not the game's: ChessFight has no shop
    // service, payment or inventory yet (01_BRIEF: "실결제 · 라이브 지급 · 서버 구조 변경은 진행하지 마"). What is bought or
    // worn here is this run's only - nothing is charged, granted, saved or sent - and every place that shows it says it
    // is a sample: the shop (NetworkHudView.Shop.cs, "시안용 가격 · 실제 결제 없음") and the profile panel's 장착 중
    // (NetworkHudView.Panels.cs).
    public static class LobbySample
    {
        static readonly string[] items =
        {
            "기본 검", "왕실 근위검", "장미 레이피어", "초승달 검", "태엽 목마", "오리 둥둥",
            "물방울 스프레이", "메롱!", "대포 카트", "체크메이트", "백기 투항", "하트 뿅",
        };
        static readonly string[] kinds = { "칼 스킨", "탈것", "스프레이", "감정표현" };
        static readonly int[] families = { 0, 0, 0, 0, 1, 1, 2, 3, 1, 2, 2, 3 };
        static readonly int[] prices = { 0, 3500, 3500, 4500, 0, 4500, 0, 1900, 4900, 1500, 1500, 1900 };
        // Each item's light and deep colour (the shelf card's ramp, the fitting room's light).
        static readonly uint[,] tones =
        {
            { 0x91A4BD, 0x3D526E }, { 0x57BAF8, 0x2843AB }, { 0xFB8879, 0xB93754 }, { 0x9C7BFC, 0x4739AA },
            { 0xFCD479, 0x976046 }, { 0x5CD7CB, 0x1979A2 }, { 0x86DBEC, 0x4566BA }, { 0xFFBE56, 0xD56042 },
            { 0xB691F4, 0x4D409E }, { 0xFF965D, 0xB94D61 }, { 0x5CB6C9, 0x315291 }, { 0xFF94AC, 0xB44789 },
        };

        // The shelf's order (the mockup's).
        public static readonly int[] Order = { 1, 5, 9, 11, 2, 8, 10, 7, 3, 4, 6, 0 };

        static readonly HashSet<int> owned = new HashSet<int> { 0, 4, 6, 7 };
        static readonly int[] worn = { 0, 4, -1, 7 };

        public static int Count => items.Length;
        public static int KindCount => kinds.Length;
        // Bumped by every purchase and change of what is worn, so the views redraw only then.
        public static int Version { get; private set; }

        public static string Name(int item) => Loc.T(items[item]);
        public static string KindName(int kind) => Loc.T(kinds[kind]);
        public static int Kind(int item) => families[item];
        public static bool Owned(int item) => owned.Contains(item);
        public static bool Worn(int item) => worn[families[item]] == item;
        public static int WornIn(int kind) => worn[kind];
        public static string Price(int item) => "₩" + prices[item].ToString("N0", CultureInfo.InvariantCulture);
        public static Color Light(int item) => SlantBox.Hex(tones[item, 0]);
        public static Color Deep(int item) => SlantBox.Hex(tones[item, 1]);
        public static string Picture(int item) => "gear" + item;

        // The mockup's second line over the item's name: where it is used.
        public static string Use(int item)
        {
            switch (families[item])
            {
                case 0: return Loc.T("소드 파이트") + "  /  " + Loc.T("칼 스킨");
                case 1: return Loc.T("탈것");
                case 2: return Loc.T("스프레이");
                default: return Loc.T("감정표현");
            }
        }

        // 구매 확인: the sample's own list only (no payment, no grant).
        public static void Buy(int item)
        {
            if (item < 0 || item >= items.Length || !owned.Add(item)) return;
            Version++;
        }

        // 장착하기: one per kind, owned only.
        public static void Wear(int item)
        {
            if (item < 0 || item >= items.Length || !Owned(item) || Worn(item)) return;
            worn[families[item]] = item;
            Version++;
        }
    }
}
