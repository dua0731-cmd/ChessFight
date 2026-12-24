using ChessFight.Network;
using UnityEngine;
using UnityEngine.UIElements;

namespace ChessFight.Game
{
    // R1143 (the user 2026-12-23, over the mode screen's two cards: "쉐이더를 좀 더 그래픽 좋게 해봐"): a mode's crowned crest, lit as a
    // thing of metal, enamel and glass (Resources/Menu/ModeCrest.shader), with rays, a chessboard wall and dust behind it. Its relief
    // is baked from the drawing the flat crests came from (ArtSource/Lobby/ModeLogo/bake_crest.py; preview_crest.py draws the
    // same shader without Unity, with crest_look.json for Looks below).
    //
    // The light wanders a little by itself and goes after the pointer over the card, the crest leaning with it; the card picked is
    // brighter. With 화면 흔들림 줄이기 nothing moves: it is drawn again only when something changes.
    // Its size and place on the card are the style sheet's (.ms-crest-art: --crest-size, --crest-top).
    public sealed class CrestArt : VisualElement
    {
        struct Look { public int Key, Glow, Sky, Ground; public float GlowPower, SkyPower, GroundPower; }
        static readonly Look Gold = new Look { Key = 0xFFEFD2, Glow = 0xF0A030, GlowPower = .8f, Sky = 0xB89468, SkyPower = 1.15f, Ground = 0xA8662C, GroundPower = .75f };
        static readonly Look Steel = new Look { Key = 0xEAF2FF, Glow = 0x5E92E0, GlowPower = .85f, Sky = 0x8C9AB4, SkyPower = 1.2f, Ground = 0x4A4E68, GroundPower = .7f };

        static readonly int ColourId = Shader.PropertyToID("_Colour"), ReliefId = Shader.PropertyToID("_Relief"), StuffId = Shader.PropertyToID("_Stuff"),
                            SpillId = Shader.PropertyToID("_Spill"), SizeId = Shader.PropertyToID("_Size"), PlaceId = Shader.PropertyToID("_Place"),
                            LightId = Shader.PropertyToID("_Light"), ModeId = Shader.PropertyToID("_Mode"), KeyId = Shader.PropertyToID("_Key"),
                            GlowId = Shader.PropertyToID("_Glow"), SkyId = Shader.PropertyToID("_Sky"), GroundId = Shader.PropertyToID("_Ground"),
                            StepId = Shader.PropertyToID("_Step");
        static readonly CustomStyleProperty<float> CrestSize = new CustomStyleProperty<float>("--crest-size"), CrestTop = new CustomStyleProperty<float>("--crest-top");
        /// <summary>The capture tool's: how wide the window is that its pictures stand for (0: the game's own).</summary>
        public static int WindowWide;

        const float Frame = 1f / 31f, StillTime = 8f, Grow = .035f;
        const string PickedClass = "ms-card-on";

        readonly VisualElement card;
        readonly bool sword;
        float size = 204f, top = 29f;
        Material paint;
        RenderTexture picture;
        Vector2 pointer, lean;       // -1 .. 1 across the card, y up
        bool under;
        float over, on, drawnAt = -1f, drawnFor;
        bool dirty = true, missing;

        // `card`: the button it lies on, whose pointer it follows and whose pick it shows.
        public CrestArt(VisualElement card, string mode)
        {
            this.card = card;
            sword = GameModes.Sword(mode);
            pickingMode = PickingMode.Ignore;
            AddToClassList("ms-crest-art");
            card.RegisterCallback<PointerMoveEvent>(e => Point(e.localPosition));
            card.RegisterCallback<PointerEnterEvent>(e => { under = true; Point(e.localPosition); });
            card.RegisterCallback<PointerLeaveEvent>(_ => under = false);
            RegisterCallback<GeometryChangedEvent>(_ => dirty = true);
            RegisterCallback<CustomStyleResolvedEvent>(e =>
            {
                if (e.customStyle.TryGetValue(CrestSize, out float s) && s > 1f) size = s;
                if (e.customStyle.TryGetValue(CrestTop, out float t)) top = t;
                dirty = true;
            });
            RegisterCallback<DetachFromPanelEvent>(_ => Release());
            schedule.Execute(Tick).Every(16);
        }

        void Point(Vector2 at)
        {
            float w = card.resolvedStyle.width, h = card.resolvedStyle.height;
            if (w > 1f && h > 1f) pointer = new Vector2(Mathf.Clamp(at.x / w * 2f - 1f, -1f, 1f), Mathf.Clamp(1f - at.y / h * 2f, -1f, 1f));
        }

        void Tick(TimerState time)
        {
            if (missing || !Seen()) return;
            float dt = Mathf.Min(.05f, time.deltaTime / 1000f);
            bool still = GameSettings.ReduceShake;
            float overTo = under && card.enabledInHierarchy ? 1f : 0f, onTo = card.ClassListContains(PickedClass) ? 1f : 0f;
            if (!Mathf.Approximately(over, overTo) || !Mathf.Approximately(on, onTo)) dirty = true;
            over = still ? overTo : Mathf.MoveTowards(over, overTo, dt / .22f);
            on = still ? onTo : Mathf.MoveTowards(on, onTo, dt / .25f);
            lean = still ? Vector2.zero : Vector2.Lerp(lean, overTo > 0f ? pointer : Vector2.zero, 1f - Mathf.Exp(-dt * 7f));
            if (picture != null && (!picture.IsCreated() || Mathf.Abs(Density() - drawnFor) > .01f)) dirty = true;
            if (still ? !dirty : Time.unscaledTime - drawnAt < Frame) return;
            Draw(still);
        }

        // On the screen: none of what it lies in is put away.
        bool Seen()
        {
            for (VisualElement e = this; e != null; e = e.hierarchy.parent)
                if (e.resolvedStyle.display == DisplayStyle.None || e.resolvedStyle.visibility == Visibility.Hidden) return false;
            return panel != null;
        }

        float Density()
        {
            float page = panel != null ? panel.visualTree.layout.width : 0f;
            return page > 0f ? Mathf.Clamp((WindowWide > 0 ? WindowWide : Screen.width) / page, 1f, 3f) : 1.5f;
        }

        void Draw(bool still)
        {
            float w = resolvedStyle.width, h = resolvedStyle.height;
            if (float.IsNaN(w) || w < 2f || float.IsNaN(h) || h < 2f) return;
            if (paint == null && !Prepare()) { missing = true; Flat(); return; }
            float density = drawnFor = Density();
            int pw = Mathf.RoundToInt(w * density), ph = Mathf.RoundToInt(h * density);
            if (picture == null || picture.width != pw || picture.height != ph)
            {
                Drop();
                picture = new RenderTexture(pw, ph, 0, RenderTextureFormat.ARGB32) { name = "Mode crest", hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp };
                style.backgroundImage = new StyleBackground(Background.FromRenderTexture(picture));
            }

            float k = pw / w, ease = over * over * (3f - 2f * over);
            Paint(paint, sword, picture, size * (1f + Grow * ease) * k, (top + size * .5f - 3f * ease) * k, density > 2.2f ? 1.5f : 2f, on, ease, lean, still);
            drawnAt = Time.unscaledTime;
            dirty = false;
            MarkDirtyRepaint();
        }

        // A crest `width` pixels across, its middle `middle` pixels under the picture's top (CrestPicture's too).
        internal static void Paint(Material paint, bool sword, RenderTexture picture, float width, float middle, float finer, float on, float ease, Vector2 lean, bool still)
        {
            int bw = Mathf.RoundToInt(picture.width * finer), bh = Mathf.RoundToInt(picture.height * finer);
            float k = bw / (float)picture.width, now = still ? StillTime : Time.unscaledTime % 3600f;
            var idle = still ? Vector2.zero : new Vector2(.16f * Mathf.Sin(now * .53f + (sword ? 2f : 0f)), .07f * Mathf.Sin(now * .37f));
            paint.SetVector(SizeId, new Vector4(bw, bh, 0f, 0f));
            paint.SetVector(PlaceId, new Vector4(bw * .5f, bh - middle * k, width * k, 0f));
            paint.SetVector(LightId, new Vector4(-.42f + idle.x + lean.x * .55f, .60f + idle.y + lean.y * .45f, lean.x, lean.y));
            paint.SetVector(ModeId, new Vector4(sword ? 1f : 0f, on, ease, now));
            var look = sword ? Steel : Gold;
            paint.SetVector(KeyId, Lit(look.Key, 1f, 1f));
            paint.SetVector(GlowId, Lit(look.Glow, look.GlowPower, still ? 0f : 1f));
            paint.SetVector(SkyId, Lit(look.Sky, look.SkyPower, 1f));
            paint.SetVector(GroundId, Lit(look.Ground, look.GroundPower, 1f));

            var active = RenderTexture.active;
            const RenderTextureFormat Bright = RenderTextureFormat.ARGBHalf;
            var big = RenderTexture.GetTemporary(bw, bh, 0, Bright, RenderTextureReadWrite.Linear);
            var one = RenderTexture.GetTemporary(bw / 8, bh / 8, 0, Bright, RenderTextureReadWrite.Linear);
            var two = RenderTexture.GetTemporary(bw / 8, bh / 8, 0, Bright, RenderTextureReadWrite.Linear);
            big.filterMode = one.filterMode = two.filterMode = FilterMode.Bilinear;
            big.wrapMode = one.wrapMode = two.wrapMode = TextureWrapMode.Clamp;
            Graphics.Blit(null, big, paint, 0);
            Graphics.Blit(big, one, paint, 1);
            paint.SetVector(StepId, new Vector4(1f / one.width, 0f, 0f, 0f));
            Graphics.Blit(one, two, paint, 2);
            paint.SetVector(StepId, new Vector4(0f, 1f / one.height, 0f, 0f));
            Graphics.Blit(two, one, paint, 2);
            paint.SetTexture(SpillId, one);
            Graphics.Blit(big, picture, paint, 3);
            RenderTexture.active = active;
            RenderTexture.ReleaseTemporary(big);
            RenderTexture.ReleaseTemporary(one);
            RenderTexture.ReleaseTemporary(two);
        }

        static Vector4 Lit(int hex, float power, float w)
        {
            var c = MenuArt.Hex(hex).linear;
            return new Vector4(c.r * power, c.g * power, c.b * power, w);
        }

        bool Prepare() => (paint = Prepare(sword)) != null;

        // The crest's paint; null where the shader does not run.
        internal static Material Prepare(bool sword)
        {
            var shader = Resources.Load<Shader>("Menu/ModeCrest");
            string name = "Menu/ModeCrest_" + (sword ? "SwordFight" : "PawnRush");
            Texture2D colour = Resources.Load<Texture2D>(name), relief = Resources.Load<Texture2D>(name + "_N"), stuff = Resources.Load<Texture2D>(name + "_M");
            if (shader == null || !shader.isSupported || colour == null || relief == null || stuff == null) return null;
            var paint = new Material(shader) { name = "Mode crest", hideFlags = HideFlags.HideAndDontSave };
            paint.SetTexture(ColourId, colour);
            paint.SetTexture(ReliefId, relief);
            paint.SetTexture(StuffId, stuff);
            return paint;
        }

        // Where the shader does not run: the flat crest as it was.
        void Flat()
        {
            var flat = new VisualElement { pickingMode = PickingMode.Ignore };
            flat.style.position = Position.Absolute;
            flat.style.width = flat.style.height = size;
            flat.style.top = top;
            flat.style.left = (resolvedStyle.width - size) * .5f;
            flat.style.backgroundImage = new StyleBackground(Resources.Load<Texture2D>("Menu/ModeLogo_" + (sword ? "SwordFight" : "PawnRush")));
            Add(flat);
        }

        void Drop()
        {
            if (picture == null) return;
            picture.Release();
            Object.Destroy(picture);
            picture = null;
        }

        void Release()
        {
            style.backgroundImage = StyleKeyword.None;
            Drop();
            if (paint != null) Object.Destroy(paint);
            paint = null;
            dirty = true;
        }
    }

    // The same crest as a picture of its own, for a screen drawn with IMGUI: the modes of the practice yard's menu (GameMenu.ModeTile;
    // the user 2026-12-24, over that menu's two tiles and the mode screen's two crests: "연습장 여기 이 로고로 가는 게 좋을 듯").
    // Asked for as the screen is drawn, painted in the frame's Update.
    public sealed class CrestPicture
    {
        // What of the crest's square is drawn on, crown to ribbon (the pictures' own), and how much of the picture's height that takes.
        const float Head = .04f, Foot = .905f, Fills = .90f, Frame = 1f / 31f;

        readonly bool sword;
        Material paint;
        RenderTexture picture;
        Texture flat;
        int wide, tall, askedFrame = -10;
        float on, over, drawnOn = -1f, drawnOver = -1f, drawnAt = -1f;

        public CrestPicture(string mode) { sword = GameModes.Sword(mode); }

        /// <summary>The crest and its light for a box this many pixels large, to lie on something dark; null until it is painted. Where
        /// the shader does not run: the flat crest, square.</summary>
        public Texture For(int wide, int tall, bool on, float over)
        {
            this.wide = wide;
            this.tall = tall;
            this.on = on ? 1f : 0f;
            this.over = over;
            askedFrame = Time.frameCount;
            return flat != null ? flat : picture;
        }

        public void Tick()
        {
            if (flat != null || Time.frameCount - askedFrame > 2 || wide < 2 || tall < 2) return;
            bool still = GameSettings.ReduceShake, there = picture != null && picture.IsCreated() && picture.width == wide && picture.height == tall;
            if (there && (still ? on == drawnOn && over == drawnOver : Time.unscaledTime - drawnAt < Frame)) return;
            if (paint == null && (paint = CrestArt.Prepare(sword)) == null)
            {
                flat = Resources.Load<Texture2D>("Menu/ModeLogo_" + (sword ? "SwordFight" : "PawnRush"));
                return;
            }
            if (!there)
            {
                Drop();
                picture = new RenderTexture(wide, tall, 0, RenderTextureFormat.ARGB32) { name = "Mode crest", hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp };
            }
            float size = tall * Fills / (Foot - Head), ease = over * over * (3f - 2f * over);
            CrestArt.Paint(paint, sword, picture, size * (1f + .035f * ease), tall * .5f + (.5f - (Head + Foot) * .5f) * size, 2f, on, ease, Vector2.zero, still);
            drawnOn = on;
            drawnOver = over;
            drawnAt = Time.unscaledTime;
        }

        void Drop()
        {
            if (picture == null) return;
            picture.Release();
            Object.Destroy(picture);
            picture = null;
        }

        public void Release()
        {
            Drop();
            if (paint != null) Object.Destroy(paint);
            paint = null;
        }
    }
}
