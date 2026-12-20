using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using ChessFight.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using C = ChessFight.PawnRush.RoyalClockTowerCrows;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace ChessFight.PawnRush.Editor
{
    // Pictures of the royal clock tower (왕실 시계탑) in Play Mode, so the Blender models are in them (R1098, 2026-12-14; the
    // user: "끝나면 보고하고 유니티에 조립해 느려지지 않게"): RoyalClockTowerBuilder adds RoyalClockTowerDressing only while playing,
    // so the Edit-mode validation's pictures show the grey box alone. The kitchen's RoyalKitchenPlayShots: Play in an empty
    // scene, the section prefab placed, the dressing given a moment, then for each picture the obstacle clock held at a
    // fixed time and a render. Offline, nobody in it. For "느려지지 않게" each picture also logs what its render drew
    // (the visible renderers' triangles and submeshes, Drawn below) - run once with -ctGrey to compare. Pictures
    // only - nothing is judged, nothing in the project is changed. Run it on the copy (Tools/Run-RoyalClockTower.ps1 -Shots),
    // never in the user's open Editor.
    //   Unity -batchmode -projectPath <copy> -executeMethod ChessFight.PawnRush.Editor.RoyalClockTowerPlayShots.RunBatch
    //         -logFile <file> [-ctShots z1,ct_04] [-ctGrey] [-ctNoLod]
    // -ctShots picks pictures by zone (z1 z2 z3) or by the start of a name; none: all. -ctGrey: the dressing off (the same
    // places with the grey box; names end in _grey). -ctNoLod: every model drawn whole. R1098 12-16: -ctZFight scans the
    // faces in one plane over each other after the pictures (RoyalClockTowerZFight, zfight.txt); -ctZFix the same with
    // RoyalClockTowerDressing.ZFix's pushes off, and writes the pushes (zfix.txt).
    // Results: Logs/RoyalClockTowerShots/*.png and shots.txt.
    [InitializeOnLoad]
    public static class RoyalClockTowerPlayShots
    {
        const string ActiveKey = "ChessFight.R1098.TowerShots.Play", ExitKey = "ChessFight.R1098.TowerShots.Exit",
                     PickKey = "ChessFight.R1098.TowerShots.Pick", MadeKey = "ChessFight.R1098.TowerShots.Made",
                     GreyKey = "ChessFight.R1098.TowerShots.Grey", NoLodKey = "ChessFight.R1098.TowerShots.NoLod",
                     ZFightKey = "ChessFight.R1098.TowerShots.ZFight", ZFixKey = "ChessFight.R1098.TowerShots.ZFix";
        const string Folder = "Logs/RoyalClockTowerShots", Report = "shots.txt";
        const double Limit = 600.0;
        const int Width = 1600, Height = 900;

        // eye and target in the section's frame (RoyalClockTowerBuilder's coordinates), at a clock time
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

        // RoyalClockTowerValidation's 25 places (the cutaways from outside, walls on), then the tower from further out: the
        // far halves (LOD1) and the small-part cull are what draws there.
        static readonly Shot[] All =
        {
            S("ct_01_tower_from_the_south_east", "z1 z3", 1.0, V(58f, 44f, -34f), V(0f, 10f, 40f), 50f),
            S("ct_02_tower_from_the_east", "z1", 1.25, V(74f, 20f, 36f), V(0f, 10.5f, 36f), 44f),
            S("ct_03_tower_from_the_west", "z1", 3.0, V(-74f, 22f, 36f), V(0f, 10.5f, 36f), 44f),
            S("ct_04_clock_yard_to_the_door", "z1", 1.0, V(-3f, 1.7f, 1.5f), V(4f, 4f, 18f), 68f),
            S("ct_05_pendulum_over_the_east_causeway", "z2", .9, V(4.6f, 1.7f, 19f), V(2.6f, 1.6f, 36f), 66f),
            S("ct_06_pendulum_pit_from_above", "z2", 1.25, V(13f, 6.6f, 20f), V(0f, .5f, 36f), 70f),
            S("ct_07_west_causeway_pawn_eye", "z2", 3.4, V(-3f, 1.7f, 47.5f), V(-3f, 1.8f, 30f), 66f),
            S("ct_08_stair_flights", "z2", 1.0, V(-5f, 6.5f, 30f), V(-9f, 5f, 20f), 68f),
            S("ct_09_drums_from_the_south_platform", "z2", 1.0, V(-5f, 11.75f, 18.5f), V(-6f, 9.6f, 36f), 66f),
            S("ct_10_drums_crank_warning", "z2", 5.6, V(7f, 12.5f, 28f), V(-6f, 8.5f, 34f), 62f),
            S("ct_11_oilers_ladders", "z2", 1.1, V(-4.5f, 12f, 49.8f), V(-10f, 12f, 52.7f), 66f),
            S("ct_12_store_roof_and_the_loft_stair", "z2", 7.0, V(-9.2f, 16.8f, 51f), V(-15.3f, 16.2f, 44f), 68f),
            S("ct_13_bell_frame_two_notches", "z3", 3.0, V(-15.3f, 20.2f, 39.6f), V(-9f, 17.8f, 28f), 74f),
            S("ct_14_bell_frame_ringing", "z3", 5.6, V(-5f, 21f, 37f), V(-12f, 17.8f, 25f), 72f),
            S("ct_15_bell_frame_from_above", "z1 z3", 5.6, V(-8f, 38f, 12f), V(-8f, 18f, 31f), 56f),
            S("ct_16_louvres_open", "z3", 1.0, V(5.2f, 20.2f, 23.4f), V(6f, 20.4f, 18f), 70f),
            S("ct_17_louvres_about_to_shut", "z3", 4.5, V(5.2f, 20.2f, 23.4f), V(6f, 20.4f, 18f), 70f),
            S("ct_18_louvres_shut", "z3", 6.0, V(5.2f, 20.2f, 23.4f), V(6f, 20.4f, 18f), 70f),
            S("ct_19_noon_chime_hammers", "z3", 10.0, V(0f, 24.6f, 19.6f), V(0f, 21.2f, 34f), 68f),
            S("ct_20_top_from_above", "z1 z3", 10.0, V(14f, 40f, 12f), V(0f, 22f, 37f), 58f),
            S("ct_21_sill_and_the_hop_onto_the_top", "z3", 10.0, V(10.5f, 24.2f, 21.5f), V(6f, 22f, 18f), 66f),
            S("ct_22_dial_from_the_bridge_hand_on_III", "z3", 8.0, V(1f, 11f, 73f), V(-1.5f, 14.5f, 54.5f), 62f),
            S("ct_23_dial_hand_stepping_to_IV", "z3", 10.15, V(-14f, 17f, 64f), V(-4f, 13f, 55.5f), 58f),
            S("ct_24_down_the_dial_from_XII", "z3", 3.0, V(.8f, 23.7f, 53.4f), V(-5f, 12f, 56.5f), 78f),
            S("ct_25_porch_gate_tower_and_bridge", "z3", 13.0, V(11f, 13f, 72f), V(-2f, 10f, 57f), 60f),
            // 12-16 close-ups the user flagged (the yard's joints, the stair's side, the ground floor's niches)
            S("ct_26_yard_paving_close", "z1", 1.0, V(1f, 4.5f, 5f), V(2.5f, 0f, 10f), 60f),
            S("ct_27_stair_flight_side", "z2", 1.0, V(-4.5f, 1.6f, 24.5f), V(-9.5f, 1.4f, 19.2f), 62f),
            S("ct_28_ground_floor_niches", "z1 z2", 1.0, V(-10.5f, 2.5f, 44f), V(-16f, 3.2f, 38f), 62f),
            // 12-16 the user's second stair picture: walking up a flight, the treads seen from just behind
            S("ct_29_flight1_walking_up", "z2", 1.0, V(-12.4f, 2.6f, 19.0f), V(-8.4f, 1.4f, 19.0f), 60f),
            S("ct_30_flight3_walking_up", "z2", 1.0, V(-12.4f, 10.1f, 19.1f), V(-8.4f, 8.9f, 19.1f), 60f),
            // 12-16 the details the user flagged next: drum 1's rope off its west side, a crank's gearing, the bell hammer
            // (12-16) drum 1's running block: winding (1.0, 3.4), resting (5.0); close on the coils and the clock barrel
            S("ct_31_drum_rope", "z2", 1.0, V(-13f, 6f, 24f), V(-7.7f, 5.8f, 28.3f), 60f),
            S("ct_32_crank_gearing", "z2", 1.0, V(-2.4f, 9.7f, 29.4f), V(-4.9f, 8.5f, 31.6f), 55f),
            S("ct_34_crank_gearing_later", "z2", 2.6, V(-2.4f, 9.7f, 29.4f), V(-4.9f, 8.5f, 31.6f), 55f),
            S("ct_35_drum_rope_later", "z2", 3.4, V(-13f, 6f, 24f), V(-7.7f, 5.8f, 28.3f), 60f),
            S("ct_37_drum_rope_resting", "z2", 5.0, V(-13f, 6f, 24f), V(-7.7f, 5.8f, 28.3f), 60f),
            S("ct_38_coils_and_clock_barrel", "z2", 1.0, V(-10.6f, 9.7f, 25.6f), V(-7.8f, 8.2f, 28.3f), 55f),
            S("ct_39_coils_and_clock_barrel_resting", "z2", 5.0, V(-10.6f, 9.7f, 25.6f), V(-7.8f, 8.2f, 28.3f), 55f),
            S("ct_36_clockmaker_at_crank_1", "z2", 1.0, V(4.5f, 10.4f, 18.6f), V(-2.5f, 8.2f, 21.2f), 60f),
            S("ct_33_bell_hammer", "z3", 1.0, V(-6.6f, 19.9f, 27.2f), V(-3.6f, 18.6f, 31f), 60f),
            // 12-20 (R1098 sounds, the user: "사진찍어서 어디 확인 해야 되는 지 알려줘"): where the new floor sounds are - the
            // bearing blocks' brass caps between the drums and the drums' backs (steps), the bridge porch's eaves (a slide).
            S("ct_40_bearing_blocks_and_drum_backs", "z2", 1.0, V(1.5f, 14.5f, 26f), V(-6f, 10f, 34f), 66f),
            S("ct_41_porch_eaves", "z3", 13.0, V(4.5f, 14f, 57.2f), V(-3.4f, 10.4f, 57.2f), 60f),
            // 12-20 (the user's picture: "시계탑 앞에 구조물이 통과돼 판정 넣어"): the gate tower's top from the bridge
            S("ct_42_gate_tower_top", "z3", 13.0, V(7f, 12f, 68f), V(0f, 17f, 59.5f), 60f),
            // 12-20 (the user: "여기 구조적으로 바닥이 보여"): the gate tower parapet's corners from outside, under the cap
            S("ct_43_gate_parapet_sw", "z3", 13.0, V(-6.6f, 17.6f, 56.4f), V(-4.6f, 19f, 58.6f), 60f),
            S("ct_44_gate_parapet_se", "z3", 13.0, V(6.2f, 17.6f, 56.4f), V(4.2f, 19f, 58.6f), 60f),
            S("ct_45_gate_parapet_nw", "z3", 13.0, V(-6.6f, 17.6f, 62.6f), V(-4.6f, 19f, 60.4f), 60f),
            S("ct_46_gate_parapet_ne", "z3", 13.0, V(6.2f, 17.6f, 62.6f), V(4.2f, 19f, 60.4f), 60f),
            S("ct_47_gate_attic_inside", "z3", 13.0, V(-3.6f, 17.3f, 58.9f), V(-6f, 19.3f, 57f), 70f),
            S("ct_48_gate_attic_inside_n", "z3", 13.0, V(2.8f, 17.2f, 59.2f), V(4.6f, 19.2f, 61.2f), 70f),
            // 12-20 (the user: "아니 여기 시계탑쪽 말고 외곽에"): the louvre window's bay from below, outside the south wall
            S("ct_49_louvre_bay_below", "z1", 6.0, V(1f, 13.5f, 12.5f), V(6f, 17.5f, 16.5f), 60f),
            S("ct_50_east_spire_below", "z1", 6.0, V(24f, 22f, 31f), V(17.2f, 30.5f, 37.5f), 60f),
            S("ct_51_west_spire_below", "z1", 6.0, V(-24f, 22f, 31f), V(-17.2f, 30.5f, 37.5f), 60f),
            // 12-20 (the user: "여기 뭔가 텍스쳐만 붙여 놓은 것 같아 원인 조사하고 고칠 점"): numeral III's ledge close
            S("ct_52_numeral_ledge_close", "z3", 13.0, V(-4.3f, 12.7f, 58f), V(-6.8f, 13.5f, 55.8f), 60f),
            // 12-20 (the user: "옥상에 비둘기 같은 연출 메모 적어 둔거 있어 시작해"): the crows on the roofs (RoyalClockTowerCrows,
            // round 0 of their clock) - two sitting, the caller calling, the flock going, wheeling round the tower, one landing
            S("ct_53_crow_perched", "z1 z3", 6.0, C.EyeOn(C.PerchAt(0, 0), 2.6f, .9f, 25f), C.PerchAt(0, 0) + V(0f, .3f, 0f), 45f),
            S("ct_54_crow_perched_2", "z1 z3", 7.0, C.EyeOn(C.PerchAt(0, 1), 3.2f, 1.4f, -30f), C.PerchAt(0, 1) + V(0f, .3f, 0f), 45f),
            S("ct_55_crow_calling", "z1 z3", C.CallTime(0) + .25, C.EyeOn(C.PerchAt(0, C.CallerOf(0)), 2.4f, .6f, 20f), C.PerchAt(0, C.CallerOf(0)) + V(0f, .35f, 0f), 45f),
            S("ct_56_crows_going", "z1 z3", C.FirstGoes(0) + .9, C.EyeOn(C.PerchAt(0, C.CallerOf(0)), 9f, 3f, 30f), C.PerchAt(0, C.CallerOf(0)) + V(0f, 1.5f, 0f), 55f),
            S("ct_57_crows_wheeling", "z1 z3", C.FirstGoes(0) + 5.0, V(0f, 14f, 78f), V(0f, 36f, 40f), 70f),
            S("ct_58_crow_landing", "z1 z3", C.LandTime(0, 2) - .35, C.EyeOn(C.PerchAt(1, 2), 3.5f, 1.2f, 30f), C.PerchAt(1, 2) + V(0f, .6f, 0f), 50f),
            // 12-16 (the user: "z-fighting 있는 곳 많아서 없게 고쳐"): where the scan found the most faces over each other - run
            // with -ZFix (the pushes off) and without, to compare
            S("zf_west_window_reveals", "z1", 6.0, V(-11.5f, 12.9f, 35.2f), V(-16.25f, 12.9f, 38.5f), 55f),
            S("zf_bell_roof_west_under", "z1 z3", 6.0, V(-3.2f, 23.9f, 31f), V(-9.5f, 26.4f, 38f), 66f),
            S("zf_bell_well_kerb_west", "z1 z3", 6.0, V(-5.5f, 25.2f, 33f), V(-8.5f, 23.2f, 37.5f), 60f),
            S("zf_clockmakers_floor", "z2", 6.0, V(3f, 8.9f, 29.5f), V(0f, 7f, 33.5f), 60f),
            S("zf_gate_wall_west", "z1", 6.0, V(-19.5f, 2.2f, -4f), V(-14.5f, 1.8f, .2f), 55f),
            S("ct_out_north_from_the_bridge_end", "z1 z3", 3.0, V(18f, 14f, 96f), V(0f, 14f, 40f), 55f),
            // (12-18) the great bell's hammer from the south: drawn back two notches, springing in, on the bell (the strike
            // at 12.9), its first bounce, and the bell rocked away from it. (The contact angle, RoyalClockTowerTimes
            // .HammerStrike, was read off pictures from (-6.3, 17.6, 24.5) looking north along the hammer's plane.)
            S("ct_bell_hammer_a_two_notches", "z3", 11.5, V(-4.6f, 17.4f, 24f), V(-6f, 17.2f, 31f), 52f),
            S("ct_bell_hammer_b_springing_in", "z3", 12.8, V(-4.6f, 17.4f, 24f), V(-6f, 17.2f, 31f), 52f),
            S("ct_bell_hammer_c_on_the_bell", "z3", 12.9, V(-4.6f, 17.4f, 24f), V(-6f, 17.2f, 31f), 52f),
            S("ct_bell_hammer_d_bounce", "z3", 13.0, V(-4.6f, 17.4f, 24f), V(-6f, 17.2f, 31f), 52f),
            S("ct_bell_hammer_e_bell_rocked", "z3", 13.4, V(-4.6f, 17.4f, 24f), V(-6f, 17.2f, 31f), 52f),
            S("ct_bell_hammer_f_contact_along_the_plane", "z3", 12.9, V(-6.6f, 18.2f, 24.5f), V(-6.6f, 18.2f, 31f), 30f),
            S("ct_bell_hammer_g_rest_along_the_plane", "z3", 14.0, V(-6.6f, 18.2f, 24.5f), V(-6.6f, 18.2f, 31f), 30f),
            // (12-19) the noon chime bell on its yoke and pins (the user: "정오 종 모델링이 이상해 연결부 제대로 연결해주고")
            S("ct_chime_bell_a_yoke", "z3", 10.0, V(.4f, 20.8f, 25.2f), V(-1f, 19.7f, 27.1f), 55f),
            S("ct_chime_bell_b_pins", "z3", 10.0, V(-1.1f, 20.1f, 24.7f), V(-1f, 19.6f, 27.1f), 50f),
            // (12-19) the rope net under the hammers, worked out as ropes (RopeNet; the user: "지금 줄이 텍스쳐로만 보이고")
            S("ct_net_a_ropes_along", "z3", 10.0, V(1.6f, 21.6f, 24.2f), V(-.3f, 18.9f, 33f), 50f),
            S("ct_net_b_mesh_close", "z3", 10.0, V(.9f, 20.1f, 28.6f), V(-.2f, 18.85f, 30.2f), 45f),
            // (12-19) from in the net, as the user's pictures of the well's north end ("이 구간 지금 텍스쳐가 잘못 칠해져 있어")
            S("ct_net_c_north_end_from_the_net", "z3", 10.0, V(.3f, 19.8f, 47f), V(0f, 20.6f, 53f), 60f),
            S("ct_net_d_up_at_the_north_wall", "z3", 10.0, V(0f, 19.6f, 49.5f), V(0f, 23.5f, 53.5f), 65f),
            S("ct_net_e_up_at_the_bell_roof", "z3", 10.0, V(-.8f, 19.6f, 40f), V(1.8f, 22.6f, 40.5f), 65f),
            S("ct_net_f_down_from_the_north_walk", "z3", 10.0, V(0f, 23.8f, 53.4f), V(0f, 18.4f, 45f), 60f),
            S("ct_net_g_under_the_net", "z2 z3", 10.0, V(.5f, 17.6f, 46f), V(0f, 14f, 38f), 70f),
            // (12-19) the way out over XII from the north walk (the user: "여기로 내려가야 하는데 텍스쳐가 붕 떠보여")
            S("ct_noon_gap_a_walk_eye", "z3", 10.0, V(-.9f, 23.4f, 51.8f), V(.2f, 22.6f, 55f), 60f),
            S("ct_noon_gap_b_side", "z3", 10.0, V(2.6f, 23.2f, 52.6f), V(0f, 22f, 54.3f), 60f),
            S("ct_noon_gap_c_from_the_dial", "z3", 10.0, V(1.5f, 24.5f, 58.5f), V(0f, 22f, 54f), 60f),
            // (12-19) the way up off the louvre sill and the well's kerb (the user: "여기 올라오는 구간도 마찬가지야", "벽돌이 나무 판을 뚫어버려")
            S("ct_sill_gap_a_from_the_south_walk", "z3", 10.0, V(6f, 23.8f, 22.6f), V(6f, 22.2f, 17f), 60f),
            S("ct_sill_gap_b_from_the_sill", "z3", 10.0, V(6f, 23.4f, 16.9f), V(6f, 22.4f, 21f), 60f),
            S("ct_kerb_a_along_the_west_kerb", "z3", 10.0, V(-3.4f, 24.8f, 27f), V(-2.1f, 22.4f, 38f), 60f),
            S("ct_kerb_b_from_the_well", "z3", 10.0, V(.3f, 23.6f, 30f), V(-2.2f, 22.4f, 34f), 60f),
            // (12-19) the blue slate roofs (the user: "파란색 지붕으로 된 곳 전체가 입체감이 부족해 보여")
            S("ct_slate_a_gate_roof_close", "z3", 10.0, V(2.6f, 19.6f, 56.6f), V(-.2f, 22.2f, 59.6f), 60f),
            S("ct_slate_b_gate_roof_from_the_walk", "z3", 10.0, V(1.2f, 24.2f, 53.2f), V(0f, 20.5f, 59.5f), 55f),
            S("ct_slate_c_bell_roof_west", "z1 z3", 10.0, V(-1.2f, 24.6f, 25.5f), V(-8f, 27f, 35f), 60f),
            S("ct_slate_d_spire_west", "z1 z3", 10.0, V(-2.5f, 25.8f, 29f), V(-9.5f, 32f, 37.5f), 55f),
            // (12-19) the bearing block held down to its foot ("여기 메시 넣어서 잡기 판정 가능 하게 해")
            S("ct_bearing_a_from_the_gap", "z2", 6.0, V(-4.2f, 9.6f, 27.6f), V(-6f, 8.9f, 30.4f), 60f),
            S("ct_out_far_south_east", "z1 z2 z3", 3.0, V(120f, 70f, -80f), V(0f, 12f, 40f), 40f),
        };

        static readonly List<Shot> todo = new List<Shot>();
        static GameObject placed;
        static Transform content;
        static Camera camera;
        static double began, placedAt, waitUntil;
        static int index, frames, made;
        static bool grey, zfight, zfix;

        static RoyalClockTowerPlayShots()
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
            if (value.Length > 0) Debug.Log("[RoyalClockTowerShots] " + value);
        }

        [MenuItem("ChessFight/Pawn Rush/Validate/Royal Clock Tower Pictures (Play)", false, 217)]
        public static void RunMenu() => Run("", false, false);

        public static void RunBatch()
        {
            string pick = "";
            bool withGrey = false, noLod = false;
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "-ctShots" && i + 1 < args.Length) pick = args[i + 1];
                if (args[i] == "-ctGrey") withGrey = true;
                if (args[i] == "-ctNoLod") noLod = true;
                if (args[i] == "-ctZFight") SessionState.SetBool(ZFightKey, true);   // R1098 12-16: RoyalClockTowerZFight after the pictures
                if (args[i] == "-ctZFix") SessionState.SetBool(ZFixKey, true);       // the same without the pushes, and the pushes from it
            }
            Run(pick, withGrey, noLod);
        }

        static void Run(string pick, bool withGrey, bool noLod)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Directory.CreateDirectory(Folder);
            File.AppendAllText(Path.Combine(Folder, Report), "\nR1098 royal clock tower pictures in Play (" +
                DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + "), offline, nobody in it. Pick: " +
                (string.IsNullOrWhiteSpace(pick) ? "all" : pick) + (withGrey ? ", grey box (-ctGrey)" : "") + (noLod ? ", no LOD" : "") + "\n");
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
                placed = null; content = null; camera = null;
                index = -1; frames = 0; made = 0;
                grey = SessionState.GetBool(GreyKey, false);
                RoyalClockTowerDressing.Enabled = !grey;
                RoyalClockTowerDressing.LodOn = !SessionState.GetBool(NoLodKey, false);
                zfight = SessionState.GetBool(ZFightKey, false);
                SessionState.EraseBool(ZFightKey);
                zfix = SessionState.GetBool(ZFixKey, false);
                SessionState.EraseBool(ZFixKey);
                RoyalClockTowerDressing.ZFixOn = !zfix;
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
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(RoyalClockTowerValidation.SectionPrefab);
                    placed = Object.Instantiate(prefab);
                    placedAt = Time.timeAsDouble;
                    Stage();
                    return;
                }
                frames++;
                if (index < 0)
                {
                    if (frames < 10 || Time.timeAsDouble - placedAt < .5) return;
                    content = placed.transform.Find(RoyalClockTowerSection.ContentName) ?? placed.transform;
                    var dressing = placed.GetComponentInChildren<RoyalClockTowerDressing>(true);
                    // and RoyalClockTowerDressing.ZFix's pushes all in (R1098 12-16: spread over the first frames)
                    if (dressing != null && RoyalClockTowerDressing.Enabled && !dressing.ZFixDone) return;
                    Log(grey ? "grey box (dressing off) - " + todo.Count + " pictures"
                        : dressing != null ? "dressing on: " + dressing.Covered.Count + " grey pieces covered, " + dressing.Lods.Count +
                                             " LOD groups, " + dressing.Culls.Count + " cull groups - " + todo.Count + " pictures"
                        : "NO DRESSING: the pictures show the grey box");
                    Next();
                    return;
                }
                if (index >= todo.Count)
                {
                    if (zfight || zfix)
                    {
                        // R1098 12-16: faces in one plane over each other, as drawn now (the clock where the last picture held it)
                        Log(grey ? "z-fighting: skipped with -ctGrey" : RoyalClockTowerZFight.Scan(content != null ? content : placed.transform, Folder, zfix));
                        zfight = zfix = false;
                        RoyalClockTowerDressing.ZFixOn = true;
                    }
                    Stop();
                    return;
                }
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
            double at = todo[index].time;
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
            var lamp = new GameObject("Shots lamp").AddComponent<Light>();
            lamp.type = LightType.Point; lamp.range = 30f; lamp.intensity = 1.4f; lamp.shadows = LightShadows.None;
            lamp.transform.SetParent(camera.transform, false);
        }

        static void Take(Shot s)
        {
            Vector3 eye = content.TransformPoint(s.eye), target = content.TransformPoint(s.target);
            camera.transform.position = eye;
            camera.transform.rotation = Quaternion.LookRotation(target - eye, Vector3.up);
            camera.fieldOfView = s.fov;
            camera.aspect = (float)Width / Height;
            string name = s.name + (grey ? "_grey" : "");
            var texture = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32);
            var before = RenderTexture.active;
            Texture2D picture = null;
            var watch = System.Diagnostics.Stopwatch.StartNew();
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
                File.WriteAllBytes(Path.Combine(Folder, name + ".png"), picture.EncodeToPNG());
                made++;
                watch.Stop();
                Drawn(out long triangles, out int meshes, out int submeshes);
                Log("      picture " + name + ".png (" + s.zones + ", clock " + F(s.time) + " s) - drew " +
                    triangles.ToString("N0", CultureInfo.InvariantCulture) + " triangles in " + meshes + " renderers (" + submeshes +
                    " submeshes), render + read " + watch.ElapsedMilliseconds + " ms");
            }
            finally
            {
                RenderTexture.active = before;
                if (picture != null) Object.DestroyImmediate(picture);
                texture.Release();
                Object.DestroyImmediate(texture);
            }
        }

        // What the picture's render drew: the section's renderers it found visible (Renderer.isVisible after the render -
        // frustum, LOD groups and the small-part cull applied; no other camera renders in batch mode), their triangles and
        // submeshes (about one draw each, before batching). The profiler's render counters read 0 for a render request.
        static void Drawn(out long triangles, out int meshes, out int submeshes)
        {
            triangles = 0; meshes = 0; submeshes = 0;
            foreach (var r in placed.GetComponentsInChildren<MeshRenderer>(false))
            {
                if (!r.enabled || !r.isVisible) continue;
                var mf = r.GetComponent<MeshFilter>();
                var m = mf != null ? mf.sharedMesh : null;
                if (m == null) continue;
                meshes++;
                submeshes += m.subMeshCount;
                for (int k = 0; k < m.subMeshCount; k++) triangles += m.GetIndexCount(k) / 3;
            }
        }

        static void Stop()
        {
            EditorApplication.update -= Tick;
            ObstacleClock.Use(null);
            RoyalClockTowerDressing.Enabled = true;
            RoyalClockTowerDressing.LodOn = true;
            RoyalClockTowerDressing.ZFixOn = true;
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
