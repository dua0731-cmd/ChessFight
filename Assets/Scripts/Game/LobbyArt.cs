using ChessFight.Network;
using UnityEngine;
using UnityEngine.UIElements;

namespace ChessFight.Game
{
    // R1135: what the lobby's menus draw for themselves.
    public static class LobbyArt
    {
        // The picture of the lobby's mode card (the mode screen's cards: CrestArt).
        // The mode's film (ModeFilm) coming in from the left behind the words, with the mode's large medallion (Resources/Menu/ModeIcon_*)
        // on it: 폰 러쉬 the camera going through its maps (R1139), 소드 파이트 a sword fight, the king left of the medallion and the
        // knight right of it (R1146). Under the pointer the medallion comes forward.
        // It fills its parent.
        public sealed class ModeEmblem : VisualElement
        {
            const float Lean = -7f, Grow = .05f;
            // While a match is looked for the lobby card's medallion is this large (share of the card's height), whole inside its ring.
            const float SearchRadius = .365f, RingRadius = .475f, Settling = .42f, FlipTime = .55f, FlipEvery = 2.7f, SearchDim = .42f;
            // The sword fight is a night's: dimmed as much it would not be seen.
            const float SwordSearchDim = .62f;
            // The film begins this share of the card's width before the picture's place.
            const float FilmReach = .21f;

            readonly VisualElement shade, medal;
            Texture shown;
            readonly SearchRing ring;
            bool searching;
            float search, searchAt;
            bool sword, known, over;
            float forward;

            public ModeEmblem()
            {
                pickingMode = PickingMode.Ignore;
                Fill(this);
                style.overflow = Overflow.Hidden;
                generateVisualContent += DrawCut;
                shade = Part(MenuArt.RadialTexture());
                shade.style.unityBackgroundImageTintColor = new Color(.03f, .015f, .005f, StageKit.Darkening(.75f));
                medal = Part(null);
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

            public void Show(string mode)
            {
                bool now = GameModes.Sword(mode);
                if (known && now == sword) return;
                known = true;
                sword = now;
                Frame(null);
                var picture = Resources.Load<Texture2D>("Menu/ModeIcon_" + (sword ? "SwordFight" : "PawnRush"));
                medal.style.backgroundImage = picture != null ? new StyleBackground(picture) : new StyleBackground(StyleKeyword.None);
                Settle();
            }

            public bool Over { set => over = value; }

            // While a match is looked for (the lobby's card): the medallion turns over like a coin and draws in, the picture behind it
            // dims, and the ring goes round it; it turns over again every few seconds. Back as it was afterwards.
            public bool Searching
            {
                set
                {
                    if (searching == value) return;
                    searching = value;
                    if (value) searchAt = Time.unscaledTime;
                }
            }

            // The medallion's width as it turns over: the coin seen from the side is a line.
            float Coin()
            {
                if (!searching || GameSettings.ReduceShake) return 1f;
                float t = (Time.unscaledTime - searchAt) % FlipEvery / FlipTime;
                return t >= 1f ? 1f : Mathf.Max(.05f, Mathf.Abs(Mathf.Cos(Mathf.PI * Mathf.SmoothStep(0f, 1f, t))));
            }

            void Search(float dt)
            {
                float to = searching ? 1f : 0f;
                bool moving = !Mathf.Approximately(search, to);
                if (moving)
                {
                    search = Mathf.MoveTowards(search, to, dt / Settling);
                    Place();
                    MarkDirtyRepaint();
                }
                if (search <= 0f && !moving) return;
                ring.Set(sword, Mathf.Clamp01(search * 2f - 1f), Time.unscaledTime - searchAt);
            }

            float SearchShare => search * search * (3f - 2f * search);

            // The medallion's middle and radius, shares of the box (the radius of its height).
            Vector2 Middle => new Vector2(.60f, .5f);
            const float Radius = .62f;

            void Settle()
            {
                float w = resolvedStyle.width, h = resolvedStyle.height;
                if (float.IsNaN(w) || w < 2f || float.IsNaN(h) || h < 2f) return;
                // (measured on the parent, or it would grow at every settling)
                float from = parent != null ? -Mathf.Round(parent.resolvedStyle.width * FilmReach) : 0f;
                if (!float.IsNaN(from) && !Mathf.Approximately(resolvedStyle.left, from)) style.left = from;   // its new width comes back here
                medal.style.rotate = new Rotate(new Angle(Lean, AngleUnit.Degree));
                Place();
            }

            void Place()
            {
                float w = resolvedStyle.width, h = resolvedStyle.height;
                if (float.IsNaN(w) || w < 2f || float.IsNaN(h) || h < 2f) return;
                float radius = Mathf.Lerp(Radius, SearchRadius, SearchShare);
                Put(medal, w, h, radius, 0f);
                Put(shade, w, h, radius * 1.42f, .06f);
                Put(ring, w, h, RingRadius, 0f);
            }

            void Put(VisualElement e, float w, float h, float radius, float lower)
            {
                float r = radius * h, across = Middle.x + .06f * SearchShare;   // clear of the words
                e.style.width = e.style.height = r * 2f;
                e.style.left = across * w - r;
                e.style.top = (Middle.y + lower) * h - r;
            }

            void Tick(TimerState time)
            {
                if (known && Seen()) Frame(ModeFilm.Show(sword ? ModeFilm.SwordVideo : ModeFilm.Video));
                float dt = Mathf.Min(.05f, time.deltaTime / 1000f);
                bool search = (searching || this.search > 0f) && Seen();
                if (search) Search(dt);
                float to = over ? 1f : 0f;
                if (!over && forward <= 0f && !search) return;
                forward = Mathf.MoveTowards(forward, to, dt / .2f);
                float ease = forward * forward * (3f - 2f * forward);
                medal.style.scale = new Scale(new Vector3(Coin(), 1f, 1f) * (1f + Grow * ease));
                medal.style.rotate = new Rotate(new Angle(Lean * (1f - ease), AngleUnit.Degree));
            }

            // The film's picture now, or its first frame while there is none.
            void Frame(Texture moving)
            {
                var now = moving != null ? moving : StreamingArt.Picture(sword ? ModeFilm.SwordPicture : ModeFilm.Still, true);
                if (now == shown && now != null) return;
                shown = now;
                MarkDirtyRepaint();
            }

            // The film is drawn here and not as a background, cut to the card's leaning sides.
            void DrawCut(MeshGenerationContext context)
            {
                var card = parent?.parent;
                if (card == null) return;
                var at = new Rect(parent.layout.x + layout.x, parent.layout.y + layout.y, layout.width, layout.height);
                var size = card.layout.size;
                float dim = Mathf.Lerp(1f, sword ? SwordSearchDim : SearchDim, SearchShare);
                SlantPlate.Picture(context, shown, at, size, true, t => FilmShare(t) * dim);
            }

            // On the screen: none of what it lies in is put away (the lobby in a match, the mode screen while it is shut).
            bool Seen()
            {
                for (VisualElement e = this; e != null; e = e.hierarchy.parent)
                    if (e.resolvedStyle.display == DisplayStyle.None || e.resolvedStyle.visibility == Visibility.Hidden) return false;
                return panel != null;
            }

            // How much of the film shows at a share of its width: none where it begins, so that no edge shows there,
            // more past the words, less at the arrow.
            static float FilmShare(float t)
            {
                float dark = t < .28f ? Mathf.Lerp(1f, .55f, t / .28f) : t < .55f ? Mathf.Lerp(.55f, 0f, (t - .28f) / .27f) : t < .84f ? 0f : .6f * (t - .84f) / .16f;
                return 1f - StageKit.Darkening(dark);
            }
        }

        public static void Fill(VisualElement e)
        {
            e.style.position = Position.Absolute;
            e.style.left = e.style.top = e.style.right = e.style.bottom = 0f;
        }
    }
}
