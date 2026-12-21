using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;
using Look = ChessFight.PawnRush.RoyalClockTowerLook;
using T = ChessFight.PawnRush.PortraitGalleryTimes;

namespace ChessFight.PawnRush
{
    // What makes the portrait gallery a section of the round: eight checkpoints (the design's), the floor that ends a run
    // (deep under the hall), the progress path, the beats, the signs and the arrows. A fall of more than 8 m (off one of the
    // three crossings into the gallery) is the character's own FallDistanceRespawn; a chute in the portrait rooms (3.5 m)
    // and a rack (3.6 m) are climbed back out of (the design's way back).
    public static partial class PortraitGalleryBuilder
    {
        static void Course(CourseBuilder b)
        {
            Checkpoints(b);
            b.Trigger<KillVolume>("PG kill volume (deep)", V(-40f, -14f, -20f), V(40f, -12f, 180f));
            DeadZones(b);
            ProgressRoute(b);
            Signs(b);
            // 12-19 (the user: "바닥 글도 지워"): no floor words any more (FloorWords stays, unused); the arrows stay.
        }

        // ------------------------------------------------------------------ checkpoints

        // portrait_gallery_layout.py CHECKPOINTS; each trigger over the whole floor it stands on. The round makes them 0 .. 7
        // (slot 3's).
        static void Checkpoints(CourseBuilder b)
        {
            CourseBuilder.CoverFloor(b.Checkpoint(0, V(0f, 0f, 1.5f), 0f, 10f), -FoyerX, FoyerX, -1.5f, 5f);                      // the foyer
            CourseBuilder.CoverFloor(b.Checkpoint(1, V(12.5f, 0f, 47.5f), 0f, 4f), PassX0, PassX1, 45.5f, StairZ0);               // the stair's foot
            CourseBuilder.CoverFloor(b.Checkpoint(2, V(12.5f, BridgeY, 72.5f), 270f, 4f), PassX0, PassX1, LadderZ, StepZ1);        // the bridge's east doorstep
            CourseBuilder.CoverFloor(b.Checkpoint(3, V(-12.5f, BridgeY, 82.5f), 0f, 4f), StoreX0, StoreX1, StoreZ0, RampZ0);      // the store's doorstep
            CourseBuilder.CoverFloor(b.Checkpoint(4, V(-12.5f, BeamY, 100f), 0f, 4f), StoreX0, StoreX1, StepZ + .5f, StoreZ1);    // the 14 m landing
            CourseBuilder.CoverFloor(b.Checkpoint(5, V(12.5f, BeamY, 112f), 0f, 4f), PassX0, PassX1, UpZ0, UpLadderZ);            // the east upper floor
            CourseBuilder.CoverFloor(b.Checkpoint(6, V(12.5f, SkyY, 125.5f), 270f, 4f), PassX0, PassX1, UpRampZ1, UpZ1);          // the skylight's doorstep
            CourseBuilder.CoverFloor(b.Checkpoint(7, V(0f, SkyY, 140.5f), 0f, 10f), -HallX, HallX, ApronZ0 + .2f, ApronZ1);       // the balcony's apron
        }

        // ------------------------------------------------------------------ the dead zones past checkpoint 3

        // 12-19 (user: "3번 체크 포인트를 통과 후 밑에 데드존을 설치 … 올라갈 수록 낙하 판정을 조금씩 올려"): the 8 m rule the design
        // leaned on (FallDistanceRespawn) counts only inside an area a section covers, and the gallery covers none, so a fall
        // into the hall past checkpoint 3 landed on the closed floor and stayed there. Past it the walls are shut but for
        // the doorsteps, so a fall into the hall comes only off the store's doorstep ledge (9.5 m, z 78 - 82.5), the frame
        // beam and its two doorsteps (14 m, z 102 - 112), and the skylight walk, its doorsteps and the west landing's and the
        // balcony's rails (18.5 m, z 126 - 140). One layer of air under each, DeadDrop under its floor, so the judgement
        // rises with the course: the higher the fall started, the higher it is caught. Their z ranges meet, so a fall that
        // drifts north or south is still caught. Each lies in the hall's open air between the wall faces, away from every
        // way: nothing walks the hall floor past the standing portraits (z 49), and the lowest layer lets through whoever
        // comes up into it from that floor. The lowest layer reaches south under the seesaw scaffold too (checkpoint 2's,
        // 9.5 m, z 72 - 82: the user, "시소 밑에도 넣어"), the design's "fall off it, back at checkpoint 2".
        const float DeadDrop = 6f, DeadThick = 1.5f;
        static void DeadZones(CourseBuilder b)
        {
            void Layer(string name, float floor, float z0, float z1) =>
                b.Trigger<KillVolume>(name, V(-HallX, floor - DeadDrop - DeadThick, z0), V(HallX, floor - DeadDrop, z1));
            // checkpoints 2 - 3: the seesaw scaffold and its doorsteps, the store's doorstep ledge (9.5 m) - caught 3.5 m over
            // the hall floor
            b.Trigger<KillVolume>("PG dead zone (9.5 m: the seesaw scaffold, the store's doorstep)", V(-HallX, BridgeY - DeadDrop - 1f, BridgeE.z - 4f),
                                  V(HallX, BridgeY - DeadDrop, BeamOpenZ0 - 3f)).CatchOnlyFallsFromAbove();
            // checkpoints 4 - 5: the frame beam and its doorsteps (14 m) - caught at 8 m
            Layer("PG dead zone (14 m: the frame beam)", BeamY, BeamOpenZ0 - 3f, (UpBeamOpenZ1 + SkyOpenZ0) * .5f + 2f);
            // checkpoints 6 - 7: the skylight walk, the west landing and the balcony (18.5 m) - caught at 12.5 m, up to the
            // balcony's mass (its underside at 13.5 m from z 140.2)
            Layer("PG dead zone (18.5 m: the skylight walk and the balcony)", SkyY, (UpBeamOpenZ1 + SkyOpenZ0) * .5f + 2f, PocketZ0 - .3f);
        }

        // ------------------------------------------------------------------ the progress path

        // One route (portrait_gallery_layout.py WAY): through the crate rows' gaps and the frames' lanes, the door, the stair
        // and its ladder, west over the scaffold, the store, up the climbing rack, east along the beam, the upper floor's
        // ladder and ramp, west on the louvers, the landing, through the first portrait of each partition to the exit.
        static void ProgressRoute(CourseBuilder b)
        {
            var route = new List<Vector3>();
            var legs = new List<string>();
            void P(string beat, float x, float y, float z)
            {
                route.Add(V(x, y, z));
                legs.Add(beat);
            }
            P(BeatFoyer, 0f, 0f, 0f);
            P(BeatFoyer, 0f, 0f, 6f);
            float[] laneMid = { 17.4f, 25.2f, 33f };
            for (int r = 0; r < RowZ0.Length; r++)
            {
                float gx = (GapX0[r] + GapX1[r]) * .5f;
                P(BeatFrames, gx, 0f, RowZ0[r] - 1f);
                P(BeatFrames, gx, 0f, RowZ1[r] + .5f);
                if (r < laneMid.Length) P(BeatFrames, gx, 0f, laneMid[r]);
            }
            P(BeatDoor, 8f, 0f, 41f);
            P(BeatDoor, 11.2f, 0f, 43f);
            P(BeatDoor, 12.5f, 0f, 45.5f);
            P(BeatEyes, 12.5f, 0f, StairZ0);
            P(BeatEyes, 12.5f, StairTop, StairZ1);
            P(BeatEyes, 12.5f, StairTop, LadderFootZ - .3f);   // R1127: the leaning ladder's foot
            P(BeatEyes, 12.5f, BridgeY, LadderZ - .4f);
            P(BeatSeesaw, 12.5f, BridgeY, 74f);
            P(BeatSeesaw, BridgeE.x, BridgeY, BridgeE.z);
            P(BeatSeesaw, BridgeW.x, BridgeY, BridgeW.z);
            P(BeatRacks, -12.5f, BridgeY, 80f);
            P(BeatRacks, -12.5f, BridgeY, RampZ0);
            P(BeatRacks, -12.5f, StoreY, RampZ1);
            P(BeatRacks, -12.5f, StoreY, T.ClimbZ - .4f);
            P(BeatRacks, -12.5f, BeamY, T.ClimbZ - .4f);
            P(BeatBoards, -12.5f, BeamY, StepZ + 1f);
            P(BeatBoards, -12.5f, BeamY, BeamW.z);
            P(BeatBoards, BeamW.x, BeamY, BeamW.z);
            P(BeatBoards, BeamE.x, BeamY, BeamE.z);
            P(BeatUpper, 12.5f, BeamY, BeamE.z);
            P(BeatUpper, 12.5f, BeamY, UpLadderZ - .4f);
            P(BeatUpper, 12.5f, LoftY, UpLadderZ - .4f);
            P(BeatUpper, 12.5f, LoftY, UpLadderZ1);
            P(BeatUpper, 12.5f, SkyY, UpRampZ1);
            P(BeatUpper, 12.5f, SkyY, SkyE.z);
            P(BeatLouvers, SkyE.x, SkyY, SkyE.z);
            P(BeatLouvers, SkyW.x, SkyY, SkyW.z);
            P(BeatRooms, -11f, SkyY, SkyW.z);
            P(BeatRooms, -11f, SkyY, 140.5f);
            for (int k = 0; k < T.PartitionZ.Length; k++)
            {
                float x = T.DoorWest[k], z = T.PartitionZ[k];
                P(BeatRooms, x, SkyY, z - .9f);
                P(BeatRooms, x, SkyY, z + T.PartT + .6f);
            }
            P(BeatRooms, 0f, SkyY, ExitZ - .8f);
            P(BeatRooms, 0f, SkyY, ExitZ);

            var go = new GameObject("ProgressPath");
            go.transform.SetParent(b.parent, false);
            var points = route.ToArray();
            go.AddComponent<ProgressPath>().Configure(points, (Vector3[])points.Clone(), legs.ToArray());
        }

        // ------------------------------------------------------------------ beats

        const string BeatFoyer = "0 현관", BeatFrames = "1 빈 액자 나르기", BeatDoor = "1→2 빙글 도는 초상화 문", BeatEyes = "2 눈구멍의 회랑지기",
                     BeatSeesaw = "3 물감통 시소 비계", BeatRacks = "4 그림 걸이 철망", BeatBoards = "5 옮겨 까는 발판", BeatUpper = "동쪽 위층",
                     BeatLouvers = "6 빛 가림 덧살", BeatRooms = "7 그림 뒤의 문";

        // Areas for the HUD, the CSV and the loading camera, in the section frame; the first that holds a pawn wins.
        public static SectionBeat[] Beats() => new[]
        {
            new SectionBeat(BeatLouvers, V(-HallX, SkyY - 4f, SkyE.z - 3f), V(HallX, CeilY, SkyW.z + 3f)),
            new SectionBeat(BeatRooms, V(LandX0, PocketY - 1f, LandZ0), V(HallX, CeilY, ExitZ)),
            new SectionBeat(BeatUpper, V(HallX - SkyLedge, BeamY - .5f, UpZ0), V(WallX, CeilY, UpZ1)),
            new SectionBeat(BeatBoards, V(StoreX0, BeamY - .5f, StepZ), V(HallX, LoftY + 1f, UpZ0 + 4f)),
            new SectionBeat(BeatRacks, V(BayX0, BridgeY - 1f, StoreZ0), V(-HallX + Ledge, LoftY, StoreZ1)),
            new SectionBeat(BeatSeesaw, V(-HallX, BridgeY - 4f, BridgeE.z - 3f), V(HallX, PassCeil, BridgeW.z + 3f)),
            new SectionBeat(BeatSeesaw, V(HallX - Ledge, BridgeY - .5f, LadderZ), V(PassX1, PassCeil, StepZ1)),
            new SectionBeat(BeatEyes, V(PassX0, -.5f, PassZ0 + .6f), V(PassX1, PassCeil, LadderZ)),
            new SectionBeat(BeatDoor, V(-HallX, -.5f, RowZ1[3]), V(WallX + .6f, DoorLid + 1f, PassZ0 + .6f)),
            new SectionBeat(BeatFrames, V(-HallX - NicheD, -.5f, HallZ0 - .5f), V(HallX + NicheD, 6f, RowZ1[3])),
            new SectionBeat(BeatFoyer, V(-FoyerX - .5f, -1f, -2f), V(FoyerX + .5f, 8f, HallZ0)),
        };

        // ------------------------------------------------------------------ signs and arrows

        // Each place's rule, on its sign and on the floor (FloorWords).
        const string Rule1 = "빈 액자 나르기: 일꾼들이 빈 액자를 나른다 · 액자 구멍으로 다이빙해 뚫고 지나갈 것 · 궤짝 줄마다 틈은 하나",
                     RuleDoor = "빙글 도는 초상화 문: 날개를 우클릭으로 잡고 밀 것 · 무거운 쪽으로 돈다 · 종이 울리면 하인이 거꾸로 민다",
                     Rule2 = "눈구멍의 회랑지기: 초상화의 눈이 노래지면 곧 빛이 든다 · 빛 안에서 움직이면 들켜 계단 밑으로 · 멈춰 서면 안전",
                     Rule3 = "물감통 시소: 판 끝이 고정 판과 0.6 m 안으로 맞을 때 오르내릴 것 · 무게가 무거운 쪽으로 기운다",
                     Rule4 = "그림 걸이 철망: 철망이 통로를 막았다 연다 · 단에는 나와 있는 오르는 철망으로만 오른다",
                     Rule5 = "옮겨 까는 발판: 일꾼이 잡은 판이 두 번 덜컹이면 곧 들린다 · 틈은 한 판일 때 뛰어넘을 것",
                     Rule6 = "빛 가림 덧살: 누운 살만 밟힌다 · 띠와 함께 걸을 것",
                     Rule7 = "그림 뒤의 문: 칸막이마다 그림 하나는 하인의 문, 하나는 미끄럼판 · 몸이 그림을 지나야 알 수 있다 · 찢긴 그림과 열린 문을 볼 것";

        // "N. 장소: 할 일" signs over head height, no collider; each turned to whoever comes to it (yaw 0: read coming from
        // -z, 90: coming from -x, -90: coming from +x, 180: coming from +z).
        static void Signs(CourseBuilder b)
        {
            var at = b.parent;
            // 12-19 (the user, with a picture of the workshop's: "1번 2번 이런 글 씨는 지워줘" / "글이 안지워 졌잖아"): the
            // rule signs on the walls are gone (each place's rule is on the floor, FloorWords); then ("출구도 지워", with
            // pictures of the name over the foyer and the exit's) the name and the exit's sign too. No sign is left.
            _ = at;
        }

        // Gold arrows along the way at its turns (the rampart's ">").
        static void TheWay(CourseBuilder b)
        {
            var at = b.Group("PG the way");
            void Lay(float y, params Vector2[] points)
            {
                for (int i = 1; i < points.Length; i++)
                {
                    Vector3 from = V(points[i - 1].x, y, points[i - 1].y), to = V(points[i].x, y, points[i].y), d = to - from;
                    float length = d.magnitude;
                    if (length < .05f) continue;
                    var turn = Quaternion.LookRotation(d / length, Vector3.up);
                    for (float s = 1.5f; s < length - .5f; s += 4f)
                        Chevron(at, from + d / length * s + V(0f, .03f, 0f), turn);
                }
            }
            foreach (var (y, points) in WayLines()) Lay(y, points);
        }

        // The way's flat stretches (floor height, x-z points in order), as the arrows and the floor words lay them.
        static IEnumerable<(float y, Vector2[] points)> WayLines()
        {
            Vector2 Q(float x, float z) => new Vector2(x, z);
            yield return (0f, new[] { Q(0f, 1f), Q(0f, 8f), Q(-5f, 11f), Q(-5f, 17.4f), Q(5f, 17.4f), Q(5f, 25.2f), Q(-5f, 25.2f), Q(-5f, 33f), Q(5f, 33f), Q(5f, 40f), Q(9.5f, 43f) });
            yield return (0f, new[] { Q(12.5f, 45.2f), Q(12.5f, StairZ0) });
            yield return (StairTop, new[] { Q(12.5f, StairZ1 + .2f), Q(12.5f, LadderFootZ - .1f) });
            yield return (BridgeY, new[] { Q(12.5f, LadderZ + .5f), Q(12.5f, 74f), Q(BridgeE.x + .2f, 74f) });
            yield return (BridgeY, new[] { Q(BridgeW.x - .2f, 80f), Q(-12.5f, 80f), Q(-12.5f, RampZ0) });
            yield return (BeamY, new[] { Q(-12.5f, StepZ + .5f), Q(-12.5f, BeamW.z), Q(BeamW.x + .2f, BeamW.z) });
            yield return (BeamY, new[] { Q(BeamE.x - .2f, BeamE.z), Q(12.5f, BeamE.z), Q(12.5f, UpLadderZ - .4f) });
            yield return (SkyY, new[] { Q(12.5f, UpRampZ1 + .2f), Q(12.5f, SkyE.z), Q(SkyE.x + .2f, SkyE.z) });
            yield return (SkyY, new[] { Q(-11f, SkyW.z), Q(-11f, 140.5f), Q(-4f, 140.5f) });
        }

        // The rules on the floor (the user 12-19, "바닥 안내 글자를 5m 간격으로" - on the floor, every 5 m): along each of
        // the way's stretches, every WordsEvery metres, the rule of the place it is in (before the hall and on the east
        // upper floor, the next place's), laid flat and read walking the way on: its name, then each " · " part on a line
        // of its own, sized so its longest line is WordsWide across. Pictures only, no collider; drawn with the flag
        // drill yard's one-sided sign text (PortraitGalleryFloorWords) so stone in front of a word hides it.
        const float WordsEvery = 5f, WordsWide = 3f, WordsLift = .03f;

        static void FloorWords(CourseBuilder b)
        {
            var at = b.Group("PG floor words");
            at.gameObject.AddComponent<PortraitGalleryFloorWords>();
            var beats = Beats();
            foreach (var (y, points) in WayLines())
            {
                float next = WordsEvery * .5f, walked = 0f;
                for (int i = 1; i < points.Length; i++)
                {
                    Vector3 from = V(points[i - 1].x, y, points[i - 1].y), to = V(points[i].x, y, points[i].y), d = to - from;
                    float length = d.magnitude;
                    if (length < .05f) continue;
                    for (; next <= walked + length; next += WordsEvery)
                    {
                        Vector3 p = from + d / length * (next - walked);
                        string rule = RuleAt(beats, p + V(0f, .5f, 0f));
                        if (rule != null) FloorWord(at, rule, p + V(0f, WordsLift, 0f), d / length);
                    }
                    walked += length;
                }
            }
        }

        static string RuleAt(SectionBeat[] beats, Vector3 p)
        {
            foreach (var beat in beats)
            {
                if (p.x < beat.min.x || p.x > beat.max.x || p.y < beat.min.y || p.y > beat.max.y || p.z < beat.min.z || p.z > beat.max.z) continue;
                switch (beat.name)
                {
                    case BeatFoyer: case BeatFrames: return Rule1;
                    case BeatDoor: return RuleDoor;
                    case BeatEyes: return Rule2;
                    case BeatSeesaw: return Rule3;
                    case BeatRacks: return Rule4;
                    case BeatBoards: return Rule5;
                    case BeatUpper: case BeatLouvers: return Rule6;
                    case BeatRooms: return Rule7;
                }
            }
            return null;
        }

        static void FloorWord(Transform parent, string rule, Vector3 at, Vector3 along)
        {
            // "N. 장소: a · b · c" -> "N. 장소\na\nb\nc"
            int colon = rule.IndexOf(": ", System.StringComparison.Ordinal);
            var lines = new List<string>();
            if (colon > 0) { lines.Add(rule.Substring(0, colon)); rule = rule.Substring(colon + 2); }
            lines.AddRange(rule.Split(new[] { " · " }, System.StringSplitOptions.RemoveEmptyEntries));
            int longest = 1;
            foreach (var l in lines) longest = Mathf.Max(longest, l.Length);
            // a line is about .384 m a size high (YardKit.Label: 64 pt at .06), a Hangul letter about as wide
            float size = Mathf.Clamp(WordsWide / (longest * .384f * .95f), .3f, .6f);
            var text = Look.Sign(parent, string.Join("\n", lines), Vector3.zero, size);
            text.gameObject.name = "PG floor word";
            // flat, read from above (TextMesh's -z up), its top along the way
            text.transform.SetPositionAndRotation(parent.TransformPoint(at), parent.rotation * Quaternion.LookRotation(Vector3.down, along));
        }

        // An arrow ">" pointing along `turn`: two gold bars.
        static void Chevron(Transform parent, Vector3 at, Quaternion turn)
        {
            foreach (float s in new[] { -1f, 1f })
            {
                var arm = turn * Quaternion.Euler(0f, s * 40f, 0f);
                YardKit.Box(parent, "PG arrow", at - arm * V(0f, 0f, .45f), V(.2f, .02f, 1f), Arrow, YardKit.Solid.None, arm);
            }
        }
    }
}
