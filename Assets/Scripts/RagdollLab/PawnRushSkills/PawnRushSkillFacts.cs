using System.Collections.Generic;
using System.Reflection;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// What the developers' skill tree (PawnRushSkillWindow) tells of a final candidate skill at a glance (the user
    /// 2026-11-27: "스킬 설명란이나 아이콘에 초급/중급/상급 여부랑 쿨타임, cc기 종류 등 나와있어야해", and "마우스 커서를 호버하면
    /// 패널이 떠서 스킬 영상이 재생되면 좋겠어"; "일단 이번에 만든 최종 후보 스킬들만"):
    ///   - its grade and cooldown (PawnRushSkillIds.Grade4; the numbers' s4Basic, s4Mid, s4High);
    ///   - the hindrances it gives (Cc4), read off its code - where it calls GiveCc, or Hit4 with a kind - each with its
    ///     seconds from the numbers; a fall, a flight or a knock is not one (ROUND1 3장) and is not listed;
    ///   - the name of its picture and of its clip, its PawnRushSkillIds constant's (<see cref="IdName"/>); the clips are
    ///     GIF-like frame sheets, Resources/PawnRushSkillClips (Tools/Film-SkillFx.ps1 -Shots final -Clean -Clips).
    /// </summary>
    public static class PawnRushSkillFacts
    {
        /// <summary>One hindrance a skill gives: its kind, its seconds (a range when it depends: 포크!'s one or two), and
        /// a word on whom or when (null: the one hit).</summary>
        public struct CcFact
        {
            public Cc4 kind;
            public float min, max;
            public string note;
            /// <summary>The name of a hindrance from before the set 4판's (the 3판's stun, bind, shut in): kind None.</summary>
            public string label;
            public Color tint;
        }

        static readonly CcFact[] NoCc = new CcFact[0];
        static readonly PawnRushSkillParams defaults = new PawnRushSkillParams();
        static PawnRushSkillParams Defaults => PawnRushFunNumbers.Follow(defaults, true);   // (12-05 fun test: the trial numbers while the switch is on)

        static CcFact C(Cc4 kind, float seconds, string note = null) => new CcFact { kind = kind, min = seconds, max = seconds, note = note };
        static CcFact C(Cc4 kind, float min, float max, string note) => new CcFact { kind = kind, min = min, max = max, note = note };
        // The 3판's own (RagdollPawn.SetThree.cs): the stun of the bolas' chop, the bind of the swords, the shut-in of the tower.
        static CcFact Old(string label, string hex, float seconds, string note = null) =>
            new CcFact { kind = Cc4.None, label = label, tint = ColorUtility.TryParseHtmlString(hex, out var c) ? c : Color.white, min = seconds, max = seconds, note = note };

        /// <summary>The hindrances <paramref name="id"/> gives, with the seconds of <paramref name="s"/> (the numbers' own
        /// when null). Empty for a skill that gives none, or one not of the final candidates.</summary>
        public static CcFact[] Cc(int id, PawnRushSkillParams s = null)
        {
            if (s == null) s = Defaults;
            var fun = PawnRushFunNumbers.FactsCc(id, s);   // (12-05 fun test: 핀!'s rubber pin, 성수병's slip, 176's head bonk - PawnRushFunNumbers.cs)
            if (fun != null) return fun;
            switch (id)
            {
                // The pawn.
                case PawnRushSkillIds.DiagHit: return PawnRushFunTest.On ? NoCc : new[] { C(Cc4.Flop, PawnRushSkillParams.DiagonalFlop) };
                case PawnRushSkillIds.Trip4: return new[] { C(Cc4.Flop, s.tripFlop) };
                case PawnRushSkillIds.PawnStorm: return new[] { C(Cc4.BoundHop, s.stormBound, "깡충") };
                case PawnRushSkillIds.PoisonPawn: return new[] { C(Cc4.Tired, s.poisonTired) };
                case PawnRushSkillIds.Pit: return new[] { C(Cc4.BoundRoot, s.pitHold, "제자리") };
                case PawnRushSkillIds.Brick: return new[] { C(Cc4.Dizzy, s.brickDizzy) };
                case PawnRushSkillIds.RopePassant: return new[] { C(Cc4.Flop, s.jyRopeFlop) };
                // The knight.
                case PawnRushSkillIds.ForkBonk: return new[] { C(Cc4.Dizzy, s.forkDizzyOne, s.forkDizzyTwo, "둘이면 길게") };
                case PawnRushSkillIds.BackKick4: return new[] { C(Cc4.Dizzy, s.kick4Dizzy) };
                case PawnRushSkillIds.ButtSlam: return new[] { C(Cc4.Flop, s.slamFlop) };
                case PawnRushSkillIds.Neigh: return new[] { C(Cc4.Dizzy, s.neighDizzy) };
                case PawnRushSkillIds.KnightLeap: return new[] { C(Cc4.Flat, s.flatSeconds, "표시 1 m 안, Space 5번이면 풀림"), Old("경직", "#DCE8FF", KnightRushFeel.ShockStiff, "충격파 3.2 m") };
                case PawnRushSkillIds.KnightRage: return NoCc;
                case PawnRushSkillIds.KnightHops: return new[] { C(Cc4.Flat, s.flatSeconds, "머리를 밟히면, Space 5번이면 풀림") };
                case PawnRushSkillIds.KnightRide: return NoCc;
                case PawnRushSkillIds.RookBuild: return new[] { C(Cc4.Frozen, RookBuildFeel.PrintSeconds, "블록에 깔리면 바닥에 찍힘") };
                case PawnRushSkillIds.JumpStomp: return new[] { C(Cc4.Flat, s.flatSeconds, "표시 1.5 m 안, Space 5번이면 풀림"), C(Cc4.BoundRoot, s.jyForkBind, "둘레 3 m") };
                // The bishop.
                case PawnRushSkillIds.HolyWater4: return new[] { C(Cc4.Tired, s.water4Tired, "밟은 적마다 한 번") };
                case PawnRushSkillIds.Bell: return new[] { C(Cc4.Dizzy, s.bellDizzy) };
                case PawnRushSkillIds.SafetyPin: return new[] { C(Cc4.Pinned, s.pin4Seconds, "고무줄 2 m") };
                case PawnRushSkillIds.Censer: return new[] { C(Cc4.Tired, s.censerTired) };
                case PawnRushSkillIds.RainCloud: return new[] { C(Cc4.Slippery, s.cloudSlip) };
                case PawnRushSkillIds.Sermon: return new[] { C(Cc4.Tired, s.sermonTired) };
                case PawnRushSkillIds.SwordThrow: return new[] { C(Cc4.BoundRoot, s.jyCrossBind) };
                case PawnRushSkillIds.PinBeam: return new[] { C(Cc4.Frozen, s.jyBeamFreeze, "앞의 둘까지") };
                // The rook.
                case PawnRushSkillIds.RookDive: return new[] { C(Cc4.Flop, s.diveFlop) };
                case PawnRushSkillIds.StoneCap: return new[] { C(Cc4.Heavy, s.capHeavy) };
                case PawnRushSkillIds.Timber: return new[] { C(Cc4.Flop, s.timberFlop) };
                // The queen.
                case PawnRushSkillIds.QueenBlade: return new[] { C(Cc4.Frozen, QueenBladeTuning.TakeAir, "캡처로 떠 있는 동안") };
                case PawnRushSkillIds.CrownToss: return new[] { C(Cc4.Heavy, s.crownHeavy) };
                case PawnRushSkillIds.Insolent: return new[] { C(Cc4.Tiny, s.ShoutSeconds) };
                case PawnRushSkillIds.Procession: return new[] { C(Cc4.Flop, s.carpetRoll) };
                case PawnRushSkillIds.PerpetualCheck: return new[] { C(Cc4.Dizzy, s.check4Dizzy) };
                // The 3판's brought back (2026-11-27): falls and throws are not hindrances; these three are.
                case PawnRushSkillIds.Bolas: return new[] { Old("기절", "#FFD23F", s.bolasStun, "뒷목 치기") };
                case PawnRushSkillIds.HolySwords: return new[] { Old("속박", "#F0B868", s.swordBind, "세 번까지") };
                case PawnRushSkillIds.TowerTrap: return new[] { Old("갇힘", "#C9C2B8", s.towerSeconds) };
                default: return NoCc;
            }
        }

        /// <summary>"헤롱헤롱 2초", "헤롱헤롱 2~3초".</summary>
        public static string CcText(CcFact f)
        {
            string name = f.label ?? RagdollPawn.CcName(f.kind);
            if (f.max <= 0f) return name;
            string sec = Mathf.Approximately(f.min, f.max) ? $"{f.max:0.#}초" : $"{f.min:0.#}~{f.max:0.#}초";
            return $"{name} {sec}";
        }

        /// <summary>A fact's colour: its kind's, or its own for one from before the set 4판's.</summary>
        public static Color CcColor(CcFact f) => f.label != null ? f.tint : CcColor(f.kind);

        /// <summary>A skill's own cooldown, before the room's option: the pawn's own table (the 4판's by their grade, the
        /// 3판's by their numbers; the old two steps' is both steps').</summary>
        public static float Cooldown(int id, PawnRushSkillParams s)
        {
            if (s == null) s = Defaults;
            // (The timing table's own seconds first: PawnRushSkillTiming, 12-05; none in the game's bundle.)
            if (PawnRushSkillTiming.TrySeconds(id, out float own)) return own;
            switch (id)
            {
                case PawnRushSkillIds.TwoSteps: return s.pawnCooldown;
                // The first skills run by their piece's own cooldown (RagdollPawn.PieceCooldown), not the new skills' table,
                // which answers 0 for them: the card must not say "no cooldown" (R1195).
                case PawnRushSkillIds.CrossRope: return s.bishopCooldown;
                case PawnRushSkillIds.RingShove: return s.queenCooldown;
                default: return RagdollPawn.NewSkillCooldown(id, s);
            }
        }

        /// <summary>The colour of a hindrance's label over a piece in the game (PawnRushSkillFx.SetFour.cs CcColor).</summary>
        public static Color CcColor(Cc4 kind)
        {
            switch (kind)
            {
                case Cc4.Flop: return new Color32(0xFF, 0x6A, 0x3D, 0xFF);
                case Cc4.Dizzy: return new Color32(0xFF, 0xD2, 0x3F, 0xFF);
                case Cc4.Tired: return new Color32(0x6C, 0xC8, 0xFF, 0xFF);
                case Cc4.Heavy: return new Color32(0xC9, 0xC2, 0xB8, 0xFF);
                case Cc4.BoundHop:
                case Cc4.BoundRoot:
                case Cc4.Pinned: return new Color32(0xF0, 0xB8, 0x68, 0xFF);
                case Cc4.Slippery: return new Color32(0x7F, 0xF0, 0xF0, 0xFF);
                case Cc4.Tiny: return new Color32(0xFF, 0x9A, 0xD5, 0xFF);
                case Cc4.Flat: return new Color32(0xB8, 0x9C, 0xFF, 0xFF);
                case Cc4.Frozen: return new Color32(0xA8, 0xE0, 0xFF, 0xFF);
                default: return Color.white;
            }
        }

        // ---------------------------------------------------------------- names, pictures, clips

        static Dictionary<int, string> idNames;

        /// <summary>The PawnRushSkillIds constant's name of <paramref name="id"/> (null for none): the name of its picture
        /// (Resources/PawnRushSkillIcons) and of its clip.</summary>
        public static string IdName(int id)
        {
            if (idNames == null)
            {
                idNames = new Dictionary<int, string>();
                foreach (var field in typeof(PawnRushSkillIds).GetFields(BindingFlags.Public | BindingFlags.Static))
                    if (field.IsLiteral && field.FieldType == typeof(int)) idNames[(int)field.GetRawConstantValue()] = field.Name;
            }
            return idNames.TryGetValue(id, out string name) ? name : null;
        }
    }
}
