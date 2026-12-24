using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using ChessFight.Gameplay;
using ChessFight.Network;
using ChessFight.RagdollLab;
using UnityEngine;
using UnityEngine.SceneManagement;
using Debug = UnityEngine.Debug;
using PawnState = ChessFight.RagdollLab.PawnState;

namespace ChessFight.BotPlay
{
    // Sword Fight bots, headless (-botMatch sword; Tools/BotPlay/sword_run.py). The bot build has only PawnRush_Round in it,
    // so the runner makes the Sword Fight scene itself, as Assets/Scenes/SwordFight.unity has it: the physics profile (120 Hz,
    // 24 iterations), the 14 x 14 m flat platform at y -0.3 (0.6 thick, a box: SwordFightEdgeFloor finds it), a camera, and
    // SwordFightGame with the ragdoll prefab of the round scene's PlaytestSpawner. Offline the game plays the locked rules
    // (SwordVariant.Final, never changed here). Every fighter is a bot (no local player: LocalId is an id nobody has), and
    // each bot plays only through a player's door: SetInput and the skill keys (SwordBrain).
    // Logs: <out>/sw_<seed>_<n>.jsonl a match, and a line a match in <out>/matches.jsonl (as the Pawn Rush runner).
    [DefaultExecutionOrder(-80)]   // after SwordFightGame (-90), before the skills (-75) and the swords (-60)
    public sealed class SwordBotRunner : MonoBehaviour
    {
        // (round 6: play types instead of the four styles: SwordPersona.Types, SwordBrain.TypeMoves. The default since sw15 /
        // sw16 - every match ended, the types fight apart, the levels still part. -botSwordStyles: the four styles as before)
        static readonly bool SwordTypes = System.Array.IndexOf(BotPlayConfig.Args, "-botSwordStyles") < 0;
        const float MatchMost = 420f;          // game seconds a match may take (240 + pick, countdown, sudden death)
        const double WallMost = 900.0;         // real seconds a match may take, whatever the game clock does
        const float EdgeNear = 1f;             // a bot this near an edge (m, flat) is "at the edge"
        const ulong FirstId = 10;
        static readonly string[] Levels = { "novice", "average", "good" };

        static float ArgNumber(string flag)
        {
            var a = BotPlayConfig.Args;
            int i = Array.IndexOf(a, flag);
            return i >= 0 && i + 1 < a.Length && float.TryParse(a[i + 1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var v) ? v : 0f;
        }
        const ulong NobodyLocal = 999999;

        BotPlayConfig config;
        RagdollPawn prefab;
        RagdollTuning tuning;
        BotPlayLog log;
        SwordFightGame game;
        readonly List<GameObject> arena = new List<GameObject>();
        readonly Dictionary<ulong, SwordBrain> brains = new Dictionary<ulong, SwordBrain>();
        readonly Dictionary<ulong, Seen> seen = new Dictionary<ulong, Seen>();
        System.Random random;
        int matchIndex, seed;
        float matchClock;
        double wallStart;
        SwordPhase lastPhase = (SwordPhase)255;
        int lastWhite, lastBlack;

        // What the runner counts per bot (measured, for the report).
        sealed class Seen
        {
            public string Name, Skill, Style;
            public int Team;
            public bool WasAttacking, WasCharging, WasAlive = true, WasUlt, WasGuard, WasDown;
            public int Cuts, Charges, Ults, Guards, Hits, Struck, Falls, Credits;
            public float Down, Edge, Play, Moved;
            public Vector3 Last;
            public bool HasLast;
            public string Piece = "";
        }

        // Called from PawnRushBotRunner.Boot, the build's own [RuntimeInitializeOnLoadMethod] (a new one in a swapped DLL is
        // never called), before the first scene loads.
        public static void Boot()
        {
            var config = BotPlayConfig.Current;
            if (config.Mode != "sword") return;
            // The round scene (the build's only scene) loads first: its offline playtest pawn stays out.
            PlaytestSpawner.NetworkDriven = true;
            Application.runInBackground = true;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            Time.captureDeltaTime = config.Realtime ? 0f : 1f / config.FrameRate;
            if (!config.Sound) AudioListener.volume = 0f;
            var go = new GameObject("BotPlay Sword Runner");
            DontDestroyOnLoad(go);
            go.AddComponent<SwordBotRunner>().config = config;
            Debug.Log("[BotPlay] sword " + config);
        }

        void LateUpdate()
        {
            if (config != null && !config.Sound && AudioListener.volume != 0f) AudioListener.volume = 0f;
            cost?.Frame();   // R1128
        }

        IEnumerator Start()
        {
            // the round scene: only for its ragdoll prefab
            for (int i = 0; i < 300 && FindFirstObjectByType<PlaytestSpawner>(FindObjectsInactive.Include) == null; i++) yield return null;
            var spawner = FindFirstObjectByType<PlaytestSpawner>(FindObjectsInactive.Include);
            prefab = spawner != null && spawner.CharacterPrefab != null ? spawner.CharacterPrefab.GetComponent<RagdollPawn>() : null;
            if (prefab == null) { Fail("no ragdoll prefab on the round scene's PlaytestSpawner"); yield break; }
            tuning = prefab.tuning;
            Directory.CreateDirectory(Out);
            for (matchIndex = 0; matchIndex < Math.Max(1, config.Matches); matchIndex++)
            {
                yield return Match();
                yield return TearDown();
            }
            Quit(0);
        }

        string Out => string.IsNullOrEmpty(config.Out) ? Path.Combine(Application.persistentDataPath, "botplay") : config.Out;

        IEnumerator Match()
        {
            seed = config.Seed + matchIndex;
            random = new System.Random(seed);
            UnityEngine.Random.InitState(seed);
            Time.timeScale = 1f;
            // a scene of its own; whatever was loaded before goes
            var old = new List<Scene>();
            for (int i = 0; i < SceneManager.sceneCount; i++) old.Add(SceneManager.GetSceneAt(i));
            var scene = SceneManager.CreateScene("SwordBots_" + matchIndex);
            SceneManager.SetActiveScene(scene);
            foreach (var s in old)
                if (s.isLoaded && s.name != "DontDestroyOnLoad") yield return SceneManager.UnloadSceneAsync(s);
            yield return null;
            BuildArena();
            var host = new GameObject("Sword Fight · bots");
            host.SetActive(false);
            game = host.AddComponent<SwordFightGame>();
            game.pawnPrefab = prefab;
            game.tuning = tuning;
            // -botSeat W1: that fighter is a person (the game's own keys and camera, as the Sword Fight scene has them); the
            // others are bots. Without it every fighter is a bot.
            bool seated = config.HasSeat;
            ulong seatId = seated ? FirstId + (ulong)(config.SeatTeam * 6 + config.SeatSlot) : NobodyLocal;
            game.LocalId = seatId;
            arena.Add(host);
            host.SetActive(true);   // Awake: the match (SwordFightMatch) on the locked rules
            yield return null;      // Start: its own offline line-up, which goes
            game.ClearFighters();
            brains.Clear();
            seen.Clear();
            picksAsked = false;
            // -botSwordPairs 1: one a side, the two levels taken from the nine pairs by the seed (win rate by level pair)
            bool pairs = ArgNumber("-botSwordPairs") > 0;
            int size = pairs ? 1 : Mathf.Clamp(config.TeamSize, 1, 6);
            if (seated) size = Mathf.Max(size, config.SeatSlot + 1);
            string path = Path.Combine(Out, $"sw_{seed}_{DateTime.Now:HHmmss}.jsonl");
            log = new BotPlayLog(path);
            log.Line("match_start", 0f).S("mode", "sword").I("seed", seed).I("team_size", size).B("pairs", pairs).S("tag", config.Tag).End();
            // the levels: one deck a match, shuffled, the same for both sides (slot k of white and of black alike)
            var deck = (string[])SwordPersona.Deck.Clone();
            for (int i = deck.Length - 1; i > 0; i--) { int j = random.Next(i + 1); var t = deck[i]; deck[i] = deck[j]; deck[j] = t; }
            for (int team = 0; team < 2; team++)
                for (int slot = 0; slot < size; slot++)
                {
                    ulong id = FirstId + (ulong)(team * 6 + slot);
                    string name = (team == 0 ? "W" : "B") + (slot + 1);
                    if (id == seatId)
                    {
                        game.Add(id, team, slot, false, name);
                        seen[id] = new Seen { Name = name, Team = team, Skill = "person", Style = "person" };
                        log.Line("bot_info", 0f).S("bot", name).I("team", team).S("skill", "person").S("style", "person").End();
                        continue;
                    }
                    var f = game.Add(id, team, slot, true, name);
                    string skill = pairs ? Levels[team == 0 ? (seed % 9) / 3 : seed % 3] : deck[slot % deck.Length];
                    var kinds = SwordTypes ? SwordPersona.Types : SwordPersona.Styles;
                    var persona = SwordPersona.Of(skill, kinds[random.Next(kinds.Length)], random);
                    brains[id] = new SwordBrain(f, persona, seed * 31 + (int)id);
                    seen[id] = new Seen { Name = name, Team = team, Skill = persona.Skill, Style = persona.Style };
                    log.Line("bot_info", 0f).S("bot", name).I("team", team).S("skill", persona.Skill).S("style", persona.Style)
                       .F("react_s", persona.React, "0.###").F("aim_err", persona.AimError, "0.#").End();
                }
            lastWhite = lastBlack = 0;
            lastPhase = (SwordPhase)255;
            matchClock = 0f;
            wallStart = Time.realtimeSinceStartupAsDouble;
            float after = -1f;
            int paused = 0;
            while (true)
            {
                yield return null;
                matchClock += Time.deltaTime;
                // (a paused game - timeScale 0 from a menu or a pause no one lifts - would never end the match: lifted, logged)
                if (Time.timeScale <= 0f && (game == null || game.Match == null || !game.Match.Finished))
                {
                    if (paused++ == 0) log.Line("paused", matchClock).S("phase", game != null && game.Match != null ? game.Match.Phase.ToString() : "-").End();
                    Time.timeScale = 1f;
                }
                if (Time.realtimeSinceStartupAsDouble - wallStart > WallMost) { End("wall_timeout"); yield break; }
                Watch();
                var m = game != null ? game.Match : null;
                if (m == null) { End("no_match"); yield break; }
                if (m.Finished)
                {
                    if (after < 0f) after = 0f;
                    after += Time.unscaledDeltaTime;
                    if (after > 2f) { End("result"); yield break; }
                }
                if (matchClock > MatchMost) { End("timeout"); yield break; }
            }
        }

        void BuildArena()
        {
            var physics = new GameObject("Physics profile");
            physics.AddComponent<PhysicsProfile>();   // its defaults are the scene's: 120 Hz, 24 iterations
            arena.Add(physics);
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.name = "Temporary flat platform · final map later";
            floor.transform.position = new Vector3(0f, -.3f, 0f);
            floor.transform.localScale = new Vector3(14f, .6f, 14f);
            arena.Add(floor);
            var cam = new GameObject("Main Camera");
            cam.tag = "MainCamera";
            var c = cam.AddComponent<Camera>();
            c.enabled = config.HasSeat;   // headless: nothing to draw; with a person: the scene's camera, listener, rig and sun
            if (config.HasSeat)
            {
                c.backgroundColor = new Color(.20f, .28f, .36f);
                cam.AddComponent<AudioListener>();
                var rig = cam.AddComponent<LabCamera>(); rig.distance = 3.2f; rig.pitch = 20;
                var sun = new GameObject("Sun").AddComponent<Light>(); sun.type = LightType.Directional;
                sun.intensity = 1.15f; sun.shadows = LightShadows.Soft; sun.transform.rotation = Quaternion.Euler(48, -30, 0);
                RenderSettings.ambientLight = new Color(.64f, .68f, .75f);
                arena.Add(sun.gameObject);
            }
            cam.transform.position = new Vector3(0f, 14f, -14f);
            cam.transform.rotation = Quaternion.Euler(40f, 0f, 0f);
            arena.Add(cam);
        }

        // (sw3: the dummies take the first free piece, so 3 a side was always king, queen and rook - never a bishop or a
        // knight. People pick: each bot asks for a piece in its own order, before the match's own dummy pick, which runs
        // later in the same physics step.)
        static readonly PieceKind[] Pieces = { PieceKind.King, PieceKind.Queen, PieceKind.Rook, PieceKind.Bishop, PieceKind.Knight };
        bool picksAsked;

        void AskPicks()
        {
            picksAsked = true;
            var order = new List<ulong>(brains.Keys);
            for (int i = order.Count - 1; i > 0; i--) { int j = random.Next(i + 1); var t = order[i]; order[i] = order[j]; order[j] = t; }
            foreach (var id in order)
            {
                var want = (PieceKind[])Pieces.Clone();
                for (int i = want.Length - 1; i > 0; i--) { int j = random.Next(i + 1); var t = want[i]; want[i] = want[j]; want[j] = t; }
                foreach (var k in want)
                    if (game.PieceRequest(id, k)) break;
            }
        }

        // R1128: -botRealtime - what the brains cost the frames, as on a real match's host (HostBotCost; SwordHostBots the same).
        HostBotCost cost;

        // Once a physics step, before the skills: each bot's input.
        void FixedUpdate()
        {
            if (game == null) return;
            if (!picksAsked && game.Match != null && game.Match.Phase == SwordPhase.Pick && game.PieceRequest != null) AskPicks();
            float dt = Time.fixedDeltaTime;
            if (config.Realtime && cost == null) cost = new HostBotCost("swordfight offline", new[] { "brains" }, lapsInFixed: true);
            cost?.Step();
            long t = HostBotCost.Now;
            foreach (var kv in brains)
            {
                var b = kv.Value;
                if (b.Me == null) continue;
                try { b.Step(game, dt); }
                catch (Exception ex)
                {
                    if (!b.Failed) log?.Line("error", matchClock).S("type", "brain").S("msg", ex.GetType().Name + ": " + ex.Message).End();
                    b.Failed = true;
                }
            }
            if (cost != null)
            {
                cost.Lap(0, t);
                cost.Seats(brains.Count, 0);
            }
        }

        // Once a frame: what happened, counted (the game's own state, read as a player sees it).
        void Watch()
        {
            var m = game.Match;
            if (m.Phase != lastPhase)
            {
                lastPhase = m.Phase;
                log.Line("phase", matchClock).S("phase", m.Phase.ToString()).F("clock", (float)m.Clock, "0.#")
                   .F("time_scale", Time.timeScale, "0.##").F("wall_s", (float)(Time.realtimeSinceStartupAsDouble - wallStart), "0").End();
                if (m.Phase == SwordPhase.Countdown || m.Phase == SwordPhase.Playing)
                    foreach (var kv in seen)
                        if (game.Fighters.TryGetValue(kv.Key, out var f) && f != null && f.Pawn != null)
                        {
                            kv.Value.Piece = f.Pawn.Piece.ToString();
                            if (m.Phase == SwordPhase.Playing) log.Line("piece", matchClock).S("bot", kv.Value.Name).S("piece", kv.Value.Piece).End();
                        }
            }
            if (m.White != lastWhite || m.Black != lastBlack)
            {
                log.Line("score", matchClock).I("white", m.White).I("black", m.Black).F("clock", (float)m.Clock, "0.#").End();
                lastWhite = m.White;
                lastBlack = m.Black;
            }
            bool playing = m.Phase == SwordPhase.Playing || m.Phase == SwordPhase.SuddenDeath;
            var floor = SwordFightEdgeFloor.Current;
            float dt = Time.deltaTime;
            foreach (var kv in seen)
            {
                if (!game.Fighters.TryGetValue(kv.Key, out var f) || f == null || f.Pawn == null) continue;
                var s = kv.Value;
                bool attacking = f.Attacking, charging = f.Charging, alive = f.Alive;
                bool ult = f.Skills != null && f.Skills.UltActive, guard = f.Skills != null && f.Skills.Guarding;
                bool down = f.Pawn.State != PawnState.Active;
                if (playing)
                {
                    if (attacking && !s.WasAttacking) s.Cuts++;
                    if (charging && !s.WasCharging) s.Charges++;
                    if (ult && !s.WasUlt) { s.Ults++; log.Line("ult", matchClock).S("bot", s.Name).S("piece", s.Piece).End(); }
                    if (guard && !s.WasGuard) s.Guards++;
                    if (!alive && s.WasAlive)
                    {
                        s.Falls++;
                        log.Line("fall", matchClock).S("bot", s.Name).S("piece", s.Piece).V("at", s.Last).End();
                    }
                    if (alive)
                    {
                        s.Play += dt;
                        if (down) s.Down += dt;
                        var p = f.Pawn.Hips.position;
                        if (s.HasLast) s.Moved += Vector3.ProjectOnPlane(p - s.Last, Vector3.up).magnitude;
                        s.Last = p;
                        s.HasLast = true;
                        if (floor != null && floor.Nearest(p, out var hit) && hit.distance < EdgeNear) s.Edge += dt;
                    }
                    else s.HasLast = false;
                }
                s.WasAttacking = attacking; s.WasCharging = charging; s.WasAlive = alive; s.WasUlt = ult; s.WasGuard = guard; s.WasDown = down;
            }
        }

        void OnEnable()
        {
            SwordFightPawn.Struck += OnStruck;
        }

        void OnDisable()
        {
            SwordFightPawn.Struck -= OnStruck;
        }

        void OnStruck(SwordFightPawn by, SwordFightPawn victim)
        {
            if (log == null || by == null || victim == null) return;
            seen.TryGetValue(by.Id, out var a);
            seen.TryGetValue(victim.Id, out var v);
            if (a != null) a.Hits++;
            if (v != null) v.Struck++;
            log.Line("struck", matchClock).S("by", a != null ? a.Name : "?").S("victim", v != null ? v.Name : "?")
               .B("team_hit", a != null && v != null && a.Team == v.Team).End();
        }

        ulong IdOf(Seen s)
        {
            foreach (var kv in seen) if (kv.Value == s) return kv.Key;
            return 0;
        }

        void End(string reason)
        {
            var m = game != null ? game.Match : null;
            int white = m != null ? m.White : 0, black = m != null ? m.Black : 0;
            string winner = white > black ? "white" : black > white ? "black" : "draw";
            float sim = matchClock;
            double wall = Time.realtimeSinceStartupAsDouble - wallStart;
            foreach (var s in seen.Values)
                log.Line("bot_summary", sim).S("bot", s.Name).I("team", s.Team).S("skill", s.Skill).S("style", s.Style).S("piece", s.Piece)
                   .I("cuts", s.Cuts).I("charges", s.Charges).I("ults", s.Ults).I("guards", s.Guards).I("hits", s.Hits).I("struck", s.Struck)
                   .I("falls", s.Falls).I("lapses", brains.TryGetValue(IdOf(s), out var br) ? br.Lapses : 0)
                   .I("dodges", br != null ? br.Dodges : 0).I("dodge_skips", br != null ? br.DodgeSkips : 0).I("whiffs", br != null ? br.Whiffs : 0).I("retreats", br != null ? br.Retreats : 0).I("circles", br != null ? br.Circles : 0).I("hunts", br != null ? br.Hunts : 0).I("hovers", br != null ? br.Hovers : 0).I("holds", br != null ? br.Holds : 0).I("kites", br != null ? br.Kites : 0).I("waits", br != null ? br.Waits : 0).I("regroups", br != null ? br.Regroups : 0).I("avoids", br != null ? br.Avoids : 0).F("push_s", br != null ? br.PushS : 0f, "0.#")
                   .F("react_s", br != null ? br.Persona.React : 0f, "0.###").F("play_s", s.Play, "0.#").F("down_s", s.Down, "0.#").F("edge_s", s.Edge, "0.#").F("moved_m", s.Moved, "0").End();
            log.Line("match_end", sim).S("reason", reason).S("winner", winner).I("white", white).I("black", black)
               .F("clock", m != null ? (float)m.Clock : 0f, "0.#").F("sim_s", sim, "0.#").F("wall_s", (float)wall, "0.#").End();
            log.Dispose();
            log = null;
            try
            {
                File.AppendAllText(Path.Combine(Out, "matches.jsonl"),
                    "{\"mode\":\"sword\",\"seed\":" + seed + ",\"reason\":\"" + reason + "\",\"winner\":\"" + winner + "\",\"white\":" + white +
                    ",\"black\":" + black + ",\"clock\":" + BotPlayLog.Num(sim) + ",\"sim_per_wall\":" + BotPlayLog.Num(wall > 0 ? (float)(sim / wall) : 0f) + "}\n");
            }
            catch (IOException) { }
            Debug.Log($"[BotPlay] sword match {matchIndex}: {reason}, {winner} {white}-{black}, {sim:0} s in {wall:0} s");
        }

        IEnumerator TearDown()
        {
            brains.Clear();
            foreach (var go in arena) if (go != null) Destroy(go);
            arena.Clear();
            game = null;
            SwordFightGame.InputLocked = false;
            Time.timeScale = 1f;
            yield return null;
        }

        void Fail(string why)
        {
            Debug.LogError("[BotPlay] sword: " + why);
            try
            {
                Directory.CreateDirectory(Out);
                File.AppendAllText(Path.Combine(Out, "matches.jsonl"), "{\"mode\":\"sword\",\"reason\":\"fail\",\"why\":\"" + why.Replace("\"", "'") + "\"}\n");
            }
            catch (IOException) { }
            Quit(2);
        }

        static void Quit(int code)
        {
#if UNITY_EDITOR
            if (Application.isBatchMode) UnityEditor.EditorApplication.Exit(code);
            else UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit(code);
#endif
        }
    }
}
