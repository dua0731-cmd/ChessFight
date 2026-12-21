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
        // The way in (south) and the King's door (north). The way in is 9 m high (12-21: at 4.4 m the camera behind a pawn
        // just inside the hall hit the wall over the door and the vestibule's roof and came in to about 1 m).
        public const float DoorHalfDeg = 8f, DoorH = 9f;
        public const float VestHalf = 3.6f, VestZ1 = 4.6f;                 // the vestibule from the threshold to the hall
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
        // Two banks of seven rolling registry shelves across the way, 2.4 m tall (seen over: the tower and the board are in
        // view from the door). Each bank has one 4 m aisle; on each step its brass handwheels turn (the cue), then the
        // shelves between the old aisle and the next roll 4 m and the aisle moves. Whoever is in an aisle as it closes is
        // thrown back out over the shelves (FilingBank). Fixed filing cabinets fill from the banks to the wall.
        // (12-21 after the user's run: "중간 통로가 너무 좁아서 카메라가 급격히 가까워지는 현상" - the aisle was 2.4 m between
        // 3 m shelves and the cross aisle 2 m. Now 4 m and 3.5 m, the shelves lower, and the camera looks through them.)
        public const float BankX0 = -9f, BankX1 = 9f, BankD = 5f, ShelfH = 2.4f, ShelfGap = 4f;
        public const int Shelves = 7, Gaps = Shelves + 1;
        public const float ShelfW = (BankX1 - BankX0 - ShelfGap) / Shelves;
        public static readonly float[] BankZ0 = { 7f, 15.5f };
        public static readonly float[] BankPhase = { 0f, 3f };
        public static readonly float[] BounceZ = { 5.2f, 13.8f };          // where a caught pawn is thrown (south of its bank)
        public const float ShelfCycle = 6f, ShelfHold = 3.6f, ShelfCue = 1f, ShelfMove = 1.4f, BounceClear = 3.6f;
        public static readonly int[][] GapSeq =
        {
            new[] { 2, 6, 0, 4, 7, 1, 5, 3 },
            new[] { 5, 1, 7, 3, 0, 6, 2, 4 },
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
        // pinch rollers that take only what lies flat, and a date punch that drops on the clock (it throws back down the belt
        // whoever is under it). Guards nobody holds on both sides.
        // The rollers: 1.1 m under them was walked under ("현재 롤러는 다이빙 안해도 넘어가져", 12-21), and so was 0.61 m - the
        // ragdoll squeezes down to 0.57 m walking, the same as diving (measured in Unity 12-21), so no height parts the two.
        // So the rollers spin their faces up and back and throw back down the belt whoever comes at them standing
        // (BeltRollers: not diving, not down - within RollerReach in front of the roller's south face; under the roller
        // nobody is thrown, the belt carries them through). Only a dive goes under.
        // (Checked in Unity 12-21 with 3.2 m between the rollers and a 0.5 m reach: a dive from 1.5 - 1.8 m before the first
        // face passed, but past it the pawn stood 1 m from the second's reach with no run-up and was caught between the
        // two. The second roller moved on to give 3 m to run, the punch after it, the reach to 0.35 m.)
        public const float BeltZ0 = FenceZ, BeltZ1 = 37f, BeltTop = 2.2f, BeltHalf = 1.6f, BeltSpeed = 1.3f, BeltT = .4f;
        public const float GuardT = .2f, GuardOver = 1f;
        public static readonly float[] RollerAlong = { 3.6f, 9f };
        public const float RollerD = .9f, RollerGap = .7f, RollerReach = .35f, RollerKick = 3.5f, RollerLift = 1.5f, RollerRest = .5f;
        public const float PressAlong = 12.4f, PressLen = 1.2f, PressHigh = 2.6f, PressLow = .35f;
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
        // A folded flap hangs in its slot inside the board (FlapIn behind the hinge's place), so nothing sticks out to stand
        // on (12-21 after the user's run: "순번판은 펼쳐지지 않아도 넘어가져" - the folded flaps hung in front of the board and
        // their top edges were climbed). Each turn: it slides out of the slot (FlapSlide), swings up (FlapSlide), stays
        // FlapStay, swings down and slides back in.
        public const float FlapIn = .55f;
        static float FlapU(int k, double t) => (float)T.Mod(t - k * FlapEvery, FlapCycle);
        // 1 swung up (a step), 0 hanging.
        public static float FlapShown(int k, double t)
        {
            float u = FlapU(k, t) - FlapSlide;
            if (u < 0f) return 0f;
            if (u < FlapSlide) return u / FlapSlide;
            if (u < FlapSlide + FlapStay) return 1f;
            if (u < 2f * FlapSlide + FlapStay) return 1f - (u - FlapSlide - FlapStay) / FlapSlide;
            return 0f;
        }
        // 1 out of its slot, 0 inside the board.
        public static float FlapDrawn(int k, double t)
        {
            float u = FlapU(k, t), stay = 3f * FlapSlide + FlapStay;
            if (u < FlapSlide) return u / FlapSlide;
            if (u < stay) return 1f;
            if (u < stay + FlapSlide) return 1f - (u - stay) / FlapSlide;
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
        // (12-21 after the user's run: "손잡이를 잡고 끝까지 가도 바닥과 거리가 약간 있어서 넘어가기 어려워" - the run ended 0.8 m
        // short of the landing. Now the landing reaches out to x 10.6 and the run ends over it, at x 8: a pawn hangs 0.8 m
        // under its hands, so its feet pass 0.6 m over the landing and it can just let go there.)
        public static readonly float[] WireZ = { 29f, 31f };
        public static readonly float[] CarrierPhase = { 0f, 4f };
        public const float CarrierFrom = 21.2f, CarrierTo = 8f, HandleOver = 1.4f, WireOver = 3.6f, HandleL = .8f, HandleD = .12f;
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
        public const float LandingX1 = 10.6f, LandingZ0 = 27.9f, LandingZ1 = 32.1f;            // the carriers' landing (east)
        public const float DeckGapPolar = 30f;   // the inner railings' gap (polar -30 .. 30) for the paternoster's landings
        public const float BalconyX0 = -11.6f, BalconyX1 = -7.2f, BalconyZ0 = 27.6f, BalconyZ1 = 32.4f;   // the reject balcony (west)

        // ------------------------------------------------------------------ ⑦ the paternoster (waist -> top)
        // A chain of open cabins that never stops: up the column at z PaterUpZ, over the top, down at PaterDownZ and round
        // under. Each step it stands PaterDwell with its floor level with a landing (every 3.3 m: the waist at 11, the top at
        // 17.6), then moves 3.3 m. Three pawns to a cabin.
        // (12-21 after the user's run: "파터노스터도 공간이 너무 좁아 카메라가 급격히 가까워져서 보기 불편하고 답답해" - the
        // cabins were 1.6 x 1.5 m under a roof, 2.2 m apart. Now 2.4 x 1.9 m, no roof, waist-high rails, 3.3 m apart, and
        // the camera looks through them.)
        public const float PaterX0 = 1.4f, PaterX1 = 3.8f, PaterUpZ = 28.95f, PaterDownZ = 31.05f, CabinZ = 1.9f, CabinH = .9f, CabinFloor = .15f;
        public const float PaterLow = 7.7f, PaterStep = 3.3f, PaterDwell = 1.6f, PaterMove = 1.4f, PaterCycle = PaterDwell + PaterMove;
        public const int PaterLevels = 5, Cabins = 2 * PaterLevels;
        public const float PaterDeckX1 = 4.6f;

        // Slot s's floor (y) and middle (z): 0 .. 4 up the up column, 5 .. 9 down the down column.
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
        // Three brass mouths on the north edge of the tower's top suck in whoever walks into them. The pawn rides inside the
        // glass tube (TubeWorks carries its hips along the tube's middle) up into the sorting box hung between the tower and
        // the King's room, waits there a moment, and comes out of one of the box's two tubes: north into the King's room, or
        // west and down to the reject balcony on the tower's waist. The box sends each mouth's mail one way for the whole
        // round (SeededRandom of the round's seed): one mouth to the King's room, two to the balcony. The leader guesses;
        // who comes after sees, through the glass, who went where (the catch-up beat).
        // (12-21 the user: "기송관 아이디어는 너무 좋아. 실제 구현에선 캐릭터가 진짜 기송관을 타고 이동하는 것처럼 보이게 해줘" -
        // before, the pawn was thrown along a ballistic arc beside pictures of tubes. The box moved from the hall's west side
        // to between the tower and the King's room, so the three tubes are short and side by side.)
        // (The mouths sit on the top's north edge, 17 deg apart, facing the King's room: from the paternoster's top landing
        // to the middle one is about 10 m.)
        public static readonly float[] MouthCw = { 345f, 2f, 19f };
        public const float MouthGapPolar0 = 63f, MouthGapPolar1 = 113f;   // the outer railing's gap for the mouths
        public const float MouthR = 7.2f, MouthW = 1.84f, MouthH = 1.9f, MouthD = 1.4f;
        // The glass: 1.5 m across, its middle TubeLift over the hips' way (the pawn stands 1.01 m, its hips 0.26 m up -
        // measured in Unity 12-21). Ridden at TubeSpeed; corners rounded TubeTurn either side.
        public const float TubeD = 1.5f, TubeLift = .25f, HipsUp = .26f, TubeOut = 8.9f;
        public const float TubeSpeed = 7f, TubeTurn = 1.2f, SortPause = .6f, MouthRest = 3f, TubeGain = 14f;
        public static readonly Vector3 SorterMin = new Vector3(-3.8f, 20.6f, 42.6f), SorterMax = new Vector3(4.4f, 23.6f, 45.6f);
        public static readonly Vector3 SorterHips = new Vector3(.3f, 21.1f, 44.1f);   // where a rider waits inside the box
        public static readonly Vector3 KingOutlet = new Vector3(-2.3f, KingY + .6f, 50.2f), KingLand = new Vector3(-2.3f, KingY, 51.4f);
        public static readonly Vector3 RejectOutlet = new Vector3(-9.4f, WaistY + 1f, 31.2f);
        public static readonly Vector3 RejectLand = new Vector3((BalconyX0 + BalconyX1) * .5f, WaistY, (BalconyZ0 + BalconyZ1) * .5f);
        // the speed a rider is let go with at each outlet (north into the room / south onto the balcony)
        public static readonly Vector3 KingOut = new Vector3(0f, .5f, 2.6f), RejectOut = new Vector3(0f, 0f, -2.2f);
        public const int TubeSalt = 3511;

        // The hips' way from mouth m to the box's middle, from the box to the King's room and from the box to the balcony.
        public static Vector3[] TubeIn(int m)
        {
            float cw = MouthCw[m];
            Vector3 a = At(MouthR, cw, TopY + HipsUp), b = At(TubeOut, cw, TopY + HipsUp + .2f);
            return Rounded(new[]
            {
                a, b, new Vector3(b.x, SorterHips.y, SorterMin.z - .4f), new Vector3(b.x, SorterHips.y, SorterHips.z - .7f), SorterHips,
            }, TubeTurn);
        }
        public static Vector3[] TubeToKing() => Rounded(new[]
        {
            SorterHips, new Vector3(KingOutlet.x, SorterHips.y, SorterHips.z + .8f), new Vector3(KingOutlet.x, SorterHips.y, SorterMax.z),
            new Vector3(KingOutlet.x, KingOutlet.y, 47.2f), KingOutlet,
        }, TubeTurn);
        public static Vector3[] TubeToReject() => Rounded(new[]
        {
            SorterHips, new Vector3(RejectOutlet.x, SorterHips.y, SorterHips.z), new Vector3(RejectOutlet.x, RejectOutlet.y + 1.6f, 33.8f), RejectOutlet,
        }, TubeTurn);

        // A way through `corners` with each inner corner rounded (a quadratic curve `radius` either side of it, less where a
        // leg is short), as points about `step` apart.
        public static Vector3[] Rounded(Vector3[] corners, float radius, float step = .3f)
        {
            var points = new System.Collections.Generic.List<Vector3> { corners[0] };
            for (int i = 1; i < corners.Length; i++)
            {
                Vector3 p = corners[i];
                if (i == corners.Length - 1)
                {
                    LineTo(points, p, step);
                    break;
                }
                Vector3 before = corners[i - 1], after = corners[i + 1];
                float r = Mathf.Min(radius, (p - before).magnitude * .5f, (after - p).magnitude * .5f);
                Vector3 a = p + (before - p).normalized * r, c = p + (after - p).normalized * r;
                LineTo(points, a, step);
                int n = Mathf.Max(2, Mathf.CeilToInt(2f * r / step));
                for (int k = 1; k <= n; k++)
                {
                    float u = k / (float)n;
                    points.Add((1f - u) * (1f - u) * a + 2f * u * (1f - u) * p + u * u * c);
                }
            }
            return points.ToArray();
        }

        static void LineTo(System.Collections.Generic.List<Vector3> points, Vector3 to, float step)
        {
            Vector3 from = points[points.Count - 1];
            float d = (to - from).magnitude;
            if (d < 1e-3f) return;
            int n = Mathf.Max(1, Mathf.CeilToInt(d / step));
            for (int k = 1; k <= n; k++) points.Add(Vector3.Lerp(from, to, k / (float)n));
        }
    }
}
