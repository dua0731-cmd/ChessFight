using System;
using UnityEngine;
using T = ChessFight.PawnRush.KingsCabinetTimes;

namespace ChessFight.PawnRush
{
    // The King's cabinet rebuilt as option A of the 12-20 redesign proposal, "the round registry hall and the document
    // tower" (둥근 등록청과 문서 탑; Docs/PawnRush/PAWN_RUSH_KINGS_CABINET_REDESIGN_PROPOSAL.md), the user's pick of 12-21:
    // "회색 상자로 인게임에 구현해줘". One round hall 52 m across under a 30 m ceiling, a see-through iron tower in its middle
    // and the King's room on its north wall at 22 m. The way: the mobile shelves on the floor, the intake belt through the
    // tower's foot, the abacus bridge, the number board up the north wall, the rolling ladders up the north-east wall to the
    // east gallery (11 m), the cash carriers across to the tower's waist (11 m), the paternoster to its top (17.6 m), and
    // the three pneumatic tubes, one of which goes to the King's room. Eight machines, each used once; no pieces.
    //
    // Every number of the hall and every clock of its machines is here (KingsCabinetBuilder.Hall.cs builds from them,
    // KingsCabinetHallMovers.cs moves by them). Section frame: x east, y up, z north, the threshold at the origin. Angles
    // named "cw" are degrees clockwise from north about the hall's centre (0 north, 90 east); the ring helpers of
    // KingsCabinetBuilder take "polar" degrees (counter-clockwise from east): polar = 90 - cw. Machines are pure functions
    // of the shared obstacle clock (HANDOFF section 4); what they do to a pawn is done only on ObstacleClock.Authority.
    public static class KingsCabinetHall
    {
        // ------------------------------------------------------------------ the hall
        public const float CX = 0f, CZ = 30f, R = 26f, WallT = .6f, Top = 30f, CeilingT = .6f;
        public const float DoorHalfDeg = 6f, DoorH = 4.4f;                 // the way in (south) and the King's door (north)
        public const float VestHalf = 3f, VestZ1 = 4.6f;                   // the vestibule from the threshold to the hall
        public static readonly Vector3 Entry = Vector3.zero;
        public const float KingY = 22f, KingX = 7f, KingZ0 = 48.6f, KingT = .6f, KingRail = 1.2f, KingDoorH = 5f;
        public static readonly Vector3 Exit = new Vector3(CX, KingY, CZ + R + WallT);

        public static float Polar(float cw) => 90f - cw;

        // A point on the hall's plan at radius r and cw degrees.
        public static Vector2 At(float r, float cw)
        {
            float a = cw * Mathf.Deg2Rad;
            return new Vector2(CX + r * Mathf.Sin(a), CZ + r * Mathf.Cos(a));
        }

        public static Vector3 At(float r, float cw, float y)
        {
            var p = At(r, cw);
            return new Vector3(p.x, y, p.y);
        }

        // ------------------------------------------------------------------ ① the mobile shelves (floor 0)
        // Two banks of eleven rolling registry shelves across the way, 3 m tall (seen over: the tower and the board are in
        // view from the door). Each bank has one 2.4 m aisle; on each step its brass handwheels turn (the cue), then the
        // shelves between the old aisle and the next roll 2.4 m and the aisle moves. Whoever is in an aisle as it closes is
        // thrown back out over the shelves (FilingBank). Fixed filing cabinets fill from the banks to the wall.
        public const float BankX0 = -9f, BankX1 = 9f, BankD = 5f, ShelfH = 3f, ShelfGap = 2.4f;
        public const int Shelves = 11, Gaps = Shelves + 1;
        public const float ShelfW = (BankX1 - BankX0 - ShelfGap) / Shelves;
        public static readonly float[] BankZ0 = { 8f, 15f };
        public static readonly float[] BankPhase = { 0f, 3f };
        public static readonly float[] BounceZ = { 6.2f, 14f };            // where a caught pawn is thrown (south of its bank)
        public const float ShelfCycle = 6f, ShelfHold = 3.6f, ShelfCue = 1f, ShelfMove = 1.4f, BounceClear = 3.6f;
        public static readonly int[][] GapSeq =
        {
            new[] { 3, 8, 1, 6, 10, 4, 9, 2, 11, 5, 0, 7 },
            new[] { 8, 2, 10, 5, 0, 7, 3, 11, 6, 1, 9, 4 },
        };
        public const float FenceZ = 23f, FenceH = 3f;                      // the fence before the tower, the belt its only gap

        public static long ShelfStep(int bank, double t) => (long)Math.Floor((t - BankPhase[bank]) / ShelfCycle);
        public static float ShelfU(int bank, double t) => (float)T.Mod(t - BankPhase[bank], ShelfCycle);
        public static int GapOf(int bank, long step) => GapSeq[bank][T.Wrap(step, GapSeq[bank].Length)];
        // The aisle g's west edge (the aisle is ShelfGap wide).
        public static float GapX(int g) => BankX0 + g * ShelfW;
        // Shelf i's offset east of where it stands when the aisle is east of it (0 or ShelfGap), eased while it rolls.
        public static float ShelfOffset(int bank, int i, double t)
        {
            long n = ShelfStep(bank, t);
            float u = ShelfU(bank, t);
            float now = i >= GapOf(bank, n) ? ShelfGap : 0f, next = i >= GapOf(bank, n + 1) ? ShelfGap : 0f;
            return Mathf.Lerp(now, next, T.Ease((u - ShelfHold - ShelfCue) / ShelfMove));
        }
        public static bool ShelfMoves(int bank, int i, long step) => (i >= GapOf(bank, step)) != (i >= GapOf(bank, step + 1));
        public static bool Rolling(int bank, double t) => ShelfU(bank, t) >= ShelfHold + ShelfCue;
        public static bool Cueing(int bank, double t) => ShelfU(bank, t) >= ShelfHold;

        // ------------------------------------------------------------------ ② the intake belt through the tower's foot
        // A paper belt 3.2 m wide from the fence north up to the abacus's landing (2.2 m), feeding north at BeltSpeed; two
        // pinch rollers with 1.1 m under them (a belly dive) and a date punch that drops on the clock (it throws back down
        // the belt whoever is under it). Guards nobody holds on both sides.
        public const float BeltZ0 = FenceZ, BeltZ1 = 37f, BeltTop = 2.2f, BeltHalf = 1.6f, BeltSpeed = 1.3f, BeltT = .4f;
        public const float GuardT = .2f, GuardOver = 1f;
        public static readonly float[] RollerAlong = { 3.6f, 6.8f };
        public const float RollerD = 1f, RollerGap = 1.1f;
        public const float PressAlong = 10.2f, PressLen = 1.2f, PressHigh = 2.6f, PressLow = .35f;
        public const float PressDrop = .15f, PressHold = .3f, PressRise = .8f, PressCycle = 3f, PressPush = 3.5f, PressKnock = .8f;

        public static float BeltLength => Mathf.Sqrt((BeltZ1 - BeltZ0) * (BeltZ1 - BeltZ0) + BeltTop * BeltTop);
        public static Vector3 BeltDir => new Vector3(0f, BeltTop, BeltZ1 - BeltZ0) / BeltLength;
        public static Vector3 BeltNormal => new Vector3(0f, BeltZ1 - BeltZ0, -BeltTop) / BeltLength;
        public static Vector3 BeltAt(float along) => new Vector3(0f, 0f, BeltZ0) + BeltDir * along;

        // The punch's bottom over the belt's top under it.
        public static float PressGap(double t)
        {
            float u = (float)T.Mod(t, PressCycle);
            if (u < PressDrop) return Mathf.Lerp(PressHigh, PressLow, u / PressDrop);
            if (u < PressDrop + PressHold) return PressLow;
            if (u < PressDrop + PressHold + PressRise) return Mathf.Lerp(PressLow, PressHigh, T.Ease((u - PressDrop - PressHold) / PressRise));
            return PressHigh;
        }
        public static bool PressDown(double t) => T.Mod(t, PressCycle) < PressDrop + PressHold;
        public static long PressRound(double t) => (long)Math.Floor(t / PressCycle);

        // ------------------------------------------------------------------ ③ the abacus bridge (2.2 m)
        // Eight brass rods across the void north of the tower, three beads on each (the beads are the floor). A counting
        // lever pushes every rod's beads one stop at a time along the rod and back; each rod lags the one before by two
        // stops, so the beads that line up wander. Fall: the dark floor 2.2 m down (1.5 s, back to the belt's landing).
        public const float LandHalf = 5.2f, SouthLandZ1 = 38.6f;                 // the belt's landing x ±5.2, z BeltZ1 .. 38.6
        public const int Rods = 8, BeadsPerRod = 3, RodLag = 2;
        public const float RodZ0 = 39.45f, RodEvery = 1.5f, BeadW = 1.6f, BeadH = .45f, BeadD = .9f, BeadX0 = -4.4f, BeadPitch = 3f;
        public const float AbacusRail = 5.4f, AbacusRailTop = 3.4f, BeadStep = 1.4f, BeadHold = 1f;
        public static readonly float[] BeadStops = { 0f, .9f, 1.8f, 2.7f, 1.8f, .9f };
        public const float NorthLandZ0 = 50.8f, NorthLandHalf = 5.6f;

        public static float RodZ(int k) => RodZ0 + RodEvery * k;
        public static float BeadX(int j) => BeadX0 + BeadPitch * j;   // a bead's middle at shift 0
        public static float BeadShift(int rod, double t)
        {
            long n = (long)Math.Floor(t / BeadStep);
            float u = (float)T.Mod(t, BeadStep);
            float a = BeadStops[T.Wrap(n + (long)rod * RodLag, BeadStops.Length)], b = BeadStops[T.Wrap(n + 1 + (long)rod * RodLag, BeadStops.Length)];
            return Mathf.Lerp(a, b, T.Ease((u - BeadHold) / (BeadStep - BeadHold)));
        }

        // ------------------------------------------------------------------ ④ the number board (north wall, 2.2 -> 6.6 m)
        // The hall's great queue-number board: when the number turns over, its flaps swing out one after another, a
        // staircase that runs up and east and folds away behind the climber. Its top is the ledge (6.6 m) to the ladders.
        public const float BoardZ = 52.4f, BoardX0 = -5.6f, BoardX1 = 8.2f, BoardTop = 6.6f;
        public const int Flaps = 8;
        public const float FlapW = 1.1f, FlapT = .15f, FlapOut = 1f, FlapRise = .55f, FlapX0 = -4.8f, FlapPitch = 1.2f;
        public const float FlapEvery = .7f, FlapStay = 2.6f, FlapSlide = .25f, FlapCycle = 9f;

        public static float FlapTop(int k) => BeltTop + FlapRise * (k + 1);
        public static float FlapX(int k) => FlapX0 + FlapPitch * k;
        // 1 out, 0 folded into the board.
        public static float FlapShown(int k, double t)
        {
            float u = (float)T.Mod(t - k * FlapEvery, FlapCycle);
            if (u < FlapSlide) return u / FlapSlide;
            if (u < FlapSlide + FlapStay) return 1f;
            if (u < 2f * FlapSlide + FlapStay) return 1f - (u - FlapSlide - FlapStay) / FlapSlide;
            return 0f;
        }

        // ------------------------------------------------------------------ ⑤ the rolling ladders (north-east wall, 6.6 -> 11 m)
        // Three stages along the card-drawer wall, each a step of 1.47 m nobody holds: an inner strip at its stage's height
        // and an outer strip a step higher against the wall. On each riser a library ladder rolls along its rail on the
        // clock (an endless rope draws it): catch it, climb it as it rolls, step off onto the strip above.
        public static readonly float[] StageCw = { 14f, 32f, 50f, 68f };
        public const float StageIn = 22.6f, StageMid = 24.3f, GalleryY = 11f, StageRise = (GalleryY - BoardTop) / 3f;
        public const float LadderW = 1f, LadderT = .15f, LadderFrom = 3f, LadderTo = 15f, LadderDwell = 1.2f, LadderTravel = 2.4f;
        public const float LadderCycle = 2f * (LadderDwell + LadderTravel);

        public static float StageY(int k) => BoardTop + StageRise * k;
        public static float LadderCw(int k, double t)
        {
            float u = (float)T.Mod(t - k * LadderTravel, LadderCycle);
            float from = StageCw[k] + LadderFrom, to = StageCw[k] + LadderTo;
            if (u < LadderDwell) return from;
            if (u < LadderDwell + LadderTravel) return Mathf.Lerp(from, to, T.Ease((u - LadderDwell) / LadderTravel));
            if (u < 2f * LadderDwell + LadderTravel) return to;
            return Mathf.Lerp(to, from, T.Ease((u - 2f * LadderDwell - LadderTravel) / LadderTravel));
        }

        // ------------------------------------------------------------------ the east gallery (11 m)
        public const float GalleryIn = 21f, GalleryCw0 = 68f, GalleryCw1 = 100f, GalleryT = .4f, Rail = 1f, RailT = .12f;

        // ------------------------------------------------------------------ ⑥ the cash carriers (east gallery -> the tower's waist)
        // Two brass carriers on wires from the gallery's edge to the tower. Each waits at the gallery with its handle low
        // while its spring lever is drawn back (the cue), then fires along the wire, stops over the tower's landing and
        // throws whoever hangs on it onto the waist, and runs back. The second wire is half a cycle behind.
        public static readonly float[] WireZ = { 29f, 31f };
        public static readonly float[] CarrierPhase = { 0f, 4f };
        public const float CarrierFrom = 21.2f, CarrierTo = 9.8f, HandleOver = 1.4f, WireOver = 3.6f, HandleL = .8f, HandleD = .12f;
        public const float CarrierWait = 3f, CarrierFire = 2f, CarrierHold = .8f, CarrierBack = 2.2f;
        public const float CarrierCycle = CarrierWait + CarrierFire + CarrierHold + CarrierBack, CarrierCock = 1f;
        public const float CarrierLandX = 5.8f, HandleReach = 1.2f, CarrierClear = .6f;

        static float CarrierU(int i, double t) => (float)T.Mod(t - CarrierPhase[i], CarrierCycle);
        public static long CarrierRound(int i, double t) => (long)Math.Floor((t - CarrierPhase[i]) / CarrierCycle);
        public static float CarrierX(int i, double t)
        {
            float u = CarrierU(i, t);
            if (u < CarrierWait) return CarrierFrom;
            u -= CarrierWait;
            if (u < CarrierFire) return Mathf.Lerp(CarrierFrom, CarrierTo, T.Ease(u / CarrierFire));
            u -= CarrierFire;
            if (u < CarrierHold) return CarrierTo;
            u -= CarrierHold;
            return Mathf.Lerp(CarrierTo, CarrierFrom, T.Ease(u / CarrierBack));
        }
        public static bool CarrierThrows(int i, double t)
        {
            float u = CarrierU(i, t);
            return u >= CarrierWait + CarrierFire && u < CarrierWait + CarrierFire + CarrierHold;
        }
        // The spring lever: 0 at rest, 1 drawn back (the last CarrierCock of the wait), snapping forward as it fires.
        public static float CarrierLever(int i, double t)
        {
            float u = CarrierU(i, t);
            if (u < CarrierWait - CarrierCock) return 0f;
            if (u < CarrierWait) return T.Ease((u - CarrierWait + CarrierCock) / CarrierCock);
            return Mathf.Clamp01(1f - (u - CarrierWait) / .12f);
        }

        // ------------------------------------------------------------------ the document tower
        // Eight iron columns round the hall's middle (gaps for the belt south and north, the carriers east, the reject
        // balcony west), its waist ring at 11 m and its top at 17.6 m (a third of a ring, north round from the paternoster to
        // the tubes, which face the King's room; the air pump closes its west end just past them).
        public const float WaistY = GalleryY, TopY = 17.6f, TowerIn = 4.4f, WaistOut = 7.4f, TopOut = 7.8f, ColumnR = 7f, ColumnD = .7f;
        public const float DeckT = .4f, TopPolar0 = -20f, TopPolar1 = 132f;
        public const float LandingX1 = 9f, LandingZ0 = 28.4f, LandingZ1 = 31.6f;                // the carriers' landing (east)
        public const float BalconyX0 = -11.6f, BalconyX1 = -7.2f, BalconyZ0 = 27.6f, BalconyZ1 = 32.4f;   // the reject balcony (west)

        // ------------------------------------------------------------------ ⑦ the paternoster (waist -> top)
        // A chain of open cabins that never stops: up the column at z PaterUpZ, over the top, down at PaterDownZ and round
        // under. Each step it stands PaterDwell with its floor level with a landing (every 2.2 m: the waist at 11, the top at
        // 17.6), then moves 2.2 m. Two pawns to a cabin.
        public const float PaterX0 = 2.4f, PaterX1 = 4f, PaterUpZ = 29.2f, PaterDownZ = 30.8f, CabinZ = 1.5f, CabinH = 1.95f, CabinFloor = .15f;
        public const float PaterLow = 6.6f, PaterStep = 2.2f, PaterDwell = 1.6f, PaterMove = 1.4f, PaterCycle = PaterDwell + PaterMove;
        public const int PaterLevels = 7, Cabins = 2 * PaterLevels;
        public const float PaterDeckX1 = 4.6f;

        // Slot s's floor (y) and middle (z): 0 .. 6 up the up column, 7 .. 13 down the down column.
        public static Vector2 PaterSlot(int s)
        {
            s = T.Wrap(s, Cabins);
            return s < PaterLevels ? new Vector2(PaterLow + PaterStep * s, PaterUpZ) : new Vector2(PaterLow + PaterStep * (Cabins - 1 - s), PaterDownZ);
        }
        public static Vector2 Cabin(int i, double t)
        {
            long n = (long)Math.Floor(t / PaterCycle);
            float u = (float)T.Mod(t, PaterCycle);
            Vector2 a = PaterSlot(T.Wrap(i + n, Cabins)), b = PaterSlot(T.Wrap(i + n + 1, Cabins));
            return Vector2.Lerp(a, b, T.Ease((u - PaterDwell) / PaterMove));
        }

        // ------------------------------------------------------------------ ⑧ the three pneumatic tubes (top -> the King's room)
        // Three brass mouths on the tower's top suck in whoever walks into them and blow them along a glass tube into the
        // sorting box hung in the air; the box sends each mouth's mail one way for the whole round (SeededRandom of the
        // round's seed): one mouth to the King's room, two to the reject balcony on the tower's waist. The leader guesses;
        // who comes after sees, through the glass, who went where (the catch-up beat).
        // (On the north edge of the top, 14 deg apart so that they tile it, facing the King's room: from the paternoster's
        // top landing to the middle one is about 10 m. The tubes run west from them to the sorting box.)
        public static readonly float[] MouthCw = { 350f, 4f, 18f };
        public const float MouthGapPolar0 = 64.5f, MouthGapPolar1 = 107.5f;   // the outer railing's gap for the mouths
        public const float MouthR = 7.2f, MouthW = 1.84f, MouthH = 1.9f, MouthD = 1.4f, TubeD = 1.2f;
        public static readonly Vector3 Manifold = new Vector3(-15f, 22.5f, 38f);
        public static readonly Vector3 KingLand = new Vector3(-2.5f, KingY, 51f);
        public static readonly Vector3 RejectLand = new Vector3((BalconyX0 + BalconyX1) * .5f, WaistY, (BalconyZ0 + BalconyZ1) * .5f);
        public const float ToManifoldClear = 1.5f, ToKingClear = 3f, ToRejectClear = .3f, ManifoldHalf = 1.6f, MouthRest = 3f;
        public const int TubeSalt = 3511;
    }
}
