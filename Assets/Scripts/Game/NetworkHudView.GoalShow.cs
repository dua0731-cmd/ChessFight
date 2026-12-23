using System.Collections.Generic;
using ChessFight.Network;
using UnityEngine;
using UnityEngine.UIElements;

namespace ChessFight.Game
{
    // R1142: what a match did for the challenges, told in the lobby (the user 2026-12-23, of the card that stood at the bottom left
    // all the time: "지금은 계속 왼쪽 하단에 계속 떠 있어"; of the three drafts: "로비에서 B훈장 한 번에 깬수는 갑자기 나타나지 않게
    // 자연스럽게 나타나게 해주고"):
    //   - a challenge reached: the medal banner at the top centre, its prize on the medal. Several: the plate stays, the medal
    //     turns over like a coin to the next prize and the words change under it. A press opens 꾸미기 on the prize.
    //     The prize is the great thing on it, over the medal's edge, and its name the great word ("지금 뭘 얻었는지 잘 안보여").
    //   - then the card at the bottom left, only if an unfinished challenge came on: its bar fills, and it goes again.
    //   - a gold dot by 도전과제 until that page has been opened.
    // Only over the lobby itself, and never while matching: until then it waits (CourtCloset.News). With 화면 흔들림 줄이기 it only
    // fades. Every pose is a function of the time since its start, so LobbyTabsCapture can hold it anywhere.
    public sealed partial class NetworkHudView
    {
        // Seconds. Settle: the lobby stands this long before anything comes over it.
        const float Settle = .7f, BannerIn = .7f, BannerStay = 4.3f, FlipTime = .7f, BannerOut = .5f;
        const float CardIn = .5f, CardFillAt = .6f, CardFill = .8f, CardStay = 5.2f, CardOut = .4f;
        // A banner cut short (matching began) this early has not been read: it comes again.
        const float ReadAfter = 1.6f;
        const float StillLight = 8f;   // the light as it stands with 화면 흔들림 줄이기

        Button banner;
        VisualElement bannerBody, bannerPlate, bannerWords, bannerMedal, bannerPicture, bannerShadow;
        GoalMedal bannerLight, bannerDisc;
        Label bannerName, bannerPrize, bannerKind, cardPlus;
        VisualElement goalDot;
        readonly List<int> bannerGoals = new List<int>();
        int bannerFace = -1, bannerRung, cardFrom, cardTo;
        float bannerAt = -1f, bannerCut = -1f, cardAt = -1f, clearFor;
        bool goalShowHeld;
        string receipt;

        void BuildGoalShow()
        {
            var top = root.Q<VisualElement>(className: "top-center") ?? root;
            banner = Pressable("", "gb", top, () => { if (bannerFace >= 0) OpenBannerPrize(); });
            banner.name = "goal-banner";
            bannerBody = Element("gb-body", banner);
            bannerBody.Add(bannerLight = GoalMedal.Light());
            bannerPlate = Element("gb-plate", bannerBody);
            Color dark = new Color32(38, 23, 13, 255), gold = new Color32(240, 196, 104, 255);
            Paint(bannerPlate, MenuArt.Ramp(false, MenuArt.HudBlend.Shade, (0f, Faint(dark, 0f)), (.24f, Faint(dark, .92f)), (.76f, Faint(dark, .92f)), (1f, Faint(dark, 0f))));
            var line = MenuArt.Ramp(false, (0f, Faint(gold, 0f)), (.4f, gold), (.6f, gold), (1f, Faint(gold, 0f)));
            Paint(Element("gb-line", bannerPlate), line);
            Paint(Element("gb-line gb-line-low", bannerPlate), line);
            bannerWords = Element("gb-words", bannerPlate);
            var told = Element("gb-row", bannerWords);
            Text(Loc.T("도전과제 달성!"), "gb-cap", told);
            bannerName = Text("", "gb-goal", told);
            KeepIn(bannerName, 200f, 14f, 11f);
            // The prize is what the banner is for: its name is the great one.
            bannerPrize = Text("", "gb-name", bannerWords);
            KeepIn(bannerPrize, 380f, 30f, 19f);
            var foot = Element("gb-row", bannerWords);
            bannerKind = Text("", "gb-kind", foot);
            Element("gb-bar", foot);
            Text(Loc.T("꾸미기에서 보기") + "  ›", "gb-look", foot);
            bannerMedal = Element("gb-medal", bannerBody);
            bannerMedal.Add(bannerDisc = GoalMedal.Disc());
            bannerShadow = Element("gb-pic gb-pic-shadow", bannerMedal);
            bannerPicture = Element("gb-pic", bannerMedal);
            Show(banner, false);

            cardPlus = Text("", "ng-plus", goalCard);
            Show(goalCard, false);
            var tab = root.Q("tab-goals")?.parent;
            if (tab != null) Show(goalDot = Element("a-tab-dot", tab), false);
        }

        /// <summary>The line of what the match brought (its crowns): after the banners, or at once when there is none.</summary>
        public void ShowReceipt(string line) => receipt = line;

        void OpenBannerPrize()
        {
            int goal = bannerFace;
            EndBanner(true);
            CourtCloset.SeenNews(goal);
            OpenDressOn(CourtInventory.Prize(goal));
        }

        // Every frame.
        void StepGoalShow(bool covered)
        {
            if (banner == null) return;
            Show(goalDot, CourtCloset.UnseenNews);
            if (goalShowHeld) return;
            float dt = Mathf.Min(Time.unscaledDeltaTime, .05f);   // a hitch as the lobby loads eats none of it
            bool clear = !covered && Tab == LobbyTab.Play && !frontShut && !ModeSelectOpen && !GuideOpen && !Visible(codeModal) && !SettingsWindow.IsOpen;
            clearFor = clear ? clearFor + dt : 0f;

            if (bannerAt >= 0f)
            {
                if (!clear && bannerCut < 0f) CutBanner();
                bannerAt += dt;
                if (bannerCut >= 0f) bannerCut += dt;
                PoseBanner();
                if (bannerCut >= BannerOut * .5f || bannerAt >= bannerGoals.Count * BannerStay + BannerOut) EndBanner(false);
                return;
            }
            var news = CourtCloset.News;
            bool waiting = news != null && news.Reached.Count > 0;
            if (receipt != null && (!waiting || (!clear && !covered)))
            {
                ShowToast(receipt);
                receipt = null;
            }
            if (cardAt >= 0f)
            {
                // (a press on it opened 도전과제; matching began)
                cardAt = clear ? cardAt + dt : -1f;
                if (cardAt >= CardStay + CardOut) cardAt = -1f;
                PoseCard();
            }
            if (news == null || clearFor < Settle || (inviteCard != null && Visible(inviteCard))) return;
            if (waiting) BeginBanner(news.Reached);
            else if (cardAt < 0f && news.TakeStep(out int goal, out int from, out int to)) BeginCard(goal, from, to);
        }

        // ---------- the banner ----------

        void BeginBanner(IReadOnlyList<int> goals)
        {
            bannerGoals.Clear();
            bannerGoals.AddRange(goals);
            bannerAt = 0f;
            bannerCut = -1f;
            bannerFace = -1;
            bannerRung = 0;
            Show(banner, true);
            lobbyRoot?.EnableInClassList("goal-told", true);
            PoseBanner();
        }

        void CutBanner()
        {
            bannerCut = 0f;
            int at = Mathf.Min((int)(bannerAt / BannerStay), bannerGoals.Count - 1);
            if (bannerAt - at * BannerStay >= ReadAfter) CourtCloset.News?.Told(bannerGoals[at]);
        }

        void EndBanner(bool pressed)
        {
            if (pressed && bannerFace >= 0) CourtCloset.News?.Told(bannerFace);
            bannerAt = bannerCut = -1f;
            Show(banner, false);
            bannerLight.Rest();
            bannerDisc.Rest();
            lobbyRoot?.EnableInClassList("goal-told", false);
        }

        void PoseBanner()
        {
            int n = bannerGoals.Count, i = Mathf.Clamp((int)(bannerAt / BannerStay), 0, n - 1);
            float t = bannerAt - i * BannerStay, leaving = i == n - 1 ? Mathf.Clamp01((t - BannerStay) / BannerOut) : 0f;
            if (bannerCut >= 0f) leaving = Mathf.Max(leaving, Mathf.Clamp01(bannerCut / (BannerOut * .5f)));
            bool still = GameSettings.ReduceShake;

            // the medal turning over: narrow at the half, where it becomes the next one
            float flip = i == 0 ? 1f : Mathf.Clamp01(t / FlipTime);
            int face = flip < .5f ? bannerGoals[i - 1] : bannerGoals[i];
            // the one before has had its time
            if (i > 0 && t < FlipTime) CourtCloset.News?.Told(bannerGoals[i - 1]);
            if (leaving > 0f && bannerCut < 0f) CourtCloset.News?.Told(bannerGoals[i]);
            if (face != bannerFace) SetBannerFace(face);
            if (bannerRung <= i && (i == 0 || flip >= .5f) && !goalShowHeld)
            {
                bannerRung = i + 1;
                MenuSound.Play(MenuSound.Kind.Goal);
            }

            float come = i == 0 ? Smooth(t / BannerIn) : 1f, medal = i == 0 ? Smooth((t - .12f) / BannerIn) : 1f;
            float words = i == 0 ? Smooth((t - .32f) / .45f) : flip < .5f ? 1f - Smooth(flip * 2.4f) : Smooth((flip - .5f) * 2f);
            float light = i == 0 ? Smooth((t - .35f) / .9f) : 1f;
            float gone = Smooth(leaving);
            bannerBody.style.opacity = 1f - gone;
            bannerPlate.style.opacity = come;
            bannerWords.style.opacity = words;
            bannerMedal.style.opacity = medal;
            bannerLight.style.opacity = light;
            // brighter for a moment as the medal lands, and as it turns to the next
            float since = i == 0 ? t - .4f : t - FlipTime * .5f, swell = still || since < 0f ? 0f : 1.5f * (1f - Mathf.Exp(-since * 12f)) * Mathf.Exp(-since * 2.4f);
            bannerLight.Draw(still ? StillLight : StillLight + bannerAt, swell);
            bannerDisc.Draw(still ? StillLight : StillLight + bannerAt, 0f);
            // Under a notice that stands there (Steam gone, an invite that came meanwhile).
            float below = 0f;
            foreach (var over in new[] { inviteCard, offline })
                if (over != null && Visible(over)) below = Mathf.Max(below, over.layout.yMax + 14f);
            if (float.IsNaN(below)) below = 0f;
            banner.style.top = below;
            // Where there is less room above the names over the pieces' heads (a low window, that notice): smaller. (Not the button
            // itself: its scale is ChunkyButtons'.)
            float page = root.panel != null ? root.panel.visualTree.layout.height : 0f;
            bannerBody.style.scale = new Scale(Vector3.one * (page > 0f ? Mathf.Clamp((page * .46f - 72f - below) / 242f, .6f, 1f) : 1f));
            if (still) return;
            bannerBody.style.translate = new Translate(0f, -10f * gone);
            bannerPlate.style.translate = new Translate(0f, 14f * (1f - come));
            bannerWords.style.translate = new Translate(0f, 6f * (1f - words));
            float size = Mathf.Lerp(.82f, 1f, medal), wide = i == 0 ? 1f : Mathf.Abs(Mathf.Cos(Smooth(flip) * Mathf.PI));
            bannerMedal.style.scale = new Scale(new Vector3(size * Mathf.Max(.03f, wide), size, 1f));
        }

        void SetBannerFace(int goal)
        {
            bannerFace = goal;
            int prize = CourtInventory.Prize(goal);
            GoodsPictures.Put(bannerPicture, prize);
            GoodsPictures.Put(bannerShadow, prize);
            bannerName.text = GoalName(goal);
            bannerPrize.text = CourtCloset.Name(prize);
            bannerKind.text = CourtCloset.Use(prize);
        }

        static Color Faint(Color c, float a) { c.a = a; return c; }

        static float Smooth(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * (3f - 2f * t);
        }

        // ---------- the card ----------

        void BeginCard(int goal, int from, int to)
        {
            goalShown = goal;
            cardFrom = from;
            cardTo = to;
            cardAt = 0f;
            goalName.text = GoalName(goal);
            GoodsPictures.Put(goalPicture, CourtInventory.Prize(goal));
            cardPlus.text = "+" + (to - from);
            PoseCard();
        }

        void PoseCard()
        {
            Show(goalCard, cardAt >= 0f);
            if (cardAt < 0f) return;
            float of = CourtInventory.Target(goalShown), gone = Smooth((cardAt - CardStay) / CardOut), come = Smooth(cardAt / CardIn) * (1f - gone);
            float fill = Smooth((cardAt - CardFillAt) / CardFill), plus = Mathf.Clamp01((cardAt - CardFillAt) / 1.7f);
            goalCard.style.opacity = come;
            // (not translate: the button's own, under the pointer)
            goalCard.style.left = GameSettings.ReduceShake ? 24f : Mathf.Lerp(-300f, 24f, come);
            goalFill.style.width = Length.Percent(100f * Mathf.Lerp(cardFrom, cardTo, fill) / of);
            goalCount.text = (fill >= .5f ? cardTo : cardFrom) + " / " + of;
            cardPlus.style.opacity = plus <= 0f ? 0f : Smooth(plus * 6f) * (1f - Smooth((plus - .7f) / .3f));
            cardPlus.style.translate = new Translate(0f, GameSettings.ReduceShake ? 0f : -8f * Smooth(plus * 1.6f));
        }

        // ---------- held for LobbyTabsCapture ----------

        /// <summary>The banner of these at a moment (less than 0: away).</summary>
        public void PreviewGoalBanner(int[] goals, float seconds)
        {
            goalShowHeld = seconds >= 0f;
            if (!goalShowHeld) { EndBanner(false); return; }
            if (bannerAt < 0f) BeginBanner(goals);
            bannerAt = seconds;
            PoseBanner();
        }

        /// <summary>The card of this one, come on from there to there, at a moment (less than 0: away).</summary>
        public void PreviewGoalCard(int goal, int from, int to, float seconds)
        {
            goalShowHeld = seconds >= 0f;
            if (goalShowHeld) BeginCard(goal, from, to);
            cardAt = seconds;
            PoseCard();
        }
    }
}
