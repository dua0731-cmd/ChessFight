using System;
using System.Collections.Generic;
using ChessFight.Game;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// Pawn Rush's first fun test (12-05, chess3333 폰러쉬-스킬-재미_12-05/03_설계/종합안.md, builder 4 "fun_hud_passive"; notes in
    /// 04_구현/fun_hud_passive.md): the knobs of the parts below and the small static helpers they share. Every part plays only
    /// while <see cref="PawnRushFunTest.On"/> and its own knob are on, and only in a Pawn Rush round with the skill system
    /// (<see cref="PawnRushCourseSkills.SkillTest"/>: the round and its offline section and map tests - not the tutorial,
    /// not the practice yard, not the skill lab). With the switch off every line here is skipped and the game plays as
    /// origin/main. (R1043: the tutorial's lesson 8 teaches the match's own skills now, F 첫 두걸음 and E 대각선 공격; its
    /// TutorialText knob - 8-2 with the old step's timing - is gone with the old step's lesson.)
    ///
    ///   OldStep        the pawn's F in the game's loadout is the old double-press 첫 두 걸음 (1) instead of 171; the K tab
    ///                  keeps 171 to pick, and a PC's kept loadout has a key of its own while it plays (<see cref="KeptKey"/>)
    ///   JumpCut        a jump or a dive right after the old step (or between its two) goes across no faster than a sprint;
    ///                  off the floor the speed comes down too (RagdollPawn.FunHud.cs)
    ///   StepGround     the old step's second press waits for the floor (it never goes in the air)
    ///   IncomingArrow  핀! (175) and 행차 (165) in their prep: the one in their way sees a red arrow at the edge of the screen
    ///                  toward the caster and hears a short tick, on their own screen (PawnRushFunHudView.cs)
    ///   QuestionMark   a targeted skill pressed with nobody to go for: "?" over the head for QuestionSeconds (each PC, from the
    ///                  SkillFail moment the host sends)
    ///   KeyHints       under the F and E slots of the skill bar, what the key does in a few words
    ///   BellySlide     the bishop's passive 배미끄럼: a dive that lands glides BellyMeters further, an enemy it slides into
    ///                  wobbles (휘청), and it stops BellyEdgeGap short of an edge (RagdollPawn.FunHud.cs, host)
    ///   SolidBody      the rook's passive 단단한 몸: an enemy who runs into a running rook bounces off harder with a "쿵" and a
    ///                  short wobble; the rook is pushed less and gets no speed (RagdollPawn.FunHud.cs, from RagdollPawn.cs Bump)
    ///
    /// Static fields, not serialized: set them in code or from the editor's immediate window. The host simulates the pieces,
    /// so for the passives, the jump cut and the second step the host's knobs are the game's; the arrow, the "?" and the key
    /// hints are each PC's own.
    /// </summary>
    public static class PawnRushFunHud
    {
        // ---------------------------------------------------------------- the knobs

        /// <summary>The pawn's F is the old 첫 두 걸음 (1) in the game's loadout (171 stays in the K tab).</summary>
        public static bool OldStep = true;
        /// <summary>A jump or dive just after the old step goes no faster across than a sprint. (12-05 review: off only to
        /// compare - the old step's jump then goes about 4.2 m, pawnstep.md 6절, past JY 11-26's movement rule, as origin/main's
        /// skill 1 does.)</summary>
        public static bool JumpCut = true;
        /// <summary>The old step's second press goes only from the floor.</summary>
        public static bool StepGround = true;
        /// <summary>핀! / 행차 prep: the red arrow and the tick on the screen of the one in their way.</summary>
        public static bool IncomingArrow = true;
        /// <summary>The arrow stays on while 행차's carpet is still rolling toward this player (after the prep).</summary>
        public static bool IncomingCarpetRoll = true;
        /// <summary>"?" over the head when a targeted skill had nobody to go for.</summary>
        public static bool QuestionMark = true;
        /// <summary>What F and E do, under their slots.</summary>
        public static bool KeyHints = true;
        /// <summary>The bishop's 배미끄럼.</summary>
        public static bool BellySlide = true;
        /// <summary>The rook's 단단한 몸.</summary>
        public static bool SolidBody = true;

        // ---------------------------------------------------------------- the numbers

        /// <summary>The most speed across a jump or a dive just after the old step (m/s); 0 = the piece's sprint top (3.6).</summary>
        public static float JumpCutSpeed = 0f;
        /// <summary>Off the floor longer than this (s) after the step, the speed comes down to the cap as well.</summary>
        public static float JumpCutAirGrace = 0.04f;
        /// <summary>The longest the speed the step left is watched after the step is over (s).</summary>
        public static float JumpCutWatch = 4f;

        /// <summary>How long the "?" stays (s).</summary>
        public static float QuestionSeconds = 0.8f;

        /// <summary>How long the arrow stays after the prep is over or the player has left its way (s).</summary>
        public static float IncomingLinger = 0.35f;
        /// <summary>Extra width either side of the way that still counts as in it (m).</summary>
        public static float IncomingMargin = 0.35f;
        /// <summary>The tick's loudness (0 = none).</summary>
        public static float IncomingTickLevel = 0.55f;

        /// <summary>How far further a landed bishop dive glides (m).</summary>
        public static float BellyMeters = 1.2f;
        /// <summary>The glide's speed is the dive's own on landing, but at least this (m/s)...</summary>
        public static float BellySpeedMin = 2f;
        /// <summary>...and at most this (m/s; kept under the dive tackle's 3 m/s so the glide wobbles, not floors).</summary>
        public static float BellySpeedMax = 2.8f;
        /// <summary>The glide never lasts longer than this (s).</summary>
        public static float BellyMaxSeconds = 1f;
        /// <summary>The slide stops this far short of an edge (m).</summary>
        public static float BellyEdgeGap = 0.3f;
        /// <summary>An enemy within this of the bishop's front (flat, m) while it slides is bumped.</summary>
        public static float BellyReach = 0.7f;
        /// <summary>How long a bumped enemy wobbles (s).</summary>
        public static float BellyStagger = 0.4f;

        /// <summary>The rook counts as running from this run speed (m/s).</summary>
        public static float SolidRunSpeed = 1.5f;
        /// <summary>An enemy's bounce off a running rook, times the plain bump's.</summary>
        public static float SolidEnemyBounce = 2f;
        /// <summary>The running rook's own bounce, times the plain bump's (less than 1: pushed less).</summary>
        public static float SolidRookShare = 0.35f;
        /// <summary>How long the enemy wobbles after the "쿵" (s).</summary>
        public static float SolidStagger = 0.25f;
        /// <summary>One "쿵" a piece at most this often (s).</summary>
        public static float SolidRepeat = 0.6f;

        // ---------------------------------------------------------------- the gates

        /// <summary>A Pawn Rush round with the skill system, the fun test on.</summary>
        public static bool Round => PawnRushFunTest.On && PawnRushCourseSkills.SkillTest;

        public static bool OldStepOn => PawnRushFunTest.On && OldStep;
        public static bool JumpCutOn => Round && JumpCut;
        public static bool StepGroundOn => Round && StepGround;
        public static bool IncomingOn => Round && IncomingArrow;
        public static bool QuestionOn => Round && QuestionMark;
        public static bool KeyHintsOn => Round && KeyHints;
        public static bool BellyOn => Round && BellySlide;
        public static bool SolidOn => Round && SolidBody;

        // ---------------------------------------------------------------- the moments, for a log (nothing in the game listens)

        /// <summary>Host: the old step's speed cut as a jump or dive went, or as it left the floor (the pawn, the speed
        /// before, the cap, why: "jump", "dive" or "air").</summary>
        public static event Action<RagdollPawn, float, float, string> StepCut;
        /// <summary>Host: the old step's second press kept while the pawn was off the floor (once a link).</summary>
        public static event Action<RagdollPawn> StepHeldInAir;
        /// <summary>Each PC: "?" shown over a piece (the piece, the targeted skill it holds that asked for it).</summary>
        public static event Action<RagdollPawn, int> Asked;
        /// <summary>Each PC: this PC's player started to be warned (the player, the caster, the skill, how far it is (m)).</summary>
        public static event Action<RagdollPawn, RagdollPawn, int, float> Warned;
        /// <summary>Host: a bishop's belly slide over (the bishop, metres glided, stopped at an edge, enemies wobbled).</summary>
        public static event Action<RagdollPawn, float, bool, int> BellySlid;
        /// <summary>Host: an enemy wobbled by a sliding bishop (the bishop, the enemy, the slide's speed).</summary>
        public static event Action<RagdollPawn, RagdollPawn, float> BellyBumped;
        /// <summary>Host: an enemy bounced off a running rook (the rook, the enemy, the speed they met at, the enemy's bounce).</summary>
        public static event Action<RagdollPawn, RagdollPawn, float, float> SolidBumped;

        internal static void RaiseStepCut(RagdollPawn who, float before, float cap, string why) => StepCut?.Invoke(who, before, cap, why);
        internal static void RaiseStepHeldInAir(RagdollPawn who) => StepHeldInAir?.Invoke(who);
        internal static void RaiseAsked(RagdollPawn who, int id) => Asked?.Invoke(who, id);
        internal static void RaiseWarned(RagdollPawn me, RagdollPawn caster, int id, float metres) => Warned?.Invoke(me, caster, id, metres);
        internal static void RaiseBellySlid(RagdollPawn who, float metres, bool edge, int bumped) => BellySlid?.Invoke(who, metres, edge, bumped);
        internal static void RaiseBellyBumped(RagdollPawn who, RagdollPawn enemy, float speed) => BellyBumped?.Invoke(who, enemy, speed);
        internal static void RaiseSolidBumped(RagdollPawn rook, RagdollPawn enemy, float closing, float bounce) => SolidBumped?.Invoke(rook, enemy, closing, bounce);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetEvents()
        {
            StepCut = null;
            StepHeldInAir = null;
            Asked = null;
            Warned = null;
            BellySlid = null;
            BellyBumped = null;
            SolidBumped = null;
        }

        // ---------------------------------------------------------------- the words over a head

        /// <summary>The first S4Say count of this test's own words (RagdollPawn.Words4 has 16; its handler draws none past its
        /// end, PawnRushFunHudView draws these).</summary>
        public const int SayFirst = 200;
        public const int SayThud = SayFirst;
        static readonly string[] says = { "쿵!" };

        /// <summary>This test's word for an S4Say count, or null.</summary>
        public static string Say(int count) => count >= SayFirst && count - SayFirst < says.Length ? says[count - SayFirst] : null;

        // ---------------------------------------------------------------- 1. the pawn's F in the game's loadout

        /// <summary>The loadout every Pawn Rush round starts with: <see cref="PawnRushLoadout.GameDefault"/>, with the pawn's F
        /// the old 첫 두 걸음 (1) in place of 171 while the test plays. GameDefault itself and
        /// <see cref="PawnRushSkillIds.Confirmed"/> are not changed (171 stays in the K tab's "1차 확정").</summary>
        public static PawnRushLoadout GameLoadout()
        {
            var loadout = PawnRushLoadout.GameDefault();
            if (PawnRushPlus.On) return PlusLoadout(loadout);
            // Keep the previous Bishop opener in the separate fun variant.
            if (PawnRushFunTest.On) loadout.Set(PawnRushLoadout.Row(PieceKind.Bishop), 0, PawnRushSkillIds.PinBeam);
            // R1195: and its queen's E, the carpet that rolls its catch back (the game's own is the eight-way shove again).
            if (PawnRushFunTest.On) loadout.Set(PawnRushLoadout.Row(PieceKind.Queen), 1, PawnRushSkillIds.Procession);
            if (!OldStepOn) return loadout;
            int row = Array.IndexOf(PawnRushLoadout.RowPieces, PieceKind.Pawn);
            if (row >= 0 && loadout.Raw(row, 0) == PawnRushSkillIds.StepsDiag) loadout.Set(row, 0, PawnRushSkillIds.TwoSteps);
            return loadout;
        }

        /// <summary>What 폰 러쉬 추가판 starts every round with (R1257, dy 2026-12-30: the prototypes for the team to try together): the
        /// game's own, with each new skill in its piece's slot from the start, so nobody has to open the skill tree first; the ones
        /// they stand in for stay in the tree to pick. The pawn keeps its two (its diagonal headbutt is the new one there,
        /// RagdollPawn.SetFourJY.cs), the queen's greatsword combo stands on her F and 무엄하다! on her E (dy 2027-01-01: "퀸은 F 스킬이
        /// 새로 구상한 콤보로 가고, 이 스킬은 무엄하다로"; until then her own E, the eight-way shove), the
        /// rook's build mode on its E and leaves its F (R1260).</summary>
        static PawnRushLoadout PlusLoadout(PawnRushLoadout loadout)
        {
            void Pair(PieceKind piece, int f, int e)
            {
                int row = PawnRushLoadout.Row(piece);
                loadout.Set(row, 0, f);
                loadout.Set(row, 1, e);
            }
            Pair(PieceKind.Knight, PawnRushSkillIds.KnightLeap, PawnRushSkillIds.KnightRage);
            Pair(PieceKind.Bishop, PawnRushSkillIds.CrossRope, PawnRushSkillIds.Roulette);   // dy 2027-01-01: his stole and the tithe's wheel (the prayer stays in the tree)
            Pair(PieceKind.Rook, PawnRushSkillIds.Strongman, PawnRushSkillIds.RookBuild);   // R1260
            Pair(PieceKind.Queen, PawnRushSkillIds.QueenBlade, PawnRushSkillIds.Insolent);
            return loadout;
        }

        /// <summary>The key a PC keeps its skill tree loadout under: its own while the old step plays, so a loadout kept
        /// before the test (the pawn's F 171) does not play over the test's, and the test's does not stay after it. 폰 러쉬 추가판 has
        /// one of its own too (R1257), and a new one whenever what it starts with changes, or a loadout kept before would hide it.</summary>
        public static string KeptKey(string key) => PawnRushPlus.On ? key + ".plus3" : OldStepOn ? key + ".funTest" : key;

        // ---------------------------------------------------------------- 3. which skills ask "?"

        /// <summary>The skills that go only for someone and are not spent when nobody is there (the press raises SkillFail
        /// and nothing else): the old step's second press, the old knight leap, the diagonal hit and the 4판's targeted ones
        /// (RagdollPawn.SetFour*.cs SkipNoTarget4), the 3판's check chain. In the test's own loadout only the pawn holds any.</summary>
        static readonly int[] targeted =
        {
            PawnRushSkillIds.TwoSteps, PawnRushSkillIds.TurnLeap, PawnRushSkillIds.DiagHit,
            PawnRushSkillIds.Brick, PawnRushSkillIds.ForkBonk, PawnRushSkillIds.ButtSlam, PawnRushSkillIds.Neigh,
            PawnRushSkillIds.Bell, PawnRushSkillIds.RainCloud, PawnRushSkillIds.Sermon, PawnRushSkillIds.StoneCap,
            PawnRushSkillIds.ScholarMate, PawnRushSkillIds.PerpetualCheck, PawnRushSkillIds.CheckChain, PawnRushSkillIds.KnightLeap,
        };

        /// <summary>The list above, for the notes.</summary>
        public static IReadOnlyList<int> Targeted => targeted;

        /// <summary>The targeted skill <paramref name="who"/> holds (its slots as its PC knows them), 0 if none: a SkillFail of
        /// a piece holding one is that skill's "nobody there" (추측 for a piece holding one and also a skill whose SkillFail
        /// means "no room", which the test's loadout never gives).</summary>
        public static int TargetedOf(RagdollPawn who)
        {
            if (who == null) return 0;
            foreach (int id in targeted)
                if (who.HasSkill(id)) return id;
            return 0;
        }

        // ---------------------------------------------------------------- 4. the key hints

        static readonly Dictionary<int, string> hints = new Dictionary<int, string>
        {
            { PawnRushSkillIds.TwoSteps, "{0} {0}: 둘째는 적에게" },
            { PawnRushSkillIds.StepsDiag, "{0}: 두 걸음" },
            { PawnRushSkillIds.DiagHit, "{0}: 옆 대각선 적" },
            { PawnRushSkillIds.RopePassant, "{0}: 밧줄 던지기" },
            { PawnRushSkillIds.JumpStomp, "{0} 두 번: 내리꽂기" },
            { PawnRushSkillIds.KnightLeap, "{0}: 앞의 적 짚고, 또 {0}: 콱" },
            { PawnRushSkillIds.KnightRage, "{0} 뒤 F: 머리 위로 폴짝" },
            { PawnRushSkillIds.BackKick4, "{0}: 뒤의 적 뻥" },
            { PawnRushSkillIds.Neigh, "{0}: 등 뒤로 히힝" },
            { PawnRushSkillIds.PinBeam, "{0}: 겨눈 쪽 빔" },
            { PawnRushSkillIds.HolyWater4, "{0}: 겨눈 곳에 덫" },
            { PawnRushSkillIds.Sermon, "{0}: 앞의 적 설교" },
            { PawnRushSkillIds.Strongman, "{0} 뒤 우클릭: 들기" },
            { PawnRushSkillIds.WallBuild, "{0} 뒤 이동 키: 꺾기" },
            { PawnRushSkillIds.RookBuild, "{0} 뒤 좌클릭: 쌓기" },
            { PawnRushSkillIds.QueenBlade, "{0}: 이어서 또 {0} (다섯 번)" },
            { PawnRushSkillIds.Insolent, "{0}: 앞에 호통" },
            { PawnRushSkillIds.Procession, "{0}: 카펫 굴리기" },
            { PawnRushSkillIds.RingShove, "{0}: 둘레 밀치기" },
            { PawnRushSkillIds.Prayer, "{0} 누르기: 기도" },
            { PawnRushSkillIds.TitheWalk, "{0}: 헌금 걷기" },
            { PawnRushSkillIds.Roulette, "{0}: 걷기, 3닢부터 룰렛" },
        };

        /// <summary>A skill's few words for its key (in the player's language: Strings.txt), or null.</summary>
        public static string Hint(int id, string key) => hints.TryGetValue(id, out var h) ? Loc.F(h, key) : null;

        /// <summary>PawnRushSkillBar.Draw, after the row is laid out: under the F and E slots' names, what the key does
        /// (the bottom right; clear of the tease's line at the bottom centre). Repaint only, as the bar.</summary>
        public static void DrawKeyHints(RagdollPawn me, IReadOnlyList<int> shown, float x0, float y0, float step, float box, float scale,
                                        Func<int, string> keyName)
        {
            if (!KeyHintsOn || me == null || shown == null || PawnRushSkillBar.SheetOpen) return;
            if (Event.current == null || Event.current.type != EventType.Repaint) return;
            for (int i = 0; i < shown.Count; i++)
            {
                int k = shown[i];
                if (k != 0 && k != 1) continue;   // F and E (the tease has its own keys' hints)
                if (me.SlotLocked(k)) continue;
                int id = me.SlotSkill(k);
                string key = KeyShort(keyName != null ? keyName(k) : k == 0 ? "F" : "E");
                string hint = id != 0 ? Hint(id, key) : null;
                if (string.IsNullOrEmpty(hint)) continue;
                float x = x0 + i * step + box * 0.5f, w = step - 4f * scale, h = 15f * scale, y = y0 + 108f * scale;
                var r = new Rect(x - w * 0.5f, y, w, h);
                float size = 10.5f * scale;
                if (HudGlass.Width(hint, HudGlass.Body, size, true) > w - 6f * scale)
                {
                    // R1174: longer than its slot in the language shown: two rows, so it does not run into the next slot's
                    var rows = HudRows.Words(hint, w - 6f * scale, ref size, out float wide);
                    float tall = Mathf.Min(h, 31f * scale / rows.Count);
                    HudGlass.Round(new Rect(x - wide * .5f - 4f * scale, y, wide + 8f * scale, tall * rows.Count), new Color(0f, 0f, 0f, .42f), 4f * scale);
                    for (int j = 0; j < rows.Count; j++)
                        HudGlass.Text(new Rect(r.x, y + j * tall, w, tall), rows[j], HudGlass.Body, size, HudGlass.GoldText, TextAnchor.MiddleCenter, true, 1f * scale);
                    continue;
                }
                float tw = Mathf.Min(w, HudGlass.Width(hint, HudGlass.Body, size, true) + 10f * scale);
                HudGlass.Round(new Rect(x - tw * 0.5f, y, tw, h), new Color(0f, 0f, 0f, .42f), 4f * scale);
                HudGlass.Text(r, hint, HudGlass.Body, size, HudGlass.GoldText, TextAnchor.MiddleCenter, true, 1f * scale);
            }
        }

        static string KeyShort(string key)
        {
            if (string.IsNullOrEmpty(key)) return "";
            int cut = key.IndexOf(' ');
            return cut > 0 ? key.Substring(0, cut) : key;
        }

        /// <summary>One line for a log: the knobs that are on ("funHud: ...").</summary>
        public static string Describe()
        {
            if (!PawnRushFunTest.On) return "funHud: off (funTest off)";
            var on = new List<string>();
            if (OldStep) on.Add("oldStep");
            if (JumpCut) on.Add("jumpCut");
            if (StepGround) on.Add("stepGround");
            if (IncomingArrow) on.Add(IncomingCarpetRoll ? "arrow+roll" : "arrow");
            if (QuestionMark) on.Add("question");
            if (KeyHints) on.Add("keyHints");
            if (BellySlide) on.Add("bellySlide");
            if (SolidBody) on.Add("solidBody");
            return "funHud: " + (on.Count > 0 ? string.Join(", ", on) : "every knob off");
        }
    }
}
