using System;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// The knight's part of Pawn Rush's first fun test (12-05; 폰러쉬-스킬-재미_12-05/03_설계/종합안.md section 4, builder 3,
    /// and 종합_초안.md 2-1, 2-2, 5-2, 8). Each knob is a static field (not serialized: a prefab never keeps an old value) and
    /// plays only while <see cref="PawnRushFunTest.On"/> is on too. All off, the knight plays as origin/main.
    ///
    ///   ForkHome         176 포크 밟기: after the dive (an enemy stomped or nobody there) the knight flies back along a
    ///                    ReturnSeconds arc to the floor it last stood on (the set 4판's way back, S4Return skill 5); without
    ///                    a dive it rises and comes down straight, as before. Net move 0.
    ///   ForkBonk         176: the two nearest other enemies within jyForkRange of the stomped one knock heads (142 포크!'s
    ///                    look, S4Bonk 2) and are 헤롱헤롱 BonkDizzy s, in place of the shackles; one alone knocks its head on
    ///                    the flattened one's.
    ///   AirSkills        the knight's passive "공중에서도 스킬": its 176 and 143 go in the air too. 176 from the air only
    ///                    while its way back is short: off the floor at most AirCastSeconds, no lower than AirCastBelow under
    ///                    it, no farther than AirCastReach across from it (so a fall, a launch pad's throw or a knock far away
    ///                    is no way home); it rises from where it is with no speed across.
    ///   AirKickNoSpring  143 kicked in the air: no hop and no bounce ahead (on the floor its 1 m hop stays). (12-05 review:
    ///                    one cast in the air by AirSkills never springs, this knob off or on; the knob is the floor-cast
    ///                    kick's that finds no floor under it.)
    ///   Snort            143's wind-up: a "푸르릉" - two puffs of steam from the nose and a snort's sound, on every screen.
    /// </summary>
    public static class PawnRushKnightFun
    {
        public static bool ForkHome = true;
        /// <summary>The flight back to the floor it last stood on (s), and the beat on the stomped one's back before it (s;
        /// at most 0.24, under the skill's own landing check).</summary>
        public static float ReturnSeconds = 0.6f, HomeBeat = 0.2f;

        public static bool ForkBonk = true;
        /// <summary>헤롱헤롱 for the heads knocked (s), and how hard they are flung at each other (m/s, 142's 4).</summary>
        public static float BonkDizzy = 2f, BonkPull = 4f;

        public static bool AirSkills = true;
        /// <summary>176 from the air: off the floor at most (s), under it at most (m), across from it at most (m).</summary>
        public static float AirCastSeconds = 1f, AirCastBelow = 1f, AirCastReach = 3.5f;

        public static bool AirKickNoSpring = true;
        public static bool Snort = true;

        public static bool ForkHomeOn => PawnRushFunTest.On && ForkHome;
        public static bool ForkBonkOn => PawnRushFunTest.On && ForkBonk;
        public static bool AirSkillsOn => PawnRushFunTest.On && AirSkills;
        public static bool AirKickNoSpringOn => PawnRushFunTest.On && AirKickNoSpring;
        public static bool SnortOn => PawnRushFunTest.On && Snort;

        /// <summary>The knight's fun-test moments for a log, in PawnRushPlayLog.External's shape (ev, who, target, "key=value"
        /// words): knight_fork, knight_bonk, knight_home, knight_air_refused, knight_air_kick, knight_snort. Raised on the PC
        /// that simulates the knight (offline that PC, online the host). Nothing in the game listens; the play log may join
        /// it with one line (PawnRushKnightFun.Logged += PawnRushPlayLog.External).</summary>
        public static event Action<string, GameObject, GameObject, string> Logged;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Logged = null;

        internal static void Raise(string ev, GameObject who, GameObject target, string kv)
        {
            var hook = Logged;
            if (hook == null) return;
            try { hook(ev, who, target, kv); }
            catch (Exception e) { Debug.LogException(e); }   // (a listener's mistake never cuts a skill short)
        }

        /// <summary>One line for a log.</summary>
        public static string Describe() =>
            $"knight fun: home {(ForkHomeOn ? "on" : "off")} {ReturnSeconds:0.##}s, bonk {(ForkBonkOn ? "on" : "off")} {BonkDizzy:0.#}s, "
            + $"air {(AirSkillsOn ? "on" : "off")} ({AirCastSeconds:0.#}s/{AirCastBelow:0.#}m/{AirCastReach:0.#}m), "
            + $"air kick spring {(AirKickNoSpringOn ? "off" : "on")}, snort {(SnortOn ? "on" : "off")}";
    }
}
