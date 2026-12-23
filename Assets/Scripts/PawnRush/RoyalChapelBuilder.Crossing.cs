using System.Collections.Generic;
using UnityEngine;
using RC = ChessFight.Network.RoyalChapelRules;
using Solid = ChessFight.PawnRush.YardKit.Solid;

namespace ChessFight.PawnRush
{
    // ⑥ The censers over the crossing (R1131 v4, 12-23), in the frame of the way over (x to its right, z along it, heights the
    // section's): two lines of three great gilded censers (ChapelCenser, kinematic bodies: a round plate a pawn stands on over
    // a bowl of coals, its stays, its long chain), and the beams and wheels they hang from.
    public static partial class RoyalChapelBuilder
    {
        static void Crossing(CourseBuilder b, ChapelRound round)
        {
            var way = Framed(b, Names.Bridge, RC.BridgeFrame);
            for (int line = 0; line < RC.LineCount; line++)
                for (int i = 0; i < RC.CenserCount; i++) Censer(way, round, line, i);
            // A beam across the way over each pair, hung from the vault; the wheels the chains go over.
            var look = new ChapelMason(way.parent, "RC censer beams");
            for (int i = 0; i < RC.CenserCount; i++)
            {
                float y = F(RC.PivotY(i)), z = F(RC.CenserMid(i));
                look.Box(ChapelLook.Wood, V(-4.2f, y + .55f, z - .3f), V(4.2f, y + 1.15f, z + .3f));
                look.Box(ChapelLook.Gold, V(-4.26f, y + .5f, z - .34f), V(-3.9f, y + 1.2f, z + .34f));
                look.Box(ChapelLook.Gold, V(3.9f, y + .5f, z - .34f), V(4.26f, y + 1.2f, z + .34f));
                foreach (float x in RC.LineD)
                {
                    look.Lathe(ChapelLook.Gold, V(F(x) - .14f, y + .1f, z), Vector3.right, 20, new Vector2(0f, 0f), new Vector2(.5f, 0f), new Vector2(.5f, 0f), new Vector2(.5f, .06f), new Vector2(.38f, .14f), new Vector2(.5f, .22f), new Vector2(.5f, .28f), new Vector2(.5f, .28f), new Vector2(0f, .28f));
                    foreach (int s in new[] { -1, 1 }) look.Box(ChapelLook.Wood, V(F(x) + s * .22f - .05f, y - .1f, z - .14f), V(F(x) + s * .22f + .05f, y + .6f, z + .14f));
                }
                foreach (int s in new[] { -1, 1 }) look.Rod(ChapelLook.Gold, V(s * 3.4f, y + 1.1f, z), V(s * 3.4f, F(RC.ShellTop), z), .07f);
            }
            look.Raise();
        }

        static void Censer(CourseBuilder way, ChapelRound round, int line, int i)
        {
            float r = F(RC.PlateR), deep = F(RC.PlateDeep);
            var body = Body(way.parent, Names.Censer(line, i));
            body.transform.localPosition = V(F(RC.LineD[line]), F(RC.CenserLow(i)), F(RC.CenserMid(i)));
            Walkable(Unseen(YardKit.Cylinder(body.transform, Names.Censer(line, i) + " plate", V(0f, -deep * .5f, 0f), Vector3.up, 2f * r, deep, Grey, Solid.NoClimb)));
            var look = new ChapelMason(body.transform, Names.Censer(line, i) + " look");
            // The plate: pale marble with a velvet ring, a gilded rim; the bowl under it with its pierced band and coals.
            look.Lathe(ChapelLook.Marble, Vector3.zero, Vector3.up, 28, new Vector2(r - .1f, -.05f), new Vector2(r - .1f, .005f), new Vector2(r - .1f, .005f), new Vector2(0f, .005f));
            look.Lathe(ChapelLook.Velvet, Vector3.zero, Vector3.up, 28, new Vector2(r * .74f, .012f), new Vector2(r * .56f, .012f));
            look.Lathe(ChapelLook.Gold, Vector3.zero, Vector3.up, 28, new Vector2(r * .6f, -deep - .3f), new Vector2(r * .97f, -deep * .8f), new Vector2(r * 1.02f, -.22f), new Vector2(r * 1.02f, -.22f), new Vector2(r + .06f, -.2f), new Vector2(r + .06f, .01f),
                       new Vector2(r + .06f, .01f), new Vector2(r - .12f, .01f));
            look.Lathe(ChapelLook.Coals, V(0f, -deep - .42f, 0f), Vector3.up, 20, new Vector2(r * .42f, 0f), new Vector2(r * .66f, .14f), new Vector2(r * .56f, .24f));
            look.Lathe(ChapelLook.Gold, V(0f, -deep - 1.15f, 0f), Vector3.up, 20, new Vector2(0f, 0f), new Vector2(.09f, .06f), new Vector2(.05f, .2f), new Vector2(.24f, .4f), new Vector2(r * .5f, .72f), new Vector2(r * .5f, .72f), new Vector2(r * .4f, .8f));
            for (int k = 0; k < 8; k++)
            {
                float a = (k + .5f) * 45f;
                look.Box(ChapelLook.Gold, Quaternion.Euler(0f, a, 0f) * V(0f, -deep - .31f, r * .6f), V(.12f, .28f, .06f), Quaternion.Euler(0f, a, 0f));
            }
            look.Ball(ChapelLook.Gold, V(0f, ChapelCenser.Hub, 0f), .2f);
            var stays = new Transform[4];
            var rims = new Vector3[4];
            for (int k = 0; k < stays.Length; k++)
            {
                // Either side of the way on, never across it.
                rims[k] = Quaternion.Euler(0f, new[] { 62f, 118f, 242f, 298f }[k], 0f) * V(0f, 0f, r + .02f);
                stays[k] = Rod(body.transform, Names.Censer(line, i) + " stay " + k, .035f);
                look.Ball(ChapelLook.Gold, rims[k], .08f, 8);
            }
            look.Raise();
            var chain = Rod(body.transform, Names.Censer(line, i) + " chain", .055f);
            body.gameObject.AddComponent<ChapelCenser>().Configure(round, line, i, chain, stays, rims);
        }

        // A thin gilded rod a metre long up its own y, stretched by who holds it.
        static Transform Rod(Transform parent, string name, float r)
        {
            var root = new GameObject(name).transform;
            root.SetParent(parent, false);
            var look = new ChapelMason(root, name + " look");
            look.Lathe(ChapelLook.Gold, Vector3.zero, Vector3.up, 8, new Vector2(r, 0f), new Vector2(r, 1f));
            look.Raise();
            return root;
        }
    }
}
