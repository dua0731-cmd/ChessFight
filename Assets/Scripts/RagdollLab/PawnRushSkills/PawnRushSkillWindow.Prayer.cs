using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// R1251 (dy 2026-12-30: "지금 개발자용 스킬 트리가 있거든 ... 우리들이 그냥 테스트용으로 마음껏 스킬 써보고 바꾸고 넣었다 뺄 수 있게
    /// 만든 게 있어. 거기에 이제 관련된 시스템을 추가하는 게 먼저일 거야"): the skill tree's fourth tab, "기도" - the layer the
    /// bishop's prayer lays on the skills. The prayer itself is a card like any other (dragged onto a slot); under it its
    /// twenty-seven results in the six cells they are drawn from (behind or ahead, step 1 to 3). Each result's card
    ///   - goes onto a slot by itself: used at once, without praying ("전부 바로 써 볼 수 있는 시험용 키");
    ///   - has a switch that takes it out of the draw and puts it back, and one that lets nothing else come out.
    /// Above them two switches: whose list is drawn from (found from the race, or held to one side) and the way he prays (on
    /// the spot, or crawling: both made, to be compared). Everything here is the loadout's (PawnRushLoadout, two numbers a
    /// change): the room's manager changes it for everyone, and it is kept on its PC like the rest.
    /// </summary>
    public partial class PawnRushSkillWindow
    {
        static readonly string[] WayText = { "기도하고 고르기", "바로 고르기", "뽑기" };
        // (On the switch the quick way stands beside the first; the loadout's numbers: PawnRushLoadout.prayWay.)
        static readonly int[] WayOf = { PawnRushLoadout.PrayAndPick, PawnRushLoadout.PickAtOnce, PawnRushLoadout.PrayAndDraw };
        static string WayName(PawnRushLoadout lo) => WayText[Mathf.Max(0, System.Array.IndexOf(WayOf, lo != null ? lo.prayWay : 0))];
        int prayClick;   // the card of this tab the mouse went down on

        /// <summary>Where a card of this tab goes on a click: the slot that holds the prayer or one of its results now, else E.</summary>
        int PraySlot(PawnRushLoadout lo)
        {
            for (int k = 0; k < PawnRushLoadout.MaxNormal; k++)
                if (PawnRushSkillIds.OfPrayer(lo.Raw(pieceRow, k))) return k;
            return 1;
        }

        /// <summary>The bishop's ways to his results, both keys at once: the stole and the wheel (dy 2027-01-01: what he has from the start), the stole and
        /// the prayer, or the tithe and the wheel (2026-12-31).</summary>
        static readonly string[] SetText = { "영대 + 십일조 룰렛", "영대 + 기도", "십일조 걷기 + 룰렛" };
        static readonly int[][] SetOf =
        {
            new[] { PawnRushSkillIds.CrossRope, PawnRushSkillIds.Roulette }, new[] { PawnRushSkillIds.CrossRope, PawnRushSkillIds.Prayer },
            new[] { PawnRushSkillIds.TitheWalk, PawnRushSkillIds.Roulette },
        };

        int SetNow(PawnRushLoadout lo)
        {
            for (int i = 0; i < SetOf.Length; i++) if (lo.Raw(BishopRow, 0) == SetOf[i][0] && lo.Raw(BishopRow, 1) == SetOf[i][1]) return i;
            return -1;
        }

        void PutSet(int i)
        {
            Put(BishopRow, 0, SetOf[i][0]);
            if (messageWarn && Time.unscaledTime < messageUntil) return;
            Put(BishopRow, 1, SetOf[i][1]);
            Say(i == 0 ? "비숍 F ← 영대, E ← 십일조 룰렛 · 영대로 끌고 패대기쳐 동전을 털고, E로 룰렛을 돌려요"
                : i == 1 ? "비숍 F ← 영대, E ← 기도" : "비숍 F ← 십일조 걷기, E ← 십일조 룰렛 · F로 동전을 걷어 E로 룰렛을 돌려요", false);
        }

        void PutPrayer(PawnRushLoadout lo, int id)
        {
            int slot = id == PawnRushSkillIds.TitheWalk ? 0 : id == PawnRushSkillIds.Roulette ? 1 : PraySlot(lo);
            if (lo.Raw(pieceRow, slot) != id) Put(pieceRow, slot, id);
            if (messageWarn && Time.unscaledTime < messageUntil) return;   // (why it did not go in)
            string at = $"{ChessPieces.Name(PawnRushLoadout.RowPieces[pieceRow])} {KeyShort(slot)}";
            Say(id != PawnRushSkillIds.Prayer ? $"{at} ← {PawnRushSkillBook.Name(id)} · 창을 닫고 {KeyShort(slot)}를 누르면 바로 써요"
                : lo.prayFree ? $"{at} ← 기도 · 창을 닫고 {KeyShort(slot)}를 누르면 {PawnRushPrayer.Count}개가 떠요" : $"{at} ← 기도 · 창을 닫고 {KeyShort(slot)}를 1초 누르고 있으면 기도를 시작해요", false);
        }

        static readonly string[] SideText = { "저절로", "뒤처졌을 때", "앞서 있을 때" }, PoseText = { "제자리", "기어가며" };
        static readonly Color GiftTint = new Color32(0xF6, 0xD8, 0x7A, 0xFF);

        static int BishopRow => System.Array.IndexOf(PawnRushLoadout.RowPieces, PieceKind.Bishop);

        PrayerNumbers PrayNumbers => Skills != null ? Skills.pray : null;

        void BuildPrayerLines()
        {
            var n = PrayNumbers;
            var own = PawnRushSkillBook.Find(PawnRushSkillIds.Prayer);
            if (own != null) lines.Add(new Line { entry = own });
            lines.Add(new Line { head = "십일조 룰렛 (동전을 모아 룰렛을 돌려요)" });
            foreach (int id in new[] { PawnRushSkillIds.Roulette, PawnRushSkillIds.TitheWalk })
            {
                var entry = PawnRushSkillBook.Find(id);
                if (entry != null && listed.Add(id)) lines.Add(new Line { entry = entry });
            }
            for (int side = 0; side < 2; side++)
                for (int step = 1; step <= PawnRushPrayer.Steps; step++)
                {
                    float held = n == null ? 0f : step == 1 ? n.one : step == 2 ? n.two : n.three;
                    lines.Add(new Line { head = $"{(side == 0 ? "뒤처졌을 때 (앞선 적 방해)" : "앞서 있을 때 (쫓아오는 적 골탕)")} · {step}단계 · {held:0.#}초 기도" });
                    foreach (int id in PawnRushPrayer.Cell(side == 1, step))
                    {
                        var entry = PawnRushSkillBook.Find(id);
                        if (entry != null && listed.Add(id)) lines.Add(new Line { entry = entry });
                    }
                }
        }

        /// <summary>The two switches over the cards; returns how much room they took.</summary>
        float DrawPrayerSwitches(PawnRushLoadout lo, Rect r)
        {
            float x = r.x, w = TextW("비숍 F · E", smallOne) + 10f;
            GUI.Label(new Rect(x, r.y, w, 26f), "비숍 F · E", smallOne);
            int set = Segments(x + w, r.y, 26f, SetText, SetNow(lo), TextW(SetText[0], label) + 22f);
            if (set >= 0 && set != SetNow(lo)) PutSet(set);
            r.y += 32f;
            return 32f + DrawPrayerWays(lo, r);
        }

        float DrawPrayerWays(PawnRushLoadout lo, Rect r)
        {
            // dy 2026-12-30: in the prototype the one wanted is clicked; the draw as it was planned is one switch away.
            float x = r.x, w = TextW("쓰는 법", smallOne) + 10f;
            GUI.Label(new Rect(x, r.y, w, 26f), "쓰는 법", smallOne);
            x += w;
            float ww = TextW(WayText[0], label) + 22f;
            int way = Segments(x, r.y, 26f, WayText, System.Array.IndexOf(WayOf, lo.prayWay), ww);
            if (way >= 0 && WayOf[way] != lo.prayWay && Change(PawnRushLoadout.OpPrayDraw, WayOf[way]))
                Say(way == 2 ? "기도한 단계에서 랜덤으로 하나가 나와요 (원래 컨셉)" : way == 1 ? $"기도하지 않고 {PawnRushPrayer.Count}개를 바로 띄워 골라요 (시험용)" : "기도를 마치면 도달한 단계까지의 것 중에서 클릭해 골라요", false);
            x += (ww - 1f) * 3f + 14f;
            if (!lo.prayDraw)
            {
                GUI.Label(new Rect(x, r.y, r.xMax - x, 26f), Fit(lo.prayFree ? $"기도 없이 {PawnRushPrayer.Count}개를 띄워요" : "기도한 만큼 열려요", smallOne, r.xMax - x), smallOne);
                return 36f;
            }
            r.y += 32f;
            x = r.x;
            w = TextW("뽑는 목록", smallOne) + 10f;
            GUI.Label(new Rect(x, r.y, w, 26f), "뽑는 목록", smallOne);
            x += w;
            float sw = TextW(SideText[1], label) + 20f;
            int side = Segments(x, r.y, 26f, SideText, Mathf.Clamp(lo.praySide, 0, 2), sw);
            if (side >= 0 && side != lo.praySide && Change(PawnRushLoadout.OpPraySide, side))
                Say(side == 0 ? "앞서 있는지 뒤처졌는지는 순위를 보고 저절로 정해요" : $"순위와 상관없이 '{SideText[side]}' 목록에서 뽑아요", false);
            x += (sw - 1f) * 3f + 18f;
            w = TextW("자세", smallOne) + 10f;
            float pw = TextW(PoseText[1], label) + 20f;
            float used = 26f;
            float y = r.y;
            if (x + w + pw * 2f > r.xMax)
            {
                x = r.x;
                y += 32f;
                used += 32f;
            }
            GUI.Label(new Rect(x, y, w, 26f), "자세", smallOne);
            x += w;
            int pose = Segments(x, y, 26f, PoseText, lo.prayCrawl ? 1 : 0, pw);
            if (pose >= 0 && (pose == 1) != lo.prayCrawl && Change(PawnRushLoadout.OpPrayCrawl, pose))
                Say(pose == 1 ? "무릎 꿇고 느리게 기어가며 기도해요" : "제자리에서 무릎 꿇고 기도해요", false);
            x += (pw - 1f) * 2f + 18f;
            string only = lo.prayAlways != 0 ? $"지금은 '{PawnRushSkillBook.Name(lo.prayAlways)}'만 나와요 · 풀기" : null;
            if (only != null)
            {
                float ow = TextW(only, label) + 22f;
                if (x + ow > r.xMax)
                {
                    x = r.x;
                    y += 32f;
                    used += 32f;
                }
                if (Chip(new Rect(x, y, ow, 26f), only, true) && Change(PawnRushLoadout.OpPrayAlways, 0)) Say("다시 랜덤으로 나와요", false);
            }
            return used + 42f;
        }

        /// <summary>A result's two switches at the foot of its card.</summary>
        void DrawPrayerCard(PawnRushLoadout lo, int id, Rect r)
        {
            bool isIn = lo.PrayIn(id), only = lo.prayAlways == id;
            string inText = isIn ? "뽑기에 넣음" : "뽑기에서 뺌";
            float x = r.x + 8f, y = r.yMax - 26f;
            float w = TextW("뽑기에 넣음", smallOne) + 14f;
            if (MiniChip(new Rect(x, y, w, 20f), inText, isIn) && Change(PawnRushLoadout.OpPrayIn, PawnRushPrayer.IndexOf(id) + (isIn ? 128 : 0)))
                Say(isIn ? $"'{PawnRushSkillBook.Name(id)}'을(를) 뽑기에서 뺐어요" : $"'{PawnRushSkillBook.Name(id)}'을(를) 뽑기에 넣었어요", false);
            x += w + 5f;
            w = TextW("이것만", smallOne) + 14f;
            if (MiniChip(new Rect(x, y, w, 20f), "이것만", only) && Change(PawnRushLoadout.OpPrayAlways, only ? 0 : PawnRushPrayer.IndexOf(id) + 1))
                Say(only ? "다시 랜덤으로 나와요" : $"기도하면 '{PawnRushSkillBook.Name(id)}'만 나와요", false);
        }

        bool MiniChip(Rect r, string text, bool on)
        {
            var e = Event.current;
            bool mouse = r.Contains(e.mousePosition);
            Fill(r, on ? new Color(1f, 0.85f, 0.3f, 0.18f) : mouse ? new Color(1f, 1f, 1f, 0.13f) : new Color(1f, 1f, 1f, 0.05f));
            Frame(r, on ? new Color(1f, 0.85f, 0.3f, 0.8f) : Edge);
            var old = smallOne.normal.textColor;
            var oldAlign = smallOne.alignment;
            smallOne.normal.textColor = on ? Lit : Faint;
            smallOne.alignment = TextAnchor.MiddleCenter;
            GUI.Label(r, text, smallOne);
            smallOne.alignment = oldAlign;
            smallOne.normal.textColor = old;
            if (e.type != EventType.MouseDown || e.button != 0 || !mouse) return false;
            e.Use();
            return true;
        }
    }
}
