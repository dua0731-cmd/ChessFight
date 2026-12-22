using System.Collections.Generic;
using ChessFight.Game;
using ChessFight.Gameplay;
using UnityEngine;
using RC = ChessFight.Network.RoyalChapelRules;
using Solid = ChessFight.PawnRush.YardKit.Solid;

namespace ChessFight.PawnRush
{
    // ⑤ The bridge of light and the galleries at its ends (R1131 v3, 12-23): the west gallery along the nave's west wall, open
    // where the lattice begins; the lattice of lozenges across the nave - its frame a picture, a solid pane where the window's
    // light can ever fall (ChapelRose switches them) and nothing at all where it never does; the rose window on the east wall
    // with its wheel of shutters; the east gallery at the far end.
    public static partial class RoyalChapelBuilder
    {
        static Material sun;

        // The sun's light on the lattice and its rays.
        static Material Sun => See(ref sun, "M_ChapelSun", new Color(1f, .93f, .62f, .42f));

        static void WestGallery(CourseBuilder b)
        {
            float x0 = F(RC.NaveX0), x1 = F(RC.GalleryX1), z0 = F(RC.NaveZ0), y = F(RC.GalleryY), nave = F(RC.NaveY), rail = F(RC.RailThick);
            float south = F(RC.OrganZ - RC.PipeHalf), tower = south - F(RC.TowerWide), open = F(RC.WestOpenZ1);
            Slab(b, Names.WestGallery, x0, x1, z0, south, y);
            Block(b, "RC west gallery mass", x0, x1, nave, y - SlabDeep, z0, south);
            // The corner before the lattice's start line.
            RC.WestCorner(out double cx, out double cz);
            float px = F(cx), pz = F(cz);
            Prism(b, Names.WestGallery + " corner", new[] { new Vector2(x1, z0), new Vector2(px, z0), new Vector2(px, pz), new Vector2(x1, F(RC.LightZ0)) }, nave, true, y);
            Rail(b, "RC west gallery rail E", px - rail, px, z0, pz, y);
            Rail(b, "RC west gallery rail N", x1 - rail, x1, open + .1f, tower, y);
        }

        static void LightBridge(CourseBuilder b, ChapelRound round)
        {
            var root = Root(b, Names.Light, V(F(RC.LightX0), F(RC.GalleryY), F(RC.LightZ0)), F(RC.LightYaw));
            float pane = F(RC.PaneSize), half = F(RC.LightHalf), run = F(RC.LightLong), under = F(RC.PaneUnder), thick = F(RC.PaneThick);
            const float bar = .1f, deep = .16f;
            for (int i = 0; i <= RC.PaneRows; i++)
                Part(root, "RC lattice bar", V(-half + pane * i, -under - deep * .5f - .01f, run * .5f), V(bar, deep, run), Solid.None);
            for (int i = 0; i <= RC.PaneCols; i++)
                Part(root, "RC lattice bar", V(0f, -under - deep * .5f - .012f, pane * i), V(2f * half, deep, bar), Solid.None);
            var numbers = new List<int>();
            var solids = new List<Collider>();
            var looks = new List<Renderer>();
            for (int p = 0; p < RC.PaneCount; p++)
            {
                if (RC.KindOf(p) == RC.PaneKind.Dark) continue;
                var at = V(F(RC.PaneD(p % RC.PaneRows)), -under - thick * .5f, F(RC.PaneS(p / RC.PaneRows)));
                var solid = Unseen(Part(root, Names.Pane(p), at, V(pane, thick, pane), Solid.NoClimb));
                Walkable(solid);
                numbers.Add(p);
                solids.Add(solid.GetComponent<Collider>());
                looks.Add(YardKit.Box(root, "Cue light pane " + p, at + V(0f, .004f, 0f), V(pane - bar - .04f, thick, pane - bar - .04f), RoyalVaultLook.CueGold, Solid.None).GetComponent<Renderer>());
            }
            var beam = new GameObject("Cue sunbeam");
            beam.transform.SetParent(root, false);
            beam.AddComponent<MeshRenderer>().sharedMaterial = Sun;
            var patches = beam.AddComponent<MeshFilter>();
            var rays = new Transform[RC.Petals];
            for (int i = 0; i < rays.Length; i++) rays[i] = YardKit.Box(root, "Cue sunray " + i, Vector3.zero, Vector3.one * .05f, Sun, Solid.None).transform;
            Window(b, out var wheel, out var boards);
            var window = root.InverseTransformPoint(b.parent.TransformPoint(V(F(RC.WindowX), F(RC.WindowY), F(RC.WindowZ))));
            root.gameObject.AddComponent<ChapelRose>().Configure(round, numbers.ToArray(), solids.ToArray(), looks.ToArray(), wheel, boards, patches, rays, window);
        }

        // The window on the east wall, drawn lying on its own plan and stood up: its up (local y) goes into the wall, its z up,
        // its x north, so an angle goes from up towards north as RoyalChapelRules has it.
        static void Window(CourseBuilder b, out Transform wheel, out GameObject[] boards)
        {
            float eye = F(RC.EyeR), inn = F(RC.PetalIn), outer = F(RC.PetalOut);
            var root = Root(b, Names.Rose, V(F(RC.WindowX), F(RC.WindowY), F(RC.WindowZ)));
            root.localRotation = Quaternion.LookRotation(Vector3.up, Vector3.right);
            Shape(root, "Cue rose glass", ChapelMesh.Sector("Cue rose glass", inn - .1f, outer + .1f, 0f, 360f, -.08f, -.02f), Vector3.zero, Solid.None, RoyalVaultLook.CueGold);
            Shape(root, "Cue rose eye", ChapelMesh.Sector("Cue rose eye", 0f, eye, 0f, 360f, -.08f, -.02f), Vector3.zero, Solid.None, RoyalVaultLook.CueGold);
            Shape(root, "RC rose rim", ChapelMesh.Sector("RC rose rim", outer, outer + .55f, 0f, 360f, -.3f, 0f), Vector3.zero, Solid.None);
            Shape(root, "RC rose eye rim", ChapelMesh.Sector("RC rose eye rim", eye, eye + .3f, 0f, 360f, -.5f, 0f), Vector3.zero, Solid.None);
            wheel = new GameObject(Names.Rose + " wheel").transform;
            wheel.SetParent(root, false);
            Shape(wheel, "RC shutter hub", ChapelMesh.Sector("RC shutter hub", eye + .3f, inn, 0f, 360f, -.42f, -.26f), Vector3.zero, Solid.None);
            Shape(wheel, "RC shutter ring", ChapelMesh.Sector("RC shutter ring", outer, outer + .3f, 0f, 360f, -.42f, -.3f), Vector3.zero, Solid.None);
            float step = 360f / RC.Petals;
            var board = ChapelMesh.Sector("RC shutter", inn, outer, -step * .5f, step * .5f, -.38f, -.28f);
            boards = new GameObject[RC.Petals];
            for (int k = 0; k < RC.Petals; k++)
            {
                boards[k] = Shape(wheel, "RC shutter " + k, board, Vector3.zero, Solid.None);
                boards[k].transform.localRotation = Quaternion.Euler(0f, step * k, 0f);
                // The wheel's spokes between its petals, and its teeth.
                var spoke = Quaternion.Euler(0f, step * (k + .5f), 0f);
                Part(wheel, "RC shutter spoke", spoke * V(0f, -.4f, (inn + outer) * .5f), V(.16f, .16f, outer - inn), Solid.None, spoke);
                foreach (float tooth in new[] { 0f, .5f })
                {
                    var turn = Quaternion.Euler(0f, step * (k + tooth + .25f), 0f);
                    Part(wheel, "RC shutter tooth", turn * V(0f, -.36f, outer + .42f), V(.5f, .12f, .3f), Solid.None, turn);
                }
            }
        }

        static void EastGallery(CourseBuilder b)
        {
            double[] x = new double[4], z = new double[4];
            RC.EastGallery(x, z);
            var plan = new Vector2[4];
            for (int i = 0; i < 4; i++) plan[i] = new Vector2(F(x[i]), F(z[i]));
            float y = F(RC.GalleryY);
            Prism(b, Names.EastGallery, plan, F(RC.NaveY), true, y);
            // Its west side, between the lattice and the bell bridge, and from the bell bridge to the wall.
            RailLine(b, "RC east gallery rail W", plan[0], plan[1], y, 1);
            RC.BridgeFrame.To(RC.BridgeHalf, 0, out double rx, out double rz);
            RailLine(b, "RC east gallery rail N", new Vector2(F(rx), F(rz)), plan[2], y, 1);
        }
    }
}
