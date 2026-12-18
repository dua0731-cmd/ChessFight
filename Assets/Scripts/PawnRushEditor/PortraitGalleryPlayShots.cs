using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using ChessFight.Game;
using ChessFight.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
#if CF_URP
using UnityEngine.Rendering.Universal;
#endif
using Object = UnityEngine.Object;

namespace ChessFight.PawnRush.Editor
{
    // Pictures of the royal portrait gallery (왕실 초상화 회랑) in Play Mode, so the Blender models are in them
    // (R1083, 2026-12-12): PortraitGalleryBuilder adds PortraitGalleryDressing only while playing, so the Edit-mode
    // validation's 16 pictures show the grey box alone. This one enters Play in an empty scene, places the section
    // prefab, waits for the dressing, then for each picture sets the obstacle clock to a fixed time (every mover goes
    // where the shared clock has it), waits a few physics steps and renders. Offline, nobody in it; state-driven devices
    // (the door, the seesaw, the rooms) stay as they start. Pictures only - nothing is judged, nothing in the project is
    // changed. Run it on the copy (Tools/Run-PortraitGallery.ps1 -Shots), never in the user's open Editor.
    //   Unity -batchmode -projectPath <copy> -executeMethod ChessFight.PawnRush.Editor.PortraitGalleryPlayShots.RunBatch
    //         -logFile <file> [-pgShots g3,g8,pg_09]
    // -pgShots picks pictures by zone (g0 .. g9) or by the start of a picture's name; none: all of them.
    // -pgLit (G9, pg-floor 12-13): the gallery's own light (PortraitGalleryLighting) as a player sees it - no lamp with the
    // camera, the camera on as the main camera (ZoneLight sees it) with post-processing, ZoneLight.Instant (no easing), the
    // camera at the picture's place while the clock settles. Without it, the pictures are taken as before.
    // -pgNoLod (pg-air 12-13): every model drawn whole, without PortraitGalleryDressing.Lod's far halves (to compare).
    // -pgPerf (G9): after the pictures, PortraitGalleryPerf times a few views (perf.txt, perf_views.csv in the same folder).
    // Results: Logs/PortraitGalleryShots/*.png and shots.txt.
    [InitializeOnLoad]
    public static class PortraitGalleryPlayShots
    {
        const string ActiveKey = "ChessFight.R1083.GalleryShots.Play", ExitKey = "ChessFight.R1083.GalleryShots.Exit",
                     PickKey = "ChessFight.R1083.GalleryShots.Pick", MadeKey = "ChessFight.R1083.GalleryShots.Made",
                     LitKey = "ChessFight.R1083.GalleryShots.Lit", PerfKey = "ChessFight.R1083.GalleryShots.Perf",
                     NoLodKey = "ChessFight.R1083.GalleryShots.NoLod", ZFightKey = "ChessFight.R1083.GalleryShots.ZFight",
                     ZFixKey = "ChessFight.R1083.GalleryShots.ZFix";
        const string Folder = "Logs/PortraitGalleryShots", Report = "shots.txt";
        const double Limit = 600.0;
        const int Width = 1600, Height = 900;

        // A picture: section-frame eye and target (x east, y up, z the way on), field of view, clock time, the zones it
        // shows and whether the hall's roof (everything above 23 m) is taken away for the sun.
        struct Shot
        {
            public string name, zones;
            public Vector3 eye, target;
            public float fov;
            public double time;
            public bool roofOff;
            // pg-air 12-13 (the effects): a run of `count` pictures `gap` s apart while the clock runs on from `time`
            // (the moments in between are what the effects show); `focus`: eye and target are offsets from that object
            // as it stands at the run's first picture.
            public string focus;
            public int count, part;
            public float gap;
            // pg-top 12-13: done at a run's first picture - "tear <p>" / "open <p>" (PortraitRooms.Pretend: partition p's
            // chute canvas torn / hidden door opened), so the run shows the moment after it
            public string act;
            // R1083 12-16 (the people's motion): the focus is looked up again at every picture of the run, so the camera
            // keeps the same offset from a person who walks (Follow)
            public bool follow;
            // R1083 12-16 (4th: the user's two pictures - a frame carrier's arm stretched, the restorer "조금 이상해"): eye and
            // target in the focus's own frame (turned with it: +z its front for a rigged person's pivot); a focus "name#n"
            // is the n-th object of that name (from 0)
            public bool own;
        }

        static Shot Run(string name, string zones, double time, string focus, Vector3 eye, Vector3 target, float fov, int count, float gap) =>
            new Shot { name = name, zones = zones, time = time, eye = eye, target = target, fov = fov, focus = focus, count = count, gap = gap };

        static Shot S(string name, string zones, double time, Vector3 eye, Vector3 target, float fov, bool roofOff = false) =>
            new Shot { name = name, zones = zones, time = time, eye = eye, target = target, fov = fov, roofOff = roofOff };

        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        // The validation's sixteen places (PortraitGalleryValidation.Pictures) first, then closer ones per zone.
        static readonly Shot[] All =
        {
            S("pg_01_overview", "g0 g8", 6.0, V(-48f, 78f, 18f), V(0f, 6f, 92f), 60f, true),
            S("pg_02_workshop_frames", "g1", 8.83, V(-6f, 9f, 12f), V(0f, .6f, 30f), 64f),
            S("pg_03_frame_hole", "g1", 8.83, V(-3.2f, 1.1f, 17.4f), V(0f, .8f, 17.4f), 60f),
            S("pg_04_portrait_door_servant", "g2", 9.0, V(12.5f, 1.9f, 49f), V(12.4f, 1.3f, 43f), 70f),
            S("pg_g2_door_reveals", "g2", 3.0, V(8.7f, 2.0f, 46.4f), V(10.6f, 1.5f, 43.0f), 72f),   // R1083 12-15: the opening's two reveals
            S("pg_g2_passage_north_end", "g2", 3.0, V(12.5f, 11.2f, 69.8f), V(12.4f, 11.0f, 77.0f), 72f),   // R1083 12-15: the user's second picture
            S("pg_g2_bridge_sill", "g2", 3.0, V(8.4f, 11.6f, 71.0f), V(10.4f, 9.4f, 74.6f), 70f),   // the bridge doorway's sill
            S("pg_outside_west", "g0 outside", 5.0, V(-42f, 20f, 52f), V(-12f, 10f, 100f), 60f),   // R1083 12-15: the outside skin, the user's first picture
            S("pg_outside_north", "g0 outside", 5.0, V(2f, 16f, 186f), V(0f, 12f, 158f), 60f),   // the north end (the user's third)
            S("pg_outside_east", "g0 outside", 5.0, V(44f, 14f, 120f), V(13f, 10f, 70f), 60f),
            S("pg_outside_above", "g0 outside", 5.0, V(-34f, 46f, 40f), V(-6f, 22f, 95f), 60f),
            S("pg_outside_south_below", "g0 outside", 5.0, V(-25f, -14f, -22f), V(0f, 4f, 30f), 60f),
            S("pg_05_servants_stair_eyes", "g2", 1.5, V(12.5f, 2.4f, 47.4f), V(12.5f, 6f, 66f), 72f),
            S("pg_06_keepers_from_the_gallery", "g2 g8", 1.5, V(1f, 7f, 50f), V(10f, 3.5f, 60f), 70f),
            S("pg_07_scaffold_seesaw", "g3", 4.0, V(11.8f, 11.2f, 74.3f), V(-10f, 9.3f, 80f), 66f),
            S("pg_08_seesaw_from_below", "g3", 9.0, V(-2f, 5f, 68f), V(0f, 9.5f, 77f), 62f),
            S("pg_09_store_racks", "g4", 7.0, V(-12.5f, 11.9f, 80.5f), V(-12.5f, 11.6f, 95f), 66f),
            S("pg_10_frame_beam", "g5", 3.0, V(-12.3f, 16f, 102.8f), V(10f, 13.4f, 110f), 62f),
            S("pg_11_beam_from_below", "g5", 3.0, V(2f, 5f, 97f), V(0f, 12.5f, 107f), 62f),
            S("pg_12_louvers", "g6", 5.0, V(11.6f, 20.3f, 128f), V(-10f, 18.3f, 134f), 66f),
            S("pg_13_louvers_from_above", "g6", 5.0, V(2f, 31f, 119f), V(0f, 18.5f, 131f), 55f, true),
            S("pg_14_portrait_rooms", "g7", 5.0, V(0f, 20.6f, 136f), V(0f, 19.8f, 143f), 62f),
            S("pg_15_rooms_from_above", "g7", 5.0, V(0f, 42f, 145f), V(0f, 18.5f, 150f), 52f, true),
            S("pg_16_exit", "g7", 5.0, V(1.5f, 20.2f, 154.8f), V(0f, 20f, 160f), 62f),
            S("pg_g7_west_landing", "g7", 5.0, V(-10.4f, 20.6f, 132.0f), V(-11.3f, 18.8f, 141.5f), 72f),   // R1083 12-15: the landing's floor and north end (the user saw grey there)
            S("pg_g7_west_landing_back", "g7", 5.0, V(-10.4f, 20.6f, 142.4f), V(-11.3f, 18.8f, 133.0f), 72f),   // its south end
            // G0 / G1: the foyer and the workshop from the floor
            S("pg_g1_foyer", "g0 g1 g8", 2.0, V(0f, 1.7f, -1f), V(0f, 3f, 20f), 70f),
            // G3: the tower and the portrait being restored, from the gallery's floor
            S("pg_g3_tower", "g3", 4.0, V(7f, 6.5f, 69f), V(0f, 8f, 77f), 62f),
            S("pg_g3_portrait", "g3", 4.0, V(-9f, 5.5f, 74f), V(-.6f, 5.5f, 77f), 66f),
            // G4: deeper in the store, and the rack bay
            S("pg_g4_store_up", "g4", 7.0, V(-12.5f, 12.4f, 92f), V(-12.5f, 14.2f, 104f), 66f),
            S("pg_g4_beam_doorway", "g4", 3.0, V(-12.6f, 15.9f, 102.4f), V(-10.1f, 15.4f, 105.0f), 70f),   // R1083 12-15: the doorway's jambs
            S("pg_g4_bridge_doorway", "g4", 7.0, V(-12.6f, 11.4f, 83.0f), V(-10.1f, 10.8f, 79.0f), 70f),   // the lower doorway's
            S("pg_g4_rack_bay","g4", 9.0, V(-11f, 11.8f, 84f), V(-16f, 12f, 87f), 70f),
            // G5: the beam from the side, the new king's portrait from below, the east upper floor
            S("pg_g5_beam_side", "g5", 3.0, V(-8f, 16.5f, 99f), V(8f, 13.5f, 108f), 62f),
            S("pg_g5_new_king", "g5", 3.0, V(-5f, 4f, 99f), V(0f, 8f, 107f), 64f),
            S("pg_g5_upper_floor", "g5", 3.0, V(12.2f, 15.6f, 110f), V(12.2f, 15f, 126f), 70f),
            // G8: the hall's long walls, its ceiling and skylight seen from inside (roof kept)
            S("pg_g8_hall_long", "g8", 2.0, V(0f, 3f, 8f), V(0f, 12f, 70f), 66f),
            S("pg_g8_west_wall", "g8", 2.0, V(6f, 4f, 52f), V(-10f, 10f, 64f), 70f),
            S("pg_g8_east_wall", "g8", 2.0, V(-6f, 4f, 80f), V(10f, 10f, 92f), 70f),
            S("pg_g8_ceiling", "g8", 2.0, V(0f, 12f, 70f), V(0f, 24f, 92f), 72f),
            S("pg_g8_ceiling_end", "g8", 2.0, V(0f, 16f, 112f), V(0f, 24f, 150f), 72f),
            S("pg_g8_north_exit", "g7 g8", 5.0, V(2.2f, 20.1f, 157.9f), V(0f, 21.3f, 160f), 86f),   // pg-top 12-13: the north end wall's exit face
            S("pg_g8_north_hall", "g8", 2.0, V(3f, 3f, 146f), V(0f, 7f, 160f), 72f),               // pg-top 12-13: under the balcony
            // pg-air 12-13, the effects (runs): the restorer reaching the plank's west end (it stops: paint jumps, dust),
            // gate 1 shutting (wheel sparks, the panel swinging), the climbing rack going in (scrape), crew 1 lifting,
            // swinging and laying a board
            Run("pg_fx_g3_seesaw", "g3 fx", 12.3, "PG restorer", V(2.6f, 1.6f, -1.6f), V(0f, .6f, 0f), 58f, 6, .2f),
            Run("pg_fx_g4_gate", "g4 fx", 5.5, null, V(-11.2f, 11.6f, 82.6f), V(-12.6f, 12.6f, 86.5f), 66f, 6, .2f),
            Run("pg_fx_g4_climb", "g4 fx", 8.2, null, V(-11.2f, 12f, 91f), V(-12.8f, 11.6f, 94.9f), 66f, 5, .3f),
            Run("pg_fx_g5_crew", "g5 fx", 7.9, "PG hanging crew 1", V(-5.5f, 3.8f, -5f), V(0f, 2f, 0f), 62f, 8, .3f),
            // the rigged people (pg-air, MotionAir): the store keeper reaching to gate 1 as it slides out and holding
            Run("pg_fx_g4_keeper", "g4 fx", 3.4, "PG store keeper", V(.5f, 1.6f, 1.3f), V(0f, 1f, 0f), 70f, 4, .6f),
            // 12-13: the wheels on the rail as gate 1's rack slides out (looking up at its carriage), and the restorer's
            // balance and brush from the plank's side
            Run("pg_fx_g4_wheels", "g4 fx", 4.6, null, V(-11.2f, 11.4f, 83.2f), V(-13.2f, 14.2f, 86.5f), 66f, 5, .25f),
            Run("pg_fx_g3_balance", "g3 fx", 13.6, "PG restorer", V(-2.8f, 1.5f, -2.2f), V(0f, .9f, 0f), 60f, 6, .4f),
            Run("pg_fx_g5_workers", "g5 fx", 7.9, "PG hanging crew 1", V(3.2f, 1.4f, -3f), V(0f, 1.2f, 0f), 60f, 6, .35f),
            // pg-air 12-13, G5's board warning (PortraitGalleryWarnLook): crew 1 grips slot 10 at 7.5 .. 8.1 s - off (7.42),
            // just on, through to just before the lift; then from above, the patch on the hall floor where its runner falls
            Run("pg_warn_g5_board", "g5 warn", 7.42, "PG hanging crew 1", V(3.2f, 1.4f, -3f), V(0f, .9f, 0f), 60f, 8, .09f),
            Run("pg_warn_g5_fall", "g5 warn", 7.6, "PG hanging crew 1", V(4f, 3f, -7f), V(-2f, -12f, 0f), 70f, 2, .4f),
            Run("pg_warn_g5_fall_b", "g5 warn", 7.6, "PG hanging crew 1", V(-4f, 3f, -7f), V(2f, -12f, 0f), 70f, 2, .4f),
            // pg-shell 12-13, G1 · G2 motion (Dressing.FxG12): the door bell swinging (8.18 s: ringing, at a swing's end) and
            // still (3 s), the keepers leaning in to their eye portraits (1.5 s: the first, third and fifth lit)
            S("pg_fx12_bell_ring", "g2", 8.18, V(6.8f, 3.4f, 41.2f), V(9.7f, 4.0f, 43f), 40f),
            S("pg_fx12_bell_rest", "g2", 3.0, V(6.8f, 3.4f, 41.2f), V(9.7f, 4.0f, 43f), 40f),
            S("pg_fx12_keepers_lean", "g2", 1.5, V(5.6f, 3.4f, 49.5f), V(9.2f, 2.8f, 56.5f), 58f),
            // pg-shell 12-13 (the dust, the motion): the door turned by its servant (8 .. 10 s) - dust off the wings' feet;
            // carried frame 1-1 walking toward the camera - the workers' steps and the frame's bob
            Run("pg_fx12_door_dust", "g2 fx", 8.3, null, V(12.4f, 1.6f, 48.2f), V(12.4f, .35f, 43.4f), 66f, 5, .3f),
            Run("pg_fx12_bell_dust", "g2 fx", 6.9, null, V(7.6f, 3.1f, 41.6f), V(9.7f, 3.9f, 43f), 46f, 4, .3f),
            // pg-shell 12-13, the warnings (PortraitGalleryWarnLook) off / just on / just before the move: the bell and the
            // door's floor (the bell rings at 7 s, the servant pushes at 8 s), the first eye portrait and its patch on the
            // stair (glowing 0 .. 0.8 s of its 6 s); the way as decals (PortraitGalleryWayDecals) in the foyer and up the stair
            S("pg_warn12_bell_off", "g2", 6.5, V(7.2f, 2.6f, 39.4f), V(11.6f, 1.6f, 43.4f), 64f),
            S("pg_warn12_bell_on", "g2", 7.05, V(7.2f, 2.6f, 39.4f), V(11.6f, 1.6f, 43.4f), 64f),
            S("pg_warn12_bell_near", "g2", 7.9, V(7.2f, 2.6f, 39.4f), V(11.6f, 1.6f, 43.4f), 64f),
            S("pg_warn12_eye_off", "g2", 5.0, V(12.5f, 2.3f, 46.6f), V(12.4f, 1.4f, 53f), 66f),
            S("pg_warn12_eye_on", "g2", 6.05, V(12.5f, 2.3f, 46.6f), V(12.4f, 1.4f, 53f), 66f),
            S("pg_warn12_eye_near", "g2", 6.7, V(12.5f, 2.3f, 46.6f), V(12.4f, 1.4f, 53f), 66f),
            S("pg_warn12_eye_hall", "g2", 6.7, V(5.6f, 3.4f, 49.5f), V(9.2f, 2.8f, 56.5f), 58f),
            S("pg_way_foyer", "g1", 2.0, V(0f, 2.2f, -1.5f), V(0f, 0f, 6f), 66f),
            S("pg_way_stair", "g2", 2.0, V(12.5f, 2.6f, 44.5f), V(12.5f, 1.2f, 52f), 66f),
            Run("pg_fx12_frame_walk", "g1 fx", 7.6, "PG carried frame 1-1", V(3.6f, 1.9f, -1.4f), V(0f, .9f, 0f), 62f, 6, .25f),
            // pg-top 12-13, ⑦ (Dressing.FxTop): partition 1's chute canvas tearing (both its portraits in view, 0 .. 1.4 s),
            // partition 2's hidden door opening (0 .. 1.25 s)
            Act(Run("pg_fx7_tear", "g7 fx", 5.0, null, V(-1.5f, 20.0f, 139.6f), V(-1.5f, 19.9f, 143.5f), 68f, 8, .2f), "tear 0"),
            Act(Run("pg_fx7_open", "g7 fx", 5.0, null, V(1.5f, 20.0f, 144.2f), V(1.5f, 19.9f, 147.5f), 74f, 6, .25f), "open 1"),
            Act(Run("pg_fx7_land", "g7 fx", 5.0, null, V(-1.5f, 16.4f, 152.6f), V(-1.5f, 15.3f, 150.6f), 78f, 4, .8f), "tear 2"),   // the shreds coming down into the servants' way
            Run("pg_fx6_crank", "g6 fx", 0.0, "PG servant at the louvers' crank", V(-2.6f, 1.2f, -1.6f), V(-.4f, .9f, 0f), 55f, 6, .2f),
            // pg-floor 12-13, the rigged people (Dressing.Motion.cs): the first keeper looking about, pointing as his eye warns
            // (6.0 s) and holding it while lit (6.8 s); the door's servant walking it round; G9 ⑦ the north end and a frame door
            Run("pg_rig_keeper", "g2 rig", 5.0, "PG gallery keeper", V(-3.4f, 1.6f, -2.2f), V(0f, 1.0f, .2f), 50f, 8, .35f),
            Run("pg_rig_keeper_front", "g2 rig", 5.0, "PG gallery keeper", V(.8f, 1.5f, -1.8f), V(-.1f, 1.0f, .1f), 58f, 8, .35f),
            // pg-floor 12-13: the first eye's beams over the stair, dark -> warning (growing) -> lit (flare) -> lit, from up the stair
            Run("pg_warn_eye_beams", "g2 g9", 5.6, null, V(13.9f, 3.6f, 55.6f), V(11.8f, 1.5f, 51f), 64f, 8, .35f),
            Run("pg_rig_door_servant", "g2 rig", 8.1, null, V(12.5f, 1.9f, 49f), V(12.4f, 1.3f, 43f), 70f, 5, .4f),
            S("pg_g9_north_end", "g8 g9", 6.0, V(0f, 8f, 118f), V(0f, 15f, 159f), 66f),
            S("pg_g9_exit", "g8 g9", 6.0, V(-3.5f, 20.2f, 158.1f), V(0f, 20.6f, 160.5f), 70f),
            S("pg_g9_dust", "g8 g9", 6.0, V(-2f, 4f, 60f), V(1f, 9f, 75f), 60f),
            S("pg_g9_frame_doors", "g1 g9", 8.83, V(-5.5f, 1.6f, 25.2f), V(-11f, 1.3f, 25.2f), 66f),
            // R1083 12-16 (the user: "깜빡 거리는 구간이 있어 맵 전체에 z-fighting 조사하고 고쳐"): where the scan found the most
            // faces over each other - with -ZFix (the pushes off) and without, to compare
            S("zf_g5_upper_wall", "g5", 6.0, V(3f, 17.5f, 112f), V(10.5f, 19.5f, 119f), 45f),
            S("zf_g1_foyer_arch", "g1", 6.0, V(0f, 2.5f, 1.5f), V(0f, 11.5f, 7.9f), 55f),
            S("zf_g8_vault", "g8", 6.0, V(-2f, 9f, 84f), V(0f, 25f, 98f), 50f),
            S("zf_g7_floors", "g7", 6.0, V(-1f, 19.5f, 142f), V(-6f, 18.2f, 150.5f), 55f),
            // R1083 12-16 (the user: "모든 기물 애니메이션을 자기가 무슨 역할을 하는 지 알 수 있게 다듬어"): the people at
            // work, close and following them - the frame carriers' hands on the post, the restorer walking both ways (her
            // face ahead) and at each end's stop (the bucket, the strokes over the edge), a crew worker's hook pole on the
            // board through one step (warning, lift, swing, lay)
            // R1083 12-16 (4th): close round a frame carrier and the restorer in their own frames (+z their front)
            Own(Run("pg_r4_carrier0_front", "g1 rig", 7.6, "pg_rig_knight_worker_rigged (model)#0", V(0f, 1.85f, 1.4f), V(0f, .9f, .3f), 50f, 2, .4f)),
            Own(Run("pg_r4_carrier0_left", "g1 rig", 7.6, "pg_rig_knight_worker_rigged (model)#0", V(-1.1f, 1.0f, .45f), V(0f, .85f, .45f), 50f, 2, .4f)),
            Own(Run("pg_r4_carrier0_right", "g1 rig", 7.6, "pg_rig_knight_worker_rigged (model)#0", V(1.1f, 1.0f, .45f), V(0f, .85f, .45f), 50f, 2, .4f)),
            Own(Run("pg_r4_carrier0_back", "g1 rig", 7.6, "pg_rig_knight_worker_rigged (model)#0", V(.35f, 1.6f, -1.0f), V(0f, .9f, .3f), 50f, 2, .4f)),
            Own(Run("pg_r4_carrier1_front", "g1 rig", 7.6, "pg_rig_knight_worker_rigged (model)#1", V(0f, 1.85f, 1.4f), V(0f, .9f, .3f), 50f, 2, .4f)),
            Own(Run("pg_r4_carrier1_left", "g1 rig", 7.6, "pg_rig_knight_worker_rigged (model)#1", V(-1.1f, 1.0f, .45f), V(0f, .85f, .45f), 50f, 2, .4f)),
            Own(Run("pg_r4_carrier1_right", "g1 rig", 7.6, "pg_rig_knight_worker_rigged (model)#1", V(1.1f, 1.0f, .45f), V(0f, .85f, .45f), 50f, 2, .4f)),
            Own(Run("pg_r4_restorer_front", "g3 rig", 6.0, "pg_rig_bishop_restorer_rigged (model)", V(0f, 1.1f, 1.5f), V(0f, .8f, 0f), 50f, 3, .5f)),
            Own(Run("pg_r4_restorer_left", "g3 rig", 6.0, "pg_rig_bishop_restorer_rigged (model)", V(-1.3f, 1.2f, .6f), V(0f, .8f, 0f), 50f, 2, .5f)),
            Own(Run("pg_r4_restorer_right", "g3 rig", 6.0, "pg_rig_bishop_restorer_rigged (model)", V(1.3f, 1.2f, .6f), V(0f, .8f, 0f), 50f, 2, .5f)),
            Own(Run("pg_r4_restorer_paint", "g3 rig", .1, "pg_rig_bishop_restorer_rigged (model)", V(.3f, 1.2f, 1.6f), V(0f, .7f, 0f), 55f, 6, .45f)),
            Follow(Run("pg_r3_frame_hands", "g1 rig", 7.6, "PG carried frame 1-1", V(2.6f, 1.4f, .4f), V(0f, .9f, 1.9f), 50f, 6, .3f)),
            Follow(Run("pg_r3_frame_hands_back", "g1 rig", 7.6, "PG carried frame 1-1", V(-2.2f, 1.6f, .9f), V(0f, .9f, 1.9f), 52f, 4, .45f)),
            Run("pg_r3_keeper", "g4 rig", 3.2, "PG store keeper", V(3.6f, 1.6f, 0f), V(0f, 1f, 0f), 66f, 8, .4f),
            Follow(Run("pg_r3_restorer_west", "g3 rig", 6.0, "PG restorer", V(-3f, 1.5f, 1.2f), V(0f, 1f, 0f), 50f, 4, .5f)),
            Follow(Run("pg_r3_restorer_east", "g3 rig", 19.0, "PG restorer", V(3f, 1.5f, 1.2f), V(0f, 1f, 0f), 50f, 4, .5f)),
            Follow(Run("pg_r3_restorer_paint", "g3 rig", .1, "PG restorer", V(.6f, 1.3f, 3.2f), V(0f, .5f, .6f), 55f, 9, .3f)),
            Follow(Run("pg_r3_restorer_paint_side", "g3 rig", 12.95, "PG restorer", V(2.8f, 1.2f, 1f), V(0f, .4f, .6f), 55f, 9, .3f)),
            Follow(new Shot { name = "pg_r3_bucket_colliders_walk", zones = "g3 rig", time = 6.0, focus = "PG restorer", eye = V(-.6f, 2.4f, 3.4f),
                              target = V(0f, .3f, 0f), fov = 50f, count = 3, gap = .6f, act = "show PG paint bucket" }),
            Follow(new Shot { name = "pg_r3_bucket_colliders_top", zones = "g3 rig", time = 6.0, focus = "PG restorer", eye = V(0f, 4.2f, .9f),
                              target = V(0f, 0f, 0f), fov = 50f, count = 2, gap = .6f, act = "show PG paint bucket" }),
            Follow(new Shot { name = "pg_r3_bucket_colliders_stop", zones = "g3 rig", time = 1.4, focus = "PG restorer", eye = V(.6f, 1.6f, 3.2f),
                              target = V(0f, .4f, .4f), fov = 55f, count = 2, gap = .6f, act = "show PG paint bucket" }),
            Follow(Run("pg_r3_restorer_paint_west", "g3 rig", 14.2, "PG restorer", V(-.4f, 1.1f, 3.2f), V(0f, .2f, .7f), 52f, 4, .3f)),
            // R1083 12-16 (the user: "여기 기물이 판자에 통과 되고 붓을 칠하는 과정이 자연스럽지 않아 붓이 좀 긴 것도 있고"):
            // she stops 0.5 m short of the plank's ends (east: drawn stop t 25.3 .. 3.0, west 12.4 .. 15.9), dips the
            // 0.8 m brush and paints the canvas standing on the edge in front of her (strokes about t 1.4 .. 2.6)
            Own(Run("pg_r5_restorer_paint_side", "g3 rig", 1.2, "pg_rig_bishop_restorer_rigged (model)", V(-1.8f, 1.3f, .6f), V(0f, .9f, .6f), 50f, 8, .2f)),
            Own(Run("pg_r5_restorer_paint_back", "g3 rig", 1.4, "pg_rig_bishop_restorer_rigged (model)", V(.6f, 1.9f, -1.3f), V(0f, .9f, .9f), 50f, 4, .35f)),
            Own(Run("pg_r5_restorer_paint_front", "g3 rig", 1.4, "pg_rig_bishop_restorer_rigged (model)", V(.3f, 1.4f, 2.2f), V(0f, .9f, 0f), 50f, 4, .35f)),
            Own(Run("pg_r5_restorer_dip", "g3 rig", .3, "pg_rig_bishop_restorer_rigged (model)", V(1.5f, 1.2f, 1.1f), V(0f, .5f, .3f), 50f, 4, .2f)),
            Own(Run("pg_r5_restorer_walk", "g3 rig", 6.0, "pg_rig_bishop_restorer_rigged (model)", V(1.4f, 1.3f, 1.7f), V(0f, 1f, 0f), 50f, 2, .5f)),
            Own(Run("pg_r5_restorer_paint_west", "g3 rig", 13.9, "pg_rig_bishop_restorer_rigged (model)", V(-1.8f, 1.3f, .6f), V(0f, .9f, .6f), 50f, 4, .35f)),
            Follow(Run("pg_r5_restorer_plank_end", "g3 rig", 1.5, "PG restorer", V(2.6f, 1.3f, -1.4f), V(.4f, .7f, .5f), 55f, 2, .6f)),
            Follow(Run("pg_r5_restorer_plank_end_w", "g3 rig", 14.0, "PG restorer", V(2.6f, 1.3f, 1.4f), V(.4f, .7f, -.5f), 55f, 2, .6f)),
            // (the user: "응, 옮겨줘") her body's collider (red) stands with her, short of the end, at both ends
            Follow(new Shot { name = "pg_r5_restorer_collider_e", zones = "g3 rig", time = 1.5, focus = "PG restorer", eye = V(2.6f, 1.3f, -1.4f),
                              target = V(.4f, .7f, 0f), fov = 55f, count = 1, gap = .5f, act = "show PG restorer body" }),
            Follow(new Shot { name = "pg_r5_restorer_collider_w", zones = "g3 rig", time = 14.0, focus = "PG restorer", eye = V(2.6f, 1.3f, 1.4f),
                              target = V(.4f, .7f, 0f), fov = 55f, count = 1, gap = .5f, act = "show PG restorer body" }),
            // R1083 12-16 (the user: "액자 나르는 고리 거는 구간에 가면 카메라가 뚫어서"): the east hanging places (lane 2)
            S("pg_c1_niche_in", "g0 g1 g8", 8.83, V(7.5f, 1.6f, 25.2f), V(12f, 1.2f, 25.2f), 60f),
            S("pg_c1_niche_out", "g0 g1 g8", 8.83, V(11.55f, 1.6f, 23.4f), V(4f, 1.1f, 26.5f), 70f),
            S("pg_c1_niche_up", "g0 g1 g8", 8.83, V(10.4f, .7f, 23.4f), V(11.8f, 2.3f, 26.5f), 70f),
            Follow(Run("pg_r3_crew_pole", "g5 rig", 7.45, "PG hanging crew 1", V(3.4f, 1.2f, -2.4f), V(0f, 1.4f, 0f), 58f, 9, .32f)),
            Follow(Run("pg_r3_crew_pole_low", "g5 rig", 7.45, "PG hanging crew 1", V(.8f, .4f, -3.4f), V(0f, 1.6f, 1f), 62f, 9, .32f)),
        };

        static Shot Act(Shot s, string act) { s.act = act; return s; }
        static Shot Follow(Shot s) { s.follow = true; return s; }
        static Shot Own(Shot s) { s.follow = true; s.own = true; return s; }

        static void DoAct(string act)
        {
            // R1083 12-16 (the user: "거기가 어딘 지 사진 찍어봐"): "show <name>" draws every grey box of that name (hidden
            // under the models) in plain red, so a picture shows where its collider is
            if (act.StartsWith("show ", StringComparison.Ordinal) && placed != null)
            {
                string name = act.Substring(5);
                var red = new Material(Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color")) { color = Color.red };
                if (red.HasProperty("_BaseColor")) red.SetColor("_BaseColor", Color.red);
                foreach (var t in placed.GetComponentsInChildren<Transform>(true))
                    if (t.name == name && t.TryGetComponent<Renderer>(out var r))
                    {
                        r.enabled = true;
                        r.forceRenderingOff = false;
                        r.sharedMaterial = red;
                    }
                return;
            }
            var words = act.Split(' ');
            var rooms = placed != null ? placed.GetComponentInChildren<PortraitRooms>(true) : null;
            if (rooms == null || words.Length < 2) return;
            int p = int.Parse(words[1], CultureInfo.InvariantCulture);
            if (words[0] == "tear") rooms.Pretend(p, rooms.Opened(p), true);
            if (words[0] == "open") rooms.Pretend(p, true, rooms.Torn(p));
        }

        static readonly List<Shot> todo = new List<Shot>();
        static GameObject placed;
        static Camera camera;
        static double began, placedAt, waitUntil;
        static int index, frames, made;
        static bool lit, perf, zfight, zfix;

        static PortraitGalleryPlayShots()
        {
            EditorApplication.playModeStateChanged += OnPlayMode;
            if (SessionState.GetBool(ExitKey, false) && !EditorApplication.isPlayingOrWillChangePlaymode)
                EditorApplication.delayCall += Finish;
        }

        static string F(double v) => v.ToString("0.##", CultureInfo.InvariantCulture);

        static void Log(string value)
        {
            Directory.CreateDirectory(Folder);
            File.AppendAllText(Path.Combine(Folder, Report), value + "\n");
            if (value.Length > 0) Debug.Log("[PortraitGalleryShots] " + value);
        }

        [MenuItem("ChessFight/Pawn Rush/Validate/Portrait Gallery Pictures (Play)", false, 215)]
        public static void RunMenu() => Run("", false, false);

        public static void RunBatch()
        {
            string pick = "";
            bool withLight = false, withPerf = false;
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "-pgShots" && i + 1 < args.Length) pick = args[i + 1];
                if (args[i] == "-pgLit") withLight = true;
                if (args[i] == "-pgPerf") withPerf = true;
                if (args[i] == "-pgNoLod") SessionState.SetBool(NoLodKey, true);
                if (args[i] == "-pgZFight") SessionState.SetBool(ZFightKey, true);   // R1083 12-16: PortraitGalleryZFight after the pictures
                if (args[i] == "-pgZFix") SessionState.SetBool(ZFixKey, true);       // the same without the pushes, and the pushes from it
            }
            Run(pick, withLight, withPerf);
        }

        static void Run(string pick, bool withLight, bool withPerf)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Directory.CreateDirectory(Folder);
            File.WriteAllText(Path.Combine(Folder, Report), "R1083 portrait gallery pictures in Play (" +
                DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + "), offline, nobody in it. Pick: " +
                (string.IsNullOrWhiteSpace(pick) ? "all" : pick) + (withLight ? ", the gallery's own light (-pgLit)" : "") + "\n");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            SessionState.SetString(PickKey, pick ?? "");
            SessionState.SetBool(LitKey, withLight);
            SessionState.SetBool(PerfKey, withPerf);
            SessionState.SetBool(ActiveKey, true);
            SessionState.SetBool(ExitKey, false);
            SessionState.SetInt(MadeKey, -1);
            EditorApplication.isPlaying = true;
        }

        // A picture is wanted when a token names one of its zones or starts its name.
        static bool Wanted(Shot s, string[] tokens)
        {
            if (tokens.Length == 0) return true;
            var zones = s.zones.Split(' ');
            foreach (var t in tokens)
            {
                if (s.name.StartsWith(t, StringComparison.OrdinalIgnoreCase)) return true;
                foreach (var z in zones) if (string.Equals(z, t, StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        static void OnPlayMode(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(ActiveKey, false))
            {
                var tokens = SessionState.GetString(PickKey, "").Split(new[] { ',', ' ', ';' }, StringSplitOptions.RemoveEmptyEntries);
                todo.Clear();
                foreach (var s in All)
                {
                    if (!Wanted(s, tokens)) continue;
                    if (s.count <= 0) { todo.Add(s); continue; }
                    for (int i = 0; i < s.count; i++)
                    {
                        var p = s;
                        p.part = i;
                        p.name = s.name + "_" + (i + 1).ToString("00");
                        todo.Add(p);
                    }
                }
                placed = null; camera = null;
                index = -1; frames = 0; made = 0;
                lit = SessionState.GetBool(LitKey, false);
                perf = SessionState.GetBool(PerfKey, false);
                zfight = SessionState.GetBool(ZFightKey, false);
                SessionState.EraseBool(ZFightKey);
                zfix = SessionState.GetBool(ZFixKey, false);
                SessionState.EraseBool(ZFixKey);
                PortraitGalleryDressing.ZFixOn = !zfix;
                PortraitGalleryDressing.LodOn = !SessionState.GetBool(NoLodKey, false);
                SessionState.EraseBool(NoLodKey);
                began = EditorApplication.timeSinceStartup;
                EditorApplication.update -= Tick;
                EditorApplication.update += Tick;
            }
            if (change == PlayModeStateChange.EnteredEditMode && SessionState.GetBool(ExitKey, false)) Finish();
        }

        static void Tick()
        {
            if (!EditorApplication.isPlaying) return;
            try
            {
                if (EditorApplication.timeSinceStartup - began > Limit) throw new InvalidOperationException("ran over " + Limit + " s");
                if (placed == null)
                {
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PortraitGalleryValidation.SectionPrefab);
                    placed = Object.Instantiate(prefab);
                    placedAt = Time.timeAsDouble;
                    Stage();
                    return;
                }
                frames++;
                // The section builds in Awake and dresses in Start: give it a moment.
                if (index < 0)
                {
                    if (frames < 10 || Time.timeAsDouble - placedAt < .5) return;
                    // and PortraitGalleryDressing.ZFix's pushes all in (R1083 12-16: spread over the first second or so)
                    var dressed = placed.GetComponentInChildren<PortraitGalleryDressing>(true);
                    if (dressed != null && !dressed.ZFixDone) return;
                    Log(placed.GetComponentInChildren<PortraitGalleryDressing>(true) != null
                        ? "dressing on (" + todo.Count + " pictures)" : "NO DRESSING: the pictures show the grey box");
                    Next();
                    return;
                }
                if (index >= todo.Count)
                {
                    if (zfight || zfix)
                    {
                        // PortraitGalleryDressing.ZFix spreads its pushes over the first second or so
                        var dressing = placed.GetComponentInChildren<PortraitGalleryDressing>(true);
                        if (dressing != null && !dressing.ZFixDone) return;
                        Log(PortraitGalleryZFight.Scan(placed.transform, Folder, zfix));
                        zfight = zfix = false;
                        PortraitGalleryDressing.ZFixOn = true;
                    }
                    if (perf)
                    {
                        perf = false;
                        PortraitGalleryPerf.Measure(placed.transform, camera, Folder);
                        Log("perf: perf.txt, perf_views.csv");
                    }
                    Stop();
                    return;
                }
                // Movers read the clock in Update / FixedUpdate: a few physics steps at the picture's time.
                if (frames < 4 || Time.timeAsDouble < waitUntil) return;
                Take(todo[index]);
                Next();
            }
            catch (Exception e)
            {
                Log("FAIL  " + e.GetType().Name + ": " + e.Message + "\n" + e.StackTrace);
                Stop();
            }
        }

        static void Next()
        {
            index++;
            frames = 0;
            if (index >= todo.Count) return;
            var next = todo[index];
            double at = next.time;
            if (next.count > 0)
            {
                // a run: the clock set once at its first picture, then running with the frames
                if (next.part == 0)
                {
                    if (!string.IsNullOrEmpty(next.act)) DoAct(next.act);
                    runWall = Time.timeAsDouble + .15;
                    runFocus = null;
                    ObstacleClock.Use(() => at + Math.Max(0.0, Time.timeAsDouble - runWall));
                }
                waitUntil = runWall + next.part * next.gap;
                if (lit) Aim(next);
                return;
            }
            ObstacleClock.Use(() => at);
            waitUntil = Time.timeAsDouble + .15;
            if (lit) Aim(todo[index]);   // the light follows the camera in LateUpdate: there before the picture
        }

        static double runWall;
        static Vector3? runFocus;
        static Quaternion runTurn = Quaternion.identity;

        static void Aim(Shot s)
        {
            var frame = placed.transform;
            Vector3 eye = frame.TransformPoint(s.eye), target = frame.TransformPoint(s.target);
            if (!string.IsNullOrEmpty(s.focus))
            {
                if (runFocus == null || s.follow)
                {
                    Transform f = null;
                    string name = s.focus;
                    int nth = 0, hash = name.LastIndexOf('#');
                    if (hash > 0 && int.TryParse(name.Substring(hash + 1), out nth)) name = name.Substring(0, hash);
                    else nth = 0;
                    foreach (var t in placed.GetComponentsInChildren<Transform>(true))
                        if (t.name == name && nth-- == 0) { f = t; break; }
                    runFocus = f != null ? f.position : frame.position;
                    runTurn = f != null && s.own ? f.rotation : frame.rotation;
                }
                eye = runFocus.Value + runTurn * s.eye;
                target = runFocus.Value + runTurn * s.target;
            }
            camera.transform.position = eye;
            camera.transform.rotation = Quaternion.LookRotation(target - eye, Vector3.up);
            camera.fieldOfView = s.fov;
            camera.aspect = (float)Width / Height;
        }

        // A sun, the skybox's light and a lamp with the camera (the servants' ways inside the walls have no window).
        static void Stage()
        {
            RenderSettings.skybox = AssetDatabase.GetBuiltinExtraResource<Material>("Default-Skybox.mat");
            RenderSettings.ambientMode = AmbientMode.Skybox;
            RenderSettings.ambientIntensity = 1f;
            var sun = new GameObject("Shots sun").AddComponent<Light>();
            sun.type = LightType.Directional; sun.intensity = 1.2f; sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(72f, -30f, 0f);
            RenderSettings.sun = sun;
            camera = new GameObject("Shots camera").AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.Skybox;
            camera.nearClipPlane = .1f; camera.farClipPlane = 800f;
            camera.enabled = false;
            if (lit)
            {
                // the main camera, on (ZoneLight.View looks for it), drawing into a small texture of its own between
                // pictures; post-processing on (the gallery's grade); the light set at once, not eased in
                camera.tag = "MainCamera";
                camera.targetTexture = new RenderTexture(64, 36, 16);
                camera.enabled = true;
#if CF_URP
                camera.GetUniversalAdditionalCameraData().renderPostProcessing = true;
#endif
                ZoneLight.Instant = true;
                return;
            }
            var lamp = new GameObject("Shots lamp").AddComponent<Light>();
            lamp.type = LightType.Point; lamp.range = 30f; lamp.intensity = 1.4f; lamp.shadows = LightShadows.None;
            lamp.transform.SetParent(camera.transform, false);
        }

        static void Take(Shot s)
        {
            var frame = placed.transform;
            var hidden = new List<Renderer>();
            if (s.roofOff)
                foreach (var r in placed.GetComponentsInChildren<Renderer>(false))
                    if (r.enabled && frame.InverseTransformPoint(r.bounds.min).y >= 23f) { r.enabled = false; hidden.Add(r); }
            Aim(s);
            var texture = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32);
            var before = RenderTexture.active;
            Texture2D picture = null;
            try
            {
                texture.Create();
                var request = new RenderPipeline.StandardRequest { destination = texture };
                if (GraphicsSettings.currentRenderPipeline != null && RenderPipeline.SupportsRenderRequest(camera, request))
                    RenderPipeline.SubmitRenderRequest(camera, request);
                else { camera.targetTexture = texture; camera.Render(); camera.targetTexture = null; }
                RenderTexture.active = texture;
                picture = new Texture2D(Width, Height, TextureFormat.RGB24, false);
                picture.ReadPixels(new Rect(0f, 0f, Width, Height), 0, 0);
                picture.Apply();
                File.WriteAllBytes(Path.Combine(Folder, s.name + ".png"), picture.EncodeToPNG());
                made++;
                Log("      picture " + s.name + ".png (" + s.zones + ", clock " + F(s.time) + " s" + (s.roofOff ? ", roof off" : "") + ")");
            }
            finally
            {
                RenderTexture.active = before;
                if (picture != null) Object.DestroyImmediate(picture);
                texture.Release();
                Object.DestroyImmediate(texture);
                foreach (var r in hidden) if (r != null) r.enabled = true;
            }
        }

        static void Stop()
        {
            EditorApplication.update -= Tick;
            ObstacleClock.Use(null);
            if (lit) ZoneLight.Instant = false;
            SessionState.SetInt(MadeKey, made);
            SessionState.SetBool(ActiveKey, false);
            SessionState.SetBool(ExitKey, true);
            EditorApplication.isPlaying = false;
        }

        static void Finish()
        {
            SessionState.SetBool(ExitKey, false);
            int n = SessionState.GetInt(MadeKey, -1);
            Log(n > 0 ? n + " pictures in " + Folder : "NO PICTURES");
            if (Application.isBatchMode) EditorApplication.Exit(n > 0 ? 0 : 1);
        }
    }
}
