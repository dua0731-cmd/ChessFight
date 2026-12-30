using System;
using System.Collections.Generic;
using System.Text;
using ChessFight.Game;
using ChessFight.Gameplay;
using ChessFight.Network;
using ChessFight.PawnRush;
using UnityEngine;

namespace ChessFight.RagdollLab.Net
{
    /// <summary>
    /// The match play log (2026-12-05, JY: how much the skills and the emotes are really used in a match, and what they
    /// make happen - in numbers, for the next team test and the bot tests). One line per moment in Player.log, each
    /// "[PRLOG] ev=event t=seconds-from-the-go" (one decimal) and then key=value pairs: start, go, player, slot, cast,
    /// cast_end, hit, cc, down, fall, respawn, warp, grab, throw, escape, release, emote, emote_end, promote, fail, gap
    /// (every GapEvery seconds), end, and at the end one summary line per person and one skill line per person and skill.
    /// Tools/playlog_summary.py (in the work folder) reads several Player.logs and prints the tables.
    ///
    /// Format 2 (12-05, with the bot side's logs): people only by seat, never by name - a line about a person carries
    /// team=W|B and seat=W1..W6 / B1..B6 (SeatOf); a line about two carries seat = the one who did it (caster, attacker,
    /// holder, the one who broke free, last toucher) and target = the one it was done to, plus skill= right after them
    /// when a skill is in it. The person a moment happened to is target if there is one, else seat. A line about the
    /// whole match (start, go, gap, role, clock, end) carries team=- seat=-. Other features write lines of the same
    /// form with External.
    ///
    /// It only watches: it reads the pawns' public state after they stepped (DefaultExecutionOrder 1000) and hears the
    /// moments they raise (SkillFx, SkillHitTaken, the course's fall rules); nothing in the game reads it, nothing is sent
    /// (RagdollNetProtocol unchanged). It writes on the PC that simulates the pawns - offline that PC, online the host
    /// (a client's pawns are all network puppets: it writes only start, go, the players and end there). A new host after
    /// a migration starts writing from its takeover; the old one closes what it had open at its hand-over (Unwatch).
    ///
    /// Off with the fun test's switch off (12-05 review: as origin/main, no [PRLOG] lines in a player's Player.log or a
    /// teammate's Console) - and ON with it on, this branch's default (see the 12-05 merge below): a build made from this
    /// branch writes [PRLOG] lines unless started with -noPlayLog or -funTest off. Other ways on: start the game with
    /// -playLog (a test build, R1183); in the editor ChessFight > Pawn Rush > Play Log [PRLOG] (this editor session); in code
    /// PawnRushPlayLog.TurnOn(). -noPlayLog wins over all of them. Enabled = false stops it at once.
    /// Nothing is allocated per step except on a moment it writes.
    ///
    /// 12-05 merge (Pawn Rush's first fun test, 폰러쉬-스킬-재미_12-05): the log is a part of the test - on with its switch
    /// (PawnRushFunTest.On, the branch's default; -noPlayLog still keeps it off) - and writes the test's measures (종합안
    /// 2절, 초안 9-2절): the hit's race rank (rank=) and same-target run (rep=), "lost" (what one enemy's doing cost a piece:
    /// seconds, metres, a fall), the fall's src=solo|brawl|skill and a skill's reach (dist=), "incoming" (who a 핀! or 행차
    /// prep was aimed at), "pin" (the rubber pin's stages), and the other parts' own lines (External: the tease loop's
    /// blame/tease/reply/revenge, the knight's, the promotion count's, the queen's and rook's, the passives').
    /// </summary>
    [DefaultExecutionOrder(1000)]   // after the pawns (-50) and the round's own scripts
    public sealed partial class PawnRushPlayLog : MonoBehaviour
    {
        // ------------------------------------------------------------------ knobs

        /// <summary>Writes the log (off as the game starts, as origin/main writes none; Boot turns it on while the fun test's
        /// switch is on, this branch's default). Read every step: false stops it at once. Set true before the first scene
        /// has loaded, or call TurnOn() later.</summary>
        public static bool Enabled = false;
        /// <summary>Starting the game with this argument turns the log on (a team test, a bot run).</summary>
        public const string OnArgument = "-playLog";
        /// <summary>Starting the game with this argument keeps the log off, whatever else asks for it (no object is made).</summary>
        public const string OffArgument = "-noPlayLog";
        public const string Tag = "[PRLOG]";
        /// <summary>The lines' form (the start line's v=): 1 = "[PRLOG] event t=0.00 who=name ..." (12-05 first cut);
        /// 2 = "[PRLOG] ev=event t=0.0 team=W seat=W1 [target=B2] ...", no names.</summary>
        public const int Version = 2;
        /// <summary>Seconds between two "gap" lines (the leaders' and each team's spread).</summary>
        public static float GapEvery = 2f;
        /// <summary>Seconds between two measures of where everyone is along the course.</summary>
        public static float SampleEvery = 0.5f;
        /// <summary>A fall counts as caused by another player who grabbed, dived into or hit it within this many seconds.</summary>
        public static float TouchWindow = 3f;
        /// <summary>A hit with no skill under way is the caster's if it cast within this many seconds.</summary>
        public static float HitWindow = 0.5f;
        /// <summary>A pawn's hips moving farther than this in one step was moved (a respawn, a warp), not walked.</summary>
        public static float TeleportJump = 3f;
        /// <summary>The fall rules firing this close together for one pawn are one fall (as PawnRushMatchLog).</summary>
        public static float SameFall = 1.5f;
        /// <summary>A fall with no respawn after this many seconds is forgotten.</summary>
        public static float FallForget = 10f;
        /// <summary>A "캐릭터 충돌" knockdown is put on the nearest other pawn within this (a guess).</summary>
        public static float BumpRange = 2.5f;
        /// <summary>12-05 fun test: a hit on the same enemy as the hitter's last, within this many seconds, runs its rep= on.</summary>
        public static float RepWindow = 10f;
        /// <summary>12-05 fun test, the "lost" line: a piece an enemy's doing held up counts as free again once it has stood
        /// on its feet, under no stopping hindrance, unheld and not falling for this long (s; that tail is not counted).</summary>
        public static float LossFreeFor = 0.25f;
        /// <summary>... and one loss is closed after this many seconds whatever (why=cap).</summary>
        public static float LossCap = 15f;

        const float Never = -1e6f;
        const int Slots = 4;   // PawnRushLoadout.Slots (F, E, R, Q)
        // The knockdown words the pawn itself uses (RagdollPawn.cs, RagdollPawn.Cc.cs).
        const string DiveWords = "다이빙 태클", FlopWords = "콰당!", BumpWords = "캐릭터 충돌", ImpactWords = "충격·낙하",
                     HitWords = "피격", PoleWords = "회전 봉";

        static PawnRushPlayLog instance;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            // 12-05 merge: a part of the fun test - on with its switch, named on its "[FunTest]" line (its knob: Enabled).
            PawnRushFunTest.Part("경기 기록 [PRLOG]", () => Enabled);
            PawnRushFunTest.Changed -= FunTestChanged;
            PawnRushFunTest.Changed += FunTestChanged;
            if (HasArgument(OffArgument))
            {
                Enabled = false;
                return;
            }
            if (AskedFor || OnInEditor() || PawnRushFunTest.On || InEveryTestMatch) Enabled = true;
            if (Enabled) TurnOn();
        }

        /// <summary>R1116 (12-15 record request, item 1: the 12-09 test's plain Pawn Rush rooms wrote no line - R1017 had it on
        /// only with the fun test): on in every match of a test build (NetworkRuntime.TestRules - while TestRulesInEveryBuild,
        /// every build). -noPlayLog still keeps it off. R1183: with the other logs (TestSwitch.Logs).</summary>
        static bool InEveryTestMatch => NetworkRuntime.TestRules && TestSwitch.Logs;
        static bool AskedFor => NetworkRuntime.TestRules && HasArgument(OnArgument);

        // The switch turned (the editor menu, a test): on, the log too (not past -noPlayLog: TurnOn); off, the log as well
        // unless something else asked for it (-playLog, the editor menu).
        static void FunTestChanged(bool on)
        {
            try
            {
                if (on) TurnOn();
                // (R1116: not in a test build, where it is on for every match - else a fun-test match's end turned it off)
                else if (!AskedFor && !OnInEditor() && !InEveryTestMatch) Enabled = false;
            }
            catch (Exception e) { Debug.LogException(e); }
        }

        /// <summary>Turns the log on now: in Play its object is made if there is none yet (a match under way is picked up
        /// at its next step). Does nothing when the game was started with -noPlayLog.</summary>
        public static void TurnOn()
        {
            if (HasArgument(OffArgument)) return;
            Enabled = true;
            if (instance != null || !Application.isPlaying) return;
            var holder = new GameObject("PawnRushPlayLog");
            DontDestroyOnLoad(holder);
            instance = holder.AddComponent<PawnRushPlayLog>();
        }

        /// <summary>Another feature's line in the log's own form: "[PRLOG] ev=<paramref name="ev"/> t=clock team=.. seat=<paramref name="who"/>
        /// [target=<paramref name="target"/>] <paramref name="kv"/>". who = the one who did it, target = the one it was done to.
        /// With no who the one it was done to takes the seat (no target), as in the log's own one-person lines; with
        /// neither, "team=- seat=-"; a person given but not found (no record, no roster place) is "-". kv = more
        /// "key=value" words, space-separated (not ev, t, team, seat or target; add skill= when a skill is involved). An ev
        /// that is one of the log's own events is written as "ext_" + ev. t is the match clock now (before the go
        /// negative, after the end still counting). Does nothing when the log is off or no Pawn Rush round is open. It
        /// writes on whichever PC calls it: call it where the moment is decided (offline that PC, online the host) - the
        /// summary tool keeps the host's copy of an online match.</summary>
        public static void External(string ev, RagdollPawn who, RagdollPawn target, string kv)
        {
            var log = instance;
            if (!Enabled || log == null || !log.open || log.openRound == null || string.IsNullOrEmpty(ev)) return;
            try { log.WriteExternal(ev, who, who != null, target, target != null, kv); }
            catch (Exception e) { log.Warn(e); }
        }

        /// <summary>External for a feature that knows the pieces only as GameObjects (the pawn is found on it or above it;
        /// an object given with no pawn there is "-", as a pawn with no seat).
        /// Its signature fits an Action&lt;string, GameObject, GameObject, string&gt;: one line joins such an event,
        /// e.g. PawnRushTease.Logged += PawnRushPlayLog.External;</summary>
        public static void External(string ev, GameObject who, GameObject target, string kv)
        {
            var log = instance;
            if (!Enabled || log == null || !log.open || log.openRound == null || string.IsNullOrEmpty(ev)) return;
            try
            {
                log.WriteExternal(ev, who != null ? who.GetComponentInParent<RagdollPawn>() : null, who != null,
                                  target != null ? target.GetComponentInParent<RagdollPawn>() : null, target != null, kv);
            }
            catch (Exception e) { log.Warn(e); }
        }

        static bool HasArgument(string name)
        {
            try
            {
                foreach (var arg in Environment.GetCommandLineArgs())
                    if (string.Equals(arg, name, StringComparison.OrdinalIgnoreCase)) return true;
            }
            catch (Exception) { }
            return false;
        }

#if UNITY_EDITOR
        // The editor's switch (as PawnStepFeelMenu): ChessFight > Pawn Rush > Play Log [PRLOG]. Kept for this editor session
        // (SessionState: it holds over entering Play; a new editor session starts off, as origin/main).
        const string EditorKey = "ChessFight.PawnRushPlayLog.On", EditorItem = "ChessFight/Pawn Rush/Play Log [PRLOG]";

        static bool OnInEditor() => UnityEditor.SessionState.GetBool(EditorKey, false);

        [UnityEditor.MenuItem(EditorItem, false, 50)]
        static void ToggleInEditor()
        {
            bool on = !OnInEditor();
            UnityEditor.SessionState.SetBool(EditorKey, on);
            if (on) TurnOn();
            else Enabled = false;
            Debug.Log("[PawnRushPlayLog] editor menu: the play log is " + (on ? "on" : "off") + (on && HasArgument(OffArgument) ? " (but -noPlayLog keeps it off)" : ""));
        }

        [UnityEditor.MenuItem(EditorItem, true)]
        static bool CheckInEditor()
        {
            UnityEditor.Menu.SetChecked(EditorItem, OnInEditor());
            return true;
        }
#else
        static bool OnInEditor() => false;
#endif

        // ------------------------------------------------------------------ the match's state

        PawnRushRound openRound;
        int openSeed;
        double openStart;
        bool open, going, ended;
        int matchNumber, nextId, stamp, castSerial, warnings;
        float now, nextSample, nextGap;
        string role = "";

        readonly Dictionary<RagdollPawn, Rec> recs = new Dictionary<RagdollPawn, Rec>();
        readonly List<Rec> list = new List<Rec>();
        readonly Dictionary<string, int> learned = new Dictionary<string, int>();   // a hit's cause words -> the skill

        // ------------------------------------------------------------------ what it hears (kept until its step)

        const byte PendFx = 0, PendHit = 1, PendFall = 2, PendBump = 3;   // PendBump: a passive's body contact (12-05 fun test)
        const int FallKill = 0, FallWater = 1, FallDrop = 2, FallZone = 3;

        struct Pending
        {
            public byte type;
            public SkillFxKind kind;
            public RagdollPawn by, target;
            public int count;
            public float size;
            public string cause, result;
        }

        readonly List<Pending> pending = new List<Pending>(64);

        bool Listening => Enabled && going && !ended;

        void OnEnable()
        {
            RagdollPawn.SkillFx += OnFx;
            RagdollPawn.SkillHitTaken += OnSkillHit;
            KillVolume.Entered += OnKill;
            WaterZone.Entered += OnWater;
            FallDistanceRespawn.Fell += OnFell;
            TeamZone.Intruded += OnZone;
            // 12-05 merge: the fun test's parts' lines (each raised where it is decided: offline that PC, online the host).
            PawnRushTease.Logged += External;
            PawnRushKnightFun.Logged += OnKnight;
            PawnRushPromoTeam.Logged += External;
            PawnRushQueenRookFun.CarpetRewound += OnRewound;
            PawnRushQueenRookFun.InsolentPopped += OnPopped;
            PawnRushQueenRookFun.WallSlidOff += OnWallSlid;
            PawnRushQueenRookFun.BuildWalked += OnBuildWalked;
            PawnRushFunHud.StepCut += OnStepCut;
            PawnRushFunHud.StepHeldInAir += OnStepAir;
            PawnRushFunHud.Asked += OnAsked;
            PawnRushFunHud.BellySlid += OnBellySlid;
            PawnRushFunHud.BellyBumped += OnBellyBumped;
            PawnRushFunHud.SolidBumped += OnSolidBumped;
        }

        void OnDisable()
        {
            RagdollPawn.SkillFx -= OnFx;
            RagdollPawn.SkillHitTaken -= OnSkillHit;
            KillVolume.Entered -= OnKill;
            WaterZone.Entered -= OnWater;
            FallDistanceRespawn.Fell -= OnFell;
            TeamZone.Intruded -= OnZone;
            PawnRushTease.Logged -= External;
            PawnRushKnightFun.Logged -= OnKnight;
            PawnRushPromoTeam.Logged -= External;
            PawnRushQueenRookFun.CarpetRewound -= OnRewound;
            PawnRushQueenRookFun.InsolentPopped -= OnPopped;
            PawnRushQueenRookFun.WallSlidOff -= OnWallSlid;
            PawnRushQueenRookFun.BuildWalked -= OnBuildWalked;
            PawnRushFunHud.StepCut -= OnStepCut;
            PawnRushFunHud.StepHeldInAir -= OnStepAir;
            PawnRushFunHud.Asked -= OnAsked;
            PawnRushFunHud.BellySlid -= OnBellySlid;
            PawnRushFunHud.BellyBumped -= OnBellyBumped;
            PawnRushFunHud.SolidBumped -= OnSolidBumped;
        }

        void OnApplicationQuit()
        {
            try { if (open && going && !ended) End("quit"); }
            catch (Exception e) { Warn(e); }
        }

        void OnFx(SkillFxEvent e)
        {
            // (A client's moments are replays on puppets; only the PC that simulates a pawn writes about it.)
            if (!Listening || e.by == null || e.by.NetworkPuppet) return;
            try
            {
                switch (e.kind)
                {
                    case SkillFxKind.SkillFeel:
                        // count 0: a key started a use (RagdollPawn.HandFeel.cs) - a use with no cooldown and no run
                        // is seen only by this.
                        if (e.count == 0 && recs.TryGetValue(e.by, out var r)) r.FeelPress = true;
                        return;
                    case SkillFxKind.S4Cc:
                        // dir down: the same hindrance told again once its piece is up (PawnRushCcTuning.PauseWhileDown,
                        // RagdollPawn.CcTuning.cs), not a new one - its end is still read from the pawn. R1034: also one
                        // given back after a freeze; and a 콰당! that left a hindrance on (normal x: that one's kind) is
                        // that one's watch still (the fall is read as a fall).
                        if (e.dir.y < -0.5f) return;
                        if (e.count == (int)Cc4.Flop && e.normal.x > 0.5f) return;
                        break;
                    case SkillFxKind.Emote:
                    case SkillFxKind.SkillFail:
                    case SkillFxKind.CourseHit:
                        break;
                    case SkillFxKind.JyBeam:
                        // 12-05 fun test: 핀!'s prep (count 0: who it is aimed at - "incoming") and the rubber pin's stages
                        // (20-22: "pin"); the beam's own others (1, 2..3) as before.
                        if (e.count != 0 && (e.count < PawnRushFunNumbers.PinStuck || e.count > PawnRushFunNumbers.PinPop)) return;
                        break;
                    case SkillFxKind.S4Carpet:
                        // 12-05 fun test: 행차's prep (count FunCarpetPrep: "incoming"); its others as before.
                        if (e.count != RagdollPawn.FunCarpetPrep) return;
                        break;
                    default:
                        if (ContactName(e.kind, e.count) == null) return;
                        break;
                }
                pending.Add(new Pending { type = PendFx, kind = e.kind, by = e.by, target = e.target, count = e.count, size = e.size });
            }
            catch (Exception ex) { Warn(ex); }
        }

        void OnSkillHit(RagdollPawn by, RagdollPawn target, string cause, string result)
        {
            if (!Listening || by == null || target == null || by.NetworkPuppet) return;
            try { pending.Add(new Pending { type = PendHit, by = by, target = target, cause = cause, result = result }); }
            catch (Exception ex) { Warn(ex); }
        }

        void OnKill(ICharacterDriver who, KillVolume _) => Fallen(who, FallKill);
        void OnWater(ICharacterDriver who, WaterZone _) => Fallen(who, FallWater);
        void OnFell(ICharacterDriver who, FallDistanceRespawn _) => Fallen(who, FallDrop);
        void OnZone(ICharacterDriver who, TeamZone _) => Fallen(who, FallZone);

        void Fallen(ICharacterDriver who, int cause)
        {
            if (!Listening) return;
            try
            {
                var driver = who as RagdollDriver;
                if (driver == null) return;
                var pawn = driver.Pawn;
                if (pawn == null || pawn.NetworkPuppet) return;
                pending.Add(new Pending { type = PendFall, target = pawn, count = cause });
            }
            catch (Exception ex) { Warn(ex); }
        }

        // ------------------------------------------------------------------ the fun test's parts (12-05 merge)

        // Their events are raised where the part decides (the PC that simulates the piece); a line goes out through
        // External at once (it writes only while a round is open and the log is on). A puppet here is another PC's.
        void Fun(string ev, RagdollPawn who, RagdollPawn target, string kv)
        {
            if (!Listening || who == null || who.NetworkPuppet) return;
            External(ev, who, target, kv);
        }

        static string On01(bool on) => on ? "1" : "0";

        // The knight's lines (PawnRushKnightFun.Logged), with the skill they are about put first (the log's rule: skill=
        // when a skill is in it): 176 점프&밟기's fork, bonk, way home and refusals; 143 뒷발차기's air kick and snort.
        static void OnKnight(string ev, GameObject who, GameObject target, string kv)
        {
            int skill = ev == null ? 0
                : ev.StartsWith("knight_air_kick", StringComparison.Ordinal) || ev.StartsWith("knight_snort", StringComparison.Ordinal) ? PawnRushSkillIds.BackKick4
                : ev.StartsWith("knight_", StringComparison.Ordinal) ? PawnRushSkillIds.JumpStomp : 0;
            if (skill != 0 && (kv == null || !kv.Contains("skill="))) kv = "skill=" + skill + (string.IsNullOrEmpty(kv) ? "" : " " + kv);
            External(ev, who, target, kv);
        }

        void OnRewound(RagdollPawn queen, RagdollPawn who, float m, bool edge, float down, float lost)
        {
            try
            {
                if (Listening) Fun("rewind", queen, who, "skill=" + PawnRushSkillIds.Procession + " m=" + F1(m) + " edge=" + On01(edge)
                                                          + " down=" + F1(down) + " lostEst=" + F1(lost));
            }
            catch (Exception e) { Warn(e); }
        }

        void OnPopped(RagdollPawn queen, RagdollPawn who, float m, bool edge)
        {
            try
            {
                if (Listening) Fun("pop", queen, who, "skill=" + PawnRushSkillIds.Insolent + " m=" + F1(m) + " edge=" + On01(edge));
            }
            catch (Exception e) { Warn(e); }
        }

        void OnWallSlid(RagdollPawn rook, RagdollPawn who)
        {
            try
            {
                if (Listening) Fun("wallslide", rook, who, "skill=" + PawnRushSkillIds.WallBuild);
            }
            catch (Exception e) { Warn(e); }
        }

        void OnBuildWalked(RagdollPawn rook, float m, float s)
        {
            try
            {
                if (Listening) Fun("buildwalk", rook, null, "skill=" + PawnRushSkillIds.WallBuild + " m=" + F1(m) + " sec=" + F1(s));
            }
            catch (Exception e) { Warn(e); }
        }

        void OnStepCut(RagdollPawn pawn, float before, float cap, string why)
        {
            try
            {
                if (Listening) Fun("stepcut", pawn, null, "before=" + F1(before) + " cap=" + F1(cap) + " why=" + Clean(why));
            }
            catch (Exception e) { Warn(e); }
        }

        void OnStepAir(RagdollPawn pawn)
        {
            try
            {
                if (Listening) Fun("stepair", pawn, null, "");
            }
            catch (Exception e) { Warn(e); }
        }

        void OnAsked(RagdollPawn pawn, int id)
        {
            // (raised on every PC for its own "?" - the puppet check in Fun keeps the host's copy only)
            try
            {
                if (Listening) Fun("ask", pawn, null, "skill=" + id);
            }
            catch (Exception e) { Warn(e); }
        }

        void OnBellySlid(RagdollPawn bishop, float m, bool edge, int n)
        {
            try
            {
                if (Listening) Fun("bellyslide", bishop, null, "m=" + F1(m) + " edge=" + On01(edge) + " n=" + n);
            }
            catch (Exception e) { Warn(e); }
        }

        void OnBellyBumped(RagdollPawn bishop, RagdollPawn enemy, float speed)
        {
            try
            {
                if (!Listening) return;
                Fun("bellybump", bishop, enemy, "speed=" + F1(speed));
                if (bishop != null && enemy != null && !bishop.NetworkPuppet)
                    pending.Add(new Pending { type = PendBump, by = bishop, target = enemy, cause = "belly" });
            }
            catch (Exception e) { Warn(e); }
        }

        void OnSolidBumped(RagdollPawn rook, RagdollPawn enemy, float closing, float bounce)
        {
            try
            {
                if (!Listening) return;
                Fun("solidbump", rook, enemy, "closing=" + F1(closing) + " bounce=" + F1(bounce));
                if (rook != null && enemy != null && !rook.NetworkPuppet)
                    pending.Add(new Pending { type = PendBump, by = rook, target = enemy, cause = "solid" });
            }
            catch (Exception e) { Warn(e); }
        }

        // A skill moment that puts a skill on a piece without SkillHit or a hindrance (GiveCc): its short name, else null.
        static string ContactName(SkillFxKind kind, int count)
        {
            switch (kind)
            {
                case SkillFxKind.BishopRopeHook: return count == 0 ? "rope" : null;
                case SkillFxKind.RopeSlam: return count >= 2 ? "slam" : null;   // R1250 (its yank, trips and winding are skill hits)
                case SkillFxKind.RopeTie: return count == 3 ? "tie" : null;
                case SkillFxKind.BishopTrip: return "trip";
                case SkillFxKind.JyRope: return count == 4 ? "lasso" : null;
                case SkillFxKind.JyStrong: return count == 2 ? "lift" : null;
                case SkillFxKind.JyBuild: return count == 2 ? "shut" : null;
                case SkillFxKind.S4Pig: return count == 1 ? "pig" : null;
                case SkillFxKind.JyStep: return count == 2 ? "headbutt" : null;
                case SkillFxKind.S4Trip: return count == 1 ? "trip4" : null;
                case SkillFxKind.S4Brick: return count == 1 ? "brick" : null;
                case SkillFxKind.S4Pit: return count == 1 ? "pit" : null;
                default: return null;
            }
        }

        // ------------------------------------------------------------------ every step

        void FixedUpdate()
        {
            if (Enabled)
            {
                try { Step(); }
                catch (Exception e) { Warn(e); }
            }
            pending.Clear();
        }

        void Warn(Exception e)
        {
            // (not under Tag: every [PRLOG] line is "ev=.. t=.." - this one is free text, an exception with '=' in it)
            if (warnings++ < 3) Debug.LogWarning("[PawnRushPlayLog] warn: the play log failed a step (the game is not affected): " + e);
        }

        void Step()
        {
            var round = PawnRushRound.Current;
            if (round == null || !round.HasBuilt)
            {
                if (open && going && !ended) End("gone");
                open = false;
                openRound = null;
                return;
            }
            var finish = CrownFinish.Current;
            if (!open || round != openRound || round.Seed != openSeed)
            {
                if (open && going && !ended) End("rebuilt");
                Begin(round);
            }
            else if (ended && finish != null && finish.Winner == PawnRushFinish.None) Begin(round);   // the same round again
            now = (float)(ObstacleClock.Now - round.StartClock);
            Role();
            if (Math.Abs(round.StartClock - openStart) > 0.25)
            {
                // The go moved (online: the lobby's shared go replaced the first guess).
                openStart = round.StartClock;
                if (going && !ended && now < 0f)
                {
                    MatchLine("clock").Append(" note=go_moved");
                    Emit();
                    going = false;
                }
            }
            if (ended) return;
            Refresh();
            if (!going)
            {
                if (now < 0f) return;
                Go(finish);
            }
            Casts();
            Drain();
            Bodies();
            Sample();
            if (finish != null && finish.Winner != PawnRushFinish.None) End("winner");
        }

        void Role()
        {
            var runtime = NetworkRuntime.Instance;
            var session = runtime != null ? runtime.Session : null;
            string current = session == null || session.Match == 0 ? "offline" : session.IsHost ? "host" : "client";
            if (current == role) return;
            bool told = role.Length > 0 && open;
            role = current;
            if (told)
            {
                MatchLine("role").Append(" role=").Append(role);
                Emit();
            }
        }

        void Begin(PawnRushRound round)
        {
            openRound = round;
            openSeed = round.Seed;
            openStart = round.StartClock;
            open = true;
            going = ended = false;
            matchNumber++;
            recs.Clear();
            list.Clear();
            learned.Clear();
            pending.Clear();
            nextId = castSerial = 0;
            now = (float)(ObstacleClock.Now - round.StartClock);
            BuildSegments(round);
            var runtime = NetworkRuntime.Instance;
            var session = runtime != null ? runtime.Session : null;
            role = session == null || session.Match == 0 ? "offline" : session.IsHost ? "host" : "client";
            var b = MatchLine("start").Append(" v=").Append(Version).Append(" n=").Append(matchNumber).Append(" role=").Append(role)
                .Append(" match=").Append(MatchKey(session != null ? session.Match : 0UL)).Append(" seed=").Append(round.Seed)
                .Append(" teamSize=").Append(round.TeamSize).Append(" sections=").Append(segCount).Append(" sectionNames=");
            for (int i = 0; i < segCount; i++)
            {
                if (i > 0) b.Append('|');
                b.Append(segs[i].Name);
            }
            b.Append(" build=").Append(Clean(Application.version));
            // R1116: Application.version is 0.1.0 in every build - the build's own id (as the Player.log's session line) and
            // the room's match number (a room made by hand plays its next matches in the same Steam room, R1048: the match=
            // hash alone does not tell them apart); key = the record files' match key (PawnRushPlayRecord).
            int roomRound = session != null ? session.RoomRound : 0;
            b.Append(" buildId=").Append(Clean(SteamPlayLogs.BuildId)).Append(" room=").Append(roomRound)
             .Append(" key=").Append(PlayRecordFiles.MatchKey(session != null ? session.Match : 0UL, roomRound, matchNumber));
            // 12-05 fun test: the switch on this PC (the host's is the game's), and the room's promotion rules as they play
            b.Append(" fun=").Append(On01(PawnRushFunTest.On))
             .Append(" promos=").Append(!PawnRushPromoFun.Counting ? "two" : PawnRushPromoFun.CountChoice == PawnRushPromoFun.CountAll ? "all" : "minus1")
             .Append(" dupes=").Append(PawnRushPromoFun.NoDuplicates ? "first4" : "any");
            Emit();
        }

        // Every pawn in the scene has a record; a pawn that is not a puppet here is live (this PC writes about it).
        void Refresh()
        {
            stamp++;
            var all = RagdollPawn.All;
            for (int i = 0; i < all.Count; i++)
            {
                var p = all[i];
                if (p == null || p.Hips == null) continue;
                bool fresh = false;
                if (!recs.TryGetValue(p, out var r))
                {
                    r = Add(p);
                    fresh = true;
                }
                r.Seen = stamp;
                r.Team = p.Team;
                bool live = !p.NetworkPuppet;
                if (live && !r.Live)
                {
                    Rebase(r);
                    if (going) r.EverLive = true;
                    // (taken over mid-match: a hold it has now was begun under the old host, whose log has its grab)
                    r.Carried = going && !fresh;
                }
                else if (!live && r.Live && going) Unwatch(r, "handover");   // (this PC no longer simulates it)
                r.Live = live;
            }
            for (int i = 0; i < list.Count; i++)
            {
                var r = list[i];
                if (r.Seen == stamp || r.Gone) continue;
                r.Gone = true;
                r.Live = false;
                if (going)
                {
                    Unwatch(r, "left");
                    Line("left", r);
                    Emit();
                }
            }
        }

        // r is no longer watched here (it left, or this PC handed its simulation over): what it had under way ends now -
        // left open, its hindrance, emote or hold would count until the match's end (End).
        void Unwatch(Rec r, string why)
        {
            LossClose(r, why);   // (12-05 fun test)
            if (r.Emoting) EmoteEnd(r, why);
            if (r.Holding != null) EndHold(r, why);
            CcClose(r);
        }

        Rec Add(RagdollPawn p)
        {
            var r = new Rec { Pawn = p, Driver = p.GetComponent<RagdollDriver>(), Id = ++nextId, Team = p.Team, Piece = p.Piece };
            recs[p] = r;
            list.Add(r);
            Rebase(r);
            if (going)
            {
                r.Pieces.Append(PieceName(r.Piece));
                Runners(CrownFinish.Current);
                PlayerLine(r);
            }
            return r;
        }

        void Go(CrownFinish finish)
        {
            going = true;
            nextSample = nextGap = now;
            Runners(finish);   // (and the seats the roster gives; the player lines below fix the others' - SeatOf)
            int white = 0, black = 0, live = 0;
            for (int i = 0; i < list.Count; i++)
            {
                var r = list[i];
                if (r.Gone) continue;
                if (r.Team == Teams.White) white++;
                else if (r.Team == Teams.Black) black++;
                if (r.Live) live++;
            }
            MatchLine("go").Append(" role=").Append(role).Append(" players=").Append(white + black).Append(" white=").Append(white)
                .Append(" black=").Append(black).Append(" live=").Append(live);
            Emit();
            for (int i = 0; i < list.Count; i++)
            {
                var r = list[i];
                if (r.Gone) continue;
                Rebase(r);
                r.S.Clear();
                r.Skills.Clear();
                r.Pieces.Length = 0;
                r.Pieces.Append(PieceName(r.Piece));
                r.EverLive = r.Live;
                PlayerLine(r);
            }
        }

        // Who is a bot, who is this PC's player, who hosts, and the seat (CrownFinish's runners). A bot: online a runner
        // that does not count (SteamPawnRushLink registers counts: !Bot); offline every runner but this PC's own player
        // (the offline bot runner registers its bots counts: true, self: false; the playtest its one pawn self: true).
        void Runners(CrownFinish finish)
        {
            if (finish == null) return;
            bool online = role == "host" || role == "client";
            var runners = finish.Runners;
            for (int i = 0; i < runners.Count; i++)
            {
                var runner = runners[i];
                if (runner == null) continue;
                var driver = runner.Driver as RagdollDriver;
                if (driver == null || driver.Pawn == null || !recs.TryGetValue(driver.Pawn, out var r)) continue;
                r.Bot = (online ? !runner.Counts : !runner.Self) ? 1 : 0;
                r.Self = runner.Self ? 1 : 0;
                r.Host = runner.Host ? 1 : 0;
                if (r.Seat == null) r.Seat = SeatCode(runner.Seat);   // (null: no roster place; SeatOf gives one)
            }
        }

        // What it knows of a pawn now, as the start of its watch (no moment is made of what it already had).
        void Rebase(Rec r)
        {
            var p = r.Pawn;
            if (p == null) return;
            r.Knockdowns = p.Knockdowns;
            r.Tackles = p.Tackles;
            r.Clashes = p.GrabClashes;
            r.Diving = p.Diving;
            r.Active = p.ActiveSlot;
            r.WasActive = -1;
            int count = p.SlotCount;
            for (int k = 0; k < Slots; k++)
            {
                int id = k < count ? p.SlotSkill(k) : 0;
                r.Slot[k] = id;
                r.Locked[k] = id == 0 || p.SlotLocked(k);
                r.Cd[k] = p.SlotCooldown(k);
                r.ReadyAt[k] = now;
                r.Last[k] = null;
            }
            r.Latest = null;
            r.FeelPress = false;
            r.Piece = p.Piece;
            r.Hips = p.Hips != null ? p.Hips.position : Vector3.zero;
            r.Cc = p.CurrentCc;
            r.CcBy = null;
            r.CcSkill = 0;
            r.CcStart = now;
            r.Holding = null;
            r.Throwing = false;
            r.Carried = false;
            r.Emoting = false;
            r.Show = null;
            r.FallOpen = false;
            r.TouchBy = r.HitBy = r.ThrownBy = null;
            r.TouchT = r.HitT = r.ThrownT = r.HurtT = r.CastT = r.ObstacleT = r.LastFallT = r.DownedEnemyT = Never;
            // (12-05 fun test: what was open is dropped unwritten - a new watch, as the rest here)
            r.RepOn = r.LossBy = null;
            r.Rep = r.LossHits = 0;
            r.RepT = r.BrawlT = r.LossFreeT = Never;
            r.TouchDist = 0f;
            r.LossFell = false;
        }

        // ------------------------------------------------------------------ casts (read from the slots)

        // A use is a slot's run starting (ActiveSlot), or its cooldown jumping up with no run (an instant skill), or the
        // hand feel's press with neither (a use with no cooldown). RunSlots (RagdollPawn.SkillPlans.cs) is not touched.
        void Casts()
        {
            for (int i = 0; i < list.Count; i++)
            {
                var r = list[i];
                if (!r.Live) continue;
                var p = r.Pawn;
                int act = p.ActiveSlot, count = p.SlotCount;
                bool cast = false;
                for (int k = 0; k < Slots; k++)
                {
                    int id = k < count ? p.SlotSkill(k) : 0;
                    bool locked = id == 0 || p.SlotLocked(k);
                    float cd = p.SlotCooldown(k);
                    if (id != r.Slot[k] || locked != r.Locked[k])
                    {
                        r.Slot[k] = id;
                        r.Locked[k] = locked;
                        r.ReadyAt[k] = now;
                        SlotLine(r, k);
                    }
                    if (locked)
                    {
                        r.ReadyAt[k] = now;
                        r.Cd[k] = cd;
                        continue;
                    }
                    bool wasRun = r.Active == k, isRun = act == k;
                    if (isRun && !wasRun)
                    {
                        Cast(r, k, id, "run");
                        cast = true;
                    }
                    else if (!isRun && !wasRun && cd > r.Cd[k] + 0.05f && (r.Cd[k] <= 0.3f || r.FeelPress))
                    {
                        // (from a finished cooldown; or, a skill with charges - JY-skill-timing's SkillCharges - from one
                        // still filling, when the hand feel told of a press this step)
                        Cast(r, k, id, "instant");
                        cast = true;
                    }
                    else if (wasRun && !isRun) RunEnd(r, k, cd);
                    if (cd <= 0f && r.Cd[k] > 0f) r.ReadyAt[k] = now;
                    r.Cd[k] = cd;
                }
                if (r.FeelPress && !cast) Cast(r, -1, 0, "press");
                r.FeelPress = false;
                r.WasActive = r.Active;
                r.Active = act;
            }
        }

        void Cast(Rec r, int slot, int id, string kind)
        {
            float ready = slot >= 0 ? Mathf.Max(0f, now - r.ReadyAt[slot]) : 0f;
            var c = new CastRec { Serial = ++castSerial, Skill = id, Slot = slot, T = now };
            if (slot >= 0)
            {
                r.Last[slot] = c;
                r.ReadyAt[slot] = now;
            }
            r.Latest = c;
            r.CastT = now;
            r.S.Casts++;
            var s = Skill(r, id, slot);
            s.Casts++;
            s.ReadySum += ready;
            s.ReadyMax = Mathf.Max(s.ReadyMax, ready);
            Line("cast", r).Append(" skill=").Append(id).Append(" name=").Append(SkillName(id)).Append(" piece=").Append(PieceName(r.Piece))
                .Append(" slot=").Append(SlotKey(slot)).Append(" kind=").Append(kind).Append(" ready=").Append(F1(ready))
                .Append(" n=").Append(c.Serial);
            Where(r);
            Near(r);
            Emit();
        }

        void RunEnd(Rec r, int slot, float cd)
        {
            var c = r.Last[slot];
            bool noCd = cd <= 0f && r.Cd[slot] <= 0f;
            int id = c != null ? c.Skill : r.Slot[slot];
            if (noCd)
            {
                r.S.NoCd++;
                Skill(r, id, slot).NoCd++;
                r.ReadyAt[slot] = now;
            }
            Line("cast_end", r).Append(" skill=").Append(id).Append(" slot=").Append(SlotKey(slot))
                .Append(" dur=").Append(F2(c != null ? now - c.T : 0f)).Append(" cd=").Append(F1(Mathf.Max(cd, r.Cd[slot])))
                .Append(" hits=").Append(c != null ? c.Hits : 0).Append(" n=").Append(c != null ? c.Serial : 0);
            Emit();
        }

        // Which skill a hit by r was: the run under way (or just ended), what these cause words were before, a use just
        // made, else its latest use. src says which.
        CastRec Attribute(Rec r, string cause, out string src)
        {
            int slot = r.Active >= 0 ? r.Active : r.WasActive;
            CastRec c = null;
            src = "none";
            if (slot >= 0 && slot < Slots && r.Last[slot] != null)
            {
                c = r.Last[slot];
                src = "run";
            }
            else if (cause != null && learned.TryGetValue(cause, out int id))
            {
                for (int k = 0; k < Slots; k++)
                    if (r.Last[k] != null && r.Last[k].Skill == id && (c == null || r.Last[k].T > c.T)) c = r.Last[k];
                src = c != null ? "cause" : "none";
            }
            if (c == null && r.Latest != null)
            {
                c = r.Latest;
                src = now - c.T <= HitWindow ? "recent" : "last";
            }
            if (c != null && cause != null && (src == "run" || src == "recent") && !learned.ContainsKey(cause)) learned[cause] = c.Skill;
            return c;
        }

        // ------------------------------------------------------------------ the moments heard this step

        void Drain()
        {
            contactCount = 0;
            for (int i = 0; i < pending.Count; i++)
            {
                var e = pending[i];
                switch (e.type)
                {
                    case PendHit: HitNow(e); break;
                    case PendFall: FallNow(e); break;
                    case PendBump: BumpNow(e); break;
                    default: FxNow(e); break;
                }
            }
            FlushContacts();
        }

        void HitNow(Pending e)
        {
            if (!recs.TryGetValue(e.by, out var a) || !recs.TryGetValue(e.target, out var b) || a == b) return;
            var c = ContactOf(a, b, e.cause);
            c.Cause = e.cause;
            c.Result = e.result;
            b.HitBy = a;
            b.HitCause = e.cause;
            b.HitSkill = c.Cast != null ? c.Cast.Skill : 0;
            b.HitT = b.HurtT = now;
            Touch(b, a, "skill", b.HitSkill);
        }

        void FxNow(Pending e)
        {
            if (!recs.TryGetValue(e.by, out var a)) return;
            Rec b = null;
            if (e.target != null) recs.TryGetValue(e.target, out b);
            switch (e.kind)
            {
                case SkillFxKind.S4Cc:
                    if (b != null && e.count > 0) CcStart(b, a == b ? null : a, (Cc4)e.count, e.size);
                    return;     // (an end is read from the pawn: Bodies)
                case SkillFxKind.Emote:
                    EmoteStart(a, e.count);
                    return;
                case SkillFxKind.SkillFail:
                    a.S.Fails++;
                    Line("fail", a).Append(" skill=").Append(FailSkill(a)).Append(" piece=").Append(PieceName(a.Piece));
                    Emit();
                    return;
                case SkillFxKind.CourseHit:
                    a.ObstacleT = now;
                    return;
                case SkillFxKind.JyBeam:
                    // (12-05 fun test) count 0: 핀!'s prep; 20-22: the rubber pin on b (OnFx let no other through)
                    if (e.count == 0) Incoming(a, PawnRushSkillIds.PinBeam, e.size);
                    else if (b != null && b != a)
                    {
                        Line("pin", a, b).Append(" skill=").Append(PawnRushSkillIds.PinBeam).Append(" stage=")
                            .Append(e.count == PawnRushFunNumbers.PinStuck ? "stuck" : e.count == PawnRushFunNumbers.PinSnap ? "snap" : "pop")
                            .Append(" sec=").Append(F1(e.size));
                        Emit();
                    }
                    return;
                case SkillFxKind.S4Carpet:
                    // (12-05 fun test) 행차's prep (OnFx let no other count through)
                    Incoming(a, PawnRushSkillIds.Procession, e.size);
                    return;
                default:
                    if (b == null || b == a) return;
                    var name = ContactName(e.kind, e.count);
                    if (name == null) return;
                    var c = ContactOf(a, b, null);
                    c.Fx = name;
                    b.HurtT = now;
                    Touch(b, a, "skill", c.Cast != null ? c.Cast.Skill : 0);
                    return;
            }
        }

        // The skill a press with nothing to aim at (SkillFail) was: the run under way (or just ended), else a use made
        // within HitWindow (Casts ran before this step's moments), else 0 = unknown. (A guess, as Attribute.)
        int FailSkill(Rec a)
        {
            int slot = a.Active >= 0 ? a.Active : a.WasActive;
            if (slot >= 0 && slot < Slots && a.Last[slot] != null) return a.Last[slot].Skill;
            if (a.Latest != null && now - a.Latest.T <= HitWindow) return a.Latest.Skill;
            return 0;
        }

        void CcStart(Rec b, Rec giver, Cc4 kind, float seconds)
        {
            CcClose(b);
            b.Cc = kind;
            b.CcBy = giver;
            b.CcStart = now;
            b.CcSkill = 0;
            b.HurtT = now;
            b.S.CcTakenN++;
            if (giver != null)
            {
                var c = ContactOf(giver, b, null);
                c.Cc = kind;
                c.CcSec = seconds;
                b.CcSkill = c.Cast != null ? c.Cast.Skill : 0;
                giver.S.CcGivenN++;
                Skill(giver, b.CcSkill, -1).CcN++;
                Touch(b, giver, "skill", b.CcSkill);
            }
            // (seat = the giver, target = b; a hindrance with no other giver: seat = b, no target)
            var line = giver != null ? Line("cc", giver, b) : Line("cc", b);
            line.Append(" skill=").Append(b.CcSkill).Append(" kind=").Append(CcKey(kind)).Append(" sec=").Append(F1(seconds))
                .Append(" cause=").Append(giver != null ? "skill" : "self");
            if (giver != null && !Teams.AreEnemies(giver.Team, b.Team)) line.Append(" ally=1");
            Emit();
        }

        // The hindrance on b is over (or replaced): its real seconds go to both sides.
        void CcClose(Rec b)
        {
            if (b.Cc == Cc4.None) return;
            float held = Mathf.Max(0f, now - b.CcStart);
            b.S.CcTaken += held;
            if (b.CcBy != null)
            {
                b.CcBy.S.CcGiven += held;
                Skill(b.CcBy, b.CcSkill, -1).CcSec += held;
            }
            b.Cc = Cc4.None;
            b.CcBy = null;
        }

        // Another player's grab, dive or skill on b (a teammate's does not count).
        void Touch(Rec b, Rec by, string how, int skill)
        {
            if (by == null || by == b || !Teams.AreEnemies(by.Team, b.Team)) return;
            b.TouchBy = by;
            b.TouchHow = how;
            b.TouchSkill = skill;
            b.TouchT = now;
            // (12-05 fun test: how far apart they were - the fall line's dist= for a skill's doing)
            b.TouchDist = by.Pawn != null && b.Pawn != null && by.Pawn.Hips != null && b.Pawn.Hips != null
                ? Vector3.Distance(by.Pawn.Hips.position, b.Pawn.Hips.position) : 0f;
        }

        // ------------------------------------------------------------------ the fun test's measures (12-05 merge)

        // Who a 핀! or 행차 prep (the moment its caster a raised) is aimed at, one "incoming" line each: how far along its
        // way (dist=) and how long before it can reach them (lead=: the prep, and for the carpet its roll to them) -
        // as the arrow (PawnRushFunHud.IncomingArrow) reads it on that player's own screen; arrow= says whether it was on.
        void Incoming(Rec a, int id, float prep)
        {
            var p = a.Pawn;
            var s = p != null ? p.PawnRushSkills : null;
            if (s == null) return;
            for (int i = 0; i < list.Count; i++)
            {
                var o = list[i];
                if (o == a || o.Gone || o.Pawn == null || !Teams.AreEnemies(a.Team, o.Team)) continue;
                if (p.FunAimedAt(o.Pawn, s, out float metres) != id) continue;
                float lead = Mathf.Max(0f, prep) + (id == PawnRushSkillIds.Procession ? metres / Mathf.Max(1f, s.carpetSpeed) : 0f);
                Line("incoming", a, o).Append(" skill=").Append(id).Append(" dist=").Append(F1(metres)).Append(" lead=").Append(F2(lead))
                    .Append(" arrow=").Append(On01(PawnRushFunHud.IncomingOn));
                Emit();
            }
        }

        // A passive's body contact (the bishop's belly slide, the running rook's solid body) on an enemy: a brawl for the
        // fall's src=, and the start of what it costs (a "lost" line).
        void BumpNow(Pending e)
        {
            if (!recs.TryGetValue(e.by, out var a) || !recs.TryGetValue(e.target, out var b) || a == b) return;
            if (!Teams.AreEnemies(a.Team, b.Team)) return;
            b.BrawlT = now;
            LossOpen(b, a, e.cause, 0);
        }

        // The race rank of r over both teams (1 = first on the course), 0 when it has no place yet.
        int RaceRank(Rec r)
        {
            if (!r.Placed) return 0;
            int rank = 1;
            for (int i = 0; i < list.Count; i++)
            {
                var o = list[i];
                if (o != r && o.Live && o.Placed && o.P > r.P) rank++;
            }
            return rank;
        }

        // A piece stops (cannot run on) under these hindrances; the others only slow or shake it.
        static bool Stopping(Cc4 kind) =>
            kind == Cc4.Flop || kind == Cc4.Frozen || kind == Cc4.Pinned || kind == Cc4.BoundRoot || kind == Cc4.Flat;

        // An enemy's doing (a skill's contact, a grab, a dive, a throw, a bump) begins to cost b: one loss at a time per
        // piece - another enemy's closes the open one (why=next), the same enemy's adds to it.
        void LossOpen(Rec b, Rec by, string how, int skill)
        {
            if (by == null || by == b || !b.Live || !Teams.AreEnemies(by.Team, b.Team)) return;
            if (b.LossBy == by)
            {
                b.LossHits++;
                b.LossFreeT = Never;
                return;
            }
            if (b.LossBy != null) LossClose(b, "next");
            if (b.Pawn != null && b.Pawn.Hips != null) Place(b, b.Pawn.Hips.position);
            b.LossBy = by;
            b.LossHow = how;
            b.LossSkill = skill;
            b.LossHits = 1;
            b.LossT = now;
            b.LossM = b.M;
            b.LossFreeT = Never;
            b.LossFell = false;
        }

        // Every step for a piece with a loss open: free (on its feet, no stopping hindrance, unheld, not falling) for
        // LossFreeFor closes it; LossCap closes it whatever.
        void LossCheck(Rec r)
        {
            var p = r.Pawn;
            bool free = p.State == PawnState.Active && r.Holder == null && !r.FallOpen && !p.Floating && !Stopping(p.CurrentCc);
            if (!free) r.LossFreeT = Never;
            else if (r.LossFreeT <= Never) r.LossFreeT = now;
            if (r.LossFreeT > Never && now - r.LossFreeT >= LossFreeFor) LossClose(r, "free");
            else if (now - r.LossT >= LossCap) LossClose(r, "cap");
        }

        // "lost": seat = the enemy, target = the piece; skill= (how=skill), lost = seconds it could not run on (to the
        // moment it was free again; why=next/end/left/handover: to now; at most LossCap), back = metres it lost along the
        // course (a respawn's included; negative: it still got on), fell = a fall in it, hits = the enemy's doings in it.
        void LossClose(Rec r, string why)
        {
            var by = r.LossBy;
            if (by == null) return;
            r.LossBy = null;
            float end = why == "free" && r.LossFreeT > Never ? r.LossFreeT : now;
            float lost = Mathf.Clamp(end - r.LossT, 0f, LossCap);
            if (r.Pawn != null && r.Pawn.Hips != null) Place(r, r.Pawn.Hips.position);
            var line = Line("lost", by, r);
            if (r.LossHow == "skill") line.Append(" skill=").Append(r.LossSkill);
            line.Append(" how=").Append(r.LossHow).Append(" lost=").Append(F1(lost)).Append(" back=").Append(F1(r.LossM - r.M))
                .Append(" fell=").Append(r.LossFell ? 1 : 0).Append(" why=").Append(why).Append(" byPiece=").Append(PieceName(by.Piece))
                .Append(" piece=").Append(PieceName(r.Piece)).Append(" hits=").Append(r.LossHits);
            Emit();
        }

        void FallNow(Pending e)
        {
            if (!recs.TryGetValue(e.target, out var b) || !b.Live) return;
            if (now - b.LastFallT < SameFall) return;
            b.LastFallT = now;
            int cause = Mathf.Clamp(e.count, 0, FallNames.Length - 1);
            Rec by = null;
            if (b.TouchBy != null && now - b.TouchT <= TouchWindow) by = b.TouchBy;
            // 12-05 fun test: src = what made it: an enemy's skill (skill), an enemy's body - a grab, a dive, a throw, a
            // bump, a passive's contact - (brawl), or nobody (solo); each within TouchWindow. A loss open on it fell.
            string src = by != null && b.TouchHow == "skill" ? "skill" : by != null || now - b.BrawlT <= TouchWindow ? "brawl" : "solo";
            if (b.LossBy != null) b.LossFell = true;
            b.S.Falls++;
            b.S.FallsBy[cause]++;
            if (by != null)
            {
                b.S.FallsTouched++;
                by.S.Kills++;
                by.DownedEnemyT = now;
                if (b.TouchHow == "skill") Skill(by, b.TouchSkill, -1).Kills++;
            }
            b.FallOpen = true;
            b.FallT = now;
            b.FallM = b.M;
            // (seat = the last enemy who touched b within TouchWindow, target = b; none: seat = b, no target)
            var line = by != null ? Line("fall", by, b) : Line("fall", b);
            if (by != null && b.TouchHow == "skill") line.Append(" skill=").Append(b.TouchSkill);
            line.Append(" piece=").Append(PieceName(b.Piece)).Append(" cause=").Append(FallNames[cause]);
            if (by != null) line.Append(" how=").Append(b.TouchHow).Append(" ago=").Append(F1(now - b.TouchT));
            line.Append(" src=").Append(src);
            if (src == "skill") line.Append(" dist=").Append(F1(b.TouchDist));
            if (b.Holder != null) line.Append(" held=1");
            Where(b);
            Emit();
        }

        // ------------------------------------------------------------------ the bodies (read after they stepped)

        void Bodies()
        {
            for (int i = 0; i < list.Count; i++)
            {
                var r = list[i];
                if (!r.Live) continue;
                int t = r.Pawn.Tackles;
                r.TackleRise = t - r.Tackles;
                if (r.TackleRise > 0) r.S.Tackles += r.TackleRise;
                r.Tackles = t;
                r.Holder = null;
            }
            for (int i = 0; i < list.Count; i++)
            {
                var r = list[i];
                if (r.Live && r.Holding != null) r.Holding.Holder = r;
            }
            for (int i = 0; i < list.Count; i++)
            {
                var r = list[i];
                if (!r.Live) continue;
                var p = r.Pawn;
                Vector3 hips = p.Hips.position;
                int kd = p.Knockdowns;
                if (kd > r.Knockdowns)
                {
                    string cause = p.LastKnockdownCause;
                    for (int n = r.Knockdowns; n < kd; n++) Down(r, cause, hips);
                }
                r.Knockdowns = kd;
                bool diving = p.Diving;
                if (diving && !r.Diving) r.S.Dives++;
                r.Diving = diving;
                Grab(r);
                int clashes = p.GrabClashes;
                if (clashes > r.Clashes) r.S.Clashes += clashes - r.Clashes;
                r.Clashes = clashes;
                float jump = (hips - r.Hips).magnitude;
                r.Hips = hips;
                if (jump > TeleportJump) Moved(r, jump);
                else if (r.FallOpen && now - r.FallT > FallForget) r.FallOpen = false;
                if (p.Piece != r.Piece) Promote(r, p.Piece);
                if (r.Cc != Cc4.None && p.CurrentCc != r.Cc) CcClose(r);
                if (r.Emoting) EmoteCheck(r);
                if (r.LossBy != null) LossCheck(r);   // (12-05 fun test)
            }
        }

        void Down(Rec r, string cause, Vector3 hips)
        {
            if (cause == null) cause = "-";
            int src;
            Rec by = null;
            int skill = 0;
            bool hitNow = r.HitBy != null && r.HitT == now;
            if (hitNow && cause == r.HitCause) { src = DownSkill; by = r.HitBy; skill = r.HitSkill; }
            else if (cause == DiveWords) { src = DownDive; by = Tackler(r, hips); }
            else if (cause == FlopWords) { src = DownCc; by = r.CcBy; skill = r.CcSkill; }
            else if (cause == BumpWords)
            {
                if (r.ThrownBy != null && now - r.ThrownT <= 2f) { src = DownThrow; by = r.ThrownBy; }
                else { src = DownBump; by = Nearest(r, hips, BumpRange, false); }
            }
            else if (cause == ImpactWords)
            {
                if (r.ThrownBy != null && now - r.ThrownT <= 2f) { src = DownThrow; by = r.ThrownBy; }
                else if (r.HitBy != null && now - r.HitT <= 1.5f) { src = DownSkill; by = r.HitBy; skill = r.HitSkill; }
                else if (now - r.ObstacleT <= 1f) src = DownObstacle;
                else src = DownImpact;
            }
            else if (cause == HitWords || cause == PoleWords) src = DownObstacle;
            else if (hitNow) { src = DownSkill; by = r.HitBy; skill = r.HitSkill; }
            else src = DownOther;
            r.S.Downs++;
            r.S.DownsBy[src]++;
            if (by != null && by != r)
            {
                by.S.DownsGiven++;
                if (Teams.AreEnemies(by.Team, r.Team)) by.DownedEnemyT = now;
                if (src == DownSkill || src == DownCc) Skill(by, skill, -1).Downs++;
                if (src == DownDive) Touch(r, by, "dive", 0);
            }
            // (seat = the one who floored r, target = r; nobody: seat = r, no target)
            bool other = by != null && by != r;
            var line = other ? Line("down", by, r) : Line("down", r);
            if (src == DownSkill || src == DownCc) line.Append(" skill=").Append(skill);
            line.Append(" piece=").Append(PieceName(r.Piece)).Append(" src=").Append(DownNames[src]).Append(" cause=").Append(Clean(cause));
            if (other && !Teams.AreEnemies(by.Team, r.Team)) line.Append(" ally=1");
            Where(r);
            Emit();
            // 12-05 fun test: an enemy's body that floored r - a brawl for a fall's src=, and what it costs r (a skill's
            // or a hindrance's was opened by its contact)
            if (other && Teams.AreEnemies(by.Team, r.Team) && (src == DownDive || src == DownThrow || src == DownBump))
            {
                r.BrawlT = now;
                LossOpen(r, by, src == DownDive ? "dive" : src == DownThrow ? "throw" : "bump", 0);
            }
        }

        // The diver whose tackle count rose this step, nearest to the one it floored.
        Rec Tackler(Rec r, Vector3 at)
        {
            Rec best = null;
            float bestD = float.MaxValue;
            for (int i = 0; i < list.Count; i++)
            {
                var o = list[i];
                if (o == r || !o.Live || o.TackleRise <= 0) continue;
                float d = (o.Hips - at).sqrMagnitude;
                if (d < bestD) { bestD = d; best = o; }
            }
            return best;
        }

        Rec Nearest(Rec r, Vector3 at, float range, bool enemiesOnly)
        {
            Rec best = null;
            float bestD = range * range;
            for (int i = 0; i < list.Count; i++)
            {
                var o = list[i];
                if (o == r || !o.Live || o.Pawn == null) continue;
                if (enemiesOnly && !Teams.AreEnemies(o.Team, r.Team)) continue;
                float d = (o.Pawn.Hips.position - at).sqrMagnitude;
                if (d < bestD) { bestD = d; best = o; }
            }
            return best;
        }

        // Grabs: what r's hands hold that is another pawn. Its end is a throw (a shove while holding), the other's
        // escape (its Escapes rose) or a release.
        void Grab(Rec r)
        {
            var p = r.Pawn;
            bool carried = r.Carried;   // (only the first step after a takeover: Refresh)
            r.Carried = false;
            var victim = HeldPawn(p.handL, p) ?? HeldPawn(p.handR, p);
            if (victim == r.Holding)
            {
                if (victim != null)
                {
                    if (p.Shoving) r.Throwing = true;
                    Touch(victim, r, "grab", 0);
                }
                return;
            }
            if (r.Holding != null) EndHold(r);
            if (victim == null) return;
            r.Holding = victim;
            r.HoldStart = now;
            r.Throwing = false;
            r.HeldEscapes = victim.Pawn != null ? victim.Pawn.Escapes : 0;
            if (!carried)
            {
                r.S.Grabs++;
                victim.S.Grabbed++;
            }
            Touch(victim, r, "grab", 0);
            // (grab, throw, release: seat = the holder, target = the held one; where = the held one. escape: EndHold.
            // cont=1: a hold this PC took over from the old host - its grab is in the old host's log, not counted again)
            var line = Line("grab", r, victim).Append(" ally=").Append(Teams.AreEnemies(r.Team, victim.Team) ? 0 : 1);
            if (carried) line.Append(" cont=1");
            Where(victim);
            Emit();
            if (!carried) LossOpen(victim, r, "grab", 0);   // (12-05 fun test; an ally's grab is no loss: LossOpen)
        }

        Rec HeldPawn(PawnHand hand, RagdollPawn self)
        {
            if (hand == null || !hand.IsHolding) return null;
            var collider = hand.HeldCollider;
            if (collider == null || !RagdollPawn.ColliderOwner.TryGetValue(collider, out var owner)) return null;
            if (owner == null || owner == self) return null;
            return recs.TryGetValue(owner, out var rec) ? rec : null;
        }

        // why: null for a hold that really ended; "handover" / "left" when this PC stops watching r (Unwatch).
        void EndHold(Rec r, string why = null)
        {
            var v = r.Holding;
            float held = now - r.HoldStart;
            r.Holding = null;
            if (v == null) return;
            StringBuilder line;
            if (r.Throwing)
            {
                r.S.Throws++;
                v.ThrownBy = r;
                v.ThrownT = now;
                Touch(v, r, "grab", 0);
                line = Line("throw", r, v);
            }
            else if (v.Pawn != null && v.Pawn.Escapes > r.HeldEscapes)
            {
                v.S.Escapes++;
                // (the one who acts is the one who broke free: seat = it, target = the holder it got away from)
                line = Line("escape", v, r);
            }
            else line = Line("release", r, v);
            line.Append(" held=").Append(F1(held));
            if (r.Pawn != null && r.Pawn.Exhausted) line.Append(" tired=1");   // R1155 (12-28): the holder ran out of breath
            if (why != null) line.Append(" why=").Append(why);
            r.Throwing = false;
            Emit();
        }

        // The hips moved farther than a step can carry them: the respawn after a fall, else a warp (a skill's, an unstick).
        void Moved(Rec r, float jump)
        {
            Place(r, r.Hips);   // (Where measures again; lostM needs it first)
            if (r.FallOpen)
            {
                r.FallOpen = false;
                Line("respawn", r).Append(" after=").Append(F1(now - r.FallT)).Append(" lostM=").Append(F1(r.FallM - r.M));
            }
            else Line("warp", r).Append(" dist=").Append(F1(jump));
            Where(r);
            Emit();
        }

        void Promote(Rec r, PieceKind piece)
        {
            var from = r.Piece;
            r.Piece = piece;
            r.S.Promotes++;
            r.Pieces.Append('>').Append(PieceName(piece));
            Line("promote", r).Append(" from=").Append(PieceName(from)).Append(" to=").Append(PieceName(piece));
            Where(r);
            Emit();
        }
    }
}
