using System;
using ChessFight.Network;
using UnityEngine;
using UnityEngine.UIElements;

namespace ChessFight.Game
{
    // R1185: along the foot of the result: the crowns this match brought on the left; the countdown and the buttons on the right, and
    // 결과판 숨기기 at the top left.
    //
    // The buttons (StepButtons, RematchView, R1157): 다시 매칭 looks for the next match. For a party's member it is off (its leader presses
    // it), while matchmaking is stopped it is off with the time left beside it, and a room a player made has only 방으로.
    public sealed partial class PawnRushResultHud
    {
        VisualElement act, reward;
        Label stopText, rewardText, purse;
        Button again, home, homeMain;
        RematchView buttonsFor;
        float buttonsAt;
        bool buttonsSet;
        int earned;

        // What 다시 매칭 can do now (PawnRushResultFlow.Rematch online; Ready in a preview). Asked four times a second.
        public Func<RematchView> Rematch;

        void BuildFoot()
        {
            foot = new VisualElement { pickingMode = PickingMode.Ignore };
            foot.style.position = Position.Absolute;
            foot.style.left = 0; foot.style.right = 0; foot.style.bottom = 0;
            foot.style.height = 76;
            foot.style.opacity = 0;
            screen.Add(foot);

            reward = Row();
            reward.style.position = Position.Absolute;
            reward.style.left = 32; reward.style.top = 17; reward.style.height = 26;
            var crown = new MenuMarks.CrownMark(GoldLine, Color.clear, 0f);
            crown.style.flexGrow = 0;
            crown.style.width = 20; crown.style.height = 15; crown.style.marginLeft = 16; crown.style.marginRight = 7;
            reward.Add(rewardText = Bold("", 14f, Warm));
            // the crown stands beside what is in the purse now
            reward.Add(crown);
            reward.Add(purse = Bold("", 16.5f, GoldLine));
            reward.style.opacity = 0;
            reward.style.display = DisplayStyle.None;
            foot.Add(reward);
            earned = 0;

            act = Row();
            act.style.position = Position.Absolute;
            act.style.right = 30; act.style.top = 5; act.style.height = 52;
            foot.Add(act);
            stopText = Bold("", 14f, Warn);
            stopText.style.marginRight = 18;
            act.Add(stopText);
            countText = Bold("", 13f, Soft);
            countText.style.marginRight = 22;
            act.Add(countText);
            foreach (var label in new[] { stopText, countText })
                label.style.textShadow = new TextShadow { offset = new Vector2(0, 1), blurRadius = 4, color = Rgba(0, 0, 0, .8f) };
            string back = PawnRushResultFlow.ToRoom && !preview ? Loc.T("방으로") : Loc.T("로비로");
            act.Add(home = Press(back, "fb fb-wood pr-btn", () => Lobby?.Invoke()));
            act.Add(again = Press(Loc.T("다시 매칭"), "fb fb-gold pr-btn pr-main", () => Requeue?.Invoke()));
            again.AddToClassList(MenuSound.SoundClass(MenuSound.Kind.MatchStart));
            // where there is no 다시 매칭, the way back is the main one
            act.Add(homeMain = Press(back, "fb fb-gold pr-btn pr-main", () => Lobby?.Invoke()));
            buttonsSet = false;
            StepButtons(Time.unscaledTime);
        }

        // The countdown's words, the buttons as they are now, and the crowns once they are in the purse.
        void StepFoot(float left, float now)
        {
            StepButtons(now);
            bool room = PawnRushResultFlow.ToRoom && !preview;
            string words = buttonsFor.State == RematchState.Going ? Loc.T("로비로 가서 바로 상대를 찾습니다")
                         : left > 0 ? Loc.F(room ? "{0}초 뒤 방으로" : "{0}초 뒤 로비로", Mathf.CeilToInt(left))
                         : preview ? Loc.T("미리보기라 여기서 멈춥니다") : room ? Loc.T("방으로 가는 중") : Loc.T("로비로 가는 중");
            if (countText.text != words) countText.text = words;
        }

        void StepButtons(float now)
        {
            if (buttonsSet && now < buttonsAt) return;
            buttonsAt = now + .25f;
            int got = CourtCloset.EarnedNow;
            if (got != earned)
            {
                earned = got;
                reward.style.display = got > 0 ? DisplayStyle.Flex : DisplayStyle.None;
                rewardText.text = Loc.F("왕관 {0}개를 받았습니다", got);
                purse.text = CourtCloset.Balance.ToString();
            }
            RematchView view;
            try { view = Rematch?.Invoke() ?? default; }
            catch (Exception e) { Debug.LogException(e); view = default; }
            if (buttonsSet && view.State == buttonsFor.State && view.Note == buttonsFor.Note) return;
            buttonsSet = true;
            buttonsFor = view;
            bool offered = view.State != RematchState.None, waits = view.State == RematchState.Waiting;
            Show(again, offered);
            Show(home, offered);
            Show(homeMain, !offered);
            again.SetEnabled(view.State == RematchState.Ready);
            again.EnableInClassList("pr-waits", waits);
            again.Q<Label>("words").text = waits ? Loc.T("파티장을 기다리는 중") : Loc.T("다시 매칭");
            stopText.text = view.Note ?? "";
            Show(stopText, !string.IsNullOrEmpty(view.Note));

            static void Show(VisualElement e, bool on) => e.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
        }

        // It stays when the board goes (then 결과판 보기).
        void BuildHide()
        {
            hide = Press(Loc.T("결과판 숨기기"), "fb fb-dark pr-hide", () => ToggleBoard?.Invoke());
            hide.style.opacity = 0;
            hideText = hide.Q<Label>("words");
            screen.Add(hide);
        }
    }
}
