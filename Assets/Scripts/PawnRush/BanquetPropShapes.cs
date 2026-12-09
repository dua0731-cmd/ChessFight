using System.Collections.Generic;
using UnityEngine;
using static ChessFight.PawnRush.BanquetChandelierShape;

namespace ChessFight.PawnRush
{
    // R1027: the grand banquet hall's new props as shapes, built in code the way its chandeliers are (BanquetChandelierShape's
    // Builder: lathes, rings, tubes and boxes; one mesh each, four submeshes, shared). Pictures only - the colliders are the
    // builder's plain boxes and cylinders. Each comes with the parts it is drawn in; GrandBanquetHallBuilder gives the grey
    // box's colours and GrandBanquetHallDressing the library's materials (BH_Gold, BH_Silver ...) by the same parts.
    //
    //   QueenCollar()       the gold standing collar round a queen's neck that a pawn takes hold of to ride the waltz
    //   Timpano(r, depth, height)  a royal kettledrum on its gilt stand: a silver kettle, its calfskin head, the gilt
    //                       hoop and tension rods, a velvet drum banner on the side that faces the dance floor
    //   TimpanistBody(), TimpanistArm()  the timpanist, a black chess figurine in a tailcoat, and his arm holding a mallet
    //                       (turned about the shoulder by BanquetTimpaniShow)
    //   Podium(w, h)        a walnut riser with a gilt edge (the timpanist stands on it)
    //   Screen(length, height, facing)  walnut panelling with gilt frames and a marble cap: the dais's screens and the
    //                       china cabinet that closes the gallery's east end
    //   Balustrade(length, height)  R1045: gilt turned balusters on a walnut plinth under a marble rail, walnut newels at
    //                       its ends: the rostrum's rails (the stage's front, where a queen sets a pawn down)
    public static class BanquetPropShapes
    {
        // The parts (submeshes) the props use.
        public const int Gold = 0, Skin = 1, Silver = 2, Velvet = 3;              // the collar (Gold, Silver gems), the timpani
        public const int FigureTrim = 0, FigureBody = 1, FigureWhite = 2, FigureWood = 3;   // the timpanist and his podium
        public const int PanelTrim = 0, PanelWood = 1, PanelCap = 2, PanelGlass = 3;       // the screens, the cabinet

        // The collar's collider is the builder's plain cylinder round the queen's axis on her shoulder plate.
        public const float CollarR = 1.05f, CollarH = .8f;
        // How far the timpanist's mallet head is from his shoulder (BanquetTimpaniShow aims it there).
        public const float ArmReach = 3.12f, MalletBall = .17f;
        // The timpanist's shoulders over his podium's top, and how far apart.
        public const float ShoulderY = 3.85f, ShoulderX = .8f;

        static readonly Dictionary<string, Mesh> made = new Dictionary<string, Mesh>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => made.Clear();

        static Mesh Shared(string key, System.Func<Mesh> build)
        {
            if (made.TryGetValue(key, out var mesh) && mesh != null) return mesh;
            return made[key] = build();
        }

        // ------------------------------------------------------------------ the queen's collar

        // Frame: the middle of the shoulder plate, y up. A band 0.8 m high round her neck, waisted, its lip turned out and
        // beaded, a bead round its foot, eight cabochons round its middle.
        public static Mesh QueenCollar() => Shared("collar", () =>
        {
            var b = new Builder();
            // inside up, over the lip, down the outside
            b.Lathe(Gold, P(.93f, .02f, .93f, .78f, 1.2f, .82f, 1.16f, .74f, 1.06f, .62f, 1.02f, .4f, 1.05f, .16f, 1.12f, .06f, 1.12f, 0f),
                    M(Vector3.zero), 48);
            b.Torus(Gold, 1.18f, .045f, M(V(0f, .8f, 0f)), 48, 6);
            b.Torus(Gold, 1.11f, .05f, M(V(0f, .05f, 0f)), 48, 6);
            for (int i = 0; i < 8; i++)
            {
                var d = Dir(i * 45f + 22.5f);
                // a cabochon standing out of the band (its axis the radius)
                b.Lathe(Silver, P(0f, .07f, .06f, .055f, .085f, 0f, .07f, -.03f, 0f, -.03f),
                        M(d * 1.02f + V(0f, .4f, 0f), Quaternion.FromToRotation(Vector3.up, d)), 12);
                b.Torus(Gold, .095f, .018f, M(d * 1.02f + V(0f, .4f, 0f), Quaternion.FromToRotation(Vector3.up, d)), 14, 4);
            }
            return b.Build("BH queen collar");
        });

        // ------------------------------------------------------------------ the timpani

        // Frame: the middle of the head's top (y 0), the stand's feet at y -height. `r` is the head's radius; the kettle
        // goes `depth` down under it. The banner hangs on the +x side.
        public static Mesh Timpano(float r, float depth, float height) => Shared("timpano " + r.ToString("0.00") + " " + depth.ToString("0.00") + " " + height.ToString("0.00"), () =>
        {
            var b = new Builder();
            float rim = r + .12f;
            // the calfskin head, a hair over the collider's top
            b.Lathe(Skin, P(0f, .012f, r, .012f), M(Vector3.zero), 64);
            // the counter hoop over its edge (its inside down to the head), and the kettle's rolled rim under it
            b.Lathe(Gold, P(r - .04f, .012f, r - .04f, .1f, rim + .02f, .1f, rim + .02f, -.06f, r - .02f, -.06f), M(Vector3.zero), 64);
            b.Torus(Gold, rim + .02f, .04f, M(V(0f, -.06f, 0f)), 64, 6);
            // the kettle: a deep bowl, its sides straight down from the rim and rounding to the bottom (a quarter of an
            // ellipse, top to bottom on the outside)
            var bowl = new List<float>();
            const int steps = 14;
            for (int i = 0; i <= steps; i++)
            {
                float a = Mathf.PI * .5f * i / steps;
                bowl.Add((rim - .02f) * Mathf.Cos(a));
                bowl.Add(-.08f - depth * Mathf.Sin(a));
            }
            b.Lathe(Silver, P(bowl.ToArray()), M(Vector3.zero), 48);
            // a band round the kettle a third of the way down, and the boss under it
            float bandY = -.08f - depth * .32f, bandR = (rim - .02f) * Mathf.Sqrt(1f - .32f * .32f);
            b.Torus(Gold, bandR + .015f, .035f, M(V(0f, bandY, 0f)), 48, 5);
            b.Lathe(Gold, P(0f, -.02f - depth, .42f, -.05f - depth, .38f, -.22f - depth, .16f, -.3f - depth, 0f, -.3f - depth), M(Vector3.zero), 24);
            // eight tension rods from the hoop down the kettle, each with its key
            for (int i = 0; i < 8; i++)
            {
                var d = Dir(i * 45f);
                b.Tube(Gold, new[] { d * (rim + .1f) + V(0f, .06f, 0f), d * (rim + .1f) + V(0f, -.25f, 0f), d * (bandR + .07f) + V(0f, bandY, 0f) }, .03f, 6);
                b.Box(Gold, V(.07f, .07f, .3f), M(d * (rim + .1f) + V(0f, .14f, 0f), Quaternion.LookRotation(Vector3.Cross(d, Vector3.up))));
            }
            // the stand: three gilt legs from under the kettle out to the floor, a ring tying them, a ball foot each
            float top = -.25f - depth, floor = -height;
            for (int i = 0; i < 3; i++)
            {
                var d = Dir(i * 120f + 30f);
                Vector3 from = d * .34f + V(0f, top, 0f), to = d * (r * .82f) + V(0f, floor + .14f, 0f);
                b.Tube(Gold, new[] { from, Vector3.Lerp(from, to, .5f) + d * .08f, to }, .075f, 8);
                b.Lathe(Gold, P(0f, .16f, .11f, .12f, .14f, 0f, .11f, -.12f, 0f, -.14f), M(to), 12);
            }
            float tieY = Mathf.Lerp(top, floor, .55f);
            b.Torus(Gold, Mathf.Lerp(.34f, r * .82f, .55f) + .05f, .04f, M(V(0f, tieY, 0f)), 36, 5);
            // the drum banner on the +x side: velvet, a gilt border and fringe, a gilt ring in the middle
            float bw = Mathf.Min(1.7f, r * 1.05f), bh = 1.3f, bx = rim + .16f, btop = -.12f;
            var turn = Quaternion.LookRotation(Vector3.right);
            b.Box(Velvet, V(bw, bh, .04f), M(V(bx, btop - bh * .5f, 0f), turn));
            b.Box(Gold, V(bw + .06f, .07f, .06f), M(V(bx + .01f, btop - .03f, 0f), turn));
            b.Box(Gold, V(bw + .06f, .09f, .06f), M(V(bx + .01f, btop - bh, 0f), turn));
            foreach (float s in new[] { -1f, 1f })
                b.Box(Gold, V(.06f, bh, .05f), M(V(bx + .01f, btop - bh * .5f, s * bw * .5f), turn));
            for (int i = 0; i < 11; i++)
            {
                float z = Mathf.Lerp(-bw * .5f + .06f, bw * .5f - .06f, i / 10f);
                b.Tube(Gold, new[] { V(bx + .02f, btop - bh - .04f, z), V(bx + .02f, btop - bh - .2f, z) }, .018f, 4);
            }
            b.Torus(Gold, .22f, .035f, M(V(bx + .03f, btop - bh * .5f, 0f), Quaternion.Euler(0f, 0f, 90f)), 24, 5);
            b.Lathe(Gold, P(0f, .05f, .12f, .03f, .12f, 0f), M(V(bx + .03f, btop - bh * .5f, 0f), Quaternion.Euler(0f, 0f, -90f)), 16);
            return b.Build("BH timpano");
        });

        // A ring that runs out across a head as it is struck (BanquetTimpaniShow scales it): radius 1, flat.
        public static Mesh StrikeRing() => Shared("strike ring", () =>
        {
            var b = new Builder();
            b.Torus(Gold, 1f, .025f, M(Vector3.zero, Quaternion.identity, V(1f, .4f, 1f)), 48, 4);
            return b.Build("BH timpano strike ring");
        });

        // ------------------------------------------------------------------ the timpanist

        // Frame: his podium's top under his middle, facing +z. A black chess figurine in a tailcoat - a turned body widening
        // to a skirted coat and a plinth, a white shirt front and bow tie, gilt buttons and collar, a round head - without
        // his arms (TimpanistArm, at (+-ShoulderX, ShoulderY, 0)).
        public static Mesh TimpanistBody() => Shared("timpanist", () =>
        {
            var b = new Builder();
            // the body, top to bottom on the outside
            b.Lathe(FigureBody, P(0f, 4.24f, .32f, 4.2f, .6f, 4.06f, .78f, 3.82f, .8f, 3.3f, .84f, 2.5f, .95f, 1.4f, 1.06f, .86f, 1.12f, .76f,
                                  1.14f, .6f, 1.05f, .5f, 1.2f, .36f, 1.2f, 0f), M(Vector3.zero), 40);
            // the head, and the gilt collar it sits in
            var head = new List<float>();
            for (int i = 0; i <= 12; i++)
            {
                float a = Mathf.PI * i / 12f;
                head.Add(.62f * Mathf.Sin(a));
                head.Add(4.82f + .62f * Mathf.Cos(a));
            }
            b.Lathe(FigureBody, P(head.ToArray()), M(Vector3.zero), 32);
            b.Lathe(FigureTrim, P(.3f, 4.34f, .5f, 4.3f, .56f, 4.2f, .34f, 4.12f), M(Vector3.zero), 32);
            // the shirt front and the bow tie, the coat's buttons
            b.Box(FigureWhite, V(.62f, 1.1f, .1f), M(V(0f, 3.55f, .74f), Quaternion.Euler(-4f, 0f, 0f)));
            foreach (float s in new[] { -1f, 1f })
                b.Lathe(FigureWhite, P(0f, .14f, .16f, 0f, 0f, -.14f), M(V(s * .17f, 4.04f, .66f), Quaternion.Euler(0f, 0f, s * 90f)), 10);
            b.Lathe(FigureWhite, P(0f, .07f, .07f, 0f, 0f, -.07f), M(V(0f, 4.04f, .7f)), 10);
            for (int i = 0; i < 3; i++)
                b.Lathe(FigureTrim, P(0f, .06f, .07f, 0f, 0f, -.06f), M(V(0f, 2.9f - .42f * i, .83f + .02f * i), Quaternion.Euler(90f, 0f, 0f)), 10);
            // the coat's tails behind
            foreach (float s in new[] { -1f, 1f })
                b.Box(FigureBody, V(.34f, 1.6f, .1f), M(V(s * .22f, 1.75f, -.9f), Quaternion.Euler(-8f, s * 6f, 0f)));
            return b.Build("BH timpanist");
        });

        // Frame: the shoulder, the arm reaching along +z: the sleeve, the white glove, the mallet's stick and its felt
        // head (its middle ArmReach out).
        public static Mesh TimpanistArm() => Shared("timpanist arm", () =>
        {
            var b = new Builder();
            b.Lathe(FigureBody, P(0f, .26f, .24f, .18f, .26f, 0f), M(Vector3.zero), 16);
            b.Tube(FigureBody, new[] { V(0f, 0f, 0f), V(0f, 0f, .8f), V(0f, 0f, 1.5f) }, .17f, 12);
            b.Lathe(FigureWhite, P(0f, .22f, .18f, .12f, .2f, 0f, .16f, -.12f, 0f, -.2f), M(V(0f, 0f, 1.62f)), 14);
            b.Tube(FigureTrim, new[] { V(0f, 0f, 1.7f), V(0f, 0f, ArmReach - MalletBall) }, .045f, 8);
            var ball = new List<float>();
            for (int i = 0; i <= 8; i++)
            {
                float a = Mathf.PI * i / 8f;
                ball.Add(MalletBall * Mathf.Sin(a));
                ball.Add(MalletBall * Mathf.Cos(a));
            }
            b.Lathe(FigureWhite, P(ball.ToArray()), M(V(0f, 0f, ArmReach)), 14);
            return b.Build("BH timpanist arm");
        });

        // Frame: the middle of its top. Walnut, its top edge and foot gilt.
        public static Mesh Podium(float width, float height) => Shared("podium " + width.ToString("0.00") + " " + height.ToString("0.00"), () =>
        {
            var b = new Builder();
            b.Box(FigureWood, V(width, height - .1f, width), M(V(0f, -height * .5f - .05f, 0f)));
            b.Box(FigureTrim, V(width + .08f, .1f, width + .08f), M(V(0f, -.05f, 0f)));
            b.Box(FigureTrim, V(width + .1f, .14f, width + .1f), M(V(0f, -height + .07f, 0f)));
            foreach (var d in new[] { Vector3.forward, Vector3.back, Vector3.left, Vector3.right })
            {
                var side = Quaternion.LookRotation(d);
                b.Box(FigureTrim, V(width * .7f, .05f, .03f), M(d * (width * .5f + .015f) + V(0f, -height * .3f, 0f), side));
                b.Box(FigureTrim, V(width * .7f, .05f, .03f), M(d * (width * .5f + .015f) + V(0f, -height * .7f, 0f), side));
            }
            return b.Build("BH podium");
        });

        // ------------------------------------------------------------------ panelling

        // Walnut panelling `length` along +x, `height` up from y 0, `thick` deep (its face at z = +thick/2, the side seen):
        // a plinth, panels about 1.7 m wide between pilasters, each with a gilt frame, a gilt string course, a marble cap.
        // glass: the panels are a china cabinet's glazed doors - glass in the frames, a recess behind them (Recess deep,
        // shut at its ends, top and foot) with two gilt shelves, and plates standing on each shelf (in the cap's marble).
        const float Recess = .34f;

        public static Mesh Screen(float length, float height, float thick, bool glass) =>
            Shared("screen " + length.ToString("0.00") + " " + height.ToString("0.00") + " " + thick.ToString("0.00") + (glass ? " glass" : ""), () =>
        {
            var b = new Builder();
            float face = thick * .5f, cap = .14f, plinth = .3f;
            float y0 = plinth + .25f, y1 = height - cap - .4f;
            if (!glass) b.Box(PanelWood, V(length, height - cap, thick), M(V(0f, (height - cap) * .5f, 0f)));
            else
            {
                // the carcass behind the recess, its ends, its foot and its top in front
                const float recess = Recess;
                b.Box(PanelWood, V(length, height - cap, thick - recess), M(V(0f, (height - cap) * .5f, -recess * .5f)));
                foreach (float s in new[] { -1f, 1f })
                    b.Box(PanelWood, V(.1f, height - cap, recess), M(V(s * (length * .5f - .05f), (height - cap) * .5f, face - recess * .5f)));
                b.Box(PanelWood, V(length, y0, recess), M(V(0f, y0 * .5f, face - recess * .5f)));
                b.Box(PanelWood, V(length, height - cap - y1, recess), M(V(0f, (y1 + height - cap) * .5f, face - recess * .5f)));
            }
            b.Box(PanelCap, V(length + .08f, cap, thick + .1f), M(V(0f, height - cap * .5f, 0f)));
            b.Box(PanelWood, V(length + .02f, plinth, .06f), M(V(0f, plinth * .5f, face + .03f)));
            b.Box(PanelTrim, V(length, .05f, .04f), M(V(0f, plinth + .025f, face + .02f)));
            b.Box(PanelTrim, V(length, .06f, .04f), M(V(0f, height - cap - .12f, face + .02f)));
            int panels = Mathf.Max(1, Mathf.RoundToInt(length / 1.7f));
            float pitch = length / panels;
            for (int i = 0; i <= panels; i++)
            {
                float x = -length * .5f + pitch * i;
                x = Mathf.Clamp(x, -length * .5f + .09f, length * .5f - .09f);
                b.Box(PanelWood, V(.18f, height - cap - plinth - .2f, .08f), M(V(x, plinth + (height - cap - plinth - .2f) * .5f, face + .04f)));
                b.Box(PanelTrim, V(.22f, .08f, .1f), M(V(x, height - cap - .24f, face + .05f)));
            }
            for (int i = 0; i < panels; i++)
            {
                float x0 = -length * .5f + pitch * i + .28f, x1 = -length * .5f + pitch * (i + 1) - .28f;
                if (x1 - x0 < .3f || y1 - y0 < .3f) continue;
                float cx = (x0 + x1) * .5f, cy = (y0 + y1) * .5f, w = x1 - x0, h = y1 - y0;
                if (glass)
                {
                    // the glass across the whole bay (the pilasters stand in front of its joints)
                    float bay = -length * .5f + pitch * (i + .5f);
                    b.Box(PanelGlass, V(pitch - .02f, h, .02f), M(V(bay, cy, face - .012f)));
                    for (int s = 0; s <= 2; s++)
                    {
                        float shelf = y0 + h * s / 3f;
                        if (s > 0) b.Box(PanelTrim, V(pitch - .04f, .04f, Recess - .04f), M(V(bay, shelf, face - Recess * .5f)));
                        // three plates standing on it against the back, leaning a little
                        for (int k = -1; k <= 1; k++)
                            b.Lathe(PanelCap, P(0f, .01f, .15f, .01f, .17f, 0f, .15f, -.01f, 0f, -.01f),
                                    M(V(cx + k * w * .3f, shelf + .2f, face - Recess + .07f), Quaternion.Euler(78f, 0f, 0f)), 20);
                    }
                }
                b.Box(PanelTrim, V(w, .045f, .03f), M(V(cx, y0, face + .015f)));
                b.Box(PanelTrim, V(w, .045f, .03f), M(V(cx, y1, face + .015f)));
                b.Box(PanelTrim, V(.045f, h, .03f), M(V(x0, cy, face + .015f)));
                b.Box(PanelTrim, V(.045f, h, .03f), M(V(x1, cy, face + .015f)));
            }
            return b.Build("BH screen");
        });

        // ------------------------------------------------------------------ balustrade

        // R1045: a balustrade `length` along +x (its middle at x 0), `height` up from y 0, 0.24 m thick at its rail: a walnut
        // plinth, gilt turned balusters about 0.3 m apart under a gilt string, a marble rail, a walnut newel at each end with
        // a gilt cap. Pictures only: the rail's collider is the builder's plain box.
        public static Mesh Balustrade(float length, float height) => Shared("balustrade " + length.ToString("0.00") + " " + height.ToString("0.00"), () =>
        {
            var b = new Builder();
            const float plinth = .14f, rail = .1f, newel = .26f;
            float span = Mathf.Max(.1f, length - newel * 2f), under = height - rail - .06f;
            b.Box(PanelWood, V(length, plinth, .2f), M(V(0f, plinth * .5f, 0f)));
            b.Box(PanelCap, V(length + .04f, rail, .24f), M(V(0f, height - rail * .5f, 0f)));
            b.Box(PanelTrim, V(span, .05f, .14f), M(V(0f, under + .025f, 0f)));
            // the balusters, turned: a square-ish cap, a neck, a vase, a foot (the profile top to bottom, radius then height)
            float h = under - plinth;
            int n = Mathf.Max(1, Mathf.RoundToInt(span / .3f));
            float pitch = span / n;
            var turned = P(0f, h, .05f, h, .05f, h - .05f, .03f, h - .08f, .035f, h * .72f, .07f, h * .38f, .045f, h * .16f,
                           .06f, h * .1f, .06f, 0f, 0f, 0f);
            for (int i = 0; i < n; i++)
                b.Lathe(PanelTrim, turned, M(V(-span * .5f + pitch * (i + .5f), plinth, 0f)), 10);
            foreach (float s in new[] { -1f, 1f })
            {
                float x = s * (length * .5f - newel * .5f);
                b.Box(PanelWood, V(newel, height + .06f, newel), M(V(x, (height + .06f) * .5f, 0f)));
                b.Box(PanelTrim, V(newel + .05f, .06f, newel + .05f), M(V(x, height + .09f, 0f)));
                b.Lathe(PanelTrim, P(0f, .16f, .05f, .14f, .07f, .07f, .04f, 0f, 0f, 0f), M(V(x, height + .12f, 0f)), 10);
            }
            return b.Build("BH balustrade");
        });
    }
}
