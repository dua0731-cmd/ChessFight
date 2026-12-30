using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;
using UnityEngine.UIElements;

namespace ChessFight.Game
{
    // R1185 (the user 2026-12-28, "8번 비스듬한 호두나무"): the one plate every menu is made of - a leaning walnut board with a thick side
    // under it - and the weight of pressing one (the user: "손맛이 없어졌다"): the face lands on its side the frame the button goes down,
    // and let go it springs past its rest with a short flash. No rings, no sparks.
    //
    // How a plate looks is the style sheet's (Walnut.uss), by these properties in the element's own rules, so picked, hover and off are
    // rules like any other. Without --wn-face nothing is drawn and nothing moves, so On() may be called for any element.
    //   --wn-face, --wn-low          the face, its top and its foot (one colour without the second)
    //   --wn-side, --wn-depth        the side under the face and how thick it is, a part of the element's own height
    //   --wn-light                   the line of light along the face's top
    //   --wn-top, --wn-top-wide      a line of colour along the top instead
    //   --wn-edge, --wn-edge-wide    a strip down the left side
    //   --wn-frame, --wn-frame-wide  a line all round
    //   --wn-lean                    how far a side leans for each pixel of height (SlantPlate.Lean without it, 0 upright)
    //   --wn-round                   how blunt the corners are
    //   --wn-shade                   the shadow on what lies behind, how dark
    //   --wn-chequer                 the racing flag's chequers at the right end, how strong
    //   --wn-spark                   1: three strokes of orange off the top right corner (the picked tab)
    //   --wn-point                   how far down a point reaches from the middle of the foot (a name over a head)
    //   --wn-rise                    how far over its place it stands (a picked card)
    //   --wn-feel                    0 still, 1 a row or a small button, 2 a button, 3 the one main action
    // The numbers are the 1280 x 720 page's. The colours run into one another in a tenth of a second.
    public sealed class WalnutPlate
    {
        static readonly CustomStyleProperty<Color>
            FaceOf = new CustomStyleProperty<Color>("--wn-face"), LowOf = new CustomStyleProperty<Color>("--wn-low"),
            SideOf = new CustomStyleProperty<Color>("--wn-side"), LightOf = new CustomStyleProperty<Color>("--wn-light"),
            TopOf = new CustomStyleProperty<Color>("--wn-top"), EdgeOf = new CustomStyleProperty<Color>("--wn-edge"),
            FrameOf = new CustomStyleProperty<Color>("--wn-frame");
        static readonly CustomStyleProperty<float>
            DepthOf = new CustomStyleProperty<float>("--wn-depth"), TopWideOf = new CustomStyleProperty<float>("--wn-top-wide"),
            EdgeWideOf = new CustomStyleProperty<float>("--wn-edge-wide"), FrameWideOf = new CustomStyleProperty<float>("--wn-frame-wide"),
            LeanOf = new CustomStyleProperty<float>("--wn-lean"), RoundOf = new CustomStyleProperty<float>("--wn-round"),
            ShadeOf = new CustomStyleProperty<float>("--wn-shade"), ChequerOf = new CustomStyleProperty<float>("--wn-chequer"),
            SparkOf = new CustomStyleProperty<float>("--wn-spark"), PointOf = new CustomStyleProperty<float>("--wn-point"),
            RiseOf = new CustomStyleProperty<float>("--wn-rise"), FeelOf = new CustomStyleProperty<float>("--wn-feel");

        struct Look
        {
            public bool Has;
            public Color Face, Low, Side, Light, Top, Edge, Frame;
            public float Depth, TopWide, EdgeWide, FrameWide, Lean, Round, Shade, Chequer, Spark, Point, Rise;
            public int Feel;
        }

        // How each kind answers the hand: how far the face goes down (all of its side but the last pixel, or a share of it), its squash,
        // the spring it comes back on, how hard it is thrown up as it is let go, and the flash.
        // Stretch: how much of the squash goes out to the sides (0: it only gets smaller). Swing: how soon its wobble dies.
        struct Feel { public float Squash, Stiff, Damp, Throw, Swell, Flash, Lift, Stretch, Swing; }

        static readonly Feel[] Feels =
        {
            new Feel { Squash = 1f, Stiff = 1800f, Damp = 70f },
            new Feel { Squash = 1f, Stiff = 1800f, Damp = 70f, Flash = .3f, Lift = 1f },
            new Feel { Squash = .97f, Stiff = 1000f, Damp = 26f, Throw = 300f, Swell = 1.8f, Flash = .5f, Lift = 2f },
            new Feel { Squash = .96f, Stiff = 900f, Damp = 22f, Throw = 380f, Swell = 2.2f, Flash = .6f, Lift = 2f },
            // R1235 (the user: "바꿀 때 쫀득한 클릭감도 있으면 좋겠어"): soft, flat under the finger and wobbling as it comes back.
            new Feel { Squash = .87f, Stiff = 560f, Damp = 15f, Throw = 330f, Swell = 3.4f, Flash = .22f, Lift = 2f, Stretch = .22f, Swing = 12f }
        };
        const float SwellStiff = 700f, SwellDamp = 18f, FlashTime = .3f, BlendTime = .1f;
        static readonly Color Orange = new Color32(255, 109, 54, 255), Amber = new Color32(255, 196, 78, 255), Warm = new Color32(255, 196, 120, 255), Ink = new Color32(14, 6, 1, 255), Filling = new Color32(255, 190, 130, 62);

        static readonly ConditionalWeakTable<VisualElement, WalnutPlate> plates = new ConditionalWeakTable<VisualElement, WalnutPlate>();

        readonly VisualElement owner;
        Look from, aim, shown;
        float blend = 1f, offset, speed, scale = 1f, swell, flash, last, kindled, filled;
        bool down, hover, moved;
        IVisualElementScheduledItem tick;

        /// <summary>The class that marks an element which is no button and still wears a plate.</summary>
        public const string ClassName = "wn";

        /// <summary>Gives the element a plate if its rules say what kind. Safe to call again.</summary>
        public static WalnutPlate On(VisualElement element)
        {
            if (element == null) return null;
            if (plates.TryGetValue(element, out var had)) return had;
            var plate = new WalnutPlate(element);
            plates.Add(element, plate);
            return plate;
        }

        /// <summary>Every button and every "wn" element of a layout.</summary>
        public static void Attach(VisualElement root)
        {
            root?.Query<VisualElement>().ForEach(e => { if (e is Button || e.ClassListContains(ClassName)) On(e); });
        }

        /// <summary>The press and the release at once, for a click that came another way (a key, the fallback router).</summary>
        public static void Pulse(VisualElement element)
        {
            if (element == null || element.panel == null || !plates.TryGetValue(element, out var plate) || !plate.Pressable) return;
            plate.Sink();
            plate.Release();
        }

        /// <summary>True when the element's rules give it a plate now (then the plate answers the hand, not ChunkyButtons.Springy).</summary>
        public static bool Worn(VisualElement element) => element != null && plates.TryGetValue(element, out var plate) && plate.aim.Has;

        /// <summary>How far its sides lean for each pixel of height; 0 for what wears no plate (PadRing).</summary>
        internal static float Slope(VisualElement element) => element != null && plates.TryGetValue(element, out var plate) && plate.aim.Has ? plate.aim.Lean : 0f;

        /// <summary>Lights its face from under the words, for the controller's choice (R1237, PadRing): 0 out, 1 lit. False for what wears
        /// no plate.</summary>
        internal static bool Kindle(VisualElement element, float amount)
        {
            if (element == null || !plates.TryGetValue(element, out var plate) || !plate.aim.Has) return false;
            if (Mathf.Abs(plate.kindled - amount) < .004f && amount > 0f || plate.kindled == amount) return true;
            plate.kindled = amount;
            element.MarkDirtyRepaint();
            return true;
        }

        /// <summary>Its face fills from the left, for a button of the controller held down (GamePad.HeldToCancel): 0 empty, 1 full.</summary>
        internal static void Fill(VisualElement element, float share)
        {
            if (element == null || !plates.TryGetValue(element, out var plate) || plate.filled == share) return;
            plate.filled = share;
            element.MarkDirtyRepaint();
        }

        // A dark face a little lighter and warmer (white alone greys the wood), a bright one much; one that is nearly white itself turns amber.
        static Color Kindled(Color c, float amount)
        {
            bool pale = Mathf.Min(c.r, Mathf.Min(c.g, c.b)) > .6f;
            float bright = .3f * c.r + .59f * c.g + .11f * c.b;
            var lit = Color.Lerp(c, pale ? Amber : Color.Lerp(Warm, Color.white, bright), Mathf.Clamp01(amount * (pale ? .6f : Mathf.Lerp(.24f, .5f, bright))));
            lit.a = Mathf.Max(c.a, c.a < .5f ? .25f * amount : 0f);   // (a plate one sees through is seen now)
            return lit;
        }

        WalnutPlate(VisualElement owner)
        {
            this.owner = owner;
            // Before what the element draws itself: a button's own words would lie under the face otherwise.
            owner.generateVisualContent = (System.Action<MeshGenerationContext>)Draw + owner.generateVisualContent;
            owner.RegisterCallback<CustomStyleResolvedEvent>(e => Restyle(e.customStyle));
            owner.RegisterCallback<PointerEnterEvent>(_ => { hover = true; Wake(); });
            owner.RegisterCallback<PointerLeaveEvent>(_ => { hover = false; down = false; Wake(); });
            owner.RegisterCallback<PointerDownEvent>(e =>
            {
                if (e.button != 0 || !Pressable) return;
                down = true;
                Sink();
                if (aim.Feel >= 2) MenuSound.Press(aim.Feel >= 3 ? .6f : .42f);
            }, TrickleDown.TrickleDown);
            owner.RegisterCallback<PointerUpEvent>(_ => { if (down) { down = false; Release(); } }, TrickleDown.TrickleDown);
            owner.RegisterCallback<PointerCaptureOutEvent>(_ => { if (down) { down = false; Wake(); } });
            owner.RegisterCallback<DetachFromPanelEvent>(_ => { hover = down = false; });
            if (owner.panel != null) Restyle(owner.customStyle);
        }

        bool Pressable => aim.Has && aim.Feel > 0 && owner.enabledInHierarchy;
        Feel Kind => Feels[Mathf.Clamp(aim.Feel, 0, Feels.Length - 1)];
        float Deep => aim.Feel == 1 ? Mathf.Max(1f, aim.Depth * .7f) : Mathf.Max(1f, aim.Depth - 1f);

        // ---------- the style sheet's side ----------

        static Look Read(ICustomStyle s)
        {
            var look = new Look { Lean = SlantPlate.Lean, Round = 1.5f };
            if (s == null || !s.TryGetValue(FaceOf, out look.Face)) return default;
            look.Has = true;
            if (!s.TryGetValue(LowOf, out look.Low)) look.Low = look.Face;
            if (s.TryGetValue(DepthOf, out float depth)) look.Depth = depth;
            if (s.TryGetValue(SideOf, out Color side)) look.Side = side;
            if (s.TryGetValue(LightOf, out Color light)) look.Light = light;
            if (s.TryGetValue(TopOf, out Color top)) { look.Top = top; look.TopWide = 3.5f; }
            if (s.TryGetValue(TopWideOf, out float topWide)) look.TopWide = topWide;
            if (s.TryGetValue(EdgeOf, out Color edge)) { look.Edge = edge; look.EdgeWide = 5f; }
            if (s.TryGetValue(EdgeWideOf, out float edgeWide)) look.EdgeWide = edgeWide;
            if (s.TryGetValue(FrameOf, out Color frame)) { look.Frame = frame; look.FrameWide = 1.5f; }
            if (s.TryGetValue(FrameWideOf, out float frameWide)) look.FrameWide = frameWide;
            if (s.TryGetValue(LeanOf, out float lean)) look.Lean = lean;
            if (s.TryGetValue(RoundOf, out float round)) look.Round = round;
            if (s.TryGetValue(ShadeOf, out float shade)) look.Shade = shade;
            if (s.TryGetValue(ChequerOf, out float chequer)) look.Chequer = chequer;
            if (s.TryGetValue(SparkOf, out float spark)) look.Spark = spark;
            if (s.TryGetValue(PointOf, out float point)) look.Point = point;
            if (s.TryGetValue(RiseOf, out float rise)) look.Rise = rise;
            if (s.TryGetValue(FeelOf, out float feel)) look.Feel = Mathf.RoundToInt(feel);
            return look;
        }

        void Restyle(ICustomStyle style)
        {
            var now = Read(style);
            if (now.Equals(aim)) return;
            bool first = !shown.Has || !now.Has;
            if (now.Has != aim.Has) Bare(now.Has);
            from = shown;
            aim = now;
            blend = first ? 1f : 0f;
            if (first) { shown = now; if (!hover) offset = -now.Rise; }
            owner.MarkDirtyRepaint();
            if (!first || now.Rise != 0f) Wake();
        }

        // The old sheet's fill and its slow moves (a transition on translate would smear the spring) go with the first plate.
        static readonly List<StylePropertyName> Fades = new List<StylePropertyName> { "color", "opacity" };

        void Bare(bool plate)
        {
            owner.style.backgroundColor = plate ? new StyleColor(Color.clear) : new StyleColor(StyleKeyword.Null);
            owner.style.transitionProperty = plate ? new StyleList<StylePropertyName>(Fades) : new StyleList<StylePropertyName>(StyleKeyword.Null);
        }

        // ---------- the hand's side ----------

        void Sink()
        {
            offset = Deep;
            speed = 0f;
            scale = Kind.Squash;
            swell = 0f;
            flash = 0f;
            Wake();
        }

        void Release()
        {
            speed = -Kind.Throw;
            swell = Kind.Swell;
            // 설정 → 접근성 → 번쩍임 줄이기 (R77, R786): a faint one.
            flash = GameSettings.FlashScale;
            Wake();
        }

        void Wake()
        {
            if (tick == null) tick = owner.schedule.Execute(Step).Every(8);
            else if (!tick.isActive) { last = 0f; tick.Resume(); }
        }

        void Step()
        {
            float now = Time.unscaledTime, dt = last > 0f ? Mathf.Min(.05f, now - last) : .016f;
            last = now;
            if (dt <= 0f) return;
            var kind = Kind;
            bool live = Pressable;
            if (!live) down = false;
            float rest = down ? Deep : -aim.Rise - (hover && live ? kind.Lift : 0f), size = down ? kind.Squash : 1f;
            for (float left = dt; left > 0f; left -= .008f)
            {
                float t = Mathf.Min(left, .008f);
                if (down) { offset = Mathf.MoveTowards(offset, rest, 600f * t); scale = Mathf.MoveTowards(scale, size, 4f * t); continue; }
                speed += ((rest - offset) * kind.Stiff - speed * kind.Damp) * t;
                offset += speed * t;
                swell += ((size - scale) * SwellStiff - swell * (kind.Swing > 0f ? kind.Swing : SwellDamp)) * t;
                scale += swell * t;
            }
            flash = Mathf.Max(0f, flash - dt / FlashTime);
            if (blend < 1f)
            {
                blend = Mathf.Min(1f, blend + dt / BlendTime);
                shown = blend < 1f ? Mix(from, aim, blend) : aim;
            }
            bool still = !down && blend >= 1f && flash <= 0f && Mathf.Abs(offset - rest) < .04f && Mathf.Abs(speed) < .5f && Mathf.Abs(scale - 1f) < .002f && Mathf.Abs(swell) < .02f;
            if (still) { offset = rest; speed = 0f; scale = 1f; swell = 0f; tick.Pause(); last = 0f; }
            bool away = Mathf.Abs(offset) > .01f || Mathf.Abs(scale - 1f) > .0005f;
            if (away)
            {
                owner.style.translate = new Translate(-shown.Lean * offset, offset);
                owner.style.scale = new Scale(new Vector2(kind.Stretch > 0f ? 1f + (1f - scale) * kind.Stretch : scale, scale));
            }
            else if (moved)
            {
                owner.style.translate = StyleKeyword.Null;
                owner.style.scale = StyleKeyword.Null;
            }
            moved = away;
            owner.MarkDirtyRepaint();
        }

        static Look Mix(in Look a, in Look b, float t)
        {
            var look = b;
            look.Face = Color.Lerp(a.Face, b.Face, t);
            look.Low = Color.Lerp(a.Low, b.Low, t);
            look.Side = Color.Lerp(a.Side, b.Side, t);
            look.Light = Color.Lerp(a.Light, b.Light, t);
            look.Frame = Color.Lerp(a.Frame, b.Frame, t);
            return look;
        }

        // ---------- the picture ----------

        static readonly PlateInk ink = new PlateInk();
        static readonly List<Vector2> path = new List<Vector2>();

        void Draw(MeshGenerationContext context)
        {
            var look = shown;
            float w = owner.layout.width, h = owner.layout.height;
            if (!look.Has || float.IsNaN(w) || float.IsNaN(h) || h < 3f || w < 4f) return;
            float pixel = 1f / Mathf.Max(.5f, owner.scaledPixelsPerPoint), deep = Mathf.Min(look.Depth, h * .4f), foot = h - deep, lean = look.Lean;
            Color face = look.Face, low = look.Low;
            if (kindled > 0f) { face = Kindled(face, kindled); low = Kindled(low, kindled); }
            if (flash > 0f)
            {
                float white = flash * Kind.Flash;
                face = Whiter(face, white);
                low = Whiter(low, white * .8f);
            }
            ink.Begin(pixel);
            if (look.Shade > 0f)
            {
                // It stays on the wall behind while the plate moves.
                var dark = Ink;
                dark.a = StageKit.Darkening(look.Shade);
                Leaning(path, w, h, lean, -offset + 5f, h - offset + 5f, 0f, 10f);
                for (int i = 0; i < path.Count; i++) path[i] += new Vector2(lean * offset, 0f);
                ink.Fill(path, 0f, dark, dark, 0f, h, 13f);
            }
            if (deep > 0f && look.Side.a > 0f)
            {
                // The side goes on down the same slope, and its foot stays where it is while the face moves.
                Leaning(path, w, h, lean, Mathf.Max(0f, foot - 4f), h - offset, 0f, look.Round);
                ink.Fill(path, 0f, look.Side, look.Side, 0f, h, pixel);
            }
            if (look.Point > 0f)
            {
                float middle = w * .5f, half = look.Point * 1.15f;
                path.Clear();
                path.Add(new Vector2(middle - half, foot - 1f));
                path.Add(new Vector2(middle + half, foot - 1f));
                path.Add(new Vector2(middle, foot + look.Point));
                ink.Fill(path, 0f, low, low, 0f, h, pixel);
            }
            Leaning(path, w, h, lean, 0f, foot, 0f, look.Round);
            bool framed = look.FrameWide > 0f && look.Frame.a > 0f, solid = framed && face.a > .995f && low.a > .995f && look.Frame.a > .995f;
            if (solid) ink.Fill(path, 0f, look.Frame, look.Frame, 0f, foot, pixel);
            ink.Fill(path, solid ? look.FrameWide : 0f, face, low, 0f, foot, pixel);
            if (filled > 0f)
            {
                float wide = (w - lean * h) * Mathf.Clamp01(filled), skew = lean * h;
                path.Clear();
                path.Add(new Vector2(skew, 0f));
                path.Add(new Vector2(skew + wide, 0f));
                path.Add(new Vector2(lean * deep + wide, foot));
                path.Add(new Vector2(lean * deep, foot));
                ink.Fill(path, 0f, Over(face, Filling), Over(low, Filling), 0f, foot, pixel);
                Leaning(path, w, h, lean, 0f, foot, 0f, look.Round);
            }
            if (framed && !solid) ink.Ring(path, 0f, look.FrameWide, look.Frame, pixel);
            float rim = framed ? look.FrameWide : 0f;
            if (look.Chequer > 0f && owner.enabledInHierarchy) Chequers(w, h, foot, lean, look.Chequer, low);
            if (look.EdgeWide > 0f && look.Edge.a > 0f)
            {
                path.Clear();
                path.Add(new Vector2(lean * h, 0f));
                path.Add(new Vector2(lean * h + look.EdgeWide, 0f));
                path.Add(new Vector2(lean * deep + look.EdgeWide, foot));
                path.Add(new Vector2(lean * deep, foot));
                ink.Fill(path, 0f, look.Edge, look.Edge, 0f, foot, pixel);
            }
            if (look.TopWide > 0f && look.Top.a > 0f) Along(w, h, lean, 0f, look.TopWide, look.Top, 0f, pixel);
            else if (look.Light.a > 0f && foot > 10f)
            {
                var light = Over(face, look.Light);
                Along(w, h, lean, rim, rim + 1.7f, light, rim + look.EdgeWide * (look.Edge.a > 0f ? 1f : 0f), pixel);
            }
            if (look.Spark > 0f) Sparks(w, pixel);
            ink.Send(context);
        }

        // A band across the face from `y0` to `y1`, `left` pixels in from the left side.
        static void Along(float w, float h, float lean, float y0, float y1, Color colour, float left, float pixel)
        {
            path.Clear();
            path.Add(new Vector2(lean * (h - y0) + left + .5f, y0));
            path.Add(new Vector2(w - lean * y0 - .5f, y0));
            path.Add(new Vector2(w - lean * y1 - .5f, y1));
            path.Add(new Vector2(lean * (h - y1) + left + .5f, y1));
            ink.Fill(path, 0f, colour, colour, y0, y1, pixel);
        }

        // The flag at the right end, leaning with the plate, gone to the left. The squares are measured from the whole height with the side,
        // so that on the pressed face they lie where StartNet's net starts from (the lobby's 매칭 시작).
        void Chequers(float w, float h, float foot, float lean, float share, Color under)
        {
            float size = h / SlantPlate.ChequerRows, right = w - lean * foot;
            const int Columns = 7;
            for (int j = 0; j < SlantPlate.ChequerRows; j++)
                for (int i = 0; i < Columns; i++)
                {
                    if (!SlantPlate.Dark(i, j)) continue;
                    var white = Color.white;
                    white.a = share * (1f - i / (float)Columns);
                    var colour = Over(under, white);
                    float x = right - i * size, y = foot - j * size, tall = Mathf.Min(size, y);
                    if (tall < .5f) continue;
                    path.Clear();
                    path.Add(new Vector2(x + lean * (size * j + tall) - size, y - tall));
                    path.Add(new Vector2(x + lean * (size * j + tall), y - tall));
                    path.Add(new Vector2(x + lean * size * j, y));
                    path.Add(new Vector2(x + lean * size * j - size, y));
                    ink.Flat(path, colour);
                }
        }

        static void Sparks(float w, float pixel)
        {
            for (int i = 0; i < 3; i++)
            {
                float turn = Mathf.Deg2Rad * (-24f + i * 36f), near = 2.5f, far = i == 1 ? 10f : 9f;
                Vector2 way = new Vector2(Mathf.Sin(turn), -Mathf.Cos(turn)), across = new Vector2(-way.y, way.x), at = new Vector2(w - 1f, 1f);
                path.Clear();
                path.Add(at + way * far - across * 1.1f);
                path.Add(at + way * far + across * 1.1f);
                path.Add(at + way * near + across * 1.7f);
                path.Add(at + way * near - across * 1.7f);
                ink.Fill(path, 0f, Orange, Orange, 0f, 1f, pixel);
            }
        }

        // The leaning box's outline between two heights, clockwise on the screen, its corners blunted.
        static void Leaning(List<Vector2> into, float w, float h, float lean, float top, float foot, float inset, float round)
        {
            into.Clear();
            Vector2 a = new Vector2(lean * (h - top) + inset, top + inset), b = new Vector2(w - lean * top - inset, top + inset),
                    c = new Vector2(w - lean * foot - inset, foot - inset), d = new Vector2(lean * (h - foot) + inset, foot - inset);
            Blunt(into, d, a, b, round);
            Blunt(into, a, b, c, round);
            Blunt(into, b, c, d, round);
            Blunt(into, c, d, a, round);
        }

        static void Blunt(List<Vector2> into, Vector2 before, Vector2 corner, Vector2 after, float round)
        {
            if (round < .3f) { into.Add(corner); return; }
            Vector2 u = (before - corner).normalized * round, v = (after - corner).normalized * round;
            into.Add(corner + u);
            into.Add(corner + (u + v) * .29f);
            into.Add(corner + v);
        }

        // Light laid on a colour as a web page lays it (the mock-ups' own sums): our panels blend in linear light, where the same share
        // of white comes out far stronger.
        static Color Over(Color under, Color light)
        {
            var c = Color.Lerp(under, light, light.a);
            c.a = under.a + (1f - under.a) * light.a;
            return c;
        }

        static Color Whiter(Color c, float share)
        {
            var w = Color.Lerp(c, Color.white, share);
            w.a = c.a;
            return w;
        }
    }

    // Convex shapes in flat or two-toned colours with a soft rim, gathered into one mesh. (A Painter2D fill has one colour and is cut up
    // anew each time; a bare mesh has saw teeth.)
    public sealed class PlateInk
    {
        readonly List<Vertex> corners = new List<Vertex>();
        readonly List<ushort> order = new List<ushort>();
        readonly List<Vector2> way = new List<Vector2>();
        float pixel = 1f;

        public void Begin(float onePixel)
        {
            corners.Clear();
            order.Clear();
            pixel = onePixel;
        }

        /// <summary>A convex shape, clockwise on the screen, `inset` in from the path, `top` running into `low` from `y0` to `y1`. `soft`: how
        /// wide its rim fades (a pixel for a clean edge, more for a shadow).</summary>
        public void Fill(List<Vector2> path, float inset, Color top, Color low, float y0, float y1, float soft)
        {
            int n = path.Count;
            if (n < 3 || corners.Count + n * 2 > 65000) return;
            Ways(path);
            int first = corners.Count;
            for (int k = 0; k < 2; k++)
                for (int i = 0; i < n; i++)
                {
                    var p = path[i] + way[i] * (inset + (k == 0 ? soft * .5f : -soft * .5f));
                    var c = Color.Lerp(top, low, y1 > y0 ? Mathf.Clamp01((p.y - y0) / (y1 - y0)) : 0f);
                    if (k == 1) c.a = 0f;
                    corners.Add(new Vertex { position = new Vector3(p.x, p.y, Vertex.nearZ), tint = c });
                }
            for (int i = 1; i < n - 1; i++) Three(first, first + i, first + i + 1);
            for (int i = 0; i < n; i++) Four(first + n + i, first + n + (i + 1) % n, first + (i + 1) % n, first + i);
        }

        /// <summary>A line of one colour along the inside of the path, from `inset` to `inset + wide`.</summary>
        public void Ring(List<Vector2> path, float inset, float wide, Color colour, float soft)
        {
            int n = path.Count;
            if (n < 3 || corners.Count + n * 4 > 65000) return;
            Ways(path);
            int first = corners.Count;
            for (int k = 0; k < 4; k++)
                for (int i = 0; i < n; i++)
                {
                    float at = k == 0 ? inset - soft * .5f : k == 1 ? inset + soft * .5f : k == 2 ? inset + wide - soft * .5f : inset + wide + soft * .5f;
                    var p = path[i] + way[i] * at;
                    var c = colour;
                    if (k == 0 || k == 3) c.a = 0f;
                    corners.Add(new Vertex { position = new Vector3(p.x, p.y, Vertex.nearZ), tint = c });
                }
            for (int k = 0; k < 3; k++)
                for (int i = 0; i < n; i++)
                    Four(first + k * n + i, first + k * n + (i + 1) % n, first + (k + 1) * n + (i + 1) % n, first + (k + 1) * n + i);
        }

        /// <summary>A leaning band whose colour runs across it: `x0` and `x1` are its sides at the height `mid`, the stops shares of the way
        /// from one to the other. (Not for a band narrower than its rim.)</summary>
        public void Across(float x0, float x1, float y0, float y1, float mid, float lean, float soft, params (float at, Color c)[] stops)
        {
            int n = stops.Length + 2, first = corners.Count;
            if (stops.Length < 2 || first + n * 4 > 65000) return;
            float half = soft * .5f;
            for (int row = 0; row < 4; row++)
            {
                float y = row == 0 ? y0 - half : row == 1 ? y0 + half : row == 2 ? y1 - half : y1 + half;
                for (int i = 0; i < n; i++)
                {
                    bool left = i == 0, right = i == n - 1;
                    var stop = stops[left ? 0 : right ? n - 3 : i - 1];
                    float x = left ? x0 - half : right ? x1 + half : Mathf.Clamp(Mathf.Lerp(x0, x1, stop.at), x0 + half, x1 - half);
                    var c = stop.c;
                    if (left || right || row == 0 || row == 3) c.a = 0f;
                    corners.Add(new Vertex { position = new Vector3(x + lean * (mid - y), y, Vertex.nearZ), tint = c });
                }
            }
            for (int row = 0; row < 3; row++)
                for (int i = 0; i < n - 1; i++)
                    Four(first + row * n + i, first + row * n + i + 1, first + (row + 1) * n + i + 1, first + (row + 1) * n + i);
        }

        /// <summary>A shape without a soft rim, for many that lie edge to edge.</summary>
        public void Flat(List<Vector2> path, Color colour)
        {
            int n = path.Count, first = corners.Count;
            if (n < 3 || first + n > 65000) return;
            foreach (var p in path) corners.Add(new Vertex { position = new Vector3(p.x, p.y, Vertex.nearZ), tint = colour });
            for (int i = 1; i < n - 1; i++) Three(first, first + i, first + i + 1);
        }

        /// <summary>Four corners, each in its own colour, whichever way round they run (a ribbon's piece, a spark).</summary>
        public void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color ca, Color cb, Color cc, Color cd)
        {
            int first = corners.Count;
            if (first + 4 > 65000) return;
            corners.Add(new Vertex { position = new Vector3(a.x, a.y, Vertex.nearZ), tint = ca });
            corners.Add(new Vertex { position = new Vector3(b.x, b.y, Vertex.nearZ), tint = cb });
            corners.Add(new Vertex { position = new Vector3(c.x, c.y, Vertex.nearZ), tint = cc });
            corners.Add(new Vertex { position = new Vector3(d.x, d.y, Vertex.nearZ), tint = cd });
            Turned(a, b, c, first, first + 1, first + 2);
            Turned(a, c, d, first, first + 2, first + 3);
        }

        // (only what runs clockwise on the screen is drawn)
        void Turned(Vector2 a, Vector2 b, Vector2 c, int i, int j, int k)
        {
            if ((b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x) >= 0f) Three(i, j, k); else Three(i, k, j);
        }

        /// <summary>A soft round spot, its colour in the middle and nothing at the rim.</summary>
        public void Blot(Vector2 at, float rx, float ry, Color colour, int points = 16)
        {
            int first = corners.Count;
            if (first + points * 2 + 1 > 65000) return;
            Color half = colour, clear = colour;
            half.a *= .45f;
            clear.a = 0f;
            corners.Add(new Vertex { position = new Vector3(at.x, at.y, Vertex.nearZ), tint = colour });
            for (int ring = 1; ring <= 2; ring++)
                for (int i = 0; i < points; i++)
                {
                    float a = Mathf.PI * 2f * i / points, r = ring * .5f;
                    corners.Add(new Vertex { position = new Vector3(at.x + Mathf.Cos(a) * rx * r, at.y + Mathf.Sin(a) * ry * r, Vertex.nearZ), tint = ring == 1 ? half : clear });
                }
            for (int i = 0; i < points; i++)
            {
                int j = (i + 1) % points;
                Three(first, first + 1 + i, first + 1 + j);
                Four(first + 1 + i, first + 1 + points + i, first + 1 + points + j, first + 1 + j);
            }
        }

        public void Send(MeshGenerationContext context)
        {
            if (order.Count == 0) return;
            var mesh = context.Allocate(corners.Count, order.Count);
            foreach (var corner in corners) mesh.SetNextVertex(corner);
            foreach (var index in order) mesh.SetNextIndex(index);
        }

        // Which way is inward at each point, so long that a step of one moves both sides there by one.
        void Ways(List<Vector2> path)
        {
            way.Clear();
            int n = path.Count;
            for (int i = 0; i < n; i++)
            {
                Vector2 a = Inward(path[(i + n - 1) % n], path[i]), b = Inward(path[i], path[(i + 1) % n]), sum = a + b;
                float share = 1f + Vector2.Dot(a, b);
                way.Add(share > .2f ? sum / share : sum.normalized * 2f);
            }
        }

        static Vector2 Inward(Vector2 from, Vector2 to)
        {
            var along = (to - from).normalized;
            return new Vector2(-along.y, along.x);
        }

        void Three(int a, int b, int c) { order.Add((ushort)a); order.Add((ushort)b); order.Add((ushort)c); }
        void Four(int a, int b, int c, int d) { Three(a, b, c); Three(a, c, d); }
    }
}
