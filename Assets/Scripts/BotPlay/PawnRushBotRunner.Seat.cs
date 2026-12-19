using System.Collections.Generic;
using System.Text;
using ChessFight.Game;
using ChessFight.Gameplay;
using ChessFight.Network;
using ChessFight.PawnRush;
using ChessFight.RagdollLab;
using UnityEngine;
using PawnState = ChessFight.RagdollLab.PawnState;

namespace ChessFight.BotPlay
{
    // A person among the bots, and the record of how every pawn plays (2026-12-14; RigWork/ai-bot-test/human_ref/
    // RECORD_FORMAT.md is the format's description, and a game-side recorder for team tests must write the same names).
    //
    // -botSeat W1: that seat's pawn takes the keyboard and mouse (SeatPlayer: the game's own keys against the orbit
    // camera), the camera follows it, and the HUD the bot files can reach is bound to it as SteamPawnRushLink binds the
    // host's own pawn (the stamina bar, the skill HUD's viewer, the mission stations' and mini-games' local pawn, the
    // crown finish's "self"). Its falls and checkpoints are the runner's, as for a bot; no rescue teleport, no promotion
    // card picked for it. The bots see it through a SmartBot stand-in (SmartBot.Seat.cs).
    //
    // -botRecord <Hz> (20 by default with a seat): one "rec" line that often with every pawn's motion, input and state and
    // the garden's obstacles, a "beat_name" line the first time a beat is met, "fx" lines for the game's skill moments,
    // all in the match's own log on the same clock as its other lines (seats only, never a name).
    public sealed partial class PawnRushBotRunner
    {
        public const int RecordVersion = 1;
        const string CorridorBeat = "구간 사이 복도";   // as SectionPlaytest's per-beat CSV names a corridor

        SeatPlayer seatPlayer;
        MatchStaminaBar staminaBar;
        float nextRecord, nextRecordFlush;
        readonly Dictionary<string, int> beatIds = new Dictionary<string, int>();
        readonly StringBuilder rec = new StringBuilder(4096);

        bool Recording => config != null && config.RecordHz > 0f && log != null && racing && !ending;

        // The person's input, made the first time a seat is set up (the first match is set up from the scene load, before
        // Start).
        SeatPlayer Seat()
        {
            if (seatPlayer == null) seatPlayer = new SeatPlayer(config.SeatScript, config.Seed);
            return seatPlayer;
        }

        Bot SeatBot()
        {
            foreach (var b in bots) if (b.IsSeat) return b;
            return null;
        }

        // ------------------------------------------------------------------ the seat

        // What SteamPawnRushLink.Spawn does for the host's own pawn (the HUD's "local" pawn), from the bot files.
        void BindSeat(OrbitCamera orbit)
        {
            var b = SeatBot();
            if (b == null) return;
            Seat().Orbit = orbit;
            MissionStation.LocalTeam = b.Team;
            MiniGameBase.LocalDriver = b.Driver;
            if (PawnRushCourseSkills.Current != null) PawnRushCourseSkills.Current.Local = b.Pawn;
            if (staminaBar == null) staminaBar = gameObject.AddComponent<MatchStaminaBar>();
            staminaBar.enabled = false;   // on once the race goes (as the link: R514)
            staminaBar.Follow(b.Driver);
            var pawn = b.Pawn;
            staminaBar.Piece = () => pawn != null ? pawn.Piece : PieceKind.Pawn;
        }

        void UnbindSeat()
        {
            if (!config.HasSeat) return;
            if (staminaBar != null) staminaBar.enabled = false;
            MiniGameBase.LocalDriver = null;
            MissionStation.LocalTeam = Teams.White;
        }

        // The person's input this frame (or the script's, through the same path).
        PawnInput SeatInput(Bot b, Vector3 target, float clock, float dt)
        {
            b.Smart?.Observe(b.Pawn, clock, dt);
            if (staminaBar != null && !staminaBar.enabled) staminaBar.enabled = true;
            var course = PawnRushCourseSkills.Current;
            if (course != null && course.Local != b.Pawn) course.Local = b.Pawn;
            if (seatPlayer == null) return default;
            var script = seatPlayer.Script;
            if (script != null)
            {
                script.Now = clock;
                script.Target = target;
                script.Hips = b.Pawn.Hips.position;
                script.Grounded = b.Pawn.Grounded;
                var orbit = seatPlayer.Orbit;
                script.CamForward = orbit != null ? orbit.FlatForward : Vector3.forward;
                script.CamRight = orbit != null ? orbit.FlatRight : Vector3.right;
                script.Opponent = script.Hips + Vector3.forward * 99f;
                float best = float.MaxValue;
                foreach (var o in bots)
                {
                    if (o == b || o.Team == b.Team || o.Pawn == null || o.Pawn.State != PawnState.Active) continue;
                    float d = (o.Pawn.Hips.position - script.Hips).sqrMagnitude;
                    if (d < best) { best = d; script.Opponent = o.Pawn.Hips.position; }
                }
            }
            return seatPlayer.Read();
        }

        // The input given to a pawn this frame: kept for the record, its presses counted.
        static void NoteInput(Bot b, PawnInput input)
        {
            b.LastInput = input;
            Count(b, 0, input.jump);
            Count(b, 1, input.shove);
            Count(b, 2, input.skill);
            Count(b, 3, input.ability);
            Count(b, 4, input.ability2);
            Count(b, 5, input.ability3);
            Count(b, 6, input.emote != 0);
        }

        static void Count(Bot b, int i, bool pressed)
        {
            if (!pressed) return;
            b.Presses[i]++;
            b.PressTotals[i]++;
        }

        static string PressText(int[] n) => "[" + string.Join(",", n) + "]";

        // ------------------------------------------------------------------ the record

        void RaceStartSeatAndRecord()
        {
            beatIds.Clear();
            nextRecord = 0f;
            nextRecordFlush = 0f;
            foreach (var b in bots)
            {
                System.Array.Clear(b.Presses, 0, b.Presses.Length);
                System.Array.Clear(b.PressTotals, 0, b.PressTotals.Length);
            }
            if (config.RecordHz <= 0f || log == null) return;
            var seats = new List<string>();
            var humans = new List<string>();
            foreach (var b in bots)
            {
                seats.Add(b.Name);
                if (b.IsSeat) humans.Add(b.Name);
            }
            var g = world != null ? world.Garden : null;
            log.Line("rec_info", 0f).I("version", RecordVersion).F("hz", config.RecordHz, "0.##").Strings("seats", seats).Strings("humans", humans)
               .Strings("cols", new[] { "x", "y", "z", "vx", "vy", "vz", "yaw", "mx", "mz", "ay", "ap", "held", "pr", "st", "fl", "sta", "sec", "beat", "gs", "pc" })
               .Strings("pr", new[] { "jump", "shove", "skill", "ability", "ability2", "ability3", "emote" })
               .Strings("held", new[] { "sprint", "grab", "shove_held", "interact", "skill_held", "support_held" })
               .Strings("fl", new[] { "grounded", "diving", "held", "grabbing", "sprinting", "exhausted", "climbing", "floating", "outer_flying", "waiting", "respawning" })
               .Strings("st", new[] { "Active", "Ragdoll", "GettingUp" })
               .Strings("gs", System.Enum.GetNames(typeof(GardenStage)))
               .Strings("pc", System.Enum.GetNames(typeof(PieceKind)))
               .Strings("cam", new[] { "cx", "cy", "cz", "cyaw", "cpitch", "fov", "kx", "ky", "blocked" })
               .I("garden_idx", g != null ? g.Index : -1)
               .V("garden_pos", g != null ? g.Frame.position : Vector3.zero)
               .Raw("garden_rot", g != null ? Quat(g.Frame.rotation) : "null")
               .S("boat_lanes", g != null ? g.LanesText() : "-")
               .I("bars", g != null ? g.Bars.Count : 0).I("drums", g != null ? g.Drums.Length : 0).I("gates", g != null ? g.Gates.Count : 0)
               .I("robots", g != null ? g.Robots.Count : 0).I("geysers", g != null ? g.Geysers.Count : 0).I("boats", g != null ? g.Boats.Count : 0)
               .Raw("oc0", Dbl(ObstacleClock.Now)).End();
            log.Flush();
        }

        void Record(float clock)
        {
            if (!Recording || clock < nextRecord) return;
            // (on a fixed grid of 1/hz from the race start, so a real-time frame rate does not round the rate down; a long
            // frame skips to now instead of writing a burst)
            float step = 1f / config.RecordHz;
            nextRecord += step;
            if (nextRecord < clock) nextRecord = clock + step;
            double oc = ObstacleClock.Now;
            // new beats first (their own line), so a reader meets every beat id before it is used
            var beatOf = new int[bots.Count];
            for (int i = 0; i < bots.Count; i++) beatOf[i] = BeatId(bots[i], clock);
            rec.Clear();
            rec.Append('[');
            for (int i = 0; i < bots.Count; i++)
            {
                if (i > 0) rec.Append(',');
                Row(bots[i], beatOf[i]);
            }
            rec.Append(']');
            log.Line("rec", clock).Raw("oc", Dbl(oc)).Raw("p", rec.ToString());
            var seat = SeatBot();
            if (seat != null && seatPlayer != null) log.Raw("cam", CamRow());
            if (world != null && world.Garden != null) log.Raw("o", Obstacles(world.Garden, oc));
            log.End();
            if (Time.unscaledTime >= nextRecordFlush) { nextRecordFlush = Time.unscaledTime + 1f; log.Flush(); }
        }

        int BeatId(Bot b, float clock)
        {
            if (b.Pawn == null || b.Driver == null || b.Driver.FollowTarget == null) return -1;
            var p = b.Driver.FollowTarget.position;
            var section = round.SectionAt(p, out string beat);
            string key = section != null ? section.DisplayName + " / " + beat : round.InCorridor(p) ? CorridorBeat : null;
            if (key == null) return -1;
            if (beatIds.TryGetValue(key, out int id)) return id;
            id = beatIds.Count;
            beatIds[key] = id;
            log.Line("beat_name", clock).I("id", id).S("name", key).I("idx", SectionOf(section)).End();
            return id;
        }

        void Row(Bot b, int beat)
        {
            var pawn = b.Pawn;
            if (pawn == null || pawn.Hips == null) { rec.Append("null"); return; }
            Vector3 p = pawn.Hips.position, v = pawn.Hips.linearVelocity;
            var input = b.LastInput;
            int held = (input.sprint ? 1 : 0) | (input.grab ? 2 : 0) | (input.shoveHeld ? 4 : 0) | (input.interact ? 8 : 0)
                     | (input.skillHeld ? 16 : 0) | (input.supportHeld ? 32 : 0);
            int fl = (pawn.Grounded ? 1 : 0) | (pawn.Diving ? 2 : 0) | (pawn.BeingHeld ? 4 : 0) | (pawn.Grabbing ? 8 : 0)
                   | (pawn.Sprinting ? 16 : 0) | (pawn.Exhausted ? 32 : 0) | (pawn.Climbing ? 64 : 0) | (pawn.Floating ? 128 : 0)
                   | (pawn.OuterFlying ? 256 : 0) | (b.Waiting && !b.IsSeat ? 512 : 0) | (b.RespawnTime >= 0f ? 1024 : 0);
            rec.Append('[');
            N(p.x).Append(','); N(p.y).Append(','); N(p.z).Append(',');
            N(v.x).Append(','); N(v.y).Append(','); N(v.z).Append(',');
            N(Yaw(pawn.Facing)).Append(',');
            N(input.move.x).Append(','); N(input.move.z).Append(',');
            if (input.aim.sqrMagnitude > 1e-6f) { N(Yaw(input.aim)).Append(','); N(Pitch(input.aim)).Append(','); }
            else rec.Append("null,null,");
            rec.Append(held).Append(",[");
            for (int k = 0; k < b.Presses.Length; k++)
            {
                if (k > 0) rec.Append(',');
                rec.Append(b.Presses[k]);
                b.Presses[k] = 0;
            }
            rec.Append("],").Append((int)pawn.State).Append(',').Append(fl).Append(',');
            N(pawn.Stamina).Append(',').Append(b.Section).Append(',').Append(beat).Append(',')
               .Append(b.Smart != null ? (int)b.Smart.Stage : -1).Append(',').Append((int)pawn.Piece).Append(']');
        }

        // The seat's view: the camera that draws the screen (where it is, which way it looks, its field of view) and the
        // raw keys in the camera's frame (kx right, ky forward), and whether the game held the keys back this frame.
        string CamRow()
        {
            var cam = Camera.main;
            var orbit = seatPlayer.Orbit;
            Transform t = cam != null ? cam.transform : orbit != null ? orbit.transform : null;
            var sb = new StringBuilder(96);
            sb.Append('[');
            if (t != null)
            {
                var f = orbit != null ? orbit.AimForward : t.forward;
                sb.Append(BotPlayLog.Num(t.position.x)).Append(',').Append(BotPlayLog.Num(t.position.y)).Append(',').Append(BotPlayLog.Num(t.position.z)).Append(',')
                  .Append(BotPlayLog.Num(Yaw(f))).Append(',').Append(BotPlayLog.Num(Pitch(f))).Append(',')
                  .Append(BotPlayLog.Num(cam != null ? cam.fieldOfView : 0f)).Append(',');
            }
            else sb.Append("null,null,null,null,null,null,");
            var k = seatPlayer.Intent.Move;
            sb.Append(BotPlayLog.Num(k.x)).Append(',').Append(BotPlayLog.Num(k.y)).Append(',').Append(seatPlayer.Blocked ? 1 : 0).Append(']');
            return sb.ToString();
        }

        // The garden's moving parts at this obstacle-clock time, in the garden's frame (GardenModel): each spin bar's first
        // arm (yaw, degrees), each drum's top (y), each sluice gate's lift (m), each robot arm's hand low over the dyke
        // (1/0), each geyser up or about to be (1/0), each boat's x along its lane, and whether the stragglers' relief is on.
        static string Obstacles(GardenModel g, double t)
        {
            var sb = new StringBuilder(256);
            sb.Append("{\"bar\":[");
            for (int i = 0; i < g.Bars.Count; i++) { if (i > 0) sb.Append(','); sb.Append(BotPlayLog.Num(Yaw(g.Bars[i].ArmDir(0, t)))); }
            sb.Append("],\"drum\":[");
            for (int i = 0; i < g.Drums.Length; i++) { if (i > 0) sb.Append(','); sb.Append(g.Drums[i] != null ? BotPlayLog.Num(g.Drums[i].Top(g, t)) : "null"); }
            sb.Append("],\"gate\":[");
            for (int i = 0; i < g.Gates.Count; i++) { if (i > 0) sb.Append(','); sb.Append(BotPlayLog.Num(g.Gates[i].Lift(t))); }
            sb.Append("],\"rob\":[");
            for (int i = 0; i < g.Robots.Count; i++) { if (i > 0) sb.Append(','); sb.Append(g.Robots[i].Danger(t, 0f) ? 1 : 0); }
            sb.Append("],\"gey\":[");
            for (int i = 0; i < g.Geysers.Count; i++) { if (i > 0) sb.Append(','); sb.Append(g.Geysers[i].Up(t, 0f) ? 1 : 0); }
            sb.Append("],\"boat\":[");
            for (int i = 0; i < g.Boats.Count; i++) { if (i > 0) sb.Append(','); sb.Append(BotPlayLog.Num(g.Boats[i].XAt(t))); }
            sb.Append("],\"relief\":").Append(g.Relief ? 1 : 0).Append('}');
            return sb.ToString();
        }

        // The game's skill moments (dives, grabs, piece skills, emotes) with seats, for the record.
        void OnSkillFx(SkillFxEvent e)
        {
            if (!Recording) return;
            log.Line("fx", RaceClock).S("kind", e.kind.ToString()).S("by", e.by != null ? e.by.DisplayName : null)
               .S("on", e.target != null ? e.target.DisplayName : null).V("at", e.at).End();
        }

        // Closing the window (Alt+F4) mid-match: what is written stays (a "quit" line, the file flushed and closed).
        void OnApplicationQuit()
        {
            if (log == null) return;
            log.Line("quit", RaceClock).B("racing", racing).End();
            log.Dispose();
            log = null;
        }

        int SectionOf(PawnRushSection section)
        {
            for (int i = 0; section != null && i < round.Sections.Count; i++) if (round.Sections[i] == section) return i;
            return -1;
        }

        StringBuilder N(float v) => rec.Append(BotPlayLog.Num(v));

        static float Yaw(Vector3 d) => Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;

        static float Pitch(Vector3 d) => Mathf.Asin(Mathf.Clamp(d.normalized.y, -1f, 1f)) * Mathf.Rad2Deg;

        static string Dbl(double v) => v.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);

        static string Quat(Quaternion q) =>
            $"[{q.x.ToString("0.#####", System.Globalization.CultureInfo.InvariantCulture)},{q.y.ToString("0.#####", System.Globalization.CultureInfo.InvariantCulture)}," +
            $"{q.z.ToString("0.#####", System.Globalization.CultureInfo.InvariantCulture)},{q.w.ToString("0.#####", System.Globalization.CultureInfo.InvariantCulture)}]";
    }
}
