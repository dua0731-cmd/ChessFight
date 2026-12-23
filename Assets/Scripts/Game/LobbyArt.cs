using ChessFight.Network;
using UnityEngine;
using UnityEngine.UIElements;

namespace ChessFight.Game
{
    // R1135: what the lobby's menus draw for themselves.
    public static class LobbyArt
    {
        // The place of a mode's picture - the lobby's mode card and the mode screen's two - until the user's shots of the game
        // are in: the mode's medallion (Resources/Menu/ModeIcon_*) before a castle and a chessboard (Resources/Menu/
        // ModeField.shader). Under the pointer the medallion comes forward and the board runs (not with 화면 흔들림 줄이기).
        // It fills its parent. `card`: the lobby's flat card, where it fades in from the left behind the words.
        public sealed class ModeEmblem : VisualElement
        {
            // sky's top, sky at the horizon, far towers, near towers, light squares, dark squares
            static readonly int[] Gold = { 0x2A160B, 0xE89A3E, 0x7A451E, 0x34190C, 0xF2D9A6, 0x6B3A1E };
            static readonly int[] Steel = { 0x10141C, 0x8FA6BE, 0x3E4A5C, 0x171C26, 0xDCE3EA, 0x39424F };
            static readonly int[] Colours =
            {
                Shader.PropertyToID("_High"), Shader.PropertyToID("_Low"), Shader.PropertyToID("_Far"),
                Shader.PropertyToID("_Near"), Shader.PropertyToID("_Light"), Shader.PropertyToID("_Dark")
            };
            static readonly int SizeId = Shader.PropertyToID("_Size"), FocusId = Shader.PropertyToID("_Focus"), FadeId = Shader.PropertyToID("_Fade"),
                                RunId = Shader.PropertyToID("_Run"), MedalId = Shader.PropertyToID("_Medal");
            const float Lean = -7f, Grow = .05f, RunSpeed = .5f;

            readonly bool wide;
            readonly VisualElement shade, medal;
            Material paint;
            RenderTexture field;
            bool sword, known, dirty, over;
            float forward, run, drawnAt;

            public ModeEmblem(bool card)
            {
                wide = card;
                pickingMode = PickingMode.Ignore;
                Fill(this);
                style.overflow = Overflow.Hidden;
                style.unityBackgroundScaleMode = ScaleMode.StretchToFill;
                shade = Part(MenuArt.RadialTexture());
                shade.style.unityBackgroundImageTintColor = new Color(.03f, .015f, .005f, StageKit.Darkening(.75f));
                medal = Part(null);
                RegisterCallback<GeometryChangedEvent>(_ => Settle());
                RegisterCallback<DetachFromPanelEvent>(_ => Release());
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
                var picture = Resources.Load<Texture2D>("Menu/ModeIcon_" + (sword ? "SwordFight" : "PawnRush"));
                medal.style.backgroundImage = picture != null ? new StyleBackground(picture) : new StyleBackground(StyleKeyword.None);
                dirty = true;
            }

            public bool Over { set => over = value; }

            // The medallion's middle and radius, shares of the box (the radius of its height).
            Vector2 Middle => wide ? new Vector2(.58f, .5f) : new Vector2(.5f, .46f);
            float Radius => wide ? .62f : .325f;

            void Settle()
            {
                float w = resolvedStyle.width, h = resolvedStyle.height;
                if (float.IsNaN(w) || w < 2f || float.IsNaN(h) || h < 2f) return;
                Put(medal, w, h, Radius, 0f);
                Put(shade, w, h, Radius * 1.42f, .06f);
                medal.style.rotate = new Rotate(new Angle(Lean, AngleUnit.Degree));
                dirty = true;
            }

            void Put(VisualElement e, float w, float h, float radius, float lower)
            {
                float r = radius * h;
                e.style.width = e.style.height = r * 2f;
                e.style.left = Middle.x * w - r;
                e.style.top = (Middle.y + lower) * h - r;
            }

            void Tick(TimerState time)
            {
                if (dirty || (field != null && (!field.IsCreated() || Mathf.Abs(Density() - drawnFor) > .01f))) { dirty = false; Draw(); return; }
                float to = over ? 1f : 0f;
                if (!over && forward <= 0f) return;
                float dt = Mathf.Min(.05f, time.deltaTime / 1000f);
                forward = Mathf.MoveTowards(forward, to, dt / .2f);
                float ease = forward * forward * (3f - 2f * forward);
                medal.style.scale = new Scale(Vector3.one * (1f + Grow * ease));
                medal.style.rotate = new Rotate(new Angle(Lean * (1f - ease), AngleUnit.Degree));
                if (GameSettings.ReduceShake) return;
                run = (run + dt * RunSpeed * ease) % 2f;   // the squares come round again every two
                if (Time.unscaledTime - drawnAt > .024f) Draw();
            }

            // The screen's pixels to one of the page's: another window of the same shape has another.
            float drawnFor;
            float Density()
            {
                float page = panel != null ? panel.visualTree.layout.width : 0f;
                return page > 0f ? Mathf.Clamp(Screen.width / page, 1f, 3f) : 1.5f;
            }

            void Draw()
            {
                float w = resolvedStyle.width, h = resolvedStyle.height;
                if (!known || float.IsNaN(w) || w < 2f || float.IsNaN(h) || h < 2f) return;
                if (paint == null)
                {
                    var shader = Resources.Load<Shader>("Menu/ModeField");
                    if (shader == null) return;
                    paint = new Material(shader) { name = "Mode field", hideFlags = HideFlags.HideAndDontSave };
                }
                float density = drawnFor = Density();
                int pw = Mathf.Clamp(Mathf.RoundToInt(w * density), 16, 1280), ph = Mathf.Clamp(Mathf.RoundToInt(h * density), 16, 1280);
                if (field == null || field.width != pw || field.height != ph)
                {
                    Drop();
                    field = new RenderTexture(pw, ph, 0, RenderTextureFormat.ARGB32) { name = "Mode field", hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp };
                    style.backgroundImage = new StyleBackground(Background.FromRenderTexture(field));
                }
                var colours = sword ? Steel : Gold;
                for (int i = 0; i < Colours.Length; i++) paint.SetColor(Colours[i], MenuArt.Hex(colours[i]));
                paint.SetVector(SizeId, new Vector4(pw, ph, 0f, 0f));
                paint.SetVector(FocusId, new Vector4(Middle.x, 1f - Middle.y, wide ? .42f : .40f, 1f));
                paint.SetVector(FadeId, wide ? new Vector4(0f, .42f, 0f, 0f) : Vector4.zero);
                paint.SetFloat(MedalId, Radius);
                paint.SetFloat(RunId, run);
                var active = RenderTexture.active;
                Graphics.Blit(null, field, paint);
                RenderTexture.active = active;
                drawnAt = Time.unscaledTime;
                MarkDirtyRepaint();
            }

            void Drop()
            {
                if (field == null) return;
                style.backgroundImage = StyleKeyword.None;
                field.Release();
                Object.Destroy(field);
                field = null;
            }

            void Release()
            {
                Drop();
                if (paint != null) Object.Destroy(paint);
                paint = null;
                dirty = true;
            }
        }

        public static void Fill(VisualElement e)
        {
            e.style.position = Position.Absolute;
            e.style.left = e.style.top = e.style.right = e.style.bottom = 0f;
        }
    }
}
