using System.Collections.Generic;
using ChessFight.Network;
using UnityEngine;
using UnityEngine.UIElements;

namespace ChessFight.Game
{
    // R1185 (2026-12-28, the user's design 8 with the staging "그 전에 구현되어 있던"): ① of Sword Fight's screens, "상대를 찾았습니다" - Pawn
    // Rush's panels (LoadingScreenView.SideCards.cs, .Versus.cs) with each one's Steam picture in a gold hexagon, a bot (or a picture
    // Steam has not sent yet) the pawn's: nobody has a piece here yet. They slam down in pairs, this PC's turns to gold, the VS falls
    // between the sides. At the end the sides part and the pick is behind them. (R1148's cards, which became the pick's row, are in git.)
    public sealed partial class LoadingScreenView
    {
        // The panels come in a pair at a time from FoundPlateAt, FoundPlateStep apart; this PC's turns to gold and the VS lands so long
        // after the last is down.
        const float FoundPlateAt = .42f, FoundPlateStep = .26f, FoundGold = .25f, FoundVs = .65f;
        const float FoundTurn = .45f, FoundTurnAt = (float)SwordPickDraft.FoundSeconds - FoundTurn;

        VisualElement foundGroup, foundTitle;
        VsPanel foundVs;
        Label[] foundHeads;
        readonly List<SideCard>[] foundCards = { new List<SideCard>(), new List<SideCard>() };
        int foundLaid = -1;

        void BuildFound(VisualElement box)
        {
            foundGroup = RBox(box, 0f, 0f, StageWide, StageTall);
            foundTitle = WoodTitle(foundGroup, Loc.T("상대를 찾았습니다"));
            foundHeads = BuildTeamHeads(foundGroup);
            // (from the outermost in and ours last, so this PC's own panel is over the rest)
            for (int side = 1; side >= 0; side--)
                for (int k = LoadingStudio.PerTeam - 1; k >= 0; k--)
                {
                    var card = BuildSideCard(foundGroup, side == 0);
                    card.Face = new HexFace();
                    card.Words.Add(card.Face);
                    foundCards[side].Insert(0, card);
                }
            foundVs = BuildVsPanel(foundGroup);
        }

        void LayFound()
        {
            bool mine = State.Me >= 0;
            SayTeamHeads(foundHeads);
            PlaceTeamHeads(foundHeads, sideUs.Count, sideThem.Count, mine);
            for (int side = 0; side < 2; side++)
                for (int k = 0; k < (side == 0 ? sideUs.Count : sideThem.Count) && k < foundCards[side].Count; k++)
                {
                    bool me = side == 0 && mine && k == 0;
                    var card = foundCards[side][k];
                    DressSideCard(card, CardPlace(side, k, sideUs.Count, sideThem.Count, mine), side == 0, me, side == 0 ? sideUs.Count - k : k + 1);
                    // (a little over the window's middle: the floor is under it)
                    float size = Mathf.Min(me ? 150f : 118f, card.Across * .94f), y = (me ? MyFoot : PanelFoot) * .5f;
                    RPlace(card.Face, card.Middle(y) - size * .55f, y - size * .5f, size * 1.1f, size);
                }
        }

        // When the last pair is down.
        float FoundDown => FoundPlateAt + FoundPlateStep * (Mathf.Clamp(Mathf.Max(sideUs.Count, sideThem.Count), 1, LoadingStudio.PerTeam) - 1) + StripDrop;

        void SyncFound(float t)
        {
            float turn = Ph(t, FoundTurnAt, FoundTurn), part = turn * turn * turn;
            foundTitle.style.translate = new Translate(-700f * (1f - EoBack(Ph(t, VTitleAt, VPlateSlide))) - 700f * part, 0f);
            foundTitle.style.opacity = t < VTitleAt ? 0f : 1f;
            int laid = (sideUs.Count * 32 + sideThem.Count) * 2 + (State.Me >= 0 ? 1 : 0);
            if (laid != foundLaid)
            {
                foundLaid = laid;
                LayFound();
            }
            foreach (var head in foundHeads) head.style.opacity = Ph(t, VTeamsAt, .3f) * (1f - Ph(turn, 0f, .3f));

            float vs = FoundDown + FoundVs, gold = FoundDown + FoundGold, age = t - vs;
            float jolt = age >= 0f ? TeamJolt * Mathf.Pow(Mathf.Max(0f, 1f - age / .45f), 2f) * Mathf.Cos(age * 14f) * GameSettings.ShakeScale : 0f;
            var shake = Shake(age, 12f, .36f, 7);
            for (int side = 0; side < 2; side++)
            {
                var list = side == 0 ? sideUs : sideThem;
                for (int k = 0; k < foundCards[side].Count; k++)
                {
                    var card = foundCards[side][k];
                    float at = FoundPlateAt + FoundPlateStep * k;
                    bool here = k < list.Count && t >= at;
                    Shown(card.Root, here);
                    if (!here) continue;
                    int e = list[k];
                    card.Say(e < State.Names.Count ? State.Names[e] : "", card.Me ? RushMineSize : RushNameSize);
                    var face = e < State.Faces.Count ? State.Faces[e] : null;
                    bool white = (side == 0 ? MyTeam() : 1 - MyTeam()) == 0;
                    card.Face.Set(face != null ? face : Icon(white ? "Pawn_White" : "Pawn_Black"), !white);

                    float drop = Ph(t, at, StripDrop), landed = t - at - StripDrop, dir = side == 0 ? -1f : 1f;
                    float y = dir * StripFrom * (1f - Eo3(drop)) + (landed >= 0f && landed < StripBounce ? -dir * 10f * Mathf.Sin(Mathf.PI * landed / StripBounce) * (1f - landed / StripBounce) : 0f);
                    card.Root.style.translate = new Translate(dir * (jolt + 860f * part) - PanelLean * y, y);
                    card.Root.style.scale = new Scale(new Vector2(1f, drop < 1f ? 1f + .12f * Mathf.Sin(Mathf.PI * drop) : 1f));
                    float sweep = Ph(t, at + GlintAt, GlintFor);
                    card.Panel.Glint(sweep, t >= at + GlintAt && sweep < 1f ? .55f * (1f - sweep) : 0f);
                    if (card.Me)
                    {
                        card.Turn(Eo3(Ph(t, gold, .16f)));
                        card.Panel.Flash = t >= gold ? .55f * GameSettings.FlashScale * (1f - Ph(t, gold, .3f)) : 0f;
                    }
                    shake += Shake(landed, 2.4f, .16f, k + side * 6);
                }
            }
            SyncVsPanel(foundVs, VsLeft(sideUs.Count, sideThem.Count, State.Me >= 0), t, vs, t - FoundTurnAt);
            foundGroup.style.translate = new Translate(shake.x, shake.y * .5f);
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
