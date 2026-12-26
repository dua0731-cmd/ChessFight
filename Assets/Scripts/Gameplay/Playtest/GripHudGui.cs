using ChessFight.Game;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.Gameplay
{
    // R642 (승규 님 11-14, "잡혔다는 것에 대한 UX/UI 추가"): Pawn Rush only, drawn beside the stamina gauge by the
    // match (MatchStaminaBar) and the offline Pawn Rush scenes (PlaytestSpawner, PawnRushMapTest).
    // R1010 (user 12-05 on the HUD canvas "A안 3차": "잡혔습니다 잡는 중은 표시 하지마 잡혔을 때는 화면을 가리지 않게",
    // "연타는 플레이어 위에 띄어도 괜찮고", then "연타 부분은 약간만 크게 해서 눈에 띌 만큼 하고 유니티에 넣어줘"): no plate,
    // no words and no pinch of the screen's edges any more.
    //   held     over this PC's own pawn's head (where its name tag sits, above the tag when it shows): a drawn mouse
    //            with its left button lit and two tick marks, "연타" in the display face, gold, and the way-out bar under
    //            them. It pops in.
    //            R1155 (승규 님 12-23, "연타하는 맛"): every click answers at once, on this PC, before the host's meter comes
    //            back: the mouse is pressed down and tilts the other way each time, a ring and sparks fly off it, and the
    //            bar jumps. Clicking fast builds heat: warmer gold, a little bigger, trembling. What the meter gained
    //            shows ivory first and turns gold. Getting free ends in a burst where the cue was.
    //   both     a brass ring with an ivory dot where the hand is, on whichever piece is held
    // Everything comes from IGripReadout, which every PC reads the same way, so a client's own pawn shows it too.
    public static class GripHudGui
    {
        static readonly Color Ivory = new Color(243 / 255f, 234 / 255f, 219 / 255f);
        static readonly Color Brass = new Color(201 / 255f, 160 / 255f, 74 / 255f);

        static bool wasHeld, wasHolding;
        static float heldSince, holdingSince;

        // The feel of the mash (R1155). Seconds and shares; the escape itself is RagdollTuning struggle*.
        const float PressFor = .13f;     // the mouse down and back up
        const float RingFor = .3f;       // the ring and sparks off one click
        const float HeatPerClick = .15f, HeatLoss = .55f;   // about 4 clicks a second holds it, 8 fill it in a second and a half
        const float BurstFor = .4f, BurstFrom = .6f;        // the burst on getting free, only when the bar was this full
        static readonly Color Hot = new Color(1f, 140 / 255f, 52 / 255f);

        static readonly float[] clicks = new float[4];   // when the last clicks were, so fast ones overlap
        static int clickCount, frame = -1;
        static float heat, gold, lastEscape, freedAt = -9f;
        static Vector2 cueAt;            // the bar's middle when the cue was last drawn
        static Texture2D ring;

        /// <summary>A click for the lab's film of the cue (LabAutoTest.GripCue.cs), where nobody holds the mouse. Used once.</summary>
        public static bool FilmClick;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            wasHeld = wasHolding = false;
            heldSince = holdingSince = 0f;
            frame = -1;
            freedAt = -9f;
            FilmClick = false;
            Calm();
        }

        static void Calm()
        {
            for (int i = 0; i < clicks.Length; i++) clicks[i] = -9f;
            clickCount = 0;
            heat = gold = lastEscape = 0f;
        }

        // Once a frame however often OnGUI repaints: this PC's own click, the heat, the bar's gold catching up.
        static void Mash(float escape, float now)
        {
            if (frame == Time.frameCount) return;
            frame = Time.frameCount;
            float dt = Mathf.Min(Time.unscaledDeltaTime, .1f);
            heat = Mathf.Max(0f, heat - HeatLoss * dt);
            if (FilmClick || (GameSettings.Pressed(GameKey.Shove) && !GameMenu.IsOpen && !SettingsWindow.IsOpen))
            {
                FilmClick = false;
                clicks[clickCount % clicks.Length] = now;
                clickCount++;
                heat = Mathf.Min(1f, heat + HeatPerClick);
            }
            gold = escape <= gold ? escape : Mathf.Min(escape, Mathf.Lerp(gold, escape, 1f - Mathf.Exp(-9f * dt)) + .02f * dt);
            lastEscape = escape;
        }

        /// <summary>Draws from OnGUI (Repaint only). <paramref name="label"/> is kept for the callers (the cue's words use
        /// the HUD's own faces).</summary>
        public static void Draw(IGripReadout grip, GUIStyle label)
        {
            if (grip == null || Event.current == null || Event.current.type != EventType.Repaint) return;
            float now = Time.unscaledTime;
            bool held = grip.GripHeld;
            Vector3 heldAt = default, holdingAt = default;
            bool heldPoint = held && grip.HeldAt(out heldAt);
            bool holding = grip.HoldingPiece(out holdingAt);
            if (held && !wasHeld) { heldSince = now; Calm(); }
            if (!held && wasHeld && lastEscape >= BurstFrom) freedAt = now;
            if (holding && !wasHolding) holdingSince = now;
            wasHeld = held;
            wasHolding = holding;
            bool burst = !held && now - freedAt < BurstFor;
            if (!held && !holding && !burst) return;

            float s = Mathf.Clamp(Screen.height / 900f, .8f, 2.2f);
            var old = GUI.color;
            if (heldPoint) Marker(heldAt, now - heldSince, s);
            if (holding) Marker(holdingAt, now - holdingSince, s);
            if (held)
            {
                float escape = Mathf.Clamp01(grip.GripEscape01);
                Mash(escape, now);
                Cue(grip, escape, now - heldSince, now);
            }
            if (burst) Burst((now - freedAt) / BurstFor);
            GUI.color = old;
        }

        // Pops in: 1.4 times its size down to 0.96 in 0.09 s, then settles on 1.
        static float Pop(float t, float from = 1.4f)
        {
            if (t < .09f) return Mathf.Lerp(from, .96f, 1f - (1f - t / .09f) * (1f - t / .09f));
            if (t < .16f) return Mathf.Lerp(.96f, 1f, (t - .09f) / .07f);
            return 1f;
        }

        // The mash cue over the head (the canvas: a 40 x 37 mouse and "연타" at 21 px side by side, 6 px over a 96 x 7
        // bar; at 720 px, so a little bigger than the name tag beside it).
        static void Cue(IGripReadout grip, float escape, float t, float now)
        {
            float s = HudGlass.Scale;
            var cam = Camera.main;
            // the cue's bottom: over the head (and over the name tag when this PC shows its own), or, with no view of
            // the head, a little over the middle of the screen
            float bottom, centre;
            if (cam != null && grip.OverHead(out var top) && Project(cam, top, out var sp))
            {
                float tag = GameSettings.ShowMyName ? 28f * Mathf.Clamp(Screen.height / 900f, .8f, 1.6f) : 0f;
                centre = sp.x;
                bottom = Screen.height - sp.y - tag - 6f * s;
            }
            else
            {
                centre = Screen.width * .5f;
                bottom = Screen.height * .42f;
            }
            float k = Pop(t) * (1f + .1f * heat);
            float sinceClick = clickCount > 0 ? now - clicks[(clickCount - 1) % clicks.Length] : 9f;
            float press = Mathf.Clamp01(1f - sinceClick / PressFor);   // 1 at the click, 0 when the mouse is back up
            int side = (clickCount & 1) == 0 ? 1 : -1;
            // Trembling with the heat; the screen-shake setting quiets it.
            float tremble = 2.2f * s * heat * GameSettings.ShakeScale;
            centre += tremble * Mathf.Sin(now * 71f);
            bottom += tremble * .6f * Mathf.Sin(now * 93f);
            Color warm = Color.Lerp(HudGlass.Gold, Hot, heat * .75f);

            string word = Loc.T("연타");
            var face = HudGlass.Display(word);
            float size = 21f * s * k, mouseW = 40f * s * k, mouseH = 37f * s * k, gap = 6f * s * k;
            float wordW = HudGlass.Width(word, face, size);
            float rowW = mouseW + gap + wordW, rowH = mouseH;
            float barW = 96f * s * k, barH = Mathf.Max(4f, 7f * s * k);
            float barY = bottom - barH, rowY = barY - gap - rowH;
            float x = centre - rowW * .5f;
            // a faint gold glow behind, as the canvas's drop-shadow 0 0 8px
            HudGlass.Round(new Rect(x - 8f * s, rowY - 4f * s, rowW + 16f * s, bottom - rowY + 8f * s), HudGlass.Alpha(warm, .07f + .1f * heat), 14f * s);
            Sparks(new Vector2(x + mouseW * .5f, rowY + mouseH * .5f), mouseH * .5f, s, now, warm);
            // the mouse, squashed and tilted by a click, the other way each time
            var mouse = HudGlass.MashMouse(37f * s);
            float wide = 1f + .16f * press, tall = 1f - .2f * press;
            var m = new Rect(x + mouseW * .5f * (1f - wide), rowY + mouseH * (1f - tall) + 2f * s * press, mouseW * wide, mouseH * tall);
            var matrix = GUI.matrix;
            GUIUtility.RotateAroundPivot(side * 9f * press, new Vector2(x + mouseW * .5f, rowY + mouseH));
            HudGlass.Image(new Rect(m.x, m.y + 2f * s, m.width, m.height), mouse, 0f, .8f, 0f, ScaleMode.StretchToFill);
            HudGlass.Image(m, mouse, 1f, 1f, 0f, ScaleMode.StretchToFill);
            GUI.matrix = matrix;
            HudGlass.Text(new Rect(x + mouseW + gap, rowY - 3f * s * press, wordW + 4f, rowH), word, face, size, Color.Lerp(HudGlass.GoldText, Hot, heat * .6f), TextAnchor.MiddleLeft, false, 2f * s);
            // the way-out bar: a dark track in a thin brass line, the gold fill
            float swell = 3f * s * press;
            var bar = new Rect(centre - barW * .5f - swell, barY - swell * .5f, barW + 2f * swell, barH + swell);
            barH = bar.height;
            cueAt = bar.center;
            HudGlass.Round(new Rect(bar.x, bar.y + 2f * s, bar.width, bar.height), new Color(0f, 0f, 0f, .5f), barH * .5f);
            HudGlass.Round(bar, new Color(14 / 255f, 12 / 255f, 10 / 255f, .75f), barH * .5f);
            // what the last clicks gained, ivory, with the gold catching up over it
            if (escape > 0f) HudGlass.Round(new Rect(bar.x, bar.y, bar.width * escape, bar.height), Ivory, barH * .5f);
            if (gold > 0f) HudGlass.Round(new Rect(bar.x, bar.y, bar.width * Mathf.Min(gold, escape), bar.height), warm, barH * .5f);
            HudGlass.Round(new Rect(bar.x - 1f, bar.y - 1f, bar.width + 2f, bar.height + 2f), new Color(Brass.r, Brass.g, Brass.b, .7f), barH * .5f + 1f, 1f);
        }

        // Off the mouse at each click: a thin ring growing and six sparks flying out, turned a little every click.
        static void Sparks(Vector2 c, float from, float s, float now, Color warm)
        {
            for (int i = 0; i < clicks.Length; i++)
            {
                float u = (now - clicks[i]) / RingFor;
                if (u < 0f || u >= 1f) continue;
                float ease = 1f - (1f - u) * (1f - u), fade = 1f - u;
                float r = from * Mathf.Lerp(.8f, 1.6f, ease);
                HudGlass.Round(new Rect(c.x - r, c.y - r, 2f * r, 2f * r), HudGlass.Alpha(warm, .7f * fade), r, Mathf.Max(1f, 2.5f * s * fade));
                Spray(c, from * Mathf.Lerp(.9f, 1.9f + .5f * heat, ease), 2.4f * s * fade, 6, i * .7f + .3f, HudGlass.Alpha(Ivory, fade));
            }
        }

        static void Spray(Vector2 c, float r, float size, int count, float turn, Color colour)
        {
            for (int j = 0; j < count; j++)
            {
                float a = turn + j * 2f * Mathf.PI / count;
                HudGlass.Disc(c.x + Mathf.Cos(a) * r, c.y + Mathf.Sin(a) * r, size, colour);
            }
        }

        // Free: a ring and twelve sparks from where the bar was.
        static void Burst(float u)
        {
            float s = HudGlass.Scale, ease = 1f - (1f - u) * (1f - u), fade = 1f - u, r = Mathf.Lerp(12f, 64f, ease) * s;
            HudGlass.Round(new Rect(cueAt.x - r, cueAt.y - r, 2f * r, 2f * r), HudGlass.Alpha(HudGlass.Gold, .8f * fade), r, Mathf.Max(1f, 5f * s * fade));
            Spray(cueAt, r * 1.15f, 3.5f * s * fade, 12, .2f, HudGlass.Alpha(Ivory, fade));
        }

        static bool Project(Camera cam, Vector3 world, out Vector3 screen)
        {
            screen = cam.WorldToScreenPoint(world);
            return screen.z > cam.nearClipPlane && screen.x > 0f && screen.x < Screen.width && screen.y > 0f && screen.y < Screen.height;
        }

        // A brass ring with an ivory dot on the hand: it lands big and small in 0.12 s, then breathes a little.
        static void Marker(Vector3 world, float t, float s)
        {
            var cam = Camera.main;
            if (cam == null) return;
            Vector3 sp = cam.WorldToScreenPoint(world);
            if (sp.z <= .1f) return;
            float k = t < .12f ? Mathf.Lerp(1.7f, 1f, t / .12f) : 1f + .07f * Mathf.Sin((t - .12f) * 6f);
            float size = 30f * s * k;
            var r = new Rect(sp.x - size * .5f, Screen.height - sp.y - size * .5f, size, size);
            GUI.color = new Color(0f, 0f, 0f, .35f);
            GUI.DrawTexture(new Rect(r.x + 1.5f * s, r.y + 1.5f * s, r.width, r.height), Ring());
            GUI.color = Color.white;
            GUI.DrawTexture(r, Ring());
        }

        // 64 x 64: a brass ring (radius 21 to 28) and an ivory dot (radius 6), both with a soft 1.2 px edge.
        static Texture2D Ring()
        {
            if (ring != null) return ring;
            const int N = 64;
            ring = new Texture2D(N, N, TextureFormat.RGBA32, false) { name = "Grip marker", hideFlags = HideFlags.DontSave, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[N * N];
            float c = (N - 1) * .5f;
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c));
                    float ringA = Mathf.Clamp01((d - 20.4f) / 1.2f) * Mathf.Clamp01((28.6f - d) / 1.2f);
                    float dotA = Mathf.Clamp01((6.6f - d) / 1.2f);
                    Color col = dotA > 0f ? Color.Lerp(Brass, Ivory, dotA) : Brass;
                    col.a = Mathf.Max(ringA, dotA);
                    px[y * N + x] = col;
                }
            ring.SetPixels32(px);
            ring.Apply(false, true);
            return ring;
        }
    }
}
