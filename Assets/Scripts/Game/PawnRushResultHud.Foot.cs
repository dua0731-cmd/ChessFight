using System;
using ChessFight.Network;
using UnityEngine;
using UnityEngine.UIElements;

namespace ChessFight.Game
{
    // R1185: along the foot of the result: what this match brought on 왕관 길 on the left (PawnRushResultHud.Road.cs); the countdown and
    // the buttons on the right, and 결과판 숨기기 at the top left.
    //
    // The buttons (StepButtons, RematchView, R1157): 다시 매칭 looks for the next match. For a party's member it is off (its leader presses
    // it), while matchmaking is stopped it is off with the time left beside it, and a room a player made has only 방으로.
    public sealed partial class PawnRushResultHud
    {
        VisualElement act;
        Label stopText;
        Button again, home, homeMain;
        RematchView buttonsFor;
        float buttonsAt;
        bool buttonsSet;

        // What 다시 매칭 can do now (PawnRushResultFlow.Rematch online; Ready in a preview). Asked four times a second.
        public Func<RematchView> Rematch;

        void BuildFoot()
        {
            foot = new VisualElement { pickingMode = PickingMode.Ignore };
            foot.style.position = Position.Absolute;
            foot.style.left = 0; foot.style.right = 0; foot.style.bottom = 0;
            foot.style.height = FootTall;
            foot.style.opacity = 0;
            screen.Add(foot);
            BuildRoad();

            act = Row();
            act.style.position = Position.Absolute;
            act.style.right = 30; act.style.top = 5; act.style.height = 52;
            foot.Add(act);
            reward.RegisterCallback<GeometryChangedEvent>(FitRoad);
            act.RegisterCallback<GeometryChangedEvent>(FitRoad);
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

        // The countdown's words and the buttons as they are now.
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
