using System;
using System.Collections.Generic;
using ChessFight.Game;
using ChessFight.Gameplay;
using UnityEngine;
using Look = ChessFight.PawnRush.RoyalClockTowerLook;
using H = ChessFight.PawnRush.KingsCabinetHall;

namespace ChessFight.PawnRush
{
    // The King's cabinet as the round registry hall and the document tower (option A of the 12-20 redesign proposal, the
    // user's pick of 12-21: "회색 상자로 인게임에 구현해줘"; numbers and clocks: KingsCabinetHall, machines:
    // KingsCabinetHallMovers). Built by Build in place of structure B; the parts of B and of R1111 stay in the other files
    // of this class, unbuilt, because the bots and the editor's checks read their constants.
    //
    // Grey box: slate is not held, orange is held, purple moves, grey and carpet are walked on, the dark floor north of the
    // fence ends a run. Pictures have no collider unless said.
    public static partial class KingsCabinetBuilder
    {
        static Material TubeGlass
        {
            get
            {
                if (tubeGlass != null) return tubeGlass;
                tubeGlass = new Material(Arena.Lit("M_CabinetTubeGlassBase", Arena.Hex("#CFE8F2"), 0f, .08f)) { name = "M_CabinetTubeGlass" };
                tubeGlass.color = new Color(.78f, .9f, .96f, .22f);
                LitMaterials.MakeTransparent(tubeGlass);
                return tubeGlass;
            }
        }
        static Material tubeGlass;

        static void Hall(CourseBuilder b)
        {
            HallShell(b);
            HallShelves(b);
            HallBelt(b);
            HallAbacus(b);
            HallBoard(b);
            HallLadders(b);
            HallGallery(b);
            HallTower(b);
            HallCarriers(b);
            HallPaternoster(b);
            HallTubes(b);
            HallKingsRoom(b);
            HallWay(b);
            HallCourse(b);
        }

        // ------------------------------------------------------------------ helpers

        // The convex outline (x, z) of the hall's disc of radius r cut to the box x0..x1, z0..z1, a corner every `step` degrees.
        static Vector2[] HallDisc(float r, float x0, float x1, float z0, float z1, float step = 5f)
        {
            var poly = new List<Vector2>();
            for (float a = 0f; a < 360f - .01f; a += step) poly.Add(H.At(r, a));
            poly = ClipBy(poly, p => p.x - x0);
            poly = ClipBy(poly, p => x1 - p.x);
            poly = ClipBy(poly, p => p.y - z0);
            poly = ClipBy(poly, p => z1 - p.y);
            return poly.ToArray();
        }

        // Sutherland-Hodgman: the part of a convex polygon where inside(p) >= 0.
        static List<Vector2> ClipBy(List<Vector2> poly, Func<Vector2, float> inside)
        {
            var kept = new List<Vector2>();
            for (int i = 0; i < poly.Count; i++)
            {
                Vector2 a = poly[i], c = poly[(i + 1) % poly.Count];
                float fa = inside(a), fc = inside(c);
                if (fa >= 0f) kept.Add(a);
                if ((fa >= 0f) != (fc >= 0f)) kept.Add(Vector2.Lerp(a, c, fa / (fa - fc)));
            }
            // drop corners closer than 2 cm to the one before (a cut through a corner)
            var clean = new List<Vector2>();
            foreach (var p in kept)
                if (clean.Count == 0 || (p - clean[clean.Count - 1]).sqrMagnitude > 4e-4f) clean.Add(p);
            if (clean.Count > 2 && (clean[0] - clean[clean.Count - 1]).sqrMagnitude <= 4e-4f) clean.RemoveAt(clean.Count - 1);
            return clean;
        }

        // A mass of the hall's plan (slate sides, a grey or `top` top that is walked on), y0..y1.
        static GameObject HallMass(CourseBuilder b, string name, Vector2[] outline, float y0, float y1, Material top = null)
        {
            var go = Prism(b.parent, name, outline, y0, y1, Look.NoClimb, YardKit.Solid.NoClimb);
            go.AddComponent<CourseFloor>();
            Prism(b.parent, name + " top", outline, y1 - .01f, y1 + .005f, top != null ? top : Look.Floor, YardKit.Solid.None);
            return go;
        }

        // A box on the hall's plan at radius r and cw degrees, its z out along the radius, its x along the ring.
        static GameObject HallBox(Transform parent, string name, float r, float cw, float y, Vector3 size, Material material, YardKit.Solid solid) =>
            YardKit.Box(parent, name, H.At(r, cw, y), size, material, solid, Quaternion.Euler(0f, cw, 0f));

        // A glass tube with brass hoops round the hips' way `way` (its middle TubeLift over it; pictures): straight runs as
        // one glass each, bends in short pieces, a hoop about every 2 m.
        static void TubeAlong(Transform parent, string name, Vector3[] way)
        {
            var at = NewGroup(parent, name);
            Vector3 lift = Vector3.up * H.TubeLift;
            float sinceHoop = 99f;
            int i = 0;
            while (i < way.Length - 1)
            {
                Vector3 p0 = way[i], d0 = (way[i + 1] - p0).normalized;
                int j = i + 1;
                while (j < way.Length - 1 && Vector3.Angle(way[j + 1] - way[j], d0) < 3f && (way[j + 1] - p0).magnitude < 6f) j++;
                Vector3 p1 = way[j], d = p1 - p0;
                if (d.sqrMagnitude > 1e-4f)
                {
                    YardKit.Cylinder(at, name + " glass", (p0 + p1) * .5f + lift, d, H.TubeD, d.magnitude + .06f, TubeGlass, YardKit.Solid.None);
                    sinceHoop += d.magnitude;
                    if (sinceHoop >= 2f)
                    {
                        YardKit.Ring(at, name + " hoop", p1 + lift, d, H.TubeD * .5f + .03f, .06f, .12f, 14, Brass, YardKit.Solid.None);
                        sinceHoop = 0f;
                    }
                }
                i = j;
            }
        }

        static Transform NewGroup(Transform parent, string name)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            return t;
        }

        // A ring of picture boxes round the hall's middle (polar degrees a0 < a1, as ArcWall; no collider).
        static void HallArc(Transform parent, string name, float r, float thick, float a0, float a1, float y0, float y1, Material material)
        {
            var at = NewGroup(parent, name);
            int n = Mathf.Max(1, Mathf.RoundToInt((a1 - a0) / ArcStep));
            float step = (a1 - a0) / n, length = 2f * (r + thick) * Mathf.Tan(step * .5f * Mathf.Deg2Rad) + .02f;
            for (int i = 0; i < n; i++)
            {
                float mid = a0 + step * (i + .5f);
                Vector2 c = Polar(H.CX, H.CZ, r + thick * .5f, mid);
                Picture(at, name, V(c.x, (y0 + y1) * .5f, c.y), V(length, y1 - y0, thick), material, Quaternion.Euler(0f, 90f - mid, 0f));
            }
        }

        // The yaw of a sign read by whoever walks along `along` (x, z): yaw 0 is read walking north.
        static float Facing(Vector2 along) => Mathf.Atan2(along.x, along.y) * Mathf.Rad2Deg;

        // ------------------------------------------------------------------ the hall: floor, round wall, doors, ceiling

        static void HallShell(CourseBuilder b)
        {
            float outer = H.R + H.WallT;
            var south = Prism(b.parent, "KC hall floor (south of the fence)", HallDisc(outer, -40f, 40f, -10f, H.FenceZ), -1f, 0f, Look.Floor, YardKit.Solid.Solid);
            south.AddComponent<CourseFloor>();
            Prism(b.parent, "KC hall floor (north of the fence: dark, ends a run)", HallDisc(outer, -40f, 40f, H.FenceZ, 80f), -1f, 0f, Dark, YardKit.Solid.Solid);
            // The vestibule from the threshold through the wall.
            Ground(b, "KC vestibule floor", -H.VestHalf, H.VestHalf, 0f, H.VestZ1, 0f, Carpet);
            Block(b, "KC vestibule wall (west)", -H.VestHalf - .4f, -H.VestHalf, 0f, H.DoorH + .6f, 0f, 3.9f);
            Block(b, "KC vestibule wall (east)", H.VestHalf, H.VestHalf + .4f, 0f, H.DoorH + .6f, 0f, 3.9f);
            Block(b, "KC vestibule roof", -H.VestHalf - .4f, H.VestHalf + .4f, H.DoorH, H.DoorH + .6f, 0f, 3.9f);
            // The round wall (30 m, nobody holds it) and its two doors: the way in (south) and the King's door (north, 22 m).
            float d = H.DoorHalfDeg;
            ArcWall(b, "KC hall wall (east)", H.CX, H.CZ, H.R, H.WallT, -90f + d, 90f - d, 0f, H.Top);
            ArcWall(b, "KC hall wall (west)", H.CX, H.CZ, H.R, H.WallT, 90f + d, 270f - d, 0f, H.Top);
            ArcWall(b, "KC hall wall over the way in", H.CX, H.CZ, H.R, H.WallT, 270f - d, 270f + d, H.DoorH, H.Top);
            ArcWall(b, "KC hall wall under the King's door", H.CX, H.CZ, H.R, H.WallT, 90f - d, 90f + d, 0f, H.KingY - H.KingT);
            ArcWall(b, "KC hall wall over the King's door", H.CX, H.CZ, H.R, H.WallT, 90f - d, 90f + d, H.KingY + H.KingDoorH, H.Top);
            Prism(b.parent, "KC hall ceiling", HallDisc(outer, -40f, 40f, -10f, 80f, 10f), H.Top, H.Top + H.CeilingT, Look.NoClimb, YardKit.Solid.NoClimb);

            var at = b.Group("KC hall (pictures)");
            // The vestibule's carpet as one picture over both floors: they lie at one height and overlap by a metre at the hall's
            // edge, where red and grey flickered through each other (R1192, on the PC).
            PictureSpan(at, "KC red carpet", V(-H.VestHalf, .005f, 0f), V(H.VestHalf, .02f, H.VestZ1), Carpet);
            // The registry's shelves round the west wall, the clerestory windows under the ceiling, a cornice.
            for (float cw = 196f; cw < 345f; cw += 12f)
            {
                HallBox(at, "KC registry shelves", H.R - .2f, cw, 12f, V(4.9f, 18f, .3f), Wood, YardKit.Solid.None);
                for (float y = 4f; y < 21f; y += 2.2f)
                    HallBox(at, "KC registry files", H.R - .4f, cw, y, V(4.5f, .9f, .12f), Paper, YardKit.Solid.None);
            }
            for (float cw = 5f; cw < 360f; cw += 15f)
                HallBox(at, "KC clerestory window", H.R - .05f, cw, 26.5f, V(3.2f, 3.6f, .08f), YardKit.Glass, YardKit.Solid.None);
            HallArc(at, "KC hall cornice", H.R - .35f, .35f, 0f, 360f, 24f, 24.4f, Wood);
            Look.Sign(b.parent, "국왕 집무실 · 둥근 등록청과 문서 탑", V(0f, H.DoorH + 1.4f, -.5f), 1.2f);
        }

        // ------------------------------------------------------------------ ① the mobile shelves

        static void HallShelves(CourseBuilder b)
        {
            for (int k = 0; k < H.BankZ0.Length; k++)
            {
                float z0 = H.BankZ0[k];
                for (int i = 0; i < H.Shelves; i++)
                {
                    var shelf = new GameObject("KC rolling shelf " + (k + 1) + "-" + (i + 1));
                    shelf.transform.SetParent(b.parent, false);
                    shelf.transform.localPosition = V(H.BankX0 + (i + .5f) * H.ShelfW, 0f, z0 + H.BankD * .5f);
                    var t = shelf.transform;
                    // (the camera looks through it: a 4 m aisle between moving shelves, 12-21)
                    YardKit.Box(t, "KC shelf", V(0f, H.ShelfH * .5f, 0f), V(H.ShelfW - .06f, H.ShelfH, H.BankD), Look.Mover, YardKit.Solid.NoClimb).AddComponent<CameraSeeThrough>();
                    // its files (pictures on both faces) and its brass handwheel on the south face
                    for (float y = .5f; y < H.ShelfH - .3f; y += .7f)
                        foreach (float s in new[] { -1f, 1f })
                            Picture(t, "KC shelf files", V(0f, y, s * (H.BankD * .5f + .01f)), V(H.ShelfW - .3f, .45f, .03f), Paper);
                    var wheel = new GameObject("KC shelf handwheel").transform;
                    wheel.SetParent(t, false);
                    wheel.localPosition = V(0f, 1.5f, -H.BankD * .5f - .14f);
                    YardKit.Ring(wheel, "KC handwheel rim", Vector3.zero, Vector3.forward, .38f, .06f, .06f, 14, Brass, YardKit.Solid.None);
                    Picture(wheel, "KC handwheel spoke", Vector3.zero, V(.76f, .05f, .04f), Brass);
                    Picture(wheel, "KC handwheel spoke", Vector3.zero, V(.05f, .76f, .04f), Brass);
                    shelf.AddComponent<FilingShelf>().Configure(k, i, wheel);
                }
                var rails = b.Group("KC shelf rails " + (k + 1));
                foreach (float z in new[] { z0 + 1f, z0 + H.BankD - 1f })
                    PictureSpan(rails, "KC shelf rail", V(H.BankX0, .003f, z - .08f), V(H.BankX1, .02f, z + .08f), Iron);
                var works = new GameObject("KC shelf bank " + (k + 1) + " works");
                works.transform.SetParent(b.parent, false);
                works.AddComponent<FilingBank>().Configure(k);
            }
            // The fixed filing cabinets from the banks to the wall (3 m, nobody holds them), as far as the fence.
            float z1 = H.FenceZ;
            HallMass(b, "KC filing cabinets (west)", HallDisc(H.R, -40f, H.BankX0, H.BankZ0[0], z1), 0f, H.ShelfH, Wood);
            HallMass(b, "KC filing cabinets (east)", HallDisc(H.R, H.BankX1, 40f, H.BankZ0[0], z1), 0f, H.ShelfH, Wood);
            // The fence before the tower: the belt is its only gap.
            float g = H.BeltHalf + H.GuardT;
            HallMass(b, "KC fence (west)", HallDisc(H.R, -40f, -g, z1, z1 + .4f), 0f, H.FenceH);
            HallMass(b, "KC fence (east)", HallDisc(H.R, g, 40f, z1, z1 + .4f), 0f, H.FenceH);
        }

        // ------------------------------------------------------------------ ② the intake belt, the pinch rollers, the date punch

        static void HallBelt(CourseBuilder b)
        {
            float length = H.BeltLength;
            Vector3 n = H.BeltNormal, mid = H.BeltAt(length * .5f);
            // local x along the belt (ConveyorBeltSurface carries along it), y its normal, z across
            var turn = Quaternion.LookRotation(Vector3.Cross(H.BeltDir, n), n);
            var belt = YardKit.Box(b.parent, "KC intake belt", mid - n * (H.BeltT * .5f), V(length, H.BeltT, 2f * H.BeltHalf), Paper, YardKit.Solid.NoClimb, turn);
            belt.AddComponent<ConveyorBeltSurface>().Configure(H.BeltSpeed);
            belt.AddComponent<CourseFloor>();
            foreach (float s in new[] { -1f, 1f })
                YardKit.Box(b.parent, "KC belt guard", mid + n * (H.GuardOver - 1.2f) * .5f + V(s * (H.BeltHalf + H.GuardT * .5f), 0f, 0f),
                            V(length, H.GuardOver + 1.2f, H.GuardT), Look.NoClimb, YardKit.Solid.NoClimb, turn);
            var at = b.Group("KC belt (pictures)");
            for (float a = .8f; a < length - .4f; a += 1.6f)
                YardKit.Box(at, "KC belt's form", H.BeltAt(a) + n * .005f, V(.9f, .01f, 2.4f), Parchment, YardKit.Solid.None, turn);

            // The pinch rollers: still colliders (RollerGap under them), turning pictures; BeltRollers throws back whoever comes standing.
            var spinners = new List<Transform>();
            foreach (float a in H.RollerAlong)
            {
                Vector3 c = H.BeltAt(a) + n * (H.RollerGap + H.RollerD * .5f);
                var roller = YardKit.Cylinder(b.parent, "KC pinch roller", c, Vector3.right, H.RollerD, 2f * H.BeltHalf + .3f, Iron, YardKit.Solid.NoClimb);
                roller.GetComponent<Renderer>().enabled = false;
                var spin = new GameObject("KC pinch roller (turning)").transform;
                spin.SetParent(b.parent, false);
                spin.localPosition = c;
                YardKit.Cylinder(spin, "KC roller", Vector3.zero, Vector3.right, H.RollerD, 2f * H.BeltHalf + .3f, Look.Mover, YardKit.Solid.None);
                Picture(spin, "KC roller's groove", V(0f, H.RollerD * .5f, 0f), V(2f * H.BeltHalf + .32f, .08f, .2f), Iron);
                spinners.Add(spin);
                foreach (float s in new[] { -1f, 1f })
                    PictureSpan(at, "KC roller's post", V(s * (H.BeltHalf + .25f) - .1f, 0f, c.z - .1f), V(s * (H.BeltHalf + .25f) + .1f, c.y + .2f, c.z + .1f), Iron);
            }
            var works = new GameObject("KC rollers' works");
            works.transform.SetParent(b.parent, false);
            works.AddComponent<BeltRollers>().Configure(spinners.ToArray());

            // The date punch: its head drops onto the belt (purple: it moves), its gantry and cam (pictures).
            Vector3 under = H.BeltAt(H.PressAlong);
            var press = new GameObject("KC date punch");
            press.transform.SetParent(b.parent, false);
            press.transform.localPosition = under + Vector3.up * H.PressHigh;
            YardKit.Box(press.transform, "KC punch head", V(0f, .3f, 0f), V(2f * H.BeltHalf - .1f, .6f, H.PressLen), Look.Mover, YardKit.Solid.NoClimb);
            for (float x = -1.2f; x < 1.3f; x += .6f)
                Picture(press.transform, "KC punch pin", V(x, -.06f, 0f), V(.12f, .12f, .12f), Iron);
            press.AddComponent<BeltPress>().Configure(under + Vector3.up * (H.PressHigh * .5f), V(H.BeltHalf, H.PressHigh * .5f, H.PressLen * .5f + .2f));
            float gantryTop = under.y + H.PressHigh + 1.8f;
            foreach (float s in new[] { -1f, 1f })
                PictureSpan(at, "KC punch gantry post", V(s * 2.2f - .15f, 0f, under.z - .15f), V(s * 2.2f + .15f, gantryTop, under.z + .15f), Iron);
            PictureSpan(at, "KC punch gantry beam", V(-2.4f, gantryTop - .3f, under.z - .2f), V(2.4f, gantryTop, under.z + .2f), Iron);
            YardKit.Cylinder(at, "KC punch cam", V(0f, gantryTop - .8f, under.z), Vector3.right, .9f, .25f, Brass, YardKit.Solid.None);

            // The belt's landing (2.2 m) at the tower's north side.
            Mass(b, "KC belt's landing", -H.LandHalf, H.LandHalf, 0f, H.BeltTop, H.BeltZ1, H.SouthLandZ1);
        }

        // ------------------------------------------------------------------ ③ the abacus bridge

        static void HallAbacus(CourseBuilder b)
        {
            var at = b.Group("KC abacus (pictures)");
            for (int k = 0; k < H.Rods; k++)
            {
                float z = H.RodZ(k);
                var rod = new GameObject("KC abacus rod " + (k + 1));
                rod.transform.SetParent(b.parent, false);
                rod.transform.localPosition = V(0f, H.BeltTop, z);
                for (int j = 0; j < H.BeadsPerRod; j++)
                {
                    var bead = YardKit.Box(rod.transform, "KC abacus bead", V(H.BeadX(j), -H.BeadH * .5f, 0f), V(H.BeadW, H.BeadH, H.BeadD), Look.Mover, YardKit.Solid.NoClimb);
                    bead.AddComponent<CourseFloor>();
                }
                rod.AddComponent<AbacusRod>().Configure(k);
                YardKit.Cylinder(at, "KC abacus rod", V(0f, H.BeltTop - H.BeadH * .5f, z), Vector3.right, .12f, 2f * H.AbacusRail, Brass, YardKit.Solid.None);
            }
            // The frame's sides (see-through railings) and the counting lever at its east end.
            foreach (float s in new[] { -1f, 1f })
            {
                float x0 = s < 0f ? -H.AbacusRail - .15f : H.AbacusRail, x1 = x0 + .15f;
                OpenRail(b, "KC abacus frame", x0, x1, H.BeltTop - .5f, H.AbacusRailTop, H.SouthLandZ1, H.NorthLandZ0);
            }
            PictureSpan(at, "KC counting lever", V(H.AbacusRail + .2f, H.BeltTop, H.RodZ(0) - .1f), V(H.AbacusRail + .35f, H.BeltTop + 2.4f, H.RodZ(0) + .1f), Brass);
            PictureSpan(at, "KC counting lever's bar", V(H.AbacusRail + .2f, H.BeltTop + 2.2f, H.RodZ(0)), V(H.AbacusRail + .35f, H.BeltTop + 2.4f, H.RodZ(H.Rods - 1)), Brass);
            // The board's foot (2.2 m) north of the abacus, and the filler under the flaps.
            Mass(b, "KC number board's foot", -H.NorthLandHalf, H.NorthLandHalf, 0f, H.BeltTop, H.NorthLandZ0, H.BoardZ - .25f);
            Block(b, "KC under the flaps", H.BoardX0, H.BoardX1, 0f, 1.6f, H.BoardZ - .25f, H.BoardZ);
        }

        // ------------------------------------------------------------------ ④ the number board

        // The board's top is walked on east of this (the last flap reaches it at FlapX(7) - FlapW / 2).
        const float CrestX1 = 2.9f;

        static void HallBoard(CourseBuilder b)
        {
            HallMass(b, "KC number board", HallDisc(H.R, H.BoardX0, H.BoardX1, H.BoardZ, 80f), 0f, H.BoardTop, Carpet);
            var at = b.Group("KC number board (pictures)");
            PictureSpan(at, "KC board face", V(H.BoardX0, H.BeltTop, H.BoardZ - .03f), V(H.BoardX1, H.BoardTop, H.BoardZ - .01f), Dark);
            for (int k = 0; k < H.Flaps; k++)
            {
                var hinge = new GameObject("KC board flap " + (k + 1));
                hinge.transform.SetParent(b.parent, false);
                hinge.transform.localPosition = V(H.FlapX(k), H.FlapTop(k), H.BoardZ - .2f);
                var flap = YardKit.Box(hinge.transform, "KC flap", V(0f, -H.FlapT * .5f, -H.FlapOut * .5f), V(H.FlapW, H.FlapT, H.FlapOut), Look.Mover, YardKit.Solid.NoClimb);
                flap.AddComponent<CourseFloor>();
                Picture(hinge.transform, "KC flap's number", V(0f, .006f, -H.FlapOut * .5f), V(.55f, .012f, .7f), Paper);
                Picture(hinge.transform, "KC flap's hinge", V(0f, -H.FlapT * .5f, 0f), V(H.FlapW, .12f, .12f), Iron);
                hinge.AddComponent<BoardFlap>().Configure(k);
            }
            // The board's crest over its west part (the top is walked on only east of it, to the ladders) and the great
            // number on it. The King's room is over the board at 22 m.
            Prism(b.parent, "KC number board's crest", HallDisc(H.R, H.BoardX0, CrestX1, H.BoardZ, 80f), H.BoardTop, H.BoardTop + 2.4f, Wood, YardKit.Solid.NoClimb);
            PictureSpan(at, "KC number's panel", V(H.BoardX0 + .3f, H.BoardTop + .3f, H.BoardZ - .04f), V(CrestX1 - .3f, H.BoardTop + 2.1f, H.BoardZ - .02f), Parchment);
            Look.Sign(b.parent, "N° 0042", V((H.BoardX0 + CrestX1) * .5f, H.BoardTop + 1.2f, H.BoardZ - .08f), 1.3f);
        }

        // ------------------------------------------------------------------ ⑤ the rolling ladders and the east gallery

        static void HallLadders(CourseBuilder b)
        {
            var at = b.Group("KC card-drawer wall (pictures)");
            for (int k = 0; k < 3; k++)
            {
                float a0 = H.StageCw[k], a1 = H.StageCw[k + 1], y0 = H.StageY(k), y1 = H.StageY(k + 1);
                RingFloor(b, "KC ladder stage " + (k + 1), H.CX, H.CZ, H.StageIn, H.StageMid, H.Polar(a1), H.Polar(a0), 0f, y0, Carpet);
                RingFloor(b, "KC ladder stage " + (k + 1) + " (against the wall)", H.CX, H.CZ, H.StageMid, H.R, H.Polar(a1), H.Polar(a0), 0f, y1);
                ArcWall(b, "KC ladder stage " + (k + 1) + " railing", H.CX, H.CZ, H.StageIn, H.RailT, H.Polar(a1), H.Polar(a0), y0, y0 + H.Rail);
                // The ladder: a pivot at the hall's middle, the ladder against the riser at the stage's start.
                var pivot = new GameObject("KC rolling ladder " + (k + 1));
                pivot.transform.SetParent(b.parent, false);
                pivot.transform.localPosition = V(H.CX, 0f, H.CZ);
                float cw0 = a0 + H.LadderFrom, r = H.StageMid - H.LadderT * .5f - .03f;
                Vector3 p = H.At(r, cw0, (y0 + y1) * .5f) - V(H.CX, 0f, H.CZ);
                var ladderTurn = Quaternion.Euler(0f, cw0, 0f);
                YardKit.Box(pivot.transform, "KC library ladder (held)", p, V(H.LadderW, y1 - y0, H.LadderT), Look.Climb, YardKit.Solid.Solid, ladderTurn);
                for (float y = .3f; y < y1 - y0; y += .35f)
                    YardKit.Box(pivot.transform, "KC ladder rung", p + V(0f, y - (y1 - y0) * .5f, 0f) - ladderTurn * V(0f, 0f, H.LadderT * .5f + .02f),
                                V(H.LadderW - .1f, .05f, .05f), Wood, YardKit.Solid.None, ladderTurn);
                pivot.AddComponent<RollingLadder>().Configure(k);
                // its rail along the riser's top and the endless rope (pictures)
                HallArc(at, "KC ladder rail " + (k + 1), H.StageMid - .12f, .08f, H.Polar(a1 - 1f), H.Polar(a0 + 1f), y1 + .05f, y1 + .15f, Iron);
                // card drawers on the riser and on the wall over the stage
                for (float cw = a0 + 1.5f; cw < a1 - 1f; cw += 3f)
                {
                    HallBox(at, "KC card drawer", H.StageMid - .02f, cw, (y0 + y1) * .5f, V(.9f, .5f, .04f), Parchment, YardKit.Solid.None);
                    for (float y = y1 + 1.5f; y < 24f; y += 1.6f)
                        HallBox(at, "KC card drawer", H.R - .05f, cw, y, V(1f, .6f, .06f), Parchment, YardKit.Solid.None);
                }
            }
        }

        static void HallGallery(CourseBuilder b)
        {
            RingFloor(b, "KC east gallery", H.CX, H.CZ, H.GalleryIn, H.R, H.Polar(H.GalleryCw1), H.Polar(H.GalleryCw0), H.GalleryY - H.GalleryT, H.GalleryY, Carpet);
            // Its railing, open where the carriers wait (cw 84 .. 96), and closed across its south end.
            ArcWall(b, "KC east gallery railing (north)", H.CX, H.CZ, H.GalleryIn, H.RailT, H.Polar(84f), H.Polar(H.GalleryCw0), H.GalleryY, H.GalleryY + H.Rail);
            ArcWall(b, "KC east gallery railing (south)", H.CX, H.CZ, H.GalleryIn, H.RailT, H.Polar(H.GalleryCw1), H.Polar(96f), H.GalleryY, H.GalleryY + H.Rail);
            HallBox(b.parent, "KC east gallery's end", (H.GalleryIn + H.R) * .5f, H.GalleryCw1 - .3f, H.GalleryY + H.Rail * .5f, V(.15f, H.Rail, H.R - H.GalleryIn), Look.NoClimb, YardKit.Solid.NoClimb);
            var at = b.Group("KC east gallery (pictures)");
            for (float cw = H.GalleryCw0 + 2f; cw < H.GalleryCw1 - 1f; cw += 3f)
                for (float y = H.GalleryY + 1.6f; y < 24f; y += 1.6f)
                    HallBox(at, "KC card drawer", H.R - .05f, cw, y, V(1f, .6f, .06f), Parchment, YardKit.Solid.None);
        }

        // ------------------------------------------------------------------ the document tower

        static void HallTower(CourseBuilder b)
        {
            for (int c = 0; c < 8; c++)
                YardKit.Cylinder(b.parent, "KC tower column", H.At(H.ColumnR, 22.5f + 45f * c, H.TopY * .5f), Vector3.up, H.ColumnD, H.TopY, Iron, YardKit.Solid.NoClimb);
            // The waist (11 m): a ring round the open middle, the carriers' landing east, the reject balcony west.
            RingFloor(b, "KC tower waist", H.CX, H.CZ, H.TowerIn, H.WaistOut, 0f, 360f, H.WaistY - H.DeckT, H.WaistY, Carpet);
            Deck(b, "KC carriers' landing", H.WaistOut - .4f, H.LandingX1, H.LandingZ0, H.LandingZ1, H.WaistY, H.DeckT, Carpet);
            Deck(b, "KC paternoster landing (waist)", H.PaterX1, H.PaterDeckX1 + .3f, H.LandingZ0, H.LandingZ1, H.WaistY, H.DeckT, Carpet);
            Deck(b, "KC reject balcony", H.BalconyX0, H.BalconyX1, H.BalconyZ0, H.BalconyZ1, H.WaistY, H.DeckT);
            ArcWall(b, "KC tower waist railing (inner)", H.CX, H.CZ, H.TowerIn, H.RailT, H.DeckGapPolar, 360f - H.DeckGapPolar, H.WaistY, H.WaistY + H.Rail);
            ArcWall(b, "KC tower waist railing (outer, north)", H.CX, H.CZ, H.WaistOut - H.RailT, H.RailT, 18f, 160f, H.WaistY, H.WaistY + H.Rail);
            ArcWall(b, "KC tower waist railing (outer, south)", H.CX, H.CZ, H.WaistOut - H.RailT, H.RailT, 200f, 342f, H.WaistY, H.WaistY + H.Rail);
            Block(b, "KC reject balcony railing (west)", H.BalconyX0, H.BalconyX0 + H.RailT, H.WaistY, H.WaistY + H.Rail, H.BalconyZ0, H.BalconyZ1);
            Block(b, "KC reject balcony railing (south)", H.BalconyX0, H.BalconyX1, H.WaistY, H.WaistY + H.Rail, H.BalconyZ0, H.BalconyZ0 + H.RailT);
            Block(b, "KC reject balcony railing (north)", H.BalconyX0, H.BalconyX1, H.WaistY, H.WaistY + H.Rail, H.BalconyZ1 - H.RailT, H.BalconyZ1);

            // The top (17.6 m): a third of a ring north round from the paternoster to the tubes; the air pump closes its west end.
            RingFloor(b, "KC tower top", H.CX, H.CZ, H.TowerIn, H.TopOut, H.TopPolar0, H.TopPolar1, H.TopY - H.DeckT, H.TopY, Carpet);
            Deck(b, "KC paternoster landing (top)", H.PaterX1, H.PaterDeckX1 + .3f, H.LandingZ0, H.LandingZ1, H.TopY, H.DeckT, Carpet);
            ArcWall(b, "KC tower top railing (inner)", H.CX, H.CZ, H.TowerIn, H.RailT, H.DeckGapPolar, H.TopPolar1, H.TopY, H.TopY + H.Rail);
            ArcWall(b, "KC tower top railing (outer)", H.CX, H.CZ, H.TopOut - H.RailT, H.RailT, H.TopPolar0, H.MouthGapPolar0, H.TopY, H.TopY + H.Rail);
            ArcWall(b, "KC tower top railing (outer, past the tubes)", H.CX, H.CZ, H.TopOut - H.RailT, H.RailT, H.MouthGapPolar1, H.TopPolar1, H.TopY, H.TopY + H.Rail);
            HallBox(b.parent, "KC tower top's end (south-east)", (H.TowerIn + H.TopOut) * .5f, H.Polar(H.TopPolar0) - .5f, H.TopY + H.Rail * .5f,
                    V(.15f, H.Rail, H.TopOut - H.TowerIn), Look.NoClimb, YardKit.Solid.NoClimb);
            HallBox(b.parent, "KC tower top's end (west)", (H.TowerIn + H.TopOut) * .5f, H.Polar(H.TopPolar1) + .5f, H.TopY + H.Rail * .5f,
                    V(.15f, H.Rail, H.TopOut - H.TowerIn), Look.NoClimb, YardKit.Solid.NoClimb);
            // (Off the tubes' throws: the nearest passes 1.5 m north of it.)
            var pump = H.At(5.6f, H.Polar(H.TopPolar1 - 7f), H.TopY + 1.8f);
            YardKit.Cylinder(b.parent, "KC air pump", pump, Vector3.up, 2.2f, 3.6f, Brass, YardKit.Solid.NoClimb);
            var firstMouth = H.At(H.MouthR, H.MouthCw[0]);
            Look.Sign(b.parent, "공기 펌프", pump + Vector3.up * 2.4f, .5f, Facing(new Vector2(pump.x - firstMouth.x, pump.z - firstMouth.y)));
            var at = b.Group("KC tower (pictures)");
            Picture(at, "KC reject box", V(H.BalconyX0 - .3f, H.WaistY + 2.2f, (H.BalconyZ0 + H.BalconyZ1) * .5f), V(.6f, 2.4f, 3.2f), Brass);
            Look.Sign(b.parent, "반려함", V(H.BalconyX0 + .2f, H.WaistY + 3.8f, (H.BalconyZ0 + H.BalconyZ1) * .5f), .6f, 90f);
            // the iron rings that tie the columns at the waist's and the top's heights
            HallArc(at, "KC tower ring", H.ColumnR - .1f, .2f, 0f, 360f, H.WaistY - 1.2f, H.WaistY - .9f, Iron);
            HallArc(at, "KC tower ring", H.ColumnR - .1f, .2f, 0f, 360f, H.TopY - .7f, H.TopY - .4f, Iron);
            // The camera looks through the tower's columns, decks and railings (12-21: riding the paternoster up past the
            // decks, the camera came in to 0.8 m; the user found it cramped). The air pump stays solid to it.
            foreach (var c in b.parent.GetComponentsInChildren<Collider>(true))
            {
                string n = c.gameObject.name;
                if ((n.StartsWith("KC tower") || n.StartsWith("KC paternoster landing") || n.StartsWith("KC carriers' landing"))
                    && !c.TryGetComponent(out CameraSeeThrough _))
                    c.gameObject.AddComponent<CameraSeeThrough>();
            }
        }

        // ------------------------------------------------------------------ ⑥ the cash carriers

        static void HallCarriers(CourseBuilder b)
        {
            var at = b.Group("KC carriers' wires (pictures)");
            float wireY = H.GalleryY + H.WireOver + .25f;
            for (int i = 0; i < H.WireZ.Length; i++)
            {
                float z = H.WireZ[i];
                YardKit.Cylinder(at, "KC carrier wire", V((H.CarrierTo - .8f + H.R) * .5f, wireY, z), Vector3.right, .05f, H.R - H.CarrierTo + .8f, Iron, YardKit.Solid.None);
                PictureSpan(at, "KC wire's post on the landing", V(H.CarrierTo - .9f, H.WaistY, z - .08f), V(H.CarrierTo - .75f, wireY + .2f, z + .08f), Iron);
                var carrier = new GameObject("KC cash carrier " + (i + 1));
                carrier.transform.SetParent(b.parent, false);
                carrier.transform.localPosition = V(H.CarrierFrom, H.GalleryY + H.HandleOver, z);
                var t = carrier.transform;
                float up = H.WireOver - H.HandleOver;
                Picture(t, "KC carrier's trolley", V(0f, up, 0f), V(.9f, .4f, .45f), Brass);
                Picture(t, "KC carrier's cup", V(0f, up - .5f, 0f), V(.5f, .5f, .5f), Brass);
                Picture(t, "KC carrier's hanger", V(0f, up * .5f, 0f), V(.06f, up, .06f), Iron);
                var handle = YardKit.Cylinder(t, "KC carrier's handle (held)", Vector3.zero, Vector3.forward, H.HandleD, H.HandleL, Look.Climb, YardKit.Solid.GrabOnly).transform;
                // The spring lever at the gallery end (drawn back as the cue, snapping forward as it fires).
                var lever = new GameObject("KC carrier's spring lever " + (i + 1)).transform;
                lever.SetParent(b.parent, false);
                lever.localPosition = V(H.CarrierFrom + 1.4f, wireY, z);
                Picture(lever, "KC lever arm", V(0f, -.7f, 0f), V(.12f, 1.4f, .12f), Brass);
                YardKit.Ball(lever, "KC lever knob", V(0f, -1.4f, 0f), .3f, Brass, YardKit.Solid.None);
                carrier.AddComponent<CashCarrier>().Configure(i, handle, lever);
            }
        }

        // ------------------------------------------------------------------ ⑦ the paternoster

        static void HallPaternoster(CourseBuilder b)
        {
            float w = H.PaterX1 - H.PaterX0, d = H.CabinZ, x = (H.PaterX0 + H.PaterX1) * .5f;
            for (int i = 0; i < H.Cabins; i++)
            {
                Vector2 slot = H.PaterSlot(i);
                var cab = new GameObject("KC paternoster cabin " + (i + 1));
                cab.transform.SetParent(b.parent, false);
                cab.transform.localPosition = V(x, slot.x, slot.y);
                var t = cab.transform;
                // An open cabin: its floor and waist-high rails at the back and the sides, no roof (12-21: the user found the
                // roofed 1.6 x 1.5 m cabins cramped and the camera pulled in). The camera looks through every part of it.
                var floor = YardKit.Box(t, "KC cabin floor", V(0f, -H.CabinFloor * .5f, 0f), V(w, H.CabinFloor, d), Look.Mover, YardKit.Solid.NoClimb);
                floor.AddComponent<CourseFloor>();
                floor.AddComponent<CameraSeeThrough>();
                YardKit.Box(t, "KC cabin back", V(-w * .5f + .05f, H.CabinH * .5f, 0f), V(.1f, H.CabinH, d), Look.Mover, YardKit.Solid.NoClimb).AddComponent<CameraSeeThrough>();
                YardKit.Box(t, "KC cabin side", V(0f, H.CabinH * .5f, -d * .5f + .04f), V(w, H.CabinH, .08f), Look.Mover, YardKit.Solid.NoClimb).AddComponent<CameraSeeThrough>();
                YardKit.Box(t, "KC cabin side", V(0f, H.CabinH * .5f, d * .5f - .04f), V(w, H.CabinH, .08f), Look.Mover, YardKit.Solid.NoClimb).AddComponent<CameraSeeThrough>();
                // its hanging frame (pictures): two straps up to the chain over it
                foreach (float s in new[] { -1f, 1f })
                    Picture(t, "KC cabin strap", V(-w * .5f + .1f, H.PaterStep * .5f, s * (d * .5f - .1f)), V(.06f, H.PaterStep - .3f, .06f), Iron);
                cab.AddComponent<PaternosterCabin>().Configure(i);
            }
            var at = b.Group("KC paternoster (pictures)");
            float low = H.PaterLow - .6f, high = H.PaterSlot(H.PaterLevels - 1).x + H.PaterStep + .3f;
            foreach (float px in new[] { H.PaterX0 - .1f, H.PaterX1 + .1f })
                foreach (float pz in new[] { H.PaterUpZ - d * .5f - .1f, H.PaterDownZ + d * .5f + .1f })
                    PictureSpan(at, "KC paternoster post", V(px - .06f, low, pz - .06f), V(px + .06f, high, pz + .06f), Iron);
            foreach (float y in new[] { low + .2f, high - .2f })
                YardKit.Cylinder(at, "KC paternoster sprocket", V(H.PaterX0 - .2f, y, (H.PaterUpZ + H.PaterDownZ) * .5f), Vector3.right, 2.2f, .12f, Brass, YardKit.Solid.None);
            Look.Sign(b.parent, "↑ 파터노스터 ↓", V(H.PaterDeckX1 + .2f, H.WaistY + 2.6f, (H.PaterUpZ + H.PaterDownZ) * .5f), .5f, -90f);
        }

        // ------------------------------------------------------------------ ⑧ the pneumatic tubes and the sorting box

        static void HallTubes(CourseBuilder b)
        {
            var at = b.Group("KC pneumatic tubes (pictures)");
            var mouths = new Vector3[H.MouthCw.Length];
            var yaws = new float[H.MouthCw.Length];
            float mid = H.HipsUp + H.TubeLift;   // the tube's middle over the floor
            for (int m = 0; m < H.MouthCw.Length; m++)
            {
                float cw = H.MouthCw[m];
                mouths[m] = H.At(H.MouthR, cw, H.TopY);
                yaws[m] = cw;
                var mouth = new GameObject("KC tube mouth " + (m + 1)).transform;
                mouth.SetParent(b.parent, false);
                mouth.localPosition = mouths[m];
                mouth.localRotation = Quaternion.Euler(0f, cw, 0f);   // local z out along the radius, x along the ring
                // Pictures only: nothing may stand in the way in (the mouths tile the platform's edge between the railings,
                // so whoever steps out there is taken by one of them). The bell faces the walkway; the glass starts in it.
                YardKit.Ring(mouth, "KC mouth's bell", V(0f, mid, -.15f), Vector3.forward, H.TubeD * .5f + .14f, .18f, .4f, 20, Brass, YardKit.Solid.None);
                PictureSpan(mouth, "KC mouth's grate", V(-H.MouthW * .5f, .005f, -H.MouthD * .5f), V(H.MouthW * .5f, .02f, H.MouthD * .5f), Iron);
                Look.Sign(mouth, (m + 1).ToString(), V(0f, mid + H.TubeD * .5f + .8f, -.1f), .9f, 0f);
                TubeAlong(at, "KC tube " + (m + 1), H.TubeIn(m));
            }
            var works = new GameObject("KC pneumatic tubes' works");
            works.transform.SetParent(b.parent, false);
            works.AddComponent<TubeWorks>().Configure(mouths, yaws);
            // The sorting box hung between the tower and the King's room (a picture: the three tubes go into it, two come out).
            Vector3 lo = H.SorterMin, hi = H.SorterMax;
            PictureSpan(at, "KC sorting box", lo, hi, Brass);
            PictureSpan(at, "KC sorting box's band", V(lo.x - .03f, lo.y + 1.2f, lo.z - .03f), V(hi.x + .03f, lo.y + 1.5f, hi.z + .03f), Iron);
            foreach (float x in new[] { lo.x + .6f, hi.x - .6f })
                PictureSpan(at, "KC sorting box's chain", V(x - .05f, hi.y, (lo.z + hi.z) * .5f - .05f), V(x + .05f, H.Top, (lo.z + hi.z) * .5f + .05f), Iron);
            Look.Sign(b.parent, "분류함", V((lo.x + hi.x) * .5f, hi.y + .7f, lo.z - .05f), .8f, 0f);
            Vector3[] king = H.TubeToKing(), reject = H.TubeToReject();
            TubeAlong(at, "KC tube to the King's room", king);
            TubeAlong(at, "KC tube to the reject balcony", reject);
            foreach (var way in new[] { king, reject })
            {
                Vector3 end = way[way.Length - 1], d = end - way[way.Length - 2];
                YardKit.Ring(at, "KC tube's outlet", end + Vector3.up * H.TubeLift, d, H.TubeD * .5f + .14f, .18f, .4f, 20, Brass, YardKit.Solid.None);
            }
        }

        // ------------------------------------------------------------------ the King's room (22 m)

        static void HallKingsRoom(CourseBuilder b)
        {
            HallMass(b, "KC King's room", HallDisc(H.R, -H.KingX, H.KingX, H.KingZ0, 80f), H.KingY - H.KingT, H.KingY, Carpet);
            // the threshold through the wall to the exit
            float doorHalf = (H.R + H.WallT) * Mathf.Tan(H.DoorHalfDeg * Mathf.Deg2Rad) - .1f;
            Deck(b, "KC King's door threshold", -doorHalf, doorHalf, H.CZ + H.R - 1f, H.Exit.z, H.KingY, H.KingT, Carpet);
            // railings: east of the tube's outlet along the front, and both sides
            Block(b, "KC King's room railing (front)", -.5f, H.KingX, H.KingY, H.KingY + H.KingRail, H.KingZ0, H.KingZ0 + .15f);
            Block(b, "KC King's room railing (west)", -H.KingX, -H.KingX + .15f, H.KingY, H.KingY + H.KingRail, H.KingZ0 + 2.6f, 55f);
            Block(b, "KC King's room railing (east)", H.KingX - .15f, H.KingX, H.KingY, H.KingY + H.KingRail, H.KingZ0, 55f);
            Block(b, "KC King's desk", 2.5f, 6f, H.KingY, H.KingY + 1.1f, 52.5f, 54.2f).GetComponent<Renderer>().sharedMaterial = Wood;
            var at = b.Group("KC King's room (pictures)");
            Picture(at, "KC the King's seal and papers", V(4.25f, H.KingY + 1.16f, 53.35f), V(2.4f, .1f, 1.1f), Paper);
            Picture(at, "KC the King's empty chair", V(4.25f, H.KingY + 1.4f, 54.8f), V(1.4f, 2.8f, .6f), Velvet);
            Look.Sign(b.parent, "국왕의 방 → 출구", V(0f, H.KingY + 3.6f, H.CZ + H.R - .6f), .9f);
        }

        // ------------------------------------------------------------------ the way: arrows and carpets, signs

        static void HallWay(CourseBuilder b)
        {
            var at = b.Group("KC the way");
            void Lay(params Vector3[] points)
            {
                for (int i = 1; i < points.Length; i++)
                {
                    Vector3 from = points[i - 1], to = points[i], d = to - from;
                    d.y = 0f;
                    float length = d.magnitude;
                    if (length < .05f) continue;
                    var turn = Quaternion.LookRotation(d / length, Vector3.up);
                    for (float s = 1.2f; s < length - .4f; s += 3.5f)
                        Chevron(at, Vector3.Lerp(from, to, s / length) + V(0f, .03f, 0f), turn);
                }
            }
            Lay(V(0f, 0f, .5f), V(0f, 0f, 6f));
            Lay(V(0f, 0f, 21f), V(0f, 0f, H.FenceZ - .3f));
            Lay(V(CrestX1 + .6f, H.BoardTop, 53.4f), V(7f, H.BoardTop, 53.4f));
            for (int k = 0; k < 3; k++)
            {
                float y = H.StageY(k), mid = (H.StageIn + H.StageMid) * .5f;
                Lay(H.At(mid, H.StageCw[k] + 1f, y), H.At(mid, H.StageCw[k] + 9f, y), H.At(mid, H.StageCw[k + 1] - 1f, y));
            }
            Lay(H.At(23.5f, H.GalleryCw0 + 1f, H.GalleryY), H.At(23.5f, 80f, H.GalleryY), H.At(22f, 88f, H.GalleryY));
            Lay(V(H.LandingX1 - .3f, H.WaistY, 30f), V(H.PaterDeckX1 + .2f, H.WaistY, 30f));
            Lay(H.At(5.9f, 255f, H.WaistY), H.At(5.9f, 210f, H.WaistY), H.At(5.9f, 160f, H.WaistY), H.At(5.9f, 115f, H.WaistY));
            Lay(H.At(6f, 80f, H.TopY), H.At(6f, 45f, H.TopY), H.At(6.2f, H.MouthCw[1] + 6f, H.TopY));
            Lay(V(-2.5f, H.KingY, 51f), V(0f, H.KingY, 53.5f), V(0f, H.KingY, H.CZ + H.R - .4f));

            Look.Sign(b.parent, "1. 이동식 서가: 손바퀴가 돌면 곧 통로가 옮겨 간다 · 닫히는 통로에 있으면 밖으로 튕겨 나간다", V(0f, H.ShelfH + 1.6f, H.BankZ0[0] - .4f), .7f);
            Look.Sign(b.parent, "2. 접수 롤러: 롤러 밑은 배를 깔고 다이빙 · 천공기가 내려올 때 밑에 있으면 뒤로 튕긴다", V(0f, 4.4f, H.FenceZ - .4f), .7f);
            Look.Sign(b.parent, "3. 주판 다리: 셈 지레가 알을 한 칸씩 민다 · 알에서 알로 건너뛸 것", V(0f, H.BeltTop + 3.4f, H.SouthLandZ1 - .2f), .7f);
            Look.Sign(b.parent, "4. 순번판: 번호가 넘어가며 칸이 차례로 나온다 · 나온 칸을 밟고 오를 것", V(-1f, H.BoardTop + 3.4f, H.BoardZ - .3f), .6f);
            Look.Sign(b.parent, "5. 굴림 사다리: 벽을 오가는 사다리를 잡고(우클릭) 한 단씩 오를 것", H.At(23.4f, H.StageCw[0] + 3f, H.BoardTop + 3.4f), .6f, H.StageCw[0] + 3f + 90f);
            Look.Sign(b.parent, "6. 전표 운반차: 지레가 당겨지면 곧 쏜다 · 손잡이를 잡고(우클릭) 탑으로", V(23f, H.GalleryY + 3.2f, 26.6f), .6f, 180f);
            Look.Sign(b.parent, "7. 파터노스터: 칸은 멈추지 않는다 · 바닥이 맞을 때 타고 꼭대기에서 내릴 것", H.At(6.2f, 105f, H.WaistY + 3.2f), .55f, -90f);
            Look.Sign(b.parent, "8. 기송관: 입에 들어가면 빨려 간다 · 틀린 관은 반려함으로", H.At(5.8f, 62f, H.TopY + 2.6f), .55f, Facing(new Vector2(-Mathf.Cos(62f * Mathf.Deg2Rad), Mathf.Sin(62f * Mathf.Deg2Rad))));
        }

        // ------------------------------------------------------------------ checkpoints, the floors that end a run, the path, the beats

        public const string HallBeatShelves = "1 이동식 서가", HallBeatBelt = "2 접수 롤러", HallBeatAbacus = "3 주판 다리", HallBeatBoard = "4 순번판",
                            HallBeatLadders = "5 굴림 사다리", HallBeatCarriers = "6 전표 운반차", HallBeatPaternoster = "7 파터노스터",
                            HallBeatTubes = "8 기송관", HallBeatKing = "9 국왕의 방";

        static void HallCourse(CourseBuilder b)
        {
            CourseBuilder.CheckpointBox(b.Checkpoint(0, V(0f, 0f, 1f), 0f, 5f), Vector3.zero, V(6f, 3f, 2f));                                     // the vestibule
            CourseBuilder.CoverFloor(b.Checkpoint(1, V(0f, 0f, 21.6f), 0f, 10f), H.BankX0, H.BankX1, H.BankZ0[1] + H.BankD + .3f, H.FenceZ);    // past the shelves
            CourseBuilder.CoverFloor(b.Checkpoint(2, V(0f, H.BeltTop, 37.8f), 0f, 8f), -H.LandHalf, H.LandHalf, H.BeltZ1, H.SouthLandZ1);        // the belt's landing
            CourseBuilder.CoverFloor(b.Checkpoint(3, V(-4f, H.BeltTop, 51.5f), 90f, 2f), -H.NorthLandHalf, H.NorthLandHalf, H.NorthLandZ0, H.BoardZ - .25f);   // the board's foot
            CourseBuilder.CoverFloor(b.Checkpoint(4, V(5f, H.BoardTop, 53.8f), 90f, 2.4f), CrestX1, H.BoardX1, H.BoardZ, H.CZ + H.R);         // the board's top
            CourseBuilder.CoverFloor(b.Checkpoint(5, V(23.1f, H.GalleryY, 34.1f), 180f, 3f), 19.4f, H.R, 25.4f, 39.8f);                       // the east gallery
            CourseBuilder.CoverFloor(b.Checkpoint(6, V(5.9f, H.WaistY, 33f), 180f, 2f), H.BalconyX0, H.LandingX1, H.CZ - H.WaistOut - .2f, H.CZ + H.WaistOut + .2f);   // the waist
            CourseBuilder.CoverFloor(b.Checkpoint(7, V(0f, H.KingY, 52.5f), 0f, 6f), -H.KingX, H.KingX, H.KingZ0, H.Exit.z);                    // the King's room

            b.Trigger<KillVolume>("KC kill volume (deep)", V(-40f, -14f, -12f), V(40f, -12f, 70f));
            // North of the fence the hall's floor is dark and ends a run (1.5 s): off the abacus, the board, the ladders,
            // the gallery, a carrier, the tower.
            float g = H.BeltHalf + H.GuardT;
            b.Trigger<KillVolume>("KC dark floor (west, 1.5 s)", V(-H.R, -.2f, H.FenceZ + .45f), V(-g, 1.2f, H.CZ + H.R)).SetRespawnDelay(1.5f);
            b.Trigger<KillVolume>("KC dark floor (east, 1.5 s)", V(g, -.2f, H.FenceZ + .45f), V(H.R, 1.2f, H.CZ + H.R)).SetRespawnDelay(1.5f);
            b.Trigger<KillVolume>("KC dark floor (under the abacus, 1.5 s)", V(-g, -.2f, H.SouthLandZ1 + .05f), V(g, 1.2f, H.NorthLandZ0 - .05f)).SetRespawnDelay(1.5f);

            void Gap(string name, Vector3 min, Vector3 max, string why)
            {
                var go = new GameObject(name);
                go.transform.SetParent(b.parent, false);
                go.transform.localPosition = (min + max) * .5f;
                go.AddComponent<IntendedGap>().Configure(max - min, why);
            }
            Gap("KC the carriers' run", V(H.LandingX1, 10f, 28f), V(21.5f, 15f, 32f), "전표 운반차에 매달려 벽 회랑(11 m)에서 탑 허리로");
            Gap("KC the tubes to the sorting box", V(-4f, 17f, 36.5f), V(4.6f, 24f, H.SorterMax.z), "기송관을 타고 공중의 분류함으로");
            Gap("KC the tube to the King's room", V(-3.5f, 20.5f, 42.5f), V(0f, 24f, H.KingLand.z), "분류함에서 관을 타고 국왕의 방(22 m)으로");
            Gap("KC the tube to the reject balcony", V(-10.5f, 10.5f, 29.5f), V(0f, 23f, 45f), "분류함에서 관을 타고 반려 발코니(11 m)로");
            HallRoute(b);
        }

        static void HallRoute(CourseBuilder b)
        {
            var route = new List<Vector3>();
            var legs = new List<string>();
            void P(string beat, Vector3 p)
            {
                route.Add(p);
                legs.Add(beat);
            }
            P(HallBeatShelves, V(0f, 0f, 0f));
            P(HallBeatShelves, V(0f, 0f, 6.5f));
            P(HallBeatShelves, V(0f, 0f, 14f));
            P(HallBeatShelves, V(0f, 0f, 21.5f));
            P(HallBeatBelt, V(0f, 0f, H.FenceZ));
            P(HallBeatBelt, H.BeltAt(H.BeltLength));
            P(HallBeatAbacus, V(0f, H.BeltTop, H.SouthLandZ1 - .4f));
            P(HallBeatAbacus, V(0f, H.BeltTop, H.NorthLandZ0 + .6f));
            P(HallBeatBoard, V(H.FlapX(0), H.FlapTop(0), H.BoardZ - .8f));
            P(HallBeatBoard, V(H.FlapX(H.Flaps - 1), H.BoardTop, H.BoardZ - .8f));
            P(HallBeatBoard, V(5f, H.BoardTop, 53.4f));
            float mid = (H.StageIn + H.StageMid) * .5f, high = (H.StageMid + H.R) * .5f;
            for (int k = 0; k < 3; k++)
            {
                P(HallBeatLadders, H.At(mid, H.StageCw[k] + 2f, H.StageY(k)));
                P(HallBeatLadders, H.At(mid, H.StageCw[k] + 9f, H.StageY(k)));
                P(HallBeatLadders, H.At(high, H.StageCw[k] + 10f, H.StageY(k + 1)));
                P(HallBeatLadders, H.At(high, H.StageCw[k + 1] - 1f, H.StageY(k + 1)));
            }
            P(HallBeatCarriers, H.At(23.5f, 80f, H.GalleryY));
            P(HallBeatCarriers, V(H.CarrierFrom, H.GalleryY, H.WireZ[0]));
            P(HallBeatCarriers, V(H.CarrierTo, H.GalleryY, H.WireZ[0]));
            P(HallBeatCarriers, V(H.CarrierLandX, H.WaistY, H.WireZ[0]));
            P(HallBeatPaternoster, V(H.PaterDeckX1, H.WaistY, H.PaterUpZ));
            P(HallBeatPaternoster, V((H.PaterX0 + H.PaterX1) * .5f, H.WaistY, H.PaterUpZ));
            P(HallBeatPaternoster, V((H.PaterX0 + H.PaterX1) * .5f, H.TopY, H.PaterUpZ));
            P(HallBeatTubes, V(H.PaterDeckX1, H.TopY, H.PaterUpZ));
            P(HallBeatTubes, H.At(6f, 50f, H.TopY));
            P(HallBeatTubes, H.At(6f, 20f, H.TopY));
            P(HallBeatTubes, H.At(H.MouthR, H.MouthCw[1], H.TopY));
            P(HallBeatTubes, H.SorterHips - Vector3.up * H.HipsUp);
            P(HallBeatKing, H.KingOutlet - Vector3.up * H.HipsUp);
            P(HallBeatKing, H.KingLand);
            P(HallBeatKing, V(0f, H.KingY, 53.5f));
            P(HallBeatKing, H.Exit);
            var go = new GameObject("ProgressPath");
            go.transform.SetParent(b.parent, false);
            var points = route.ToArray();
            go.AddComponent<ProgressPath>().Configure(points, (Vector3[])points.Clone(), legs.ToArray());
        }

        // Areas for the HUD, the CSV and the loading camera; the first that holds a pawn wins.
        public static SectionBeat[] HallBeats()
        {
            SectionBeat Beat(string name, float x0, float y0, float z0, float x1, float y1, float z1) => new SectionBeat(name, V(x0, y0, z0), V(x1, y1, z1));
            return new[]
            {
                Beat(HallBeatKing, -H.KingX - .5f, H.KingY - .5f, H.KingZ0 - .5f, H.KingX + .5f, H.KingY + 6f, H.Exit.z + .5f),
                Beat(HallBeatPaternoster, H.PaterX0 - .3f, H.PaterLow - 1f, H.LandingZ0 - .2f, H.PaterDeckX1 + .4f, H.TopY + 4.5f, H.LandingZ1 + .2f),
                Beat(HallBeatTubes, -17f, H.TopY - .5f, 22f, 8.5f, 27f, 40f),
                Beat(HallBeatLadders, 5.2f, H.BoardTop - .5f, 39f, H.R + .5f, H.GalleryY + 1.5f, H.CZ + H.R),
                Beat(HallBeatCarriers, -12f, H.WaistY - .6f, 22f, H.R + .5f, 16f, 40f),
                Beat(HallBeatBoard, H.BoardX0 - .5f, H.BeltTop - .5f, H.NorthLandZ0 - .2f, H.BoardX1 + .5f, H.BoardTop + 2f, H.CZ + H.R),
                Beat(HallBeatAbacus, -H.AbacusRail - .5f, H.BeltTop - 1.5f, H.SouthLandZ1, H.AbacusRail + .5f, H.BeltTop + 3f, H.NorthLandZ0),
                Beat(HallBeatBelt, -H.LandHalf - .5f, -.5f, H.FenceZ - .5f, H.LandHalf + .5f, 6f, H.SouthLandZ1),
                Beat(HallBeatShelves, -H.R - 1f, -.5f, -1f, H.R + 1f, 6f, H.FenceZ - .5f),
            };
        }
    }
}
