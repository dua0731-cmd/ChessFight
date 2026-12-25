using ChessFight.Network;
using UnityEngine;
using UnityEngine.UIElements;

namespace ChessFight.Game
{
    // Where the lobby's block (the mode card and its buttons, NetworkHudView.Station.cs) stands: at the bottom right, and from
    // 매칭 시작 until the matching ends at the top centre (the user 2026-12-23: "매칭 시작을 누르면 오른쪽 하단에 있던 UI를 상단
    // 가운데에 배치해줘 크기 다른 UI글을 가리는 지 검증해"). Its size is the same in both.
    //   - In a low, wide window (21:9) the names stand close under it: the card and 매칭 취소 lie in one row there.
    //     The names of a full party can still reach it there: they are cut short then (SettlePlates, .names-tight).
    //     In a lower one yet (32:9) there is no room over them: it stays at the bottom right.
    //   - It is the last in the top centre's column, so the banner of a match found stands over it and never under it; that
    //     banner says what is played, so only the buttons are left of the block then.
    //   - Notices and invites come at the screen's foot meanwhile (.matching in NetworkHud.uss).
    //   - In a narrow window an open side card or 1:1 chat would lie over it: it gives way to the left.
    //   - Between the two it shuts into its medallion, which flies there and opens it again (StationFlight.cs, its beats too). A start
    //     pressed here first plays its show (StartNet, SwordCut) where it was pressed. With 화면 흔들림 줄이기, and when the lobby comes
    //     up already matching, it is there at once.
    // LobbyTabsCapture.Clear measures that no words are under it.
    public sealed partial class NetworkHudView
    {
        // As in NetworkHud.uss: .bottom-right's right and bottom; what a side card takes of the right (its right and width).
        const float StationEdge = 24f, SideCardTakes = 406f;
        // The block's size; it is one row (.st-row) in a page lower than the first of these, and stays below in one lower than the second.
        static readonly Vector2 Stacked = new Vector2(390f, 149f);
        const float LowPage = 600f, NoRoomPage = 440f;

        // How far past the block's box its mask reaches while the show's sparks still fly over it; how far its buttons come in from.
        const float MaskPast = 60f, RowRises = 16f, RowTakes = .2f;

        VisualElement stationHome, topCenter, stationMask, stationBlock, stationRow;
        StationFlight flight;
        int stationPlace;
        bool stationUp, stationTold, gliding, flown, landed;
        // Where the block was, from where it is now; where its medallion was as it left.
        Vector2 glideFrom, liftFrom;
        float glideBegan, glideHeld = -1f, stationShift, thrownAt = -9f;

        // `told`: the banner over the hall says it (a match found, waiting for the party).
        void SeatStation(bool up, bool told, bool glide)
        {
            if (bottomRight == null) return;
            if (stationHome == null)
            {
                topCenter = root.Q<VisualElement>(className: "top-center");
                stationHome = bottomRight.parent;
                stationPlace = stationHome.IndexOf(bottomRight);
                stationMask = root.Q<VisualElement>("lb-mask");
                stationBlock = root.Q<VisualElement>("lb-block");
                stationRow = root.Q<VisualElement>("lb-row");
                stationHome.Add(flight = new StationFlight());
            }
            if (topCenter == null) return;
            if (stationHome.layout.height < NoRoomPage) up = false;
            bool wasTold = stationTold;
            stationTold = up && told;
            bottomRight.EnableInClassList("st-told", stationTold);
            if (up == stationUp) return;
            if (gliding) EndGlide();
            stationUp = up;

            // From where its upper left corner is now. It keeps its shape until it is shut.
            Rect page = stationHome.layout, column = topCenter.layout;
            Vector2 from = stationHome.WorldToLocal(bottomRight.worldBound.position), lift = MedalAt(!up);
            if (up) topCenter.Add(bottomRight); else stationHome.Insert(stationPlace, bottomRight);
            bottomRight.EnableInClassList("st-top", up);
            Vector2 to = up ? new Vector2(column.x + (column.width - Stacked.x) * .5f, column.y)
                            : new Vector2(page.width - StationEdge - Stacked.x, page.height - StationEdge - Stacked.y);
            glideFrom = from - to;
            // (under the banner of a match found there is no card: it is there at once)
            gliding = glide && !stationTold && !wasTold && !GameSettings.ReduceShake && !ModeSelectOpen && Tab == LobbyTab.Play && cardEmblem != null
                      && !float.IsNaN(glideFrom.x + glideFrom.y + lift.x + lift.y);
            flown = landed = false;
            liftFrom = lift;
            // A start pressed here: from the press, so that its show is seen first.
            glideBegan = up ? Mathf.Max(thrownAt, Time.unscaledTime - StationFlight.Up.Fold) : Time.unscaledTime;
            if (!gliding) EndGlide();
            else flight.BringToFront();
            StepStation();
            FitSideCards(bottomRight);
        }

        // Every frame.
        void StepStation()
        {
            if (stationHome == null) return;
            lobbyRoot?.EnableInClassList("matching", stationUp && !ModeSelectOpen);
            var beat = StationFlight.Of(GameModes.Sword(msModel.ModeKey), stationUp);
            float t = glideHeld >= 0f ? glideHeld : Time.unscaledTime - glideBegan;
            if (gliding && (t >= beat.Over || ModeSelectOpen || Tab != LobbyTab.Play || stationTold)) EndGlide();
            bool still = gliding && t < beat.Lift;   // where it was, as it was
            if (cardEmblem != null)
            {
                cardEmblem.Held = still;
                cardEmblem.Covered = ModeSelectOpen || Tab != LobbyTab.Play;
            }
            bottomRight.EnableInClassList("st-row", stationUp && !stationTold && !still && stationHome.layout.height < LowPage);
            float shift = 0f;
            if (stationUp && (Visible(friendsPanel) || Visible(partyPanel) || ChattingWith != 0))
            {
                float page = stationHome.layout.width, block = bottomRight.layout.width;
                shift = Mathf.Clamp((page + block) * .5f - (page - SideCardTakes - 12f), 0f, Mathf.Max(0f, (page - block) * .5f - StationEdge));
                if (float.IsNaN(shift)) shift = 0f;
            }
            if (shift != stationShift)
            {
                stationShift = shift;
                bottomRight.style.left = shift > 0f ? new StyleLength(-shift) : new StyleLength(StyleKeyword.Null);
            }
            if (gliding) Glide(t, beat, still);
        }

        // Where the card has its medallion on the page: in the ring at the top centre, before the mode's name at the bottom right (R1169).
        Vector2 MedalAt(bool inRing) => cardEmblem == null ? new Vector2(float.NaN, float.NaN)
            : stationHome.WorldToLocal(cardEmblem.LocalToWorld(cardEmblem.Place(inRing)));

        void Glide(float t, StationFlight.Beats beat, bool still)
        {
            float after = t - beat.Land;
            Vector2 jolt = !stationUp || after <= 0f ? Vector2.zero : new Vector2(0f, 6f * Mathf.Exp(-after * 13f) * Mathf.Cos(after * 42f));
            Vector2 at = still ? glideFrom + new Vector2(stationShift, 0f) : jolt;
            bottomRight.style.translate = new Translate(at.x, at.y);

            float wide = bottomRight.layout.width, tall = still && stationUp ? stationBlock.layout.height : modeCard.layout.height;   // (else its buttons are not there)
            // It shuts on the medallion as it is there, and opens from it as it will be here.
            Vector2 medal = MedalAt(stationUp != still), corner = stationHome.WorldToLocal(bottomRight.LocalToWorld(Vector2.zero));
            if (float.IsNaN(wide + tall + medal.x + medal.y + corner.x + corner.y)) return;
            // (not before the first layout here)
            if (still && stationUp && t > .1f) liftFrom = medal;

            // How far it is open: shut quicker and quicker, thrown open and then slower.
            float open = 1f;
            if (t >= beat.Fold && t < beat.Lift) { float x = (t - beat.Fold) / (beat.Lift - beat.Fold); open = 1f - x * x; }
            else if (t >= beat.Lift && t < beat.Land) open = 0f;
            else if (t >= beat.Land && t < beat.Open) { float x = 1f - (t - beat.Land) / (beat.Open - beat.Land); open = 1f - x * x * x; }
            float middle = medal.x - corner.x, left = Mathf.Lerp(middle, -MaskPast, open), right = Mathf.Lerp(middle, wide + MaskPast, open);
            if (open >= 1f) Unmask(); else Mask(left, right, wide);

            // The buttons come in once it is open; those beside the card (.st-row) open with it. On the way back they are other ones
            // already: not seen as it shuts.
            float row = stationUp && (still || bottomRight.ClassListContains("st-row")) ? 1f : Mathf.SmoothStep(0f, 1f, (t - beat.Row + RowTakes) / RowTakes);
            stationRow.style.opacity = row >= 1f ? new StyleFloat(StyleKeyword.Null) : row;
            stationRow.style.translate = row >= 1f ? new StyleTranslate(StyleKeyword.Null)
                : new Translate(0f, -RowRises * (1f - row));

            flight.Show(new StationFlight.Moment
            {
                Sword = GameModes.Sword(msModel.ModeKey), Up = stationUp, Time = t, From = liftFrom, To = MedalAt(stationUp) - at,
                Radius = cardEmblem.RingSize, Box = new Rect(corner.x, corner.y, wide, tall), Left = corner.x + left, Right = corner.x + right,
            });
            // R1184: the card folds up and is off, and is down.
            if (!flown && t >= beat.Fold)
            {
                flown = true;
                if (glideHeld < 0f && after < 0f) MenuSound.Play(MenuSound.Kind.Flight);
            }
            if (landed || after < 0f) return;
            landed = true;
            if (glideHeld < 0f) MenuSound.Play(MenuSound.Kind.Land);
        }

        // The block seen only between two lines of its box; its layout stays as it is.
        void Mask(float left, float right, float wide)
        {
            stationMask.style.overflow = Overflow.Hidden;
            stationMask.style.marginTop = stationMask.style.marginBottom = -MaskPast;
            stationMask.style.paddingTop = stationMask.style.paddingBottom = MaskPast;
            stationMask.style.marginLeft = left;
            stationMask.style.marginRight = wide - right;
            stationBlock.style.left = -left;
            stationBlock.style.width = wide;
            stationBlock.style.flexShrink = 0f;
        }

        void Unmask()
        {
            stationMask.style.overflow = StyleKeyword.Null;
            stationMask.style.marginTop = stationMask.style.marginBottom = stationMask.style.marginLeft = stationMask.style.marginRight = StyleKeyword.Null;
            stationMask.style.paddingTop = stationMask.style.paddingBottom = StyleKeyword.Null;
            stationBlock.style.left = stationBlock.style.width = StyleKeyword.Null;
            stationBlock.style.flexShrink = StyleKeyword.Null;
        }

        void EndGlide()
        {
            gliding = false;
            bottomRight.style.translate = StyleKeyword.Null;
            if (flight == null) return;
            Unmask();
            stationRow.style.opacity = StyleKeyword.Null;
            stationRow.style.translate = StyleKeyword.Null;
            flight.Away();
        }

        // Where the block ends at the top centre (over nothing: minus infinity), whatever its way there.
        float StationFoot()
        {
            if (!stationUp || stationTold || bottomRight.resolvedStyle.display == DisplayStyle.None) return float.NegativeInfinity;
            float foot = topCenter.layout.y + bottomRight.layout.yMax;
            return float.IsNaN(foot) ? float.NegativeInfinity : foot;
        }

        // For pictures (LobbyTabsCapture): at a moment of the start's show or, the matching just ended, of the way back; less than 0 there already.
        public void HoldStation(float seconds)
        {
            glideHeld = seconds;
            if (seconds < 0f) SettleStation();
            StepStation();
        }

        // Another mode was picked so long ago (LobbyArt.ModeEmblem); less than 0: by the clock again.
        public void PreviewPick(float seconds) => cardEmblem?.HoldPick(seconds);

        public void SettleStation()
        {
            if (glideHeld < 0f && gliding) EndGlide();
        }
    }
}
