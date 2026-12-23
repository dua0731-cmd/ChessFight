using UnityEngine;
using UnityEngine.UIElements;

namespace ChessFight.Game
{
    // R1142: what USS cannot draw of the challenge banner (NetworkHudView.GoalShow.cs), drawn by Resources/Menu/GoalMedal.shader: the
    // light behind the medal (the user 2026-12-23: "여기 빛 쉐이더만 좀 더 좋게 하면 될 듯"), and the medal, broad enough for the prize to
    // be seen on it ("그냥 디자인도 업그레이드 시켜 지금 뭘 얻었는지 잘 안보여").
    // It draws when told to, at the screen's own fineness, and lets go of its picture in Rest.
    public sealed class GoalMedal : VisualElement
    {
        static readonly int FrameId = Shader.PropertyToID("_Frame"), TimeId = Shader.PropertyToID("_Time4");
        const float Radius = 74f;   // the medal's, px of the page (.gb-medal is twice this)

        readonly int pass;
        readonly float middle;      // the medal's middle from this one's top
        Material paint;
        RenderTexture picture;
        bool missing;
        float drawnTime, drawnSwell;
        bool asked;                 // told to draw before it had a place

        GoalMedal(string style, int pass, float middle)
        {
            this.pass = pass;
            this.middle = middle;
            pickingMode = PickingMode.Ignore;
            AddToClassList(style);
            RegisterCallback<DetachFromPanelEvent>(_ => Rest());
            RegisterCallback<GeometryChangedEvent>(_ => { if (asked) Draw(drawnTime, drawnSwell); });
        }

        /// <summary>The light and the dark behind the medal.</summary>
        public static GoalMedal Light() => new GoalMedal("gb-light", 0, 150f);

        /// <summary>The medal without its prize.</summary>
        public static GoalMedal Disc() => new GoalMedal("gb-disc", 1, Radius);

        /// <summary>Draws it at a time; swell 0 .. 1: the light brighter for a moment.</summary>
        public void Draw(float time, float swell)
        {
            drawnTime = time;
            drawnSwell = swell;
            asked = true;
            float w = layout.width, h = layout.height;
            if (missing || panel == null || float.IsNaN(w) || w < 2f || h < 2f) return;
            if (paint == null)
            {
                var shader = Resources.Load<Shader>("Menu/GoalMedal");
                // Where the shader does not run: a plain medal, no light (USS).
                if (shader == null || !shader.isSupported) { missing = true; AddToClassList("gb-flat"); return; }
                paint = new Material(shader) { name = "Goal medal", hideFlags = HideFlags.HideAndDontSave };
            }
            float page = panel.visualTree.layout.width, fine = page > 0f ? Mathf.Clamp(Screen.width / page, 1f, 3f) : 1.5f;
            int pw = Mathf.RoundToInt(w * fine), ph = Mathf.RoundToInt(h * fine);
            if (picture == null || picture.width != pw || picture.height != ph)
            {
                Drop();
                picture = new RenderTexture(pw, ph, 0, RenderTextureFormat.ARGB32) { name = "Goal medal", hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp };
                style.backgroundImage = new StyleBackground(Background.FromRenderTexture(picture));
            }
            paint.SetVector(FrameId, new Vector4(w, h, w * .5f, h - middle));
            paint.SetVector(TimeId, new Vector4(time, swell, Radius, 1f / fine));
            var active = RenderTexture.active;
            Graphics.Blit(null, picture, paint, pass);
            RenderTexture.active = active;
            MarkDirtyRepaint();
        }

        /// <summary>The banner is away: nothing of it is kept.</summary>
        public void Rest()
        {
            asked = false;
            Drop();
            if (paint != null) Object.Destroy(paint);
            paint = null;
        }

        void Drop()
        {
            if (picture == null) return;
            style.backgroundImage = StyleKeyword.None;
            picture.Release();
            Object.Destroy(picture);
            picture = null;
        }
    }
}
