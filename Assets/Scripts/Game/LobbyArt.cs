using ChessFight.Network;
using UnityEngine;
using UnityEngine.UIElements;

namespace ChessFight.Game
{
    // R1135: what the lobby's menus draw for themselves.
    public static class LobbyArt
    {
        // The picture of the lobby's mode card (the mode screen's cards: CrestArt): the mode's film (ModeFilm) on the right behind the words,
        // and its medallion (Resources/Menu/ModeIcon_*). R1169 (the user 2026-12-24: "폰러쉬 로고가 가리는데 이걸 플레이어 입장에서 자연스럽게",
        // "둘다 A", "고리 안에서 도는 것도 넣어줘"): the medallion stood large in the film's middle, where the film has all there is to see.
        // It has three places now:
        //   - its seal, small before the mode's name: always, and the words stand beside it;
        //   - large over the film for a second when another mode was picked, stamped down, and then turning over once on its way to its seal;
        //   - in the ring that goes round it while a match is looked for, turning over every few seconds. The film dims under it.
        // Under the pointer it comes forward. It fills the card (its parent, .lb-art, is the card's right part).
        public sealed class ModeEmblem : VisualElement
        {
            const float Lean = -7f, Grow = .05f;
            // The radius of each place, shares of the card's height. The seal's is the ring's: the flight's coin (StationFlight) leaves one
            // and lands in the other.
            const float SealRadius = .365f, RingRadius = .475f, LargeRadius = .62f;
            // Their middles: the seal's from the card's left edge, the others' and the film's from its right one.
            const float SealAt = 47f, RingAt = 98f, LargeAt = 117f, FilmAt = 112f;
            // How far the words give way to the seal.
            const float WordsGive = 66f;
            const float Settling = .42f, FlipTime = .55f, FlipEvery = 2.7f, SearchDim = .42f, LargeDim = .6f;
            // The sword fight is a night's: dimmed as much it would not be seen.
            const float SwordSearchDim = .62f;
            // Seconds since a mode was picked: the medallion is down, leaves for its seal, is there.
            const float Stamped = .16f, Leaves = 1f, Sealed = 1.42f;

            readonly VisualElement film, shade, medal;
            readonly SearchRing ring;
            Texture shown;
            bool searching, held, snap, seenLast;
            float search, searchAt;
            bool sword, known, over;
            float forward, picked = Sealed, pickHeld = -1f;

            public ModeEmblem()
            {
                pickingMode = PickingMode.Ignore;
                Fill(this);
                style.overflow = Overflow.Hidden;
                film = Part(null);
                film.generateVisualContent += DrawCut;
                shade = Part(MenuArt.RadialTexture());
                shade.style.unityBackgroundImageTintColor = new Color(.03f, .015f, .005f, StageKit.Darkening(.75f));
                medal = Part(null);
                medal.style.rotate = new Rotate(new Angle(Lean, AngleUnit.Degree));
                Add(ring = new SearchRing());
                RegisterCallback<GeometryChangedEvent>(_ => Settle());
                schedule.Execute(Tick).Every(16);
            }

            VisualElement Part(Texture2D picture)
            {
                var e = new VisualElement { pickingMode = PickingMode.Ignore };
                e.style.position = Position.Absolute;
                e.style.unityBackgroundScaleMode = ScaleMode.ScaleToFit;
                if (picture != null) e.style.backgroundImage = new StyleBackground(picture);
                Add(e);
                return e;
            }

            // The card's two lines of words, which stand beside the seal and go back to the card's edge without it.
            public VisualElement[] Words
            {
                private get => lines;
                set
                {
                    lines = value;
                    foreach (var words in lines) words?.RegisterCallback<GeometryChangedEvent>(_ => film.MarkDirtyRepaint());   // (its dark part ends where they do)
                }
            }
            VisualElement[] lines;

            public void Show(string mode)
            {
                bool now = GameModes.Sword(mode);
                if (known && now == sword) return;
                if (known && !searching && !GameSettings.ReduceShake) picked = 0f;
                known = true;
                sword = now;
                Frame(null);
                var picture = Resources.Load<Texture2D>("Menu/ModeIcon_" + (sword ? "SwordFight" : "PawnRush"));
                medal.style.backgroundImage = picture != null ? new StyleBackground(picture) : new StyleBackground(StyleKeyword.None);
                Settle();
            }

            public bool Over { set => over = value; }

            // The mode screen lies over the card: what a pick sets off waits until it is gone.
            public bool Covered { private get; set; }

            // While a match is looked for: the medallion turns over like a coin, again every few seconds, in the ring that goes round it.
            public bool Searching
            {
                set
                {
                    if (searching == value) return;
                    searching = value;
                    if (value) searchAt = Time.unscaledTime;
                    if (!seenLast) snap = true;   // it comes up so
                }
            }

            // The card is about to leave for its other place (NetworkHudView.StationMove.cs): the medallion stays where it is until the card is
            // shut, and is in its new place when the card opens there.
            public bool Held
            {
                set
                {
                    if (held == value) return;
                    held = value;
                    if (!value) snap = true;
                }
            }

            // For pictures (LobbyTabsCapture): at a moment after a mode was picked; less than 0: by the clock again.
            public void HoldPick(float seconds) { pickHeld = seconds; if (seconds < 0f) picked = Sealed; Lay(); }

            // Its place in the ring or before the name, in this element's pixels, and the ring's radius.
            public Vector2 Place(bool inRing) => new Vector2(inRing ? layout.width - RingAt : SealAt, layout.height * .5f);
            public float RingSize => layout.height * RingRadius;

            // The medallion's width as it turns over: the coin seen from the side is a line.
            float Coin()
            {
                float t = 1f;
                if (GameSettings.ReduceShake) return 1f;
                if (searching) t = (Time.unscaledTime - searchAt) % FlipEvery / FlipTime;
                else if (picked > Leaves && picked < Sealed) t = (picked - Leaves) / (Sealed - Leaves);
                return t >= 1f ? 1f : Mathf.Max(.05f, Mathf.Abs(Mathf.Cos(Mathf.PI * Mathf.SmoothStep(0f, 1f, t))));
            }

            static float Smooth(float x) { x = Mathf.Clamp01(x); return x * x * (3f - 2f * x); }
            float SearchShare => Smooth(search);
            float Large => 1f - Smooth((picked - Leaves) / (Sealed - Leaves));

            void Settle()
            {
                // (all of the card, whose right part its parent is)
                float from = parent != null ? -parent.layout.x : 0f;
                if (!float.IsNaN(from) && !Mathf.Approximately(resolvedStyle.left, from)) style.left = from;   // its new width comes back here
                Lay();
            }

            void Lay()
            {
                float w = layout.width, h = layout.height;
                if (float.IsNaN(w) || w < 2f || float.IsNaN(h) || h < 2f) return;
                float inRing = SearchShare, large = Large;
                Vector2 middle = Vector2.Lerp(Vector2.Lerp(Place(false), Place(true), inRing), new Vector2(w - LargeAt, h * .5f), large);
                float radius = Mathf.Lerp(SealRadius, LargeRadius, large) * h;
                Put(medal, middle, radius);
                Put(shade, middle + new Vector2(0f, .06f * h), radius * 1.42f);
                shade.style.opacity = Mathf.Max(inRing, large);
                Put(ring, Place(true), RingSize);
                float wide = h * (shown != null ? shown.width / (float)shown.height : 3.2f);
                film.style.left = w - FilmAt - wide * .5f;
                film.style.top = 0f;
                film.style.width = wide;
                film.style.height = h;
                film.MarkDirtyRepaint();
                if (Words == null) return;
                float give = WordsGive * (1f - Mathf.Max(inRing, large));
                foreach (var words in Words) if (words != null) words.style.translate = new Translate(give, 0f);
            }

            static void Put(VisualElement e, Vector2 middle, float r)
            {
                e.style.width = e.style.height = r * 2f;
                e.style.left = middle.x - r;
                e.style.top = middle.y - r;
            }

            void Tick(TimerState time)
            {
                bool seen = known && Seen();
                if (!seen) { seenLast = false; return; }
                if (!seenLast) snap = true;
                seenLast = true;
                Frame(ModeFilm.Show(sword ? ModeFilm.SwordVideo : ModeFilm.Video));
                float dt = Mathf.Min(.05f, time.deltaTime / 1000f);

                float was = search, wasPicked = picked, to = searching ? 1f : 0f;
                if (!held) search = snap || GameSettings.ReduceShake ? to : Mathf.MoveTowards(search, to, dt / Settling);
                if (!held) snap = false;
                if (pickHeld >= 0f) picked = pickHeld;
                else if (searching && picked < Leaves) picked = Leaves;   // a start pressed meanwhile
                else if (picked < Sealed && !Covered)
                {
                    picked += dt;
                    // R1184: it is down (not behind the curtain as the lobby comes up)
                    if (wasPicked < Stamped && picked >= Stamped && !SceneTransition.Busy) MenuSound.Play(MenuSound.Kind.ModeStamp);
                }
                if (was != search || wasPicked != picked) Lay();
                if (was > 0f || search > 0f) ring.Set(sword, Mathf.Clamp01(search * 2f - 1f), Time.unscaledTime - searchAt);

                forward = Mathf.MoveTowards(forward, over ? 1f : 0f, dt / .2f);
                float ease = Smooth(forward), down = 1f - Mathf.Clamp01(picked / Stamped), size = (1f + Grow * ease) * (1f + .32f * down * down * down);
                medal.style.scale = new Scale(new Vector3(Coin(), 1f, 1f) * size);
                medal.style.rotate = new Rotate(new Angle(Lean * (1f - ease), AngleUnit.Degree));
                medal.style.opacity = Mathf.Clamp01(.2f + picked / .07f);
            }

            // The film's picture now, or its first frame while there is none.
            void Frame(Texture moving)
            {
                var now = moving != null ? moving : StreamingArt.Picture(sword ? ModeFilm.SwordPicture : ModeFilm.Still, true);
                if (now == shown && now != null) return;
                shown = now;
                Lay();
            }

            // The film is drawn here and not as a background, cut to the card's leaning sides.
            void DrawCut(MeshGenerationContext context)
            {
                var card = parent?.parent;
                if (card == null) return;
                var box = film.layout;
                var at = new Rect(parent.layout.x + layout.x + box.x, parent.layout.y + layout.y + box.y, box.width, box.height);
                var size = card.layout.size;
                float dim = Mathf.Lerp(1f, sword ? SwordSearchDim : SearchDim, SearchShare) * Mathf.Lerp(1f, LargeDim, Large);
                float clear = WordsEnd();
                SlantPlate.Picture(context, shown, at, size, true, t => FilmShare(at.x + t * at.width, size.x, clear) * dim);
            }

            // On the screen: none of what it lies in is put away (the lobby in a match, the mode screen while it is shut).
            bool Seen()
            {
                for (VisualElement e = this; e != null; e = e.hierarchy.parent)
                    if (e.resolvedStyle.display == DisplayStyle.None || e.resolvedStyle.visibility == Visibility.Hidden) return false;
                return panel != null;
            }

            // How much of the film shows at a place across the card: none under the seal and the words' beginning, so that no edge shows there,
            // all of it past the words (`clear`), less at the arrow.
            static float FilmShare(float x, float card, float clear)
            {
                float half = clear - 74f;
                float dark = x < half ? Mathf.Lerp(1f, .62f, (x - 134f) / (half - 134f)) : x < clear ? Mathf.Lerp(.62f, 0f, (x - half) / 74f) : 0f;
                return 1f - StageKit.Darkening(Mathf.Max(dark, .6f * Mathf.Clamp01((x - card + 60f) / 60f)));
            }

            // Where the words end, a little past them: long ones (Russian) would stand on the bright film.
            float WordsEnd()
            {
                float end = 0f;
                if (Words != null)
                    foreach (var words in Words)
                        if (words != null && !float.IsNaN(words.layout.xMax))
                            end = Mathf.Max(end, words.layout.x + words.layout.width * words.resolvedStyle.scale.value.x + words.resolvedStyle.translate.x);
                return Mathf.Clamp(end + 26f, 246f, 310f);
            }
        }

        public static void Fill(VisualElement e)
        {
            e.style.position = Position.Absolute;
            e.style.left = e.style.top = e.style.right = e.style.bottom = 0f;
        }
    }
}
