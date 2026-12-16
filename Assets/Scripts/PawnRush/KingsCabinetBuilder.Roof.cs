using System.Collections.Generic;
using UnityEngine;
using Look = ChessFight.PawnRush.RoyalClockTowerLook;

namespace ChessFight.PawnRush
{
    // The King's cabinet's roof (R1111 follow-up, 2026-12-16; the user: "지붕을 달아줘 … 그냥 ㅡ 이런식으로 덥지 말고 멋있고
    // 웅장한 지붕으로 지금 구조물에 맞게 수학적으로 계산해서 넣어줘", "일단 블록 아웃으로 넣지만 나중에 하나하나 다 깎고 그럴거야").
    // A block-out: every mass is its own named object under "KC roof" so it can be carved one by one later.
    //
    // What is under it (KingsCabinetBuilder): the outer walls stop at Top (30 m), the rooms' ceiling is Ceiling (26 m, the
    // design's number; the grey box had none). So:
    //   - the ceiling: one slab at 26 m over every room, except over the document well and the King's room, which stay open
    //     up into the crown tower (the baskets' ropes end at 26 m on the winch beams there);
    //   - the south front: the counter (9 m) and its wings (12 m) are walled up to the eave (30 m), with six clerestory
    //     openings on the counter's 8 m module (two hatches each), so the sorting hall keeps the evening light;
    //   - the roofs follow the rooms: the front range over the sorting hall, the archive and the registry (z 30 .. 60); the
    //     west range over the council chamber and the ministers' rooms; the east range over the scriptorium; a low range over
    //     the secretary's office; the crown tower over the well and the King's room; pavilions on three corners.
    //
    // The numbers, all from the plan's own:
    //   - Mansard profile (all four ranges, the same shape at every size): the eave, the curb and the ridge lie on a quarter
    //     ellipse over the half span a (the short side's half): the curb at 45 degrees on it, so it is set in (1 - cos 45) a =
    //     0.293 a and up K sin 45 a = 0.707 K a; the ridge at K a. K = 0.7 makes the lower slope 59.4 and the upper 16.2
    //     degrees (atan(0.707 K / 0.293), atan(0.293 K / 0.707)). Every side of a range is hipped the same way, so the ends
    //     meet the long sides on the diagonals.
    //   - Pavilions: a square of P = 12 m (three of the counter's 4 m hatch module), walls P / 2 over the eave, a pyramid at
    //     60 degrees (the section an equilateral triangle): (P / 2) tan 60 = 10.39 m.
    //   - Crown tower: over the well and the King's room (x 4 .. 32, z 88 .. 112.5, 28 x 24.5 m). Its walls rise the long
    //     side over phi (28 / 1.618 = 17.3 m) above the eave, which puts its cornice (47.3) over the highest ridge (the west
    //     range's, 45.9). The drum's diameter is the short side over phi (15.1 m), the dome is its half sphere, the lantern
    //     the drum over phi cubed (3.6 m), the spire the drum over phi (9.3 m): every step is the last over phi.
    //   - Dormers and the front's frontispiece stand on the counter's module: dormers on the hatch pairs' axes (x +-12,
    //     +-20), the frontispiece over the middle four hatches (x -6 .. 6) - so the roof is read from the yard on the same
    //     rhythm as the counter under it.
    // Colours are the grey box's: slate = a wall nobody holds, the palace's blue = roof, gold = ornament, glass = windows.
    public static partial class KingsCabinetBuilder
    {
        public const string RoofName = "KC roof";
        public const float Eave = Top, Over = .8f, Profile = .7f, CeilingSlab = .5f;
        public const float Phi = 1.6180340f;
        public const float FrontZ0 = CounterZ0 - Over, RangeX0 = RoomX0 - Wall - Over, RangeX1 = RoomX1 + Wall + Over, NorthZ = RoomZ1 + Wall;
        public const float TowerX0 = 4f, TowerX1 = 32f, TowerZ0 = WellZ0, TowerZ1 = NorthZ, TowerWall = .5f;
        public static readonly float TowerTop = Eave + (TowerX1 - TowerX0) / Phi;                  // 47.3
        public static readonly float DrumD = (TowerZ1 - TowerZ0) / Phi;                            // 15.1
        public const float Pavilion = 12f, ClerestoryW = 3f, ClerestoryY0 = 14f, ClerestoryY1 = 22f;
        public static readonly float[] DormerX = { -20f, -12f, 12f, 20f };
        public const float FrontispieceHalf = 6f;

        static Material RoofBlue => YardKit.Roof;

        static void Roof(CourseBuilder b)
        {
            var at = b.Group(RoofName);
            Ceilings(b, at);
            SouthFront(b, at);

            // The four ranges (x0, x1, z0, z1, with the eave overhang where the side is outside).
            var front = Range(at, "KC front range (sorting hall, archive, registry)", RangeX0, RangeX1, FrontZ0, HallZ1);
            Range(at, "KC west range (council chamber, ministers' rooms)", RangeX0, PartX1, HallZ1, NorthZ);
            Range(at, "KC east range (scriptorium)", PartX1, RangeX1, HallZ1, TowerZ0);
            Range(at, "KC secretary's range", TowerX1, RangeX1, TowerZ0, NorthZ);

            Pavilions(at);
            Dormers(at, front);
            CrownTower(b, at);
        }

        // ------------------------------------------------------------------ the ceiling (26 m) and the front wall

        static void Ceilings(CourseBuilder b, Transform at)
        {
            var parent = b.parent;
            b.parent = at;
            float y0 = Ceiling, y1 = Ceiling + CeilingSlab;
            Block(b, "KC ceiling (front and scriptorium)", RoomX0, RoomX1, y0, y1, CounterZ1, TowerZ0);
            Block(b, "KC ceiling (council chamber and bench)", RoomX0, TowerX0, y0, y1, TowerZ0, RoomZ1);
            Block(b, "KC ceiling (secretary's office)", TowerX1, RoomX1, y0, y1, TowerZ0, RoomZ1);
            b.parent = parent;
            // The winch beams over the well, where the baskets' ropes end (DepartmentBasket.RopeTop = 26 m).
            for (int i = 0; i < 4; i++)
            {
                float z = WellZ0 + 2.5f + i * (WellZ1 - WellZ0 - 5f) / 3f;
                PictureSpan(at, "KC winch beam " + (i + 1), V(WellX0, Ceiling, z - .3f), V(WellX1, Ceiling + .6f, z + .3f), Wood);
                YardKit.Cylinder(at, "KC winch drum " + (i + 1), V((WellX0 + WellX1) * .5f, Ceiling - .5f, z), Vector3.right, .9f, 6f, Brass, YardKit.Solid.None);
            }
        }

        static void SouthFront(CourseBuilder b, Transform at)
        {
            var parent = b.parent;
            b.parent = at;
            // Over the wings (12 m) and over the counter (9 m) up to the eave; the counter's part has six clerestories.
            Block(b, "KC front wall over the west wing", RoomX0 - Wall, YardX0, WingH, Eave, CounterZ0, CounterZ1);
            Block(b, "KC front wall over the east wing", YardX1, RoomX1 + Wall, WingH, Eave, CounterZ0, CounterZ1);
            Block(b, "KC front wall over the counter (sill)", YardX0, YardX1, CounterH, ClerestoryY0, CounterZ0, CounterZ1);
            Block(b, "KC front wall over the counter (head)", YardX0, YardX1, ClerestoryY1, Eave, CounterZ0, CounterZ1);
            float[] axes = { -20f, -12f, -4f, 4f, 12f, 20f };
            float x = YardX0;
            for (int i = 0; i < axes.Length; i++)
            {
                Block(b, "KC clerestory pier " + i, x, axes[i] - ClerestoryW * .5f, ClerestoryY0, ClerestoryY1, CounterZ0, CounterZ1);
                x = axes[i] + ClerestoryW * .5f;
            }
            Block(b, "KC clerestory pier " + axes.Length, x, YardX1, ClerestoryY0, ClerestoryY1, CounterZ0, CounterZ1);
            b.parent = parent;
            // A gold string course at the eave and under the clerestories.
            PictureSpan(at, "KC eave cornice (south)", V(RangeX0, Eave - .6f, FrontZ0), V(RangeX1, Eave, CounterZ0), Brass);
            PictureSpan(at, "KC clerestory string course", V(YardX0, ClerestoryY0 - .3f, CounterZ0 - .3f), V(YardX1, ClerestoryY0, CounterZ0), Brass);
        }

        // ------------------------------------------------------------------ a mansard range

        // A hipped mansard over x0..x1, z0..z1 from the eave: the lower (steep) and upper (flat) solids. Returns the curb's
        // rectangle (x0, x1, z0, z1) and its height in w.
        struct Curb { public float x0, x1, z0, z1, y, ridge; }

        static Curb Range(Transform at, string name, float x0, float x1, float z0, float z1)
        {
            var g = new GameObject(name).transform;
            g.SetParent(at, false);
            float a = Mathf.Min(x1 - x0, z1 - z0) * .5f;
            float inset = (1f - Mathf.Cos(45f * Mathf.Deg2Rad)) * a, rise = Mathf.Sin(45f * Mathf.Deg2Rad) * Profile * a, ridge = Profile * a;
            var curb = new Curb { x0 = x0 + inset, x1 = x1 - inset, z0 = z0 + inset, z1 = z1 - inset, y = Eave + rise, ridge = Eave + ridge };
            Solid(g, name + " - lower slopes", x0, x1, z0, z1, Eave, curb.x0, curb.x1, curb.z0, curb.z1, curb.y, RoofBlue);
            float rx0 = x0 + a, rx1 = x1 - a, rz0 = z0 + a, rz1 = z1 - a;   // the ridge: a line (one pair meets)
            Solid(g, name + " - upper slopes", curb.x0, curb.x1, curb.z0, curb.z1, curb.y, rx0, rx1, rz0, rz1, curb.ridge, RoofBlue);
            // The curb's gold band and the ridge's cresting with a finial at each end.
            PictureSpan(g, name + " - curb band", V(curb.x0 - .15f, curb.y - .35f, curb.z0 - .15f), V(curb.x1 + .15f, curb.y, curb.z1 + .15f), Brass);
            bool alongX = rx1 - rx0 > rz1 - rz0;
            Vector3 r0 = V(rx0, curb.ridge, rz0), r1 = V(rx1, curb.ridge, rz1);
            if (alongX) PictureSpan(g, name + " - cresting", V(rx0, curb.ridge, rz0 - .12f), V(rx1, curb.ridge + .9f, rz0 + .12f), Brass);
            else PictureSpan(g, name + " - cresting", V(rx0 - .12f, curb.ridge, rz0), V(rx0 + .12f, curb.ridge + .9f, rz1), Brass);
            YardKit.Ball(g, name + " - finial 1", r0 + V(0f, 1.4f, 0f), 1.1f, Brass, YardKit.Solid.None);
            YardKit.Ball(g, name + " - finial 2", r1 + V(0f, 1.4f, 0f), 1.1f, Brass, YardKit.Solid.None);
            return curb;
        }

        // ------------------------------------------------------------------ the corner pavilions

        static void Pavilions(Transform at)
        {
            float half = Pavilion * .5f, wallTop = Eave + half, apex = wallTop + half * Mathf.Tan(60f * Mathf.Deg2Rad);
            // South-west, south-east (on the front's corners) and north-west; the north-east corner is the crown tower's.
            var corners = new[] { new Vector2(RangeX0, FrontZ0), new Vector2(RangeX1 - Pavilion, FrontZ0), new Vector2(RangeX0, NorthZ - Pavilion) };
            string[] names = { "south-west", "south-east", "north-west" };
            for (int i = 0; i < corners.Length; i++)
            {
                var g = new GameObject("KC " + names[i] + " pavilion").transform;
                g.SetParent(at, false);
                float x0 = corners[i].x, z0 = corners[i].y, x1 = x0 + Pavilion, z1 = z0 + Pavilion;
                PictureSpan(g, "KC pavilion walls", V(x0, Eave - 1f, z0), V(x1, wallTop, z1), Look.NoClimb);
                PictureSpan(g, "KC pavilion cornice", V(x0 - .3f, wallTop - .5f, z0 - .3f), V(x1 + .3f, wallTop, z1 + .3f), Brass);
                float cx = (x0 + x1) * .5f, cz = (z0 + z1) * .5f;
                // A tall window on each face.
                Picture(g, "KC pavilion window S", V(cx, Eave + half * .5f, z0 - .02f), V(2f, half * .6f, .05f), YardKit.Glass);
                Picture(g, "KC pavilion window N", V(cx, Eave + half * .5f, z1 + .02f), V(2f, half * .6f, .05f), YardKit.Glass);
                Picture(g, "KC pavilion window W", V(x0 - .02f, Eave + half * .5f, cz), V(.05f, half * .6f, 2f), YardKit.Glass);
                Picture(g, "KC pavilion window E", V(x1 + .02f, Eave + half * .5f, cz), V(.05f, half * .6f, 2f), YardKit.Glass);
                Solid(g, "KC pavilion roof (60 degree pyramid)", x0 - .3f, x1 + .3f, z0 - .3f, z1 + .3f, wallTop, cx, cx, cz, cz, apex, RoofBlue);
                YardKit.Cylinder(g, "KC pavilion finial rod", V(cx, apex + 1.2f, cz), Vector3.up, .25f, 2.4f, Brass, YardKit.Solid.None);
                YardKit.Ball(g, "KC pavilion finial", V(cx, apex + 2.6f, cz), 1f, Brass, YardKit.Solid.None);
            }
        }

        // ------------------------------------------------------------------ dormers and the frontispiece (the yard's side)

        static void Dormers(Transform at, Curb front)
        {
            var g = new GameObject("KC dormers and frontispiece").transform;
            g.SetParent(at, false);
            float lowerSlope = (front.y - Eave) / (front.z0 - FrontZ0);   // rise over run of the front's lower slope
            foreach (float x in DormerX)
            {
                // A dormer 3 m wide standing on the eave; its back runs into the slope 3 m in (the slope is 5 m up there).
                float z0 = FrontZ0 + .4f, depth = 3f, top = Eave + Mathf.Min(4f, lowerSlope * depth - .8f);
                PictureSpan(g, "KC dormer", V(x - 1.5f, Eave - .2f, z0), V(x + 1.5f, top, z0 + depth), Look.NoClimb);
                Solid(g, "KC dormer gable", x - 1.7f, x + 1.7f, z0 - .2f, z0 + depth, top, x, x, z0 - .2f, z0 + depth, top + 1.9f, RoofBlue);
                Picture(g, "KC dormer window", V(x, (Eave + top) * .5f, z0 - .03f), V(1.6f, (top - Eave) * .7f, .05f), YardKit.Glass);
            }
            // The frontispiece over the middle four hatches: a tall gabled bay up to the curb, its gable over it.
            float fz0 = FrontZ0 - .2f, fdepth = 6f, ftop = front.y + 1.5f, fx0 = -FrontispieceHalf, fx1 = FrontispieceHalf;
            PictureSpan(g, "KC frontispiece", V(fx0, Eave - 2f, fz0), V(fx1, ftop, fz0 + fdepth), Look.NoClimb);
            PictureSpan(g, "KC frontispiece cornice", V(fx0 - .3f, ftop - .5f, fz0 - .3f), V(fx1 + .3f, ftop, fz0 + fdepth), Brass);
            float gableH = FrontispieceHalf * Mathf.Tan(40f * Mathf.Deg2Rad);
            Solid(g, "KC frontispiece gable", fx0 - .4f, fx1 + .4f, fz0 - .4f, fz0 + fdepth, ftop, 0f, 0f, fz0 - .4f, fz0 + fdepth, ftop + gableH, RoofBlue);
            Picture(g, "KC frontispiece window", V(0f, (Eave + ftop) * .5f - .5f, fz0 - .03f), V(4f, (ftop - Eave) * .7f, .05f), YardKit.Glass);
            YardKit.Cylinder(g, "KC frontispiece oculus", V(0f, ftop + gableH * .4f, fz0 - .45f), Vector3.forward, 2.2f, .1f, Brass, YardKit.Solid.None);
            YardKit.Ball(g, "KC frontispiece finial", V(0f, ftop + gableH + .8f, fz0 + .5f), 1.2f, Brass, YardKit.Solid.None);
        }

        // ------------------------------------------------------------------ the crown tower over the well and the King's room

        static void CrownTower(CourseBuilder b, Transform at)
        {
            var g = new GameObject("KC crown tower").transform;
            g.SetParent(at, false);
            var parent = b.parent;
            b.parent = g;
            float x0 = TowerX0, x1 = TowerX1, z0 = TowerZ0, z1 = TowerZ1, w = TowerWall, top = TowerTop;
            // Its walls from the ceiling up (the well is open into it); a lid at the cornice keeps the camera inside.
            Block(b, "KC tower wall (south)", x0 - w, x1 + w, Ceiling, top, z0 - w, z0);
            Block(b, "KC tower wall (north)", x0 - w, x1 + w, Eave, top, z1 - w, z1);
            Block(b, "KC tower wall (west)", x0 - w, x0, Ceiling, top, z0, z1 - w);
            Block(b, "KC tower wall (east)", x1, x1 + w, Eave, top, z0, z1 - w);
            Block(b, "KC tower lid", x0 - w, x1 + w, top, top + .8f, z0 - w, z1);
            b.parent = parent;
            float cx = (x0 + x1) * .5f, cz = (z0 + z1) * .5f, lid = top + .8f;
            PictureSpan(g, "KC tower cornice", V(x0 - w - .6f, top - .8f, z0 - w - .6f), V(x1 + w + .6f, top + .2f, z1 + .3f), Brass);
            // Three tall windows on each long face, two on the short ones (outside), in the well's dark.
            for (int k = 0; k < 3; k++)
            {
                float x = x0 + (x1 - x0) * (k + 1) / 4f;
                Picture(g, "KC tower window S", V(x, Eave + 8f, z0 - w - .03f), V(3f, 9f, .05f), YardKit.Glass);
            }
            for (int k = 0; k < 2; k++)
            {
                float z = z0 + (z1 - z0) * (k + 1) / 3f;
                Picture(g, "KC tower window W", V(x0 - w - .03f, Eave + 8f, z), V(.05f, 9f, 3f), YardKit.Glass);
                Picture(g, "KC tower window E", V(x1 + w + .03f, Eave + 8f, z), V(.05f, 9f, 3f), YardKit.Glass);
            }
            // Corner turrets: their diameter the tower's short side over phi^4, a cone over phi of the drum's.
            float turretD = (z1 - z0) / (Phi * Phi * Phi * Phi);   // 3.6
            foreach (var c in new[] { V(x0, 0f, z0), V(x1, 0f, z0), V(x0, 0f, z1), V(x1, 0f, z1) })
            {
                float tx = c.x + (c.x < cx ? turretD * .5f : -turretD * .5f), tz = c.z + (c.z < cz ? turretD * .5f : -turretD * .5f);
                YardKit.Cylinder(g, "KC tower turret", V(tx, lid + 2.5f, tz), Vector3.up, turretD, 5f, Look.NoClimb, YardKit.Solid.None);
                YardKit.Cone(g, "KC tower turret roof", V(tx, lid + 5f, tz), turretD * 1.25f, turretD * Phi, RoofBlue);
            }
            // The drum, the dome (its half sphere), the lantern and the spire: each the last over phi.
            float drumH = DrumD / (Phi * Phi * Phi), drumTop = lid + drumH;
            float lanternD = DrumD / (Phi * Phi * Phi), lanternH = lanternD * Phi, spireH = DrumD / Phi;
            float domeTop = drumTop + DrumD * .5f;
            YardKit.Cylinder(g, "KC crown drum", V(cx, lid + drumH * .5f, cz), Vector3.up, DrumD, drumH, Look.NoClimb, YardKit.Solid.None);
            YardKit.Cylinder(g, "KC crown drum band", V(cx, drumTop - .3f, cz), Vector3.up, DrumD + .5f, .6f, Brass, YardKit.Solid.None);
            Dome(g, "KC crown dome", V(cx, drumTop, cz), DrumD * .5f, RoofBlue);
            YardKit.Cylinder(g, "KC crown lantern", V(cx, domeTop - .6f + lanternH * .5f, cz), Vector3.up, lanternD, lanternH, Brass, YardKit.Solid.None);
            YardKit.Cone(g, "KC crown spire", V(cx, domeTop - .6f + lanternH, cz), lanternD * 1.1f, spireH, RoofBlue);
            YardKit.Ball(g, "KC crown finial", V(cx, domeTop - .6f + lanternH + spireH + .4f, cz), 1.2f, Brass, YardKit.Solid.None);
            // The crown: eight gold points round the drum's rim, each with a ball (the King's crown over the King's room).
            for (int k = 0; k < 8; k++)
            {
                float a = k * Mathf.PI * 2f / 8f, r = DrumD * .5f + .2f;
                var p = V(cx + Mathf.Sin(a) * r, drumTop, cz + Mathf.Cos(a) * r);
                YardKit.Cone(g, "KC crown point", p, 1.6f, 3.2f, Brass);
                YardKit.Ball(g, "KC crown pearl", p + V(0f, 3.5f, 0f), .8f, Brass, YardKit.Solid.None);
            }
        }

        // A half sphere of `radius` on `centre` (its open rim down, sitting on the drum). A picture: no collider.
        static GameObject Dome(Transform parent, string name, Vector3 centre, float radius, Material material)
        {
            const int around = 48, up = 16;
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            for (int j = 0; j <= up; j++)
            {
                float e = j * Mathf.PI * .5f / up, ring = Mathf.Cos(e) * radius, y = Mathf.Sin(e) * radius;
                for (int i = 0; i <= around; i++)
                {
                    float a = i * Mathf.PI * 2f / around;
                    vertices.Add(new Vector3(Mathf.Sin(a) * ring, y, Mathf.Cos(a) * ring));
                }
            }
            int row = around + 1;
            for (int j = 0; j < up; j++)
                for (int i = 0; i < around; i++)
                {
                    int p = j * row + i, q = p + 1, r = p + row, s = r + 1;
                    triangles.Add(p); triangles.Add(q); triangles.Add(r);   // clockwise seen from outside
                    triangles.Add(q); triangles.Add(s); triangles.Add(r);
                }
            var mesh = new Mesh { name = name };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = centre;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
            return go;
        }

        // ------------------------------------------------------------------ the solid between two rectangles

        // A convex solid from a rectangle at y0 to a (possibly collapsed) rectangle at y1: a hip, a frustum, a pyramid or a
        // gable. A picture: no collider. Flat shaded; each face is wound to face away from the middle.
        static GameObject Solid(Transform parent, string name, float ax0, float ax1, float az0, float az1, float y0,
                                float bx0, float bx1, float bz0, float bz1, float y1, Material material)
        {
            var bottom = new[] { V(ax0, y0, az0), V(ax1, y0, az0), V(ax1, y0, az1), V(ax0, y0, az1) };
            var topRing = new[] { V(bx0, y1, bz0), V(bx1, y1, bz0), V(bx1, y1, bz1), V(bx0, y1, bz1) };
            Vector3 middle = Vector3.zero;
            foreach (var p in bottom) middle += p;
            foreach (var p in topRing) middle += p;
            middle /= 8f;
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            void Face(params Vector3[] q)
            {
                var centre = Vector3.zero;
                foreach (var p in q) centre += p;
                centre /= q.Length;
                for (int i = 1; i < q.Length - 1; i++)
                {
                    Vector3 a = q[0], c = q[i], d = q[i + 1];
                    var n = Vector3.Cross(c - a, d - a);
                    if (n.sqrMagnitude < 1e-8f) continue;   // a collapsed corner (the ridge's ends)
                    int s = vertices.Count;
                    vertices.Add(a);
                    if (Vector3.Dot(n, centre - middle) >= 0f) { vertices.Add(c); vertices.Add(d); }
                    else { vertices.Add(d); vertices.Add(c); }
                    triangles.Add(s); triangles.Add(s + 1); triangles.Add(s + 2);
                }
            }
            Face(bottom);
            Face(topRing);
            for (int i = 0; i < 4; i++)
            {
                int j = (i + 1) % 4;
                Face(bottom[i], bottom[j], topRing[j], topRing[i]);
            }
            var mesh = new Mesh { name = name };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
            return go;
        }
    }
}
