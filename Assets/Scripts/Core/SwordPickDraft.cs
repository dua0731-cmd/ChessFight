using System;
using System.Collections.Generic;
using System.Globalization;

namespace ChessFight.Network
{
    // R624 (11-13, 사용자: "플레이어 찾기 후 매칭 스러운 걸 뭔가 추가 후 지금 소드파이트 기물 선택을 매칭으로 가지고 오고 싶어",
    // design A, picked from the canvas https://claude.ai/artifact/P4pMoyFbZdQrjixsfSfbNe): Sword Fight's piece pick moved out
    // of the match scene onto the entrance screen. From the moment the host starts the match (the room's "begun", on the
    // shared clock) every PC shows "매칭 완료!" with the two teams for FoundSeconds, then "기물을 선택하십시오" with the five
    // piece cards for PickSeconds while the match scene loads behind, then "우리 팀이 선택한 기물" until the start.
    //
    // Each player writes only its own pick, as Steam member data "pick" ("<piece>,<shared time>", SteamSession.PickSword),
    // so a change of host loses nothing (HANDOFF rule 15). Two teammates may take the same piece at nearly the same moment
    // before either sees the other's: the earlier pick keeps it (the lower id on a tie) and the other's card frees again,
    // the same answer on every PC. When the picks close (time up, or every player holds a piece) the players and bots
    // still without one get one of their side's pieces left, drawn from the match's seed (Final), as
    // SwordMatchRules.PickRest does in the scene. The scene's host puts that draw into the rules at the start
    // (SwordFightMatch.PresetPicks). Pure rules: SteamSession stores the values, the entrance screen and the scene ask here.
    public static class SwordPickDraft
    {
        // "매칭 완료!" (the two teams, VS) before the cards, and how long the cards stay open. R624 11-13 (사용자 "매칭 완료
        // 화면 좀 더 길게 해"): 3 -> 5 s.
        public const double FoundSeconds = 5.0, PickSeconds = 15.0;
        public const double CloseAt = FoundSeconds + PickSeconds;
        // R1236 (the 12-29 test film: a bishop was marked, the time ran out and the draw gave a queen): a player who has not
        // confirmed gets the piece their screen shows marked, sent this long before the close so that every PC has it by then.
        public const double AutoConfirmSeconds = 1.0;
        public static bool AutoConfirms(double sinceBegun) => sinceBegun >= CloseAt - AutoConfirmSeconds && sinceBegun < CloseAt;
        // A pick written this long before the match began is left over from an earlier round in the same room.
        public const double Stale = 1.0;

        public struct Entry
        {
            public ulong Id;
            public int Team;
            public bool Bot;
            // PieceKind.Pawn: no pick (yet).
            public PieceKind Piece;
            public double At;
        }

        public enum Stage { Found, Picking, Closed }

        public static bool Pickable(PieceKind piece) => Array.IndexOf(SwordMatchRules.Pickable, piece) >= 0;

        public static string Encode(PieceKind piece, double at) =>
            ((int)piece).ToString(CultureInfo.InvariantCulture) + "," + at.ToString("F3", CultureInfo.InvariantCulture);

        // False (and no pick) for an empty or broken text, or a piece that cannot be picked.
        public static bool Decode(string text, out PieceKind piece, out double at)
        {
            piece = PieceKind.Pawn;
            at = 0;
            if (string.IsNullOrEmpty(text)) return false;
            int comma = text.IndexOf(',');
            if (comma <= 0) return false;
            int kind;
            double time;
            if (!int.TryParse(text.Substring(0, comma), NumberStyles.Integer, CultureInfo.InvariantCulture, out kind)) return false;
            if (!double.TryParse(text.Substring(comma + 1), NumberStyles.Float, CultureInfo.InvariantCulture, out time)) return false;
            if (double.IsNaN(time) || double.IsInfinity(time) || kind < 0 || kind > 255 || !Pickable((PieceKind)kind)) return false;
            piece = (PieceKind)kind;
            at = time;
            return true;
        }

        // The seed of the leftover draw: the match room's id, folded.
        public static int Seed(ulong match) => (int)((match ^ (match >> 32)) & 0x7FFFFFFF) | 1;

        // A pick that counts this round: a human's, on a piece that can be picked, written once the match began.
        static bool Counts(Entry e, double begun) => !e.Bot && Pickable(e.Piece) && e.At >= begun - Stale;

        static int Order(Entry a, Entry b)
        {
            int c = a.At.CompareTo(b.At);
            return c != 0 ? c : a.Id.CompareTo(b.Id);
        }

        static int ById(Entry a, Entry b) => a.Id.CompareTo(b.Id);

        /// <summary>Who holds which piece now: the earliest pick of each piece on each side (the lower id on a tie).
        /// The players missing are still picking, or lost their piece to a teammate and pick again.</summary>
        public static Dictionary<ulong, PieceKind> Resolve(IList<Entry> entries, double begun)
        {
            var held = new Dictionary<ulong, PieceKind>();
            var picks = new List<Entry>();
            foreach (var e in entries) if (Counts(e, begun)) picks.Add(e);
            picks.Sort(Order);
            var taken = new HashSet<int>();
            foreach (var e in picks)
            {
                int key = (e.Team == 0 ? 0 : 1) * 256 + (int)e.Piece;
                if (!taken.Add(key)) continue;
                held[e.Id] = e.Piece;
            }
            return held;
        }

        /// <summary>Every human player holds a piece (bots are drawn at the close). False with no human at all.</summary>
        public static bool AllPicked(IList<Entry> entries, double begun)
        {
            var held = Resolve(entries, begun);
            bool any = false;
            foreach (var e in entries)
            {
                if (e.Bot) continue;
                any = true;
                if (!held.ContainsKey(e.Id)) return false;
            }
            return any;
        }

        public static Stage StageAt(double sinceBegun, bool allPicked)
        {
            if (sinceBegun < FoundSeconds) return Stage.Found;
            if (sinceBegun < CloseAt && !allPicked) return Stage.Picking;
            return Stage.Closed;
        }

        // Seconds left on the cards (PickSeconds before they open, 0 once the time is up).
        public static double Left(double sinceBegun) => Math.Max(0, Math.Min(PickSeconds, CloseAt - sinceBegun));

        /// <summary>Everyone's piece once the picks close: the picks held (Resolve), then everyone else - bots and players
        /// who never picked, in id order - one of the pieces left on their side drawn from the seed (more than five a side:
        /// the sixth doubles one up). The same on every PC that sees the same picks.</summary>
        public static Dictionary<ulong, PieceKind> Final(IList<Entry> entries, double begun, int seed)
        {
            var result = Resolve(entries, begun);
            var rest = new List<Entry>();
            foreach (var e in entries) if (!result.ContainsKey(e.Id)) rest.Add(e);
            rest.Sort(ById);
            var draw = new Random(seed);
            foreach (var e in rest)
            {
                var left = new List<PieceKind>();
                foreach (var p in SwordMatchRules.Pickable) if (!Holds(result, entries, e.Team, p)) left.Add(p);
                var pool = left.Count > 0 ? left : new List<PieceKind>(SwordMatchRules.Pickable);
                result[e.Id] = pool[draw.Next(pool.Count)];
            }
            return result;
        }

        static bool Holds(Dictionary<ulong, PieceKind> held, IList<Entry> entries, int team, PieceKind piece)
        {
            foreach (var e in entries)
            {
                PieceKind p;
                if ((e.Team == 0) == (team == 0) && held.TryGetValue(e.Id, out p) && p == piece) return true;
            }
            return false;
        }
    }

    /// <summary>Which of a Sword Fight piece's three skills: its F, its edge skill (named so though the queen's and the bishop's go from
    /// anywhere), its third.</summary>
    public enum SwordSlot : byte { Skill, Edge, Third }

    // The Sword Fight pieces' skill names, for the scene's HUD and the entrance screen's cards alike (R624: they were the
    // scene's own; SwordFightSkills.Name / EdgeName now read these).
    public static class SwordSkillNames
    {
        // 2027-01-01 (R1229): the keys the screens show for a piece's three skills, in their order, and which of the three each
        // is: the king's right click is his edge skill and his E the third (SwordThird.EdgeOnClick), the others' the other way round.
        public const string RightClick = "우클릭";
        public static readonly string[] Keys = { "F", "E", RightClick };
        public static SwordSlot Slot(PieceKind kind, int key) =>
            key <= 0 ? SwordSlot.Skill : key == 1 == SwordThird.EdgeOnClick(kind) ? SwordSlot.Third : SwordSlot.Edge;
        public static string Name(PieceKind kind, SwordSlot slot) => slot == SwordSlot.Third ? Third(kind) : slot == SwordSlot.Edge ? Edge(kind) : Skill(kind);
        public static string Line(PieceKind kind, SwordSlot slot) => slot == SwordSlot.Third ? ThirdLine(kind) : slot == SwordSlot.Edge ? EdgeLine(kind) : SkillLine(kind);

        // R1135: the piece's ultimate (Q) for the lobby's 기물 도감 - its name and its picture's file - told by RagdollLab, where
        // the ultimates are (PawnRushCodexRows).
        public static Func<PieceKind, (string name, string file)> Ultimate;

        // What it does, in one line, as SkillLine says the skills (REWORK_2026-12: R1027 to R1038).
        public static string UltimateLine(PieceKind kind)
        {
            switch (kind)
            {
                case PieceKind.King: return "몸이 커진 채 행진하며 왕관 충격파로 앞의 적을 날린다. 지나온 길을 밟은 우리 편은 뒤에 태운다";
                case PieceKind.Queen: return "세 번 베어 지나가고, 칼을 거두는 순간 칼자국이 한꺼번에 터져 적을 날린다. 칼자국이 많을수록 멀리 날아간다";
                case PieceKind.Rook: return "거대한 돌기둥이 되어 굴러다니며 부딪힌 적을 볼링 핀처럼 날린다";
                case PieceKind.Bishop: return "적의 발밑에서 사슬이 솟아, 피하지 못한 적을 판 가운데로 끌어와 거대한 성검으로 날린다";
                case PieceKind.Knight: return "클릭한 곳으로 거듭 높이 뛰어올라 적을 밟아 날린다";
                default: return "폰은 스킬이 없다";
            }
        }

        public static string Skill(PieceKind kind)
        {
            switch (kind)
            {
                case PieceKind.King: return "왕의 반격";
                case PieceKind.Queen: return "왕관 검진";
                case PieceKind.Rook: return "열린 파일 포격";
                case PieceKind.Bishop: return "두 칼 던지기";
                case PieceKind.Knight: return "포크 강하";
                default: return "(폰은 스킬 없음)";
            }
        }

        public static string Edge(PieceKind kind)
        {
            switch (kind)
            {
                case PieceKind.King: return "왕의 귀환";
                case PieceKind.Queen: return "암전";
                case PieceKind.Rook: return "성벽 붕괴";
                case PieceKind.Bishop: return "대각선 미끄럼";
                case PieceKind.Knight: return "벼랑 끝 역전";
                default: return "(폰은 스킬 없음)";
            }
        }

        // 2026-12-29 (SwordFeature.Third): the third skill, on the right click (the king's on E). The names are the plan's
        // (SKILL_REWORK_PLAN 13); the queen's is the third of her three new ones.
        public static string Third(PieceKind kind)
        {
            switch (kind)
            {
                case PieceKind.King: return "왕명";
                case PieceKind.Queen: return "장미 사슬검";
                case PieceKind.Rook: return "성채검";
                case PieceKind.Bishop: return "그림자 비숍";
                case PieceKind.Knight: return "달빛 행마";
                default: return "(폰은 스킬 없음)";
            }
        }


        public static string ThirdLine(PieceKind kind)
        {
            switch (kind)
            {
                case PieceKind.King: return "칼을 바닥에 내려쳐 갈라진 금이 닿은 적을 엎드리게 하고, 한 바퀴 크게 베어 밀쳐 낸다";
                case PieceKind.Queen: return "사슬이 된 검을 겨눈 방향으로 던져 처음 닿은 적을 휘감아 돌리며 앞으로 끌어온다";
                case PieceKind.Rook: return "탑만 한 칼로 앞 반원을 낮게 쓸어 옆으로 날린다. 뛰면 피한다";
                case PieceKind.Bishop: return "바닥으로 가라앉아 판 밑을 직접 움직이고, 누르면 그 자리에서 솟구치며 X자로 벤다";
                case PieceKind.Knight: return "ㄱ자로 세 번 번쩍이며 빠져나가고, 지나온 길이 한꺼번에 베인다";
                default: return "폰은 스킬이 없다";
            }
        }

        // R997 (12-03, the user: the codex should let players know the skills): one plain line each for the lobby's 기물 도감.
        // Says what the skill does to the enemy and the board, as the code does it.
        public static string SkillLine(PieceKind kind)
        {
            switch (kind)
            {
                // (2026-12-31: his guard stops skills too, on the shield: SwordThird.GuardShields.)
                case PieceKind.King: return "적의 칼은 막고 크게 베어 되받아치고, 스킬은 방패로 막기만 한다";
                case PieceKind.Queen: return "천천히 도는 빛의 검 여덟 자루가 다가온 적을 하나씩 쳐내고, 남은 검이 여덟 방향으로 날아간다";
                case PieceKind.Rook: return "앞으로 충격파를 쏘아 벽이나 기물에 막힐 때까지 한 줄을 민다";
                case PieceKind.Bishop: return "두 칼을 던져 겨눈 곳에서 X자로 베고, 맞은 적을 밀쳐 낸다";
                case PieceKind.Knight: return "고른 자리로 뛰어내려 그 앞 두 칸의 적을 맞혀 넘어뜨린다";
                default: return "폰은 스킬이 없다";
            }
        }

        public static string EdgeLine(PieceKind kind)
        {
            switch (kind)
            {
                case PieceKind.King: return "떨어질 때 칼을 벽에 박고 매달렸다가 다시 올라와 주위를 민다";
                case PieceKind.Queen: return "판 위의 적을 어둠에 가두고 그 옆에 나타난다. 갇힌 적에게는 붉은 눈과 휘두르는 칼만 보인다";
                case PieceKind.Rook: return "가장자리에서 그 쪽 바닥을 부숴 떨어뜨린다. 그 위의 자신도 떨어진다";
                // (2026-12-31: from anywhere on the board, SwordThird.EdgeAnywhere.)
                case PieceKind.Bishop: return "판 어디서나 E를 누르면 대각선 두 칸이 보이고, 한 번 더 누르면 그 칸까지 미끄러진다";
                case PieceKind.Knight: return "벼랑 끝에 몰리면 적 뒤로 뛰어넘어 벼랑 쪽으로 차 낸다";
                default: return "폰은 스킬이 없다";
            }
        }
    }
}
