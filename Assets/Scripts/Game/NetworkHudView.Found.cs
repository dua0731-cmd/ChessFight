using ChessFight.Network;
using UnityEngine;
using UnityEngine.UIElements;

namespace ChessFight.Game
{
    // R1148 (2026-12-23, the user on the mock-ups: "4번 상대를 찾았을 때 이 로고는 없어진다"): the moment random matching found its
    // match, while the party walks out of the lobby (MatchLoader's walk, up to LobbyStage.MaxWalkSeconds). One cream card, as
    // everything chosen is on the lobby and on the entrance screens, where the searching card stood: the mode, its size, "상대를
    // 찾았습니다" and a picture of the mode running out of the card's right side. No medallion, no clock, no count of players, and
    // no 매칭 취소: the match has started, and calling it off then left it (LobbyBootstrap.CanCancel).
    // The plain plate (match-panel) stays for a member waiting for its party and for the way back into a match.
    public sealed partial class NetworkHudView
    {
        const float FoundWide = 418f, FoundTall = 168f, FoundLowTall = 104f, FoundTitle = 38f, FoundLowTitle = 28f;
        // It opens in this long; a picture taken for the capture tool holds it at a moment.
        internal const float FoundOpens = .34f;

        FoundCard found;
        float foundAt = -1f, foundHeld = -1f;

        void BuildFound()
        {
            if (matchPanel == null) return;
            found = new FoundCard();
            var column = matchPanel.parent;
            column.Insert(column.IndexOf(matchPanel) + 1, found);
            KeepRowIn(found.Small, 250f);
        }

        void RenderFound(in HudModel model)
        {
            if (found == null) return;
            bool on = model.Busy && model.Found;
            Show(found, on);
            if (!on) { foundAt = -1f; return; }
            if (foundAt < 0f) foundAt = Time.unscaledTime;
            var mode = GameModes.Find(model.ModeKey) ?? GameModes.Default;
            found.Say(mode, SizeWords(mode.Key, model.RoomSeats > 0 ? model.RoomSeats / 2 : StartSize(model)), EvenWrap(Loc.T("상대를 찾았습니다"), 14));
            StepFound();
        }

        // Every frame while it stands.
        void StepFound()
        {
            if (found == null || foundAt < 0f) return;
            found.Low = stationHome != null && stationHome.layout.height < LowPage;
            float t = foundHeld >= 0f ? foundHeld : GameSettings.ReduceShake ? FoundOpens : Time.unscaledTime - foundAt;
            found.Step(Mathf.Clamp01(t / FoundOpens));
        }

        // For pictures (LobbyTabsCapture): at a moment of its opening; less than 0 lets it run.
        public void HoldFound(float seconds)
        {
            foundHeld = seconds;
            StepFound();
        }

        // (R1157: the practice yard shows the same card, PracticeYardHud.Match.cs)
        internal sealed class FoundCard : VisualElement
        {
            // How wide the picture is, and over how much of that it comes out of the card.
            const float PictureWide = 230f, PictureFades = 130f;
            static readonly Color Cream = new Color32(249, 226, 178, 255), Ink = new Color32(54, 31, 17, 255), InkSoft = new Color32(98, 66, 38, 255);

            public readonly Label Title;
            public readonly VisualElement Small;
            readonly Label modeName, size;
            readonly VisualElement line, art;
            Texture2D picture;
            string shown;
            bool low;

            public FoundCard()
            {
                name = "match-found";
                pickingMode = PickingMode.Ignore;
                style.width = FoundWide;
                style.height = FoundTall;
                style.flexShrink = 0f;
                style.marginTop = -8f;   // (72 px from the top: under the bar, over the hall's door)
                style.display = DisplayStyle.None;
                generateVisualContent += DrawFace;

                art = new VisualElement { pickingMode = PickingMode.Ignore };
                LobbyArt.Fill(art);
                art.style.left = StyleKeyword.Auto;
                art.style.width = PictureWide;
                art.generateVisualContent += DrawPicture;
                Add(art);
                var rim = new VisualElement { pickingMode = PickingMode.Ignore };
                LobbyArt.Fill(rim);
                rim.generateVisualContent += DrawRim;
                Add(rim);

                Small = new VisualElement { pickingMode = PickingMode.Ignore };
                Small.style.position = Position.Absolute;
                Small.style.flexDirection = FlexDirection.Row;
                Small.style.alignItems = Align.Center;
                Add(Small);
                modeName = Words(Small, 16f, InkSoft);
                line = new VisualElement { pickingMode = PickingMode.Ignore };
                line.style.width = 1f;
                line.style.height = 13f;
                line.style.marginLeft = line.style.marginRight = 10f;
                line.style.backgroundColor = new Color(Ink.r, Ink.g, Ink.b, .4f);
                Small.Add(line);
                size = Words(Small, 16f, InkSoft);

                Title = Words(this, FoundTitle, Ink);
                Title.style.position = Position.Absolute;
                Title.style.unityFontStyleAndWeight = FontStyle.BoldAndItalic;
                Title.style.unityTextAlign = TextAnchor.UpperLeft;
                Lay();
            }

            static Label Words(VisualElement parent, float size, Color color)
            {
                var label = new Label { pickingMode = PickingMode.Ignore };
                label.style.fontSize = size;
                label.style.color = color;
                label.style.unityFontStyleAndWeight = FontStyle.Bold;
                label.style.whiteSpace = WhiteSpace.NoWrap;
                label.style.marginLeft = label.style.marginRight = label.style.marginTop = label.style.marginBottom = 0f;
                label.style.paddingLeft = label.style.paddingRight = label.style.paddingTop = label.style.paddingBottom = 0f;
                parent.Add(label);
                return label;
            }

            // In a low window (21:9) the names stand close under it: one line of words then.
            public bool Low
            {
                set
                {
                    if (low == value) return;
                    low = value;
                    Lay();
                }
            }

            void Lay()
            {
                style.height = low ? FoundLowTall : FoundTall;
                Small.style.left = low ? 30f : 36f;
                Small.style.top = low ? 16f : 28f;
                Title.style.left = low ? 26f : 32f;
                Title.style.top = low ? 42f : 56f;
                Break();
            }

            // How large the title is in the low card (the yard's is smaller, so that it ends before the picture is full).
            public float LowTitle = FoundLowTitle;
            string words = "";
            const int FitFrames = 6;
            int fits;

            void Break()
            {
                string text = low ? words.Replace('\n', ' ') : words;
                if (Title.text == text) return;
                Title.style.fontSize = low ? LowTitle : FoundTitle;
                Title.text = text;
                fits = 0;
            }

            // Another language's words, smaller when they would run far into the picture.
            void FitTitle()
            {
                float now = Title.resolvedStyle.fontSize, most = low ? LowTitle : FoundTitle, room = low ? 290f : 240f;
                if (fits >= FitFrames || Title.panel == null || !(now > 1f) || Title.text == "") return;
                float wide = Title.MeasureTextSize(Title.text, 0f, MeasureMode.Undefined, 0f, MeasureMode.Undefined).x * most / now;
                if (!(wide > 1f)) return;
                // (again for a few frames: the first ones still measure the face it had before its style came in)
                fits++;
                Title.style.fontSize = wide <= room ? most : Mathf.Max(16f, Mathf.Floor(most * room / wide));
            }

            public void Say(GameModeInfo mode, string sides, string title)
            {
                NetworkHudView.Say(modeName, Loc.T(mode.Name));
                NetworkHudView.Say(size, sides);
                NetworkHudView.Show(line, sides != "");
                words = title;
                Break();
                if (shown == mode.Key) return;
                shown = mode.Key;
                picture = Resources.Load<Texture2D>(GameModes.Sword(mode.Key) ? "Loading/ModeSwordFight" : "Loading/CourseReveal/Early_MG_C_MoatDrawbridge");
                art.MarkDirtyRepaint();
            }

            // `at` 0 to 1: the card lands a little larger than it is, its words and its picture come in after it.
            public void Step(float at)
            {
                FitTitle();
                float land = Out(Mathf.Clamp01(at / .55f)), after = Out(Mathf.Clamp01((at - .25f) / .75f));
                style.opacity = Mathf.Clamp01(at / .3f);
                style.scale = new Scale(Vector2.one * (1f + .09f * (1f - land)));
                Title.style.translate = new Translate(-22f * (1f - after), 0f);
                Title.style.opacity = Small.style.opacity = after;
                art.style.opacity = after;
            }

            static float Out(float x) => 1f - (1f - x) * (1f - x) * (1f - x);

            static readonly System.Collections.Generic.List<Vector2> Path = new System.Collections.Generic.List<Vector2>();

            static bool Trace(VisualElement e, Painter2D p, float inset)
            {
                if (!SlantPlate.Outline(Path, e.layout.width, e.layout.height, inset)) return false;
                p.BeginPath();
                p.MoveTo(Path[0]);
                for (int i = 1; i < Path.Count; i++) p.LineTo(Path[i]);
                p.ClosePath();
                return true;
            }

            void DrawFace(MeshGenerationContext context)
            {
                var p = context.painter2D;
                p.fillColor = Cream;
                if (Trace(this, p, .5f)) p.Fill();
            }

            // The picture's own edge is cut hard: the card's line lies over it.
            void DrawRim(MeshGenerationContext context)
            {
                var p = context.painter2D;
                p.strokeColor = Cream;
                p.lineWidth = 2f;
                if (Trace(this, p, 1f)) p.Stroke();
            }

            void DrawPicture(MeshGenerationContext context)
            {
                float w = layout.width, h = layout.height;
                if (picture == null || float.IsNaN(w) || float.IsNaN(h)) return;
                SlantPlate.Picture(context, picture, new Rect(w - PictureWide, 0f, PictureWide, h), new Vector2(w, h), true,
                                   x => Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(x * PictureWide / PictureFades)));
            }
        }
    }
}
