using System;
using System.Collections.Generic;
using System.Linq;
using ChessFight.Network;
using UnityEngine;
using UnityEngine.UIElements;

namespace ChessFight.Game
{
    // The result screen's package over the 3D stage (Docs/Architecture/UI.md §13): a walnut-and-gold wipe, the result word slamming
    // in before turning rays and docking on its slab at the top, the score bar under the pieces with both teams' players below it, each
    // dropping in on his finish, the deciding one's flash, the crowns won, the 12 s countdown and the buttons. H hides the package and
    // leaves a small score. Both modes end on it (Sword Fight online since R1109).
    //
    // Everything is laid out on a 1280 x 720 stage. The movement was ported from an approved page ("결승 중계", R76): its keyframes run
    // off the result time `tp` and its transitions on real time, so a held moment still settles. How it all looks is in
    // PawnRushResultHud.Look.cs, .Board.cs and .Foot.cs (R1185: the version before R1157 in the layout of the new menus).
    [DisallowMultipleComponent]
    public sealed partial class PawnRushResultHud : MonoBehaviour
    {
        public event Action Requeue, Lobby, ToggleBoard;
        public const float LobbySeconds = 12f;

        // The page's TIMES: the word slams in (p1), docks (p2), the package comes in (p3, when
        // the stage's camera eases back), the crawl bar fills in (p4).
        static readonly float[] WinTimes = { .45f, 2.9f, 3.2f, 4.3f }, LoseTimes = { .9f, 3.2f, 3.8f, 4.9f };
        // A player's line lands .45 s after p3 and every .24 s after that (T0 and BEAT in screenBC).
        const float ChipFirst = .45f, ChipStep = .24f;

        static Color Hex(int rgb, float a = 1f) { var c = PieceFigure.Hex(rgb); c.a = a; return c; }
        static Color Rgba(int r, int g, int b, float a) => new Color(r / 255f, g / 255f, b / 255f, a);
        static Vector2 V(float x, float y) => new Vector2(x, y);

        PanelSettings owned;
        VisualElement root, screen, ovc, cold, vig, sb, foot, flash, metag, wipeBox, ttl, ttlIn, word, mini, toastBox;
        Shape wipe;
        Label keys, toast, countText, hideText;
        Button hide;
        readonly List<(VisualElement e, float at)> chips = new List<(VisualElement, float)>();
        readonly List<(VisualElement face, float at)> slots = new List<(VisualElement, float)>();
        readonly List<(VisualElement e, float inAt, float outAt)> digits = new List<(VisualElement, float, float)>();
        // After the decision: what is on the losers' half pales, and the crown over each side's last place stays or tips over.
        readonly List<VisualElement> lostParts = new List<VisualElement>(), heads = new List<VisualElement>();
        readonly List<(MenuMarks.CrownMark crown, bool won)> crowns = new List<(MenuMarks.CrownMark, bool)>();
        readonly Dictionary<Button, Action> actions = new Dictionary<Button, Action>();
        bool preview, win = true, boardOn = true, realPointer, built, sword;
        float[] times = WinTimes;
        float decisiveAt, toastAt = -100f;
        int phase = -1;
        Button pressed;
        Vector2 pressedPoint;
        int pressedFrame = -1;

        // Transitions, on real time (the page's transition rules).
        readonly Tween brdMove = new Tween(0, .62f, Ease.Board), brdFade = new Tween(0, .3f, Ease.Css);
        readonly Tween ttlMove = new Tween(0, .62f, Ease.Dock), ttlHide = new Tween(0, .62f, Ease.Dock), ttlFade = new Tween(0, .12f, Ease.Css);
        readonly Tween xtraFade = new Tween(0, .45f, Ease.Css), chipFade = new Tween(0, .3f, Ease.Css);
        readonly Tween subFade = new Tween(0, .35f, Ease.Css, .34f), subMove = new Tween(0, .45f, Ease.Pop, .34f);
        readonly Tween raysFade = new Tween(0, .5f, Ease.Css), slabOpen = new Tween(0, .44f, Ease.Mini, .16f);
        readonly Tween miniFade = new Tween(0, .3f, Ease.Css), miniMove = new Tween(0, .4f, Ease.Mini);
        readonly Tween coldFade = new Tween(0, 1.6f, Ease.Css), tagFade = new Tween(0, .35f, Ease.Css);

        public void Build(bool preview)
        {
            this.preview = preview;
            root = RuntimePanels.Create(gameObject, Resources.Load<VisualTreeAsset>("PawnRushResultHud"),
                                        Resources.Load<ThemeStyleSheet>("PawnRushResultTheme"), null, new Vector2Int(1280, 720), out owned);
            if (root == null) return;
            // R1157: all 1280 x 720 of it on every window - a wider or taller one has room to spare at its sides or above - and as
            // large as ever, but no larger, with the settings' 메뉴 크기 above 1 (this screen has no room to grow into).
            if (owned != null)
            {
                float big = Mathf.Max(1f, GameSettings.UiScale);
                owned.screenMatchMode = PanelScreenMatchMode.Expand;
                owned.referenceResolution = new Vector2Int(Mathf.CeilToInt(1280f * big), Mathf.CeilToInt(720f * big));
            }
            RuntimePanels.WholeWords(owned);
            screen = root.Q<VisualElement>("pr-screen");
            root.RegisterCallback<PointerDownEvent>(_ => realPointer = true, TrickleDown.TrickleDown);
            // R738: the menus' sounds, for its three buttons (the main one's: Again).
            MenuSound.Wire(root);
        }

        // Fill the screen for `result` as the player on `myTeam` sees it; `boardSeconds` is p3,
        // when the package comes in (the stage's camera eases back at the same moment).
        public void Show(MatchResult result, int myTeam, bool victory, float boardSeconds)
        {
            if (root == null) return;
            win = victory;
            times = (float[])(win ? WinTimes : LoseTimes).Clone();
            times[2] = boardSeconds;
            screen.Clear();
            chips.Clear(); slots.Clear(); digits.Clear(); lostParts.Clear(); heads.Clear(); crowns.Clear(); actions.Clear();
            phase = -1;

            sword = result.Sword;
            var order = result.FinishOrder();
            // R1109: Sword Fight's slots are each side's players (the most falls caused first), not a goal of finishers.
            int need = sword ? Mathf.Max(1, Mathf.Max(result.Players.Count(p => p.Team == 0), result.Players.Count(p => p.Team == 1))) : result.Needed;
            int winner = result.WinningTeam;
            // one who only watched has no side: the teams then go by their colours
            bool watching = !result.Players.Any(p => p.Self);
            myTeam = myTeam == 1 ? 1 : 0;
            int dec = order.FindIndex(o => o.Clinched);
            decisiveAt = ChipAt(dec >= 0 ? dec : order.Count);

            // The page's layers, back to front: the vignette over the 3D, the cold wash on a
            // defeat, the package (in .bc-root's stacking order), the 나 tag, the toast.
            ovc = Full(Overlays.Vignette());
            screen.Add(ovc);
            cold = Full(Overlays.Cold());
            cold.style.opacity = 0;
            screen.Add(cold);
            vig = new Shape(PaintVig);
            vig.StretchToParentSize();
            vig.style.opacity = 0;
            screen.Add(vig);
            BuildSlab(result, myTeam, need, winner, watching);
            BuildBoard(result, order, myTeam, need, winner, watching);
            BuildFoot();
            BuildHide();
            flash = null;
            if (win)
            {
                flash = Full(Overlays.Flash());
                flash.style.opacity = 0;
                screen.Add(flash);
            }
            BuildTag();
            BuildWipe();
            BuildWord(winner);
            BuildMini(result, myTeam, watching);
            if (preview)
            {
                keys = Text(Loc.T("미리보기    R 다시 재생    H 결과판 숨기기"), 12f, Soft);
                Abs(keys, 27, 58, 400, 18);
                screen.Add(keys);
            }
            toastBox = new VisualElement { pickingMode = PickingMode.Ignore };
            toastBox.StretchToParentSize();
            toastBox.style.alignItems = Align.Center;
            toastBox.style.justifyContent = Justify.Center;
            toast = Text("", 16f, White);
            toast.style.whiteSpace = WhiteSpace.Normal;
            toast.style.maxWidth = 520;
            toast.style.unityTextAlign = TextAnchor.MiddleCenter;
            toast.style.paddingTop = toast.style.paddingBottom = 14;
            toast.style.paddingLeft = toast.style.paddingRight = 20;
            toast.style.backgroundColor = Rgba(38, 22, 13, .97f);
            toast.style.borderTopWidth = 3;
            toast.style.borderTopColor = GoldLine;
            toast.style.opacity = 0;
            toastBox.Add(toast);
            screen.Add(toastBox);
            built = true;
            Tick(0f);
        }

        float ChipAt(int i) => times[2] + ChipFirst + i * ChipStep;

        // ---------- the wipe that opens the show ----------

        void BuildWipe()
        {
            wipeBox = Stage(false);
            wipeBox.style.transformOrigin = new TransformOrigin(Length.Percent(50), Length.Percent(0));
            bool lose = !win;
            wipe = new Shape((p, w, h) =>
            {
                // A walnut slab with brass rails and a gold leading edge, 1180 tall, skewed 18
                // degrees about its middle (the page's .bc-wipe b).
                float skew = Mathf.Tan(18f * Mathf.Deg2Rad) * h / 2f, x = 0;
                void Band(float bw, FillGradient fill, bool grain = false)
                {
                    float top = lose ? -skew : skew;
                    var band = new[] { V(x + top, 0), V(x + bw + top, 0), V(x + bw - top, h), V(x - top, h) };
                    Paint.Fill(p, band, fill);
                    if (grain) Paint.Stripes(p, band, bw, h, 90f, 15f, (0, 1, Rgba(0, 0, 0, lose ? .14f : .13f)), (7, 8, lose ? Rgba(200, 210, 230, .04f) : Rgba(255, 215, 160, .05f)), x, 0);
                    x += bw;
                }
                if (!lose)
                {
                    Band(7, Paint.Linear(90f, 7, h, (0, Hex(0xD9AE62)), (1, Hex(0xD9AE62)), x, 0));
                    Band(880, Paint.Linear(90f, 880, h, (0, Hex(0x2E1C10)), (.46f, Hex(0x6B4428)), (.8f, Hex(0x4A2E19)), (1, Hex(0x3A2414)), x, 0), true);
                    Band(7, Paint.Linear(90f, 7, h, (0, Hex(0xD9AE62)), (1, Hex(0xD9AE62)), x, 0));
                    Band(120, Paint.Linear(90f, 120, h, (0, Hex(0xD1A24A)), (.55f, Hex(0xE9BC63)), (1, Hex(0xFFF7EA)), x, 0));
                    Band(26, Paint.Linear(90f, 26, h, (0, Rgba(255, 246, 220, .9f)), (1, Rgba(255, 246, 220, 0)), x, 0));
                }
                else
                {
                    // row-reverse: the bright edge leads, on the left, moving left
                    Band(26, Paint.Linear(270f, 26, h, (0, Rgba(220, 226, 236, .6f)), (1, Rgba(220, 226, 236, 0)), x, 0));
                    Band(70, Paint.Linear(270f, 70, h, (0, Hex(0x6F6963)), (.6f, Hex(0xCFC9C1)), (1, Hex(0xF4F1EC)), x, 0));
                    Band(7, Paint.Linear(90f, 7, h, (0, Hex(0x8F8982)), (1, Hex(0x8F8982)), x, 0));
                    Band(880, Paint.Linear(90f, 880, h, (0, Hex(0x1E1712)), (.46f, Hex(0x3E3128)), (.8f, Hex(0x2C231C)), (1, Hex(0x221A14)), x, 0), true);
                    Band(7, Paint.Linear(90f, 7, h, (0, Hex(0x8F8982)), (1, Hex(0x8F8982)), x, 0));
                }
            });
            Abs(wipe, 0, -230, lose ? 990 : 1040, 1180);
            wipe.style.display = DisplayStyle.None;
            wipeBox.Add(wipe);
        }

        // ---------- the timeline ----------

        public void SetBoard(bool on)
        {
            boardOn = on;
            if (hideText != null) hideText.text = on ? Loc.T("결과판 숨기기") : Loc.T("결과판 보기");
        }

        public void Toast(string text)
        {
            if (toast == null) return;
            toast.text = text;
            toastAt = Time.unscaledTime;
        }

        // Where my piece's head is, for the 나 tag just above it.
        public void PlaceMarker(Vector3 world, Camera camera, bool show)
        {
            if (metag == null || root?.panel == null) return;
            bool visible = show && camera != null && camera.WorldToViewportPoint(world).z > 0;
            float now = Time.unscaledTime;
            tagFade.Target(visible ? 1f : 0f, now);
            metag.style.opacity = tagFade.Update(now);
            if (!visible) return;
            Vector2 p = RuntimePanelUtils.CameraTransformWorldToPanel(root.panel, world, camera);
            metag.style.left = p.x - 20f;
            metag.style.top = p.y - 38f;
        }

        // `tp`: seconds since the result began.
        public void Tick(float tp)
        {
            if (!built) return;
            float now = Time.unscaledTime;
            phase = tp >= times[3] ? 4 : tp >= times[2] ? 3 : tp >= times[1] ? 2 : tp >= times[0] ? 1 : 0;
            bool package = phase >= 3 && boardOn, hidden = phase >= 3 && !boardOn;

            // transitions (the page's classes p1..p4 and hide-board)
            brdMove.Target(package ? 1 : 0, now);
            brdFade.Target(package ? 1 : 0, now);
            ttlFade.Target(phase >= 1 && !hidden ? 1 : 0, now);
            ttlMove.Target(phase >= 2 ? 1 : 0, now);
            ttlHide.Target(hidden ? 1 : 0, now);
            xtraFade.Target(phase >= 4 ? 1 : 0, now);
            chipFade.Target(phase >= 3 ? 1 : 0, now);
            raysFade.Target(hidden ? 0f : phase >= 3 ? .24f : phase >= 2 ? .5f : phase >= 1 ? 1f : 0f, now);
            slabOpen.Target(phase >= 2 ? 1 : 0, now);
            subFade.Target(phase >= 2 && !hidden ? 1 : 0, now);
            subMove.Target(phase >= 2 ? 1 : 0, now);
            miniFade.Target(hidden ? 1 : 0, now);
            miniMove.Target(hidden ? 1 : 0, now);
            coldFade.Target(!win && phase >= 2 ? 1 : 0, now);

            float move = brdMove.Update(now), fade = brdFade.Update(now);
            sb.style.translate = new Translate(0, 190f * (1 - move));
            foot.style.translate = new Translate(0, 80f * (1 - move));
            sb.style.opacity = foot.style.opacity = vig.style.opacity = fade;
            cold.style.opacity = coldFade.Update(now);
            reward.style.opacity = xtraFade.Update(now);
            hide.style.opacity = chipFade.Update(now);
            hide.pickingMode = phase >= 3 ? PickingMode.Position : PickingMode.Ignore;
            mini.style.opacity = miniFade.Update(now);
            mini.style.translate = new Translate(-24f * (1 - miniMove.Update(now)), 0);

            // the word: slams in mid-frame at p1, docks at the top at p2, where its slab opens under it, punches when the deciding line
            // lands, and goes while the package is hidden
            float dock = ttlMove.Update(now), away = ttlHide.Update(now), seen = ttlFade.Update(now);
            float ttlScale = Mathf.LerpUnclamped(SlamBy, 1f, dock);
            var ttlAt = new Translate(0, Mathf.LerpUnclamped(SlamAt - WordAt, 0f, dock) - 60f * away);
            ttl.style.opacity = seen;
            ttl.style.translate = ttlAt;
            ttl.style.scale = new Scale(new Vector2(ttlScale, ttlScale));
            slab.style.scale = new Scale(new Vector2(slabOpen.Update(now), 1f));
            slab.style.opacity = seen;
            slab.style.translate = new Translate(0, -60f * away);
            sub.style.opacity = subFade.Update(now);
            sub.style.translate = new Translate(0, 10f * (1 - subMove.Update(now)) - 60f * away);
            if (rays != null)
            {
                float shine = raysFade.Update(now) * Mathf.Clamp01((tp - times[0]) / .35f);
                rays.style.opacity = shine;
                rays.style.translate = glow.style.translate = ttlAt;
                rays.style.scale = new Scale(new Vector2(ttlScale, ttlScale));
                rays.style.rotate = new Rotate(now / 22f * 360f % 360f);
                glow.style.opacity = Mathf.Min(1f, shine * 1.6f);
            }
            float u = tp - times[0];
            if (win)
            {
                // slam: 2.4 -> .94 (55 %) -> 1, fading in on the way down
                float k = Mathf.Clamp01(u / .62f);
                float s = Keys(k, Ease.Slam, (0, 2.4f), (.55f, .94f), (1, 1f));
                ttlIn.style.scale = new Scale(new Vector2(s, s));
                ttlIn.style.opacity = Keys(k, Ease.Slam, (0, 0f), (.55f, 1f), (1, 1f));
                float pu = Mathf.Clamp01((tp - decisiveAt) / .5f);
                float punch = phase >= 3 && tp >= decisiveAt ? Keys(pu, Ease.Punch, (0, 1f), (.35f, 1.14f), (1, 1f)) : 1f;
                word.style.scale = new Scale(new Vector2(punch, punch));
            }
            else
            {
                // thud: drops from 90 px above, overshoots 7 px, settles
                float k = Mathf.Clamp01(u / .72f);
                ttlIn.style.translate = new Translate(0, Keys(k, Ease.Thud, (0, -90f), (.55f, 7f), (.78f, -2f), (1, 0f)));
                float s = Keys(k, Ease.Thud, (0, 1.05f), (.55f, 1f), (1, 1f));
                ttlIn.style.scale = new Scale(new Vector2(s, s));
                ttlIn.style.opacity = Keys(k, Ease.Thud, (0, 0f), (.55f, 1f), (1, 1f));
            }

            Wipe(tp);

            // the players' lines drop in one by one
            foreach (var (e, at) in chips)
            {
                float k = phase >= 3 ? Mathf.Clamp01((tp - at) / .5f) : 0f, eased = Ease.Chip(k);
                e.style.opacity = phase >= 3 && tp >= at ? Mathf.Clamp01(eased) : 0f;
                e.style.translate = new Translate(0, -20f * (1 - eased));
                float s = Mathf.LerpUnclamped(.94f, 1f, eased);
                e.style.scale = new Scale(new Vector2(s, s));
            }
            foreach (var head in heads) head.style.opacity = phase >= 3 ? 1f : 0f;
            // the pieces drop into the slots on the same beat
            foreach (var (face, at) in slots)
            {
                float k = phase >= 3 ? Mathf.Clamp01((tp - at) / .5f) : 0f, eased = Ease.Drop(k);
                face.style.opacity = phase >= 3 && tp >= at ? Mathf.Clamp01(Ease.Drop(Mathf.Clamp01(k / .45f))) : 0f;
                face.style.translate = new Translate(0, -36f * (1 - eased));
                float s = Mathf.LerpUnclamped(.5f, 1f, eased);
                face.style.scale = new Scale(new Vector2(s, s));
            }

            // the rolling digits
            foreach (var (e, inAt, outAt) in digits)
            {
                float y = 0, a = 0;
                if (phase >= 3 && tp >= inAt)
                {
                    float k = Mathf.Clamp01((tp - inAt) / .34f);
                    y = 36f * (1 - Ease.Drop(k));
                    a = Mathf.Clamp01(Ease.Drop(k));
                    if (tp >= outAt)
                    {
                        float o = Ease.In(Mathf.Clamp01((tp - outAt) / .22f));
                        y = -36f * o;
                        a = 1 - o;
                    }
                }
                e.style.opacity = a;
                e.style.translate = new Translate(0, y);
            }

            // the deciding finish: the winners' half washes gold and a light runs along the bar, again every four seconds; the losers' pales
            float dk = phase >= 3 ? tp - decisiveAt : -1f, gone = dk > 0 ? Ease.Out(Mathf.Clamp01(dk / .9f)) : 0f;
            bar.Set(dk > 0 ? Ease.Out(Mathf.Clamp01(dk / .6f)) : 0f, dk > 0 ? Ease.Dock(Mathf.Clamp01(dk % 4f / 1.1f)) * 1.001f : -1f);
            foreach (var part in lostParts) part.style.opacity = Mathf.Lerp(1f, .62f, gone);
            // the crown each side was after: the winners' lands on its place, the losers' tips over and goes dull
            foreach (var (crown, won) in crowns)
            {
                float k = dk > 0 ? Mathf.Clamp01(dk / (won ? .55f : .7f)) : 0f, e = won ? Ease.Punch(k) : Ease.Out(k);
                float s = won && dk > 0 ? Keys(k, Ease.Punch, (0, 1f), (.35f, 1.7f), (1, 1.12f)) : 1f;
                crown.style.scale = new Scale(new Vector2(s, s));
                crown.style.rotate = new Rotate(won ? -8f * k : 34f * e);
                crown.style.translate = won ? new Translate(0, 0) : new Translate(9f * e, 6f * e);
                crown.style.opacity = won ? Mathf.Lerp(.5f, 1f, k) : Mathf.Lerp(.5f, .34f, e);
            }
            if (flash != null)
            {
                float k = phase >= 3 ? tp - decisiveAt - .1f : -1f;
                flash.style.opacity = GameSettings.FlashScale * (k < 0 || k > 1 ? 0 : k < .14f ? Ease.Out(k / .14f) : 1 - Ease.Out((k - .14f) / .86f));
            }

            // the countdown, from p3
            StepFoot(Mathf.Clamp(LobbySeconds - Mathf.Max(0f, tp - times[2]), 0f, LobbySeconds), now);
            StepRoad(tp);

            if (toast != null)
            {
                float k = (now - toastAt) / 2.6f;
                toast.style.opacity = k < 0 || k > 1 ? 0 : k < .08f ? k / .08f : k < .82f ? 1 : 1 - (k - .82f) / .18f;
                toast.style.translate = new Translate(0, k < .08f ? 6f * (1 - k / .08f) : 0);
            }
        }

        // The stinger: once at p1, .86 s on a win (left to right), 1.15 s on a loss (right to left).
        void Wipe(float tp)
        {
            float k = (tp - times[0]) / (win ? .86f : 1.15f);
            if (phase < 1 || k < 0 || k >= 1) { wipe.style.display = DisplayStyle.None; return; }
            wipe.style.display = DisplayStyle.Flex;
            // (over the whole of a wider or taller window)
            float cover = Mathf.Max(1f, screen.layout.width / 1280f, screen.layout.height / 720f);
            if (!float.IsNaN(cover)) wipeBox.style.scale = new Scale(new Vector2(cover, cover));
            float e = win ? Ease.WipeWin(k) : Ease.WipeLose(k);
            wipe.style.translate = new Translate(win ? Mathf.LerpUnclamped(-1320f, 1560f, e) : Mathf.LerpUnclamped(1560f, -1320f, e), 0);
        }

        // Keyframes with the timing function applied to each segment, held at the ends.
        static float Keys(float k, Func<float, float> ease, params (float at, float v)[] keys)
        {
            if (k <= keys[0].at) return keys[0].v;
            for (int i = 1; i < keys.Length; i++)
                if (k <= keys[i].at)
                {
                    float s = (k - keys[i - 1].at) / Mathf.Max(1e-5f, keys[i].at - keys[i - 1].at);
                    return Mathf.LerpUnclamped(keys[i - 1].v, keys[i].v, ease(s));
                }
            return keys[keys.Length - 1].v;
        }

        // The same safety net as the menus (Docs/Architecture/UI.md §2): until a real pointer
        // event arrives, a press is held a frame and then given to the button under the mouse.
        void Update()
        {
            if (realPointer || root?.panel == null) return;
            if (pressedFrame >= 0 && Time.frameCount > pressedFrame)
            {
                pressedFrame = -1;
                var hit = Pick(pressedPoint);
                if (!realPointer && hit != null && hit == pressed && actions.TryGetValue(hit, out var action))
                {
                    action();
                }
                pressed = null;
            }
            if (Input.GetMouseButtonDown(0)) pressed = Pick(Input.mousePosition);
            if (Input.GetMouseButtonUp(0) && pressed != null)
            {
                pressedPoint = Input.mousePosition;
                pressedFrame = Time.frameCount;
            }
        }

        Button Pick(Vector2 screenPoint)
        {
            var point = RuntimePanelUtils.ScreenToPanel(root.panel, new Vector2(screenPoint.x, UnityEngine.Screen.height - screenPoint.y));
            for (var e = root.panel.Pick(point); e != null; e = e.parent)
                if (e is Button b && actions.ContainsKey(b)) return b;
            return null;
        }

        void OnDestroy()
        {
            if (owned != null) Destroy(owned);
        }

        // ---------- building blocks ----------

        static void Abs(VisualElement e, float x, float y, float w, float h)
        {
            e.style.position = Position.Absolute;
            e.style.left = x;
            e.style.top = y;
            e.style.width = w;
            e.style.height = h;
        }

        static VisualElement Full(Texture2D texture)
        {
            var e = new VisualElement { pickingMode = PickingMode.Ignore };
            e.StretchToParentSize();
            e.style.backgroundImage = Background.FromTexture2D(texture);
            return e;
        }

        // The 1280 x 720 the screen is laid out on, in the middle of a wider window; a taller one has it at its top or its foot.
        VisualElement Stage(bool foot)
        {
            var e = new VisualElement { pickingMode = PickingMode.Ignore };
            e.style.position = Position.Absolute;
            e.style.left = Length.Percent(50);
            e.style.marginLeft = -640;
            e.style.width = 1280;
            e.style.height = 720;
            if (foot) e.style.bottom = 0; else e.style.top = 0;
            screen.Add(e);
            return e;
        }

        static VisualElement Row()
        {
            var e = new VisualElement { pickingMode = PickingMode.Ignore };
            e.style.flexDirection = FlexDirection.Row;
            e.style.alignItems = Align.Center;
            return e;
        }

        static Shape Layer(Action<Painter2D, float, float> paint)
        {
            var s = new Shape(paint);
            s.style.position = Position.Absolute;
            s.style.left = 0;
            s.style.top = 0;
            s.style.right = 0;
            s.style.bottom = 0;
            return s;
        }

        static Label Text(string text, float size, Color color, bool bold = false)
        {
            var label = new Label(text) { pickingMode = PickingMode.Ignore };
            label.style.fontSize = size;
            label.style.color = color;
            label.style.whiteSpace = WhiteSpace.NoWrap;
            label.style.unityFontStyleAndWeight = bold ? FontStyle.Bold : FontStyle.Normal;
            label.style.marginLeft = label.style.marginRight = label.style.marginTop = label.style.marginBottom = 0;
            label.style.paddingLeft = label.style.paddingRight = label.style.paddingTop = label.style.paddingBottom = 0;
            return label;
        }

        // The title face: titles, names, numbers on plates.
        static Label Display(string text, float size, Color color)
        {
            var label = Text(text, size, color);
            RuntimePanels.Display(label);
            return label;
        }

        // Dark at the top and, more, at the foot, under the package.
        static void PaintVig(Painter2D p, float w, float h)
        {
            Paint.Fill(p, Paint.Rect(0, 0, w, 124), Paint.Linear(180f, w, 124, (0, Rgba(10, 6, 3, .62f)), (1, Rgba(10, 6, 3, 0))));
            Paint.Fill(p, Paint.Rect(0, h - 346, w, 346), Paint.Linear(0f, w, 346, (0, Rgba(10, 6, 3, .82f)), (58f / 346f, Rgba(10, 6, 3, .80f)), (1, Rgba(10, 6, 3, 0)), 0, h - 346));
        }

        // ---------- painting ----------

        // A plain element painted by a delegate (painter, width, height); repainted on resize.
        sealed class Shape : VisualElement
        {
            public Shape(Action<Painter2D, float, float> paint)
            {
                pickingMode = PickingMode.Ignore;
                generateVisualContent += context =>
                {
                    float w = layout.width, h = layout.height;
                    if (float.IsNaN(w) || float.IsNaN(h) || w <= 0 || h <= 0) return;
                    paint(context.painter2D, w, h);
                };
            }
        }

        // CSS backgrounds and clip-paths in Painter2D terms. Coordinates are px, y down.
        static class Paint
        {
            public static Vector2[] Rect(float x, float y, float w, float h) => new[] { V(x, y), V(x + w, y), V(x + w, y + h), V(x, y + h) };

            public static void Fill(Painter2D p, IList<Vector2> shape, Color c)
            {
                if (shape == null || shape.Count < 3 || c.a <= 0) return;
                // Through a gradient with alpha keys: the two-colour helper drops the alpha.
                Fill(p, shape, FillGradient.MakeLinearGradient(Gradient(new[] { (0f, c), (1f, c) }), Vector2.zero, Vector2.right, AddressMode.Clamp));
            }

            public static void Fill(Painter2D p, IList<Vector2> shape, FillGradient gradient)
            {
                if (shape == null || shape.Count < 3) return;
                p.fillGradient = gradient;
                p.BeginPath();
                p.MoveTo(shape[0]);
                for (int i = 1; i < shape.Count; i++) p.LineTo(shape[i]);
                p.ClosePath();
                p.Fill();
            }

            // linear-gradient(angle, stops) over a w x h box (whose top left is x0, y0).
            public static FillGradient Linear(float angle, float w, float h, params (float at, Color c)[] stops) => Make(angle, w, h, stops, 0, 0);
            public static FillGradient Linear(float angle, float w, float h, (float at, Color c) s0, (float at, Color c) s1, float x0, float y0) => Make(angle, w, h, new[] { s0, s1 }, x0, y0);
            public static FillGradient Linear(float angle, float w, float h, (float at, Color c) s0, (float at, Color c) s1, (float at, Color c) s2, float x0, float y0) => Make(angle, w, h, new[] { s0, s1, s2 }, x0, y0);
            public static FillGradient Linear(float angle, float w, float h, (float at, Color c) s0, (float at, Color c) s1, (float at, Color c) s2, (float at, Color c) s3, float x0, float y0) => Make(angle, w, h, new[] { s0, s1, s2, s3 }, x0, y0);
            public static FillGradient Linear(float angle, float w, float h, (float at, Color c) s0, (float at, Color c) s1, (float at, Color c) s2, (float at, Color c) s3, (float at, Color c) s4, float x0, float y0) => Make(angle, w, h, new[] { s0, s1, s2, s3, s4 }, x0, y0);

            static FillGradient Make(float angle, float w, float h, (float at, Color c)[] stops, float x0, float y0)
            {
                float a = angle * Mathf.Deg2Rad;
                var dir = V(Mathf.Sin(a), -Mathf.Cos(a));
                float len = Mathf.Abs(w * Mathf.Sin(a)) + Mathf.Abs(h * Mathf.Cos(a));
                var center = V(x0 + w / 2f, y0 + h / 2f);
                return FillGradient.MakeLinearGradient(Gradient(stops), center - dir * len / 2f, center + dir * len / 2f, AddressMode.Clamp);
            }

            static Gradient Gradient((float at, Color c)[] stops)
            {
                var g = new Gradient();
                g.SetKeys(stops.Select(s => new GradientColorKey(s.c, s.at)).ToArray(), stops.Select(s => new GradientAlphaKey(s.c.a, s.at)).ToArray());
                return g;
            }

            // repeating-linear-gradient with two thin lines per period, over a w x h box at (x0, y0).
            public static void Stripes(Painter2D p, IList<Vector2> shape, float w, float h, float angle, float period,
                                       (float from, float to, Color c) l0, (float from, float to, Color c) l1, float x0, float y0)
            {
                float a = angle * Mathf.Deg2Rad;
                var dir = V(Mathf.Sin(a), -Mathf.Cos(a));
                float len = Mathf.Abs(w * Mathf.Sin(a)) + Mathf.Abs(h * Mathf.Cos(a));
                float off = Vector2.Dot(V(x0 + w / 2f, y0 + h / 2f), dir) - len / 2f;
                for (float k = 0; k < len; k += period)
                {
                    foreach (var (from, to, c) in new[] { l0, l1 })
                    {
                        if (k + from >= len) continue;
                        Fill(p, Clip(Clip(shape, dir, k + from + off), -dir, -(k + to + off)), c);
                    }
                }
            }

            // The part of `shape` where dot(n, point) >= d (Sutherland-Hodgman, one edge).
            public static List<Vector2> Clip(IList<Vector2> shape, Vector2 n, float d)
            {
                var result = new List<Vector2>();
                if (shape == null || shape.Count == 0) return result;
                for (int i = 0; i < shape.Count; i++)
                {
                    Vector2 a = shape[i], b = shape[(i + 1) % shape.Count];
                    float da = Vector2.Dot(n, a) - d, db = Vector2.Dot(n, b) - d;
                    if (da >= 0) result.Add(a);
                    if ((da >= 0) != (db >= 0)) result.Add(a + (b - a) * (da / (da - db)));
                }
                return result;
            }
        }

        // ---------- full-screen layers (textures made once) ----------

        static class Overlays
        {
            static Texture2D vignette, coldWash, flashLayer;

            // A 1280 x 720 layer from a function of page coordinates, at a quarter of the size.
            static Texture2D Layer(string name, Func<float, float, Color> at)
            {
                const int w = 320, h = 180;
                var px = new Color[w * h];
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                        px[(h - 1 - y) * w + x] = at((x + .5f) * 4f, (y + .5f) * 4f);
                var texture = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "Result " + name };
                texture.SetPixels(px);
                texture.Apply();
                return texture;
            }

            // .ovc: radial-gradient(90% 90% at 50% 45%, transparent 55%, rgba(8,4,2,.72) 100%)
            public static Texture2D Vignette() => vignette != null ? vignette : vignette = Layer("vignette", (x, y) =>
            {
                float t = Mathf.Sqrt(Sq((x - 640f) / 1152f) + Sq((y - 324f) / 648f));
                return Rgba(8, 4, 2, .72f * Mathf.Clamp01((t - .55f) / .45f));
            });

            // .cold: radial-gradient(70% 80% at 50% 60%, rgba(70,96,140,0) 30%, rgba(24,34,56,.55) 100%)
            // over linear-gradient(180deg, rgba(40,58,92,.22), rgba(20,28,44,.3))
            public static Texture2D Cold() => coldWash != null ? coldWash : coldWash = Layer("cold", (x, y) =>
            {
                var under = Color.Lerp(Rgba(40, 58, 92, .22f), Rgba(20, 28, 44, .3f), y / 720f);
                float t = Mathf.Clamp01((Mathf.Sqrt(Sq((x - 640f) / 896f) + Sq((y - 432f) / 576f)) - .3f) / .7f);
                return Over(Color.Lerp(Rgba(70, 96, 140, 0), Rgba(24, 34, 56, .55f), t), under);
            });

            // the deciding finish's flash, round the score bar
            public static Texture2D Flash() => flashLayer != null ? flashLayer : flashLayer = Layer("flash", (x, y) =>
            {
                float t = Mathf.Sqrt(Sq((x - 640f) / 704f) + Sq((y - 446f) / 324f));
                return Rgba(255, 214, 120, .55f * Mathf.Clamp01(1f - t / .7f));
            });

            static float Sq(float v) => v * v;

            static Color Over(Color top, Color under)
            {
                float a = top.a + under.a * (1 - top.a);
                if (a <= 0) return Color.clear;
                var c = (top * top.a + under * under.a * (1 - top.a)) / a;
                c.a = a;
                return c;
            }

        }

        // ---------- timing ----------

        // The page's timing functions (cubic-bezier) and CSS's default "ease".
        static class Ease
        {
            public static float Css(float x) => Bezier(.25f, .1f, .25f, 1f, x);
            public static float Out(float x) => Bezier(0f, 0f, .58f, 1f, x);
            public static float In(float x) => Bezier(.42f, 0f, 1f, 1f, x);
            public static float Board(float x) => Bezier(.3f, 1.2f, .5f, 1f, x);
            public static float Dock(float x) => Bezier(.6f, 0f, .25f, 1f, x);
            public static float Pop(float x) => Bezier(.3f, 1.5f, .5f, 1f, x);
            public static float Mini(float x) => Bezier(.3f, 1.4f, .5f, 1f, x);
            public static float Slam(float x) => Bezier(.2f, 1.5f, .4f, 1f, x);
            public static float Thud(float x) => Bezier(.5f, 0f, .6f, 1f, x);
            public static float Punch(float x) => Bezier(.3f, 1.7f, .5f, 1f, x);
            public static float Chip(float x) => Bezier(.3f, 1.5f, .5f, 1f, x);
            public static float Drop(float x) => Bezier(.3f, 1.6f, .5f, 1f, x);
            public static float WipeWin(float x) => Bezier(.72f, 0f, .24f, 1f, x);
            public static float WipeLose(float x) => Bezier(.6f, 0f, .3f, 1f, x);

            public static float Bezier(float x1, float y1, float x2, float y2, float x)
            {
                x = Mathf.Clamp01(x);
                float lo = 0, hi = 1, t = x;
                for (int i = 0; i < 20; i++)
                {
                    float cx = Curve(t, x1, x2);
                    if (Mathf.Abs(cx - x) < 1e-5f) break;
                    if (cx < x) lo = t; else hi = t;
                    t = (lo + hi) / 2f;
                }
                return Curve(t, y1, y2);
            }

            static float Curve(float t, float a, float b) => ((1 - 3 * b + 3 * a) * t + (3 * b - 6 * a)) * t * t + 3 * a * t;
        }

        // A CSS transition: from wherever the value is toward the target, on real time.
        sealed class Tween
        {
            readonly float duration, delay;
            readonly Func<float, float> ease;
            float from, to, start = -1000f, value;

            public Tween(float initial, float duration, Func<float, float> ease, float delay = 0f)
            {
                from = to = value = initial;
                this.duration = duration;
                this.ease = ease;
                this.delay = delay;
            }

            public void Target(float target, float now)
            {
                if (Mathf.Approximately(target, to)) return;
                from = value;
                to = target;
                start = now + delay;
            }

            public float Update(float now)
            {
                float k = duration <= 0 ? 1 : Mathf.Clamp01((now - start) / duration);
                value = Mathf.LerpUnclamped(from, to, ease(k));
                return value;
            }
        }
    }
}
