using System.Collections.Generic;
using ChessFight.Game;
using ChessFight.Gameplay;
using ChessFight.Network;
using ChessFight.ProtectKing;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // R703 (the user's options 1 and 2, 2026-11-17 - a player left behind in an obstacle section has no way back;
    // "쉬워짐의 뜻은 장애물이 꺼진다기 보단 쉬운 길이 열리는거야. 예를들어 정원에 배를 건너는 파트에선 도개교같은 다리가
    // 내려와 길이 생기고, 대계단의 오징어게임 다리의 경우 길이 이어지던가 모두 정답 발판이 되는 식 ... 장애물이 꺼지는
    // 것도 괜찮은 것 같아"): the relief of an obstacle section, given once the mini-game after it has been cleared
    // (PawnRushRules.Relief; MiniGameSection.Rules.cs decides when). Two things happen in the section:
    //
    //   an easy way opens   the garden's boat crossing gets a bridge let down across the reservoir (the boats go);
    //                       the grand stair hall's glass stepping stones all hold.
    //   what strikes pawns  the garden's spin bars, geysers, sluice gates with their current and robot arms; the
    //   switches off        hall's rolling statues, falling chandeliers, falling pieces, pendulums, wind vents and
    //                       guard knights; the carriage yard's roaming teams and its slamming chest.
    //
    // R783 (the user 2026-11-23: the garden's boats went and no bridge was there to cross by, the carriage yard had
    // no easy way at all - "플레이어가 컨트롤 부담 없이 바로바로 건널 수 있도록 현재 구현된 모든 맵에 길을 기획하고
    // 만들어줘"): with the relief given a section is WALKED from its entry to its exit. What a pawn had to ride,
    // jump, time or push goes as well - the yard's two waterwheels, conveyor, storage rows, timber cranes and loft
    // hoists, the hall's jump pad and clock gate doors; the yard's final gate opens; the garden's drums and the
    // hall's floating stones come to rest - and ReliefWay lays decks over every gap and up every height that is
    // left (its plan, section by section, is there).
    //
    // R960 (the user 2026-11-30: "대연회장도 현재 버전으로 적용시켜주고 쉬운길 코스 짜서 판에 나오도록 적용시켜줘"): the
    // grand banquet hall, a round's middle obstacle option from now on, has its relief too - three gangways and what
    // stops for them (GrandBanquetHallBuilder.Relief.cs). There a thing stops where it belongs instead of going: the
    // lifts at the dais, the cloth on the table, the chandeliers hanging still
    // (Docs/PawnRush/PAWN_RUSH_RELIEF_WAYS_V2_PROPOSAL.md, rule 1).
    //
    // R1056 (the user's pick of R1055, 12-12: an easy way only where a beat stays hard once its obstacle stops - "배
    // 다리처럼 장애물이 멈춘다고 해서 쉽게 건너지 못하는 곳들을 위주로 기획하면 돼"): the royal water garden's two such beats
    // get their own easy way instead of a deck over them (GardenRelief): its drums settle and lotus leaves rise between
    // them, its boats row together into a pontoon that gold planks join. Its other beats are walked once their obstacle
    // has gone, as before.
    //
    // R1057 (the same pick, the carriage yard): its three such beats keep their machines and get them to carry instead
    // of a plank and two ramps over them (YardRelief): the giant waterwheel stops with its spokes clear and step boards
    // come down over its gap, the loft's hoists sit 4 s at each end, the lifting waterwheel turns a quarter turn at a
    // time as a noria with four buckets walked into and out of. Its other beats are walked once their obstacle has gone.
    //
    // R1058 (the same pick, the grand stair hall): its three such beats get a way of the hall's own instead of the decks
    // and the ramp over them (HallRelief): small marble stones come up into the gaps of the floating stones, the jump
    // pad sinks level with the north landing and throws onto gold pads that come up on the dive landings, pad to pad to
    // CP4, and the glass stones spread their gold over the gaps round them into one floor. Its other beats are walked
    // once their obstacle has gone.
    //
    // R1059 (the same pick, the grand banquet hall): its six such beats keep their carriers and get them to carry gently
    // instead of R960's gangways, the king's stair, the stage stair and the lamplighters' walk (GrandBanquetHallBuilder.
    // Relief.cs): the waiters walk and stand, one with his tray lifted to the long table; the cloche lifts stand open 6 s;
    // the waltz stands at the dais and the rostrum while the queen there lets a gold gate down; the small kettledrum aims
    // at the big one's middle; wafers and spun sugar wind up the chocolate fountain to the loft; the chandeliers stop
    // 2.5 s at each end of their swings (LooseChandeliers). Its tablecloth trick just ends.
    //
    // Every PC does this for itself when it sees the mini-game cleared (the cleared flags are the host's), so nothing
    // more is sent; a thing switched off is its object made inactive.
    public static class SectionRelief
    {
        // R1025 (the 12-07 test: "나올 때 예고 후 나오기"): how long who is in the section (R1237; it was every screen) is told before the easy way opens
        // (MiniGameSection.Rules, SectionReliefNotice.Warn) - time to step off where a deck will lie.
        public const float WarnSeconds = 5f;

        // R1131: the easy ways open as well as the eagles come (the editor checks of the easy ways set it; the game leaves
        // it off - the eagles come instead).
        public static bool EasyWays;

        static readonly HashSet<PawnRushSection> done = new HashSet<PawnRushSection>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => done.Clear();

        public static bool Given(PawnRushSection section) => section != null && done.Contains(section);

        // Once a section. Returns what it did, for the log and the test ("" for nothing to do).
        public static string Apply(PawnRushSection section)
        {
            if (section == null || done.Contains(section)) return "";
            done.Add(section);
            int off = 0, ways = 0;

            // What strikes pawns: off.
            off += Off<GardenSpinBarFit>(section);
            off += Off<GardenGeyser>(section);
            off += Off<RobotSweep>(section);
            off += Off<WaterCurrent>(section);
            foreach (var span in section.GetComponentsInChildren<ObstacleSpan>(true))
                if (span.name.StartsWith("Sluice gate") && span.gameObject.activeSelf) { span.gameObject.SetActive(false); off++; }
            off += Off<RollingSpawner>(section);
            off += Off<ChandelierRain>(section);
            off += Off<FallingChessPiece>(section);
            off += Off<AirVent>(section);
            off += Off<KnightCavalryCharge>(section);
            foreach (var swing in section.GetComponentsInChildren<PendulumSwing>(true))
            {
                // The whole pendulum: its frame stands a level above the swinging head.
                var context = swing.GetComponentInParent<ObstacleContext>(true);
                var whole = context != null ? context.gameObject : swing.gameObject;
                if (whole.activeSelf) { whole.SetActive(false); off++; }
            }
            off += Off<CarriageFleet>(section);
            off += Off<SlamChest>(section);
            // R783: what a walk through the section still met. (R1057: not the yard's two waterwheels and its loft hoists
            // any more - they carry, YardRelief.)
            off += Off<CargoConveyor>(section);
            off += Off<StackRow>(section);
            // (R1175: not the timber cranes any more - their rafts are the way over the log pond, and lie still, YardRelief.)
            // (R1058: not the grand stair hall's - it throws onto the gold pads, HallRelief.)
            bool hall = section.Id == ReliefWay.Hall;
            foreach (var context in section.GetComponentsInChildren<ObstacleContext>(true))
                if (context.name.Contains("Jump pad") && !(hall && context.name == HallRelief.JumpPadName) && context.gameObject.activeSelf)
                {
                    context.gameObject.SetActive(false);
                    off++;
                }
            // The clock gate's two doors (they took turns to shut). (R1058: the hall's floating stones no longer come to rest
            // here for a deck over them - HallRelief settles them for its stone path; R1056: the garden's drums settle at
            // their own heights for the lotus path - GardenRelief.)
            foreach (var motion in section.GetComponentsInChildren<ObstacleMotion>(true))
                if ((motion.name == "Left gate" || motion.name == "Right gate") && motion.gameObject.activeSelf)
                {
                    motion.gameObject.SetActive(false);
                    off++;
                }
            // A gate that had to be pushed open (the yard's last) swings open by itself.
            foreach (var gate in section.GetComponentsInChildren<PushGate>(true))
                if (!gate.IsOpen && gate.GetComponent<ReliefOpen>() == null) { gate.gameObject.AddComponent<ReliefOpen>(); off++; }

            // R1233: the observatory's telescope stands open, for the eagles as for a walk.
            foreach (var cover in section.GetComponentsInChildren<TelescopeCover>(true)) if (!cover.Open) { cover.Relieve(); off++; }

            // R1131 (the user 12-21: "쉬운길 코스 대신 ... 독수리"): eagles come instead of the easy way (CourseEagles). The easy
            // ways below stay built for the checks that still look at them (EasyWays) and for going back.
            if (CourseEagles.On)
            {
                CourseEagles.Begin(section);
                ways++;
            }
            if (EasyWays || !CourseEagles.On)
            {
                // An easy way opens.
                foreach (var stones in section.GetComponentsInChildren<GuessBridge>(true)) { stones.Relieve(); ways++; }
                // R905: the grand banquet hall's chandeliers all hold (the fallen ones are wound back up). R1059: and stop 2.5 s
                // at each end of their swings.
                foreach (var loose in section.GetComponentsInChildren<LooseChandeliers>(true)) { loose.Relieve(); ways++; }
                ways += ReliefWay.Open(section);
                // R1056: the garden's lotus stepping path and pontoon (the reservoir's boats no longer go).
                if (section.Id == ReliefWay.Garden) ways += GardenRelief.Open(section);
                // R1057: the carriage yard's stopped wheel and step boards, slow hoists and noria (the planks and the ramps no
                // longer go there). Wherever those machines are.
                ways += YardRelief.Open(section);
                // R1058: the grand stair hall's stone path, gold jump pads and gold glass floor (after the glass stones' gold,
                // above; the decks and the ramp no longer go there).
                if (section.Id == ReliefWay.Hall) ways += HallRelief.Open(section);
                // R1059: the grand banquet hall's own easy way (GrandBanquetHallBuilder.Relief.cs) - its waiters, lifts, waltz,
                // small kettledrum and the fountain's wafers; its tablecloth trick ends. (R960's gangways and parked lifts, and
                // the checkpoints it moved to the king's stair, are gone.)
                if (section.Id == ReliefWay.BanquetHall)
                {
                    ways += GrandBanquetHallBuilder.Relieve(section, out int ended);
                    off += ended;
                }
            }

            string what = $"{section.DisplayName}: {(CourseEagles.On ? "독수리 · " : "")}쉬운 길 {ways}곳 · 꺼진 장애물 {off}개";
            Debug.Log("[PawnRush] 낙오자 구제 - " + what);
            SectionPlaytest.Mark("낙오자 구제");   // R1052: for a stop's "[끊김]" line
            if (off + ways > 0) SectionReliefNotice.Show(section);
            return what;
        }

        static int Off<T>(PawnRushSection section) where T : Component
        {
            int n = 0;
            foreach (var part in section.GetComponentsInChildren<T>(true))
                if (part.gameObject.activeSelf) { part.gameObject.SetActive(false); n++; }
            return n;
        }
    }

    // Says so for a few seconds: "○○ - 쉬운 길이 열렸습니다".
    // R1237 (the user 12-31: "자세한 안내는 그 구간에 있는 사람에게만 보이게 해줘"): only to a player whose own pawn is in that
    // section, for as long as it is there. One that comes into it later is told then, once.
    public sealed class SectionReliefNotice : MonoBehaviour
    {
        const float Seconds = 8f;   // R1131: 6 -> 8 s, the eagles' line is longer
        const float Look = .15f;    // s between two looks at where this PC's pawn is
        const float Away = 1.5f;    // s that a pawn may be out of the section's rooms (a jump, a fall) and still count as in it
        const double Late = 3;      // s past the time said that the countdown still waits (a client, for the host's word)
        static SectionReliefNotice current;

        sealed class Entry
        {
            public PawnRushSection Section;
            public double WarnAt = -1;          // coming, at this time of the obstacle clock (below 0: here already)
            public float Seen = -100f;          // when this PC's pawn was last in it
            public float Until = -1f;           // the line's end, once it has begun
        }

        readonly List<Entry> entries = new List<Entry>();
        float nextLook;

        static SectionReliefNotice Current()
        {
            if (current == null)
            {
                var go = new GameObject("Section relief notice");
                current = go.AddComponent<SectionReliefNotice>();
            }
            return current;
        }

        static Entry Of(PawnRushSection section)
        {
            var c = Current();
            c.entries.RemoveAll(e => e.Section == null);    // of a round long gone
            var found = c.entries.Find(e => e.Section == section);
            if (found == null) c.entries.Add(found = new Entry { Section = section });
            c.nextLook = 0f;
            return found;
        }

        // It is given: what to do with it.
        public static void Show(PawnRushSection section)
        {
            if (section == null) return;
            var e = Of(section);
            e.WarnAt = -1;
            e.Until = -1f;
        }

        // R1025: before it opens - "N초 뒤 쉬운 길이 열립니다" counting down to `at` on the obstacle clock (Show takes over).
        public static void Warn(PawnRushSection section, double at)
        {
            if (section != null) Of(section).WarnAt = at;
        }

        // R1237: not coming after all (nobody is left there).
        public static void Cancel(PawnRushSection section)
        {
            if (current != null) current.entries.RemoveAll(e => e.Section == section);
        }

        void Update()
        {
            if (entries.Count == 0 || Time.unscaledTime < nextLook) return;
            nextLook = Time.unscaledTime + Look;
            var me = MiniGameBase.LocalDriver;
            var target = me == null || me is Object o && o == null ? null : me.FollowTarget;
            if (target == null || LoadingScreenView.Showing) return;
            foreach (var e in entries)
            {
                if (e.Section == null || e.Section.BeatAt(target.position) == null) continue;
                e.Seen = Time.unscaledTime;
                if (e.WarnAt < 0 && e.Until < 0f) e.Until = Time.unscaledTime + Seconds;
            }
        }

        // The line for this PC now, or null.
        string Line(out float alpha)
        {
            alpha = 1f;
            foreach (var e in entries)
            {
                if (e.Section == null || Time.unscaledTime - e.Seen > Away) continue;
                string name = PawnRushSections.Words(Loc.T(e.Section.DisplayName));
                if (e.WarnAt >= 0)
                {
                    double left = e.WarnAt - ObstacleClock.Now;
                    if (left < -Late) continue;
                    int seconds = Mathf.Max(1, Mathf.CeilToInt((float)left));
                    return CourseEagles.On ? Loc.F("{1}초 뒤 {0}에 독수리가 데리러 옵니다", name, seconds) : Loc.F("{1}초 뒤 {0}에 쉬운 길이 열립니다", name, seconds);
                }
                if (Time.unscaledTime > e.Until) continue;
                float rest = e.Until - Time.unscaledTime;
                alpha = Mathf.Clamp01(rest / .6f) * Mathf.Clamp01((Seconds - rest) / .3f);
                // R1131: the eagles (CourseEagles) - what to do with them.
                return CourseEagles.On ? Loc.F("{0}에 독수리가 데리러 옵니다. 머리 위 독수리의 다리를 잡으면 구간 끝까지 데려다줍니다", name)
                                       : Loc.F("{0}에 쉬운 길이 열리고 장애물이 꺼졌습니다", name);
            }
            return null;
        }

        // R1185: the other notices' look (HudGlass.Notice), under the course's row: what comes, and what to do with it.
        void OnGUI()
        {
            if (Event.current.type != EventType.Repaint || entries.Count == 0 || LoadingScreenView.Showing) return;
            string line = Line(out float alpha);
            if (line == null) return;
            float s = HudGlass.Scale;
            // R1174: under the mini-game's card or rule while one is up (it was drawn over the rule), clear of the ranking list
            var said = new HudGlass.Said { Mark = CourseEagles.On ? HudGlass.Mark.Eagle : HudGlass.Mark.Flag };
            if (HudGlass.Split(line, out string first, out string second)) { said.Title = first; said.Line = second; }
            else said.Title = first;
            float room = HudRows.TopRoom;
            var size = HudGlass.NoticeSize(said, s, room);
            var was = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, alpha);
            HudGlass.Notice(said, new Rect((Screen.width - size.x) * .5f, HudRows.Down("eagles", HudRows.Eagles, 92f * s, size.y), size.x, size.y), s, room);
            GUI.color = was;
        }
    }
}
