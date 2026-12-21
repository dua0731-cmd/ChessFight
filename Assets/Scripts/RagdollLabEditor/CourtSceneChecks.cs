using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using ChessFight.Game;
using ChessFight.Network;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace ChessFight.RagdollLab.Editor
{
    // Asset-backed offline Play Mode check. Never rebuilds or writes a scene, never enters the Steam bootstrap.
    [InitializeOnLoad]
    public static class CourtSceneChecks
    {
        const string Active = "ChessFight.CourtScenes.Running", Exiting = "ChessFight.CourtScenes.Exiting", Code = "ChessFight.CourtScenes.Code";
        static readonly List<string> report = new List<string>();
        static string folder;
        static int step, earliest;
        static double since, first;
        static bool onlySword, yardOnly, coachSaved, coachSet, coachValue, failed;
        static YardEagle ride;
        static Renderer[] native;
        static bool[] original;
        static Vector3 hero;
        static Rigidbody bladeBody;
        static float bladeLength;
        static Camera eye;
        static PracticeYardCourse Yard => PracticeYardCourse.Current;

        static CourtSceneChecks() { EditorApplication.playModeStateChanged += Changed; }

        public static void Run()
        {
            if (!Application.isBatchMode || EditorApplication.isPlaying) throw new InvalidOperationException("Offline batch check only");
            EditorApplication.update -= Ready;
            EditorApplication.update += Ready;
            first = EditorApplication.timeSinceStartup;
        }

        static void Ready()
        {
            if (EditorApplication.timeSinceStartup - first > 300) { EditorApplication.Exit(1); return; }
            if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.timeSinceStartup - first < 3f) return;
            EditorApplication.update -= Ready;
            var sword = Array.IndexOf(Environment.GetCommandLineArgs(), "-onlySword") >= 0;
            EditorSceneManager.OpenScene(sword ? "Assets/Scenes/SwordFight.unity" : "Assets/Scenes/PracticeYard.unity", OpenSceneMode.Single);
            SessionState.SetBool(Active, true);
            EditorApplication.isPlaying = true;
        }

        static void Changed(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.EnteredEditMode && SessionState.GetBool(Exiting, false))
            {
                SessionState.SetBool(Exiting, false);
                EditorApplication.Exit(SessionState.GetInt(Code, 1));
                return;
            }
            if (change != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Active, false)) return;
            var args = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(args, "-captureFolder");
            folder = at >= 0 && at + 1 < args.Length ? args[at + 1] : "Logs/CourtSceneChecks";
            Directory.CreateDirectory(folder);
            report.Clear();
            failed = false;
            onlySword = Array.IndexOf(args, "-onlySword") >= 0;
            yardOnly = Array.IndexOf(args, "-onlyYard") >= 0;
            Application.logMessageReceived += RecordError;
            MatchRecords.Preview(new RecordBook());
            for (int i = 0; i < 10; i++)
                MatchRecords.Book.Add(new MatchRecord { Match = (ulong)(1 + i), Mode = GameModes.KingRush.Key, Result = RecordResult.Win });
            MatchRecords.Book.Add(new MatchRecord { Match = 11, Mode = GameModes.SwordFight.Key, Result = RecordResult.Win, Knockouts = 3 });
            CourtCloset.Refresh();
            CourtCloset.Buy(2);
            CourtCloset.Buy(5);
            CourtCloset.Buy(8);
            CourtCloset.Wear(1);
            coachSaved = !onlySword;
            if (coachSaved)
            {
                coachSet = GameSettings.Has(YardFlightCoach.DoneKey);
                coachValue = GameSettings.Bool(YardFlightCoach.DoneKey, false);
            }
            eye = new GameObject("Capture only").AddComponent<Camera>();
            eye.enabled = false;
            eye.farClipPlane = 650f;
            eye.nearClipPlane = .04f;
            Object.DontDestroyOnLoad(eye.gameObject);
            Next(onlySword ? 10 : 0, 3);
            first = since;
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
        }

        static void RecordError(string message, string stack, LogType kind)
        {
            if (kind != LogType.Assert && kind != LogType.Exception && kind != LogType.Error) return;
            failed = true;
            if (report.Count < 60) report.Add("ERROR " + message + "\n" + stack);
        }

        static void Next(int id, int frames = 3)
        {
            earliest = Time.frameCount + frames;
            step = id;
            since = EditorApplication.timeSinceStartup;
            Save();
        }

        static void Save() => File.WriteAllLines(Path.Combine(folder, "scene-checks.txt"), report);
        static void Pass(bool ok, string text)
        {
            if (!ok) throw new InvalidOperationException(text);
            report.Add("PASS " + text);
        }

        static void Tick()
        {
            if (!EditorApplication.isPlaying) return;
            try
            {
                if (EditorApplication.timeSinceStartup - since > 100 || EditorApplication.timeSinceStartup - first > 420)
                    throw new TimeoutException("No progress at step " + step);
                if (Time.frameCount < earliest) return;
                if (step < 10 || step >= 20) YardStep();
                else SwordStep();
            }
            catch (Exception ex) { failed = true; report.Add("ERROR at step " + step + " " + ex); Finish(); }
        }

        static PracticeYardValidation.FakeCarrier link;
        static uint sent;
        static float started;
        static int hits, tapefrom, ownerTicks;
        static Quaternion wheel;
        static List<PracticeYardValidation.FakeCarrier.Packet> tape;
        static Vector3 hitOrigin;
        const ulong Me = 1000, Friend = 2000;

        static void Feed(byte type, float throttle, float turn = 0)
        {
            var command = new YardInput { move = new Vector2(turn, throttle), sprint = true, ride = type };
            link.Inbox.Enqueue(new PracticeYardValidation.FakeCarrier.Packet
            {
                peer = Friend,
                bytes = (byte[])YardWire.Input(link.Match, ++sent, 0, command).Clone()
            });
        }

        static void RidePhoto(string filename, YardRide vehicle)
        {
            var mount = vehicle.Model;
            var target = mount.position + Vector3.up * .31f;
            Shot(filename, target + mount.forward * 3.35f + Vector3.up * 1.75f + mount.right * 3.9f, target, 35f);
        }

        static void YardStep()
        {
            if (Yard == null || Yard.Pawn == null || Yard.Spawner == null || Yard.Eagles.Count == 0 || Yard.Net == null) return;
            var pawn = Yard.Pawn;
            var seat = Yard.Local;
            var vehicle = seat.Vehicle;
            var other = Yard.Net.PawnOfPlayer(Friend);
            var visitor = other != null ? Yard.SeatOf(other) : null;
            float t = Time.time;
            switch (step)
            {
                case 0:
                    if (Time.timeSinceLevelLoad < 1.4f || !pawn.Grounded) return;
                    Pass(pawn.Appearance != null && pawn.Appearance.Look == CourtCloset.Look, "PracticeYard local spawn has the saved appearance");
                    ride = Yard.Eagles[0];
                    Pass(ride != null && ride.Bound, "original eagle rig loaded");
                    native = ride.GetComponentsInChildren<Renderer>(true);
                    original = Array.ConvertAll(native, r => r.forceRenderingOff);
                    Pass(pawn.Appearance.TryShow(6) && !pawn.Appearance.TryShow(7), "native spray only, no replacement emote");
                    Pass(EmoteKeys.Resolve(1) == 0 && CourtCloset.Buy(12) && EmoteKeys.Resolve(1) == 0, "empty before and after one purchase");
                    Pass(CourtCloset.Assign(12, 1) && EmoteKeys.Resolve(1) == 3, "set original dance on Ctrl+1");
                    int played = pawn.EmotesPlayed;
                    Pass(pawn.PlayEmote(EmoteKeys.Resolve(1)) && pawn.EmotesPlayed > played, "native game input started original pawn dance");
                    started = t;
                    Next(1, 1);
                    break;
                case 1:
                    if (t < started + .54f) return;
                    Pass(GameObject.Find("Court spray") != null && pawn.GetComponent<PawnEmoteShow>() != null
                        && pawn.GetComponent<PawnEmoteShow>().Playing, "game's PawnEmoteShow playing alongside the spray");
                    hero = pawn.Hips.position;
                    Shot("yard-signal", hero + pawn.Facing * 3.65f + Vector3.up * 2.5f + Vector3.Cross(Vector3.up, pawn.Facing) * 1.5f,
                        hero + Vector3.up * .37f, 42);
                    Shot("yard-paint", hero - pawn.Facing * 2.2f + Vector3.up * 3.1f + Vector3.Cross(Vector3.up, pawn.Facing) * 1.6f,
                        hero + pawn.Facing * .6f + Vector3.up * .24f, 51);
                    GameEmotes.Stop(pawn);
                    Pass(CourtCloset.Wear(4), "equip wind-up horse");
                    YardRide.Read(seat, true);
                    Next(2);
                    break;
                case 2:
                    Pass(vehicle.Type == YardRide.Horse && !Yard.Spawner.enabled && pawn.NetworkPuppet && vehicle.Grounded
                        && Yard.Ridden == null && vehicle.Model.Find("Front left wheel") != null, "horse has wheels, no flight");
                    RidePhoto("yard-horse", vehicle);
                    YardRide.Read(seat, true);
                    Next(3);
                    break;
                case 3:
                    Pass(!vehicle.Active && !pawn.NetworkPuppet && Yard.Spawner.enabled, "dismount returns control and physics");
                    link = new PracticeYardValidation.FakeCarrier { Owner = Me };
                    link.In.Add(Me);
                    link.In.Add(Friend);
                    Yard.Net.Carrier = link;
                    Next(4);
                    break;
                case 4:
                    if (visitor == null) return;
                    Pass(Yard.Net.Authority && !Yard.Remote && !other.NetworkPuppet, "two-player yard is simulated on host");
                    other.GetComponent<RagdollDriver>().Teleport(new Vector3(-6, .03f, -6), Quaternion.Euler(0, 90, 0));
                    hitOrigin = new Vector3(1, .03f, -6);
                    Yard.Spawner.MoveTo(hitOrigin, Quaternion.identity);
                    hits = pawn.Launches;
                    Feed(YardRide.Cannon, 1f);
                    started = t;
                    Next(5, 1);
                    break;
                case 5:
                    Feed(YardRide.Cannon, 1f);
                    if (visitor == null || !visitor.Vehicle.Active) return;
                    Pass(visitor.Vehicle.Type == YardRide.Cannon && visitor.Vehicle.Grounded && other.NetworkPuppet,
                        "remote requested cannon through the actual yard input packet");
                    wheel = visitor.Vehicle.Model.Find("Rear right wheel").localRotation;
                    tapefrom = link.Sent.Count;
                    Next(6, 1);
                    break;
                case 6:
                    Feed(YardRide.Cannon, 1f);
                    var car = visitor.Vehicle;
                    if (car.Bumps == 0 && t - started < 2.2f) return;
                    Pass(car.Grounded && Mathf.Abs(car.Model.position.y - .88f) < .4f && car.Model.position.x > -3,
                        "cannon drives across ground, height=" + car.Model.position.y + ", pos=" + car.Model.position);
                    Pass(Quaternion.Angle(wheel, car.Model.Find("Rear right wheel").localRotation) > .01f, "rotating wheel follows distance");
                    Pass(car.Bumps > 0 && pawn.Launches > hits, "vehicle struck another player and launched the ragdoll once");
                    RidePhoto("yard-cannon", car);
                    started = t;
                    Next(7, 1);
                    break;
                case 7:
                    Feed(YardRide.Cannon, 0);
                    if (t - started < .26f) return;
                    Pass((pawn.Hips.position - hitOrigin).magnitude > 1.2f && visitor.Vehicle.Bumps == 1, "knockback and impact cooldown");
                    tape = link.Sent.GetRange(tapefrom, link.Sent.Count - tapefrom);
                    tape.RemoveAll(p => p.reliable || p.peer != Friend);
                    var snap = new RagdollSnapshot();
                    int count = 0;
                    foreach (var packet in tape)
                        if (RagdollNetProtocol.ReadSnapshot(packet.bytes, link.Match, snap))
                            for (int j = 0; j < snap.count; j++)
                                if (snap.At(j).id == Friend && (snap.At(j).ack & 3) == YardRide.Cannon) count++;
                    Pass(count >= 2, "vehicle pose survived serialization on " + count + " snapshots");
                    link.Owner = Friend;
                    Next(8, 2);
                    break;
                case 8:
                    Pass(Yard.Remote && !Yard.Net.Authority, "role transfer to guest mode");
                    int old = Yard.Net.SnapshotsHeard;
                    ownerTicks = old;
                    foreach (var packet in tape)
                        link.Inbox.Enqueue(new PracticeYardValidation.FakeCarrier.Packet { peer = Friend, bytes = packet.bytes });
                    Next(9, 5);
                    break;
                case 9:
                    Pass(Yard.Net.SnapshotsHeard > ownerTicks && visitor.Vehicle.Type == YardRide.Cannon && other.NetworkPuppet
                        && Vector3.Distance(other.Hips.position, visitor.Vehicle.Model.position) < .5f, "guest draws vehicle from replayed player poses");
                    link.Owner = Me;
                    Next(20, 3);
                    break;
                case 20:
                    Pass(!Yard.Remote && visitor.Vehicle.Type == YardRide.Cannon && other.NetworkPuppet,
                        "takeover preserves cart and its seated rider");
                    Feed(0, 0);
                    Next(21);
                    break;
                case 21:
                    Pass(!visitor.Mounted && !other.NetworkPuppet, "owner receives guest dismount");
                    link.In.Remove(Friend);
                    Yard.Net.Carrier = null;
                    Pass(CourtCloset.Wear(5), "equip duck tube");
                    Yard.Spawner.MoveTo(new Vector3(0, .05f, -3), Quaternion.identity);
                    Next(22, 6);
                    break;
                case 22:
                    Pass(!vehicle.Active && !Yard.Online && Yard.Spawner.enabled, "tube does not board on land");
                    Yard.Spawner.MoveTo(new Vector3(11, -3f, -22), Quaternion.identity);
                    started = t;
                    Next(23, 1);
                    break;
                case 23:
                    if (!vehicle.Active && t - started < 3f) return;
                    Pass(vehicle.Afloat && !Yard.Spawner.enabled && !vehicle.Grounded, "automatic water entry in actual moat " + pawn.Hips.position);
                    started = t;
                    hero = pawn.Hips.position;
                    Next(24, 1);
                    break;
                case 24:
                    if (t - started < TutorialLayout.MoatRespawnDelay + 1f) return;
                    Pass(vehicle.Afloat && pawn.Hips.position.y < -5.8f && pawn.Hips.position.y > -7f,
                        "still afloat beyond ordinary respawn time");
                    seat.Move = Vector2.up;
                    for (int i = 0; i < 10; ++i) vehicle.Step(Yard, seat, .05f);
                    seat.Move = Vector2.zero;
                    Pass(pawn.Hips.position.z > hero.z + .4f && vehicle.Afloat, "paddling advances over water");
                    Next(29, 5);
                    break;
                case 29:
                    RidePhoto("yard-duck", vehicle);
                    seat.Home = true;
                    vehicle.Step(Yard, seat, .016f);
                    Next(25, 5);
                    break;
                case 25:
                    Pass(!vehicle.Active && Yard.Spawner.enabled && !pawn.NetworkPuppet && pawn.Hips.position.y > -1,
                        "return to land cancels any pending water respawn");
                    Pass(CourtCloset.Wear(5), "take off tube");
                    Yard.Spawner.MoveTo(new Vector3(11, -3f, -22), Quaternion.identity);
                    started = t;
                    Next(26);
                    break;
                case 26:
                    if (t - started < TutorialLayout.MoatRespawnDelay + 2.3f) return;
                    Pass(pawn.Hips.position.y > -1f && !vehicle.Active, "ordinary unequipped water fall still respawns");
                    Pass(CourtCloset.Wear(8), "equip cart before native eagle boarding");
                    YardEagle.AutoBoardForTest = true;
                    Yard.Spawner.MoveTo(ride.RingCentre + Vector3.up * .05f, Quaternion.Euler(0, ride.Perch.yaw + 180f, 0));
                    Next(27);
                    break;
                case 27:
                    if (Yard.Ridden != ride || ride.Rider != pawn || ride.Now != YardEagle.Mode.Flying) return;
                    YardEagle.AutoBoardForTest = false;
                    Pass(!vehicle.Active && !Yard.Spawner.enabled && ride.Body != null, "actual eagle is unchanged with cannon equipped");
                    CheckRendererReset();
                    ride.Unseat();
                    Next(28);
                    break;
                case 28:
                    Pass(ride.Rider == null && !vehicle.Active, "eagle dismount");
                    RestoreCoach();
                    if (yardOnly) { Finish(); return; }
                    Next(10, 4);
                    EditorSceneManager.LoadSceneInPlayMode("Assets/Scenes/SwordFight.unity", new LoadSceneParameters(LoadSceneMode.Single));
                    break;
            }
        }


        static void CheckRendererReset()
        {
            for (int i = 0; i < native.Length; i++)
                if (native[i] != null && native[i].forceRenderingOff != original[i])
                    throw new InvalidOperationException("Native renderer not restored " + native[i]);
            Pass(native.Length > 0, "restored native renderer visibility");
        }

        static void SwordStep()
        {
            var game = Object.FindFirstObjectByType<SwordFightGame>();
            if (game == null || game.Local == null || game.Local.Pawn == null) return;
            var f = game.Local;
            if (step == 10)
            {
                if (Time.timeSinceLevelLoad < 3.7f) return;
                Pass(f.Pawn.Appearance != null && f.Pawn.IsSelf, "SwordFight local spawn with appearance");
                bladeBody = f.SwordBody;
                bladeLength = Vector3.Distance(f.BladeRoot, f.BladeTip);
                Next(11);
                return;
            }
            if (step == 14)
            {
                Pass(f.SwordModel == null || f.SwordModel.name != "Equipped blade", "original sword restored");
                Pass(f.SwordBody == bladeBody, "persistent gameplay body");
                Finish();
                return;
            }
            int pick = step - 10;
            Pass(f.SwordModel != null && f.SwordModel.name == "Equipped blade" && f.Pawn.Appearance != null &&
                CourtInventory.Choice(f.Pawn.Appearance.Look, CourtInventory.Blade) == pick, "SwordFight attachment " + pick);
            Pass(f.SwordModel.GetComponentInChildren<Collider>() == null && f.SwordBody == bladeBody &&
                Mathf.Abs(Vector3.Distance(f.BladeRoot, f.BladeTip) - bladeLength) < .001f, "native reach retained " + pick);
            var at = f.Pawn.Hips.position;
            var dir = (f.BladeTip - f.BladeRoot).normalized;
            var side = Vector3.Cross(Vector3.up, dir);
            if (side.sqrMagnitude < .02f) side = Vector3.Cross(Vector3.up, f.Pawn.Facing);
            if (Vector3.Dot(side, f.BladeRoot - at) < 0f) side = -side;
            var focus = Vector3.Lerp(at, f.BladeTip, .34f);
            Shot("sword-" + pick, focus + side.normalized * 2.7f + Vector3.up * 1.3f + f.Pawn.Facing * 1.3f, focus, 32);
            Pass(CourtCloset.Wear(pick == 3 ? 0 : pick + 1), "switch blade");
            Next(step + 1);
        }

        static void Shot(string name, Vector3 from, Vector3 at, float fov)
        {
            eye.transform.position = from;
            eye.transform.LookAt(at);
            eye.fieldOfView = fov;
            var previous = RenderTexture.active;
            var target = RenderTexture.GetTemporary(1280, 720, 24, RenderTextureFormat.ARGB32);
            var img = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            try
            {
                eye.targetTexture = target;
                eye.aspect = 16f / 9;
                eye.Render();
                RenderTexture.active = target;
                img.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
                img.Apply();
                File.WriteAllBytes(Path.Combine(folder, name + ".png"), img.EncodeToPNG());
            }
            finally
            {
                eye.targetTexture = null;
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(target);
                Object.Destroy(img);
            }
        }

        static void RestoreCoach()
        {
            if (!coachSaved) return;
            if (coachSet)
            {
                if (GameSettings.Bool(YardFlightCoach.DoneKey, false) != coachValue) GameSettings.SetBool(YardFlightCoach.DoneKey, coachValue);
            }
            else if (GameSettings.Has(YardFlightCoach.DoneKey)) GameSettings.Forget(YardFlightCoach.DoneKey);
            coachSaved = false;
        }

        static void Finish()
        {
            EditorApplication.update -= Tick;
            Application.logMessageReceived -= RecordError;
            RestoreCoach();
            YardEagle.AutoBoardForTest = false;
            report.Add(failed ? "FAIL" : "PASS all requested scene checks");
            Save();
            SessionState.SetBool(Active, false);
            SessionState.SetInt(Code, failed ? 1 : 0);
            SessionState.SetBool(Exiting, true);
            EditorApplication.isPlaying = false;
        }
    }
}
