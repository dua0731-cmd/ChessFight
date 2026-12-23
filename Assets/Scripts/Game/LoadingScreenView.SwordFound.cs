using System.Collections.Generic;
using ChessFight.Network;
using UnityEngine;
using UnityEngine.UIElements;

namespace ChessFight.Game
{
    // R1148 (2026-12-23, the user on the mock-ups: "6-A"): ① of Sword Fight's screens, "상대를 찾았습니다" (R624's lineup of
    // plates and R637's ebony cards before it are in git). The players' cards of LoadingScreenView.SideCards.cs with each
    // one's Steam picture, a bot (or a picture Steam has not sent yet) the pawn's icon. At its end the screen does not go:
    // over FoundTurn our side's cards sink and shrink into the row of our team the pick has at its foot, theirs leave to
    // the right, and the title becomes the pick's, whose cards rise into the space (LoadingScreenView.PickCards.cs).
    public sealed partial class LoadingScreenView
    {
        // The cards come in a pair at a time from FoundPlateAt, FoundPlateStep apart; the VS lands VsSlam after FoundVsAt.
        const float FoundPlateAt = .2f, FoundPlateStep = .1f, FoundVsAt = 1.17f;
        const float FoundTurn = .55f, FoundTurnAt = (float)SwordPickDraft.FoundSeconds - FoundTurn, FoundFrom = 60f;
        // The Steam picture and what is under it, down from the card's top; this PC's own a little larger.
        const float FaceSide = 100f, FaceMine = 116f, FaceDown = 106f, FaceMineDown = 120f, FoundNameSize = 19f, FoundMineSize = 21f;

        VisualElement foundGroup, foundTitle;
        Label foundSize, foundVs, foundNext;
        Label[] foundHeads;
        readonly List<SideCard>[] foundCards = { new List<SideCard>(), new List<SideCard>() };
        // our team's row as the pick has it, coming up over the cards that turn into it
        readonly List<PickMate> foundMates = new List<PickMate>();
        readonly string[,] foundLooks = new string[2, LoadingStudio.PerTeam];
        int foundLaid = -1;

        void BuildFound(VisualElement box)
        {
            foundGroup = RBox(box, 0f, 0f, StageWide, StageTall);
            foundTitle = HallHead(foundGroup, 40f, 24f, Loc.T("소드 파이트"), Loc.T("상대를 찾았습니다"), 36f, out foundSize);
            foundNext = SecondTitle(foundTitle, Loc.T("기물 선택"), 36f);
            foundHeads = BuildTeamHeads(foundGroup);
            // (from the outermost in and ours last, so this PC's own card is over the rest)
            for (int side = 1; side >= 0; side--)
                for (int k = LoadingStudio.PerTeam - 1; k >= 0; k--) foundCards[side].Insert(0, BuildSideCard(foundGroup));
            for (int k = 0; k < LoadingStudio.PerTeam; k++) foundMates.Add(BuildPickMate(foundGroup));
            foundVs = PlainVs(foundGroup, CardsVsTop, 58f);
        }

        void LayFound()
        {
            int most = Mathf.Max(sideUs.Count, sideThem.Count);
            bool mine = State.Me >= 0;
            SayTeamHeads(foundHeads);
            PlaceTeamHeads(foundHeads, sideUs.Count, sideThem.Count, most, mine);
            for (int side = 0; side < 2; side++)
                for (int k = 0; k < foundCards[side].Count; k++)
                {
                    bool me = side == 0 && mine && k == 0;
                    var card = foundCards[side][k];
                    var place = CardPlace(side, k, most, mine);
                    float face = Mathf.Min(me ? FaceMine : FaceSide, place.width - CardsLean * place.height - 14f), down = me ? FaceMineDown : FaceDown;
                    DressSideCard(card, place, me, down + face + 32f, down + face + 62f);
                    card.PictureAt = new Rect((place.width - face) / 2f + card.Slant(down + face / 2f), down, face, face);
                }
        }

        void SyncFound(float t)
        {
            float came = Eo3(Ph(t, .05f, .3f)), turn = Ph(t, FoundTurnAt, FoundTurn);
            foundTitle.style.translate = new Translate(-40f * (1f - came), 0f);
            foundTitle.style.opacity = came;
            TitleOf(foundTitle).style.opacity = 1f - Ph(turn, .1f, .35f);
            foundNext.style.opacity = Ph(turn, .5f, .4f);
            Say(foundSize, Loc.F("{0} 대 {1}", Mathf.Max(1, sideUs.Count), Mathf.Max(1, sideThem.Count)));
            int laid = (sideUs.Count * 32 + sideThem.Count) * 2 + (State.Me >= 0 ? 1 : 0);
            if (laid != foundLaid)
            {
                foundLaid = laid;
                LayFound();
            }
            float heads = Ph(t, .15f, .25f) * (1f - Ph(turn, 0f, .4f));
            foreach (var head in foundHeads) head.style.opacity = heads;

            for (int side = 0; side < 2; side++)
            {
                var list = side == 0 ? sideUs : sideThem;
                for (int k = 0; k < foundCards[side].Count; k++)
                {
                    var card = foundCards[side][k];
                    bool here = k < list.Count;
                    Shown(card.Root, here);
                    if (!here) continue;
                    RPlace(card.Picture, card.PictureAt.x, card.PictureAt.y, card.PictureAt.width, card.PictureAt.height);
                    int e = list[k];
                    card.Say(e < State.Names.Count ? State.Names[e] : "", card.Me ? FoundMineSize : FoundNameSize);
                    SetFace(card.Picture, ref foundLooks[side, k], e, side == 0 ? MyTeam() : 1 - MyTeam());

                    float k1 = Ph(t, FoundPlateAt + FoundPlateStep * k, PlateSlide);
                    float y = (side == 0 ? -1f : 1f) * FoundFrom * (1f - Eo3(k1)), on = Mathf.Min(1f, k1 * 3f);
                    if (side == 1)
                    {
                        card.Root.style.translate = new Translate(420f * Eo3(turn), y);
                        card.Root.style.opacity = on * (1f - Ph(turn, .2f, .6f));
                        continue;
                    }
                    // into its place in the pick's row, one just after the other
                    float z = Eo3(Ph(turn, .05f * k, 1f - .05f * (sideUs.Count - 1)));
                    Rect from = card.Place, to = MatePlace(k, sideUs.Count);
                    card.Lay(new Rect(Mathf.Lerp(from.x, to.x, z), Mathf.Lerp(from.y, to.y, z), Mathf.Lerp(from.width, to.width, z), Mathf.Lerp(from.height, to.height, z)),
                             CardsLean * from.height * (1f - z));
                    var gold = card.Me ? HallGoldText : MateEdge;
                    float dark = Ph(z, .3f, .5f);
                    card.Plate.SetFill(Color.Lerp(card.Me ? HallCream : HallWalnut, MateFace, dark));
                    card.Edge.Set(Mathf.Lerp(card.Me ? 3f : 2f, 1f, z), Color.Lerp(card.Me ? HallGoldText : PickEdge, gold, z));
                    if (turn > 0f) IntoMate(card, z, dark, to);
                    card.Root.style.translate = new Translate(0f, y);
                    card.Root.style.opacity = on;
                }
            }
            float row = Ph(turn, .8f, .2f);
            for (int k = 0; k < foundMates.Count; k++)
            {
                Shown(foundMates[k].Root, k < sideUs.Count && row > 0f);
                if (k >= sideUs.Count || row <= 0f) continue;
                SyncPickMate(foundMates[k], k, sideUs.Count, PieceKind.Pawn);
                foundMates[k].Root.style.opacity = row;
            }

            SyncVs(foundVs, t, FoundVsAt + VsSlam, 1.2f, Ph(turn, 0f, .3f));
            var shake = Shake(t - (FoundVsAt + VsSlam), 7f, .2f, 2);
            foundGroup.style.translate = new Translate(shake.x, shake.y);
        }

        // The card's picture and name on their way to the well and the line they have in the row.
        static void IntoMate(SideCard card, float z, float dark, Rect to)
        {
            var from = card.PictureAt;
            RPlace(card.Picture, Mathf.Lerp(from.x, 8f, z), Mathf.Lerp(from.y, 8f, z), Mathf.Lerp(from.width, 40f, z), Mathf.Lerp(from.height, 40f, z));
            float wide = card.Place.width, middle = wide / 2f + card.Slant(card.NameTop + 14f);
            float end = 59f + Mathf.Min(to.width - 70f, card.NameWide * 15f) / 2f;
            card.Name.style.left = Mathf.Lerp(middle, end, z) - wide / 2f;
            card.Name.style.top = Mathf.Lerp(card.NameTop, 5f, z);
            card.Name.style.fontSize = Mathf.Lerp(card.NameSize, 15f, z);
            card.Name.style.color = Color.Lerp(card.Me ? HallInk : HallWhite, HallWhite, dark);
            card.Tag.style.opacity = 1f - Ph(z, 0f, .3f);
        }

        // R645 (사용자 "실제 스팀 아이콘으로"): a player's Steam picture; a bot, or a picture Steam has not sent yet, the pawn.
        void SetFace(VisualElement element, ref string key, int entry, int team)
        {
            var face = entry < State.Faces.Count ? State.Faces[entry] : null;
            string icon = team == 0 ? "Pawn_White" : "Pawn_Black";
            string want = face != null ? "face:" + face.GetInstanceID() : icon;
            if (key == want) return;
            key = want;
            var picture = face != null ? face : Icon(icon);
            element.style.backgroundImage = picture != null ? new StyleBackground(picture) : new StyleBackground(StyleKeyword.None);
            element.style.backgroundSize = new BackgroundSize(face != null ? BackgroundSizeType.Cover : BackgroundSizeType.Contain);
            Round(element, face != null ? 4f : 0f);
        }
    }
}
