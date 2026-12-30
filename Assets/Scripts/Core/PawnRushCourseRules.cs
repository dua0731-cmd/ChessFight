using System;

namespace ChessFight.Network
{
    // The single-use promotion pads by the mini-games (R125). No Unity: the host and the offline playtest
    // run it, the tests run it.
    //
    // Every piece starts as a pawn. Each mission station has one pad beside its game, for its own team; the
    // first pawn of that team to stand on it for HoldSeconds becomes the pad's piece, and the pad is spent for
    // the round. The pieces are drawn every round: plaza 1's pads give one piece, plaza 2's another, and both
    // teams' pads in a plaza give the same one (the same game, the same prize).
    public static class PawnRushPromotion
    {
        // What a pad can give: the pieces with a Pawn Rush skill besides the pawn (no king, skills D1).
        public static readonly PieceKind[] Pieces = { PieceKind.Queen, PieceKind.Rook, PieceKind.Bishop, PieceKind.Knight };

        // Standing still on the pad this long promotes (design doc v0.4 §5 "3초 서 있기"; an enemy pushing the
        // pawn off starts it over). Shorter than the doc's 3 s so a pad in the middle of a mini-game fight can
        // still be taken; the number is the team's to tune.
        public const float HoldSeconds = 2f;

        // R130: the pawn that has stood on a pad chooses its piece from cards; nobody choosing in this long gets a
        // random one (a player who walked off, or a lost connection, never keeps the pad held for good).
        public const float ChooseSeconds = 10f;

        // JY-skill-lab: the skills are whatever the loadout puts in a piece's slots (the developers' skill tree), so the
        // cards ask the course's skills for the names and the line (PawnRushCourseSkills sets these; unset - a test, a
        // scene without the skills - the cards say what the room's rules name).
        public static Func<PieceKind, string> NameNow, LineNow;

        // R1160: the same skills one by one, for the cards that show each with its picture: its name, its picture's names as
        // DefaultFiles has them, its line. Null or empty: the cards show SkillName and SkillLine.
        public static Func<PieceKind, (string name, string file, string line)[]> SkillsNow;

        // R997 (12-03, the user: "기물 도감 폰 러쉬 소드파이트 스킬 사용자들이 알 수 있게"): the lobby's codex shows the game's own
        // default loadout, skill by skill (key, name, one line). The RagdollLab side sets it (PawnRushCodexRows); the lobby has
        // no course to ask, so unset it shows the older names above.
        public static Func<PieceKind, (string key, string name, string line)[]> DefaultRows;
        // R1110 (team 12-16, list item 4): for each of DefaultRows' rows, in the same order, the names its logo and its clip
        // may have ("<PawnRushSkillIds name>|<its base skill's>"; null none). Set with DefaultRows (PawnRushCodexRows).
        public static Func<PieceKind, string[]> DefaultFiles;

        public static string SkillName(PieceKind piece)
        {
            string now = NameNow != null ? NameNow(piece) : null;
            if (!string.IsNullOrEmpty(now)) return now;
            // JY-skill-lab: the room plays by skill plan 1-나 (PawnRushRules.Skills), the cards name its skills.
            if (PawnRushRules.Current.Skills == PawnRushRules.SkillsChessMoves)
                switch (piece)
                {
                    case PieceKind.Queen: return "체크!";
                    case PieceKind.Rook: return "캐슬링";
                    case PieceKind.Bishop: return "핀";
                    case PieceKind.Knight: return "포크";
                    default: return "앙파상";
                }
            switch (piece)
            {
                case PieceKind.Queen: return "팔방 밀치기";
                case PieceKind.Rook: return "직선 사슬 견인";   // R665: the chain pull since R153 (was the old charge's name)
                case PieceKind.Bishop: return "교차 밧줄";
                case PieceKind.Knight: return "꺾어 도약";
                default: return "첫 두 걸음";
            }
        }

        public static string SkillLine(PieceKind piece)
        {
            string now = LineNow != null ? LineNow(piece) : null;
            if (!string.IsNullOrEmpty(now)) return now;
            if (PawnRushRules.Current.Skills == PawnRushRules.SkillsChessMoves)
                switch (piece)
                {
                    case PieceKind.Queen: return "적 한 명을 지목한다. 제때 그 칸을 벗어나지 못하면 날아간다";
                    case PieceKind.Rook: return "팀원과 자리를 바꾼다. 팀원이 스킬 키로 받아야 한다";
                    case PieceKind.Bishop: return "빛줄로 적을 꿰어 뒤의 적이나 벽에 묶는다";
                    case PieceKind.Knight: return "뛰어올라 앞 좌우 두 자리를 찬다. 둘을 한꺼번에 맞혀야 넘어진다";
                    default: return "옆을 스쳐 지나간 적의 발을 건다";
                }
            switch (piece)
            {
                case PieceKind.Queen: return "주변의 상대를 모두 밀쳐 냅니다. 몸싸움과 방해에 강합니다.";
                case PieceKind.Rook: return "사슬을 던져 상대는 끌어오고, 팀원은 옆으로 데려옵니다.";
                case PieceKind.Bishop: return "밧줄을 던져 상대를 묶고, 길에 걸어 넘어뜨립니다. 상대를 견제할 때 좋습니다.";
                case PieceKind.Knight: return "높이 뛰어올라 꺾어서 착지합니다. 틈과 턱을 넘기에 좋습니다.";
                default: return "두 칸을 빠르게 내딛습니다.";
            }
        }

        public struct Draw
        {
            public PieceKind First, Second;   // plaza 1's pads, plaza 2's pads
        }

        // Two different pieces. Seeded: the same seed gives the same two on every PC.
        public static Draw Choose(int seed)
        {
            var rng = new Random(seed ^ 0x5eed);
            int a = rng.Next(Pieces.Length);
            int b = rng.Next(Pieces.Length - 1);
            if (b >= a) b++;
            return new Draw { First = Pieces[a], Second = Pieces[b] };
        }

        public static bool Gives(PieceKind piece) => Array.IndexOf(Pieces, piece) >= 0;

        // Only a pawn promotes (once promoted, a piece stays what it is until the next round).
        public static bool CanPromote(PieceKind piece) => piece == PieceKind.Pawn;
    }

    // The end of a Pawn Rush race (R125): a team wins the moment more than half of it stands on the crown
    // platform at the top of the tower at once (MatchResult.MajorityOf: 1 of 1, 2 of 2, 2 of 3, 3 of 4,
    // 3 of 5, 4 of 6). Bots do not run the course yet (R92), so a team is counted by its players only;
    // a team with none never wins.
    public static class PawnRushFinish
    {
        public const int None = -1;
        // The platform: hips within this of the circle's middle (flat) and this high over its floor. Radius is the
        // tower's 6 m crown circle; a platform of another size passes its own (the endgame throne's 8.5 m, R240).
        public const float Radius = 3f, Below = 0.6f, Above = 3.2f;

        public static int Needed(int teamPlayers) => MatchResult.MajorityOf(Math.Max(1, teamPlayers));

        public static bool Reached(int onPlatform, int teamPlayers) => teamPlayers > 0 && onPlatform >= Needed(teamPlayers);

        // JY-skill-lab (2026-11-21, X-판17; PawnRushRules.HoldOn): the majority must hold the platform this long.
        public const float HoldSeconds = 1.5f;

        /// <summary>One step of holding the platform: <paramref name="now"/> is this step's Winner. The same team on it
        /// adds the step to <paramref name="held"/>; another, or nobody, starts the count again. The winner once it has held
        /// <paramref name="need"/> seconds, None until then.</summary>
        public static int StepHold(ref int holder, ref float held, int now, float dt, float need)
        {
            if (now == None || now != holder)
            {
                holder = now;
                held = 0f;
                return None;
            }
            held += Math.Max(0f, dt);
            return held >= need ? holder : None;
        }

        // 0 white, 1 black, None while nobody has it. Both at once (the same physics step): the one with more on
        // the platform; still level, nobody yet.
        public static int Winner(int whiteOn, int whitePlayers, int blackOn, int blackPlayers)
        {
            bool white = Reached(whiteOn, whitePlayers), black = Reached(blackOn, blackPlayers);
            if (white && black) return whiteOn > blackOn ? 0 : blackOn > whiteOn ? 1 : None;
            return white ? 0 : black ? 1 : None;
        }

        // On the platform: the hips' offset from the circle's middle on its floor.
        public static bool OnPlatform(float dx, float dy, float dz) => OnPlatform(dx, dy, dz, Radius);

        public static bool OnPlatform(float dx, float dy, float dz, float radius) =>
            dx * dx + dz * dz <= radius * radius && dy >= -Below && dy <= Above;
    }

    // R531: a pawn the physics engine has flung. A solid that moves far too fast in one physics step throws what its
    // speculative contacts reach out at hundreds of m/s - the royal water garden's boats wrapping round their loop, 48 m
    // in a step until R531 made that a cut (RoyalWaterGardenRules.BoatWraps): in the 11-09 build test a pawn on the quay,
    // then one on the dyke, went up past the 320 m the snapshots reach and stayed in the sky, because the host put back
    // only a pawn under the course. Nothing the courses and the skills do to a pawn comes near this speed (a launch pad
    // 16-18 m/s, the sprint 9.6, the robot arm's hardest hit about 29, the rook's chain 32, a 60 m fall 34), so whoever
    // simulates a pawn puts it back on its checkpoint the moment its hips go faster: the host (SteamPawnRushLink) and
    // the offline playtest (PlaytestSpawner). A flight a skill drives (the king's call, IMiniGamePawn.Carried) is left
    // alone: a long call carries a teammate in at over 100 m/s.
    public static class PawnRushRunaway
    {
        public const float Speed = 50f;

        // The hips' velocity; a NaN or an infinity counts as flung.
        public static bool Flung(float x, float y, float z) => !(x * x + y * y + z * z <= Speed * Speed);
    }
}
