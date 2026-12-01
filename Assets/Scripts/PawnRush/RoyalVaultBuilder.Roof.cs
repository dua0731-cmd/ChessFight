using UnityEngine;
using R = ChessFight.Network.RoyalVaultRules;
using Solid = ChessFight.PawnRush.YardKit.Solid;

namespace ChessFight.PawnRush
{
    // Beat roof of the royal vault (R928, spec v6 4, F): the floors on the vault block (the Climb partial's) at Roof - the
    // apron over the climb face (CP4) and the walk, RoofWalkX0..RoofWalkX1, on to its open north edge RoofZ1, a Roof - Terrace
    // drop onto the terrace (the Terrace partial) - and the gauntlet on the walk: RoofCellCount cells with a RoofJoint railed
    // on both sides before, between and after them, each cell with its device on side RoofCellSide[c] (RoofEdgeAt) and its
    // other edge open over the pit, toward which the device throws (a fall respawns at CP4): a drawer's cabinet on its plinth
    // (V08: the drawer sweeps the walk's whole width) or a wind jet's wall (V21: VaultWindJet blows across the cell).
    //   D1 cabinet west, W1 jet east, D2 cabinet east, W2 jet west, D3 cabinet west (the Rules' table)
    // The gauntlet's cues (RoofCues: the drawers' and the jets' lamps, the jets' streaks, the drop's lip) stand at the end of
    // this file; the Cues partial calls them, last.
    public static partial class RoyalVaultBuilder
    {
        static void Roof(CourseBuilder b, Transform section)
        {
            RoofFloors(b);
            for (int c = 0; c < R.RoofCellCount; c++)
            {
                int device = RoofDevice(c);
                if (device < 0) Debug.LogError("[왕실 금고실] 지붕 칸 " + (c + 1) + "의 장치(서랍 또는 바람 분사기)가 규칙에 없습니다");
                else if (R.RoofCellWind[c]) WindJetCell(b, device);
                else RoofCabinet(b, device);
            }
        }

        // The device of cell c, from the Rules' tables: the drawer whose DrawerCell it is or, in a wind cell (RoofCellWind), the
        // jet whose WindCell it is, on the cell's side (RoofCellSide); -1 if there is none. The cell's edges must be what
        // RoofEdgeAt says: that device's on its side, open on the other.
        static int RoofDevice(int c)
        {
            int side = R.RoofCellSide[c], found = -1;
            bool wind = R.RoofCellWind[c];
            int[] cells = wind ? R.WindCell : R.DrawerCell, sides = wind ? R.WindSide : R.DrawerSide;
            for (int i = 0; i < cells.Length; i++)
                if (cells[i] == c && sides[i] == side) found = i;
            double z = (R.RoofCellZ0(c) + R.RoofCellZ1(c)) / 2;
            if (R.RoofEdgeAt(z, side) != (wind ? R.RoofEdge.Jet : R.RoofEdge.Cabinet) || R.RoofEdgeAt(z, -side) != R.RoofEdge.Open)
                Debug.LogError("[왕실 금고실] 지붕 칸 " + (c + 1) + "의 가장자리가 RoofEdgeAt과 맞지 않습니다");
            return found;
        }

        // The x of the walk's edge on `side` (SideWest -1, SideEast +1).
        static float RoofEdgeX(int side) => F(R.RoofWalkX + side * R.RoofWalkHalf);

        // ------------------------------------------------------------------ the floors and their rails

        // R928 (v6 4): the apron (Names.Apron, CP4), x ApronX0..ApronX1 from the climb face's top (ApronZ0) to ApronZ1, and
        // the walk (Names.RoofWalk), x RoofWalkX0..RoofWalkX1 from ApronZ1 to RoofZ1: SlabDeep slabs on the vault block. Rails
        // just outside their edges, over the pit: the apron's west and east ones from the plates' front (ClimbFaceFrontZ: they
        // stand on the face's cheeks) to past its north edge, its north ones beside the walk (to a rail's thickness short of it:
        // the walk's first joint rails stand there); the apron's south edge is the face's top, where the climb tops out. On the
        // walk, a joint RoofJoint long before, between and after the cells, railed on both sides (RoofEdgeAt: Rail); a cell's
        // edges are its device's (RoofCabinet, WindJetCell) and open; the north edge is open. The last joint's rails reach down
        // only to the terrace's south rails' tops (Roof - Terrace - RailTall under the walk), on which they stand.
        static void RoofFloors(CourseBuilder b)
        {
            float roof = F(R.Roof), rail = F(R.RailThick), ax0 = F(R.ApronX0), ax1 = F(R.ApronX1), az1 = F(R.ApronZ1);
            float wx0 = F(R.RoofWalkX0), wx1 = F(R.RoofWalkX1), north = F(R.RoofZ1), face = F(R.ClimbFaceFrontZ);
            Slab(b, Names.Apron, ax0, ax1, F(R.ApronZ0), az1, roof);
            Slab(b, Names.RoofWalk, wx0, wx1, az1, north, roof);
            Rail(b, "RV rail apron W", ax0 - rail, ax0, face, az1 + rail, roof);
            Rail(b, "RV rail apron E", ax1, ax1 + rail, face, az1 + rail, roof);
            Rail(b, "RV rail apron N-W", ax0, wx0 - rail, az1, az1 + rail, roof);
            Rail(b, "RV rail apron N-E", wx1 + rail, ax1, az1, az1 + rail, roof);
            for (int j = 0; j <= R.RoofCellCount; j++)
            {
                float z0 = j == 0 ? az1 : F(R.RoofCellZ1(j - 1)), z1 = j < R.RoofCellCount ? F(R.RoofCellZ0(j)) : north;
                double middle = (z0 + z1) * .5;
                if (R.RoofEdgeAt(middle, R.SideWest) != R.RoofEdge.Rail || R.RoofEdgeAt(middle, R.SideEast) != R.RoofEdge.Rail)
                    Debug.LogError("[왕실 금고실] 지붕 길의 이음 " + (j + 1) + "(z " + z0 + ".." + z1 + ")이 RoofEdgeAt의 난간 자리와 맞지 않습니다");
                float below = j < R.RoofCellCount ? SlabDeep : F(R.Roof - R.Terrace - R.RailTall);
                string name = "RV rail roof joint " + (j + 1);
                Rail(b, name + " W", wx0 - rail, wx0, z0, z1, roof, below);
                Rail(b, name + " E", wx1, wx1 + rail, z0, z1, roof, below);
            }
        }

        // ------------------------------------------------------------------ V08 the roof drawers

        // R928 (v6 4): drawer i's cell. Its cabinet (Names.Cabinet: CabinetDeep from the walk's edge on side DrawerSide[i]
        // outwards, CabinetTall over the walk, the cell's length; NoClimb) closes that edge, on a NoClimb plinth down to
        // VaultBlockBottom (the deep vault's pier under it is a picture). Pictures on it: CabinetLook.
        // The drawer (R725's, one a side now): a VaultMover root (Names.RoofDrawer) sliding DrawerTravel across the walk, toward
        // the cell's open edge, by DrawerOut, carrying its box (Names.RoofDrawerBox: the travel by RoofDrawerTall by DrawerLong,
        // RoofDrawerLift over the walk, NoClimb, seen through while it moves) and its one shell. In, the box lies in the cabinet,
        // its face flush with the cabinet's on the walk's edge; out, its face stands on the open edge - never past it - and the
        // box covers the walk's whole width. The hit (R725's) knocks down whoever its face comes at at 3 m/s or more (the face
        // cruises at 5.2 m/s; the ramps' slow ends do not hit) and pushes along the stroke, low, off the open edge into the pit
        // (CP4). R725 fun pass: the knockdown (DrawerKnockdown) makes a sweep cost what it was modelled to cost. No `solid`:
        // YardImpact lets a body it knocks down through `solid` only, and a box sliding through a body reads as passing through
        // (R684); the face carries the floored pawn off the open edge itself, where its stroke ends, with nothing to pinch it
        // against. Facing then judges by the shell's own box, reaching DrawerShellBeyond ahead of the face (0.1 m larger
        // across): a body in the drawer's way is first met by that box's leading face, coming at it at the drawer's speed,
        // standing or lying. A face slower than the knockdown does not hit at all (minSpeed), so every drawer hit knocks down.
        // The drawer's face lamp and the cabinet's end lamps are RoofCues'.
        const float RoofDrawerTall = 1.8f, RoofDrawerLift = .05f;

        static void RoofCabinet(CourseBuilder b, int i)
        {
            int d = i;   // copied: the lambda keeps its own
            int side = R.DrawerSide[d], cell = R.DrawerCell[d];
            float roof = F(R.Roof), edge = RoofEdgeX(side), back = edge + side * F(R.CabinetDeep), z0 = F(R.RoofCellZ0(cell)), z1 = F(R.RoofCellZ1(cell));
            float x0 = Mathf.Min(edge, back), x1 = Mathf.Max(edge, back);
            Block(b, Names.Cabinet(d), x0, x1, roof, roof + F(R.CabinetTall), z0, z1);
            Block(b, Names.Cabinet(d) + " plinth", x0, x1, F(R.VaultBlockBottom), roof, z0, z1);
            CabinetLook(b, d, side, edge, back, z0, z1);

            float travel = F(R.DrawerTravel), length = F(R.DrawerLong), reach = F(R.DrawerShellBeyond);
            var root = Root(b, Names.RoofDrawer(d), V(edge + side * travel * .5f, roof + RoofDrawerLift + RoofDrawerTall * .5f, F(R.DrawerZ[d])));
            root.gameObject.AddComponent<VaultMover>().Configure(V(-side * travel, 0f, 0f), t => R.DrawerOut(d, t));
            var box = Part(root, Names.RoofDrawerBox, Vector3.zero, V(travel, RoofDrawerTall, length), Solid.NoClimb);
            SeeThrough(box);   // VaultMover: on while moving
            Part(root, "RV roof drawer handle", V(-side * (travel * .5f + .09f), .45f, 0f), V(.08f, .14f, .9f), Solid.None);
            var impact = YardKit.Shell(root, Names.Hit(Names.RoofDrawer(d)), V(-side * reach * .5f, 0f, 0f), V(travel + reach, RoofDrawerTall + .1f, length + .1f), 3f);
            impact.knockdownSpeed = 3f;
            // R725 review: a pawn hugging the cabinet was met while the face was still slow, only staggered, then shoved by the
            // box for about 0.4 s before the knockdown came; with no hit below the knockdown speed the box alone moves it at most
            // 0.21 m in the stroke's first 0.14 s, then the face, at 3 m/s, knocks it down.
            impact.minSpeed = impact.knockdownSpeed;
            impact.knockdownSeconds = F(R.DrawerKnockdown);
            impact.speedScale = .4f;
            impact.maxPush = 5f;
            impact.lift = .3f;
            impact.alongShare = 1f;   // along the stroke, off the open edge
            impact.replaceSpeed = true;
            impact.cooldown = .6f;
        }

        // The art's chest of drawers: a frame round the drawer's opening on the face toward the walk, a false drawer with its
        // knob over it and a cornice on top. Pictures, standing at most 0.2 m off the face into the walk (the cornice, over
        // every head).
        static void CabinetLook(CourseBuilder b, int i, int side, float edge, float back, float z0, float z1)
        {
            string name = Names.Cabinet(i);
            float roof = F(R.Roof), top = roof + F(R.CabinetTall), half = F(R.DrawerLong) * .5f, z = F(R.DrawerZ[i]), opening = roof + RoofDrawerLift + RoofDrawerTall;
            float frame = edge - side * .06f, front = edge - side * .04f, knob = edge - side * .14f, cornice = edge - side * .2f, rear = back + side * .2f;
            float f0 = Mathf.Min(edge, frame), f1 = Mathf.Max(edge, frame);
            Picture(b, name + " frame", V(f0, opening, z - half - .1f), V(f1, opening + .1f, z + half + .1f));
            Picture(b, name + " frame", V(f0, roof, z - half - .1f), V(f1, opening, z - half));
            Picture(b, name + " frame", V(f0, roof, z + half), V(f1, opening, z + half + .1f));
            Picture(b, name + " false drawer", V(Mathf.Min(edge, front), opening + .3f, z - half), V(Mathf.Max(edge, front), top - .35f, z + half));
            float knobY = (opening + .3f + top - .35f) * .5f;
            Picture(b, name + " knob", V(Mathf.Min(front, knob), knobY - .08f, z - .3f), V(Mathf.Max(front, knob), knobY + .08f, z + .3f));
            Picture(b, name + " cornice", V(Mathf.Min(cornice, rear), top, z0 - .2f), V(Mathf.Max(cornice, rear), top + .25f, z1 + .2f));
        }

        // ------------------------------------------------------------------ V21 the wind jets

        // R928 (v6 4): jet i's cell. Its wall (Names.WindWall: WindWallThick on the walk's edge on side WindSide[i] outwards,
        // WindWallTall over the walk, the cell's length, from VaultBlockBottom up; NoClimb) closes that edge; behind it a solid
        // NoClimb housing WindHousingDeep deep (the fan's case: a little lower than the wall and WindHousingInset shorter at
        // either end), on which the deep vault's pier under it is reckoned; WindNozzleRows by WindNozzleColumns nozzles on the
        // wall's face (rings standing WindNozzleProud off it, pictures: they narrow no box). The wind (Names.WindJet): a
        // VaultWindJet on a trigger box over the cell by the walk's width by WindBoxTall from the walk's top, blowing along
        // WindDirection(i) - away from the wall, toward the cell's open edge (WindBlow). Its lamps and its streaks are RoofCues'
        // (the streaks are handed to its Configure there).
        const float WindHousingDeep = 2.4f, WindHousingTop = 2.6f, WindHousingInset = .25f;
        const int WindNozzleRows = 2, WindNozzleColumns = 3;
        const float WindNozzleEvery = 1f, WindNozzleLow = .75f, WindNozzleHigh = 1.75f, WindNozzleRadius = .32f, WindNozzleBand = .1f, WindNozzleProud = .1f;

        static void WindJetCell(CourseBuilder b, int i)
        {
            int side = R.WindSide[i];
            float roof = F(R.Roof), bottom = F(R.VaultBlockBottom), edge = RoofEdgeX(side), wall = edge + side * F(R.WindWallThick), back = wall + side * WindHousingDeep;
            float z0 = F(R.WindZ0(i)), z1 = F(R.WindZ1(i));
            string name = Names.WindWall(i);
            Block(b, name, Mathf.Min(edge, wall), Mathf.Max(edge, wall), bottom, roof + F(R.WindWallTall), z0, z1);
            Block(b, name + " housing", Mathf.Min(wall, back), Mathf.Max(wall, back), bottom, roof + WindHousingTop, z0 + WindHousingInset, z1 - WindHousingInset);
            for (int n = 0; n < WindNozzleRows * WindNozzleColumns; n++)
                YardKit.Ring(b.parent, name + " nozzle", WindNozzle(i, n) - V(side * WindNozzleProud * .5f, 0f, 0f), Vector3.right, WindNozzleRadius, WindNozzleBand,
                             WindNozzleProud, 12, RoyalVaultLook.Greybox, Solid.None);
            b.Trigger<VaultWindJet>(Names.WindJet(i), V(F(R.RoofWalkX0), roof, z0), V(F(R.RoofWalkX1), roof + F(R.WindBoxTall), z1)).Configure(i, WindBlow(i));
        }

        // Nozzle n of jet i (row n / WindNozzleColumns from the bottom, column n % WindNozzleColumns from the south): its
        // middle on the wall's face, the walk's edge, the columns centred on the cell.
        static Vector3 WindNozzle(int i, int n)
        {
            float z = F((R.WindZ0(i) + R.WindZ1(i)) / 2) + (n % WindNozzleColumns - (WindNozzleColumns - 1) * .5f) * WindNozzleEvery;
            return V(RoofEdgeX(R.WindSide[i]), F(R.Roof) + (n / WindNozzleColumns == 0 ? WindNozzleLow : WindNozzleHigh), z);
        }

        // The wind's way in the jet's frame (its box stands square to the section): along x, WindDirection.
        static Vector3 WindBlow(int i) => V(R.WindDirection(i), 0f, 0f);

        // ------------------------------------------------------------------ the cues of this beat

        // R928 (v6 4): the gauntlet's cues. Riding each roof drawer, R725's face lamp just off its face; and on its cabinet's
        // two ends a lamp plate at the walk's edge, over the joints' rails, where the joint before the cell sees it head on - one
        // VaultCue for both (DrawerCue: Warn in the rest's last second, Stop while out or moving, Off in the cabinet). Each wind
        // jet: one VaultCue (WindCue: Go while it idles, Warn in its warning, Stop while it blows) over a disc in each nozzle and
        // a plate on each end of its wall; and its streaks, a "Cue wind n streaks" group of red bars with arrowheads the way it
        // blows, spread through its box, with no VaultCue: the jet shows them only while it blows (VaultWindJet's streaks).
        // Static gold: the drop's lip along the walk's open north edge.
        const float RoofPlateFrom = 1.45f, RoofPlateTo = 2.85f, RoofPlateProud = .03f, CabinetPlateWide = .9f, WindLampDisc = .5f;
        const int WindStreaks = 8;
        const float WindStreakLong = 1.6f, WindStreakBar = .05f, WindStreakHead = .3f, WindStreakSpread = 40f, WindStreakEvery = 1.5f;

        static void RoofCues(CourseBuilder b)
        {
            float roof = F(R.Roof), travel = F(R.DrawerTravel), length = F(R.DrawerLong);
            for (int i = 0; i < R.DrawerZ.Length; i++)
            {
                int d = i, side = R.DrawerSide[d], cell = R.DrawerCell[d];
                var root = Built(b, Names.RoofDrawer(d));
                if (root != null)
                    Watch(YardKit.Box(root, "Cue roof drawer face " + (d + 1), V(-side * (travel * .5f + .01f), 0f, 0f), V(LipThick, RoofDrawerTall - .2f, length - .2f),
                                      RoyalVaultLook.CueRed, Solid.None), t => R.DrawerCue(d, t));
                var plates = b.Group("Cue roof drawer lamp " + (d + 1));
                EndPlates(plates, side, CabinetPlateWide, F(R.RoofCellZ0(cell)), F(R.RoofCellZ1(cell)));
                Watch(plates.gameObject, t => R.DrawerCue(d, t));
            }
            for (int i = 0; i < R.WindPhase.Length; i++) WindCues(b, i);
            float north = F(R.RoofZ1);
            CuePicture(b, "Cue drop lip", V(F(R.RoofWalkX0), roof, north - Lip), V(F(R.RoofWalkX1), roof + LipThick, north), RoyalVaultLook.CueGold);
        }

        // A lamp plate on each end of a device standing on the walk's edge on `side` (its ends at z0 and z1, facing -z and +z),
        // `wide` from the edge outwards, RoofPlateFrom..RoofPlateTo over the walk (over the joints' rails and their caps),
        // RoofPlateProud off the end. Children of `lamp` (at the section's origin).
        static void EndPlates(Transform lamp, int side, float wide, float z0, float z1)
        {
            float x = RoofEdgeX(side) + side * wide * .5f, y = F(R.Roof) + (RoofPlateFrom + RoofPlateTo) * .5f;
            var size = V(wide, RoofPlateTo - RoofPlateFrom, RoofPlateProud);
            YardKit.Box(lamp, lamp.name + " S", V(x, y, z0 - RoofPlateProud * .5f), size, RoyalVaultLook.CueRed, Solid.None);
            YardKit.Box(lamp, lamp.name + " N", V(x, y, z1 + RoofPlateProud * .5f), size, RoyalVaultLook.CueRed, Solid.None);
        }

        static void WindCues(CourseBuilder b, int i)
        {
            int jet = i, side = R.WindSide[jet], way = R.WindDirection(jet);   // copied: the lambda keeps its own
            float roof = F(R.Roof), mid = F(R.RoofWalkX), z0 = F(R.WindZ0(jet)), z1 = F(R.WindZ1(jet));
            var lamp = b.Group("Cue wind " + (jet + 1) + " lamp");
            for (int n = 0; n < WindNozzleRows * WindNozzleColumns; n++)
                YardKit.Cylinder(lamp, lamp.name + " disc", WindNozzle(jet, n) - V(side * LipThick, 0f, 0f), Vector3.right, WindLampDisc, LipThick, RoyalVaultLook.CueRed, Solid.None);
            EndPlates(lamp, side, F(R.WindWallThick), z0, z1);
            Watch(lamp.gameObject, t => R.WindCue(jet, t));

            var streaks = b.Group("Cue wind " + (jet + 1) + " streaks");
            float s = Mathf.Sin(WindStreakSpread * Mathf.Deg2Rad), c = Mathf.Cos(WindStreakSpread * Mathf.Deg2Rad), half = WindStreakHead * .5f;
            for (int n = 0; n < WindStreaks; n++)
            {
                // Spread through the box: evenly along the cell, shuffled across the walk and up its height.
                float z = Mathf.Lerp(z0 + .3f, z1 - .3f, n / (float)(WindStreaks - 1)), y = roof + .35f + n * 3 % 5 * .42f, x = mid + (n * 2 % 3 - 1) * WindStreakEvery;
                YardKit.Box(streaks, streaks.name + " bar", V(x, y, z), V(WindStreakLong, WindStreakBar, WindStreakBar), RoyalVaultLook.CueRed, Solid.None);
                var tip = V(x + way * WindStreakLong * .5f, y, z);
                for (int arm = -1; arm <= 1; arm += 2)
                    YardKit.Box(streaks, streaks.name + " head", tip + V(-way * c * half, arm * s * half, 0f), V(WindStreakHead, WindStreakBar, WindStreakBar),
                                RoyalVaultLook.CueRed, Solid.None, Quaternion.Euler(0f, 0f, -arm * way * WindStreakSpread));
            }
            var wind = Built(b, Names.WindJet(jet));
            var blower = wind != null ? wind.GetComponent<VaultWindJet>() : null;
            if (blower != null) blower.Configure(jet, WindBlow(jet), streaks.gameObject);
            else Debug.LogError("[왕실 금고실] '" + Names.WindJet(jet) + "'에 VaultWindJet이 없습니다");
        }
    }
}
