using System.Collections.Generic;
using UnityEngine;
using RC = ChessFight.Network.RoyalChapelRules;
using Solid = ChessFight.PawnRush.YardKit.Solid;

namespace ChessFight.PawnRush
{
    // ⑥ The censers over the crossing (R1131 v4, 12-23; v5, 12-24: Newton's cradle), in the frame of the way over (x to its right, z
    // along it, heights the section's): seven great thuribles in a row (ChapelCenser, kinematic bodies: a round plate a pawn stands
    // on; what is seen is a round silver bowl on a gilded foot, embers behind its pierced band and under the grille one stands round, the
    // lid with its crown drawn up the stays to one ring, a chain of links), the beam they hang from, and what tells of the
    // blows (ChapelCradle): a ring on every plate, red or green, a flash at each end, smoke behind the two that swing.
    public static partial class RoyalChapelBuilder
    {
        static void Crossing(CourseBuilder b, ChapelRound round)
        {
            var way = Framed(b, Names.Bridge, RC.BridgeFrame);
            var rims = new Renderer[RC.CenserCount];
            for (int i = 0; i < rims.Length; i++) rims[i] = Censer(way, round, i);
            // One long beam over the row, hung from the vault, a gilded wheel for every chain.
            var look = new ChapelMason(way.parent, "RC censer beam");
            int last = RC.CenserCount - 1;
            float z0 = F(RC.CenserMid(0)) - .9f, z1 = F(RC.CenserMid(last)) + 1f, y0 = F(RC.PivotY(0)), y1 = F(RC.PivotY(last)), slope = (y1 - y0) / F(RC.CenserMid(last) - RC.CenserMid(0));
            float High(float z) => y0 + (z - F(RC.CenserMid(0))) * slope;
            var turn = Quaternion.Euler(-Mathf.Atan(slope) * Mathf.Rad2Deg, 0f, 0f);
            float mid = (z0 + z1) * .5f, run = z1 - z0;
            look.Box(ChapelLook.Wood, V(0f, High(mid) + .85f, mid), V(.6f, .6f, run), turn);
            foreach (int s in new[] { -1, 1 }) look.Box(ChapelLook.Gold, V(s * .31f, High(mid) + .85f, mid), V(.04f, .1f, run), turn);
            foreach (float z in new[] { z0 + .15f, z1 - .15f }) look.Box(ChapelLook.Gold, V(0f, High(z) + .85f, z), V(.7f, .7f, .3f), turn);
            for (int i = 0; i < RC.CenserCount; i++)
            {
                float y = F(RC.PivotY(i)), z = F(RC.CenserMid(i));
                look.Lathe(ChapelLook.Gold, V(-.14f, y + .06f, z), Vector3.right, 20, new Vector2(0f, 0f), new Vector2(.42f, 0f), new Vector2(.42f, 0f), new Vector2(.42f, .06f), new Vector2(.3f, .14f), new Vector2(.42f, .22f), new Vector2(.42f, .28f), new Vector2(.42f, .28f), new Vector2(0f, .28f));
                foreach (int s in new[] { -1, 1 }) look.Box(ChapelLook.Wood, V(s * .22f - .05f, y - .12f, z - .14f), V(s * .22f + .05f, y + .62f, z + .14f));
            }
            foreach (float z in new[] { z0 + 1.6f, mid, z1 - 1.6f })
            {
                look.Rod(ChapelLook.Gold, V(0f, High(z) + 1.1f, z), V(0f, F(RC.ShellTop), z), .08f);
                look.Ball(ChapelLook.Gold, V(0f, High(z) + 1.25f, z), .2f);
            }
            look.Raise();
            // Where each end strikes: a burst of light standing between the two bowls, over their plates and out to both sides.
            var stars = new Transform[2];
            for (int end = 0; end < 2; end++)
            {
                int near = end == 0 ? 0 : last - 1;
                stars[end] = Root(way, "Cue blow " + end, V(0f, F(RC.CenserLow(near) + RC.CenserLow(near + 1)) * .5f - .5f, F(RC.BlowAt(end))));
                var star = new ChapelMason(stars[end], "Cue blow " + end);
                star.Ball(ChapelLook.Flame, Vector3.zero, .34f);
                for (int k = 0; k < 16; k++)
                {
                    float far = k % 2 == 0 ? 2.5f : 1.7f;
                    star.Lathe(ChapelLook.Flame, Vector3.zero, Quaternion.Euler(0f, 0f, k * 22.5f) * Vector3.up, 6, new Vector2(.17f, 0f), new Vector2(0f, far));
                }
                star.Raise();
                stars[end].gameObject.SetActive(false);
            }
            // Smoke behind the two that swing.
            var puffs = new Transform[2 * ChapelCradle.PuffsEach];
            for (int i = 0; i < puffs.Length; i++)
            {
                puffs[i] = Root(way, "Cue smoke " + i, V(0f, F(RC.CenserLow0) + 5f, F(RC.CenserMid(i < ChapelCradle.PuffsEach ? 0 : last))));
                var puff = new ChapelMason(puffs[i], "Cue smoke " + i);
                puff.Ball(Foam, Vector3.zero, .5f, 14);
                puff.Raise();
            }
            way.parent.gameObject.AddComponent<ChapelCradle>().Configure(round, rims, stars, puffs);
        }

        // Censer i; returns the ring round its plate, out of sight until it has something to say.
        static Renderer Censer(CourseBuilder way, ChapelRound round, int i)
        {
            float r = F(RC.CenserR), plate = F(RC.PlateR), deep = F(RC.PlateDeep), low = -Mathf.Sqrt(r * r - plate * plate);
            string name = Names.Censer(i);
            var gold = ChapelLook.Gold;
            var body = Body(way.parent, name);
            body.transform.localPosition = V(0f, F(RC.CenserLow(i)), F(RC.CenserMid(i)));
            Walkable(Unseen(YardKit.Cylinder(body.transform, name + " plate", V(0f, -deep * .5f, 0f), Vector3.up, 2f * plate, deep, Grey, Solid.NoClimb)));
            // The lips over which one walks to the next plate: gilded, a boss under each where the bowls knock together.
            float lip = F(RC.LipHalf);
            Walkable(Unseen(YardKit.Box(body.transform, name + " plate lips", V(0f, -.15f, 0f), V(2f * lip, .3f, 2f * r), Grey, Solid.NoClimb)));
            var look = new ChapelMason(body.transform, name + " look");
            foreach (int s in new[] { -1, 1 })
            {
                look.Box(gold, V(-lip, -.2f, s > 0 ? plate * .8f : -r + .005f), V(lip, 0f, s > 0 ? r - .005f : -plate * .8f));
                foreach (float across in new[] { -.5f, 0f, .5f }) look.Lathe(gold, V(across, -.1f, s * (r - .02f)), V(0f, 0f, s), 12, new Vector2(.065f, 0f), new Vector2(0f, .03f));
            }
            // The bowl: a silver ball cut off level at the plate, on a gilded foot, hooped with gold.
            var ball = new List<Vector2>();
            for (int k = 1; k < 18; k++)
            {
                float a = Mathf.PI * k / 18f, y = low - r * Mathf.Cos(a);
                if (y > -.01f) break;
                ball.Add(new Vector2(r * Mathf.Sin(a), y));
            }
            ball.Add(new Vector2(plate, 0f));
            look.Lathe(ChapelLook.Tin, Vector3.zero, Vector3.up, 36, ball.ToArray());
            float foot = low - r * 1.3f, step = low - r * 1.22f;
            look.Lathe(gold, Vector3.zero, Vector3.up, 28, new Vector2(0f, foot), new Vector2(.7f, foot), new Vector2(.7f, foot), new Vector2(.7f, step), new Vector2(.7f, step), new Vector2(.6f, step), new Vector2(.32f, low - r * 1.1f), new Vector2(.36f, low - r * .96f));
            Hoop(look, gold, V(0f, -.06f, 0f), plate + .02f, .085f, 36);
            Hoop(look, gold, V(0f, low, 0f), r * .985f, .06f, 36);
            Hoop(look, gold, V(0f, low - r * .61f, 0f), r * .80f, .05f, 32);
            // Its pierced band: embers glow through sixteen holes and as many small ones, by turns over and under them.
            for (int k = 0; k < 16; k++)
                foreach (bool small in new[] { false, true })
                {
                    float across = (k + (small ? .5f : 0f)) * Mathf.PI / 8f, down = !small ? .34f : k % 2 == 0 ? .17f : .5f, q = small ? .075f : .15f;
                    var way0 = V(Mathf.Sin(across) * Mathf.Cos(down), -Mathf.Sin(down), Mathf.Cos(across) * Mathf.Cos(down));
                    look.Lathe(ChapelLook.Pit, V(0f, low, 0f) + way0 * r * .994f, way0, 14, new Vector2(q + .03f, .012f), new Vector2(0f, .02f));
                    look.Lathe(ChapelLook.Coals, V(0f, low, 0f) + way0 * r * .996f, way0, 14, new Vector2(q, .02f), new Vector2(0f, .03f));
                }
            // What is stood on: velvet round the fire, a grille over it.
            look.Lathe(ChapelLook.Iron, Vector3.zero, Vector3.up, 32, new Vector2(plate, -.02f), new Vector2(0f, -.02f));
            look.Lathe(ChapelLook.Velvet, Vector3.zero, Vector3.up, 32, new Vector2(plate * .97f, .008f), new Vector2(plate * .6f, .008f));
            look.Lathe(ChapelLook.Coals, Vector3.zero, Vector3.up, 28, new Vector2(plate * .52f, .004f), new Vector2(0f, .004f));
            Hoop(look, gold, V(0f, .008f, 0f), plate * .58f, .028f, 32);
            for (int k = -2; k <= 2; k++)
            {
                float at = k * plate * .2f, half = Mathf.Sqrt(plate * .52f * plate * .52f - at * at);
                look.Box(ChapelLook.Iron, V(at - .035f, .004f, -half), V(at + .035f, .03f, half));
                look.Box(ChapelLook.Iron, V(-half, .004f, at - .035f), V(half, .026f, at + .035f));
            }
            // The stays: either side of the way on, never across it.
            var stays = new Transform[4];
            var ends = new Vector3[4];
            for (int k = 0; k < stays.Length; k++)
            {
                ends[k] = Quaternion.Euler(0f, new[] { 62f, 118f, 242f, 298f }[k], 0f) * V(0f, 0f, plate + .02f);
                stays[k] = Rod(body.transform, name + " stay " + k, .04f);
                look.Ball(gold, ends[k], .1f, 8);
            }
            look.Raise();
            // The ring they meet in and, drawn up them over everybody's head, the lid: a silver dome with holes of its own, a crown on it.
            var top = new GameObject(name + " top").transform;
            top.SetParent(body.transform, false);
            top.localPosition = Vector3.up * ChapelCenser.Ring;
            var lid = new ChapelMason(top, name + " lid");
            var circle = new List<Vector3>();
            for (int k = 0; k < 20; k++) circle.Add(V(Mathf.Sin(k * Mathf.PI / 10f), Mathf.Cos(k * Mathf.PI / 10f), 0f) * .24f);
            lid.Tube(gold, circle, .065f, 8, true);
            var hat = Vector3.down * 1.62f;
            lid.Lathe(ChapelLook.Tin, hat, Vector3.up, 28, new Vector2(0f, 0f), new Vector2(.66f, 0f), new Vector2(.66f, 0f), new Vector2(.70f, .05f), new Vector2(.64f, .32f), new Vector2(.45f, .60f), new Vector2(.18f, .75f), new Vector2(.14f, .87f), new Vector2(0f, .9f));
            Hoop(lid, gold, hat + Vector3.up * .03f, .69f, .055f);
            for (int k = 0; k < 8; k++)
            {
                float a = (k + .5f) * Mathf.PI / 4f;
                var out0 = V(Mathf.Sin(a), .22f, Mathf.Cos(a)).normalized;
                lid.Lathe(ChapelLook.Coals, hat + V(Mathf.Sin(a) * .675f, .2f, Mathf.Cos(a) * .675f), out0, 12, new Vector2(.085f, 0f), new Vector2(0f, .012f));
            }
            lid.Crown(hat + Vector3.up * .84f, .26f);
            lid.Raise();
            body.gameObject.AddComponent<ChapelCenser>().Configure(round, i, Links(body.transform, name + " chain", F(RC.ChainLong) - ChapelCenser.Ring), top, stays, ends);
            return Told(body.transform, "Cue censer " + i, ChapelLook.CueRed, m => m.Lathe(ChapelLook.CueRed, Vector3.zero, Vector3.up, 36, new Vector2(plate + .125f, -.17f), new Vector2(plate + .125f, .045f), new Vector2(plate + .125f, .045f), new Vector2(plate - .2f, .045f)));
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

        // A chain `tall` long drawn a metre long up its own y (who holds it stretches it to its length): a rod with a link every so far, one
        // across the next.
        static Transform Links(Transform parent, string name, float tall)
        {
            var root = new GameObject(name).transform;
            root.SetParent(parent, false);
            var look = new ChapelMason(root, name + " look") { At = Matrix4x4.Scale(V(1f, 1f / tall, 1f)) };
            look.Lathe(ChapelLook.Gold, Vector3.zero, Vector3.up, 6, new Vector2(.045f, 0f), new Vector2(.045f, tall));
            const float every = .5f;
            int links = Mathf.FloorToInt((tall - .4f) / every);
            var line = new List<Vector3>();
            for (int i = 0; i < links; i++)
            {
                line.Clear();
                for (int k = 0; k < 12; k++)
                {
                    float a = k * Mathf.PI / 6f, side = Mathf.Sin(a) * .13f;
                    line.Add(V(i % 2 == 0 ? side : 0f, .45f + i * every + Mathf.Cos(a) * .19f, i % 2 == 0 ? 0f : side));
                }
                look.Tube(ChapelLook.Gold, line, .042f, 6, true);
            }
            look.Raise();
            return root;
        }
    }
}
