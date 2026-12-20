using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

namespace ChessFight.BotPlay
{
    // The bots' way of moving, taken from JY's play record (2026-12-14, human_ref/MOVE_FIT_SPEC.md): the numbers behind
    // -botGait (SmartBot.Gait.cs), "key = value" lines in a file (-botGaitFile, Tools/BotPlay/gait_fit.txt), so a sweep
    // needs no rebuild. Every part can be switched off by its number, to measure them one at a time:
    //   sprint = 1              A: the sprint key on plain travel while the stamina is above sprint_floor
    //   sprint_floor = .10      (it starts again above sprint_floor + sprint_back)
    //   dive = 1                B: travel dives on the plain stages, for practised bots (-botPeople practised; mixed by
    //                           skill: a start of at least practised_from times the practised start)
    //   rate.<stage> = 17.7     dives a minute aimed for on that stage (Plaza Canal Ramp WestLanding EastLanding Lock Dyke
    //                           Quay GateYard), times rate_scale; gap from one dive to the next at least gap_min s
    //   air_share = .65         of the dives, the share made in the air after a jump, air_delay s after it
    //   ground_len / air_len    m of floor and clear lane a dive's slide needs (from the ground / from a jump)
    //   dive_floor = .05        stamina below which it does not dive
    //   canal_clear / canal_horizon   no geyser up within that many m of the slide's line in that many s
    //   geyser_margin = 1       C: the canal's geyser test takes the people-fit's margin (P.Margin, kind geyser) as time,
    //   geyser_shift = 0        plus this (s; below 0 a bot goes through a window that is not quite open)
    //   canal_lead = .45        the warn lead of the travel dive's own geyser test
    //   before_social = 0       1: a due travel dive is tried before the social layer and the aimed dive
    // Round 2 (section 6):
    //   sprint_obstacles = 0    0: no sprint on the drums and boats, within sprint_quay m of the quay's edge, within
    //                           sprint_water m of a landing's water, within sprint_hold_gap m of a gate's or arm's waiting line,
    //                           past the lock's last gate (sprint_lock_exit = 1 sprints there) and, with sprint_east = 0, on
    //                           the east landing
    //   dive_exhausted = 0      1: a travel dive also when exhausted (the game has no stamina rule for a dive)
    // Round 3 (section 7), every number off by default:
    //   drum_meter = 0          n: with n others within drum_zone m of its ready spot a bot waits drum_hold m behind it,
    //                           cp2_gap m clear of the checkpoint (cp2_x, cp2_z), released nearest first
    //   drum_abort = 0          m: a timed-out run-up on the west landing that far short goes back instead of jumping
    //   west_landing_water = 0  >0: the west landing's own water margin for travel dives (9: none there, and no slide onto it)
    //   drum_space = 0          s: the go spacing on the west landing (in place of 1.2 s), kept even with a queue behind
    //   b2_lines = 0            1: beat 2 on JY's entry and corner (turn north at b2_corner_x + .7; no slide end west of
    //                           b2_corner_x south of z -13.5; plaza slides into the canal's mouth meet its geysers)
    //   sprint_back_canal = 0   >0: a NEW bot's canal walk sprints again at sprint_floor + this (the pool's rate)
    //   cross_jump = 0          1: crossings from a jump: run speed cross_run.dyke / .lock (+cross_stand from standing), the
    //                           jump cross_air_delay s before the dive point (dyke only at cross_jump_v m/s or more), the
    //                           lock's window at a lift of cross_lift m, crossing bots wait cross_wait.dyke / .lock m back
    //   tap_up = 1              the share of gait dives after which the bot taps to get up
    //   cross_hold_past = 1.5   m past a gate's plane a pending lock crossing still holds (Lock() moves on at -.45)
    //   cross_hold = 0          s: a crossing early at its jump or dive point stops that long at most, then goes or gives up
    // Round 4 (MOVE_FIT_SPEC section 8):
    //   drum_queue = 0          1: the drum hold point lies drum_hold m behind the ready spot, outside the counting circle;
    //                           the held go nearest first, one each drum_release_gap s, drum_slot m apart side by side
    //   drum_release_gap = .8   drum_slot = .9
    //   cross_clean = 0         1: no travel dive inside a committed crossing; a lock crossing past the plane ends, no give-up
    //   cross_dyke_zmin = -99   z under which no dyke crossing is committed (the lock-exit corner stops the slide at x 27.2)
    //   dive_game_cd = 0        1: the game's own dive cooldown after a get-up is kept; a press that starts no dive is logged
    //   tackle_credit = 1       1: bot_tackle is not written when the victim was in its own dive (the line only)
    //   soc_free = 0            1: the gait's dive rhythm leaves the social layer's aimed dives alone; no travel dive in a social act
    //   dive_mate_clear = 0     1: no travel dive with a teammate in its path
    // Round 4 fixes (MOVE_FIT_SPEC section 9 A; check_1215/verify_r4.md):
    //   dive_skill = 0          1: no gait dive press during the bot's own skill (the 첫 두걸음 dash eats the press)
    //   cross_tin = 1           the lock crossing's entry time: 0 round 3 (no lead), 1 round 4 (lead always), 2 lead only
    //                           when the pawn is still short of the zone
    //   cross_hold_lock = 1     0: the crossing hold never at the lock (the dyke only)
    //   dyke_wall = 0           1: a bot behind the dyke's north wall walks round its west end first; a committed arm run
    //                           with under .5 m of progress in 3 s gives up
    //   drum_fix = 0            1: a held bot that goes down leaves the queue (stood time reset); a held bot dives at no one
    //   hunt_close = 0          1: a hunt's close shove from .4 m (the follow stops at .45 m; .6 left them face to face)
    //   cross_dyke_arm0 = 0     1: cross_dyke_zmin gates only arm 0's commit
    //   soc_free = 2            a travel dive is blocked inside a social act only while the act's target is within 3.1 m
    //   cross_dyke_slide = 0    1: an arm-0 crossing is refused only when its predicted slide end lies inside the band (the
    //                           carry from the dive point; from south of cross_corner_z = 24.5 the corner stops it at
    //                           cross_corner_x = 27.22); use with cross_dyke_zmin -99
    //   revenge_keep = 0        s: a payback that went is kept open while no act is allowed (drums, gates, crossings), at
    //                           least 3 s ahead, up to this many s after the hit
    // Step 4, tackling (MOVE_FIT_SPEC sections 7 step 5 and 9 B; check_1215/diagnosis_landings.md B1), practised bots:
    //   tackle = 0              1: an aimed travel dive at a moving opponent close in front, on plain stages, taken with
    //                           probability tackle_p0 + tackle_p1 x Aggression, rolled once per victim each tackle_reroll s;
    //                           at most twice at one victim in 30 s; chains allowed (the gait's 1 s rhythm)
    //   tackle_p0 = .3  tackle_p1 = .7  tackle_reroll = 1.5  tackle_range = 2.6  tackle_cone = 60 (deg)  tackle_vmin = .5
    //   tackle_water = 0        m: no tackle at a victim that near a water edge (build 17; the tests before the roll, a turn
    //                           of up to .5 s to face the aim; smart_summary's gait_tackle_no counts)
    //   tackle_first = 0        1: the tackle test runs before Dodge and the social acts, not only inside GaitDive (build 17)
    // Section 10 (MOVE_FIT_SPEC; build 18): the brakes off, one group at a time; all 0 = build 17's play.
    //   cross_nodash = 0        1: no dash skill (dash_travel) on the east landing, the lock or the dyke, nor while a gate
    //                           or arm crossing is committed (a dash at the lock's mouth ran the crossing past its dive point)
    //   cross_giveup_run = 0    1: a lock crossing's dive that no longer fits hands the bot to the plain run through the
    //                           gate (it backs off only if the gate closes first) instead of stopping in the gate's path
    //   tackle_gate_m = 0       m: no tackle on the lock within that many m short of a gate's plane, nor at a victim there
    //   drum_held_nosocial = 0  1: a bot held in the drum queue starts no social act (Allowed false)
    //   gap_up = 0              1: the gap to the next travel dive counts from the moment the bot is up again after its
    //                           dive, not from the press (with gap_min .6: JY's up-gap is .63 s)
    //   landings = 0            1: travel dives on the west landing (farther than drum_zone + 1 m from its ready spot) and
    //                           on the east landing without the water margin: the slide's own floor tests decide
    //   tackle_rhythm = 0       1: a tackle waits only for the bot's last dive + 1 s and the game's own dive cooldown
    //   tackle_air = 0          1: a tackle may be pressed in the air (a jump's dive) within air_len
    //   tackle_stop = 0         m: >0 - the hazard and teammate tests reach only to the victim plus that, not the whole slide
    //   tackle_wait = 0         1: a bot only waiting on a plain stage may tackle, and waiting or standing victims count
    //   tackle_pile = 0         s: no tackle at a victim down or knocked down within that many s (no pile-ons)
    //   revenge_log = 0         1: soc_revenge_lost - a go roll that never started, with what held it back last
    //   travel_rhythm = 0       1: a travel dive waits only for the last dive + 1 s and the game's cooldown (build 19)
    //   tackle_bar_clear = -1   m: a tackle's clearance from the plaza's bars (below 0: plaza_slide_clear, as travel dives)
    //   grudge_aim = 0          1: a due travel dive is aimed at the grudge's target (revenge / rescue hunt, open revenge
    //                           roll) within 3.1 m and in front, logged under the act's reason; within 5 m travel dives
    //                           wait up to 1 s (build 20)
    //   gate_safe_dive = 0      m (build 21): on the lock no dive of any kind but the crossing dive whose start or slide
    //                           end is within m of a gate's plane, or whose slide crosses it, unless that gate stays up
    //                           gate_safe_s = 1.7 s (the slide and the time down); refused presses log gait_gate_nodive
    //   cross_block = 0         1 (build 21): while a crossing or a go is pending, no tackle, grudge dive, social act or
    //                           aimed dive (Social() and Dive() are not asked)
    //   cross_close_m = 0       m (build 21): a lock crossing dive is committed only within m of its dive point and
    //                           cross_close_lat = 1 m of its line across; farther out the bot walks up to the waiting point
    //   cross_giveup_run = 1    build 19: also - a give-up within 1.4 m of a gate's plane clears its swing first (on, or
    //                           back out), and no next-gate commit while a crossing is pending or in another gate's swing
    //   dyke_wall = 2           as 1, and a bot pinned 2 s between pillars 2 and 3 behind the wall jumps south over it,
    //                           then steps north into the water if that fails
    // Section 11 (2026-12-16, MOVE_FIT_SPEC.md section 11; every number off by default):
    //   fix_pile = 0            1: tackle_pile counts a knock-down only (a down spell its own dive did not begin)
    //   gate_pre = 0            1: the gate test runs in every press path before anything is booked (Dive(), the social
    //                           dives, the in-air travel press with the jump's slide length); GaitGateGuard stays as a check
    //   grudge_filter = 0       1: a grudge dive takes the tackle's victim tests (2 in 30 s, the pile, the stages + the dyke
    //                           with the full-slide hazard test, west and east, tackle_water, tackle_gate_m)
    //   tackle_fallback = 0     1: the tackle tries its victims nearest first and falls back to the next on a refusal
    //   revenge_newest = 0      1: a roll that says no clears revengeOn (a revenge starts only on the newest roll)
    //   cross_next_check = 0    1: a lock crossing dive tests the next gate at the press over cross_slide_p99 = 4.25 m of
    //                           slide and gate_safe_s of get-up
    //   giveup_side = 0         1: a give-up goes on if the bot is past the plane, else on only if the gate stays up for the
    //                           whole walk at its own speed, else back
    //   gate_safe_time = 0      1: gate_safe_dive tests a gate only at the times the slide (gate_slide_v = 5 m/s) and the
    //                           get-up spend within gate_safe_dive m of its plane
    //   getup_wait = 0          1: after a get-up from its own dive the next travel dive waits a time drawn from JY's
    //                           get-up-to-press times (jy_seat, 87 cycles) and the game's cooldown, not the last dive + 1 s
    //   ready_nodive = 0        m: no aimed dive of any kind at a bot waiting on the west landing within m of READY
    //   west_ready_m = 0        m: >0 - the west landing's travel dives keep only this far from READY (landings; else
    //                           drum_zone + 1)
    //   pile_any = 0            s: no aimed dive of any kind at a victim another pawn dove at in the last s, or who is down
    // Build 23 (section 11, after build 22's arms):
    //   gate_pre = 2            as 1, and no aimed dive while its own hands hold on or its skill runs (the game turns
    //                           the press into a throw or clears it: build 22's aimed dive lines with no dive)
    //   victim_cross = 0        m: no aimed dive of any kind at a bot in a crossing (a dive crossing pending, a gate or arm
    //                           go) or on the Lock within m short of a gate's plane or in its swing (r7_s3: tackles at bots
    //                           committed to gate 0 left them down under it)
    //   gate_away = 0           1: gate_safe_time leaves out a gate the slide moves away from (the bot is beside it
    //                           whether it dives or not - the test held the dives that take it away from a gate going down)
    //   getup_wait = 2          as 1, and the jump of an in-air travel dive may come air_delay before the game's cooldown
    //                           ends (its press comes after it); while the cooldown runs the travel dive goes from a jump
    //   cross = 0               1: a practised bot crosses an arm's window or a gate's opening by a dive when it fits: from
    //                           cross_min to cross_look m before the band, a run (at least cross_run m/s) to cross_at.dyke /
    //                           cross_at.lock m before it, the dive's carry carry.<dyke|lock>.1-4 (m after .3 .6 1 1.5 s, then
    //                           cross_after m/s), clear until cross_past m beyond, the slide cross_room m short of the next
    //                           one; checked again at the dive point with cross_recheck times the margin
    //   min_speed goal_dot opp_radius lane retry plaza_bar_reach plaza_slide_clear landing_water quay_edge yard_in
    //   lock_line dyke_line     the tests' numbers (DiveHop's own values by default); smart_summary's gait_no counts
    //                           why a due dive did not go
    public sealed class BotGait
    {
        public static readonly string[] Stages = { "plaza", "canal", "ramp", "westlanding", "eastlanding", "lock", "dyke", "quay", "gateyard" };

        readonly Dictionary<string, float> v = new Dictionary<string, float>
        {
            { "sprint", 1f }, { "sprint_floor", .10f }, { "sprint_back", .10f },
            { "dive", 1f }, { "practised_from", .5f }, { "rate_scale", 1f }, { "gap_min", 1.0f },
            { "air_share", .65f }, { "air_delay", .25f }, { "ground_len", 3.4f }, { "air_len", 4.5f }, { "dive_floor", .05f },
            { "canal_clear", 4.5f }, { "canal_horizon", 1.6f },
            { "geyser_margin", 1f }, { "geyser_shift", 0f }, { "canal_lead", .45f }, { "before_social", 0f },
            // round 2 (section 6): the sprint's scope, the dive at any stamina, the crossing by a dive
            { "sprint_obstacles", 0f }, { "sprint_quay", 3f }, { "sprint_water", 3f }, { "sprint_hold_gap", 3f }, { "dive_exhausted", 0f },
            { "sprint_lock_exit", 0f }, { "sprint_east", 1f },
            // round 3 step 1 (section 7): the drum queue; 0 = off
            { "drum_meter", 0f }, { "drum_zone", 2.5f }, { "drum_hold", 2.5f }, { "cp2_x", -30f }, { "cp2_z", 3.5f }, { "cp2_gap", 1f },
            { "drum_abort", 0f }, { "west_landing_water", 0f }, { "drum_space", 0f },
            // round 3 step 2: beat 2's lines (every bot) and the NEW canal walk's sprint band; 0 = off
            { "b2_lines", 0f }, { "b2_corner_x", -30.3f }, { "sprint_back_canal", 0f },
            // round 3 steps 3-4: crossings from a jump (practised); the get-up tap (1 = always, as before)
            { "cross_jump", 0f }, { "cross_run.dyke", 3.5f }, { "cross_run.lock", 2.5f }, { "cross_stand", .13f }, { "cross_air_delay", .18f },
            { "cross_jump_v", 2.5f }, { "cross_lift", 2.0f }, { "cross_wait.dyke", 2.4f }, { "cross_wait.lock", .9f }, { "cross_hold_past", 1.5f }, { "cross_hold", 0f }, { "tap_up", 1f },
            { "drum_queue", 0f }, { "drum_release_gap", .8f }, { "drum_slot", .9f }, { "cross_clean", 0f }, { "cross_dyke_zmin", -99f },
            { "dive_game_cd", 0f }, { "tackle_credit", 1f }, { "soc_free", 0f }, { "dive_mate_clear", 0f },
            { "dive_skill", 0f }, { "cross_tin", 1f }, { "cross_hold_lock", 1f }, { "dyke_wall", 0f }, { "drum_fix", 0f }, { "hunt_close", 0f },
            { "cross_dyke_arm0", 0f }, { "revenge_keep", 0f }, { "cross_dyke_slide", 0f }, { "cross_corner_z", 24.5f }, { "cross_corner_x", 27.22f },
            { "tackle", 0f }, { "tackle_p0", .3f }, { "tackle_p1", .7f }, { "tackle_reroll", 1.5f }, { "tackle_range", 2.6f },
            { "tackle_cone", 60f }, { "tackle_vmin", .5f }, { "tackle_water", 0f }, { "tackle_first", 0f },
            // (section 10, build 18)
            { "cross_nodash", 0f }, { "cross_giveup_run", 0f }, { "tackle_gate_m", 0f }, { "drum_held_nosocial", 0f },
            { "gap_up", 0f }, { "landings", 0f }, { "tackle_rhythm", 0f }, { "tackle_air", 0f }, { "tackle_stop", 0f },
            { "tackle_wait", 0f }, { "tackle_pile", 0f }, { "revenge_log", 0f }, { "travel_rhythm", 0f }, { "tackle_bar_clear", -1f }, { "grudge_aim", 0f },
            { "gate_safe_dive", 0f }, { "gate_safe_s", 1.7f }, { "cross_block", 0f }, { "cross_close_m", 0f }, { "cross_close_lat", 1f },
            { "fix_pile", 0f }, { "gate_pre", 0f }, { "grudge_filter", 0f }, { "tackle_fallback", 0f }, { "revenge_newest", 0f },
            { "cross_next_check", 0f }, { "cross_slide_p99", 4.25f }, { "giveup_side", 0f }, { "gate_safe_time", 0f }, { "gate_slide_v", 5f },
            { "getup_wait", 0f }, { "ready_nodive", 0f }, { "west_ready_m", 0f }, { "pile_any", 0f }, { "victim_cross", 0f }, { "gate_away", 0f },
            { "cross", 0f }, { "cross_min", .3f }, { "cross_look", 6f }, { "cross_at.dyke", 1.0f }, { "cross_at.lock", 1.2f },
            { "cross_run", 2.5f }, { "cross_past", .3f }, { "cross_after", 2.5f }, { "cross_room", .5f }, { "cross_recheck", .5f },
            { "carry.dyke.1", 2.0f }, { "carry.dyke.2", 3.6f }, { "carry.dyke.3", 4.9f }, { "carry.dyke.4", 6.2f },
            { "carry.lock.1", 1.35f }, { "carry.lock.2", 2.0f }, { "carry.lock.3", 2.8f }, { "carry.lock.4", 4.5f },
            // the tests' numbers (DiveHop's own values by default)
            { "min_speed", 2.3f }, { "goal_dot", .8f }, { "opp_radius", 1.2f }, { "lane", 1f }, { "retry", .25f },
            { "plaza_bar_reach", 3.5f }, { "plaza_slide_clear", 1.5f }, { "landing_water", 3f }, { "quay_edge", 3f },
            { "yard_in", 1.5f }, { "lock_line", 1.7f }, { "dyke_line", .95f },
            // JY's travel dives a minute by stage (MOVE_FIT_SPEC.md section 1)
            { "rate.plaza", 17.7f }, { "rate.canal", 15.9f }, { "rate.ramp", 23.8f }, { "rate.westlanding", 14.9f },
            { "rate.eastlanding", 18.7f }, { "rate.lock", 25.9f }, { "rate.dyke", 19.1f }, { "rate.quay", 5.4f }, { "rate.gateyard", 12.5f },
        };

        public string Source = "built-in";
        public readonly List<string> Unknown = new List<string>();

        public float this[string key] => v.TryGetValue(key, out float x) ? x : 0f;
        public bool Sprint => this["sprint"] > 0f;
        public bool Dive => this["dive"] > 0f;
        public bool GeyserMargin => this["geyser_margin"] > 0f;

        // Dives a minute aimed for on a stage (0: none there).
        public float Rate(GardenStage stage)
        {
            switch (stage)
            {
                case GardenStage.Plaza: return this["rate.plaza"] * this["rate_scale"];
                case GardenStage.Canal: return this["rate.canal"] * this["rate_scale"];
                case GardenStage.Ramp: return this["rate.ramp"] * this["rate_scale"];
                case GardenStage.WestLanding: return this["rate.westlanding"] * this["rate_scale"];
                case GardenStage.EastLanding: return this["rate.eastlanding"] * this["rate_scale"];
                case GardenStage.Lock: return this["rate.lock"] * this["rate_scale"];
                case GardenStage.Dyke: return this["rate.dyke"] * this["rate_scale"];
                case GardenStage.Quay: return this["rate.quay"] * this["rate_scale"];
                case GardenStage.GateYard: return this["rate.gateyard"] * this["rate_scale"];
                default: return 0f;
            }
        }

        public static BotGait Load(string path)
        {
            var b = new BotGait();
            if (string.IsNullOrEmpty(path)) return b;
            if (!File.Exists(path)) { b.Source = "missing:" + path; Debug.LogWarning("[BotPlay] -botGaitFile not found: " + path); return b; }
            return Parse(b, File.ReadAllLines(path), path);
        }

        // R1124: the same numbers from a text - the host's copy of gait_fit.txt (Resources/BotPlay, PawnRushBotRunner.Host.cs).
        public static BotGait FromText(string text, string source) => Parse(new BotGait(), (text ?? "").Split('\n'), source);

        static BotGait Parse(BotGait b, string[] rawLines, string source)
        {
            b.Source = source;
            foreach (string raw in rawLines)
            {
                string line = raw;
                int hash = line.IndexOf('#');
                if (hash >= 0) line = line.Substring(0, hash);
                int eq = line.IndexOf('=');
                if (eq < 0) continue;
                string key = line.Substring(0, eq).Trim().ToLowerInvariant();
                if (key.Length == 0) continue;
                if (!b.v.ContainsKey(key) || !float.TryParse(line.Substring(eq + 1).Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float x))
                { b.Unknown.Add(key); continue; }
                b.v[key] = x;
            }
            return b;
        }

        public string Text()
        {
            var sb = new StringBuilder();
            foreach (var kv in v) sb.Append(sb.Length > 0 ? " " : "").Append(kv.Key).Append('=').Append(BotPlayLog.Num(kv.Value));
            if (Unknown.Count > 0) sb.Append(" unknown=").Append(string.Join(",", Unknown));
            return sb.ToString();
        }
    }
}
