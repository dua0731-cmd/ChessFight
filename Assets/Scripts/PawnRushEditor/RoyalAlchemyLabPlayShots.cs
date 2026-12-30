using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using ChessFight.Game;
using ChessFight.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
#if CF_URP
using UnityEngine.Rendering.Universal;
#endif
using Object = UnityEngine.Object;

namespace ChessFight.PawnRush.Editor
{
    using B = RoyalAlchemyLabBuilder;
    using D = RoyalAlchemyLabDressing;
    using T = RoyalAlchemyLabTimes;

    // The royal alchemy lab (왕실 연금술실) in Play Mode with its Blender models on (R1122, 2026-12-29): checks that they hang where
    // the grey box is, then pictures at a held obstacle clock, each as dressed, with every part's far model (_far) and as the grey
    // box (_grey), and what a frame of each costs. Offline, nobody in it, in the light a match gives it now
    // (the round's sky, sun and grade, the lab's own light over them). Run it on the copy
    // (Tools/Run-RoyalAlchemyLab.ps1 -Shots), never in the user's Editor. Results: Logs/RoyalAlchemyLabShots/*.png and shots.txt.
    [InitializeOnLoad]
    public static class RoyalAlchemyLabPlayShots
    {
        const string ActiveKey = "ChessFight.R1122.LabShots.Play", ExitKey = "ChessFight.R1122.LabShots.Exit", BadKey = "ChessFight.R1122.LabShots.Bad";
        const string Folder = "Logs/RoyalAlchemyLabShots", Report = "shots.txt";
        const int Width = 1600, Height = 900;
        const double Limit = 600.0;

        // The section's frame: x, y up, z on along the way. The first four are al_stem.py's own stills.
        static readonly (string name, double time, Vector3 eye, Vector3 to, float fov)[] Shots =
        {
            ("stem_concept", 4.95, V(-6.8f, 8.6f, 4.5f), V(3.6f, .6f, 21f), 53f),
            ("stem_nozzle", 4.95, V(-1.6f, 5.2f, 10.4f), V(4.6f, 2.6f, 14.7f), 38f),
            ("stem_side", 7.45, V(-15f, 6f, 15f), V(4f, 2.6f, 19f), 45f),
            ("stem_under", 4.95, V(-13f, -5.5f, 3f), V(2f, 1f, 20f), 48f),
            ("bellows_empty", 2.0, V(-1.5f, 6.5f, 8.5f), V(6.5f, 3f, 14.5f), 50f),
            ("bellows_full", 4.99, V(-1.5f, 6.5f, 8.5f), V(6.5f, 3f, 14.5f), 50f),
            // each part's own stills (al_still.py, al_pier.py, al_tower.py, al_flask.py, al_props.py, al_hall.py), the same cameras
            ("still_south", 1, V(-1.4f, 7.6f, 21f), V(0.4f, 10.2f, 48f), 53.7f),
            ("still_deck", 1, V(-5.4f, 20.6f, 42f), V(-2.2f, 21.6f, 64f), 53.7f),
            ("still_high", 1, V(-21f, 30f, 16f), V(1f, 11f, 49f), 49.4f),
            ("still_seam", 1, V(-9.5f, 6.6f, 32.8f), V(-1.5f, 1.6f, 43f), 45.7f),
            ("still_copper", 1, V(-9f, 28.5f, 31.5f), V(-0.1f, 28.4f, 47.6f), 37.3f),
            ("still_ring", 1, V(15f, 14f, 67f), V(1.5f, 9.4f, 54f), 45.7f),
            ("pier_west", 3, V(-26.5f, 11.5f, 45f), V(-19.6f, 5.2f, 57f), 49.4f),
            ("pier_east", 3, V(33f, 22f, 23f), V(19.2f, 13.4f, 38.5f), 49.4f),
            ("pier_bridge", 1.6, V(-9f, 9f, 22.5f), V(-19f, 2.6f, 40.5f), 45.7f),
            ("pier_gauge", 3, V(-25.6f, 7.6f, 55.2f), V(-21.6f, 8.4f, 56.3f), 42.6f),
            ("pier_fork", 2, V(-9.5f, 24.5f, 42f), V(-3.2f, 16.6f, 60f), 53.7f),
            ("tower_west", 1, V(-31f, 14.5f, 29f), V(-28.7f, 0.6f, 50f), 42.6f),
            ("tower_east", 1, V(16f, 21.5f, 21f), V(29.3f, 8.6f, 42.3f), 45.7f),
            ("tower_pots", 3, V(33.6f, 19.6f, 31.4f), V(30f, 13.6f, 41.4f), 42.6f),
            ("tower_worm", 1, V(23.4f, 12f, 59.5f), V(27.1f, 10.6f, 48f), 37.3f),
            ("flask_exit", 1, V(-7.5f, 24f, 65.5f), V(0.3f, 16.6f, 77.8f), 45.7f),
            ("flask_flask", 1, V(13.5f, 7.5f, 64f), V(0.2f, 7.2f, 75.6f), 58.7f),
            ("flask_mouth", 1, V(-5.2f, 20.6f, 68f), V(0f, 12f, 74.4f), 55f),
            ("flask_edge", 1, V(0f, 20.2f, 80.4f), V(0f, 14f, 74f), 60f),
            ("flask_pump", 1, V(13.6f, 13.4f, 63.5f), V(20.6f, 9.6f, 53.2f), 39.8f),
            ("props_east", 1, V(4f, 13.5f, 23f), V(38.5f, 14.5f, 33f), 56.1f),
            ("props_west", 1, V(-4f, 13.5f, 23f), V(-38.5f, 14.5f, 33f), 56.1f),
            ("props_north", 1, V(-6f, 19f, 54f), V(-19.5f, 14f, 78f), 61.6f),
            // the floor, from over the wall as concept C looks at it, from close by, and what a pawn sees of it
            ("floor_concept", 3, V(0f, 118f, -6f), V(0f, -6f, 41f), 33f),
            ("floor_west", 3, V(-7f, 9f, 13f), V(-24f, -9f, 32f), 60f),
            ("floor_east", 3, V(10f, 9f, 10f), V(27f, -9f, 30f), 60f),
            ("floor_north", 3, V(12f, 22f, 50f), V(12f, -9f, 74f), 60f),
            ("floor_near", 3, V(-15f, -3f, 12f), V(-18.5f, -9f, 21f), 50f),
            ("still_front", 3, V(0f, 16f, 22f), V(0f, 2f, 42f), 55f),
            ("still_back", 3, V(9f, 16f, 66f), V(0f, 2f, 48f), 55f),
            ("tower_flues", 3, V(0f, 21f, 12f), V(0f, 13f, 48f), 75f),
            ("hall_entry", 1, V(0f, 2.4f, 3f), V(0f, 13f, 80f), 49.4f),
            // the wall's top against the sky, from under it (12-30): whole stones, no sky through them
            ("top_floor", 1, V(-18f, -6f, 30f), V(-36f, 33f, 22f), 34f), ("top_deck", 1, V(20f, 15f, 30f), V(37f, 34f, 52f), 34f), ("top_far", 1, V(-6f, 6f, 6f), V(-26f, 34f, 70f), 22f),
            // the air (12-29): where the quarters' smokes run into each other, the flues, and the same places a little later
            ("air_westnorth", 41, V(-9f, 15f, 45f), V(-24f, -8f, 62f), 60f),
            ("air_northeast", 41, V(12f, 20f, 52f), V(29f, -8f, 60f), 60f),
            ("air_westeast", 41, V(2f, 17f, 22f), V(-1f, -8f, 36f), 65f),
            ("air_low", 41, V(17f, -1.5f, 24f), V(32f, -7.5f, 40f), 60f),
            ("air_low_later", 43, V(17f, -1.5f, 24f), V(32f, -7.5f, 40f), 60f),
            ("air_flues", 41, V(0f, 16f, 4f), V(0f, 21f, 50f), 78f),
            ("air_fluewest", 41, V(-12f, 19f, 38f), V(-29f, 17f, 50f), 60f),
            ("air_flueeast", 41, V(8f, 19f, 36f), V(29f, 25f, 42f), 60f),
            // what the still draws in and blows out (12-29): a full charge, out at 35.95 s, and the spent one that would be out at 45.95
            ("charge_ring", 27.0, V(0f, 118f, 5f), V(0f, -6f, 46f), 20f),
            ("draw_1", 25.9, V(-21f, 11f, 63f), V(-2f, -7f, 47f), 56f),
            ("draw_2", 26.9, V(-21f, 11f, 63f), V(-2f, -7f, 47f), 56f),
            ("draw_3", 27.6, V(-21f, 11f, 63f), V(-2f, -7f, 47f), 56f),
            ("draw_4", 28.3, V(-21f, 11f, 63f), V(-2f, -7f, 47f), 56f),
            ("draw_5", 28.9, V(-21f, 11f, 63f), V(-2f, -7f, 47f), 56f),
            ("draw_6", 29.6, V(-21f, 11f, 63f), V(-2f, -7f, 47f), 56f),
            ("draw_top", 28.2, V(-6f, 24f, 60f), V(-3f, -5f, 47f), 60f),
            ("draw_low", 28.2, V(-19f, -2.5f, 58f), V(0f, -4f, 46f), 62f),
            ("draw_east", 28.3, V(20f, 9f, 60f), V(2f, -6f, 46f), 58f),
            ("charge_floor", 27.6, V(-17f, 3.5f, 63f), V(-3f, -6f, 46f), 62f),
            ("charge_foot", 29.2, V(-17f, 3.5f, 63f), V(-1f, 1f, 46f), 62f),
            ("charge_neck", 31.3, V(-12f, 13f, 27f), V(0f, 13f, 46f), 58f),
            ("charge_back", 31.9, V(13f, 15f, 66f), V(0f, 13f, 46f), 55f),
            ("charge_lid", 33.1, V(-6f, 27f, 22f), V(0f, 28f, 44f), 55f),
            ("charge_lidspent", 43.2, V(-6f, 27f, 22f), V(0f, 28f, 44f), 55f),
            ("charge_pipe", 34.2, V(-14f, 21f, 50f), V(-1f, 27f, 62f), 62f),
            ("charge_drip", 35.7, V(-3.7f, 20.4f, 64f), V(0f, 18.9f, 80f), 60f),
            ("charge_out1", 36.08, V(-3.7f, 20.4f, 64f), V(0f, 18.9f, 80f), 60f),
            ("charge_out2", 36.4, V(-3.7f, 20.4f, 64f), V(0f, 18.9f, 80f), 60f),
            ("charge_out3", 37.0, V(-3.7f, 20.4f, 64f), V(0f, 18.9f, 80f), 60f),
            ("charge_cough", 46.3, V(-3.7f, 20.4f, 64f), V(0f, 18.9f, 80f), 60f),
            ("charge_hall", 31.5, V(-14f, 25f, 4f), V(2f, 6f, 50f), 65f),
            // what the devices do (12-29): the warning and the thing itself, from where a pawn stands and from beside it
            ("dev_gusttell", 4.7f, V(-3.3f, 4.8f, 6.8f), V(1.6f, 2.9f, 15.5f), 62f),
            ("dev_gust1", 5.18f, V(-3.3f, 4.8f, 6.8f), V(1.6f, 2.9f, 15.5f), 62f),
            ("dev_gust2", 5.5f, V(-3.3f, 4.8f, 6.8f), V(1.6f, 2.9f, 15.5f), 62f),
            ("dev_gustgame", 5.4f, V(-.6f, 4.0f, 7.4f), V(.2f, 3.1f, 14f), 60f),
            ("dev_jointtell", JointAt(3) - .15f, Bridge(3, -4.6f, 1.2f, 2.4f), Bridge(3, .6f, 0f, .1f), 60f),
            ("dev_joint1", JointAt(3) + .12f, Bridge(3, -4.6f, 1.2f, 2.4f), Bridge(3, .6f, 0f, .1f), 60f),
            ("dev_joint2", JointAt(3) + .6f, Bridge(3, -4.6f, 1.2f, 2.4f), Bridge(3, .6f, 0f, .1f), 60f),
            ("dev_hopwisp", 9.7f, B.WestPierB + V(-5.4f, 3f, -5.4f), B.WestPierB + V(1f, 1.2f, 0f), 60f),
            ("dev_hop1", 10.1f, B.WestPierB + V(-5.4f, 3f, -5.4f), B.WestPierB + V(1f, 2.6f, 0f), 66f),
            ("dev_hop2", 10.4f, B.WestPierB + V(-5.4f, 3f, -5.4f), B.WestPierB + V(1f, 2.6f, 0f), 66f),
            ("dev_hop3", 10.9f, B.WestPierB + V(-5.4f, 3f, -5.4f), B.WestPierB + V(1f, 2.6f, 0f), 66f),
            ("dev_hopway", 12f, B.WestPierB + V(-4.5f, 2.6f, 1.6f), (B.Hop3To[0] + B.Hop3To[1]) * .5f + V(0f, 1f, 0f), 60f),
            ("dev_land", 12f, B.Hop3To[0] + V(4.2f, 2.6f, 3.6f), B.Hop3To[0] + V(0f, .4f, 0f), 60f),
            ("dev_landfar", 12f, B.Hop3To[0] + V(8.2f, 4.6f, 9.6f), B.Hop3To[0] + V(0f, 2f, 0f), 60f),
            ("dev_worm1", 3.7f, V(23.4f, 12f, 59.5f), V(27.1f, 10.6f, 48f), 37.3f),
            ("dev_worm2", 4.5f, V(23.4f, 12f, 59.5f), V(27.1f, 10.6f, 48f), 37.3f),
            ("dev_wormgame", 4.2f, V(24.9f, 11.6f, 54f), V(26.6f, 11.4f, 49f), 60f),
            ("dev_pottell", 1.75f, V(33.6f, 19.6f, 31.4f), V(30f, 13.6f, 41.4f), 42.6f),
            ("dev_pot1", 2.12f, V(33.6f, 19.6f, 31.4f), V(30f, 13.6f, 41.4f), 42.6f),
            ("dev_pot2", 3.1f, V(33.6f, 19.6f, 31.4f), V(30f, 13.6f, 41.4f), 42.6f),
            ("dev_pot3", 4.2f, V(33.6f, 19.6f, 31.4f), V(30f, 13.6f, 41.4f), 42.6f),
            ("dev_potgame", 2.9f, V(34.6f, 16f, 46f), V(31.8f, 13.9f, 39.5f), 60f),
            ("dev_ringtell", 2.35f, V(-9.6f, 20.6f, 40.4f), V(-3f, 18.4f, 48f), 60f),
            ("dev_ring1", 2.62f, V(-9.6f, 20.6f, 40.4f), V(-3f, 18.4f, 48f), 60f),
            ("dev_ring2", 2.9f, V(-9.6f, 20.6f, 40.4f), V(-3f, 18.4f, 48f), 60f),
            ("dev_ringgame", 2.85f, V(-6f, 20.2f, 44f), V(-6f, 18.4f, 54f), 60f),
            ("dev_forkwisp", 9.6f, B.OnAxis(3.4f, -B.ForkRow - 6.2f, B.L4) + V(0f, 3f, 0f), B.OnAxis(0f, -B.ForkRow + 2f, B.L4) + V(0f, .8f, 0f), 60f),
            ("dev_fork1", 10.15f, B.OnAxis(3.4f, -B.ForkRow - 6.2f, B.L4) + V(0f, 3f, 0f), B.OnAxis(0f, -B.ForkRow + 2f, B.L4) + V(0f, 1.6f, 0f), 60f),
            ("dev_fork2", 10.5f, B.OnAxis(3.4f, -B.ForkRow - 6.2f, B.L4) + V(0f, 3f, 0f), B.OnAxis(0f, -B.ForkRow + 2f, B.L4) + V(0f, 1.6f, 0f), 60f),
            ("dev_lidtell", 9.1f, B.OnAxis(3.4f, -5.4f, B.L4) + V(0f, 3.2f, 0f), B.OnAxis(0f, 1.4f, B.L4) + V(0f, .8f, 0f), 60f),
            ("dev_lidfire", 9.75f, B.OnAxis(3.4f, -5.4f, B.L4) + V(0f, 3.2f, 0f), B.OnAxis(0f, 1.4f, B.L4) + V(0f, .8f, 0f), 60f),
            // the super jump's warning, burst and rest (12-30): over the landing's circles as the user pictured them, and from behind whoever stands on the west one
            ("jump_a1", 8.7f, OverFork, AtFork, 60f), ("jump_a2", 9.3f, OverFork, AtFork, 60f), ("jump_a3", 9.7f, OverFork, AtFork, 60f), ("jump_a4", 9.93f, OverFork, AtFork, 60f),
            ("jump_b1", 10.04f, OverFork, AtFork, 60f), ("jump_b2", 10.14f, OverFork, AtFork, 60f), ("jump_b3", 10.35f, OverFork, AtFork, 60f), ("jump_b4", 10.7f, OverFork, AtFork, 60f), ("jump_b5", 11.0f, OverFork, AtFork, 60f),
            ("jump_w1", 9.4f, BehindWest, AtWest, 60f), ("jump_w2", 9.85f, BehindWest, AtWest, 60f), ("jump_w3", 10.08f, BehindWest, AtWest, 60f), ("jump_w4", 10.3f, BehindWest, AtWest, 60f), ("jump_w5", 10.8f, BehindWest, AtWest, 60f),
            ("jump_e1", 14.8f, BehindEast, AtEast, 60f), ("jump_e2", 15.2f, BehindEast, AtEast, 60f),
            // as a pawn sees it
            ("game_plate", 1.0, V(0f, 7.2f, 27.5f), V(-3f, 5.4f, 36f), 60f),
            ("game_bridge", 2.2, V(-9f, 7f, 33.9f), V(-18f, 5f, 39f), 60f),
            ("game_west", 9.2, V(-24.5f, 6.9f, 56f), V(-14f, 7.5f, 57f), 60f),
            ("game_worm", 1.2, V(18.6f, 11.4f, 50.6f), V(27f, 10.2f, 48.6f), 60f),
            ("game_east", 1.2, V(30f, 16f, 35f), V(18f, 15f, 38f), 60f),
            ("game_deck", 1.2, V(-6f, 20.2f, 44f), V(-6f, 18.4f, 54f), 60f),
            ("game_fork", 4.0, V(-7.6f, 20.4f, 50.5f), V(-3.5f, 18f, 66f), 60f),
            ("game_exit", 1.0, V(-3.7f, 20.4f, 64f), V(0f, 18.4f, 80f), 60f),
            ("game_entry", 1.0, V(0f, 3.2f, -3.5f), V(0f, 1.6f, 4f), 60f),
            ("game_walk", 4.9, V(-.5f, 4.2f, 6.5f), V(.3f, 3.2f, 14f), 60f),
            ("game_top", 7.4, V(0f, 7.4f, 23f), V(0f, 5.6f, 31f), 60f),
        };

        // AL_ONLY=draw,charge_neck in the environment: only the pictures whose names begin so, no costs, no far and no grey ones.
        static readonly string[] Only = (Environment.GetEnvironmentVariable("AL_ONLY") ?? "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);

        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
        static Vector3 OverFork => B.ForkCircle(1) + V(-1.6f, 2.7f, -3.6f);
        static Vector3 AtFork => B.ForkCircle(2) + V(-.9f, .3f, -.4f);
        static Vector3 BehindWest => B.Hop3From[0] + V(-5.2f, 2.2f, -1.6f);
        static Vector3 AtWest => B.Hop3From[0] + V(0f, 1.1f, .3f);
        static Vector3 BehindEast => B.Hop5From[0] + V(5.2f, 2.2f, -1.6f);
        static Vector3 AtEast => B.Hop5From[0] + V(0f, 1.1f, .3f);

        // When joint k opens the second time, and a place by it: along the pipe, across it, over it.
        static float JointAt(int k) => (float)((RoyalAlchemyLabTimes.Joints - 1 - k) * RoyalAlchemyLabTimes.JointStep + RoyalAlchemyLabTimes.JointCycle);
        static Vector3 Bridge(int k, float along, float across, float up)
        {
            Vector3 way = (B.BridgeB - B.BridgeA).normalized;
            return B.BridgeA + way * (B.JointsAt[k] + along) + Vector3.Cross(Vector3.up, way) * across + Vector3.up * up;
        }
        static string F(double v) => v.ToString("0.###", CultureInfo.InvariantCulture);

        static GameObject placed;
        static Transform frame;
        static Camera camera;
        static int mode, frames, bad;      // 0 dressed, 1 far models, 2 grey box
        static double began;

        static RoyalAlchemyLabPlayShots()
        {
            EditorApplication.playModeStateChanged += OnPlayMode;
            if (SessionState.GetBool(ExitKey, false) && !EditorApplication.isPlayingOrWillChangePlaymode) EditorApplication.delayCall += Finish;
        }

        static void Log(string value)
        {
            Directory.CreateDirectory(Folder);
            File.AppendAllText(Path.Combine(Folder, Report), value + "\n");
        }

        static void Check(string name, bool ok, string detail)
        {
            Log((ok ? "PASS  " : "FAIL  ") + name + ": " + detail);
            if (!ok) bad++;
        }

        public static void RunBatch()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            Directory.CreateDirectory(Folder);
            File.WriteAllText(Path.Combine(Folder, Report), "R1122 Royal Alchemy Lab with its models in Play (" + DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + ")\n");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            SessionState.SetBool(ActiveKey, true);
            SessionState.SetBool(ExitKey, false);
            SessionState.SetInt(BadKey, 1);
            EditorApplication.isPlaying = true;
        }

        static void OnPlayMode(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(ActiveKey, false))
            {
                placed = null; camera = null; flyers = null; flyRound = 0; mode = 0; frames = 0; bad = 0;
                began = EditorApplication.timeSinceStartup;
                Application.logMessageReceived += OnLog;
                EditorApplication.update -= Tick;
                EditorApplication.update += Tick;
            }
            if (change == PlayModeStateChange.EnteredEditMode && SessionState.GetBool(ExitKey, false)) Finish();
        }

        static void OnLog(string text, string stack, LogType type)
        {
            if (text.StartsWith("[왕실 연금술실 입히기]", StringComparison.Ordinal)) Log("      " + text);
            else if (type == LogType.Exception || type == LogType.Error && !text.Contains(".urtshader") && !stack.Contains("UnityEditor.Search")) Check("E0 no errors", false, text + "\n" + stack);
        }

        static void Tick()
        {
            if (!EditorApplication.isPlaying) return;
            try
            {
                if (EditorApplication.timeSinceStartup - began > Limit) throw new InvalidOperationException("ran over " + Limit + " s");
                if (placed == null)
                {
                    if (camera == null) Stage();
                    D.Enabled = mode != 2;
                    placed = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(RoyalAlchemyLabValidation.SectionPrefab));
                    GfxMapLights.Dress(placed.GetComponent<PawnRushSection>(), 2);
                    camera.transform.position = V(0f, 4f, 10f);
                    frames = 0;
                    return;
                }
                if (++frames < 40) return;
                frame = placed.transform.Find(RoyalAlchemyLabSection.ContentName + "/" + B.FrameName);
                var dressing = placed.GetComponentInChildren<D>(true);
                if (mode == 0)
                {
                    Judge(dressing);
                    if (Only.Length == 0) Cost(dressing);
                    var light = placed.GetComponentInChildren<RoyalAlchemyLabLighting>();
                    Check("L2 the hall's own light", light != null && light.Built && light.Weight > .99f && light.OnTheSun && light.Made.Count(l => l.enabled) >= 6,
                          light == null ? "none" : "weight " + F(light.Weight) + ", " + light.Made.Count(l => l.enabled) + " lamps of " + light.Made.Count + ", the wall's shade " + (light.OnTheSun ? "on" : "not on") + " the sun");
                    Check("T1 no texts in the air", placed.GetComponentsInChildren<TextMesh>(true).Length == 0, placed.GetComponentsInChildren<TextMesh>(true).Length + " texts");
                    Pictures("");
                    if (Only.Length == 0 || Only.Contains("light")) { mode = 6; frames = 0; return; }
                    if (Only.Contains("fly")) { mode = 7; return; }
                    if (Only.Contains("dive")) { mode = 5; return; }
                    Stop();
                    return;
                }
                if (mode == 6)
                {
                    if (!LightSteps()) return;
                    if (Only.Length > 0 && !Only.Contains("dive") && !Only.Contains("fly")) { Stop(); return; }
                    mode = Only.Length > 0 && !Only.Contains("fly") ? 5 : 7;
                    return;
                }
                if (mode == 7)
                {
                    if (!Fly()) return;
                    if (Only.Length > 0 && !Only.Contains("dive")) { Stop(); return; }
                    mode = 5;
                    return;
                }
                if (mode == 5)
                {
                    if (!Dive()) return;
                    if (Only.Length > 0) { Stop(); return; }
                    foreach (var g in dressing.Lods) g.ForceLOD(1);
                    Pictures("_far");
                    Object.DestroyImmediate(placed);
                    placed = null;
                    mode = 2;
                    return;
                }
                Pictures("_grey", true);
            }
            catch (Exception e) { Check("E1 run", false, e.GetType().Name + ": " + e.Message + "\n" + e.StackTrace); }
            Stop();
        }

        // L3 The hall's light coming in as somebody walks in (0, a quarter ... all of it) and with low graphics: a picture of each,
        // and at nothing the lamps out, the sun without the wall's shade and the floor's light as it was. The player's own
        // settings are not touched.
        static readonly (string name, float hold, int step)[] LightHolds =
        {
            ("light_0", 0f, -1), ("light_25", .25f, -1), ("light_50", .5f, -1), ("light_75", .75f, -1), ("light_100", 1f, -1), ("light_low", 1f, 0), ("light_low_0", 0f, 0),
        };
        static int lightStep;

        static bool LightSteps()
        {
            var light = placed.GetComponentInChildren<RoyalAlchemyLabLighting>();
            var h = LightHolds[lightStep];
            RoyalAlchemyLabLighting.Hold = h.hold;
            RoyalAlchemyLabLighting.HoldTier = h.step;
            if (frames < 50) return false;                // (40 are waited for before this: ten for the light to take it)
            foreach (var s in Shots.Where(s => s.name == "hall_entry" || s.name == "game_east" || s.name == "game_exit")) Snap(h.name + "_" + s.name, s.eye, s.to, s.fov);
            int on = light.Made.Count(l => l.enabled);
            bool right = h.hold <= 0f ? on == 0 && !light.OnTheSun && Mathf.Abs(AlchemyQuarters.Strength - 1f) < .001f
                       : light.OnTheSun && (h.step == 0 ? on >= 6 && on < light.Made.Count : on >= 6);
            Check("L3 " + h.name, right, on + " lamps, the wall's shade " + (light.OnTheSun ? "on" : "off") + " the sun, the floor's light " + F(AlchemyQuarters.Strength));
            frames = 0;
            if (++lightStep < LightHolds.Length) return false;
            RoyalAlchemyLabLighting.Hold = -1f;
            RoyalAlchemyLabLighting.HoldTier = -1;
            light.SendMessage("OnEnable");                // the player's own step again
            return true;
        }

        // M25 What the devices show is what they do, over a minute and a half: a blast, a froth, a ring or a slug on screen just as
        // long and as far as it throws (a froth's rest is a film by .2 s after it), a column with every throw of its circle.
        // M26 ... and nobody can tell a strong circle of the fork from a weak one before it has thrown.
        static void DevicesTell()
        {
            var seen = placed.GetComponentInChildren<AlchemyDevices>();
            bool drawn = seen != null && seen.Drawn.Count == 7 && seen.Drawn.All(q => q.sharedMaterial.shader.name.StartsWith("ChessFight/Alchemy", StringComparison.Ordinal) && q.sharedMaterial.shader.isSupported);
            if (!drawn) { Check("M25 the devices' effects", false, seen == null ? "none" : seen.Drawn.Count + " drawn"); return; }
            var wrong = new List<string>();
            float differ = 0f;
            void Is(bool ok, string what, double t) { if (!ok && wrong.Count < 8) wrong.Add(what + " at " + F(t) + " s"); }
            for (double t = 1800000000.0; t < 1800000090.0; t += .05)
            {
                seen.PosePicture(t);
                for (int k = 0; k < 3; k++)
                {
                    double p = T.PotPhase(k, t);
                    var s = seen.Pot(k);
                    if (T.Foaming(k, t)) Is(s.z > .99f && (p < .3 || Mathf.Abs(s.x - T.FoamReach) < .01f), "pot " + (k + 1) + " no froth", t);
                    else Is(s.z < .001f || s.y < .06f || p - T.Foam < .2, "pot " + (k + 1) + " froth", t);
                }
                float r = T.Ring(t);
                Is(float.IsNaN(r) ? seen.Ring.x == 0f : Mathf.Abs(seen.Ring.x - r) < .01f, "ring", t);
                float h = T.Slug(t);
                Is(float.IsNaN(h) ? seen.Slug.y == 0f : seen.Slug.y == 1f && Mathf.Abs(seen.Slug.x - h) < .01f, "slug", t);
                for (int k = 0; k < 2; k++)
                {
                    double p = T.GustPhase(k, t);
                    float s = seen.Jet(AlchemyDevices.Winds + k).z;
                    Is(p < .06 || p > T.Gust && p < T.Gust + .26 || T.GustOn(k, t) == s > .1f, "bellows " + (k + 1), t);
                }
                for (int k = 0; k < AlchemyDevices.Circles; k++)
                {
                    var j = seen.Jump(k);
                    double p = T.SinceFire(j.Period, j.Phase, t);
                    var s = seen.Jet(k);
                    if (p > .1 && p < SteamJump.Burst) Is(s.z > .5f && s.x > 2f, "circle " + (k + 1) + " no column", t);
                    else if (p > SteamJump.Burst + .6 && j.Period - p > Math.Max(T.Smoke, j.Tell) + .01) Is(s.z < .001f, "circle " + (k + 1) + " column", t);
                }
                for (int k = 5; k < 8; k++) differ = Mathf.Max(differ, (seen.Jet(4) - seen.Jet(k)).magnitude, (seen.Warning(4) - seen.Warning(k)).magnitude, seen.Grate(k) == null ? 1f : Mathf.Abs(seen.Grate(4).localPosition.y - seen.Grate(k).localPosition.y));
            }
            Check("M25 the devices' effects", wrong.Count == 0, wrong.Count == 0 ? string.Join(", ", seen.Drawn.Select(q => q.name + " " + q.GetComponent<MeshFilter>().sharedMesh.vertexCount)) : string.Join("; ", wrong));
            Check("M26 the landing's four circles alike", differ < .001f, "at most " + F(differ) + " apart");
        }

        static void Judge(D d)
        {
            if (d == null || d.Models.Count == 0) { Check("M1 models", false, "no dressing"); return; }
            string root = "RoyalAlchemyLab/Models/";
            int listed = new[] { "Pier", "Tower", "Hall", "Props" }.Sum(z => { var t = Resources.Load<TextAsset>(root + z + "/places"); return t == null ? -999 : t.text.Split('\n').Count(l => l.Trim().Length > 0); });
            // Stem 1 + 8, Still 2, Pier 1 + 6 joints + 4 gauges of 3, Tower 2, Flask 3, Floor 1 and its crystals.
            Check("M1 models", d.Models.Count == 36 + D.Crystals.Length + listed && d.Placed.Count == listed, d.Models.Count + " models (36 and " + listed + " of the lists), " + d.Covered.Count + " grey pieces covered");
            var views = d.Models.SelectMany(m => m.GetComponentsInChildren<MeshRenderer>(true)).ToArray();
            var odd = views.SelectMany(r => r.sharedMaterials).Where(m => m == null || !m.shader.name.StartsWith("ChessFight/Alchemy", StringComparison.Ordinal) || !m.shader.isSupported).Select(m => m == null ? "none" : m.name + " on " + m.shader.name).Distinct().ToArray();
            Check("M2 materials", odd.Length == 0, odd.Length == 0 ? "every slot on the lab's own shaders" : string.Join(", ", odd));
            var shades = views.Where(r => r.sharedMaterials.Any(m => m != null && m.shader.name != "ChessFight/AlchemyGlass" && m.shader.name != "ChessFight/AlchemyFlow")).Select(r => r.GetComponent<MeshFilter>().sharedMesh).Distinct().Select(m => (m.name, c: m.colors)).ToArray();
            var plain = shades.Where(s => s.c.Length == 0 || !s.name.StartsWith("floor", StringComparison.Ordinal) && s.c.Max(c => c.r) < .5f).Select(s => s.name).ToArray();
            Check("M3 baked shade", plain.Length == 0, plain.Length == 0 ? shades.Length + " meshes hold it" : "none in " + string.Join(", ", plain));
            var single = views.Where(r => r.GetComponentInParent<LODGroup>() == null).Select(r => r.name).Distinct().ToArray();
            Check("M4 far models", d.LodDone && single.Length == 0, d.Lods.Count + " parts have one" + (single.Length > 0 ? ", none: " + string.Join(", ", single) : ""));
            var air = placed.GetComponentInChildren<AlchemyAir>();
            Check("M15 the air", air != null && air.Drawn.Count == 8 && air.Drawn.All(q => q.sharedMaterial.shader.name.StartsWith("ChessFight/Alchemy", StringComparison.Ordinal) && q.sharedMaterial.shader.isSupported),
                  air == null ? "none" : string.Join(", ", air.Drawn.Select(q => q.name + " " + q.GetComponent<MeshFilter>().sharedMesh.vertexCount)));
            DevicesTell();
            // The rims stand on their circles, each lid on its pot, the gauges on their boards.
            float off = 0f;
            for (int k = 0; k < 2; k++) off = Mathf.Max(off, Vector3.Distance(d.Placed["Rim" + (k + 1)].localPosition, B.Hop3From[k]), Vector3.Distance(d.Placed["Rim" + (k + 3)].localPosition, B.Hop5From[k]));
            for (int k = 0; k < 7; k++) off = Mathf.Max(off, Vector3.Distance(d.Placed[k < 4 ? "Rim" + (k + 5) : "SmallRim" + (k - 3)].localPosition, B.ForkCircle(k)));
            Check("M9 the circles", off < .03f, "at most " + F(off * 100f) + " cm off");
            var circles = placed.GetComponentInChildren<AlchemyCircles>();
            var forks = placed.GetComponentInChildren<ForkPipes>();
            string First(string place) => d.Placed[place].GetComponentInChildren<MeshRenderer>().sharedMaterials[0].name;
            forks.PretendForPicture(1, true, false); forks.PretendForPicture(2, false, true);
            circles.PosePicture(3.0);
            string said = First("Rim1") + " " + First("Rim5") + " " + First("Rim6") + " " + First("Riser2") + " " + First("Rim7") + " " + First("Grate7");
            Check("M10 what they say", said == "AL_GoldSheet AL_IronLight AL_IronSheet AL_IronSheet AL_GoldSheet AL_GoldSheet", said);
            forks.PretendForPicture(1, false, false); forks.PretendForPicture(2, false, false);
            circles.PosePicture(3.0);
            Check("M11 and forget", First("Rim6") == "AL_IronLight" && First("Riser2") == "AL_CopperSheet" && First("Grate7") == "AL_IronSheet", "plain again");
            // A joint, seen, is never in another floor's top on its way: down below its 0.6 m before it slides.
            float slid = 0f, step = 0f;
            Vector2 was = AlchemyJoints.Off(2, 0.0);
            for (int i = 0; i <= 5200; i++)
            {
                var o = AlchemyJoints.Off(2, i * .0005);
                if (o.y < .5f) slid = Mathf.Max(slid, o.x);
                step = Mathf.Max(step, Vector2.Distance(o, was));
                was = o;
            }
            Check("M12 the joints", slid < .05f && step < .03f, "slides " + F(slid * 100f) + " cm at most while higher than that, " + F(step * 100f) + " cm in half a millisecond");
            foreach (var pot in new[] { 1, 2, 3 })
                Check("M13 pot " + pot + "'s lid", Mathf.Abs(frame.InverseTransformPoint(d.Placed["PotLid" + pot].position).y - d.Placed["Pot" + pot].localPosition.y - B.PotH) < .2f && d.Placed["PotLid" + pot].parent.name == "AL pot lid rattle", "rides the rattle");
            float rod = 0f;
            var hangs = placed.GetComponentInChildren<AlchemyPumpRod>();
            var worm = placed.GetComponentInChildren<CoolingWorm>();
            for (int i = 0; i <= 60; i++)
            {
                worm.PosePicture(i * .05); hangs.PosePicture(i * .05);
                rod = Mathf.Max(rod, Vector3.Distance(hangs.transform.position, hangs.transform.parent.Find("AL beam pump rocker").TransformPoint(V(-2.4f, 0f, 0f))));
            }
            Check("M14 the pump's rod", rod < .01f, "at most " + F(rod * 100f) + " cm off the beam's end");
            // Where the pieces came out, against al_export.py's own print.
            Span(d, "stem entry", V(-6.07f, -5.15f, 0f), V(6.07f, 0f, 7.07f));
            Span(d, "stem walk", V(-3.08f, -4.67f, 6.2f), V(3.08f, 4.4f, 37.1f));
            Span(d, "stem posts", V(2.03f, .12f, 7.3f), V(2.96f, 15f, 33.7f));
            Span(d, "bellows frame 2", V(2.9f, 1.97f, 23.4f), V(9.3f, 8.7f, 29.6f));
            Span(d, "still helmet", V(-6.03f, 21.61f, 40f), V(6.03f, 33.5f, 78.72f));
            Span(d, "still deck", V(-8.01f, 13.83f, 38.08f), V(-.55f, 17.6f, 53.45f));
            Span(d, "pier bridgewest", V(-30.24f, -9f, 32.82f), V(-5.35f, 4.4f, 44.1f));
            Span(d, "pier tank", V(-7.95f, -9f, 61.55f), V(.95f, 17.6f, 70.45f));
            Span(d, "tower eastbody", V(20.85f, -9.1f, 33.85f), V(37.15f, 12.93f, 50.15f));
            Span(d, "flask cradle", V(-3.85f, -9.05f, 69.95f), V(3.85f, 16.74f, 77.94f));
            Span(d, "flask glass", V(-4f, 1.7f, 69.8f), V(4f, 14.71f, 77.8f));
            // The bellows' crank keeps hold of the back plate and the rod all through a cycle (the far model shares the near one's places).
            float worst = 0f, open = 0f;
            foreach (var bellows in placed.GetComponentsInChildren<AlchemyBellows>())
            {
                Transform T(string n) => bellows.transform.Cast<Transform>().First(t => t.name.StartsWith("AL bellows " + n, StringComparison.Ordinal));
                for (int i = 0; i <= 100; i++)
                {
                    bellows.PosePicture(i * .05);
                    worst = Mathf.Max(worst, Vector3.Distance(T("crank").TransformPoint(V(0f, -2.5f, 0f)), T("back").TransformPoint(V(.7f, .6f, 0f))),
                                      Vector3.Distance(T("crank").TransformPoint(V(-1.9f, 0f, 0f)), T("rod").position));
                    open = Mathf.Max(open, T("back").localPosition.x);
                }
            }
            Check("M5 the bellows' crank", worst < .06f && open > 3.39f, "at most " + F(worst * 100f) + " cm off its two pins, the back plate out to " + F(open) + " m");
            // The bellows' own shape instead of the grey board, at once: nothing solid where the model has nothing.
            bool Solid(Vector3 p) => Physics.CheckSphere(frame.TransformPoint(p), .05f, ~0, QueryTriggerInteraction.Ignore);
            float y = B.StemY(B.BellowsZ[0]) + 1.3f, z = B.BellowsZ[0];
            Physics.SyncTransforms();
            Check("M6 the bellows' collider", Solid(V(5f, y, z)) && Solid(V(5f, y + 1.5f, z + 1.5f)) && !Solid(V(5.4f, y + 2.3f, z)) && !Solid(V(5.4f, y, z + 2.3f)) && Solid(V(8.3f, y + 2.2f, z - 2.2f)),
                  "solid at the front plate and the back one's corner, open round the front plate");
            Check("M7 the grey floor carries on", Physics.Raycast(frame.TransformPoint(V(0f, 6f, 18f)), Vector3.down, out var hit, 9f, ~0, QueryTriggerInteraction.Ignore) &&
                  Mathf.Abs(frame.InverseTransformPoint(hit.point).y - B.StemY(18f)) < .02f, "a ray down at z 18 meets " + (hit.collider != null ? hit.collider.name : "nothing"));
        }

        static void Span(D d, string part, Vector3 min, Vector3 max)
        {
            var r = d.Models.SelectMany(m => m.GetComponentsInChildren<MeshRenderer>(true)).FirstOrDefault(q => q.name == part);
            if (r == null) { Check("M8 " + part, false, "not there"); return; }
            Vector3 a = Vector3.positiveInfinity, b = Vector3.negativeInfinity;
            foreach (var v in r.GetComponent<MeshFilter>().sharedMesh.vertices)
            {
                var p = frame.InverseTransformPoint(r.transform.TransformPoint(v));
                a = Vector3.Min(a, p); b = Vector3.Max(b, p);
            }
            Check("M8 " + part, (a - min).magnitude < .03f && (b - max).magnitude < .03f, a.ToString("0.00") + " .. " + b.ToString("0.00"));
        }

        static void Stage()
        {
            // A match's light on this scene (YardLookShots' way): it counts as one of the round's for this Play, with Unity's
            // default sky and plain white sun for GameSky to change, the game's grade, and course 2's plain interior in Dress.
            var scenes = (string[])typeof(GameGfx).GetField("Scenes", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null);
            scenes[scenes.Length - 1] = SceneManager.GetActiveScene().name;
            RenderSettings.skybox = new Material(Shader.Find("Skybox/Procedural")) { name = "Default-Skybox" };
            var sun = new GameObject("Shots sun").AddComponent<Light>();
            sun.type = LightType.Directional; sun.color = Color.white; sun.intensity = 1.25f; sun.shadows = LightShadows.Soft;
            RenderSettings.sun = sun;
            Check("L1 the match's sky", GameSky.Apply(), RenderSettings.skybox.name);
            ZoneLight.Instant = true;
#if CF_URP
            var grade = new GameObject("Shots grade").AddComponent<Volume>();
            grade.isGlobal = true;
            grade.priority = GameGrade.Priority;
            grade.sharedProfile = GameGrade.Profile();
#endif
            camera = new GameObject("Shots camera").AddComponent<Camera>();
#if CF_URP
            var look = camera.gameObject.AddComponent<UniversalAdditionalCameraData>();   // the game's own smoothing (GameLook)
            look.renderPostProcessing = true;
            look.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            look.antialiasingQuality = AntialiasingQuality.High;
#endif
            camera.nearClipPlane = .1f; camera.farClipPlane = 800f;
            camera.tag = "MainCamera";                   // the hall's light follows where it stands
            camera.transform.position = V(0f, 4f, 10f);
        }

        // What the models and their air add to a frame: the same view with them, without the air and with the grey box in their place, turn about, so that a slow
        // spell of the machine falls on both; the middle of 30 draws of each. The pictures' own times swing too much for this.
        static void Cost(D d)
        {
            var texture = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32);
            texture.Create();
            var one = new Texture2D(1, 1, TextureFormat.RGB24, false);
            var models = d.Models.SelectMany(m => m.GetComponentsInChildren<MeshRenderer>(true)).ToArray();
            var air = d.GetComponent<AlchemyAir>().Drawn;
            var devices = d.GetComponent<AlchemyDevices>().Drawn;
            var grey = d.Covered.Select(r => (r, r.enabled, r.shadowCastingMode)).ToArray();
            var watch = new System.Diagnostics.Stopwatch();
            foreach (var s in Shots.Where(s => s.name == "game_walk" || s.name == "hall_entry" || s.name == "game_fork" || s.name == "dev_fork1" || s.name == "dev_potgame" || s.name == "dev_ringgame"))
            {
                foreach (var p in placed.GetComponentsInChildren<IAlchemyPicture>(true)) p.PosePicture(s.time);
                camera.transform.SetPositionAndRotation(frame.TransformPoint(s.eye), Quaternion.LookRotation(frame.TransformPoint(s.to) - frame.TransformPoint(s.eye), Vector3.up));
                camera.fieldOfView = s.fov;
                camera.aspect = (float)Width / Height;
                var times = new[] { new List<double>(), new List<double>(), new List<double>(), new List<double>() };
                for (int i = 0; i < 138; i++)
                {
                    int which = i / 2 % 4;                 // two draws of each: the first settles, the second counts; 2: the models without air and devices, 3: without devices
                    foreach (var r in models) r.enabled = which != 1;
                    foreach (var r in air) r.enabled = which == 0 || which == 3;
                    foreach (var r in devices) r.enabled = which == 0;
                    foreach (var (r, on, cast) in grey) { r.enabled = which == 1 || on; r.shadowCastingMode = which == 1 ? ShadowCastingMode.On : cast; }
                    watch.Restart();
                    var request = new RenderPipeline.StandardRequest { destination = texture };
                    RenderPipeline.SubmitRenderRequest(camera, request);
                    RenderTexture.active = texture;
                    one.ReadPixels(new Rect(0f, 0f, 1f, 1f), 0, 0);
                    if (i % 2 == 1 && i >= 18) times[which].Add(watch.Elapsed.TotalMilliseconds);
                }
                double Middle(List<double> v) { v.Sort(); return v[v.Count / 2]; }
                Log("      cost " + s.name + ": with the models " + F(Middle(times[0])) + " ms (without the devices' effects " + F(Middle(times[3])) + ", without the air too " + F(Middle(times[2])) + "), the grey box " + F(Middle(times[1])) + " ms (middle of " + times[0].Count + " draws each, turn about)");
            }
            foreach (var r in models) r.enabled = true;
            foreach (var r in air) r.enabled = true;
            foreach (var r in devices) r.enabled = true;
            foreach (var (r, on, cast) in grey) { r.enabled = on; r.shadowCastingMode = cast; }
            RenderTexture.active = null;
            texture.Release();
            Object.DestroyImmediate(texture);
            Object.DestroyImmediate(one);
        }

        static void Pictures(string tag, bool few = false)
        {
            var texture = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32);
            texture.Create();
            var picture = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            var watch = new System.Diagnostics.Stopwatch();
            foreach (var s in Shots)
            {
                if (Only.Length > 0 && !Only.Any(o => s.name.StartsWith(o, StringComparison.Ordinal))) continue;
                if (few && !s.name.StartsWith("game", StringComparison.Ordinal)) continue;
                ObstacleClock.Use(() => s.time);
                foreach (var p in placed.GetComponentsInChildren<IAlchemyPicture>(true)) p.PosePicture(s.time);
                Vector3 eye = frame.TransformPoint(s.eye);
                camera.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(frame.TransformPoint(s.to) - eye, Vector3.up));
                camera.fieldOfView = s.fov;
                camera.aspect = (float)Width / Height;
                RenderTexture.active = texture;
                // The first draw loads what it needs; then the time of three, each waited for.
                for (int i = 0; i < 4; i++)
                {
                    if (i == 1) watch.Restart();
                    var request = new RenderPipeline.StandardRequest { destination = texture };
                    if (GraphicsSettings.currentRenderPipeline != null && RenderPipeline.SupportsRenderRequest(camera, request)) RenderPipeline.SubmitRenderRequest(camera, request);
                    else { camera.targetTexture = texture; camera.Render(); camera.targetTexture = null; }
                    RenderTexture.active = texture;
                    picture.ReadPixels(new Rect(0f, 0f, 1f, 1f), 0, 0);
                }
                double ms = watch.Elapsed.TotalMilliseconds / 3;
                picture.ReadPixels(new Rect(0f, 0f, Width, Height), 0, 0);
                picture.Apply();
                File.WriteAllBytes(Path.Combine(Folder, s.name + tag + ".png"), picture.EncodeToPNG());
                Log("      picture " + s.name + tag + ".png (clock " + F(s.time) + " s, " + F(ms) + " ms a draw)");
            }
            RenderTexture.active = null;
            texture.Release();
            Object.DestroyImmediate(texture);
            Object.DestroyImmediate(picture);
        }

        // M27 .. M29 What a super jump looks like to whoever it throws, on their own screen only (AlchemyJumpScreen): two real pawns by the west
        // pier's first circle, one on it and one beside it. First this PC's is the one beside: nothing. Then it is the one thrown.
        static GameObject[] flyers;
        static ICharacterDriver[] flies;
        static double flyAt, flyStarted, flySure;
        static int flyRound, flySnap, flyBefore, flyLanded;
        static double flyDown;
        static readonly double[] FlySnaps = { .06, .16, .32, .6, 1.0 };

        static bool Fly()
        {
            const string PawnPath = "Assets/Prefabs/RagdollPawn.prefab";
            var seen = placed.GetComponentInChildren<AlchemyJumpScreen>();
            var jump = placed.GetComponentInChildren<AlchemyDevices>().Jump(0);
            Vector3 way = Vector3.ProjectOnPlane(jump.Landing - jump.FloorAt, Vector3.up).normalized, side = new Vector3(-way.z, 0f, way.x);
            double now = ObstacleClock.Now;
            if (flyers == null)
            {
                ObstacleClock.Use(null);
                now = ObstacleClock.Now;
                flyAt = jump.Phase + jump.NextFire(now + 1.5) * (double)jump.Period;
                flyers = new GameObject[2]; flies = new ICharacterDriver[2];
                for (int i = 0; i < 2; i++)
                {
                    Vector3 at = jump.FloorAt + (i == 0 ? Vector3.zero : -way * (jump.Radius + .7f)) + Vector3.up * .05f;
                    flyers[i] = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(PawnPath), frame.TransformPoint(at), Quaternion.LookRotation(frame.TransformDirection(way)));
                    flies[i] = flyers[i].GetComponentInChildren<ICharacterDriver>();
                    flies[i].SetCommand(default);
                }
                MiniGameBase.LocalDriver = flies[flyRound == 0 ? 1 : 0];
                flyBefore = seen.Shown; flyLanded = seen.Landed; flySnap = 0; flyStarted = flySure = flyDown = -1.0;
                return false;
            }
            double since = now - flyAt;
            if (since >= 0.0 && flyStarted < 0.0 && seen.Flying) flyStarted = since;
            if (flySure < 0.0 && seen.Lines > .1f) flySure = since;
            if (flyDown < 0.0 && since > .5 && jump.Riding == 0) flyDown = since;
            Vector3 hips = frame.InverseTransformPoint(flies[0].FollowTarget.position);
            if (flyRound == 1)
            {
                bool snap = flySnap < FlySnaps.Length ? since >= FlySnaps[flySnap] : flySnap < FlySnaps.Length + 2 && seen.Landed > flyLanded && since >= flyDown + (flySnap == FlySnaps.Length ? .06 : .25);
                camera.transform.position = frame.TransformPoint(hips - way * 4.4f + Vector3.up * 1.6f);
                if (snap) { flySnap++; Snap("fly_" + flySnap, hips - way * 4.4f + Vector3.up * 1.6f, hips + way * 3f, 60f); }
            }
            if (since < 4.5) return false;
            if (flyRound == 0) Check("M27 nothing for the one beside it", seen.Shown == flyBefore && !seen.Drawing, (seen.Shown - flyBefore) + " shown while another was thrown");
            else
            {
                Check("M28 it starts with the throw", flyStarted >= 0.0 && flyStarted < .12 && flySure > 0.0 && flySure < .6 && seen.Shown == flyBefore + 1, "on " + F(flyStarted) + " s after it, the lines " + F(flySure) + " s");
                Check("M29 it ends with the landing", seen.Landed == flyLanded + 1 && !seen.Drawing && flySnap == FlySnaps.Length + 2, (seen.Landed - flyLanded) + " landing(s), down " + F(flyDown) + " s after the throw, " + flySnap + " pictures");
            }
            foreach (var g in flyers) Object.Destroy(g);
            flyers = null;
            MiniGameBase.LocalDriver = null;
            return ++flyRound == 2;
        }

        // A real pawn off the exit's floor into the open flask, seen from over the lid and from beside the ball, a quarter of a second apart.
        static GameObject diver;
        static ICharacterDriver dives;
        static double diveFrom, nextAt;
        static int dived;

        static bool Dive()
        {
            const string PawnPath = "Assets/Prefabs/RagdollPawn.prefab";
            if (diver == null)
            {
                ObstacleClock.Use(null);
                foreach (var blast in placed.GetComponentsInChildren<SpoutBlast>()) blast.Off = true;
                diver = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(PawnPath), frame.TransformPoint(V(0f, B.L4 + .05f, B.FlaskZ0 + 2.4f)), Quaternion.LookRotation(-frame.forward));
                dives = diver.GetComponentInChildren<ICharacterDriver>();
                diveFrom = Time.timeAsDouble; nextAt = 0.0; dived = 0;
                return false;
            }
            Vector3 hips = frame.InverseTransformPoint(dives.FollowTarget.position);
            dives.SetCommand(Time.timeAsDouble > diveFrom + .8 && hips.y > B.L4 - 1f ? new CharacterCommand { Move = -frame.forward } : default);
            if (Time.timeAsDouble > diveFrom + 12.0) { Check("M24 the dive", false, "still at " + hips.ToString("0.0")); return true; }
            if (Time.frameCount % 6 == 0 && hips.y < B.L4 + .6f && hips.y > 5f && hips.z < B.FlaskZ0 + .4f) Log("      the diver at " + hips.ToString("0.00"));
            if (hips.y > 9f || Time.timeAsDouble < nextAt) return false;
            nextAt = Time.timeAsDouble + .16;
            dived++;
            // from beside the ball, from over the lid, and as whoever is in there sees it
            int from = dived % 4;
            Snap("dive_" + dived, from == 0 ? hips + V(0f, 1.9f, 4.4f) : from == 2 ? V(-3.6f, 20.4f, 69.6f) : V(8.6f, 8.8f, 65.4f), from == 0 ? hips + V(0f, .3f, 0f) : V(0f, 6.4f, 73.8f), from == 0 ? 60f : from == 2 ? 40f : 50f);
            if (dived < 12) return false;
            Object.Destroy(diver);
            Check("M24 the dive", hips.y > B.FlaskGold - 1f && hips.y < B.FlaskGold + 1.2f, "at the end its hips at " + hips.ToString("0.0"));
            return true;
        }

        static void Snap(string name, Vector3 from, Vector3 to, float fov)
        {
            var texture = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32);
            texture.Create();
            var picture = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            Vector3 eye = frame.TransformPoint(from);
            camera.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(frame.TransformPoint(to) - eye, Vector3.up));
            camera.fieldOfView = fov;
            camera.aspect = (float)Width / Height;
            RenderPipeline.SubmitRenderRequest(camera, new RenderPipeline.StandardRequest { destination = texture });
            RenderTexture.active = texture;
            picture.ReadPixels(new Rect(0f, 0f, Width, Height), 0, 0);
            picture.Apply();
            File.WriteAllBytes(Path.Combine(Folder, name + ".png"), picture.EncodeToPNG());
            RenderTexture.active = null;
            texture.Release();
            Object.DestroyImmediate(texture);
            Object.DestroyImmediate(picture);
        }

        static void Stop()
        {
            EditorApplication.update -= Tick;
            Application.logMessageReceived -= OnLog;
            ObstacleClock.Use(null);
            D.Enabled = true;
            ZoneLight.Instant = false;
            SessionState.SetInt(BadKey, bad);
            SessionState.SetBool(ActiveKey, false);
            SessionState.SetBool(ExitKey, true);
            EditorApplication.isPlaying = false;
        }

        static void Finish()
        {
            SessionState.SetBool(ExitKey, false);
            int n = SessionState.GetInt(BadKey, 1);
            Log(n == 0 ? "all passed" : n + " failed");
            if (Application.isBatchMode) EditorApplication.Exit(n == 0 ? 0 : 1);
        }
    }
}
