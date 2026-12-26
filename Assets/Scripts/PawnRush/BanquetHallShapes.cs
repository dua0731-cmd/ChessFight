using UnityEngine;
using static ChessFight.PawnRush.BanquetChandelierShape;

namespace ChessFight.PawnRush
{
    // R1176: the grand banquet hall's building parts made in code, as BanquetPropShapes makes its props (the same Builder,
    // the same four parts - PanelTrim gilt, PanelWood walnut, PanelCap marble): the grand stair the hall is entered by, the
    // girders its chandeliers hang from and the organ case beside the big kettledrum. Pictures only: what is stood on or
    // run into is the builder's plain colliders.
    //
    //   Block(size)             a marble block with a walnut foot and a gilt moulding under its top (landings)
    //   Stair(w, run, rise, n)  marble steps down along +z, a gilt nosing on each
    //   Slope(w, run, rise)     a marble ramp down along +z
    //   RailDown(length, h, drop)  BanquetPropShapes.Balustrade going down along +x
    //   Girder(length)          a walnut beam along +z with gilt mouldings
    //   Post(height)            what holds a girder's ends up to the ceiling
    //   Hanger(drop)            the walnut boss under a girder that a chandelier's chain is hooked to
    //   OrganCase(length, h)    a row of gilt organ pipes on a walnut shelf, along +x
    public static class BanquetHallShapes
    {
        const int Trim = BanquetPropShapes.PanelTrim, Wood = BanquetPropShapes.PanelWood, Marble = BanquetPropShapes.PanelCap;

        // Frame: the middle of the block's foot. Its marble top is `size` across; the foot stands 4 cm proud.
        public static Mesh Block(Vector3 size)
        {
            var b = new Builder();
            b.Box(Marble, size, M(V(0f, size.y * .5f, 0f)));
            b.Box(Wood, V(size.x + .08f, .4f, size.z + .08f), M(V(0f, .2f, 0f)));
            b.Box(Trim, V(size.x + .1f, .07f, size.z + .1f), M(V(0f, .435f, 0f)));
            b.Box(Trim, V(size.x + .1f, .1f, size.z + .1f), M(V(0f, size.y - .22f, 0f)));
            return b.Build("BH block");
        }

        // Frame: the foot's middle under the top step's edge; down along +z. Each tread's front edge lies on the ramp's line.
        public static Mesh Stair(float width, float run, float rise, float under, int steps)
        {
            var b = new Builder();
            float tread = run / steps, riser = rise / steps;
            for (int i = 0; i < steps; i++)
            {
                float top = under + rise - riser * (i + 1), z = tread * (i + .5f);
                b.Box(Marble, V(width, top, tread), M(V(0f, top * .5f, z)));
                b.Box(Trim, V(width - .5f, .035f, .05f), M(V(0f, top - .012f, tread * (i + 1) - .02f)));
            }
            return b.Build("BH stair");
        }

        // Frame: the foot's middle under the top edge; from `rise` down to nothing along +z.
        public static Mesh Slope(float width, float run, float rise)
        {
            var b = new Builder();
            float angle = Mathf.Atan2(rise, run) * Mathf.Rad2Deg, length = Mathf.Sqrt(rise * rise + run * run);
            var turn = Quaternion.Euler(angle, 0f, 0f);
            var middle = V(0f, rise * .5f, run * .5f);
            b.Box(Marble, V(width, .3f, length), M(middle - turn * V(0f, .15f, 0f), turn));
            foreach (float s in new[] { -1f, 1f })
                b.Box(Trim, V(.05f, .08f, length), M(middle + turn * V(s * (width * .5f + .01f), -.12f, 0f), turn));
            return b.Build("BH slope");
        }

        // BanquetPropShapes.Balustrade's own parts, sheared: its foot goes `drop` down over `length` (+x), its balusters and
        // newels stay upright. Frame: the middle of the foot.
        public static Mesh RailDown(float length, float height, float drop)
        {
            var b = new Builder();
            const float plinth = .14f, rail = .1f, newel = .26f;
            var shear = Matrix4x4.identity;
            shear.m10 = -drop / length;
            float span = length - newel * 2f, under = height - rail - .06f, h = under - plinth;
            b.Box(Wood, V(length, plinth, .2f), shear * M(V(0f, plinth * .5f, 0f)));
            b.Box(Marble, V(length + .04f, rail, .24f), shear * M(V(0f, height - rail * .5f, 0f)));
            b.Box(Trim, V(span, .05f, .14f), shear * M(V(0f, under + .025f, 0f)));
            int n = Mathf.Max(1, Mathf.RoundToInt(span / .3f));
            float pitch = span / n;
            var turned = P(0f, h, .05f, h, .05f, h - .05f, .03f, h - .08f, .035f, h * .72f, .07f, h * .38f, .045f, h * .16f,
                           .06f, h * .1f, .06f, 0f, 0f, 0f);
            for (int i = 0; i < n; i++)
            {
                float x = -span * .5f + pitch * (i + .5f);
                b.Lathe(Trim, turned, M(V(x, plinth - drop * x / length, 0f)), 10);
            }
            foreach (float s in new[] { -1f, 1f })
            {
                float x = s * (length * .5f - newel * .5f), y = -drop * x / length;
                b.Box(Wood, V(newel, height + .16f, newel), M(V(x, y + (height + .16f) * .5f - .1f, 0f)));
                b.Box(Trim, V(newel + .05f, .06f, newel + .05f), M(V(x, y + height + .09f, 0f)));
                b.Lathe(Trim, P(0f, .16f, .05f, .14f, .07f, .07f, .04f, 0f, 0f, 0f), M(V(x, y + height + .12f, 0f)), 10);
            }
            return b.Build("BH rail down");
        }

        public const float GirderW = .6f, GirderH = .95f;

        // Frame: the middle of its underside.
        public static Mesh Girder(float length, bool alongX = false)
        {
            var b = new Builder();
            var turn = alongX ? Quaternion.Euler(0f, 90f, 0f) : Quaternion.identity;
            void Bar(int part, float w, float h, float l, float y) => b.Box(part, V(w, h, l), M(V(0f, y, 0f), turn));
            Bar(Wood, GirderW, GirderH, length, GirderH * .5f);
            Bar(Trim, GirderW + .1f, .09f, length + .05f, .14f);
            Bar(Trim, GirderW + .1f, .05f, length + .05f, GirderH - .2f);
            Bar(Wood, GirderW + .22f, .14f, length + .12f, GirderH - .07f);
            return b.Build("BH girder");
        }

        // A square walnut post up from its foot's middle, gilt round its foot and its head.
        public static Mesh Post(float height)
        {
            var b = new Builder();
            b.Box(Wood, V(.42f, height, .42f), M(V(0f, height * .5f, 0f)));
            foreach (float y in new[] { .12f, height - .4f })
                b.Box(Trim, V(.54f, .16f, .54f), M(V(0f, y, 0f)));
            return b.Build("BH girder post");
        }

        // Frame: the pivot (the hook a chandelier's chain hangs from); up into the girder's underside `drop` over it.
        public static Mesh Hanger(float drop)
        {
            var b = new Builder();
            const float hook = .1f, wide = .44f;
            if (drop > hook + .06f)
            {
                b.Box(Wood, V(wide, drop - hook + .05f, wide), M(V(0f, (drop + hook + .05f) * .5f, 0f)));
                b.Box(Trim, V(wide + .1f, .07f, wide + .1f), M(V(0f, drop - .035f, 0f)));
            }
            b.Box(Trim, V(wide + .06f, .06f, wide + .06f), M(V(0f, hook + .03f, 0f)));
            b.Lathe(Trim, P(0f, hook + .02f, .15f, hook + .02f, .12f, .03f, .05f, -.02f, 0f, -.03f), M(Vector3.zero), 20);
            return b.Build("BH girder hanger");
        }

        // Frame: the shelf's underside in the middle; the pipes stand in one row along x, their mouths to both sides, their tops
        // in the waves of an organ front, none under `height`.
        public const float PipeR = .13f, PipePitch = .3f;

        public static Mesh OrganCase(float length, float height)
        {
            var b = new Builder();
            const float shelf = .3f, wide = .34f;
            b.Box(Wood, V(length, shelf, wide), M(V(0f, shelf * .5f, 0f)));
            b.Box(Trim, V(length + .04f, .05f, wide + .05f), M(V(0f, shelf - .05f, 0f)));
            int n = Mathf.Max(1, Mathf.FloorToInt((length - .1f) / PipePitch));
            for (int i = 0; i < n; i++)
            {
                float x = (i - (n - 1) * .5f) * PipePitch, u = n > 1 ? i / (float)(n - 1) : 0f;
                float top = height + .15f + 1.1f * Mathf.Abs(Mathf.Sin(u * Mathf.PI * 3f)), foot = shelf + .55f;
                b.Lathe(Trim, P(0f, top - .1f, PipeR * .8f, top - .1f, PipeR * .86f, top, PipeR, top, PipeR, foot, PipeR * .35f, shelf, 0f, shelf),
                        M(V(x, 0f, 0f)), 14);
                b.Torus(Trim, PipeR + .005f, .02f, M(V(x, top - .3f, 0f)), 14, 4);
                foreach (float s in new[] { -1f, 1f })
                    b.Box(Wood, V(.13f, .07f, .03f), M(V(x, foot + .16f, s * PipeR)));
            }
            // the walnut rail that ties the pipes, behind their middles
            b.Box(Wood, V(length, .14f, .1f), M(V(0f, height * .62f, 0f)));
            return b.Build("BH organ case");
        }
    }
}
