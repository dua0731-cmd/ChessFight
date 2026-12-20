using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using ChessFight.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
#if CF_URP
using UnityEngine.Rendering.Universal;
#endif
using Object = UnityEngine.Object;
using T = ChessFight.PawnRush.RoyalKitchenTimes;

namespace ChessFight.PawnRush.Editor
{
    // Pictures of the royal kitchen (왕궁 주방) in Play Mode, so the Blender models are in them (R1097, 2026-12-14; the user:
    // "오키 유니티에 넣어"): RoyalKitchenBuilder adds RoyalKitchenDressing only while playing, so the Edit-mode validation's
    // pictures show the grey box alone. The portrait gallery's way (PortraitGalleryPlayShots): Play in an empty scene, the
    // section prefab placed, the dressing given a moment, then for each picture the obstacle clock held at a fixed time and a
    // render. Offline, nobody in it. Pictures only - nothing is judged, nothing in the project is changed. Run it on the copy
    // (Tools/Run-RoyalKitchen.ps1 -Shots), never in the user's open Editor.
    //   Unity -batchmode -projectPath <copy> -executeMethod ChessFight.PawnRush.Editor.RoyalKitchenPlayShots.RunBatch
    //         -logFile <file> [-rkShots k1,rk_04] [-rkGrey] [-rkNoLod]
    // -rkShots picks pictures by zone (k1 k2 k3) or by the start of a name; none: all. -rkGrey: the dressing off (the same
    // places with the grey box, to compare; names end in _grey). -rkNoLod: every model drawn whole.
    // 12-16 (z-fighting): -rkZFight scans, after the pictures, for faces in one plane over each other as drawn
    // (RoyalKitchenZFight, zfight.txt); -rkZFix the same with RoyalKitchenDressing.ZFix's pushes off, and writes the
    // pushes (zfix.txt). -rkShots zf_none: no pictures, the scan only.
    // Results: Logs/RoyalKitchenShots/*.png and shots.txt.
    [InitializeOnLoad]
    public static class RoyalKitchenPlayShots
    {
        const string ActiveKey = "ChessFight.R1097.KitchenShots.Play", ExitKey = "ChessFight.R1097.KitchenShots.Exit",
                     PickKey = "ChessFight.R1097.KitchenShots.Pick", MadeKey = "ChessFight.R1097.KitchenShots.Made",
                     GreyKey = "ChessFight.R1097.KitchenShots.Grey", NoLodKey = "ChessFight.R1097.KitchenShots.NoLod",
                     ZFightKey = "ChessFight.R1097.KitchenShots.ZFight", ZFixKey = "ChessFight.R1097.KitchenShots.ZFix",
                     NoLightKey = "ChessFight.R1097.KitchenShots.NoLight", GameKey = "ChessFight.R1097.KitchenShots.Game";
        const string Folder = "Logs/RoyalKitchenShots", Report = "shots.txt";
        const double Limit = 600.0;
        const int Width = 1600, Height = 900;

        // eye and target in the kitchen's frame (floor 0; RoyalKitchenBuilder's coordinates), at a clock time
        struct Shot
        {
            public string name, zones;
            public Vector3 eye, target;
            public float fov;
            public double time;
        }

        static Shot S(string name, string zones, double time, Vector3 eye, Vector3 target, float fov) =>
            new Shot { name = name, zones = zones, time = time, eye = eye, target = target, fov = fov };

        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        // RoyalKitchenValidation's fourteen places first, then closer ones per zone.
        static readonly Shot[] All =
        {
            S("rk_01_overview", "k1 k2 k3", 6.5, V(96f, 74f, -42f), V(6f, 3f, 58f), 52f),
            S("rk_02_gallery_to_the_dresser", "k1", 1.0, V(-8f, 13.2f, 3f), V(-31f, 8f, 14f), 62f),
            S("rk_03_plate_racks_wet_plates", "k1", 2.7, V(-24.5f, 15.5f, 7.5f), V(-31f, 6f, 16f), 64f),
            S("rk_04_drum_tunnel", "k1", .6, V(-31f, 1.9f, 20.5f), V(-31f, 1.4f, 40f), 72f),
            S("rk_05_drums_crank_warning", "k1", 6.1, V(-17f, 10f, 30f), V(-31f, 2f, 42f), 60f),
            S("rk_06_pump_low", "k1", T.PumpCycle - .3, V(-26.6f, 9.8f, 50.5f), V(-31f, 2.6f, 58f), 64f),
            S("rk_07_pump_top", "k1", T.PumpLift + .2, V(-26.6f, 9.8f, 50.5f), V(-31f, 4.5f, 59f), 64f),
            S("rk_08_worktable_choppers", "k2", .5, V(-33f, 7.4f, 63f), V(8f, 4.4f, 63.1f), 60f),
            S("rk_09_board_over_the_pit", "k2", 6.5, V(19f, 13.5f, 50f), V(33f, 7f, 65f), 60f),
            S("rk_10_range_pans", "k2", .3, V(36f, 11.8f, 69f), V(36f, 7.4f, 85f), 66f),
            S("rk_11_mantel_roasts", "k3", 10.0, V(37f, 15.5f, 102f), V(10f, 11.5f, 102f), 60f),
            S("rk_12_mantel_from_above", "k3", 10.0, V(12f, 26f, 90f), V(10f, 11f, 102f), 56f),
            S("rk_13_pot_stair_serving", "k3", 10.0, V(-3f, 16.5f, 97.5f), V(-28f, 15f, 106f), 62f),
            S("rk_14_room_from_the_serving_gallery", "k1 k2 k3", 6.5, V(-31f, 23f, 110f), V(5f, 3f, 52f), 72f),
            // the room from outside (main 12-14, the user's free-camera pictures: the shell was see-through from out there)
            S("rk_out_low_south_east", "k1 k2 k3", 3.0, V(78f, 16f, -28f), V(5f, 6f, 50f), 55f),
            S("rk_out_above", "k1 k2 k3", 3.0, V(8f, 75f, 30f), V(8f, 0f, 62f), 62f),
            // K1 from a pawn's height: in at the servants' door, the dresser's tiers from below, a drum's mouth and its hoops,
            // the brush between drums, the sinks and the screen, the pump's ring and lever, the west wall's bays
            S("rk_k1_door_gallery", "k1", 1.0, V(0f, 11.6f, 1.5f), V(-20f, 9f, 8f), 70f),
            S("rk_k1_dresser_below", "k1", 2.7, V(-22f, 2f, 4f), V(-32f, 8f, 15f), 66f),
            S("rk_k1_drum_mouth", "k1", 6.1, V(-24f, 3.2f, 21.5f), V(-31f, 3f, 29f), 60f),
            S("rk_k1_brush_gap", "k1", .6, V(-31f, 1.4f, 27f), V(-31f, 1f, 32f), 70f),
            // R1097 12-17: the cradle's rollers under drum 2, from the wedge beside it in the gap - 0.4 s apart, turning
            // R1097 12-17: the way as gold decals (RoyalKitchenWayDecals) - on the flagstones past the scullery, on the worktable, the mantel
            S("rk_way_floor", "k1", 3.0, V(-29.5f, 2.4f, 27.5f), V(-31f, 0f, 21.5f), 62f),
            S("rk_way_worktable", "k2", 3.0, V(-29f, 7.2f, 60.5f), V(-23f, 4.4f, 63.1f), 62f),
            S("rk_way_mantel", "k3", 3.0, V(37.5f, 15f, 92f), V(33f, 11.8f, 102f), 62f),
            S("rk_k1_cradle_rollers_a", "k1", 1.0, V(-28.3f, .7f, 29.6f), V(-29.6f, .25f, 33.5f), 70f),
            S("rk_k1_cradle_rollers_b", "k1", 1.4, V(-28.3f, .7f, 29.6f), V(-29.6f, .25f, 33.5f), 70f),
            S("rk_k1_sinks_screen", "k1", 3.0, V(-22f, 4.5f, 24f), V(-34f, 2.5f, 44f), 62f),
            S("rk_k1_pump_close", "k1", T.PumpLift + .2, V(-25f, 7.5f, 53f), V(-31f, 6f, 56f), 60f),
            S("rk_k1_west_wall", "k1", 3.0, V(-20f, 9f, 60f), V(-38f, 11f, 80f), 66f),
            // K2 close (rk-mid): the worktable's front and leek bowls, a cleaver over the lane, the carried boards, the ash
            // trench and the range's hot face, the pots and the strip, the firewood stair, the east wall with the cooks'
            // props, the flagstones and a drain
            // R1097 kitchen light (12-17): the hearth's glow from a pawn's height, the west wall's high windows, the smoke
            // under the vault (RoyalKitchenLighting; no zone or grade here - the pictures' camera is not the game's)
            S("rk_light_hearth_front", "k3", 10.0, V(9f, 5f, 82f), V(9f, 3f, 102f), 64f),
            S("rk_light_west_windows", "k1 k2", 3.0, V(-6f, 12f, 48f), V(-38f, 18.4f, 52f), 60f),
            S("rk_light_vault_smoke", "k1 k2 k3", 3.0, V(10f, 8f, 14f), V(10f, 26f, 70f), 70f),
            S("rk_k2_worktable_front", "k2", 3.0, V(-6f, 8f, 52f), V(-14f, 4f, 63f), 62f),
            S("rk_k2_cleaver_lane", "k2", .5, V(-2f, 8.6f, 63.1f), V(6f, 4.8f, 63.1f), 58f),
            S("rk_k2_carried_boards", "k2", .5, V(17f, 9.5f, 57f), V(23.5f, 4.6f, 65f), 58f),
            S("rk_k2_trench_hot_face", "k2", 3.0, V(22f, 6f, 57f), V(32f, -1f, 70f), 62f),
            S("rk_k2_pots_strip", "k2", .3, V(30f, 17f, 52f), V(44f, 9f, 66f), 60f),
            S("rk_k2_firewood_stair", "k2", 3.0, V(25f, 13f, 82f), V(36f, 9f, 93f), 62f),
            S("rk_k2_east_wall_props", "k2", 3.0, V(14f, 9f, 18f), V(50f, 8f, 36f), 64f),
            S("rk_k2_floor_drain", "k2", 3.0, V(6f, 5f, 30f), V(8f, 0f, 42f), 60f),
            // 12-15: the Tripo cooks (RoyalKitchenDressing.Cooks.cs), each at a moment of his device (-Pick rk_cook); after
            // the rework each also from beside him, close, where his hands and what they hold show. The board cooks' eye
            // stands a metre over the range's brass rail (12-16: at 7.4 it sat 0.3 m from the rail, cut into grey slivers by
            // the near plane - they looked like a blade in the cook's coat)
            S("rk_cook_washer", "k3", 1.2, V(-14f, 10f, 11f), V(-23f, 5.5f, 15f), 60f),
            S("rk_cook_washer_scrub", "k3", 1.0, V(-26.5f, 8f, 23f), V(-24.8f, 3.2f, 15f), 50f),
            S("rk_cook_washer_rinse", "k3", 2.8, V(-26.5f, 8f, 23f), V(-24.8f, 3.2f, 15f), 50f),
            S("rk_cook_scrubber", "k3", 3.0, V(-14f, 10f, 34f), V(-22f, 5f, 40f), 60f),
            S("rk_cook_scrubber_rim", "k3", 3.0, V(-21.2f, 7f, 27.8f), V(-25.1f, 3.4f, 39.5f), 50f),
            S("rk_cook_pump_low", "k3", T.PumpCycle - .3, V(-16f, 10f, 50f), V(-23.5f, 5.5f, 55.5f), 60f),
            S("rk_cook_pump_top", "k3", T.PumpLift + .2, V(-16f, 10f, 50f), V(-23.5f, 5.5f, 55.5f), 60f),
            S("rk_cook_pump_rope_low", "k3", T.PumpCycle - .3, V(-24.9f, 7.2f, 42.4f), V(-26.2f, 4.2f, 54.1f), 50f),
            S("rk_cook_pump_rope_top", "k3", T.PumpLift + .2, V(-24.9f, 7.2f, 42.4f), V(-26.2f, 4.2f, 54.1f), 50f),
            S("rk_cook_choppers_strike", "k3", .03, V(-14f, 11f, 59f), V(-14f, 5.5f, 73f), 72f),
            S("rk_cook_choppers_pause", "k3", 2.7, V(-14f, 11f, 59f), V(-14f, 5.5f, 73f), 72f),
            S("rk_cook_chopper_cut", "k3", .9 + .08, V(-4f, 13f, 61f), V(-10.5f, 6f, 70f), 50f),
            S("rk_cook_chopper_sweep", "k3", .9 + 2.5, V(-4f, 13f, 61f), V(-10.5f, 6f, 70f), 50f),
            S("rk_cook_boards_table", "k3", 1.0, V(24f, 11f, 60f), V(24f, 5.5f, 74f), 64f),
            S("rk_cook_boards_shove", "k3", 3.6, V(24f, 11f, 60f), V(24f, 5.5f, 74f), 64f),
            S("rk_cook_board_block", "k3", 1.0, V(33.9f, 8.4f, 71.2f), V(21.5f, 3.2f, 71.2f), 50f),
            S("rk_cook_board_watch", "k3", 4.5, V(33.9f, 8.4f, 71.2f), V(21.5f, 3.2f, 71.2f), 50f),
            S("rk_cook_saucier_flick", "k3", T.TossWarn + .25, V(31f, 12f, 88f), V(24f, 5f, 84f), 62f),
            S("rk_cook_saucier_pan", "k3", .7, V(23.6f, 6.6f, 95.7f), V(25.6f, 3f, 84f), 50f),
            S("rk_cook_keeper", "k3", 1.5, V(25f, 10f, 99f), V(20f, 5f, 95f), 64f),
            S("rk_cook_keeper_poker", "k3", 1.5, V(9f, 7f, 96f), V(20f, 2.6f, 99.5f), 50f),
            // 12-16: the staging (RoyalKitchenFx; the user: "이제 연출 효과 vfx를 넣을거야 ..."), -Pick rk_fx. For these the
            // clock runs into the moment (FxLead s) before it is held, so a moment's burst (a stroke landing, a board tipping,
            // the wet plates coming down) has happened; rk_fx_roast_flare turns a roast over for the picture.
            S("rk_fx_hearth", "k3", 3.0, V(34f, 15f, 96f), V(8f, 6f, 102f), 62f),
            S("rk_fx_hearth_low", "k3", 3.0, V(9f, 3.5f, 86f), V(9f, 5f, 102f), 70f),
            // R1097 12-17 (the user: "연기가 여기 머물러 있어"): along the hearth towards its keeper (the user's picture), 0.6 s apart - rising
            S("rk_fx_hearth_smoke_a", "k3", 3.0, V(6f, 4.6f, 96.5f), V(22f, 6.5f, 101.5f), 64f),
            S("rk_fx_hearth_smoke_b", "k3", 3.6, V(6f, 4.6f, 96.5f), V(22f, 6.5f, 101.5f), 64f),
            S("rk_fx_roast_flare", "k3", 3.0, V(12f, 17f, 92f), V(11f, 6f, 101f), 62f),
            // R1097 12-17 (the user: "흰색 부분 칠해주고 … 왼쪽으로 돌려서 왼쪽 바닥으로"): rack 2's loose roast turned (cut side up), from
            // behind someone on mantel piece 1 as the user saw it, and 0.2 s into its turn from above the mantel's north-west (rolling south, its cut side comes up north, facing it).
            S("rk_roast_turned", "k3", 1.0, V(25f, 14.6f, 102f), V(17f, 11.6f, 102f), 55f),
            S("rk_roast_turning", "k3", 1.0, V(13f, 15f, 104f), V(19f, 12f, 102f), 55f),
            S("rk_fx_ash_pit", "k2", 3.0, V(31f, 2.5f, 57f), V(31f, -3.5f, 72f), 64f),
            // R1097 12-17 ("서서히 확"): pan 1 swelling 0.8 s and 0.4 s before its warning, then early in it
            // R1097 12-17 (the user: "여기 벽이 없어"): the range's south-west corner under the front strip's south end
            S("rk_range_sw_a", "k2", 3.0, V(30f, 3.2f, 49f), V(35.5f, 4.5f, 56f), 62f),
            S("rk_range_sw_b", "k2", 3.0, V(41f, 3.2f, 49f), V(36f, 4.5f, 56f), 62f),
            S("rk_range_sw_c", "k2", 3.0, V(30.5f, 9.5f, 52f), V(35f, 6f, 56f), 62f),
            S("rk_fx_pan_build_a", "k2", 4.0, V(29f, 12f, 70f), V(36f, 7.8f, 77f), 55f),
            S("rk_fx_pan_build_b", "k2", 4.4, V(29f, 12f, 70f), V(36f, 7.8f, 77f), 55f),
            S("rk_fx_pan_warning_early", "k2", .1, V(29f, 12f, 70f), V(36f, 7.8f, 77f), 55f),
            S("rk_fx_pan_warning", "k2", .35, V(29f, 12f, 70f), V(36f, 7.8f, 77f), 55f),
            S("rk_fx_pan_toss", "k2", .75, V(29f, 12f, 70f), V(36f, 8.5f, 77f), 55f),
            // 12-20 (the user: "후라이팬 불이 ai 느낌" / "물 넣어주고"): a pan resting, close; the sinks from beside the drums
            S("rk_fx_pan_calm", "k2", 2.5, V(29f, 12f, 70f), V(36f, 7.8f, 77f), 55f),
            S("rk_fx_pan_side", "k2", 4.4, V(32.5f, 9.4f, 73f), V(36f, 7.6f, 79f), 55f),
            S("rk_fx_pan_above", "k2", 2.5, V(44f, 17f, 73f), V(36f, 7.4f, 83f), 55f),
            S("rk_fx_pan_above_warning", "k2", .35, V(44f, 17f, 73f), V(36f, 7.4f, 83f), 55f),
            S("rk_fx_sink_water", "k1", 3.0, V(-31.6f, 6.2f, 27f), V(-36f, 4.2f, 35f), 60f),
            S("rk_fx_pots_steam", "k2", 3.0, V(30f, 17f, 50f), V(44f, 13f, 66f), 60f),
            S("rk_fx_board_tip", "k2", 8.25, V(30f, 18f, 50f), V(43f, 11.5f, 60f), 55f),
            S("rk_fx_wet_plates", "k1", 2.75, V(-30f, 14f, 5f), V(-31.5f, 10f, 12f), 60f),
            S("rk_fx_plates_splash", "k1", 3.08, V(-30f, 14f, 5f), V(-31.5f, 10f, 12f), 60f),
            S("rk_fx_pump_spout", "k1", 1.0, V(-29.5f, 8f, 51f), V(-36f, 5f, 56.5f), 55f),
            S("rk_fx_drum_brush", "k1", .6, V(-31f, 1.4f, 27f), V(-31f, 1f, 32f), 70f),
            S("rk_fx_cleaver", "k2", 2.33, V(-2f, 8.6f, 63.1f), V(6f, 4.8f, 63.1f), 58f),
            // 12-16, the user's four pictures: the ash pit's brick walls from inside it (they were back faces), the soup and a
            // board's splash in it, cleaver 3's glint as it comes down (pause 0.8) and its shadow high and landing, the
            // drums' barrels turning (the same view 1 s apart: the staves and hoops move round)
            S("rk_fx_pit_wall", "k2", 3.0, V(32.2f, -2.6f, 60f), V(29.2f, -2.2f, 78f), 70f),
            S("rk_fx_pit_south_wall", "k2", 3.0, V(31f, -2.4f, 88f), V(30.5f, -2.4f, 58f), 70f),
            S("rk_fx_soup", "k2", 3.0, V(39f, 15.5f, 55f), V(44.5f, 11.3f, 61f), 55f),
            S("rk_fx_soup_splash", "k2", 9.15, V(48.5f, 16f, 54.5f), V(43.5f, 11.3f, 60.5f), 58f),
            S("rk_fx_cleaver_glint", "k2", 5.04, V(-2f, 8.6f, 63.1f), V(6f, 5.8f, 63.1f), 50f),
            S("rk_fx_cleaver_shadow_high", "k2", 1.0, V(.6f, 10.5f, 63f), V(4.2f, 4.6f, 63.1f), 48f),
            S("rk_fx_cleaver_shadow_down", "k2", 2.0, V(.6f, 10.5f, 63f), V(4.2f, 4.6f, 63.1f), 48f),
            S("rk_fx_drums_a", "k1", 1.0, V(-24.5f, 9.5f, 22f), V(-31f, 3f, 33f), 55f),
            S("rk_fx_drums_b", "k1", 2.0, V(-24.5f, 9.5f, 22f), V(-31f, 3f, 33f), 55f),
            // 12-16 z-fighting (RoyalKitchenZFight's largest pairs; before = -ZFix, the pushes off; after = -ZFight): the east
            // wall's outside where two bays overlap, the range body's face over the ash trench, the hob and its coal beds,
            // the hearth's east cheek from below, the servants' door from in and out, the worktable's foot, the serving lift
            // from below, the spice shelf, the crates by the east wall
            S("rk_zf_east_wall_outside", "k2", 3.0, V(76f, 12f, 78f), V(52f, 10f, 78f), 50f),
            S("rk_zf_range_body", "k2", 3.0, V(29f, 3f, 68f), V(34f, 2.6f, 74.3f), 60f),
            S("rk_zf_hob", "k2", 3.0, V(31f, 12f, 72f), V(38f, 7.4f, 82f), 55f),
            S("rk_zf_hearth_cheek", "k3", 3.0, V(35.5f, 2.5f, 91f), V(38.4f, 6.7f, 96.4f), 60f),
            S("rk_zf_servants_door", "k1", 3.0, V(-2f, 14f, 12f), V(-7.2f, 19f, 0f), 60f),
            S("rk_zf_servants_door_outside", "k1", 3.0, V(0f, 18f, -22f), V(0f, 18f, 0f), 55f),
            S("rk_zf_worktable_foot", "k2", 3.0, V(-2f, 3f, 58f), V(-2.6f, 1.7f, 65f), 60f),
            S("rk_zf_serving_lift", "k3", 3.0, V(-30f, 16.5f, 104f), V(-35.5f, 20.2f, 108.8f), 60f),
            S("rk_zf_spice_shelf", "k2", 3.0, V(-9f, 7.5f, 61f), V(-3.5f, 6.8f, 61.4f), 60f),
            S("rk_zf_crates", "k2", 3.0, V(40f, 7f, 48f), V(44.7f, 2.5f, 52.2f), 55f),
        };
        const double FxLead = 1.5;

        // 12-19 (the user: "접시 꽂이는 연출 애니메이션 부터 다시 만들어야 해 지금 너무 부자연스러워"): the plate racks as a run of
        // frames, 0.15 s apart over a row's 6 s, from the east (the tiers in profile), from the top tier (a pawn's view) and
        // from the scullery (the racks' north faces, where the hand holds the wet plates) - only when picked by name (-Pick rk_seq_racks), never in the run of all pictures.
        static IEnumerable<Shot> Sequences()
        {
            for (int i = 0; i <= 40; i++)
            {
                double t = i * .15;
                yield return S("rk_seq_racks_a_" + i.ToString("000"), "seq", t, V(-16f, 9.5f, 14.5f), V(-31f, 7.5f, 16.5f), 62f);
                yield return S("rk_seq_racks_b_" + i.ToString("000"), "seq", t, V(-31f, 14.6f, 7f), V(-31f, 9.5f, 15f), 70f);
                yield return S("rk_seq_racks_c_" + i.ToString("000"), "seq", t, V(-24f, 12f, 27f), V(-31f, 7f, 15f), 60f);
                yield return S("rk_seq_racks_d_" + i.ToString("000"), "seq", t, V(-27f, 23f, 22f), V(-32f, 4.5f, 16f), 52f);
                yield return S("rk_seq_racks_e_" + i.ToString("000"), "seq", t, V(-30.5f, 16.5f, 27.5f), V(-31f, 6f, 17f), 60f);
                yield return S("rk_seq_racks_f_" + i.ToString("000"), "seq", t, V(-30f, 11f, 25.5f), V(-31.5f, .3f, 21.5f), 55f);   // 12-19: the plates breaking on the flagstones
                yield return S("rk_seq_racks_g_" + i.ToString("000"), "seq", t, V(-29.2f, 3.6f, 23.4f), V(-31.6f, .1f, 21.2f), 60f);   // ... up close
                yield return S("rk_seq_brush_a_" + i.ToString("000"), "seq", t, V(-23.5f, 10f, 36.25f), V(-31f, .5f, 36.25f), 60f);   // 12-20: brush 2 swung in its gap (from over the screen)
                yield return S("rk_seq_brush_b_" + i.ToString("000"), "seq", t, V(-31f, 1.8f, 31.2f), V(-31f, .7f, 36.25f), 70f);   // ... from inside drum 2, looking north
            }
        }

        static readonly List<Shot> todo = new List<Shot>();
        static GameObject placed;
        static Transform kitchen;
        static Camera camera;
        static double began, placedAt, waitUntil, flareAt = double.NaN;
        static int index, frames, made;
        static bool grey, zfight, zfix, noLight, game;
        static int zPass = -1;
        static double zAt;

        static RoyalKitchenPlayShots()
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
            if (value.Length > 0) Debug.Log("[RoyalKitchenShots] " + value);
        }

        [MenuItem("ChessFight/Pawn Rush/Validate/Royal Kitchen Pictures (Play)", false, 216)]
        public static void RunMenu() => Run("", false, false);

        public static void RunBatch()
        {
            string pick = "";
            bool withGrey = false, noLod = false;
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "-rkShots" && i + 1 < args.Length) pick = args[i + 1];
                if (args[i] == "-rkGrey") withGrey = true;
                if (args[i] == "-rkNoLod") noLod = true;
                if (args[i] == "-rkZFight") SessionState.SetBool(ZFightKey, true);   // 12-16: RoyalKitchenZFight after the pictures
                if (args[i] == "-rkZFix") SessionState.SetBool(ZFixKey, true);       // the same without the pushes, and the pushes
                if (args[i] == "-rkNoLight") SessionState.SetBool(NoLightKey, true);   // R1097 kitchen light: the models on URP Lit, to compare (names end in _nolight)
                // R1097 kitchen light (12-17, the user: "주방이 좀 어두워졌어"): the pictures as the game shows them - the camera the
                // screen's (MainCamera, on), so the places' light and grade follow it, and post-processing on (names end in _game)
                if (args[i] == "-rkGame") SessionState.SetBool(GameKey, true);
            }
            Run(pick, withGrey, noLod);
        }

        static void Run(string pick, bool withGrey, bool noLod)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Directory.CreateDirectory(Folder);
            File.AppendAllText(Path.Combine(Folder, Report), "\nR1097 royal kitchen pictures in Play (" +
                DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + "), offline, nobody in it. Pick: " +
                (string.IsNullOrWhiteSpace(pick) ? "all" : pick) + (withGrey ? ", grey box (-rkGrey)" : "") + (noLod ? ", no LOD" : "") + "\n");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            SessionState.SetString(PickKey, pick ?? "");
            SessionState.SetBool(GreyKey, withGrey);
            SessionState.SetBool(NoLodKey, noLod);
            SessionState.SetBool(ActiveKey, true);
            SessionState.SetBool(ExitKey, false);
            SessionState.SetInt(MadeKey, -1);
            EditorApplication.isPlaying = true;
        }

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
                foreach (var s in All) if (Wanted(s, tokens)) todo.Add(s);
                if (tokens.Length > 0) foreach (var s in Sequences()) if (Wanted(s, tokens)) todo.Add(s);
                placed = null; kitchen = null; camera = null;
                index = -1; frames = 0; made = 0;
                grey = SessionState.GetBool(GreyKey, false);
                RoyalKitchenDressing.Enabled = !grey;
                RoyalKitchenDressing.LodOn = !SessionState.GetBool(NoLodKey, false);
                zfight = SessionState.GetBool(ZFightKey, false);
                zfix = SessionState.GetBool(ZFixKey, false);
                SessionState.EraseBool(ZFightKey);
                SessionState.EraseBool(ZFixKey);
                RoyalKitchenDressing.ZFixOn = !zfix;
                zPass = -1;
                noLight = SessionState.GetBool(NoLightKey, false);
                RoyalKitchenLighting.Enabled = !noLight;
                game = SessionState.GetBool(GameKey, false);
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
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(RoyalKitchenValidation.SectionPrefab);
                    placed = Object.Instantiate(prefab);
                    placedAt = Time.timeAsDouble;
                    Stage();
                    return;
                }
                frames++;
                if (index < 0)
                {
                    if (frames < 10 || Time.timeAsDouble - placedAt < .5) return;
                    // and RoyalKitchenDressing.ZFix's pushes all in (12-16: spread over the first frames)
                    var dressed = placed.GetComponentInChildren<RoyalKitchenDressing>(true);
                    if (!grey && dressed != null && !dressed.ZFixDone) return;
                    kitchen = placed.transform.Find(RoyalKitchenSection.ContentName + "/" + RoyalKitchenBuilder.KitchenName) ?? placed.transform;
                    var dressing = placed.GetComponentInChildren<RoyalKitchenDressing>(true);
                    Log(grey ? "grey box (dressing off) - " + todo.Count + " pictures"
                        : dressing != null ? "dressing on: " + dressing.Covered.Count + " grey pieces covered, " + dressing.Lods.Count +
                                             " LOD groups, " + dressing.Culls.Count + " cull groups - " + todo.Count + " pictures"
                        : "NO DRESSING: the pictures show the grey box");
                    if (!grey) GreyLeft();
                    // R1097 kitchen light (12-17): what lights the models in these pictures (the stage's sun and lamp light only
                    // what is still URP Lit: the grey box, the FX)
                    var light = placed.GetComponentInChildren<RoyalKitchenLighting>(true);
                    if (!grey)
                        Log(light != null ? "kitchen light: " + light.Twinned + " materials on " + light.ModelRenderers + " model renderers drawn with "
                                            + RoyalKitchenLighting.ShaderName + " (fire, windows, hemisphere, smoke)"
                                          : "NO KITCHEN LIGHT: the models are on URP Lit under the stage's sun");
                    Next();
                    return;
                }
                if (index >= todo.Count)
                {
                    if ((zfight || zfix) && !grey && !ZScan()) return;
                    if (!grey && todo.Exists(x => x.name == "rk_fx_hearth_low")) FireCost();
                    Stop();
                    return;
                }
                if (!double.IsNaN(flareAt) && Time.timeAsDouble >= flareAt)
                {
                    flareAt = double.NaN;
                    var fx = placed.GetComponentInChildren<RoyalKitchenFx>(true);
                    if (fx != null) fx.FlareForPicture(2, 0);
                }
                if (frames < 4 || Time.timeAsDouble < waitUntil) return;
                // R1097 12-17: rack 2's loose roast turned over a while ago (its cut side up, the user's view) or 0.2 s into its turn.
                if (todo[index].name.StartsWith("rk_roast_turn", StringComparison.Ordinal))
                {
                    var lr = placed.GetComponentInChildren<LooseRoasts>(true);
                    lr?.PretendForPicture(1, true, false, todo[index].name == "rk_roast_turning" ? .2f : 3f, Time.time);
                    lr?.PosePicture(Time.time);
                }
                Take(todo[index]);
                Next();
            }
            catch (Exception e)
            {
                Log("FAIL  " + e.GetType().Name + ": " + e.Message + "\n" + e.StackTrace);
                Stop();
            }
        }

        // 12-16: the grey box's own pieces still drawn under the dressing (Unity's primitives named "RK ..."), counted by name.
        static void GreyLeft()
        {
            var left = new SortedDictionary<string, int>();
            foreach (var r in kitchen.GetComponentsInChildren<MeshRenderer>())
            {
                if (!r.enabled || r.forceRenderingOff || !r.gameObject.activeInHierarchy || !r.name.StartsWith("RK ") || r.name.StartsWith("RK fx ")) continue;
                var f = r.GetComponent<MeshFilter>();
                string mesh = f != null && f.sharedMesh != null ? f.sharedMesh.name : "";
                if (mesh != "Cube" && mesh != "Cylinder" && mesh != "Sphere" && mesh != "Capsule" && mesh != "Quad" && mesh != "Plane") continue;
                string key = System.Text.RegularExpressions.Regex.Replace(r.name, "[0-9]+", "#") + " [" + mesh + ", " +
                             (r.sharedMaterial != null ? r.sharedMaterial.name : "-") + "]";
                left[key] = left.TryGetValue(key, out int c) ? c + 1 : 1;
            }
            var sb = new System.Text.StringBuilder("grey box still drawn: " + left.Count + " kinds");
            foreach (var kv in left) sb.Append("\n        ").Append(kv.Value).Append(" x ").Append(kv.Key);
            Log(sb.ToString());
        }

        // 12-16: the z-fighting scan, one pass at each of RoyalKitchenZFight.Times (the clock held there, a few frames for the
        // devices to stand); true once written.
        static bool ZScan()
        {
            if (zPass < 0)
            {
                RoyalKitchenZFight.Begin(zfix);
                zPass = 0;
                zAt = double.NaN;
            }
            if (zPass < RoyalKitchenZFight.Times.Length)
            {
                double t = RoyalKitchenZFight.Times[zPass];
                if (double.IsNaN(zAt))
                {
                    ObstacleClock.Use(() => t);
                    zAt = Time.timeAsDouble + .3;
                    frames = 0;
                    return false;
                }
                if (frames < 4 || Time.timeAsDouble < zAt) return false;
                RoyalKitchenZFight.Pass(placed.transform, kitchen, t);
                zPass++;
                zAt = double.NaN;
                return false;
            }
            Log(RoyalKitchenZFight.End(kitchen, Folder));
            zfight = zfix = false;
            RoyalKitchenDressing.ZFixOn = true;
            return true;
        }

        static void Next()
        {
            index++;
            frames = 0;
            if (index >= todo.Count) return;
            double at = todo[index].time;
            flareAt = double.NaN;
            if (todo[index].name.StartsWith("rk_fx_"))
            {
                double from = Time.timeAsDouble;
                ObstacleClock.Use(() => Math.Min(at, at - FxLead + (Time.timeAsDouble - from)));
                waitUntil = from + FxLead + .2;
                if (todo[index].name == "rk_fx_roast_flare") flareAt = waitUntil - .3;
                return;
            }
            ObstacleClock.Use(() => at);
            waitUntil = Time.timeAsDouble + .15;
        }

        static void Stage()
        {
            RenderSettings.skybox = AssetDatabase.GetBuiltinExtraResource<Material>("Default-Skybox.mat");
            RenderSettings.ambientMode = AmbientMode.Skybox;
            RenderSettings.ambientIntensity = 1f;
            var sun = new GameObject("Shots sun").AddComponent<Light>();
            sun.type = LightType.Directional; sun.intensity = 1.25f; sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(55f, -35f, 0f);
            RenderSettings.sun = sun;
            camera = new GameObject("Shots camera").AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.Skybox;
            camera.nearClipPlane = .1f; camera.farClipPlane = 800f;
            camera.enabled = false;
            if (game)
            {
                camera.tag = "MainCamera";
                camera.enabled = true;
#if CF_URP
                camera.GetUniversalAdditionalCameraData().renderPostProcessing = true;
#endif
            }
            var lamp = new GameObject("Shots lamp").AddComponent<Light>();
            lamp.type = LightType.Point; lamp.range = 30f; lamp.intensity = 1.4f; lamp.shadows = LightShadows.None;
            lamp.transform.SetParent(camera.transform, false);
        }

        static void Aim(Shot s, float aspect)
        {
            Vector3 eye = kitchen.TransformPoint(s.eye), target = kitchen.TransformPoint(s.target);
            camera.transform.position = eye;
            camera.transform.rotation = Quaternion.LookRotation(target - eye, Vector3.up);
            camera.fieldOfView = s.fov;
            camera.aspect = aspect;
        }

        static void Draw(RenderTexture texture)
        {
            var request = new RenderPipeline.StandardRequest { destination = texture };
            if (GraphicsSettings.currentRenderPipeline != null && RenderPipeline.SupportsRenderRequest(camera, request))
                RenderPipeline.SubmitRenderRequest(camera, request);
            else { camera.targetTexture = texture; camera.Render(); camera.targetTexture = null; }
        }

        static void Take(Shot s)
        {
            Aim(s, (float)Width / Height);
            string name = s.name + (grey ? "_grey" : "") + (noLight ? "_nolight" : "") + (game ? "_game" : "");
            var texture = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32);
            var before = RenderTexture.active;
            Texture2D picture = null;
            try
            {
                texture.Create();
                Draw(texture);
                RenderTexture.active = texture;
                picture = new Texture2D(Width, Height, TextureFormat.RGB24, false);
                picture.ReadPixels(new Rect(0f, 0f, Width, Height), 0, 0);
                picture.Apply();
                File.WriteAllBytes(Path.Combine(Folder, name + ".png"), picture.EncodeToPNG());
                made++;
                Log("      picture " + name + ".png (" + s.zones + ", clock " + F(s.time) + " s, mean brightness " + Brightness(picture) + ")");
            }
            finally
            {
                RenderTexture.active = before;
                if (picture != null) Object.DestroyImmediate(picture);
                texture.Release();
                Object.DestroyImmediate(texture);
            }
        }

        // 12-16: what the fire volumes (RoyalKitchenFx, KitchenFire.shader) cost to draw - the hearth from the front
        // (rk_fx_hearth_low: fire and smoke over half the picture) at 1920 x 1080, drawn again and again with the fire boxes
        // on and then off, every frame waited for (a one-pixel read). This PC's GPU; the difference is the fire's own cost.
        static void FireCost()
        {
            var boxes = new List<MeshRenderer>();
            foreach (var r in kitchen.GetComponentsInChildren<MeshRenderer>())
                if (r.enabled && r.name.StartsWith("RK fx ")) boxes.Add(r);
            if (boxes.Count == 0) { Log("fire cost: no fire boxes"); return; }
            Aim(Array.Find(All, x => x.name == "rk_fx_hearth_low"), 1920f / 1080f);
            double on = DrawTime(1920, 1080, 30);
            foreach (var r in boxes) r.enabled = false;
            double off = DrawTime(1920, 1080, 30);
            foreach (var r in boxes) r.enabled = true;
            Log("fire cost (1920 x 1080, the hearth from the front, " + SystemInfo.graphicsDeviceName + "): " + F(on) +
                " ms a frame with the fire, " + F(off) + " ms without = " + F(on - off) + " ms");
        }

        static double DrawTime(int w, int h, int n)
        {
            var texture = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            var pixel = new Texture2D(1, 1, TextureFormat.RGB24, false);
            var before = RenderTexture.active;
            try
            {
                texture.Create();
                for (int i = 0; i < n + 3; i++)
                {
                    if (i == 3) clock.Restart();
                    Draw(texture);
                    RenderTexture.active = texture;
                    pixel.ReadPixels(new Rect(0f, 0f, 1f, 1f), 0, 0);
                }
                return clock.Elapsed.TotalMilliseconds / n;
            }
            finally
            {
                RenderTexture.active = before;
                Object.DestroyImmediate(pixel);
                texture.Release();
                Object.DestroyImmediate(texture);
            }
        }

        static readonly System.Diagnostics.Stopwatch clock = new System.Diagnostics.Stopwatch();

        // R1097 kitchen light: the picture's mean brightness, Rec. 709 luma of its sRGB pixels (0 black .. 255 white), and
        // the share of it near black (< 16) and blown out (> 245) - a light far too dark or too strong shows in the numbers.
        static string Brightness(Texture2D picture)
        {
            var pixels = picture.GetPixels32();
            double sum = 0;
            int dark = 0, blown = 0;
            foreach (var p in pixels)
            {
                double y = .2126 * p.r + .7152 * p.g + .0722 * p.b;
                sum += y;
                if (y < 16) dark++;
                else if (y > 245) blown++;
            }
            int n = Mathf.Max(1, pixels.Length);
            return F(sum / n) + "/255, " + F(100.0 * dark / n) + " % near black, " + F(100.0 * blown / n) + " % blown";
        }

        static void Stop()
        {
            EditorApplication.update -= Tick;
            ObstacleClock.Use(null);
            RoyalKitchenDressing.Enabled = true;
            RoyalKitchenDressing.LodOn = true;
            RoyalKitchenDressing.ZFixOn = true;
            RoyalKitchenLighting.Enabled = true;
            SessionState.SetBool(NoLightKey, false);
            SessionState.SetBool(GameKey, false);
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
