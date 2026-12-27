using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

namespace ChessFight.BotPlay
{
    // Bot self-play settings (AI bot test, stage 0), read from the command line of a player or an Editor run:
    //   -botMatch pawnrush       turn the bot runner on (only Pawn Rush in stage 0)
    //   -botMatches 20           matches to play, then quit
    //   -botSeed 1000            the first match's round seed; match i uses seed + i (random: a drawn one; a person's seat
    //                            with no -botSeed draws one too)
    //   -botTeamSize 6           pawns a team (1..6)
    //   -botOut <folder>         where the match logs go (default: <persistentDataPath>/BotPlay)
    //   -botFrame 30             game frames a simulated second (each frame advances 1/botFrame s however long it takes)
    //   -botRealtime             real time instead (watching in a window); -botFrame is ignored
    //   -botSound                keep the game's sound (muted by default: several players at once are loud)
    //   -botMiniGameSeconds 60   stage 0 stand-in: a team's mini-game counts as done this long after its first pawn arrives
    //   -botMaxMatchSeconds 1500 a match that runs longer (simulated) ends as "timeout"
    //   -botStuckSeconds 20      no progress this long: a "stuck" event
    //   -botRescueSeconds 60     no progress this long: the pawn is moved to the next checkpoint ("rescue")
    //   -botSampleSeconds 1      every bot's position this often
    //   -botTag <text>           a free label written into every log line set (a build, a change being tested)
    // The smart bot pilot (2026-12-05, REPORT2_ko.md):
    //   -botBrain smart|route    smart: SmartBot (the water garden pilot), route: stage 0's route bot (default smart)
    //   -botPilot garden         only rounds that start with the royal water garden; a match ends when every bot is past
    //                            it (or -botPilotSeconds); no mini-game stand-ins, so the garden's easy way never opens
    //   -botPilotSeconds 600     a pilot match's time limit (simulated)
    //   -botPersonas mixed       mixed (each team: 1 novice, 3 average, 2 good, two of each style) or novice/average/good
    //   -botMemory <folder>      keep each bot's obstacle memory there between runs (by name: W1..B6)
    //   -botOverlay              in a window: names, intents and keys (Tab/1-6/Shift+1-6 follow, [ ] speed, P pause, V labels)
    //   -botShots <folder>       with the overlay: save the screen there every -botShotEvery seconds (default 8, real time)
    // Stage 2b (STAGE2B_SPEC.md 2.1):
    //   -botHuman <list>         the people-like movement items to switch on (comma separated): start, look, gang, lane,
    //                            idle, sync, lockdyke, hops, drums, boats, keys, or all (default: none, which plays as 2a)
    //   -botMoveLog <Hz>         an "mv" line this often with every bot's motion (default 0: off)
    // A person among the bots (2026-12-14, human_ref/RECORD_FORMAT.md):
    //   -botSeat W1              this seat (W1..W6, B1..B6) is played from the keyboard and mouse with the game's own keys,
    //                            orbit camera and HUD; real time (implies -botRealtime); no rescue teleport and no automatic
    //                            choice for it; the other seats are bots that see it as a player
    //   -botSeatScript route     instead of the keyboard, a scripted input source drives the seat through the same input
    //                            path (headless checks: it walks the route, sprints, hops now and then, dives at opponents)
    //   -botRecord <Hz>          a "rec" line this often with every pawn's motion, input and state, plus the obstacles
    //                            (default 20 with -botSeat, else 0: off)
    // The bots' results fitted to people's logs (2026-12-14, human_ref/PEOPLE_FIT_SPEC.md):
    //   -botPeople new|practised|mixed   the execution numbers run from a NEW value to a PRACTISED one by the bot's
    //                            experience of each kind of obstacle (tries so far + a start value); Caution adds nothing.
    //                            Absent: today's play. Without -botMemory every match starts from fresh memories.
    //   -botPeopleFile <path>    the numbers (key = value lines; Tools/BotPlay/people_fit.txt); absent: built-in guesses
    //   -botPilotRelief <s>      -botPilot garden: the section's relief (the game's SectionRelief) that long after the go
    // The bots' way of moving from JY's play record (2026-12-14, human_ref/MOVE_FIT_SPEC.md):
    //   -botGait                 sprint on plain travel; practised bots travel by diving; geysers by the people-fit's margin
    //   -botGaitFile <path>      its numbers (Tools/BotPlay/gait_fit.txt); absent: built-in
    // The bots' eyes, step 1 (2026-12-17, Tools/BotPlay/EYES_SPEC.md):
    //   -botEyes                 smart bots cross every race section by the eyes (BotEyes, EyesPilot): every mover's pose
    //                            ahead and the floor at a time; they go, wait, back off, jump or dive by what they see.
    //                            Absent: today's play, the same decisions and random draws.
    //   -botWay                  with -botEyes: they plan their way over the whole section in time - its floor, every moving
    //                            platform's timetable, the dangers (WayMap, WayPilot; Tools/BotPlay/PLANNER_SPEC.md)
    //   -botWayPrebuild          with -botWay: every section's maps are made when the race starts, not when the first bot
    //                            comes to the section (a map takes 1 - 4.5 s: in real time that would stop the game mid-race);
    //                            on by itself in real time (-botRealtime, -botSeat)
    //   -botPilotFrom <n>        a section pilot starts at that checkpoint (its number in the section)
    //   -botPilot <key>          any key but garden: only rounds with the section whose Id or name holds <key> (any case);
    //                            the bots start at its first checkpoint and the match ends when every bot is past it (or
    //                            -botPilotSeconds); no mini-game stand-ins
    public sealed class BotPlayConfig
    {
        public string Mode = "";
        public int Matches = 1;
        public int Seed = 1000;
        public int TeamSize = 6;
        public string Out = "";
        public int FrameRate = 30;
        public bool Realtime;
        public bool WayEarly;         // -botWayEarly (real time): the eyes and the maps made in the wait before the go. Off: made
                                      // 0.4 s before the go, the war room had 20 757 nodes for 41 022 and the stair hall 50 035
                                      // for 49 953 (rt5 12-18) - something there is set at the go
        public int Fps;               // -botFps N: real time held to N frames a second (a test without a window: uncapped, its
                                      // frames of 1 - 5 ms gave the bots another course - the carriage yard's moving floors
                                      // and the war room's tables seen otherwise than in a window, rt1/rt2 12-18)
        public bool Sound;
        public float MiniGameSeconds = 60f;
        public float MaxMatchSeconds = 1500f;
        public float StuckSeconds = 20f;
        public float RescueSeconds = 60f;
        public float SampleSeconds = 1f;
        public string Tag = "";
        public string Brain = "smart";
        public string Pilot = "";
        public float PilotSeconds = 600f;
        public string Personas = "mixed";
        public string Memory = "";
        public bool Overlay;
        public string Shots = "";
        public float ShotEvery = 8f;
        public BotHuman Human;
        public string Seat = "";          // "W1".."B6" or empty
        public int SeatTeam = -1, SeatSlot = -1;
        public string SeatScript = "";    // empty: the keyboard and mouse
        public float RecordHz;
        public string People = "";        // "", "new", "practised" or "mixed"
        public string PeopleFile = "";
        public float PilotRelief = -1f;   // below 0: never
        public bool Gait;
        public string GaitFile = "";
        public bool Eyes;
        public bool Way;                 // -botWay (with -botEyes): the way planner (WayMap, WayPilot) instead of the eyes' one-line look ahead
        public bool WayPrebuild;         // -botWayPrebuild, or real time: every section's way maps made at the race start
        public int PilotFrom = -1;         // a section pilot starts at this checkpoint (its number in the section); -1: the first
        public string EyesDump = "";     // a folder: the section pilot's map and movers written there (BotEyes.Dump.cs)

        public bool Smart => Brain != "route";
        public bool HasSeat => SeatTeam >= 0;
        public bool IsSeat(int team, int slot) => team == SeatTeam && slot == SeatSlot;
        public bool GardenPilot => Pilot == "garden";
        public bool SectionPilot => Pilot.Length > 0 && Pilot != "garden";

        public bool Active => Mode == "pawnrush";

        static BotPlayConfig current;

        // The command line's settings (read once).
        public static BotPlayConfig Current => current ?? (current = Parse(Args));

        // The command line - and, when it does not turn the runner on (no -botMatch) and botplay_args.txt lies beside the
        // exe, that file's words after it: a build handed to a teammate starts its bot match from a double-click on the exe
        // too (JY 12-18 16:31 opened the exe itself and found the game's own offline course, no bots). Read once, first by
        // Boot (the main thread); every -bot switch is read from here. R1201: test builds only (TestSwitch, as R1183's other launch
        // options) - a released game's bots play as they were measured, whatever its host starts it with or lays beside the exe.
        public static string[] Args => args ?? (args = WithHostDefaults(ReadArgs()));
        static string[] args;

        // R1124: a game that runs no bot match (no -botMatch: a teammate's game, whose host may drive a match's bots -
        // PawnRushBotRunner.Host.cs) gets the switches every measured batch has run with since round 20 (mass_run.py's
        // --extra=-botWayPartial): the bots on its host play as they were measured. A bot run keeps its own words.
        static readonly string[] HostDefaults = { "-botWayPartial" };

        static string[] WithHostDefaults(string[] words)
        {
            if (Array.IndexOf(words, "-botMatch") >= 0) return words;
            var all = new List<string>(words);
            foreach (var w in HostDefaults) if (!all.Contains(w)) all.Add(w);
            return all.ToArray();
        }

        // R1124: the settings of a real match's bots on its host (PawnRushBotRunner.Host): what JY played with on 12-20
        // (PLAY_with_bots: real time, the eyes and the way planner, people's numbers, the gait, the start touch, the mixed
        // levels) without the bot run's own extras - no seat, no record, no log file, no memory kept, no sound changes.
        public static BotPlayConfig ForHost(int teamSize)
        {
            var c = new BotPlayConfig
            {
                Mode = "host",
                TeamSize = Mathf.Clamp(teamSize, 1, 6),
                Realtime = true,
                Sound = true,                       // (the host's own game: its volume is left alone)
                Eyes = true,
                Way = true,
                WayPrebuild = true,                 // (on by itself in real time, as Parse has it)
                People = "mixed",
                Gait = true,
                Personas = "mixed",
                Human = BotHuman.Parse("start", 0f),
            };
            c.Out = "";
            // R1156 (-botHostOld): the bots of before the way planner - the water garden by its own hand-made brain
            // (GardenModel, SmartBot), everything else along the route's line. To compare.
            if (Array.IndexOf(Args, "-botHostOld") >= 0) c.Eyes = c.Way = c.WayPrebuild = false;
            return c;
        }

        static string[] ReadArgs()
        {
            if (!ChessFight.Network.TestSwitch.Allowed(Debug.isDebugBuild)) return Array.Empty<string>();
            var line = Environment.GetCommandLineArgs();
            if (Array.IndexOf(line, "-botMatch") >= 0) return line;
            try
            {
                string file = Path.Combine(Path.GetDirectoryName(Application.dataPath) ?? "", "botplay_args.txt");
                if (!File.Exists(file)) return line;
                var words = new List<string>(line);
                foreach (var raw in File.ReadAllLines(file))
                {
                    string l = raw.Trim();
                    if (l.Length == 0 || l.StartsWith("#", StringComparison.Ordinal)) continue;
                    words.AddRange(l.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries));
                }
                Debug.Log("[BotPlay] start words from botplay_args.txt (" + (words.Count - line.Length) + ")");
                return words.ToArray();
            }
            catch (Exception) { return line; }
        }

        public static BotPlayConfig Parse(string[] args)
        {
            var c = new BotPlayConfig();
            c.Mode = Text(args, "-botMatch", "").Trim().ToLowerInvariant();
            c.Matches = Mathf.Max(1, Int(args, "-botMatches", c.Matches));
            c.Seed = Int(args, "-botSeed", c.Seed);
            c.TeamSize = Mathf.Clamp(Int(args, "-botTeamSize", c.TeamSize), 1, 6);
            c.Out = Text(args, "-botOut", "");
            if (string.IsNullOrEmpty(c.Out)) c.Out = Path.Combine(Application.persistentDataPath, "BotPlay");
            // Started by mlagents-learn (RL_DRUMS_SPEC.md): every instance gets the same arguments, so each takes its own
            // folder and seed from its trainer port (bc1: four players on one log file, three of them never raced).
            int mlPort = Int(args, "--mlagents-port", 0);
            if (mlPort > 0)
            {
                c.Out = Path.Combine(c.Out, "p" + mlPort);
                c.Seed += (mlPort - 5004) * 1000;
            }
            c.FrameRate = Mathf.Clamp(Int(args, "-botFrame", c.FrameRate), 10, 240);
            c.Realtime = Array.IndexOf(args, "-botRealtime") >= 0;
            c.Fps = Mathf.Clamp(Int(args, "-botFps", 0), 0, 240);
            c.WayEarly = c.Realtime && Array.IndexOf(args, "-botWayEarly") >= 0;
            c.Sound = Array.IndexOf(args, "-botSound") >= 0;
            c.MiniGameSeconds = Float(args, "-botMiniGameSeconds", c.MiniGameSeconds);
            c.MaxMatchSeconds = Float(args, "-botMaxMatchSeconds", c.MaxMatchSeconds);
            c.StuckSeconds = Float(args, "-botStuckSeconds", c.StuckSeconds);
            c.RescueSeconds = Float(args, "-botRescueSeconds", c.RescueSeconds);
            c.SampleSeconds = Mathf.Max(.1f, Float(args, "-botSampleSeconds", c.SampleSeconds));
            c.Tag = Text(args, "-botTag", "");
            c.Brain = Text(args, "-botBrain", c.Brain).Trim().ToLowerInvariant();
            c.Pilot = Text(args, "-botPilot", "").Trim().ToLowerInvariant();
            c.PilotSeconds = Mathf.Max(30f, Float(args, "-botPilotSeconds", c.PilotSeconds));
            c.Personas = Text(args, "-botPersonas", c.Personas).Trim().ToLowerInvariant();
            c.Memory = Text(args, "-botMemory", "");
            c.Overlay = Array.IndexOf(args, "-botOverlay") >= 0;
            c.Shots = Text(args, "-botShots", "");
            c.ShotEvery = Mathf.Max(1f, Float(args, "-botShotEvery", c.ShotEvery));
            c.Human = BotHuman.Parse(Text(args, "-botHuman", ""), Mathf.Clamp(Float(args, "-botMoveLog", 0f), 0f, 60f));
            c.Seat = Text(args, "-botSeat", "").Trim().ToUpperInvariant();
            if (c.Seat.Length == 2 && (c.Seat[0] == 'W' || c.Seat[0] == 'B') && c.Seat[1] >= '1' && c.Seat[1] <= '6'
                && c.Seat[1] - '1' < c.TeamSize)
            {
                c.SeatTeam = c.Seat[0] == 'W' ? 0 : 1;
                c.SeatSlot = c.Seat[1] - '1';
                c.Realtime = true;
            }
            else c.Seat = "";
            // A person's game gets a course of its own each time (12-18: JY asked for "random maps, as in the game", and both
            // of his games that day ran seed 1000, the default - the same six sections twice). -botSeed n keeps a course;
            // -botSeed random draws one for bots-only runs too. The seed is in match_start.
            string seedText = Text(args, "-botSeed", "").Trim().ToLowerInvariant();
            if (seedText == "random" || (seedText.Length == 0 && c.Seat.Length > 0)) c.Seed = new System.Random().Next(1, 100000);
            c.SeatScript = Text(args, "-botSeatScript", "").Trim().ToLowerInvariant();
            c.RecordHz = Mathf.Clamp(Float(args, "-botRecord", c.HasSeat ? 20f : 0f), 0f, 60f);
            c.People = Text(args, "-botPeople", "").Trim().ToLowerInvariant();
            if (c.People != "new" && c.People != "practised" && c.People != "mixed") c.People = "";
            c.PeopleFile = NextToGame(Text(args, "-botPeopleFile", ""));
            c.PilotRelief = Float(args, "-botPilotRelief", -1f);
            c.Gait = Array.IndexOf(args, "-botGait") >= 0;
            c.GaitFile = NextToGame(Text(args, "-botGaitFile", ""));
            c.Eyes = Array.IndexOf(args, "-botEyes") >= 0;
            c.Way = c.Eyes && Array.IndexOf(args, "-botWay") >= 0;
            c.WayPrebuild = c.Way && (c.Realtime || Array.IndexOf(args, "-botWayPrebuild") >= 0);
            c.EyesDump = Text(args, "-botEyesDump", "");
            c.PilotFrom = Int(args, "-botPilotFrom", -1);
            return c;
        }

        static string Text(string[] args, string name, string fallback)
        {
            int at = Array.IndexOf(args, name);
            return at >= 0 && at + 1 < args.Length ? args[at + 1] : fallback;
        }

        // A file named without a folder (a build handed to a teammate: "people_fit.txt" beside the game) is looked for in the
        // working folder, then beside the game's exe.
        static string NextToGame(string p)
        {
            if (string.IsNullOrEmpty(p) || Path.IsPathRooted(p) || File.Exists(p)) return p;
            try
            {
                string beside = Path.Combine(Path.GetDirectoryName(Application.dataPath) ?? "", p);
                return File.Exists(beside) ? beside : p;
            }
            catch (Exception) { return p; }
        }

        static int Int(string[] args, string name, int fallback) =>
            int.TryParse(Text(args, name, ""), NumberStyles.Integer, CultureInfo.InvariantCulture, out int v) ? v : fallback;

        static float Float(string[] args, string name, float fallback) =>
            float.TryParse(Text(args, name, ""), NumberStyles.Float, CultureInfo.InvariantCulture, out float v) ? v : fallback;

        public override string ToString() =>
            $"mode={Mode} matches={Matches} seed={Seed} teamSize={TeamSize} frame={(Realtime ? "realtime" : FrameRate.ToString())} " +
            $"miniGame={MiniGameSeconds}s maxMatch={MaxMatchSeconds}s stuck={StuckSeconds}s rescue={RescueSeconds}s " +
            $"sound={(Sound ? "on" : "off")} out={Out} tag={Tag} brain={Brain} pilot={Pilot} personas={Personas} memory={Memory} " +
            $"human={Human} mv={BotPlayLog.Num(Human.MoveLogHz)}" +
            (HasSeat || RecordHz > 0f ? $" seat={(HasSeat ? Seat : "none")} seatScript={(SeatScript.Length > 0 ? SeatScript : "none")} record={BotPlayLog.Num(RecordHz)}" : "") +
            (People.Length > 0 || PilotRelief >= 0f ? $" people={(People.Length > 0 ? People : "off")} peopleFile={(PeopleFile.Length > 0 ? PeopleFile : "none")} relief={BotPlayLog.Num(PilotRelief)}" : "") +
            (Gait ? $" gait=on gaitFile={(GaitFile.Length > 0 ? GaitFile : "none")}" : "") +
            (Eyes ? " eyes=on" : "") + (Way ? " way=on" : "") + (PilotFrom >= 0 ? " pilotFrom=" + PilotFrom : "");
    }

    // Which Stage 2b items are on (each one behind its own flag; all off plays exactly as the build that closed 2a), and
    // how often the mv line is written.
    public struct BotHuman
    {
        public bool Start, Look, Gang, Lane, Idle, Sync, LockDyke, Hops, Drums, Boats, Keys;
        public float MoveLogHz;
        public string Unknown;        // names in the list that are none of the above (echoed in brain_info)

        public bool Any => Start || Look || Gang || Lane || Idle || Sync || LockDyke || Hops || Drums || Boats || Keys;

        public static BotHuman Parse(string list, float moveLogHz)
        {
            var h = new BotHuman { MoveLogHz = moveLogHz, Unknown = "" };
            if (string.IsNullOrEmpty(list)) return h;
            foreach (var raw in list.Split(new[] { ',', '+', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string n = raw.Trim().ToLowerInvariant();
                switch (n)
                {
                    case "all":
                        h.Start = h.Look = h.Gang = h.Lane = h.Idle = h.Sync = h.LockDyke = h.Hops = h.Drums = h.Boats = h.Keys = true;
                        break;
                    case "none": break;
                    case "start": h.Start = true; break;
                    case "look": h.Look = true; break;
                    case "gang": h.Gang = true; break;
                    case "lane": h.Lane = true; break;
                    case "idle": h.Idle = true; break;
                    case "sync": h.Sync = true; break;
                    case "lockdyke": h.LockDyke = true; break;
                    case "hops": h.Hops = true; break;
                    case "drums": h.Drums = true; break;
                    case "boats": h.Boats = true; break;
                    case "keys": h.Keys = true; break;
                    default: h.Unknown = string.IsNullOrEmpty(h.Unknown) ? n : h.Unknown + "," + n; break;
                }
            }
            return h;
        }

        public override string ToString()
        {
            var on = new System.Collections.Generic.List<string>();
            if (Start) on.Add("start");
            if (Look) on.Add("look");
            if (Gang) on.Add("gang");
            if (Lane) on.Add("lane");
            if (Idle) on.Add("idle");
            if (Sync) on.Add("sync");
            if (LockDyke) on.Add("lockdyke");
            if (Hops) on.Add("hops");
            if (Drums) on.Add("drums");
            if (Boats) on.Add("boats");
            if (Keys) on.Add("keys");
            return on.Count == 0 ? "none" : string.Join(",", on);
        }
    }
}
