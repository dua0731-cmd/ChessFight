using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// 2026-12-06 (JY: "폰러시에서 만들던 궁극기 있잖아. 우선은 그걸로 넣어봐. 맵이 어두워지면서 쓰는 롱 다이애거널같은거 한
    /// 세트 만들어뒀잖아"): with the RushUlt switch (Expansion) Q plays the piece's Pawn Rush driven ultimate on its pawn -
    /// the knight's 나이트메어, the bishop's 롱 다이애거널, the rook's 룩앤롤, the queen's 여왕 강림, the king's 킹 워크 (since then
    /// the bishop's is 성검 소환 and the queen's 체크메이트 일섬, Sword Fight's own: see RushUltOf) - with
    /// Pawn Rush's own cast (the night, the aura, the banner: PawnRushSkillFx) and its own keys while it runs (the clicks and
    /// the jump: SwordFightPawn.SetInput hands them to the pawn, the right click through <see cref="CancelAim"/>). A stand-in
    /// until Sword Fight's own ultimates are designed. The match gives the pawns their Pawn Rush numbers
    /// (SwordFightMatch.Rush.cs); without them Q says no and spends nothing.
    /// Host only, like the rest of the ultimate. Nobody has seen it in Unity yet.
    /// </summary>
    public partial class SwordFightSkills
    {
        /// <summary>How long Q waits for the pawn to take its key (in the air with nowhere to go, staggered...): then
        /// nothing started and nothing is spent.</summary>
        const float RushStartWait = 0.3f;
        /// <summary>How long a right click is held down for the pawn (its drive reads the press's edge).</summary>
        const float RushRightHold = 0.12f;

        bool rushStarted, rushRightOwed;
        float rushRightUntil = -1f;

        /// <summary>The Pawn Rush ultimate a piece plays (0: none, the pawn).</summary>
        public static int RushUltOf(PieceKind piece)
        {
            switch (piece)
            {
                case PieceKind.Knight: return PawnRushSkillIds.Nightmare;
                // R1033 (사용자 12-08, previz video "비숍 궁극기는 이런식으로 할거야"): 성검 소환 (RagdollPawn.HolyDescent.cs).
                case PieceKind.Bishop: return PawnRushSkillIds.HolyDescent;
                case PieceKind.Rook: return PawnRushSkillIds.RookRoll;
                // R1030 (사용자 2027-01-01 "퀸은 목표 1.8로 잡아서 진행해"): 체크메이트 일섬 (RagdollPawn.CheckmateCut.cs), was 여왕 강림.
                case PieceKind.Queen: return PawnRushSkillIds.CheckmateCut;
                case PieceKind.King: return PawnRushSkillIds.KingWalk;
                default: return 0;
            }
        }

        /// <summary>Its name, as Pawn Rush calls it.</summary>
        public static string RushUltName(PieceKind piece)
        {
            int id = RushUltOf(piece);
            return id != 0 ? PawnRushSkillBook.Name(id) : "";
        }

        static readonly string[] ultLabels = new string[8];

        /// <summary>R1039: its name for Sword Fight's HUD - without Pawn Rush's notation in brackets ("성검 소환 (Bc1!!)" →
        /// "성검 소환"), the string table's key.</summary>
        public static string RushUltLabel(PieceKind piece)
        {
            int i = (int)piece;
            if (i < 0 || i >= ultLabels.Length) return RushUltName(piece);
            if (ultLabels[i] == null)
            {
                string name = RushUltName(piece);
                int cut = name.IndexOf(" (", System.StringComparison.Ordinal);
                ultLabels[i] = cut > 0 ? name.Substring(0, cut) : name;
            }
            return ultLabels[i];
        }

        /// <summary>Its keys while it runs, for the HUD.</summary>
        public static string RushUltHow(PieceKind piece)
        {
            switch (piece)
            {
                case PieceKind.Knight: return "좌클릭: 도약 · 공중에서 이동 키로 방향";
                case PieceKind.Bishop: return "조작 없음 · 사슬이 적을 가운데로 끌고 성검이 내려와요";
                case PieceKind.Rook: return "이동 키: 굴러가기 · 스페이스: 크게 튀기";
                case PieceKind.Queen: return "겨눈 쪽으로 세 번 베기 · 좌클릭: 베기";
                case PieceKind.King: return "좌클릭: 충격파 (3번) · 이동 키: 행진";
                default: return "";
            }
        }

        /// <summary>R1039: what a key row of the HUD's control column draws while the ultimate runs.</summary>
        public enum UltKey { None, LeftClick, RightClick, Move, Jump }

        static readonly (UltKey key, string text)[] ultKeysKnight = { (UltKey.LeftClick, "도약"), (UltKey.Move, "공중에서 방향") },
            ultKeysBishop = { (UltKey.None, "조작 없음") },
            ultKeysRook = { (UltKey.Move, "굴러가기"), (UltKey.Jump, "크게 튀기") },
            ultKeysQueen = { (UltKey.LeftClick, "베기 3번") },
            ultKeysKing = { (UltKey.LeftClick, "충격파 3번"), (UltKey.Move, "행진") },
            ultKeysNone = new (UltKey, string)[0];

        /// <summary>R1039 (the canvas's A안): the ultimate's keys as the control column's rows - a drawn mouse or key and a
        /// short word, as RushUltHow says them (the Korean is the string table's key).</summary>
        public static (UltKey key, string text)[] RushUltKeys(PieceKind piece)
        {
            switch (piece)
            {
                case PieceKind.Knight: return ultKeysKnight;
                case PieceKind.Bishop: return ultKeysBishop;
                case PieceKind.Rook: return ultKeysRook;
                case PieceKind.Queen: return ultKeysQueen;
                case PieceKind.King: return ultKeysKing;
                default: return ultKeysNone;
            }
        }

        /// <summary>A Pawn Rush ultimate of this piece's is under way (every PC: the host's stage, a client's <see cref="RushSeen"/>):
        /// the sword is put away meanwhile.</summary>
        public bool RushUltOn => SwordReworkNow.Has(SwordFeature.RushUlt) && (NetPuppet ? RushSeen : UltRush && UltStage != SfUlt.None);

        /// <summary>A client's: the pawn is playing its ultimate. 2027-01-01: read off the pawn's own skill, which comes with every
        /// snapshot; the match text that used to say it goes ten times a second, so the sword stayed in the hand up to 0.4 s into the
        /// ultimate and was as late coming back. The text still tells it when the pawn has not shown it yet.</summary>
        bool RushSeen
        {
            get
            {
                if (Pawn != null && Pawn.SkillRunning && Pawn.ActiveSkill == RushUltOf(Piece)) { rushWasSeen = true; return true; }
                return ultViewRunning && !rushWasSeen;
            }
        }
        bool rushWasSeen;   // the pawn has shown the one the match text speaks of (so the pawn tells its end too)

        /// <summary>The host's pawn drives it now: the clicks and the jump are the pawn's (SwordFightPawn.SetInput).</summary>
        public bool RushDriving => !NetPuppet && UltRush && UltStage != SfUlt.None;

        /// <summary>The right click held down for the pawn (the queen's sacrifice).</summary>
        public bool RushRight => RushDriving && Time.time < rushRightUntil;

        /// <summary>R1028 ⑰: this piece is busy with a skill or an ultimate of its own (the king's procession leaves it be, and
        /// lets a rider go that starts one: RagdollPawn.KingWalk.cs). Where the fight is judged.</summary>
        public static bool BusyPawn(RagdollPawn p)
        {
            for (int i = 0; i < All.Count; i++)
            {
                var s = All[i];
                if (s != null && s.Pawn == p)
                    return s.UltActive || s.Stage != SfStage.None && s.Stage != SfStage.Aim || s.EdgeStage != SfEdge.None && s.EdgeStage != SfEdge.Aim
                           || s.ThirdStage != SfThird.None;
            }
            return false;
        }

        /// <summary>Q: the pawn is handed its ultimate's key. False (nothing starts, nothing is spent) when it cannot be.</summary>
        bool StartRushUlt()
        {
            int id = RushUltOf(Piece);
            if (id == 0 || Pawn.PawnRushSkills == null || Pawn.SlotSkill(PawnRushLoadout.UltSlot) != id)
            {
                Say($"{Pawn.DisplayName}: 폰러시 궁극기가 아직 준비되지 않았어요");
                return false;
            }
            if (Pawn.SkillRunning) { Say($"{Pawn.DisplayName}: 다른 스킬을 쓰는 중"); return false; }
            // A click cut still going stops, as BeginUlt's.
            if (Fighter != null) Fighter.CancelSwing();
            Vector3 face = Flat(Pawn.Facing);
            UltDir = face.sqrMagnitude > 1e-4f ? face.normalized : Vector3.forward;
            UltAt = Pawn.Hips.position;
            UltSize = 0f;
            UltStage = SfUlt.Windup;
            UltTime = 0f;
            rushStarted = rushRightOwed = false;
            rushRightUntil = -1f;
            Pawn.PressUltKey();
            return true;
        }

        /// <summary>The step while it runs; false once it is over (or never took).</summary>
        bool StepRushUlt(bool press, float dt)
        {
            if (rushRightOwed)
            {
                rushRightOwed = false;
                rushRightUntil = Time.time + RushRightHold;
            }
            int id = RushUltOf(Piece);
            if (!rushStarted)
            {
                if (Pawn.SkillRunning && Pawn.ActiveSkill == id)
                {
                    // It took: the item (or the cooldown) is spent now.
                    rushStarted = true;
                    SpendUlt();
                    UltNext(SfUlt.Go);
                    Say($"{Pawn.DisplayName}: 궁극기 {RushUltName(Piece)}");
                    return true;
                }
                if (UltTime >= RushStartWait || Pawn.State != PawnState.Active)
                {
                    Say($"{Pawn.DisplayName}: 지금은 궁극기를 못 써요");
                    return false;
                }
                Pawn.PressUltKey();   // again until it takes (the pawn reads it in its own step, right after this one)
                return true;
            }
            return Pawn.SkillRunning && Pawn.ActiveSkill == id;
        }

        /// <summary>Over or called off (a ring-out, a host change, a new round): whatever the pawn still runs of it stops.</summary>
        void StopRushUlt()
        {
            if (Pawn != null)
            {
                Pawn.ClearUltKey();
                if (Pawn.SkillRunning) CutRush();
            }
            rushStarted = rushRightOwed = false;
            rushRightUntil = -1f;
        }

        /// <summary>A Pawn Rush skill the sword did not start (a key the pawn kept after Q gave up): dropped.</summary>
        void DropStrayRush()
        {
            if (UltStage == SfUlt.None && Pawn != null && Pawn.PawnRushSkills != null && Pawn.SkillRunning) CutRush();
        }

        /// <summary>The pawn's skill dropped from outside. Pawn Rush raises no end for that, so the screens' night and banner
        /// are ended here (as its own cut: UltEnd, count 1) rather than a second later when they notice.</summary>
        void CutRush()
        {
            Pawn.ResetSkill();
            RagdollPawn.RaiseSkillFx(new SkillFxEvent
            {
                kind = SkillFxKind.UltEnd, by = Pawn, at = Pawn.FeetPoint, dir = UltDir, count = 1,
            });
        }

        /// <summary>The sword's own input while it runs: no cut (the clicks are the pawn's); it moves as the pawn's drive
        /// lets it.</summary>
        PawnInput RushUltFilter(PawnInput raw)
        {
            raw.shove = raw.shoveHeld = false;
            return raw;
        }
    }
}
