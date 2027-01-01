using ChessFight.Network;
using UnityEngine;

namespace ChessFight.Game
{
    /// <summary>
    /// R1185: a skill's tile at the bottom right, the same in both modes ("비스듬한 호두나무"): the skill's picture leaning on a gold plate
    /// when it can be used and on a brown one when not, its key as an ivory cap on the corner, its name under it. While it cools the
    /// picture is dark, the seconds stand on it and amber rises from its foot. Only drawing; what a slot is doing comes from the mode.
    /// </summary>
    public static class HudSkill
    {
        public enum Look { Ready, Cooling, Quiet, Now, Running, Out, Locked }

        public struct View
        {
            public Texture Icon;
            public PieceKind Blank;         // stands in for a missing icon
            public int Team;
            public string Key, Name;
            public int Mouse;               // its key is a mouse button (HudKeys.MouseButton): the mouse is drawn on the cap, not written
            public Look Look;
            public string Middle, Small;    // on the picture: the seconds or 잠김, and a small line under it
            public float Done;              // 0..1 of the wait that is over
            public float Pop;               // 1 the moment it is ready again, 0 after
            public int Charges, Have;       // more than one charge: how many there are
        }

        /// <summary>A tile's side, the way from one to the next, and how far they stay off the screen's right and lower edge, in units of the
        /// 1280 x 720 canvas; Whole is a tile with its name.</summary>
        public const float Size = 58.7f, Step = 73f, Side = 21f, Foot = 17f, Whole = 78.7f;

        const float PictureLean = .102f;

        /// <summary><paramref name="r"/> is the picture's square.</summary>
        public static void Draw(Rect r, in View v, float s)
        {
            float time = Time.unscaledTime, pulse = .5f + .5f * Mathf.Sin(time * 9f);
            bool on = v.Look == Look.Ready || v.Look == Look.Now || v.Look == Look.Running;
            float grow = v.Pop > 0f ? 1f + .12f * v.Pop * v.Pop : v.Look == Look.Running || v.Look == Look.Now ? 1f + .025f * pulse : 1f;
            if (grow != 1f) r = new Rect(r.center.x - r.width * grow * .5f, r.center.y - r.height * grow * .5f, r.width * grow, r.height * grow);
            var back = new Rect(r.x - 6f * s, r.y - 3.3f * s, r.width + 12f * s, r.height + 6.6f * s);
            HudGlass.Dusk(back, 7f * s, 4f * s, .5f);
            if (v.Look == Look.Running || v.Look == Look.Now)
            {
                // light all round it, a bright line close by
                float g = (1.4f + 1.2f * pulse) * s;
                HudGlass.Halo(back, 11f * s, 0f, new Color(1f, .76f, .22f, .5f + .45f * pulse));
                HudGlass.Slant(new Rect(back.x - g, back.y - g, back.width + 2f * g, back.height + 2f * g), HudGlass.Lean, new Color(1f, .93f, .68f, .75f + .25f * pulse));
            }
            HudGlass.Plate(back, on ? HudGlass.Wood.Gold : v.Look == Look.Quiet ? HudGlass.Wood.Brown : HudGlass.Wood.Walnut, s, 2.4f * s);

            // the picture, dark while it cannot be used
            var picture = new Rect(r.x - 2f * s, r.y, r.width + 4f * s, r.height - 1f * s);
            float bright = on || v.Look == Look.Quiet ? 1f : v.Look == Look.Cooling ? .4f : .3f;
            HudGlass.Slant(new Rect(picture.x, picture.y - 1.4f * s, picture.width, picture.height + 2.8f * s), picture, PictureLean, HudGlass.Ebony);
            if (v.Icon != null) HudGlass.LeanPicture(picture, v.Icon, PictureLean, bright, HudGlass.Ebony, 1.4f * s);
            else
            {
                HudGlass.Slant(picture, PictureLean, HudGlass.Hex(0xE8CB96) * new Color(bright, bright, bright, 1f));
                HudGlass.Image(new Rect(r.x + r.width * .2f, r.y + r.height * .2f, r.width * .6f, r.height * .6f), HudGlass.ChessIcon(v.Blank, v.Team), bright);
            }
            if (!on && v.Done > 0f && v.Done < 1f)
            {
                var risen = new Rect(picture.x, picture.yMax - picture.height * v.Done, picture.width, picture.height * v.Done);
                HudGlass.Slant(risen, picture, PictureLean, new Color(1f, .72f, .2f, .3f));
            }
            if (v.Pop > 0f) HudGlass.Slant(picture, PictureLean, new Color(1f, 1f, 1f, .6f * v.Pop));
            if (!string.IsNullOrEmpty(v.Middle))
            {
                bool two = !string.IsNullOrEmpty(v.Small);
                float size = (v.Middle.Length > 4 ? 15f : two ? 16f : 25f) * s;
                var at = two ? new Rect(r.x, r.y + r.height * .14f, r.width, r.height * .42f) : r;
                HudGlass.Edged(at, v.Middle, HudGlass.Display(v.Middle), size, Color.white, TextAnchor.MiddleCenter, 1.7f * s);
                if (two) HudGlass.Edged(new Rect(r.x - 6f * s, r.y + r.height * .55f, r.width + 12f * s, r.height * .3f), v.Small, HudGlass.Body, 9f * s, HudGlass.Cream, TextAnchor.MiddleCenter, 1.2f * s, true);
            }
            if (v.Charges > 1)
            {
                float side = 17f * s;
                var count = new Rect(back.xMax - side + 2f * s, back.yMax - side - 1f * s, side, side);
                HudGlass.Framed(count, v.Have > 0 ? HudGlass.Wood.Ivory : HudGlass.Wood.Ebony, HudGlass.Ebony, 1.6f * s, s);
                HudGlass.Text(count, v.Have.ToString(), HudGlass.Body, 11f * s, v.Have > 0 ? HudGlass.Ink : HudGlass.Ivory, TextAnchor.MiddleCenter, true);
            }
            Cap(new Vector2(back.x - 1f * s, back.y - 4.5f * s), v.Key, v.Mouse, on || v.Look == Look.Quiet, s);
            Named(new Rect(r.center.x - 60f * s, back.yMax + 4.5f * s, 120f * s, 15f * s), v.Name, s);
        }

        // The key on the corner: ivory while the skill can be used, dark while not.
        static void Cap(Vector2 at, string key, int mouse, bool on, float s)
        {
            if (string.IsNullOrEmpty(key)) return;
            float h = 18.7f * s, w = mouse > 0 ? h : Mathf.Max(h, HudGlass.Width(key, HudGlass.Body, 10.6f * s, true) + 10f * s);
            var r = new Rect(at.x, at.y, w, h);
            HudGlass.Round(new Rect(r.x - 1.7f * s, r.y - 1.7f * s, w + 3.4f * s, h + 3.4f * s), HudGlass.Ebony, 3f * s);
            HudGlass.Round(r, on ? HudGlass.Hex(0xFFF9EC) : HudGlass.Hex(0x6B4426), 2f * s);
            if (mouse > 0)
            {
                float tall = 15.4f * s, wide = tall * 18f / 26f;
                HudGlass.Image(new Rect(r.center.x - wide * .5f, r.center.y - tall * .5f, wide, tall), HudGlass.Mouse(mouse == 2, tall), on ? 1f : .8f, 1f, 0f, ScaleMode.StretchToFill);
                return;
            }
            HudGlass.Text(r, key, HudGlass.Body, 10.6f * s, on ? HudGlass.Ink : HudGlass.Cream, TextAnchor.MiddleCenter, true);
        }

        // The name under it, on two rows where it is long (Russian, English).
        static void Named(Rect r, string name, float s)
        {
            if (string.IsNullOrEmpty(name)) return;
            float size = 10.4f * s, room = 70f * s, wide = HudGlass.Width(name, HudGlass.Body, size, true);
            if (wide > room * 1.15f && name.IndexOf(' ') > 0)
            {
                size = 9f * s;
                float y = r.y - 1.5f * s;
                foreach (string row in HudGlass.Rows(name, room, size, true))
                {
                    HudGlass.Edged(new Rect(r.x, y, r.width, 10.5f * s), row, HudGlass.Body, size, HudGlass.Ivory, TextAnchor.MiddleCenter, 1.2f * s, true);
                    y += 10.5f * s;
                }
                return;
            }
            if (wide > room) size = Mathf.Max(8.7f * s, Mathf.Floor(size * room / wide));
            HudGlass.Edged(r, name, HudGlass.Body, size, HudGlass.Ivory, TextAnchor.MiddleCenter, 1.3f * s, true);
        }
    }
}
