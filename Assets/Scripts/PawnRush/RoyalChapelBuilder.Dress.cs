using System.Collections.Generic;
using UnityEngine;
using RC = ChessFight.Network.RoyalChapelRules;

namespace ChessFight.PawnRush
{
    // What the Royal Chapel looks like (R1131 v4, 12-23, the user: "맵의 전체적인 디자인도 예배당에 어울리도록 배경까지 전부
    // 세부적으로 기획하고 구현해봐"; the plan is the design record's part 14): the king's feast-day morning. Cream stone rises in one
    // sweep to a blue vault strewn with gold stars, every window glows by itself, and through the clear ones stand the morning sky
    // and the palace's towers.
    //   Wear     which material each of the builder's parts wears, by its name (one table, the first match).
    //   Dress... the architecture, room by room, drawn on the walls by the mason: pictures, no colliders, never further out than
    //            a pier's shafts. Suns, stars and crowns; no cross, no chandelier, no figure.
    // Strong gold light is the rose window's alone, and red, green and blinking gold are the cues': the look keeps off them.
    public static partial class RoyalChapelBuilder
    {
        static void Dress(CourseBuilder b, ChapelRound round)
        {
            Wear(b.parent);
            DressBaptistery(b.parent);
            DressLoft(b.parent);
            DressNave(b.parent);
            DressOrgan(b.parent);
            DressCrossing(b.parent);
            DressAltar(b.parent);
        }

        // ------------------------------------------------------------------ which part wears what

        static KeyValuePair<string, System.Func<Material>> W(string name, System.Func<Material> wears) => new KeyValuePair<string, System.Func<Material>>(name, wears);

        static Vector3 CrossingMiddle => V(F(RC.BelfryX0 + RC.BelfryX1) * .5f, 0f, F(RC.NaveZ1 + RC.WallThick + RC.BelfryZ1) * .5f);

        // By how a part's name begins; the first that fits.
        static readonly KeyValuePair<string, System.Func<Material>>[] Wears =
        {
            // The baptistery.
            W("RC pool floor", () => ChapelLook.Blue), W("RC font rim", () => ChapelLook.Marble), W("RC stair step", () => ChapelLook.Marble),
            W("RC dish candle", () => ChapelLook.Candle), W("RC dish lotus", () => ChapelLook.Gold), W("RC dish ", () => ChapelLook.Marble),
            W("RC basin lip", () => ChapelLook.Gold), W("RC angel halo", () => ChapelLook.Gold), W("RC angel candle ring", () => ChapelLook.Gold), W("RC angel candle", () => ChapelLook.Candle),
            W("RC angel wing", () => ChapelLook.Paper), W("RC angel", () => ChapelLook.Marble),
            // The confessional screen.
            W("RC screen grille", () => ChapelLook.Gold), W("RC screen", () => ChapelLook.Wood), W("RC drum 0 grille", () => ChapelLook.Gold), W("RC drum 1 grille", () => ChapelLook.Gold), W("RC drum 2 grille", () => ChapelLook.Gold),
            // The wax chute.
            W("RC wax chute", () => ChapelLook.Wax), W("RC chute wall", () => ChapelLook.Marble), W("RC candle beam chain", () => ChapelLook.Gold), W("RC candle beam", () => ChapelLook.Wood),
            W("RC candle ", () => ChapelLook.Candle), W("RC wick plate", () => ChapelLook.Gold), W("RC wick", () => ChapelLook.Candle), W("RC pew", () => ChapelLook.Wood),
            // The organ.
            W("RC organ mass", () => ChapelLook.Wood), W("RC organ filler", () => ChapelLook.Wood), W("RC organ north end", () => ChapelLook.Wood), W("RC trumpet case", () => ChapelLook.Wood),
            W("RC organ rail", () => ChapelLook.Marble), W("RC organ ledge", () => ChapelLook.Floor), W("RC organ grille foot", () => ChapelLook.Wall),
            // The bridge of light and its window.
            W("RC lattice bar", () => ChapelLook.Iron), W("RC rose", () => ChapelLook.Marble), W("RC shutter spoke", () => ChapelLook.Gold), W("RC shutter tooth", () => ChapelLook.Gold),
            W("RC shutter hub", () => ChapelLook.Gold), W("RC shutter ring", () => ChapelLook.Gold), W("RC shutter", () => ChapelLook.WoodOwn),
            // The altar.
            W("RC altar tread", () => ChapelLook.Marble), W("RC altar steps", () => ChapelLook.Marble), W("RC candlestick plinth", () => ChapelLook.Marble), W("RC crown arch", () => ChapelLook.Marble),
            // Floors.
            W("RC nave floor", () => ChapelLook.NaveFloor), W("RC belfry floor", () => ChapelLook.Sun(CrossingMiddle, 9.4f)),
            W("RC roof", () => ChapelLook.Blue),
        };

        // By what a part's name says, where it begins with nothing above.
        static Material Worn(string name)
        {
            foreach (var pair in Wears)
                if (name.StartsWith(pair.Key)) return pair.Value();
            if (name.Contains("shell") || name.Contains("cushion")) return ChapelLook.Velvet;
            if (name.Contains("housing")) return ChapelLook.Wood;
            if (name.StartsWith("RC drum ")) return ChapelLook.WoodPale;
            if (name.EndsWith(" cap") || name.EndsWith(" plinth") || name.EndsWith(" baluster") || name.EndsWith(" foot") || name.Contains("rail")) return ChapelLook.Marble;
            if (name.Contains("wall") || name.Contains("mass") || name.Contains("entrance") || name.Contains("lintel") || name.Contains("gate")) return ChapelLook.Wall;
            return ChapelLook.Floor;   // what is left is walked on: the balconies, the loft, the galleries, the altar's foot
        }

        // Every part still in the builder's grey gets its material.
        static void Wear(Transform content)
        {
            foreach (var r in content.GetComponentsInChildren<Renderer>(true))
            {
                var m = r.sharedMaterial;
                if (m == null || m == Grey || m == Deep || m == RoyalVaultLook.Kit.floorChecker) r.sharedMaterial = Worn(r.name);
            }
        }

        // ------------------------------------------------------------------ the vocabulary

        static readonly Vector3 North = Vector3.forward, South = Vector3.back, East = Vector3.right, West = Vector3.left;

        // The viewer's right before a wall that faces `outward`.
        static Vector3 RightOf(Vector3 outward) => Vector3.Cross(Vector3.up, -outward);

        static Material ClearGlass(float wide, float tall) => ChapelLook.Sky;
        static Material Stained(float wide, float tall) => ChapelLook.Glass(wide, Mathf.Max(6f, tall), Mathf.Clamp(wide * 1.25f, 1.1f, 3.2f));

        // A band of royal blue panelling between two heights of a wall, a gold line on it, marble under it: `from` its left end.
        static void Dado(ChapelMason m, Vector3 from, float wide, float y0, float y1, Vector3 outward)
        {
            Vector3 right = RightOf(outward), up = Vector3.up;
            Vector3 mid = from + right * wide * .5f;
            mid.y = 0f;
            Vector3 Size(float tall, float deep) => new Vector3(Mathf.Abs(right.x) * wide + Mathf.Abs(outward.x) * deep, tall, Mathf.Abs(right.z) * wide + Mathf.Abs(outward.z) * deep);
            m.Box(ChapelLook.Blue, mid + up * (y0 + y1) * .5f, Size(y1 - y0, .06f), Quaternion.identity);
            m.Box(ChapelLook.Marble, mid + up * (y1 + .08f), Size(.16f, .16f), Quaternion.identity);
            m.Box(ChapelLook.Gold, mid + up * (y1 - .12f), Size(.05f, .09f), Quaternion.identity);
            m.Box(ChapelLook.Marble, mid + up * (y0 + .12f), Size(.24f, .14f), Quaternion.identity);
            int panels = Mathf.Max(1, Mathf.RoundToInt(wide / 1.6f));
            for (int i = 0; i < panels; i++)
            {
                // A small gilded star in every panel.
                var at = mid + right * wide * ((i + .5f) / panels - .5f) + up * ((y0 + y1) * .5f + .05f) + outward * .034f;
                Star(m, at, right, outward, .2f);
            }
        }

        static void Star(ChapelMason m, Vector3 at, Vector3 right, Vector3 outward, float r)
        {
            var line = new List<Vector2>();
            for (int k = 0; k < 10; k++)
            {
                float a = k * Mathf.PI / 5f, far = k % 2 == 0 ? r : r * .45f;
                line.Add(new Vector2(Mathf.Sin(a) * far, Mathf.Cos(a) * far));
            }
            m.Fill(ChapelLook.Gold, at, right, outward, line, .004f);
        }

        // The stone over a pointed opening, up to `high`, and beside it out to `edge`; seen from both sides.
        static void Spandrel(ChapelMason m, Vector3 o, Vector3 right, Vector3 outward, float half, float spring, float rise, float edge, float high, float thick)
        {
            var line = ChapelMason.Opening(half, spring, rise, 10);
            foreach (int s in new[] { -1, 1 })
            {
                Vector3 face = outward * s, r = right * s, at = o + face * thick * .5f;
                Vector3 Put(float x, float y) => at + r * x + Vector3.up * y;
                for (int i = 0; i + 1 < line.Count; i++)
                    if (line[i + 1].x - line[i].x > 1e-4f) m.Face(ChapelLook.Wall, Put(line[i].x, line[i].y), Put(line[i].x, high), Put(line[i + 1].x, high), Put(line[i + 1].x, line[i + 1].y));
                if (edge > half)
                {
                    m.Face(ChapelLook.Wall, Put(-edge, 0f), Put(-edge, high), Put(-half, high), Put(-half, 0f));
                    m.Face(ChapelLook.Wall, Put(half, 0f), Put(half, high), Put(edge, high), Put(edge, 0f));
                }
                m.Moulding(ChapelLook.Marble, at, r, face, line, .5f, .14f, false, -thick);
                m.Moulding(ChapelLook.Gold, at, r, face, ChapelMason.Opening(half + .5f, spring, rise + .5f, 10), .09f, .2f);
            }
        }

        // ------------------------------------------------------------------ ① the baptistery: water and sky

        static void DressBaptistery(Transform parent)
        {
            var m = new ChapelMason(parent, "RC dress baptistery");
            var middle = V(F(RC.FontX), 0f, F(RC.FontZ));
            float inn = F(RC.RoomIn), corner = F(RC.RoomCorner), rim = F(RC.RimY), spring = 18f;
            for (int i = 0; i < 8; i++)
            {
                m.At = Matrix4x4.TRS(middle, Quaternion.Euler(0f, 45f * i, 0f), Vector3.one);
                var wall = V(0f, 0f, inn);
                if (i == 0)
                {
                    // Over the door to the loft: a sun with a crown before it.
                    m.Glory(wall + Vector3.up * 14.4f, Vector3.right, South, 1.2f, 3.3f, 28);
                    m.Lathe(ChapelLook.Blue, wall + Vector3.up * 14.4f, South, 28, new Vector2(1.25f, 0f), new Vector2(1.25f, .16f), new Vector2(1.25f, .16f), new Vector2(0f, .2f));
                    m.Crown(wall + Vector3.up * 13.95f + South * .34f, .62f);
                }
                else if (i == 4)
                {
                    m.Window(wall + Vector3.up * 9f, Vector3.right, South, 3.3f, 8.4f, 3, ClearGlass);
                    // The entrance's frame.
                    float half = F(RC.EntryHalf), high = F(RC.EntryLintelY);
                    m.Box(ChapelLook.Marble, V(-half - .5f, high, inn - .16f), V(half + .5f, high + .5f, inn));
                    m.Box(ChapelLook.Gold, V(-half - .5f, high + .5f, inn - .22f), V(half + .5f, high + .6f, inn));
                }
                else m.Window(wall + Vector3.up * 5.9f, Vector3.right, South, 3.7f, 11.4f, 3, ClearGlass);
                if (i != 4)
                {
                    // Blue panelling between the rim and the windows' sills.
                    float x0 = -corner, x1 = corner, y0 = i == 0 ? 13f : i == 1 ? 4.2f : i == 2 ? 2.4f : rim, y1 = 4.9f;
                    if (i != 0) Dado(m, V(x0, 0f, inn), x1 - x0, y0, y1, South);
                }
                // The corner between this wall and the next.
                m.At = Matrix4x4.TRS(middle, Quaternion.Euler(0f, 45f * i + 22.5f, 0f), Vector3.one);
                m.Pier(V(0f, rim, inn / Mathf.Cos(22.5f * Mathf.Deg2Rad) - .12f), spring + .1f, .34f, South);
            }
            m.At = Matrix4x4.identity;
            m.Dome(middle + Vector3.up * spring, inn, 9.4f, 8, 2.4f);
            // The ring of light at the crown: the sky, and a gilded sun's rays round it.
            float crown = spring + 9.4f * ChapelMason.Arch(2.4f / inn);
            m.Lathe(ChapelLook.Sky, middle + Vector3.up * (crown + .3f), Vector3.down, 24, new Vector2(2.9f, 0f), new Vector2(0f, .001f));
            for (int k = 0; k < 16; k++)
            {
                var way = Quaternion.Euler(0f, k * 22.5f, 0f) * Vector3.forward;
                var side = new Vector3(way.z, 0f, -way.x);
                var c = middle + Vector3.up * (crown - .15f);
                m.Face(ChapelLook.Gold, c + way * 2.3f - side * .2f, c + way * 2.3f + side * .2f, c + way * (k % 2 == 0 ? 4.4f : 3.6f) - Vector3.up * .15f);
            }
            // A gold line round the pool's rim, and on the balcony's edges.
            var pool = new List<Vector3>();
            double gapA = System.Math.Asin(RC.EntryHalf / RC.WaterR) * RC.Rad;
            for (double a = 180 + gapA; a < 367; a += 5) pool.Add(OnPlan(P(a, RC.WaterR), F(RC.RimY)));
            m.Tube(ChapelLook.Gold, pool, .07f);
            m.Raise();
        }

        static Vector3 OnPlan(Vector2 p, float y) => new Vector3(p.x, y, p.y);

        // ------------------------------------------------------------------ ② the confessional: velvet and walnut

        static void DressLoft(Transform parent)
        {
            var m = new ChapelMason(parent, "RC dress loft");
            float half = F(RC.LoftHalf), z0 = F(RC.RoomZ1 + RC.WallThick), z1 = F(RC.NaveZ0), y = F(RC.LoftY), spring = y + 7.4f, mid = (z0 + z1) * .5f;
            m.Vault(V(0f, spring, mid), half, (z1 - z0) * .5f, 5f, .14f);
            foreach (int s in new[] { -1, 1 })
            {
                var outward = s < 0 ? East : West;
                foreach (float z in new[] { z0 + .02f, z1 - .1f }) m.Pier(V(s * half, y, z), spring + .1f, .3f, outward);
                // Small coloured windows in the side walls, velvet either side of each.
                foreach (float z in new[] { 37.6f, 42.8f })
                {
                    var at = V(s * half, y + 2f, z);
                    m.Window(at, RightOf(outward), outward, .85f, 4f, 1, Stained);
                    foreach (int k in new[] { -1, 1 })
                    {
                        Vector3 a = at + V(0f, 4.3f, k * 1.35f - .45f), c = at + V(0f, 4.3f, k * 1.35f + .45f);
                        m.Drape(ChapelLook.Velvet, a, c, y + .1f, outward, .09f, outward.x * k < 0f ? .9f : -.9f);
                        m.Rod(ChapelLook.Gold, a + outward * .12f, c + outward * .12f, .05f);
                    }
                }
            }
            // On the screen: a crown over the middle drum, velvet looped over each.
            float face = F(RC.ScreenZ - RC.ScreenThick / 2), top = y + F(RC.ScreenTall);
            m.Box(ChapelLook.Gold, V(-half, top - .02f, face - .12f), V(half, top + .14f, face + F(RC.ScreenThick) + .12f));
            m.Crown(V(0f, top + .15f, F(RC.ScreenZ)), .85f);
            for (int k = 0; k < RC.DrumCount; k++)
            {
                float x = F(RC.DrumX[k]);
                foreach (int s in new[] { -1, 1 })
                {
                    float w = s * F(RC.HousingOut);
                    m.Lathe(ChapelLook.Gold, V(x + w, y, face - .06f), Vector3.up, 10, new Vector2(.13f, 0f), new Vector2(.13f, .3f), new Vector2(.08f, .4f), new Vector2(.08f, 3.2f), new Vector2(.14f, 3.36f), new Vector2(.14f, 3.5f), new Vector2(0f, 3.62f));
                }
            }
            // The arch toward the nave, over the porch.
            Spandrel(m, V(0f, y - .2f, z1 + .06f), Vector3.right, South, half - .75f, spring - y - .4f, 5.4f, half, F(RC.ShellTop) - y, .3f);
            m.Raise();
        }

        // ------------------------------------------------------------------ ③⑤ the nave: the starry hall

        // The nave's bays along z, the last one round the rose window.
        static readonly float[] Bays = { 45.4f, 59.4f, 73.6f, 92f };
        const float NaveSpring = 16.4f, NaveRise = 12.6f;

        static void DressNave(Transform parent)
        {
            var m = new ChapelMason(parent, "RC dress nave");
            float x0 = F(RC.NaveX0), x1 = F(RC.NaveX1), z0 = F(RC.NaveZ0), z1 = F(RC.NaveZ1), nave = F(RC.NaveY), gallery = F(RC.GalleryY), half = (x1 - x0) * .5f, mid = (x0 + x1) * .5f;
            for (int i = 0; i + 1 < Bays.Length; i++) m.Vault(V(mid, NaveSpring, (Bays[i] + Bays[i + 1]) * .5f), half, (Bays[i + 1] - Bays[i]) * .5f, NaveRise, .24f);
            // The piers along both walls and in the corners.
            m.Pier(V(x0, gallery, Bays[0] + .3f), NaveSpring + .1f, .42f, East);
            m.Pier(V(x0, gallery, Bays[1]), NaveSpring + .1f, .42f, East);
            m.Pier(V(x0, F(RC.GrilleTop), Bays[2]), NaveSpring + .1f, .42f, East);
            m.Pier(V(x1, nave, Bays[1]), NaveSpring + .1f, .46f, West);
            m.Pier(V(x1, nave, Bays[2] - .35f), NaveSpring + .1f, .46f, West);
            // Windows: the sky in the west and the east, coloured glass in the south and the north.
            m.Window(V(x0, gallery + 2.1f, (Bays[0] + Bays[1]) * .5f), RightOf(East), East, 4.4f, 15.2f, 3, ClearGlass);
            m.Window(V(x0, F(RC.GrilleTop) + 1f, (Bays[1] + Bays[2]) * .5f), RightOf(East), East, 4.4f, 12.2f, 3, ClearGlass);
            m.Window(V(x1, 4.4f, (Bays[1] + Bays[2]) * .5f), RightOf(West), West, 4.6f, 20f, 3, ClearGlass);
            m.Window(V(x1, 9f, 55.3f), RightOf(West), West, 1.9f, 12.5f, 2, Stained);
            m.Window(V((x0 - F(RC.LoftHalf)) * .5f, gallery + 2.4f, z0), RightOf(North), North, 6.2f, 15.4f, 4, Stained);
            m.Window(V((x0 + F(RC.ArchX0)) * .5f + .6f, 3.4f, z1), RightOf(South), South, 6.4f, 21.5f, 4, Stained);
            // Panelling: along the west gallery, and round the floor.
            Dado(m, V(x0, 0f, F(RC.GalleryZ1)), F(RC.GalleryZ1) - z0, gallery, gallery + 1.5f, East);
            Dado(m, V(F(RC.OrganX), 0f, z1), F(RC.ArchX0) - F(RC.OrganX), nave, nave + 3.4f, South);
            Dado(m, V(F(RC.ArchX0), 0f, z1), x1 - F(RC.ArchX0), nave, nave + 3.4f, South);
            Dado(m, V(x1, 0f, z1), z1 - 51.5f, nave, nave + 3.4f, West);
            // The rose window's own frame: a ring of marble and gold, a small sun at each quarter.
            var rose = V(x1, F(RC.WindowY), F(RC.WindowZ));
            float outer = F(RC.PetalOut) + .55f;
            m.Moulding(ChapelLook.Gold, rose, RightOf(West), West, ChapelMason.Circle(Vector2.zero, outer, 56), .14f, .36f, true);
            // The arch into the crossing: pointed, within its square opening.
            float a0 = F(RC.ArchX0), a1 = F(RC.ArchX1), sill = gallery - 2.4f, aHalf = (a1 - a0) * .5f;
            Spandrel(m, V((a0 + a1) * .5f, sill, z1 + F(RC.WallThick) * .5f), Vector3.right, South, aHalf - .02f, 12.6f, 8.2f, aHalf - .02f, F(RC.ArchTop) - sill + .05f, F(RC.WallThick) + .04f);
            // The chute's side walls gilded along their tops; its beams tipped with gold.
            m.At = Matrix4x4.TRS(V(F(RC.ChuteX), 0f, F(RC.ChuteZ)), Quaternion.Euler(0f, F(RC.ChuteYaw), 0f), Vector3.one);
            float run = F(RC.ChuteRun), w = F(RC.ChuteHalf) + .15f, side = F(RC.ChuteSide), slope = F(RC.ChuteSlopeDegrees);
            foreach (int s in new[] { -1, 1 })
                m.Rod(ChapelLook.Gold, V(s * w, F(RC.LoftY) + side / Mathf.Cos(slope * Mathf.Deg2Rad) + .04f, 0f), V(s * w, nave + side / Mathf.Cos(slope * Mathf.Deg2Rad) + .04f, run), .11f);
            for (int k = 0; k < RC.BeamCount; k++)
                foreach (int s in new[] { -1, 1 })
                {
                    float z = F(RC.BeamOn[k]), y = F(RC.BeamY(k)), reach = F(RC.BeamReach);
                    m.Box(ChapelLook.Gold, V(s * reach - .1f, y - .05f, z - .25f), V(s * reach + .1f, y + .4f, z + .25f));
                }
            m.At = Matrix4x4.identity;
            m.Raise();
        }

        // ------------------------------------------------------------------ ④ the organ's front

        static void DressOrgan(Transform parent)
        {
            var m = new ChapelMason(parent, "RC dress organ");
            float wall = F(RC.NaveX0), z0 = Bays[2] + .7f, z1 = F(RC.NaveZ1) - .4f, mid = (z0 + z1) * .5f, foot = F(RC.LedgeY) + 2.7f, deep = 1.25f;
            var wood = ChapelLook.Wood;
            var gold = ChapelLook.Gold;
            // Behind the ledge, up to the case: walnut panels with a gilded star each.
            m.Box(wood, V(wall, F(RC.LedgeY), F(RC.OrganZ - RC.PipesHalf)), V(wall + .12f, foot, z1 + .4f));
            for (int k = 0; k < 5; k++) Star(m, V(wall + .12f, F(RC.LedgeY) + 1.45f, F(RC.OrganZ) + (k - 2) * 1.9f), RightOf(East), East, .34f);
            // The case's foot and its two towers.
            m.Box(wood, V(wall, foot, z0), V(wall + deep, foot + .9f, z1));
            m.Box(gold, V(wall, foot + .9f, z0 - .05f), V(wall + deep + .1f, foot + 1.04f, z1 + .05f));
            m.Box(gold, V(wall, foot - .08f, z0 - .02f), V(wall + deep + .05f, foot + .02f, z1 + .02f));
            float stand = foot + 1.04f;
            foreach (int s in new[] { -1, 1 })
            {
                float z = s < 0 ? z0 : z1 - 2.1f, high = foot + 13.5f;
                m.Box(wood, V(wall, stand, z), V(wall + .5f, high, z + 2.1f));
                foreach (float e in new[] { z, z + 1.92f }) m.Box(wood, V(wall + .5f, stand, e), V(wall + deep, high, e + .18f));
                m.Box(gold, V(wall, high, z - .1f), V(wall + deep + .12f, high + .2f, z + 2.2f));
                m.Box(wood, V(wall, high + .2f, z), V(wall + deep, high + .6f, z + 2.1f));
                m.Lathe(ChapelLook.Blue, V(wall + deep * .5f, high + .6f, z + 1.05f), Vector3.up, 8, new Vector2(1.05f, 0f), new Vector2(.62f, 1.1f), new Vector2(.12f, 3f), new Vector2(0f, 3.05f));
                m.Ball(gold, V(wall + deep * .5f, high + 3.75f, z + 1.05f), .22f);
                for (int k = 0; k < 3; k++) m.OrganPipe(V(wall + .86f, stand, z + .52f + .53f * k), 9.6f + (k == 1 ? 1.6f : 0f), .24f, East);
            }
            // The great pipes between them, rising to the middle.
            const int count = 15;
            float from = z0 + 2.5f, to = z1 - 2.5f;
            for (int i = 0; i < count; i++)
            {
                float u = (i + .5f) / count, up = 1f - Mathf.Abs(u * 2f - 1f);
                m.OrganPipe(V(wall + .62f, stand, Mathf.Lerp(from, to, u)), 7.6f + 8.2f * Mathf.Pow(up, .8f), .33f + .08f * up, East);
            }
            // A sun behind their heads, a crown over them.
            m.Glory(V(wall, 22.6f, mid), RightOf(East), East, 1.6f, 4.6f, 30);
            m.Crown(V(wall + .75f, 25.1f, mid), .95f);
            // Along the case the trumpets come out of: a cornice, and round each trumpet a gilded ring.
            float t0 = F(RC.GalleryZ1), t1 = F(RC.LedgeSouth), face = F(RC.TrumpetX0), top = F(RC.GrilleTop);
            m.Box(gold, V(face - .02f, top - .3f, t0), V(face + .12f, top - .12f, t1));
            m.Box(ChapelLook.Marble, V(wall, top, t0 - .05f), V(face + .2f, top + .18f, t1 + .05f));
            for (int k = 0; k < RC.TrumpetCount; k++)
            {
                var at = V(face, F(RC.TrumpetTop(k)) - .52f, F(RC.TrumpetZ(k)));
                m.Lathe(gold, at, East, 20, new Vector2(.2f, .12f), new Vector2(.5f, .1f), new Vector2(.6f, .02f), new Vector2(.6f, 0f));
                // Small pipes over each, as if it were blown by them.
                for (int i = 0; i < 3; i++) m.OrganPipe(V(face + .16f, F(RC.TrumpetTop(k)) + 1.75f, F(RC.TrumpetZ(k)) + (i - 1) * .36f), 2.3f + (i == 1 ? .6f : 0f) - k * .05f, .14f, East);
            }
            m.Box(wood, V(face, F(RC.LedgeY) + 1.6f, t0), V(face + .32f, F(RC.LedgeY) + 1.72f, t1));
            // The bellows in the pit under the trumpets: three ribbed boxes of velvet and wood.
            for (int k = 0; k < 3; k++)
            {
                float z = Mathf.Lerp(t0, t1, (k + .5f) / 3f), nave = F(RC.NaveY);
                for (int f = 0; f < 6; f++)
                {
                    float inset = f % 2 == 0 ? 0f : .22f;
                    m.Box(f % 2 == 0 ? wood : ChapelLook.VelvetDeep, V(-26.6f + inset, nave + .25f * f, z - 1.9f + inset), V(-22.4f - inset, nave + .25f * (f + 1), z + 1.9f - inset));
                }
            }
            m.Raise();
        }

        // ------------------------------------------------------------------ ⑥ the crossing: open to the sky

        static void DressCrossing(Transform parent)
        {
            var m = new ChapelMason(parent, "RC dress crossing");
            float x0 = F(RC.BelfryX0), x1 = F(RC.BelfryX1), z0 = F(RC.NaveZ1 + RC.WallThick), z1 = F(RC.BelfryZ1), deep = F(RC.DeepY), spring = 17f, rise = 12f;
            float mx = (x0 + x1) * .5f, mz = (z0 + z1) * .5f;
            m.Vault(V(mx, spring, mz), (x1 - x0) * .5f, (z1 - z0) * .5f, rise, .26f);
            foreach (int s in new[] { -1, 1 })
            {
                float x = s < 0 ? x0 : x1;
                var outward = s < 0 ? East : West;
                foreach (float z in new[] { z0 + .3f, z1 - .3f }) m.Pier(V(x, deep, z), spring + .1f, .5f, outward);
                // One great clear window a side, from under the ways to the vault: the sky, the palace.
                m.Window(V(x, -3.5f, mz), RightOf(outward), outward, 8f, 29f, 4, ClearGlass);
                Dado(m, V(x, 0f, s < 0 ? z1 : z0), z1 - z0, deep, deep + 3f, outward);
            }
            // The north wall beside the altar's arch, and the south wall west of the nave's.
            float ax1 = F(RC.AltarX + RC.AltarRoomHalf), ax0 = F(RC.AltarX - RC.AltarRoomHalf);
            m.Window(V((ax1 + x1) * .5f, -3.5f, z1), RightOf(South), South, 3.7f, 25f, 2, ClearGlass);
            m.Window(V((x0 + F(RC.ArchX0)) * .5f, -1f, z0), RightOf(North), North, 4.4f, 23f, 3, Stained);
            Spandrel(m, V(F(RC.AltarX), deep, z1 + F(RC.WallThick) * .5f), Vector3.right, South, F(RC.AltarRoomHalf) - .5f, spring - deep, 6.4f, F(RC.AltarRoomHalf), F(RC.ShellTop) - deep, F(RC.WallThick) + .04f);
            Dado(m, V(ax1, 0f, z1), x1 - ax1, deep, deep + 3f, South);
            m.Raise();
        }

        // ------------------------------------------------------------------ ⑦ the altar: the golden sun

        static void DressAltar(Transform parent)
        {
            var m = new ChapelMason(parent, "RC dress altar");
            float ax = F(RC.AltarX), half = F(RC.AltarRoomHalf), z0 = F(RC.BelfryZ1 + RC.WallThick), z1 = F(RC.ExitZ), spring = 18f, rise = 6f, mid = (z0 + z1) * .5f, exit = F(RC.ExitY), foot = F(RC.AltarY);
            foreach (float z in new[] { (z0 + mid) * .5f, (mid + z1) * .5f }) m.Vault(V(ax, spring, z), half, (mid - z0) * .5f, rise, .17f);
            foreach (int s in new[] { -1, 1 })
            {
                var outward = s < 0 ? East : West;
                float x = ax + s * half;
                foreach (float z in new[] { z0 + .2f, mid, z1 - .15f }) m.Pier(V(x, foot - 3f, z), spring + .1f, .36f, outward);
                foreach (float z in new[] { (z0 + mid) * .5f, (mid + z1) * .5f }) m.Window(V(x, foot + 2f, z), RightOf(outward), outward, 2.5f, 10.4f, 2, Stained);
            }
            // Over the gate: the great sun, a crown before it.
            float gate = F(RC.GateHalf), top = exit + F(RC.GateTall);
            var sun = V(ax, top + 1.7f, z1);
            m.Glory(sun, RightOf(South), South, 1.3f, 4.5f, 34, -112f, 112f);
            m.Lathe(ChapelLook.Blue, sun, South, 28, new Vector2(1.4f, 0f), new Vector2(1.4f, .2f), new Vector2(1.4f, .2f), new Vector2(0f, .26f));
            m.Crown(sun + V(0f, -.45f, -.6f), .72f);
            m.Box(ChapelLook.Gold, V(ax - gate - .45f, top, z1 - .2f), V(ax + gate + .45f, top + .4f, z1));
            foreach (int s in new[] { -1, 1 }) m.Box(ChapelLook.Marble, V(ax + s * (gate + .22f) - .22f, exit, z1 - .18f), V(ax + s * (gate + .22f) + .22f, top, z1));
            // The canopy: velvet hung from its lintel either side, a gold fringe, the crown on it.
            float az = F(RC.ArchZ), ah = F(RC.ArchHalf), at = exit + F(RC.ArchTall);
            m.Box(ChapelLook.Gold, V(ax - ah - .75f, at + .7f, az - .4f), V(ax + ah + .75f, at + .85f, az + .4f));
            m.Box(ChapelLook.Gold, V(ax - ah - .62f, at - .06f, az - .33f), V(ax + ah + .62f, at + .04f, az + .33f));
            m.Crown(V(ax, at + .85f, az), 1.25f);
            foreach (int s in new[] { -1, 1 })
            {
                Vector3 a = V(ax + s * ah - (s > 0 ? 1.7f : 0f), at, az - .32f), c = a + Vector3.right * 1.7f;
                m.Drape(ChapelLook.Velvet, a, c, exit + .1f, South, .1f, s < 0 ? -.9f : .9f);
                m.Rod(ChapelLook.Gold, V(ax + s * (ah - 1.7f), at - .02f, az - .44f), V(ax + s * ah, at - .02f, az - .44f), .06f);
            }
            // The carpet: over the altar's foot, up every step, to the gate.
            const float wide = 1.5f;
            float s0 = F(RC.StairsZ0), s1 = F(RC.StairsZ1);
            void Carpet(float y, float za, float zb)
            {
                m.Box(ChapelLook.Velvet, V(ax - wide, y, za), V(ax + wide, y + .012f, zb));
                foreach (int s in new[] { -1, 1 }) m.Box(ChapelLook.Gold, V(ax + s * (wide - .12f) - .05f, y + .012f, za), V(ax + s * (wide - .12f) + .05f, y + .02f, zb));
            }
            Carpet(foot, F(RC.AltarZ0) + .4f, s0);
            for (int i = 0; i < AltarTreads; i++)
            {
                float za = s0 + (s1 - s0) * i / AltarTreads, zb = s0 + (s1 - s0) * (i + 1) / AltarTreads, y = foot + (exit - foot) * (i + 1) / AltarTreads;
                Carpet(y, za, zb);
                m.Box(ChapelLook.VelvetDeep, V(ax - wide, y - (exit - foot) / AltarTreads, za - .012f), V(ax + wide, y, za));
            }
            Carpet(exit, s1, z1);
            foreach (int s in new[] { -1, 1 }) m.Candlestick(V(ax + s * (F(RC.AltarHalf) + 1f), exit - 1f, (s0 + s1) * .5f), 3.4f, .62f);
            m.Raise();
        }
    }
}
