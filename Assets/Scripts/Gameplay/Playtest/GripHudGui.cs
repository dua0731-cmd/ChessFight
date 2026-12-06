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
    //            with its left button lit and two tick marks, "연타" in Black Han Sans, gold, and the way-out bar under
    //            them. It pops in, and the mouse jumps a little at each click.
    //   both     a brass ring with an ivory dot where the hand is, on whichever piece is held
    // Everything comes from IGripReadout, which every PC reads the same way, so a client's own pawn shows it too.
    public static class GripHudGui
    {
        static readonly Color Ivory = new Color(243 / 255f, 234 / 255f, 219 / 255f);
        static readonly Color Brass = new Color(201 / 255f, 160 / 255f, 74 / 255f);

        static bool wasHeld, wasHolding;
        static float heldSince, holdingSince, clickedAt = -1f;
        static Texture2D ring;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            wasHeld = wasHolding = false;
            heldSince = holdingSince = 0f;
            clickedAt = -1f;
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
            if (held && !wasHeld) heldSince = now;
            if (holding && !wasHolding) holdingSince = now;
            wasHeld = held;
            wasHolding = holding;
            if (!held && !holding) return;

            float s = Mathf.Clamp(Screen.height / 900f, .8f, 2.2f);
            var old = GUI.color;
            if (heldPoint) Marker(heldAt, now - heldSince, s);
            if (holding) Marker(holdingAt, now - holdingSince, s);
            if (held)
            {
                if (GameSettings.Pressed(GameKey.Shove)) clickedAt = now;
                Cue(grip, grip.GripEscape01, now - heldSince, now - clickedAt);
            }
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
        static void Cue(IGripReadout grip, float escape, float t, float sinceClick)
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
            float k = Pop(t);
            float bump = sinceClick >= 0f && sinceClick < .14f ? 1f + .14f * (1f - sinceClick / .14f) : 1f;

            string word = Loc.T("연타");
            var face = HudGlass.Display(word);
            float size = 21f * s * k, mouseW = 40f * s * k, mouseH = 37f * s * k, gap = 6f * s * k;
            float wordW = HudGlass.Width(word, face, size);
            float rowW = mouseW + gap + wordW, rowH = mouseH;
            float barW = 96f * s * k, barH = Mathf.Max(4f, 7f * s * k);
            float barY = bottom - barH, rowY = barY - gap - rowH;
            float x = centre - rowW * .5f;
            // a faint gold glow behind, as the canvas's drop-shadow 0 0 8px
            HudGlass.Round(new Rect(x - 8f * s, rowY - 4f * s, rowW + 16f * s, bottom - rowY + 8f * s), new Color(233 / 255f, 196 / 255f, 106 / 255f, .07f), 14f * s);
            // the mouse, jumping at a click
            var mouse = HudGlass.MashMouse(37f * s);
            var m = new Rect(x + mouseW * .5f * (1f - bump), rowY + mouseH * .5f * (1f - bump), mouseW * bump, mouseH * bump);
            HudGlass.Image(new Rect(m.x, m.y + 2f * s, m.width, m.height), mouse, 0f, .8f, 0f, ScaleMode.StretchToFill);
            HudGlass.Image(m, mouse, 1f, 1f, 0f, ScaleMode.StretchToFill);
            HudGlass.Text(new Rect(x + mouseW + gap, rowY, wordW + 4f, rowH), word, face, size, HudGlass.GoldText, TextAnchor.MiddleLeft, false, 2f * s);
            // the way-out bar: a dark track in a thin brass line, the gold fill
            var bar = new Rect(centre - barW * .5f, barY, barW, barH);
            HudGlass.Round(new Rect(bar.x, bar.y + 2f * s, bar.width, bar.height), new Color(0f, 0f, 0f, .5f), barH * .5f);
            HudGlass.Round(bar, new Color(14 / 255f, 12 / 255f, 10 / 255f, .75f), barH * .5f);
            float fill = Mathf.Clamp01(escape);
            if (fill > 0f) HudGlass.Round(new Rect(bar.x, bar.y, bar.width * fill, bar.height), HudGlass.Gold, barH * .5f);
            HudGlass.Round(new Rect(bar.x - 1f, bar.y - 1f, bar.width + 2f, bar.height + 2f), new Color(Brass.r, Brass.g, Brass.b, .7f), barH * .5f + 1f, 1f);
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
