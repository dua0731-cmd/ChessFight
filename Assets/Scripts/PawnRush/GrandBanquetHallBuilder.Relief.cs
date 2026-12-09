using ChessFight.Gameplay;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // R960 (the user 2026-11-30: "대연회장도 현재 버전으로 적용시켜주고 쉬운길 코스 짜서 판에 나오도록 적용시켜줘"; the
    // plan it follows: Docs/PawnRush/PAWN_RUSH_RELIEF_WAYS_V2_PROPOSAL.md): the grand banquet hall's relief (SectionRelief,
    // given once the mini-game after the hall is cleared) - its easy way, walked from the doorway to the king's balcony
    // with no ride, no climb and nothing to time.
    //
    // The hall's way goes up to the dais's gallery and then round the whole hall (the waltz, the timpani - R1027, it was
    // the curtain - the fountain, the chandeliers) back to the king's balcony, which stands on the dais right over that gallery. The easy way does
    // not go round: three walnut gangways (ReliefWay, in the hall's own look) and one lift that has stopped.
    //
    //   the counter            reached by the hall's own ramp, as before
    //   counter -> long table  a gangway from the counter's top onto the table's south end (2.0 m up in 8.7 m)
    //   long table -> dais     a gangway up along the table (6.0 m in 26 m) to the east cloche lift, which goes up to
    //                          the dais once more, lifts its cloche off and stays: its platter is the last step, the
    //                          balustrade's own opening the way onto the gallery. Until it stands there the gangway's
    //                          end is shut by a rail (BanquetLiftThreshold).
    //   gallery -> balcony     the king's stair, from the gallery's east part up along the head table's front to the
    //                          front of the king's balcony (5.6 m in 24.3 m), which has no rail; a landing there.
    //
    // Every slope is 13 degrees. What stops for it: the magician's tablecloth trick (nobody is thrown off the table
    // again; the cloth lies), the two cloche lifts (at the dais, open), the chandeliers (LooseChandeliers.Relieve: they
    // all hold, the fallen ones are wound up, and their swings die down - the stair comes up under the last pair).
    // The waiters, the waltz, the timpani and the fountain go on as they were: nothing of the easy way meets them.
    //
    // Whoever is past the gallery when the relief comes - on the stage, the buffet, the loft, a candle beam - had no
    // gangway of its own (R960): only a fall brought one back, to the foot of the king's stair, where the checkpoints from
    // the gallery's to the last candle beam's are moved. R1025 (the 12-07 2 vs 2 test: "쉬운길 코스 열릴 때 전 구간에서
    // 사용 가능하게끔(현재 코스 중간에 있던 유저는 이용 못하는 구간이 있음.. like 대연회장)"; the user chose to lay more ways
    // to walk, not to move anyone): from every floor past the gallery a way is walked to the balcony -
    //
    //   buffet -> stage        a level gangway along the west wall, over the orchestra pit (7.4 m); R1027: against the
    //                          wall, west of the timpani and their throws (it ran over the drums' line)
    //   stage -> loft          the stage stair: up the stage behind the curtain (open for good since R1027), a landing over
    //                          the pit's north end, and back south along the west wall over the stage, the pit, the
    //                          buffet and the fountain to the loft's west end (7.4 -> 20 m). R1045 (the curtain gone, a
    //                          rostrum at a queen's shoulders along the stage's front): the landing at the rostrum's
    //                          height (10.4 m) just north of the stage, from the west wall to the stage's front - the
    //                          rostrum's north end steps onto it - so the stair up from the stage floor starts further
    //                          south (3 m in 13 m); the orchestra floor's kill volume is put out with the relief (a
    //                          pawn on the stage walks up the stair instead of being sent back to the rostrum)
    //   loft -> balcony        the lamplighters' walk between the two lines of chandeliers (which hang still): over
    //                          the loft's rail, across the candle beams, onto the great chandelier, round its column,
    //                          on over the last beam and the king's stair and down onto the balcony (20 -> 16 m)
    //
    // Everything over the pit, the dance floor or another way hangs from the ceiling on chains (Stretch.Hung). The
    // checkpoints stay moved to the king's stair: a fall still comes back there.
    //
    // Nothing is sent: every PC does this when it gives the relief, as the rest of it.
    public static partial class GrandBanquetHallBuilder
    {
        public const string EasyCounterName = "Counter gangway", EasyTableName = "Table gangway", EasyStairName = "King's stair",
                            EasyLandingName = "King's stair landing";
        // The table's ware stands along its east edge from x 23.6 (goblets; the candelabra's arms at 24.2 - 25.3 over a
        // pawn's head, their stems at 24.75, the first at z 19.6), its plates along the runner to x 21.5 (3 m across as
        // drawn), and the magician fills the table's south end to x 22.1: the counter's gangway comes onto the table
        // between him and the first candelabrum, ending just short of it, and the table's gangway goes up between the
        // goblets and the plates (over the plates' rims where it is high enough; it starts past the first plate, with
        // no level piece) - GrandBanquetHallValidation's P26 asks what is drawn in the way.
        public const float EasyWide = 3f, EasyTableWide = 2.6f, EasyStairWide = 2.6f, EasyCounterX = 24f, EasyCounterTopX = 23.7f, EasyTableX = 22.2f,
                           EasyStairFootX = 22f, EasyLandingLong = 2.8f, EasyThresholdLong = 2f;
        // Run for a metre of rise at 13 degrees.
        const float EasyRun = 4.3315f;

        // (Read as they are asked for, not kept in fields: a field here would be set before the other file's BalconyZ0 -
        // the order in which a partial class's files set their fields is not fixed - and the stair lay at z -1.33.)
        // The table's gangway ends 0.35 m (a span's overlap) short of the east platter's south rim.
        public static float EasyTableTopZ => ClocheZ - ClocheR - .35f;
        public static float EasyTableFootZ => EasyTableTopZ - (DaisY - TableY) * EasyRun;
        public static float EasyCounterFootZ => TableZ0 - (TableY - TrayY) * EasyRun;
        // The king's stair lies against the balcony's front (3 cm off it), its landing under the balcony's edge.
        public static float EasyStairZ => BalconyZ0 - .03f - EasyStairWide * .5f;
        public static float EasyStairTopX => EasyStairFootX - (BalconyY - DaisY) * EasyRun;
        // Where the checkpoints past the gallery send a pawn back to: the gallery east of the stair's foot, facing it.
        public static Vector3 EasyRespawn => new Vector3(EasyStairFootX + 2f, DaisY, EasyStairZ);

        // R1025: the ways back from past the gallery (see the top). x of their lines, and the lamplighters' walk's peak over
        // the loft's middle rail (that rail's top is LoftY + 1.1; the walk is 13 degrees up to it from LoftStileZ).
        // R1045: the stage stair's landing at the rostrum's height (a queen's shoulders), its south edge the stage's north
        // end, from the hall's west wall to the stage's front; the back stair ends on the loft's face where R1025's did.
        public const float WestWalkX = -30.75f, StageStairX = -27.2f, StageStairBackX = -29.95f,
                           EasyWestWide = 2.6f, StageStairBackWide = 2.5f, LampWalkWide = 2.4f, LoftStileZ = .9f, LoftStileTopZ = 6.2f;
        public const float StageLandingY = RostrumY, StageLandingZ = StageZ1 + EasyWestWide * .5f, StageLoftZ = 5.82f;
        public const string EasyBuffetName = "Buffet gangway", EasyStageStairName = "Stage stair", EasyStageLandingName = "Stage stair landing",
                            EasyStageBackName = "Stage stair back", EasyLoftStileName = "Loft stile", EasyLampWalkName = "Lamplighters' walk",
                            EasyLampWalkNorthName = "Lamplighters' walk north";
        // The stage stair's turn: 13 degrees up from its foot to the landing (along +z), and back (along -z) up to the loft
        // (and on, level, onto the loft's face).
        public static float StageStairFootZ => StageZ1 - (StageLandingY - StageY) * EasyRun;
        public static float StageBackTopZ => StageZ1 - (LoftY - StageLandingY) * EasyRun;
        public static float LoftStileTopY => LoftY + (LoftStileTopZ - LoftStileZ) / EasyRun;
        // Over the king's stair the walk stays this high (its deck's underside 2.2 m over the stair's top), from
        // LampHighZ0 to LampHighZ1, and then comes down 13 degrees onto the balcony.
        public const float LampHigh = BalconyY + 2.3f;
        public static float LampHighZ0 => EasyStairZ - EasyStairWide * .5f - 1.5f;
        public static float LampHighZ1 => BalconyZ0 + .3f;
        public static float LampDownZ => LampHighZ1 + (LampHigh - BalconyY) * EasyRun;

        // The easy way's stretches (ReliefWay.Plan): lines on the floors they join, section frame.
        public static ReliefWay.Stretch[] EasyWay() => new[]
        {
            new ReliefWay.Stretch(EasyCounterName, EasyWide, true,
                V(EasyCounterX, TrayY, EasyCounterFootZ - .6f), V(EasyCounterX, TrayY, EasyCounterFootZ), V(EasyCounterTopX, TableY, TableZ0)),
            new ReliefWay.Stretch(EasyTableName, EasyTableWide, true,
                V(EasyTableX, TableY, EasyTableFootZ), V(EasyTableX, DaisY, EasyTableTopZ)),
            new ReliefWay.Stretch(EasyStairName, EasyStairWide, true,
                V(EasyStairFootX, DaisY, EasyStairZ), V(EasyStairTopX, BalconyY, EasyStairZ)),
            // Railed on its south side only (the balcony's front is its north side) and shut at its west end.
            new ReliefWay.Stretch(EasyLandingName, EasyStairWide, ReliefWay.LeftRail, true,
                V(EasyStairTopX, BalconyY, EasyStairZ), V(EasyStairTopX - EasyLandingLong, BalconyY, EasyStairZ)),
            // R1025: buffet -> stage, level over the pit along the west wall. R1027: 2.05 m off the wall (the timpani stood
            // in the pit east of it then; bh_buffet's north cake stand moved off its end). R1045: the drums are on the stage.
            new ReliefWay.Stretch(EasyBuffetName, EasyWestWide, true, V(WestWalkX, BuffetY, BuffetZ1 - .4f), V(WestWalkX, StageY, StageZ0 + .4f)),
            // Stage -> loft: up the stage floor, a landing at the rostrum's height north of the stage (railed on its north
            // side, shut at its east end at the stage's front, the west end against the hall's wall; the stairs and the
            // rostrum's north end come onto its south side), back south up to the loft's west end.
            new ReliefWay.Stretch(EasyStageStairName, EasyWestWide, true, V(StageStairX, StageY, StageStairFootZ), V(StageStairX, StageLandingY, StageZ1)),
            new ReliefWay.Stretch(EasyStageLandingName, EasyWestWide, ReliefWay.LeftRail, true,
                V(HallX0 + .05f, StageLandingY, StageLandingZ), V(StageX1 - .05f, StageLandingY, StageLandingZ)).Hanging(),
            new ReliefWay.Stretch(EasyStageBackName, StageStairBackWide, true,
                V(StageStairBackX, StageLandingY, StageZ1), V(StageStairBackX, LoftY, StageBackTopZ), V(StageStairBackX, LoftY, StageLoftZ)).Hanging(),
            // Loft -> balcony: the stile up from the loft's floor (open at its low end, where it is stepped onto), then the
            // walk over the loft's middle rail and on between the lines of chandeliers to the great chandelier ...
            new ReliefWay.Stretch(EasyLoftStileName, LampWalkWide, false, V(0f, LoftY, LoftStileZ), V(0f, LoftY + (3.5f - LoftStileZ) / EasyRun, 3.5f)),
            new ReliefWay.Stretch(EasyLampWalkName, LampWalkWide, true,
                V(0f, LoftY + (3.5f - LoftStileZ) / EasyRun, 3.5f), V(0f, LoftStileTopY, LoftStileTopZ),
                V(0f, BeamY(0), BeamZ(0) - BeamW * .5f), V(0f, BeamY(0), BeamZ(0) + BeamW * .5f),
                V(0f, BeamY(1), BeamZ(1) - BeamW * .5f), V(0f, BeamY(1), BeamZ(1) + BeamW * .5f),
                V(0f, GreatY, GreatZ - GreatR)).Hanging(),
            // ... and from its north rim (round its column on its dish) over the last beam, up over the king's stair and
            // down onto the balcony.
            new ReliefWay.Stretch(EasyLampWalkNorthName, LampWalkWide, true,
                V(0f, GreatY, GreatZ + GreatR), V(0f, BeamY(3), BeamZ(3) - BeamW * .5f), V(0f, BeamY(3), BeamZ(3) + BeamW * .5f),
                V(0f, LampHigh, LampHighZ0), V(0f, LampHigh, LampHighZ1), V(0f, BalconyY, LampDownZ)).Hanging(),
        };

        // The line a pawn walks from the doorway to the exit once the relief is given and the east lift stands at the
        // dais (section frame, on the floors) - for the check that walks it and for the documents.
        public static Vector3[] EasyRoute() => new[]
        {
            V(0f, 0f, 0f), V(0f, 0f, 3f), V(14f, 0f, 3f), V(14f, 0f, 8f), V(CounterX0 - 7f, 0f, 8f), V(CounterX0, TrayY, 8f), V(EasyCounterX, TrayY, 8f),
            V(EasyCounterX, TrayY, EasyCounterFootZ), V(EasyCounterTopX, TableY, TableZ0), V(EasyCounterTopX - .3f, TableY, TableZ0 + 1.6f),
            V(EasyTableX + .5f, TableY, EasyTableFootZ - 1.6f), V(EasyTableX, TableY, EasyTableFootZ), V(EasyTableX, DaisY, EasyTableTopZ),
            V(EasyTableX, DaisY, EasyTableTopZ + EasyThresholdLong), V(ClocheX[1], DaisY, ClocheZ + .8f), V(ClocheX[1], DaisY, DaisZ + .8f),
            V(EasyStairFootX + 1.4f, DaisY, EasyStairZ), V(EasyStairFootX, DaisY, EasyStairZ),
            V(EasyStairTopX, BalconyY, EasyStairZ), V(EasyStairTopX - EasyLandingLong * .5f, BalconyY, EasyStairZ),
            V(EasyStairTopX - EasyLandingLong * .5f, BalconyY, BalconyZ0 + 1.2f), V(0f, BalconyY, BalconyZ0 + 5f), V(0f, BalconyY, HallZ1),
        };

        // The hall's own part of its relief, after ReliefWay.Open has laid the gangways. Returns how many of its
        // devices it stopped.
        public static int Relieve(PawnRushSection section)
        {
            if (section == null) return 0;
            int stopped = 0;
            foreach (var trick in section.GetComponentsInChildren<TableclothTrick>(true))
            {
                trick.Relieve();
                stopped++;
            }
            // R1045: the orchestra's floor sends nobody back to the rostrum any more: the stage stair goes up from it.
            // (R1025 opened the curtain here; R1045 took the curtain away.)
            foreach (var kill in section.GetComponentsInChildren<KillVolume>(true))
                if (kill.name == OrchestraFloorKill && kill.gameObject.activeSelf)
                {
                    kill.gameObject.SetActive(false);
                    stopped++;
                }
            // Both lifts go up and stay; the east one's platter is the table gangway's last step.
            ClocheLift east = null;
            foreach (var lift in section.GetComponentsInChildren<ClocheLift>(true))
            {
                lift.Relieve();
                if (lift.Which != ClocheLift.Part.Platter) continue;
                stopped++;
                if (east == null || lift.transform.localPosition.x > east.transform.localPosition.x) east = lift;
            }

            // The checkpoints from the gallery's to the last candle beam's: at the foot of the king's stair, facing it.
            foreach (var cp in section.GetComponentsInChildren<CourseCheckpoint>(true))
            {
                if (cp.Number < 2 || cp.Number >= CheckpointCount - 1) continue;
                cp.transform.localPosition = EasyRespawn + Vector3.up * 1.5f;
                cp.transform.localRotation = Quaternion.Euler(0f, 270f, 0f);
                // Its six places across the gallery (5 m deep), and - but for the gallery's own, which keeps its length -
                // a box round them: a pawn that walks by has passed every one of them.
                cp.Configure(cp.Number, cp.Team, .4f);
                if (cp.Number > 2) CourseBuilder.CheckpointBox(cp, Vector3.zero, new Vector3(5f, 3f, 8f));
            }

            var way = section.transform.Find(ReliefWay.RootName);
            var table = way != null ? way.Find(EasyTableName) : null;
            if (table != null && east != null)
            {
                var gate = ReliefWay.Bar(table, ReliefWay.BanquetHall, "Lift gate", V(EasyTableX, DaisY, EasyTableTopZ + .2f), 0f, EasyTableWide);
                table.gameObject.AddComponent<BanquetLiftThreshold>().Configure(east, gate);
            }
            return stopped;
        }
    }

    // R960: the end of the banquet hall's table gangway. The gangway goes up to where the east cloche lift's platter
    // stands at the dais; until the lift stands there for good (ClocheLift.Parked - up to one cycle, 12.4 s, after the
    // relief) a rail shuts its end, so nobody walks off it into the lift's shaft. Then the rail goes and the threshold
    // onto the platter is laid (it is laid only now: its trestles look for what is under them, and find the platter).
    public sealed class BanquetLiftThreshold : MonoBehaviour
    {
        ClocheLift lift;
        GameObject gate;

        public bool Open { get; private set; }

        public void Configure(ClocheLift platter, GameObject shutEnd)
        {
            lift = platter;
            gate = shutEnd;
        }

        void Update()
        {
            if (lift == null || !lift.Parked) return;
            if (gate != null) Destroy(gate);
            float x = GrandBanquetHallBuilder.EasyTableX, y = GrandBanquetHallBuilder.DaisY, z = GrandBanquetHallBuilder.EasyTableTopZ;
            // Over the platter's south half (the platter is 4.4 m across and the gangway comes onto its west part): its rim
            // is under the threshold all the way across.
            ReliefWay.Lay(transform, ReliefWay.BanquetHall, "Lift threshold", new Vector3(x, y, z), new Vector3(x, y, z + GrandBanquetHallBuilder.EasyThresholdLong),
                          GrandBanquetHallBuilder.EasyTableWide, ReliefWay.BothRails);
            // And from the platter onto the dais: the platter is round and the dais's front straight, so the 0.1 m between
            // them at the platter's middle is 0.25 m a pace to either side - boards over it, no rails.
            float px = GrandBanquetHallBuilder.ClocheX[1], edge = GrandBanquetHallBuilder.DaisZ;
            ReliefWay.Lay(transform, ReliefWay.BanquetHall, "Dais threshold", new Vector3(px, y, edge - 1f), new Vector3(px, y, edge + .5f),
                          GrandBanquetHallBuilder.EasyTableWide, ReliefWay.NoRails);
            Open = true;
            enabled = false;
        }
    }
}
