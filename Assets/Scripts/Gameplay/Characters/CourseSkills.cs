using UnityEngine;

namespace ChessFight.Gameplay
{
    // A scene that plays the Pawn Rush piece skills outside their test scene (R125: Pawn Rush course 01, offline
    // and online). The course sets it while it is loaded; the ragdoll side (ChessFight.RagdollLab,
    // PawnRushCourseSkills) then gives every pawn its skills, and the offline playtest sends F as the skill key
    // (CharacterCommand.Skill) instead of interact. Gameplay knows nothing of the skills themselves.
    public static class CourseSkills
    {
        public static bool PawnRush;

        // R965 (JY-skill-test-1127 merged into main, the team's 1st confirmed skills): the course plays the skill system -
        // the skill lab's skills in each piece's slots, the developers' skill tree for a room's manager, the skill bar
        // (PawnRushCourseSkills.SkillTest). The Pawn Rush round and its offline tests (the section and map tests) raise it
        // with PawnRush; a course that raises PawnRush alone (course 01, the editor's bot tests) plays the skills as they were.
        public static bool SkillTree;

        // R1043 (the user 2026-12-09: "대기열 중 광장(연습장), 튜토리얼 맵에 적용되어있는 폰의 스킬은 예전 버전 스킬이야. 최신 버전으로
        // 업데이트 해줘"): the course plays the match's own skills - the loadout every Pawn Rush round starts with
        // (PawnRushLoadout.GameDefault: the 1st confirmed skills on F and E, the hand feel, the edge guard, the skill bar) -
        // without the skill tree or its cheats. The tutorial and the practice yard raise it with PawnRush.
        public static bool MatchKit;

        // JY-skill-lab: a piece that stands on a platform without counting there. The ragdoll side sets it once (the
        // opposite-coloured bishop while enemy bodies pass through it) and CrownFinish asks; null: everyone counts.
        public static System.Func<ICharacterDriver, bool> OffTheCount;

        // JY-skill-lab (the set 2안-a): a team has cleared one of its mini-games (its team, where the games are judged and
        // where a client hears it); the ragdoll side counts them and turns the team's skills to their endgame shapes after
        // the second.
        public static System.Action<int> MiniGameDone;

        // R1251 (the bishop's prayer): the race as the course knows it, for one team - how far along it a point is (m), the way it
        // goes there (flat), and the number of the section it is in (-1: none). Null: the skills go by +Z and the runners' own way.
        public static System.Func<Vector3, int, float> RaceMetres;
        public static System.Func<Vector3, int, Vector3> RaceWay;
        public static System.Func<Vector3, int> SectionOf;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            PawnRush = false;
            SkillTree = false;
            MatchKit = false;
            MiniGameDone = null;
            RaceMetres = null;
            RaceWay = null;
            SectionOf = null;
        }
    }
}
