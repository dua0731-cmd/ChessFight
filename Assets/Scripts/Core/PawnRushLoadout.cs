using System;

namespace ChessFight.Network
{
    // JY-skill-lab (2026-11-19, the user: "스킬 창을 따로 만들고 ... 드래그 앤 드롭으로 스킬들이 ... 자유롭게 넣었다 뺐다 할 수 있는
    // 거야. 막 바꿔보면서 테스트할 수 있게", a developers' test tool): which skill sits in which slot of which piece.
    //
    // A skill is a number. 1..5 are the skills as they are, each made for one piece; 11..15 are skill plan 1-나's
    // (Docs/Skills/PAWN_RUSH_2_SKILL_PLANS.md); 61..65 are bundle A of the skill idea book
    // (Docs/Skills/PAWN_RUSH_2_SKILL_IDEAS.md). Any skill may sit in any piece's slot.
    public static class PawnRushSkillIds
    {
        public const int None = 0;
        public const int TwoSteps = 1, TurnLeap = 2, CrossRope = 3, ChainPull = 4, RingShove = 5;
        public const int EnPassant = 11, Fork = 12, Pin = 13, Castling = 14, Check = 15;
        // Queen of the Hill's six (승규 님, R89), brought over to the slots: the king's close guard, the queen's long slash,
        // the rook's castling swap, the bishop's crossed air barrage, the knight's press leap, the pawn's squeeze through.
        public const int Ward = 44, Slash = 45, CastleSwap = 46, AirVolley = 47, PressLeap = 48, Squeeze = 49;
        // The skill idea book's bundle A (the user 2026-11-20: "A 묶음부터"), none of which knocks anyone down: the pawn's
        // touch-move, the knight's back kick, the opposite-coloured bishop, the rook's push from behind, the queen's two
        // hares (RagdollPawn.BookSkills.cs).
        public const int TouchMove = 61, BackKick = 62, Ghost = 63, BackPush = 64, TwoHares = 65;
        // The kits by piece (Docs/Skills/PAWN_RUSH_SKILL_KITS.md, 2026-11-20), the basic row - what each piece does in a
        // chess opening: the knight's bent leap (the first form of 승규 님's leap, made again for the slots), the bishop's
        // fianchetto, the king's step (RagdollPawn.KitSkills.cs). The pawn's, the rook's and the queen's basics are skills
        // that were there already (the two steps, castling, check).
        public const int BentLeap = 43, Fianchetto = 71, KingStep = 72;
        // The skill pool's plan 1 (Docs/Skills/PAWN_RUSH_SKILL_POOL.md, one skill a piece; the user 2026-11-20: "1안부터"),
        // the skills as the pool writes them: the pawn's two steps with a second step the move keys bend (P-기1, the old
        // two steps' code), the bishop's long diagonal snipe (B-중7), the rook's chain from behind (R-중2, the old chain's
        // code), the king's call with his teammates set down in front of him (K-중1, the old call's code). The knight's
        // bent leap and the queen's check are the ones above, changed to the pool's (N-기1, Q-기1).
        public const int SteeredSteps = 81, LongSnipe = 82, ChainBehind = 83, KingSummon = 84;
        // The pool's plan 3, its basic row's new ones: the bishop's flank shot (B-기6), the rook's castling over a teammate
        // (R-기2), the queen's scholar's thrust (Q-기2). The pawn's, the knight's and the king's basics are 81, 43 and 72.
        public const int FlankShot = 85, CastleOver = 86, ScholarThrust = 87;
        // ...and its mid row's new ones: the pawn's chasing away (P-중4), the queen's series of checks (Q-중5). The knight's
        // and the bishop's mids are plan 1-나's fork and pin, made the pool's (N-중1, B-중1); the rook's and the king's are
        // 83 and 84.
        public const int ChaseAway = 88, CheckSeries = 89;
        // The pool's plan 2 (a skill that grows into another), the three not made for the others: the rook's back-rank
        // move (R-기5) and its straight charge (R-중1), the king's run (K-중7).
        public const int BackRank = 90, FileCharge = 91, KingRun = 92;
        // The pool's plan 3, its ultimates (each on a gauge): the pawn's promotion (P-궁1), the knight's smothered mate
        // (N-궁1), the bishop's long diagonal (B-궁1), the rook's chariot (R-궁6), the queen's sacrifice (Q-궁1), the king's
        // march (K-궁1).
        public const int Promote = 93, Smother = 94, LongDiagonal = 95, Chariot = 96, QueenSac = 97, KingMarch = 98;
        // The kits' second version (Docs/Skills/PAWN_RUSH_SKILL_KITS.md 6, "기물별 한 벌 2판"), the ones no plan had made:
        // the queen's glide (Q-초), her eight lines (Q-상), the rook's wall charge (R-상). The others are the skills above,
        // changed to that version's (RagdollPawn.KitTwo.cs). And the bishop's long diagonal snipe as its high skill (B-상: the
        // same shot as 82 on a high skill's cooldown; 82 stays the pool's mid one).
        public const int QueenGlide = 99, EightLines = 100, WallCharge = 101, SnipeHigh = 102;
        // ...and its new ultimate: the rook's 7th rank (R-궁, a wall across the way that the rook pushes on). Its other five
        // are the pool's (93..95, 97, 98) with its warnings and numbers.
        public const int SeventhRank = 103;
        // The ultimates remade as the team's comeback move (Docs/Skills/PAWN_RUSH_SKILL_SYSTEM.md 7.4, the user 11-21: "훨씬훨씬
        // 더 강력하고, 체스 모티브도 살아 있고 아예 팀이 역전할 수 있는"): the pawn's en passant !!, the knight's tour, the
        // bishop's Greek gift, the rook's 7th rank, the queen's sacrifice, the king's general call (RagdollPawn.TeamUlts.cs).
        // The six above (93..98 less the chariot, and 103) are the high tier's candidates now.
        public const int PassantBang = 104, KnightTour = 105, GreekGift = 106, RankWall = 107, QueenDrop = 108, GeneralCall = 109;
        // The sets 1안-a and 2안-a (Docs/Skills/PAWN_RUSH_SKILL_KITS.md 6.9, the user 11-21: "추천안들을 1안-a세트 이런 이름으로").
        // Variants - a skill above with a set's own numbers, on the same code (BaseOf): the two steps at the mid tier (a
        // diagonal hit floors 2 s, 8 s), the snipe at the mid tier (20 m, 12 s), the wall charge at the mid tier (a 3 s wall,
        // 14 s), the series of checks on 12 s, the king's call on 16 s; the knight's leap fork (the bent leap kicking the
        // two beside where it lands), the passed pawn (the two steps whose second is a 6 m run through), the king's step
        // taking two teammates with him (RagdollPawn.SetSkills.cs).
        public const int StepsMid = 110, SnipeMid = 111, WallMid = 112, SeriesQuick = 113, SummonQuick = 114, LeapFork = 115, PassedPawn = 116,
                         KingEscort = 117;
        // The knight's second ultimate, picked from the previz (the user 11-21: "나이트의 궁극기 2개만 먼저 만들어줘"): the family
        // fork, Nf7+!! (RagdollPawn.KnightUlts.cs; the knight's tour, 105, is played the new way there too).
        public const int FamilyFork = 118;
        // The six driven ultimates (Docs/Skills/PAWN_RUSH_SKILL_KITS.md 6.1-6.6, the user 11-22: "걍 쎄고 강하고 적들이 훨씬
        // 앞서 있다 그래도 뒤엎을 수 있는 강력하고 멋진 글로벌 스킬인데 너무 짧게 끝나거나 뻔하진 않은 그런 거", then "여섯 다
        // 넘겨"): 10-12 s the caster drives - the pawn's promotion run (e8=Q!!), the knight's nightmare, the bishop's long
        // diagonal (a1-h8!!), the rook's rock and roll, the queen's descent, the king's walk (RagdollPawn.DriveUlts.cs).
        public const int PromotionRun = 119, Nightmare = 120, GreatDiagonal = 121, RookRoll = 122, QueenDescent = 123, KingWalk = 124;
        // The set 3안-b (KITS 6.9, the user 11-22: two normal slots a piece): the queen's two without the 1.5x of her three -
        // the series of checks on 16 s, the eight lines on 40 s (variants on their skills' code).
        public const int SeriesB = 125, EightB = 126;
        // The set 3판 (KITS 6.12, the user 11-23: "스킬은 1개 아니면 최대 2개에, 궁극기는 빼고 지원스킬만 맨 선두 주자에게"):
        // the skills the user wrote, one or two a piece and no ultimate (RagdollPawn.SetThree.cs) - the pawn's bolas, the
        // knight's high jump and stomp, the bishop's three to pick two from (the holy swords, the stone, the holy water),
        // the rook's short roll and tower, the queen's star and her chain of checks.
        public const int Bolas = 127, HighStomp = 128, HolySwords = 129, StoneThrow = 130, HolyWater = 131, RollShort = 132,
                         TowerTrap = 133, QueenStar = 134, CheckChain = 135;

        /// <summary>One of the set 3판's skills (127..135).</summary>
        public static bool SetThree(int id) => id >= Bolas && id <= CheckChain;

        // The set 4판, round 1 (Docs/Skills/PAWN_RUSH_SET4_ROUND1.md, the user 11-26: thirty-five picked to try, "이 게임은 웃긴
        // 게임이라고. 래그돌 물리 기반의, 체스 컨셉의."; RagdollPawn.SetFour*.cs). Every one is its own number, the ones
        // remade from older skills too (the back kick, the holy water, the straight charge): the older stay as they were.
        public const int Trip4 = 136, PawnStorm = 137, PoisonPawn = 138, Pit = 139, PromoCountdown = 140, Brick = 141,
                         ForkBonk = 142, BackKick4 = 143, ButtSlam = 144, Neigh = 145, Burrow = 146,
                         HolyWater4 = 147, Bell = 148, Crook = 149, SafetyPin = 150, Censer = 151, RainCloud = 152, Sermon = 153,
                         Charge4 = 154, RookDive = 155, WallUp = 156, StoneCap = 157, SideSlide = 158, Timber = 159, GatePig = 160,
                         Mower = 161, RookLift = 162,
                         CrownToss = 163, Insolent = 164, Procession = 165, ThroneDrop = 166, ScholarMate = 167, PerpetualCheck = 168,
                         QueenSac4 = 169, QueensGambit = 170;
        // The ten the user wrote (Docs/Skills/PAWN_RUSH_SET4_USER_SKILLS.md, 11-26: "지금 먼저 할 작업은 내가 기획한 스킬들을
        // 너가 다듬어서 게임에 넣는거"; RagdollPawn.SetFourJY*.cs): the pawn's two steps and diagonal hit and its rope, the
        // bishop's thrown holy sword, its bow at the leader and its pin beam, the knight's jump and stomp, the rook's giant,
        // its strongman, its T wall and its wall building. Tagged "JY" at the top of each piece's list.
        public const int StepsDiag = 171, RopePassant = 172, SwordThrow = 173, KettleBow = 174, PinBeam = 175, JumpStomp = 176,
                         Giant = 177, Strongman = 178, TWall = 179, WallBuild = 180;
        // R965 (the team's 1st confirmed skills, 2026-11-30: "폰의 대각선 박치기는 개별 스킬로 분리해야해"): the pawn's diagonal
        // hit on a key of its own; 171 is the two steps alone since (RagdollPawn.SetFourJY.cs).
        public const int DiagHit = 181;
        // R1033 (사용자 12-08, a previz video: "비숍 궁극기는 이런식으로 할거야"): Sword Fight's bishop ultimate, 성검 소환 - a
        // driven ultimate played out on the key (RagdollPawn.HolyDescent.cs); Sword Fight's loadout gives it to the bishop
        // (SwordFightSkills.RushUltOf), Pawn Rush keeps the long diagonal.
        public const int HolyDescent = 182;
        // R1030 (사용자 2027-01-01, "퀸은 목표 1.8로 잡아서 진행해"): Sword Fight's queen ultimate, 체크메이트 일섬 - three cuts and the
        // sword home (RagdollPawn.CheckmateCut.cs), in place of 여왕 강림, which Pawn Rush keeps.
        public const int CheckmateCut = 231;   // (183 until 2027-01-01, when the bishop's prayer came in with that number)
        // R1253 (dy, 12-30 and 12-31): the knight's two made anew - the vault off an enemy's head with a stomp on the second press,
        // and 나이트댄스, F mashed into steps, that ends flat out (RagdollPawn.KnightRush.cs, KnightDance.cs). 220..224 are the knight's: 183..207 the bishop's
        // prayer, 208.. his rope, 215..219 the queen's sword are kept for the threads that make them.
        public const int KnightLeap = 220, KnightRage = 221;
        // R1260 (dy 2026-12-30: "건축 모드. 이건 딱 마인크래프트야"): the rook's stone blocks (RagdollPawn.RookBuild.cs, RookBlocks.cs).
        public const int RookBuild = 230;
        // R1251 (dy 2026-12-30: "기도도 같이 넣어줘. 아까 18개 추린 거랑 유물 컨셉으로 여섯 개 구상한 것까지"): the bishop's prayer, a
        // gacha, and the twenty-seven results it can give (PawnRushPrayer: the cells; RagdollPawn.Prayer*.cs). Behind, step 1 to 3:
        public const int Prayer = 183;
        public const int Doves = 184, OwnPawns = 185, SaintSandals = 186;
        public const int SinWeight = 187, FatePin = 188, BackBell = 189, SaintFinger = 190;
        public const int Greed = 191, GreatBell = 192, ChurchGate = 193, Congrats = 194, Skewer = 195, BitingSkull = 196;
        // Ahead, step 1 to 3:
        public const int Pole = 197, HolyOil = 198, AngelFeather = 199;
        public const int Confession = 200, LastCandles = 201, Flock = 202, HeavenKey = 203;
        public const int FakeHeaven = 204, Choir = 205, Organ = 206, Reliquary = 207;
        // The three dy added (2026-12-30 21:38): behind, step 3 and step 2; ahead, step 2.
        public const int Genesis = 208, Tithe = 209, HandBell = 210;
        // Two more for the foremost enemy (dy 2026-12-31 06:24: "비슷하게 1등한테 하는 스킬로 화형도 있었으면 좋겠어. 파문 선고나"): step 3 and step 2.
        public const int Stake = 211, Ban = 212;
        // dy's third idea for the bishop (2026-12-31 06:10, "F 스킬을 11조 걷기로 해가지고 돈을 걷어가지고 그거를 소모해서 룰렛을 돌려가지고 뽑기로 스킬을 얻는"), a light
        // prototype beside the rope and the prayer: F gathers coins, E spends them on a wheel (RagdollPawn.PrayerCoins.cs).
        public const int TitheWalk = 213, Roulette = 214;

        /// <summary>The prayer, one of its results, or the two of the tithe's wheel (the skill tree's "기도" tab).</summary>
        public static bool OfPrayer(int id) => id >= Prayer && id <= Roulette;
        /// <summary>A key that gives results: the prayer's, or the wheel's.</summary>
        public static bool GivesGift(int id) => id == Prayer || id == Roulette;

        // R1252 (dy 2026-12-30: "지금 나온 스킬들은 다 엄청 마음에 들어. 바로 진행하자"): the queen's greatsword, 연속 체크 - five steps on
        // one key, each opened by the one before striking somebody (RagdollPawn.QueenBlade.cs). 183..214 and 220..224 are other
        // pieces' (the bishop's prayer, its rope, the knight), made at the same time.
        public const int QueenBlade = 215;

        /// <summary>One of the set 4판's skills (136..180, the diagonal hit split off the two steps, 181, the knight's two of
        /// R1253 and the queen's greatsword of R1252): the skill tree's own list; every other one is retired.</summary>
        public static bool SetFour(int id) => (id >= Trip4 && id <= WallBuild) || id == DiagHit || KnightRush(id) || id == QueenBlade || id == RookBuild;

        /// <summary>One of the knight's two of R1253 (220, 221).</summary>
        public static bool KnightRush(int id) => id == KnightLeap || id == KnightRage;

        /// <summary>One of the ten the user wrote (171..180, the "JY" tag), and the diagonal hit split off its two steps (181).</summary>
        public static bool SetFourJY(int id) => (id >= StepsDiag && id <= WallBuild) || id == DiagHit;

        /// <summary>The 1st confirmed skills (R965; the team's meeting, the user 2026-11-30), each piece's in the skill
        /// tree's order: the skill tree's "1차 확정" tab, and the loadout the game starts with (<see cref="PawnRushLoadout.GameDefault"/>)
        /// takes each piece's first ones. The pawn's two steps and its diagonal hit are two skills since then; the bishop's
        /// rope is the cross rope Pawn Rush has had (3). Notes of the meeting not built yet: the pawn's rope "모션 수정 후 적용",
        /// the bishop's rope "버그 수정 필요".</summary>
        public static readonly int[][] Confirmed =
        {
            new[] { StepsDiag, DiagHit, RopePassant },            // the pawn
            new[] { JumpStomp, BackKick4, Neigh },                 // the knight
            new[] { CrossRope, HolyWater4, Sermon, PinBeam },      // the bishop
            new[] { Strongman, WallBuild, Timber, GatePig },       // the rook
            // R1195 (dy, the team's meeting 2026-12-26): her E is the eight-way shove Pawn Rush had before R965 (5) again; the
            // carpet waits in the list as the bishop's pin does.
            new[] { Insolent, RingShove, Procession, QueenSac4 },  // the queen
        };

        /// <summary>One of the 1st confirmed skills (<see cref="Confirmed"/>).</summary>
        public static bool FirstConfirmed(int id)
        {
            if (id == None) return false;
            foreach (var row in Confirmed)
                foreach (int one in row)
                    if (one == id) return true;
            return false;
        }

        /// <summary>The set 3판's skills brought back into the final candidates (2026-11-27, the user with a video of them: "이때
        /// 버전들도 지금 아마 폐기된 스킬 목록에 있을텐데, 최종 후보로 옮겨줘"): its nine and the two older ones it played on E
        /// (the old two steps, the back kick).</summary>
        public static bool SetThreeKept(int id) => SetThree(id) || id == TwoSteps || id == BackKick;

        /// <summary>A final candidate (the skill tree's "최종 후보"): the set 4판's and the 3판 ones brought back.</summary>
        public static bool FinalCandidate(int id) => SetFour(id) || SetThreeKept(id);

        /// <summary>A final candidate's grade: the 4판's (<see cref="Grade4"/>), or the 3판's as KITS 6.13 gave them (the pawn's
        /// and the knight's E basic and F mid; the bishop's swords high, its stone and water basic; the rook's and the queen's
        /// E mid and F high). 0 for any other. (A 3판 skill keeps its own cooldown: the grade is what the window shows.)</summary>
        public static int GradeOf(int id)
        {
            int g = Grade4(id);
            if (g != 0) return g;
            if (OfPrayer(id)) return PawnRushPrayer.IsGift(id) ? PawnRushPrayer.StepOf(id) : 1;   // (R1251: a result's step)
            switch (id)
            {
                case TwoSteps: case BackKick: case StoneThrow: case HolyWater: return 1;
                case Bolas: case HighStomp: case TowerTrap: case CheckChain: return 2;
                case HolySwords: case RollShort: case QueenStar: return 3;
                default: return 0;
            }
        }

        /// <summary>A set 4판 skill's grade (Docs/Skills/PAWN_RUSH_SET4_ROUND1.md 4장; the user 11-26: "스킬은 초급, 중급, 상급이
        /// 있어. 이건 스킬의 위력과 쿨타임으로 정해지는거야", and any two of them in a piece's two slots): 1 초급, 2 중급,
        /// 3 상급; 0 for a skill not of the set. Its cooldown goes by it (PawnRushSkillParams s4Basic, s4Mid, s4High).</summary>
        public static int Grade4(int id)
        {
            switch (id)
            {
                case PawnStorm: case PromoCountdown: case ForkBonk: case Burrow: case Bell: case Crook: case SafetyPin:
                case Charge4: case Mower: case RookLift: case PerpetualCheck:
                case RopePassant: case SwordThrow: case PinBeam: case JumpStomp: case TWall:
                case KnightRage:
                    return 2;
                case RookDive: case Timber: case GatePig: case Insolent: case Procession: case ThroneDrop: case QueenSac4: case QueensGambit:
                case KettleBow: case Giant: case Strongman: case WallBuild:
                case QueenBlade: case RookBuild:
                    return 3;
                default:
                    return SetFour(id) ? 1 : 0;
            }
        }

        /// <summary>One of the six driven ultimates (119..124), or Sword Fight's own two: the bishop's 성검 소환 (182, R1033) and
        /// the queen's 체크메이트 일섬 (231, R1030).</summary>
        public static bool Driven(int id) => (id >= PromotionRun && id <= KingWalk) || id == HolyDescent || id == CheckmateCut;

        /// <summary>The skill whose code a variant runs on (itself for any other).</summary>
        public static int BaseOf(int id)
        {
            switch (id)
            {
                case SeriesB: return CheckSeries;
                case EightB: return EightLines;
                case StepsMid: return SteeredSteps;
                case PassedPawn: return SteeredSteps;
                case SnipeMid: return LongSnipe;
                case WallMid: return WallCharge;
                case SeriesQuick: return CheckSeries;
                case SummonQuick: return KingSummon;
                case LeapFork: return BentLeap;
                case KingEscort: return KingStep;
                default: return id;
            }
        }

        /// <summary>The long diagonal snipe, the pool's mid one or the kits' second version's high one.</summary>
        public static bool Snipe(int id) => id == LongSnipe || id == SnipeHigh || id == SnipeMid;

        /// <summary>Made as an ultimate: the first six (and the pool's chariot), the high tier's candidates now, or the team's
        /// comeback six.</summary>
        public static bool Ultimate(int id) => HighCandidate(id) || TeamUltimate(id);

        /// <summary>One of the first ultimates (the pool's six, the kits' 7th rank), the high tier's candidates since 11-21.</summary>
        public static bool HighCandidate(int id) => (id >= Promote && id <= KingMarch) || id == SeventhRank;

        /// <summary>One of the team's comeback ultimates (104..109, the knight's family fork, 118, and the six driven ones,
        /// 119..124).</summary>
        public static bool TeamUltimate(int id) => (id >= PassantBang && id <= GeneralCall) || id == FamilyFork || Driven(id);

        /// <summary>A swap of places with a teammate that agrees: plan 1-나's castling, or Queen of the Hill's.</summary>
        public static bool Castle(int id) => id == Castling || id == CastleSwap;

        /// <summary>One of the skills as they are: made for one piece, with that piece's effects and sounds. (The pool's
        /// two steps, chain and call run on the old ones' code, as the pawn, the rook and the king.)</summary>
        public static bool Old(int id)
        {
            id = BaseOf(id);
            return (id >= TwoSteps && id <= RingShove) || id == SteeredSteps || id == ChainBehind || id == KingSummon;
        }

        /// <summary>The piece an old skill was made for.</summary>
        public static PieceKind OldPiece(int id)
        {
            switch (BaseOf(id))
            {
                case TurnLeap: return PieceKind.Knight;
                case CrossRope: return PieceKind.Bishop;
                case ChainPull: return PieceKind.Rook;
                case ChainBehind: return PieceKind.Rook;
                case RingShove: return PieceKind.Queen;
                case KingSummon: return PieceKind.King;
                default: return PieceKind.Pawn;
            }
        }
    }

    // The loadout: the skill system the user listed (1 a skill a piece, 2 the same and it grows, 3 several a piece),
    // the skills in each piece's slots, and for system 2 the stage each piece's skill is at. Core: no Unity (it goes
    // into a text for the settings of this PC, and over a match from the host to everyone).
    //
    // Since 2026-11-26 (the user: "스킬 슬롯을 1개, 2개, 3개까지 지정할 수 있고, 지원스킬도 on/off할수 있어야해") two rules of
    // its own besides: how many of the normal slots (F, E, R) a piece plays with several a piece (slotCount; two, the
    // game's: Docs/Skills/PAWN_RUSH_SKILL_SET4.md 1.1 "각 캐릭터당 스킬 슬롯은 2개고"), and whether the support slot (G, the
    // team leader's call: RagdollPawn.Support.cs) plays at all (supportOn). A loadout that comes with the game changes
    // neither; a count switches one a piece and the growing system to several a piece.
    //
    // Over a match (the user: "테스트하는 우리 모두 개발자이기 때문에 모두가 열 수도 있게 하되, 방장이 직접 지정하는 것(다른
    // 인원들은 스킬 못 바꾸는 것)도 가능하게"): a change is two numbers (Apply: which thing, what value), so anyone's
    // change can be asked of the host; hostOnly says only the room's manager may change anything (Allows).
    [Serializable]
    public sealed class PawnRushLoadout
    {
        public const int Rows = 6, Slots = 4;
        public const int One = 1, Grow = 2, Many = 3;
        /// <summary>The slots' keys (the kits' second version, Docs/Skills/PAWN_RUSH_SKILL_KITS.md 6: "키는 첫째 칸 F, 둘째 칸 E,
        /// 퀸의 셋째 칸 R, 궁극기 Q"): 0 the skill key (F), 1 E, 2 R (only the queen has a third), 3 Q, the ultimate's.
        /// (Three slots, F, E and Q, until 2026-11-20: a text from then has its Q slot read into this one.)</summary>
        public const int UltSlot = 3;

        /// <summary>The pieces that have slots, in the window's order. The king's row is the last (2026-11-20: a team has
        /// one of each piece); while it is empty the king plays his call as he always did (<see cref="KingSlots"/>).</summary>
        public static readonly PieceKind[] RowPieces = { PieceKind.Pawn, PieceKind.Knight, PieceKind.Bishop, PieceKind.Rook, PieceKind.Queen, PieceKind.King };

        // A change's first number: 0..23 a slot (row * Slots + slot, its value the skill), then these.
        public const int OpStage = Rows * Slots;          // 24..29: a row's stage (its value 1..3)
        public const int OpSystem = OpStage + Rows;       // 30: the system (1..3)
        public const int OpPreset = OpSystem + 1;         // 31: one of the loadouts that come with the game (Preset)
        public const int OpHostOnly = OpPreset + 1;       // 32: only the manager changes it (1) or everyone (0)
        public const int OpSlots = OpHostOnly + 1;        // 33: how many of the normal slots play (1..3, several a piece)
        public const int OpSupport = OpSlots + 1;         // 34: the support slot (G) plays (1) or not (0)
        // The skill test's options (2026-11-27, the user: "궁극기 - on/off", "스킬 쿨타임 - 기본/50%감소/25%감소/없음",
        // "스킬 해금 치트 - f/e/r"), the room manager's like the ones above.
        public const int OpUlt = OpSupport + 1;           // 35: the ultimate's slot (Q) plays (1) or not (0)
        public const int OpCooldown = OpUlt + 1;          // 36: the cooldowns' step (0 as they are, 1 half, 2 a quarter, 3 none)
        // R965 (the user 2026-11-30: "스킬 해금 타이밍 옵션도 기본은 처음부터 2개 다 열리는걸로 하면서 '1차 오프닝-미니게임/2차
        // 미들-미니게임', '앞이랑 동일하되 폰은 스킬 3개+1개는 처음부터'"): the cheat of a bit a slot became the slots' unlock
        // timing (unlockTiming), the same number.
        public const int OpUnlock = OpCooldown + 1;           // 37: the slots' unlock timing (UnlockAtOnce, UnlockGames, UnlockPawnThree)
        /// <summary>Not a change to a loadout: the asker's piece becomes this one (its value: a PieceKind), the skill
        /// test's piece cheat ("기물 변경 - 폰/비숍/나이트/룩/퀸"); the course makes it.</summary>
        public const int OpPiece = OpUnlock + 1;          // 38
        /// <summary>The gauge cheat (2026-11-27, the user: "궁극기 게이지 바로 채워주는 치트도 있어야겠다. 스킬 쿨 0초로해도
        /// 궁극기를 써볼수가 없네"): the ultimate's gauge full at once (1) or filling as the game fills it (0).</summary>
        public const int OpGauge = OpPiece + 1;           // 39
        // R1251, the bishop's prayer (PawnRushPrayer), the room manager's like the ones above: a result in the draw or out of it
        // (its value the result's place 0..28, + 128 when it goes out), one result whatever is prayed for (its place + 1, 0 the
        // draw), whose list (PawnRushPrayer.SideAuto, SideBehind, SideAhead), and praying on the spot (0) or crawling (1).
        public const int OpPrayIn = OpGauge + 1;          // 40
        public const int OpPrayAlways = OpPrayIn + 1;     // 41
        public const int OpPraySide = OpPrayAlways + 1;   // 42
        public const int OpPrayCrawl = OpPraySide + 1;    // 43
        /// <summary>Eight of the prayer's switches at once (its value their bits of <see cref="prayOut"/>): a kept setup played
        /// again in the manager's next room asks four things, not twenty-seven (<see cref="PrayOutOp"/>).</summary>
        public const int OpPrayOut = OpPrayCrawl + 1;     // 44..46, and 49
        /// <summary>What a prayer gives: <see cref="prayWay"/> (dy 2026-12-30: "지금 프로토타입에선 그냥 원하는 거 클릭해서 할 수 있도록 하면 좋을 것
        /// 같아").</summary>
        public const int OpPrayDraw = OpPrayOut + 3;      // 47
        /// <summary>Not a change to a loadout: the asker's bishop has picked this result (its place + 1). Any player's, not the
        /// manager's alone; the course gives it.</summary>
        public const int OpPrayPick = OpPrayDraw + 1;     // 48
        /// <summary>The fourth eight of the switches (<see cref="OpPrayOut"/>): the results 208 and on.</summary>
        public const int OpPrayOutLast = OpPrayPick + 1;  // 49
        /// <summary>How many eights of switches there are, and the change that sets the i-th.</summary>
        public const int PrayOutParts = 4;
        public static int PrayOutOp(int part) => part < 3 ? OpPrayOut + part : OpPrayOutLast;
        /// <summary>One of the prayer's options (not a slot's skill).</summary>
        public static bool PrayerOp(int op) => (op >= OpPrayIn && op <= OpPrayDraw) || op == OpPrayOutLast;

        /// <summary>A change to one of a piece's slots (each player's own since 2026-11-27).</summary>
        public static bool SlotOp(int op) => op >= 0 && op < OpStage;

        /// <summary>The cooldowns' factor at each step of <see cref="cooldownStep"/>: as they are, half, a quarter, none.</summary>
        public static readonly float[] CooldownFactors = { 1f, 0.5f, 0.25f, 0f };
        /// <summary>The slots' unlock timing (R965): every slot open from the start; the first normal slot (F) open once the
        /// team has cleared the opening mini-game and the second (E, and R) once it has cleared the middle one; the same, but
        /// the pawn has three slots - F from the start, E after the opening mini-game, R after the middle one.</summary>
        public const int UnlockAtOnce = 0, UnlockGames = 1, UnlockPawnThree = 2;

        /// <summary>The normal slots, F, E and R (the ultimate's, Q, apart): the most <see cref="slotCount"/> plays.</summary>
        public const int MaxNormal = Slots - 1;
        /// <summary>The game's slot count (SET4 1.1: two a character), a new loadout's and an older text's.</summary>
        public const int GameSlots = 2;

        public int system = One;
        public int[] slots = new int[Rows * Slots];
        public int[] stages = { 1, 1, 1, 1, 1, 1 };
        /// <summary>A room's: only its manager changes the loadout (everyone still sees it).</summary>
        public bool hostOnly;
        /// <summary>How many of the normal slots (F, E, R, from the first) play with several a piece: 1..3.</summary>
        public int slotCount = GameSlots;
        /// <summary>The support slot (G: the team's leader brings its last runner up, RagdollPawn.Support.cs) plays.</summary>
        public bool supportOn = true;
        /// <summary>The ultimate's slot (Q) plays.</summary>
        public bool ultOn = true;
        /// <summary>The cooldowns' step: 0 as they are, 1 half, 2 a quarter, 3 none (<see cref="CooldownFactors"/>).</summary>
        public int cooldownStep;
        /// <summary>When the normal slots open (<see cref="UnlockAtOnce"/>, <see cref="UnlockGames"/>,
        /// <see cref="UnlockPawnThree"/>; <see cref="GamesToOpen"/>). At once unless the room's manager picks another.</summary>
        public int unlockTiming = UnlockAtOnce;
        /// <summary>The gauge cheat: in the skill test the host keeps every ultimate's gauge full, again as soon as an
        /// ultimate is over (PawnRushCourseSkills). On unless the room's manager turns it off.</summary>
        public bool gaugeCheat = true;

        /// <summary>R1251: the prayer's results taken out of its draw, a bit a result (PawnRushPrayer.IndexOf).</summary>
        public int prayOut;
        /// <summary>R1251: the one result every prayer gives (a skill number), 0 the draw.</summary>
        public int prayAlways;
        /// <summary>R1251: whose list a prayer draws from (PawnRushPrayer.SideAuto: where everyone is decides).</summary>
        public int praySide;
        /// <summary>R1251: the bishop crawls on slowly while he prays (else he kneels where he is). Both to compare.</summary>
        public bool prayCrawl;
        /// <summary>R1251: what a prayer gives. <see cref="PrayAndPick"/> (dy 2026-12-30 20:16, the prototype): he prays, and of the
        /// steps he reached he picks one by click; <see cref="PrayAndDraw"/>: one of the step's is drawn, the gacha it was planned
        /// as; <see cref="PickAtOnce"/>: no praying, its key brings all twenty-seven up (to try them
        /// quickly). (<see cref="OpPrayDraw"/>, <see cref="OpPrayPick"/>.)</summary>
        public int prayWay;
        public const int PrayAndPick = 0, PrayAndDraw = 1, PickAtOnce = 2;
        public bool prayDraw => prayWay == PrayAndDraw;
        public bool prayFree => prayWay == PickAtOnce;

        /// <summary>A result is in the prayer's draw.</summary>
        public bool PrayIn(int id) => PawnRushPrayer.IsGift(id) && (prayOut & (1 << PawnRushPrayer.IndexOf(id))) == 0;

        /// <summary>The factor every cooldown is multiplied by (<see cref="cooldownStep"/>).</summary>
        public float CooldownFactor => CooldownFactors[cooldownStep < 0 ? 0 : cooldownStep > 3 ? 3 : cooldownStep];

        /// <summary>How many mini-games a piece's team must have cleared before this normal slot of it opens (0: open; the
        /// ultimate's and the support are never locked). The opening mini-game opens F, the middle one E and R; under
        /// <see cref="UnlockPawnThree"/> the pawn's F is open from the start, its E after the opening mini-game and its R
        /// after the middle one.</summary>
        public int GamesToOpen(PieceKind piece, int slot)
        {
            int timing = unlockTiming < UnlockAtOnce || unlockTiming > UnlockPawnThree ? UnlockAtOnce : unlockTiming;
            if (slot < 0 || slot >= MaxNormal || timing == UnlockAtOnce) return 0;
            if (timing == UnlockPawnThree && piece == PieceKind.Pawn) return slot;
            return slot == 0 ? 1 : 2;
        }

        public static int Row(PieceKind piece)
        {
            for (int i = 0; i < RowPieces.Length; i++)
                if (RowPieces[i] == piece) return i;
            return -1;
        }

        /// <summary>The slots a piece's row has (all four, whatever the system: Plays says which of them play).</summary>
        public int SlotCount => Slots;

        /// <summary>Whether a slot plays under this system: with several skills a piece the first <see cref="slotCount"/> of F,
        /// E and R and the ultimate's (Q); with one a piece and with the growing one, the first (F) and the ultimate's - since
        /// the sets 1안-a and 2안-a (11-21) every plan has its ultimate slot. The growing system's second slot is what the
        /// first grows into, not a slot of its own.</summary>
        public bool Plays(int slot) => slot >= 0 && slot < Slots && (slot == UltSlot ? ultOn : slot < NormalSlots);

        /// <summary>The same for one piece: the pawn plays three normal slots under <see cref="UnlockPawnThree"/> (R965).</summary>
        public bool Plays(PieceKind piece, int slot) => slot >= 0 && slot < Slots && (slot == UltSlot ? ultOn : slot < NormalSlotsOf(piece));

        /// <summary>How many normal slots play under this system (the ultimate's apart).</summary>
        public int NormalSlots => system == Many ? (slotCount < 1 ? 1 : slotCount > MaxNormal ? MaxNormal : slotCount) : 1;

        /// <summary>How many normal slots a piece plays: <see cref="NormalSlots"/>, but the pawn's three (F, E, R) with several
        /// skills a piece under <see cref="UnlockPawnThree"/> (R965: "폰은 스킬 3개").</summary>
        public int NormalSlotsOf(PieceKind piece) => system == Many && unlockTiming == UnlockPawnThree && piece == PieceKind.Pawn ? MaxNormal : NormalSlots;

        void Mend()
        {
            if (slots == null || slots.Length != Rows * Slots)
            {
                var fresh = new int[Rows * Slots];
                if (slots != null) Array.Copy(slots, fresh, Math.Min(slots.Length, fresh.Length));
                slots = fresh;
            }
            if (stages == null || stages.Length != Rows)
            {
                var fresh = new int[Rows];
                for (int i = 0; i < Rows; i++) fresh[i] = 1;
                if (stages != null) Array.Copy(stages, fresh, Math.Min(stages.Length, fresh.Length));
                stages = fresh;
            }
            if (system < One || system > Many) system = One;
            if (slotCount < 1 || slotCount > MaxNormal) slotCount = GameSlots;
            if (cooldownStep < 0 || cooldownStep > 3) cooldownStep = 0;
            if (unlockTiming < UnlockAtOnce || unlockTiming > UnlockPawnThree) unlockTiming = UnlockAtOnce;
            prayOut &= (1 << PawnRushPrayer.Count) - 1;
            if (!PawnRushPrayer.IsGift(prayAlways)) prayAlways = 0;
            if (praySide < PawnRushPrayer.SideAuto || praySide > PawnRushPrayer.SideAhead) praySide = PawnRushPrayer.SideAuto;
        }

        void CopyPrayerFrom(PawnRushLoadout other)
        {
            prayOut = other.prayOut;
            prayAlways = other.prayAlways;
            praySide = other.praySide;
            prayCrawl = other.prayCrawl;
            prayWay = other.prayWay;
        }

        /// <summary>The skill in a row's slot as the window shows it (every slot, whatever the system).</summary>
        public int Raw(int row, int slot)
        {
            Mend();
            return row < 0 || row >= Rows || slot < 0 || slot >= Slots ? 0 : slots[row * Slots + slot];
        }

        public void Set(int row, int slot, int id)
        {
            Mend();
            if (row < 0 || row >= Rows || slot < 0 || slot >= Slots) return;
            slots[row * Slots + slot] = id < 0 ? 0 : id;
        }

        /// <summary>The skill a piece plays in a slot now (none in a slot the system does not play, none for a piece without a
        /// row). With the growing system a skill in the row's second slot is what the first grows into from stage 2 (the
        /// skill pool's plan 2: "처음 → 나중"; the set 2안-a: the middlegame shape, then the endgame's); with none there the
        /// first one plays at every stage, as before. <paramref name="stage"/>: a piece's own stage (a team past its second
        /// mini-game), 0 for the row's.</summary>
        public int Skill(PieceKind piece, int slot, int stage = 0)
        {
            if (!Plays(piece, slot)) return 0;
            int row = Row(piece);
            if (system == Grow && slot == 0 && (stage > 0 ? stage : Stage(piece)) >= 2)
            {
                int grown = Raw(row, 1);
                if (grown != 0) return grown;
            }
            return Raw(row, slot);
        }

        /// <summary>The king's row holds a skill in a slot he plays now: he plays his slots. Empty: his call, as it was.</summary>
        public bool KingSlots
        {
            get
            {
                for (int k = 0; k < SlotCount; k++)
                    if (Skill(PieceKind.King, k) != 0) return true;
                return false;
            }
        }

        /// <summary>The slot a piece plays a skill in now (or a variant of it, PawnRushSkillIds.BaseOf), or -1.</summary>
        public int SlotOf(PieceKind piece, int id, int stage = 0)
        {
            if (id == 0) return -1;
            for (int k = 0; k < SlotCount; k++)
            {
                int there = Skill(piece, k, stage);
                if (there == id || (there != 0 && PawnRushSkillIds.BaseOf(there) == id)) return k;
            }
            return -1;
        }

        /// <summary>The stage a piece's skill is at: 1..3 with the growing system, 1 otherwise.</summary>
        public int Stage(PieceKind piece)
        {
            Mend();
            int row = Row(piece);
            if (system != Grow || row < 0) return 1;
            return stages[row] < 1 ? 1 : stages[row] > 3 ? 3 : stages[row];
        }

        public void SetStage(int row, int stage)
        {
            Mend();
            if (row >= 0 && row < Rows) stages[row] = stage < 1 ? 1 : stage > 3 ? 3 : stage;
        }

        public void CopyFrom(PawnRushLoadout other)
        {
            if (other == null) return;
            other.Mend();
            Mend();
            system = other.system;
            hostOnly = other.hostOnly;
            slotCount = other.slotCount;
            supportOn = other.supportOn;
            ultOn = other.ultOn;
            cooldownStep = other.cooldownStep;
            unlockTiming = other.unlockTiming;
            gaugeCheat = other.gaugeCheat;
            CopyPrayerFrom(other);
            Array.Copy(other.slots, slots, slots.Length);
            Array.Copy(other.stages, stages, stages.Length);
        }

        /// <summary>Everything but the slots (the room's rules over a player's own slots, 2026-11-27).</summary>
        public void CopyRulesFrom(PawnRushLoadout other)
        {
            if (other == null) return;
            other.Mend();
            Mend();
            system = other.system;
            hostOnly = other.hostOnly;
            slotCount = other.slotCount;
            supportOn = other.supportOn;
            ultOn = other.ultOn;
            cooldownStep = other.cooldownStep;
            unlockTiming = other.unlockTiming;
            gaugeCheat = other.gaugeCheat;
            CopyPrayerFrom(other);
            Array.Copy(other.stages, stages, stages.Length);
        }

        /// <summary>The slots alone, as bytes (a player's own over a match).</summary>
        public void CopySlotsFrom(PawnRushLoadout other)
        {
            if (other == null) return;
            other.Mend();
            Mend();
            Array.Copy(other.slots, slots, slots.Length);
        }

        /// <summary>May this change be made by a player who is the room's manager or is not? Locking is the manager's
        /// alone; a locked loadout is the manager's to change.</summary>
        public bool Allows(int op, bool manager) => manager || (!hostOnly && op != OpHostOnly);

        /// <summary>One change (see the Op numbers). False when it is no change, or not one at all.</summary>
        public bool Apply(int op, int value)
        {
            Mend();
            if (op >= 0 && op < OpStage)
            {
                if (value < 0 || value > 255 || slots[op] == value) return false;
                slots[op] = value;
                return true;
            }
            if (op >= OpStage && op < OpSystem)
            {
                int stage = value < 1 ? 1 : value > 3 ? 3 : value;
                if (stages[op - OpStage] == stage) return false;
                stages[op - OpStage] = stage;
                return true;
            }
            switch (op)
            {
                case OpSystem:
                    if (value < One || value > Many || system == value) return false;
                    system = value;
                    return true;
                case OpPreset:
                {
                    // The slots only: the system, the stages and the lock stay as they are.
                    if (value < 0 || value >= Presets) return false;
                    var preset = Preset(value);
                    bool changed = false;
                    for (int i = 0; i < slots.Length; i++)
                    {
                        changed |= slots[i] != preset.slots[i];
                        slots[i] = preset.slots[i];
                    }
                    return changed;
                }
                case OpHostOnly:
                    if (hostOnly == (value != 0)) return false;
                    hostOnly = value != 0;
                    return true;
                case OpSlots:
                    // Several a piece, the first so many of F, E and R (one a piece is one slot already).
                    if (value < 1 || value > MaxNormal || (system == One && value == 1) || (system == Many && slotCount == value)) return false;
                    system = Many;
                    slotCount = value;
                    return true;
                case OpSupport:
                    if (supportOn == (value != 0)) return false;
                    supportOn = value != 0;
                    return true;
                case OpUlt:
                    if (ultOn == (value != 0)) return false;
                    ultOn = value != 0;
                    return true;
                case OpCooldown:
                    if (value < 0 || value > 3 || cooldownStep == value) return false;
                    cooldownStep = value;
                    return true;
                case OpUnlock:
                    if (value < UnlockAtOnce || value > UnlockPawnThree || unlockTiming == value) return false;
                    unlockTiming = value;
                    return true;
                case OpGauge:
                    if (gaugeCheat == (value != 0)) return false;
                    gaugeCheat = value != 0;
                    return true;
                case OpPrayIn:
                {
                    int index = value & 127;
                    if (value < 0 || value > 255 || index >= PawnRushPrayer.Count) return false;
                    int to = value >= 128 ? prayOut | (1 << index) : prayOut & ~(1 << index);
                    if (to == prayOut) return false;
                    prayOut = to;
                    return true;
                }
                case OpPrayAlways:
                    if (value < 0 || value > PawnRushPrayer.Count || prayAlways == PawnRushPrayer.IdOf(value - 1)) return false;
                    prayAlways = PawnRushPrayer.IdOf(value - 1);
                    return true;
                case OpPraySide:
                    if (value < PawnRushPrayer.SideAuto || value > PawnRushPrayer.SideAhead || praySide == value) return false;
                    praySide = value;
                    return true;
                case OpPrayCrawl:
                    if (prayCrawl == (value != 0)) return false;
                    prayCrawl = value != 0;
                    return true;
                case OpPrayDraw:
                    if (value < PrayAndPick || value > PickAtOnce || prayWay == value) return false;
                    prayWay = value;
                    return true;
                case OpPrayOut:
                case OpPrayOut + 1:
                case OpPrayOut + 2:
                case OpPrayOutLast:
                {
                    int shift = op == OpPrayOutLast ? 24 : 8 * (op - OpPrayOut);
                    int bits = ((prayOut & ~(0xFF << shift)) | ((value & 0xFF) << shift)) & ((1 << PawnRushPrayer.Count) - 1);
                    if (value < 0 || value > 255 || bits == prayOut) return false;
                    prayOut = bits;
                    return true;
                }
                default:
                    return false;
            }
        }

        public bool Same(PawnRushLoadout other) => other != null && Encode() == other.Encode();

        /// <summary>As one line of text: the system, the twenty-four slots, the six stages, whether only the manager
        /// changes it, the slot count, whether the support plays, whether the ultimate plays, the cooldowns' step, the
        /// slots' unlock timing (the unlock cheat's bits before R965), the gauge cheat and the prayer's options (R1251).</summary>
        public string Encode()
        {
            Mend();
            return system + "|" + string.Join(",", slots) + "|" + string.Join(",", stages) + "|" + (hostOnly ? "1" : "0")
                   + "|" + slotCount + "|" + (supportOn ? "1" : "0") + "|" + (ultOn ? "1" : "0") + "|" + cooldownStep + "|" + unlockTiming + "|" + (gaugeCheat ? "1" : "0")
                   + "|" + prayOut + "," + prayAlways + "," + praySide + "," + (prayCrawl ? "1" : "0") + "," + prayWay;
        }

        /// <summary>From <see cref="Encode"/>'s text; anything that is not one is the game as it is.</summary>
        public static PawnRushLoadout Decode(string text)
        {
            var result = Preset(0);
            if (string.IsNullOrEmpty(text)) return result;
            var parts = text.Split('|');
            // (Three parts: a text from before the lock was there; four, from before the slot count and the support's switch,
            // which read as the game's two slots and the support on.)
            // (Six parts: a text from before the skill test's options, which read as the ultimate on, the cooldowns as they are
            // and every slot open; nine, from before the gauge cheat, which reads as on; ten, from before the prayer.)
            if ((parts.Length != 3 && parts.Length != 4 && parts.Length != 6 && parts.Length != 9 && parts.Length != 10 && parts.Length != 11) || !int.TryParse(parts[0], out int system) || system < One || system > Many) return result;
            int count = GameSlots;
            if (parts.Length >= 6 && (!int.TryParse(parts[4], out count) || count < 1 || count > MaxNormal || (parts[5] != "0" && parts[5] != "1"))) return result;
            int cooldown = 0, unlock = UnlockAtOnce;
            if (parts.Length >= 9 && ((parts[6] != "0" && parts[6] != "1") || !int.TryParse(parts[7], out cooldown) || cooldown < 0 || cooldown > 3
                                      || !int.TryParse(parts[8], out unlock) || unlock < 0 || unlock > 7)) return result;
            // (Before R965 the ninth part was the unlock cheat's bits, 0..7: any past the timings reads as open at once.)
            if (unlock > UnlockPawnThree) unlock = UnlockAtOnce;
            if (parts.Length >= 10 && parts[9] != "0" && parts[9] != "1") return result;
            int prayOut = 0, prayAlways = 0, praySide = 0;
            bool prayCrawl = false;
            int prayWay = PrayAndPick;
            if (parts.Length == 11)
            {
                var pray = parts[10].Split(',');
                // (Four: from the first day, before picking.)
                if ((pray.Length != 4 && pray.Length != 5) || !int.TryParse(pray[0], out prayOut) || !int.TryParse(pray[1], out prayAlways) || !int.TryParse(pray[2], out praySide)
                    || (pray[3] != "0" && pray[3] != "1") || (pray.Length == 5 && (!int.TryParse(pray[4], out prayWay) || prayWay < PrayAndPick || prayWay > PickAtOnce))) return result;
                prayCrawl = pray[3] == "1";
            }
            var slotTexts = parts[1].Split(',');
            var stageTexts = parts[2].Split(',');
            // Older texts: three slots a row (F, E, Q: before the queen's third key, R), and before that five rows (before
            // the king had one; his row stays empty). A three-slot row's Q slot is the ultimate's now, so a skill keeps its
            // key; R stays empty.
            int perRow = slotTexts.Length == Rows * Slots && stageTexts.Length == Rows ? Slots
                : (slotTexts.Length == Rows * 3 && stageTexts.Length == Rows) || (slotTexts.Length == (Rows - 1) * 3 && stageTexts.Length == Rows - 1) ? 3
                : 0;
            if (perRow == 0) return result;
            var read = new PawnRushLoadout
            {
                system = system, hostOnly = parts.Length >= 4 && parts[3] == "1", slotCount = count, supportOn = parts.Length < 6 || parts[5] == "1",
                ultOn = parts.Length < 9 || parts[6] == "1", cooldownStep = cooldown, unlockTiming = unlock, gaugeCheat = parts.Length < 10 || parts[9] == "1",
                prayOut = prayOut, prayAlways = prayAlways, praySide = praySide, prayCrawl = prayCrawl, prayWay = prayWay,
            };
            read.Mend();
            for (int i = 0; i < slotTexts.Length; i++)
            {
                if (!int.TryParse(slotTexts[i], out int id) || id < 0 || id > 255) return result;
                int slot = i % perRow;
                if (perRow == 3 && slot == 2) slot = UltSlot;
                read.slots[i / perRow * Slots + slot] = id;
            }
            for (int i = 0; i < stageTexts.Length; i++)
            {
                if (!int.TryParse(stageTexts[i], out int stage)) return result;
                read.stages[i] = stage < 1 ? 1 : stage > 3 ? 3 : stage;
            }
            return read;
        }

        /// <summary>The skill system a loadout that comes with the game is made for (the skill window switches to it with
        /// the sets): 1안-a and the old 1안 one a piece, 2안-a and the old 2안 the growing one, 3안-a and the old 3안 several;
        /// 0 for the others (the system stays as it is).</summary>
        public static int SystemOf(int preset) => preset == 9 || preset == 5 ? One : preset == 10 || preset == 7 ? Grow : preset == 8 || preset == 6 || preset == 11 || preset == 12 || preset == 13 || preset == 14 || preset == 15 || preset == 16 || preset == FirstPreset ? Many : 0;

        /// <summary>How many loadouts come with the game (<see cref="Preset"/>).</summary>
        public const int Presets = 18;

        /// <summary>The loadout that comes with the game for the 1st confirmed skills (R965): each piece's first two of
        /// <see cref="PawnRushSkillIds.Confirmed"/> in F and E, the pawn's third in R (it plays under
        /// <see cref="UnlockPawnThree"/>).</summary>
        public const int FirstPreset = 17;

        /// <summary>The loadout every Pawn Rush round starts with (R965, the team's meeting, the user 2026-11-30: "게임의 기본
        /// 셋팅은 스킬 슬롯 2개, 지원/궁극스킬 없음 으로 하고, 스킬 해금 타이밍 옵션도 기본은 처음부터 2개 다 열리는걸로"): the 1st
        /// confirmed skills (<see cref="FirstPreset"/>), several a piece, two normal slots, no support, no ultimate, every slot
        /// open from the start, the cooldowns as they are, no gauge cheat. A room's manager changes it in the skill tree.</summary>
        public static PawnRushLoadout GameDefault()
        {
            var p = Preset(FirstPreset);
            p.system = Many;
            p.slotCount = GameSlots;
            p.supportOn = false;
            p.ultOn = false;
            p.unlockTiming = UnlockAtOnce;
            p.cooldownStep = 0;
            p.gaugeCheat = false;
            return p;
        }

        /// <summary>R1227: the rows of a kept loadout that are still the game's earlier defaults, as they are in the game now -
        /// the bishop's pin and holy water (his F the cross rope since), the queen's Insolent and carpet (her E the eight-way
        /// shove since R1195). A row picked any other way stays. Asked once a PC, as its kept loadout is
        /// read (PawnRushSkillWindow.LoadSaved). True if a row changed.</summary>
        public bool RenewOldDefaults()
        {
            int bishop = Row(PieceKind.Bishop), queen = Row(PieceKind.Queen);
            bool changed = false;
            if (Raw(bishop, 0) == PawnRushSkillIds.PinBeam && Raw(bishop, 1) == PawnRushSkillIds.HolyWater4 && Raw(bishop, 2) == 0)
            {
                Set(bishop, 0, PawnRushSkillIds.CrossRope);
                changed = true;
            }
            if (Raw(queen, 0) == PawnRushSkillIds.Insolent && Raw(queen, 1) == PawnRushSkillIds.Procession && Raw(queen, 2) == 0)
            {
                Set(queen, 1, PawnRushSkillIds.RingShove);
                changed = true;
            }
            return changed;
        }

        /// <summary>The loadouts that come with the game: 0 the skills as they are (plan 1-가), 1 plan 1-나, 2 nothing
        /// in any slot, 3 the skill idea book's bundle A, 4 the kits' basic row (each piece's opening play:
        /// Docs/Skills/PAWN_RUSH_SKILL_KITS.md), 5 the skill pool's plan 1 (one skill a piece), 6 the pool's plan 3 (basic,
        /// mid, ultimate: its basic row in the first slots, its mid row in the second, the ultimates in Q's), 7 the pool's
        /// plan 2 (the first skill in the first slots, what each grows into in the second: the growing system plays it from
        /// stage 2), 8 the kits' second version (each piece's own mix of two or three, the queen's three, an ultimate each:
        /// the set 3안-a), 9 the set 1안-a (one skill a piece at the mid tier, and the ultimate), 10 the set 2안-a (one that
        /// grows from its middlegame shape to its endgame shape, and the ultimate), 11 the set 3안-b (two normal slots a
        /// piece, the queen's without her glide; the six driven ultimates), 12 the set 3판 (the user's own skills, two a
        /// piece of different grades, no ultimate), 13 to 15 the set 4판's bundles 가, 나 and 다 (two a piece, no ultimate), 16 the user's own ("JY").
        /// The king's row is empty (his call) in all but 4 to 11.</summary>
        public static PawnRushLoadout Preset(int which)
        {
            var p = new PawnRushLoadout();
            if (which == 2) return p;
            if (which == FirstPreset)
            {
                // The 1st confirmed skills (R965): every piece's in its order, as many as its slots take - the pawn's three
                // (F, E, R), the others' two (F, E).
                for (int i = 0; i < PawnRushSkillIds.Confirmed.Length && i < Rows; i++)
                {
                    var mine = PawnRushSkillIds.Confirmed[i];
                    var kind = RowPieces[i];
                    int take = kind == PieceKind.Pawn ? MaxNormal : GameSlots;
                    for (int k = 0; k < take && k < mine.Length; k++) p.slots[i * Slots + k] = mine[k];
                }
                return p;
            }
            if (which == 16)
            {
                // The ten the user wrote ("JY", USER_SKILLS 1장): the pawn's steps and rope, the knight's jump and stomp with
                // the back kick, the bishop's sword and pin beam, the rook's strongman and wall building; the queen as in 가.
                // The bow, the giant and the T wall wait in the list.
                int[] f = { PawnRushSkillIds.StepsDiag, PawnRushSkillIds.JumpStomp, PawnRushSkillIds.SwordThrow, PawnRushSkillIds.Strongman, PawnRushSkillIds.CrownToss, 0 };
                int[] e = { PawnRushSkillIds.RopePassant, PawnRushSkillIds.BackKick4, PawnRushSkillIds.PinBeam, PawnRushSkillIds.WallBuild, PawnRushSkillIds.Insolent, 0 };
                for (int row = 0; row < Rows; row++)
                {
                    p.slots[row * Slots] = f[row];
                    p.slots[row * Slots + 1] = e[row];
                }
                return p;
            }
            if (which == 15)
            {
                // The set 4판's third bundle (ROUND1 5장, 묶음 다, 11-26): two a piece on F and E. The rook's dive and its
                // falling tower side by side and the queen's carpet and throne side by side, to compare (ROUND1 6장: "비슷한
                // 것끼리 견주려고"; strength not balanced yet); the pawn, the knight and the bishop each with a basic
                // that waited in the list. The other three of the bundle (돼지, 룩 리프트, 퀸스 갬빗) wait in the list.
                int[] f = { PawnRushSkillIds.PromoCountdown, PawnRushSkillIds.Burrow, PawnRushSkillIds.SafetyPin, PawnRushSkillIds.RookDive, PawnRushSkillIds.Procession, 0 };
                int[] e = { PawnRushSkillIds.Pit, PawnRushSkillIds.BackKick4, PawnRushSkillIds.Censer, PawnRushSkillIds.Timber, PawnRushSkillIds.ThroneDrop, 0 };
                for (int row = 0; row < Rows; row++)
                {
                    p.slots[row * Slots] = f[row];
                    p.slots[row * Slots + 1] = e[row];
                }
                return p;
            }
            if (which == 14)
            {
                // The set 4판's second bundle (ROUND1 5장, 묶음 나, 11-26): two a piece on F and E, mixing grades (the queen
                // 초급 and 상급); no Q, no king. The other four of the bundle (향로, 퇴장!, 수평 룩, 영구 체크) wait in the list.
                int[] f = { PawnRushSkillIds.PoisonPawn, PawnRushSkillIds.ButtSlam, PawnRushSkillIds.Bell, PawnRushSkillIds.WallUp, PawnRushSkillIds.ScholarMate, 0 };
                int[] e = { PawnRushSkillIds.PawnStorm, PawnRushSkillIds.Neigh, PawnRushSkillIds.RainCloud, PawnRushSkillIds.Mower, PawnRushSkillIds.QueenSac4, 0 };
                for (int row = 0; row < Rows; row++)
                {
                    p.slots[row * Slots] = f[row];
                    p.slots[row * Slots + 1] = e[row];
                }
                return p;
            }
            if (which == 13)
            {
                // The set 4판's first bundle (ROUND1 5장, 묶음 가, 11-26): the two slots a piece the game has (the user: "각
                // 캐릭터당 스킬 슬롯은 2개고"), on F and E, of any grades; no Q, no king. The pawn's third (the pit) waits in
                // the list: any skill still goes in any slot (the skill window).
                int[] f = { PawnRushSkillIds.Trip4, PawnRushSkillIds.ForkBonk, PawnRushSkillIds.HolyWater4, PawnRushSkillIds.Charge4, PawnRushSkillIds.CrownToss, 0 };
                int[] e = { PawnRushSkillIds.Brick, PawnRushSkillIds.BackKick4, PawnRushSkillIds.Sermon, PawnRushSkillIds.StoneCap, PawnRushSkillIds.Insolent, 0 };
                for (int row = 0; row < Rows; row++)
                {
                    p.slots[row * Slots] = f[row];
                    p.slots[row * Slots + 1] = e[row];
                }
                return p;
            }
            if (which == 12)
            {
                // KITS 6.12 (11-23): F and E only, Q empty (no ultimate, so no team gauge); the king's row empty (no king in
                // Pawn Rush). 6.13 (11-24): two a piece of different grades (numbers only, nothing on the screen) - the pawn
                // and the knight get a basic on E (the two steps, the back kick); the bishop has its swords and both its
                // basics, the stone (E) and the holy water (R), until the user picks one of them after playing them.
                int[] f = { PawnRushSkillIds.Bolas, PawnRushSkillIds.HighStomp, PawnRushSkillIds.HolySwords, PawnRushSkillIds.RollShort, PawnRushSkillIds.QueenStar, 0 };
                int[] e = { PawnRushSkillIds.TwoSteps, PawnRushSkillIds.BackKick, PawnRushSkillIds.StoneThrow, PawnRushSkillIds.TowerTrap, PawnRushSkillIds.CheckChain, 0 };
                for (int row = 0; row < Rows; row++)
                {
                    p.slots[row * Slots] = f[row];
                    p.slots[row * Slots + 1] = e[row];
                }
                p.slots[Row(PieceKind.Bishop) * Slots + 2] = PawnRushSkillIds.HolyWater;
                return p;
            }
            if (which == 11)
            {
                // KITS 6.9 (11-22, the standard now): 3안-a's skills, two a piece - the queen's series of checks (F, 16 s) and
                // eight lines (E, 40 s) - and the six driven ultimates on Q. 3안-a keeps the team ultimates to compare with.
                int[] f = { PawnRushSkillIds.SteeredSteps, PawnRushSkillIds.BentLeap, PawnRushSkillIds.FlankShot, PawnRushSkillIds.ChainBehind, PawnRushSkillIds.SeriesB, PawnRushSkillIds.KingStep };
                int[] e = { PawnRushSkillIds.ChaseAway, PawnRushSkillIds.Fork, PawnRushSkillIds.SnipeHigh, PawnRushSkillIds.WallCharge, PawnRushSkillIds.EightB, PawnRushSkillIds.KingSummon };
                int[] q = { PawnRushSkillIds.PromotionRun, PawnRushSkillIds.Nightmare, PawnRushSkillIds.GreatDiagonal, PawnRushSkillIds.RookRoll, PawnRushSkillIds.QueenDescent, PawnRushSkillIds.KingWalk };
                for (int row = 0; row < Rows; row++)
                {
                    p.slots[row * Slots] = f[row];
                    p.slots[row * Slots + 1] = e[row];
                    p.slots[row * Slots + UltSlot] = q[row];
                }
                return p;
            }
            if (which == 9 || which == 10)
            {
                // KITS 6.9: the sets 1안-a (one normal slot) and 2안-a (the first slot's middlegame shape, the second its
                // endgame shape); the same ultimates as 3안-a.
                int[] mid = which == 9
                    ? new[] { PawnRushSkillIds.StepsMid, PawnRushSkillIds.LeapFork, PawnRushSkillIds.SnipeMid, PawnRushSkillIds.WallMid, PawnRushSkillIds.SeriesQuick, PawnRushSkillIds.SummonQuick }
                    : new[] { PawnRushSkillIds.SteeredSteps, PawnRushSkillIds.BentLeap, PawnRushSkillIds.FlankShot, PawnRushSkillIds.FileCharge, PawnRushSkillIds.Check, PawnRushSkillIds.KingStep };
                int[] end = which == 9 ? new int[Rows]
                    : new[] { PawnRushSkillIds.PassedPawn, PawnRushSkillIds.LeapFork, PawnRushSkillIds.LongSnipe, PawnRushSkillIds.WallCharge, PawnRushSkillIds.SeriesQuick, PawnRushSkillIds.KingEscort };
                int[] ult = { PawnRushSkillIds.PassantBang, PawnRushSkillIds.KnightTour, PawnRushSkillIds.GreekGift, PawnRushSkillIds.RankWall, PawnRushSkillIds.QueenDrop, PawnRushSkillIds.GeneralCall };
                for (int row = 0; row < Rows; row++)
                {
                    p.slots[row * Slots] = mid[row];
                    p.slots[row * Slots + 1] = end[row];
                    p.slots[row * Slots + UltSlot] = ult[row];
                }
                return p;
            }
            if (which == 8)
            {
                // KITS 6.0: the pawn, the knight and the king a basic and a mid, the bishop a basic and a high one, the rook a
                // mid and a high one, the queen all three (R her third key); the ultimate on Q.
                int[] f = { PawnRushSkillIds.SteeredSteps, PawnRushSkillIds.BentLeap, PawnRushSkillIds.FlankShot, PawnRushSkillIds.ChainBehind, PawnRushSkillIds.QueenGlide, PawnRushSkillIds.KingStep };
                int[] e = { PawnRushSkillIds.ChaseAway, PawnRushSkillIds.Fork, PawnRushSkillIds.SnipeHigh, PawnRushSkillIds.WallCharge, PawnRushSkillIds.CheckSeries, PawnRushSkillIds.KingSummon };
                // (The team's comeback six since 11-21; the first six are high-tier candidates in the skill tree.)
                int[] q = { PawnRushSkillIds.PassantBang, PawnRushSkillIds.KnightTour, PawnRushSkillIds.GreekGift, PawnRushSkillIds.RankWall, PawnRushSkillIds.QueenDrop, PawnRushSkillIds.GeneralCall };
                for (int row = 0; row < Rows; row++)
                {
                    p.slots[row * Slots] = f[row];
                    p.slots[row * Slots + 1] = e[row];
                    p.slots[row * Slots + UltSlot] = q[row];
                }
                p.slots[Row(PieceKind.Queen) * Slots + 2] = PawnRushSkillIds.EightLines;
                return p;
            }
            if (which == 6 || which == 7)
            {
                int[] first2 = which == 6
                    ? new[] { PawnRushSkillIds.SteeredSteps, PawnRushSkillIds.BentLeap, PawnRushSkillIds.FlankShot, PawnRushSkillIds.CastleOver, PawnRushSkillIds.ScholarThrust, PawnRushSkillIds.KingStep }
                    : new[] { PawnRushSkillIds.SteeredSteps, PawnRushSkillIds.BentLeap, PawnRushSkillIds.Fianchetto, PawnRushSkillIds.BackRank, PawnRushSkillIds.Check, PawnRushSkillIds.KingStep };
                int[] second = which == 6
                    ? new[] { PawnRushSkillIds.ChaseAway, PawnRushSkillIds.Fork, PawnRushSkillIds.Pin, PawnRushSkillIds.ChainBehind, PawnRushSkillIds.CheckSeries, PawnRushSkillIds.KingSummon }
                    : new[] { PawnRushSkillIds.ChaseAway, PawnRushSkillIds.Fork, PawnRushSkillIds.LongSnipe, PawnRushSkillIds.FileCharge, PawnRushSkillIds.CheckSeries, PawnRushSkillIds.KingRun };
                int[] third = which == 6
                    ? new[] { PawnRushSkillIds.Promote, PawnRushSkillIds.Smother, PawnRushSkillIds.LongDiagonal, PawnRushSkillIds.Chariot, PawnRushSkillIds.QueenSac, PawnRushSkillIds.KingMarch }
                    : new int[Rows];
                for (int row = 0; row < Rows; row++)
                {
                    p.slots[row * Slots] = first2[row];
                    p.slots[row * Slots + 1] = second[row];
                    p.slots[row * Slots + UltSlot] = third[row];
                }
                return p;
            }
            int[] first = which == 5
                ? new[] { PawnRushSkillIds.SteeredSteps, PawnRushSkillIds.BentLeap, PawnRushSkillIds.LongSnipe, PawnRushSkillIds.ChainBehind, PawnRushSkillIds.Check, PawnRushSkillIds.KingSummon }
                : which == 1
                ? new[] { PawnRushSkillIds.EnPassant, PawnRushSkillIds.Fork, PawnRushSkillIds.Pin, PawnRushSkillIds.Castling, PawnRushSkillIds.Check, 0 }
                : which == 3
                ? new[] { PawnRushSkillIds.TouchMove, PawnRushSkillIds.BackKick, PawnRushSkillIds.Ghost, PawnRushSkillIds.BackPush, PawnRushSkillIds.TwoHares, 0 }
                : which == 4
                ? new[] { PawnRushSkillIds.TwoSteps, PawnRushSkillIds.BentLeap, PawnRushSkillIds.Fianchetto, PawnRushSkillIds.Castling, PawnRushSkillIds.Check, PawnRushSkillIds.KingStep }
                : new[] { PawnRushSkillIds.TwoSteps, PawnRushSkillIds.TurnLeap, PawnRushSkillIds.CrossRope, PawnRushSkillIds.ChainPull, PawnRushSkillIds.RingShove, 0 };
            for (int row = 0; row < Rows; row++) p.slots[row * Slots] = first[row];
            return p;
        }
    }
}
