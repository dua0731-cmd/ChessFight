using ChessFight.Gameplay;
using ChessFight.ProtectKing;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // R783 (the user 2026-11-23: "정원 맵이나 (배를 건너는 부분에서 배는 사라졌지만 건널 수 있는 다리가 없음) 마차뜰처럼
    // 쉬운 길 코스가 반영되지 않은 맵들이 있어. 뒤 미니게임구간이 클리어되면 발동되는 트리거가 발동되면 플레이어가 컨트롤
    // 부담 없이 바로바로 건널 수 있도록 현재 구현된 모든 맵에 길을 기획하고 만들어줘"): the easy way of a section's
    // relief (SectionRelief). With the relief given, a pawn WALKS the section from its entry to its exit: no jump, no
    // ride, no timing, nothing to push. What strikes or carries is switched off or stilled by SectionRelief; what is
    // left - water, a gap, a height only a lift or a jump reaches - gets a deck here: a walkway of boxes with a rail
    // either side, laid in the section's own frame along a line of points (a deck's top is the line).
    //
    // The three obstacle sections a mini-game follows (slots 1 and 3 of a round), measured in a copy of the project
    // (the ground under each route every half metre, R783's probe) and planned stretch by stretch:
    //
    //   the Royal Water Garden   the eight floating drums: stilled at their middle height and a causeway over them
    //                            from the west landing to the east one; the reservoir: a bridge from the boarding
    //                            quay to the gate yard (the boats go). R1056: neither any more - GardenRelief raises a
    //                            lotus stepping path between the drums and rows the boats into a pontoon.
    //   the Royal Carriage Yard  the giant waterwheel: gone, and the two walkways it cut are planked over; the
    //                            warehouse: the conveyor, the two storage rows, the timber cranes and the loft's
    //                            hoists gone, and one ramp from the crane yard up onto the loft, over the loading
    //                            bay and the mill pond where the lifting waterwheel stood, to the cliff's landing
    //                            (0 -> 8 m, 11 to 12 degrees); the final gate stands open. R1057: no deck any more -
    //                            YardRelief stops the giant wheel and lets step boards down over its gap, slows the
    //                            loft's hoists and makes the lifting wheel a noria with buckets.
    //   the Grand Stair Hall     the floating stones: stilled and decked over; the jump pad: gone, a ramp from the
    //                            north landing up to the first dive landing; the two dive gaps: decked; the glass
    //                            stones: a deck down their middle; the clock gate's doors: gone. R1058: no deck any
    //                            more - HallRelief raises small stones into the floating stones' gaps, sinks the jump
    //                            pad and raises gold pads on the dive landings that throw pad to pad, and spreads the
    //                            glass stones' gold over their gaps.
    //
    // The late obstacle slot (the war room, the Royal Library, the Royal Observatory) has no mini-game after it, so
    // no relief is ever given there and none is planned.
    //
    // A slope a pawn walks is 14 degrees at most (the grand stair's own walking slope; a 0.25 m step is a wall to the
    // ragdoll), so every ramp here is under 13. Decks lie 3 cm over the floors they join. Built on every PC when it
    // gives the relief, like the rest of it; nothing is sent.
    //
    // R784: what a span is walked on and held by - its deck's box and its two rail walls - is here and is not
    // drawn; what it looks like is its map's own (ReliefWay.Look.cs: a stone bridge in the garden, a timber gangway
    // in the yard, a marble gallery in the hall).
    //
    // R960 (the user 2026-11-30: "대연회장도 현재 버전으로 적용시켜주고 쉬운길 코스 짜서 판에 나오도록 적용시켜줘"): the
    // grand banquet hall is a round's middle obstacle option now and has its easy way - a walnut gangway from the
    // counter onto the long table, one up along the table to the east cloche lift (parked at the dais, its cloche
    // lifted off: the platter is the gangway's last step), and the king's stair from the dais's gallery up to the
    // front of the king's balcony (GrandBanquetHallBuilder.Relief.cs has the lines and what the hall's devices do).
    // For it a stretch may be railed on one side only and shut at its far end. (R1059: the hall has no deck any more -
    // its own carriers carry gently, GrandBanquetHallBuilder.Relief.cs.)
    public static partial class ReliefWay
    {
        public const string Garden = "Early_1-1_RoyalWaterGarden", Yard = "Early_1-2_RoyalCarriageYard", Hall = "Mid_2-1_GrandStairHall",
                            BanquetHall = "Mid_2-4_GrandBanquetHall";
        const float Lift = .03f, Thick = .3f, RailHigh = 1f, RailThick = .16f, Overlap = .35f;

        // Which sides of a span are railed, seen walking along its line: the left, the right, both.
        public const int NoRails = 0, LeftRail = 1, RightRail = 2, BothRails = 3;

        // The stretches of a section's easy way: the lines its decks are laid along (section frame, on the floors
        // they join - the decks' tops are Lift over them), their widths, which sides are railed, and whether the
        // far end of the last piece is shut with a rail across it.
        public struct Stretch
        {
            public string Name;
            public Vector3[] Line;
            public float Width;
            public int Sides;
            public bool Capped;

            // R1025: hung from the ceiling on chains (no trestles to what is under it): a way over moving things - the
            // banquet hall's dancers, its fountain - or over another way. See ReliefWay.Look's Timber.
            public bool Hung;

            public bool Rails => Sides != NoRails;

            public Stretch Hanging()
            {
                var copy = this;
                copy.Hung = true;
                return copy;
            }

            public Stretch(string name, float width, bool rails, params Vector3[] line)
            {
                Name = name;
                Width = width;
                Sides = rails ? BothRails : NoRails;
                Capped = false;
                Hung = false;
                Line = line;
            }

            public Stretch(string name, float width, int sides, bool capped, params Vector3[] line)
            {
                Name = name;
                Width = width;
                Sides = sides;
                Capped = capped;
                Hung = false;
                Line = line;
            }
        }

        public static Stretch[] Plan(string sectionId)
        {
            switch (sectionId)
            {
                case Garden:
                    // R1056: no deck any more - the drum causeway and the reservoir bridge gave way to the garden's own
                    // lotus stepping path and pontoon (GardenRelief).
                    return new Stretch[0];
                case Yard:
                    // R1057: no deck any more - the planks over the giant wheel's gap, the warehouse ramp, the loft crossing,
                    // the cliff ramp and the loft's north ramp gave way to the yard's own machines (YardRelief): the wheel
                    // stops and step boards come down, the hoists sit 4 s at each end, the lifting wheel is a noria.
                    return new Stretch[0];
                case Hall:
                    // R1058: no deck any more - the deck over the floating stones, the ramp from the north landing, the decks
                    // over the two dive gaps and the one down the glass stones gave way to the hall's own (HallRelief): a
                    // stone path, the jump pad and two gold pads throwing pad to pad, the glass spread into one floor.
                    return new Stretch[0];
                case BanquetHall:
                    // R1059: no deck any more - the counter's and the table's gangways, the king's stair and its landing,
                    // the buffet's gangway, the stage stair, the loft stile and the lamplighters' walk gave way to the hall's
                    // own (GrandBanquetHallBuilder.Relief.cs): the waiters stand and lift their trays, the lifts stand open
                    // longer, the waltz stands at its stops with gates down, wafers and sugar wind up the fountain to the loft,
                    // the chandeliers stop at the ends of their swings.
                    return new Stretch[0];
                default:
                    return new Stretch[0];
            }
        }

        public const string RootName = "Relief way (easy way)";

        // Lays the section's decks. Returns how many stretches (0 for a section with no plan).
        public static int Open(PawnRushSection section)
        {
            if (section == null) return 0;
            var plan = Plan(section.Id);
            if (plan.Length == 0) return 0;
            var root = new GameObject(RootName);
            root.transform.SetParent(section.transform, false);
            var look = LookOf(section.Id);
            foreach (var stretch in plan)
            {
                var group = new GameObject(stretch.Name);
                group.transform.SetParent(root.transform, false);
                for (int i = 0; i + 1 < stretch.Line.Length; i++)
                    Span(group.transform, "Span " + (i + 1), stretch.Line[i] + Vector3.up * Lift, stretch.Line[i + 1] + Vector3.up * Lift, stretch.Width,
                         stretch.Sides, stretch.Capped && i + 2 == stretch.Line.Length, look, stretch.Hung);
            }
            return plan.Length;
        }

        // R960: one more piece of a section's easy way, laid by the section itself after Open (the banquet hall's
        // threshold onto its parked lift): from a to b on the floors they join, in the section's own look.
        public static GameObject Lay(Transform parent, string sectionId, string name, Vector3 a, Vector3 b, float width, int sides) =>
            Span(parent, name, a + Vector3.up * Lift, b + Vector3.up * Lift, width, sides, false, LookOf(sectionId));

        // R960: a rail across a way (a wall RailHigh high, drawn as the section's rail), its foot's middle at `at` in
        // the parent's frame, lying across the direction `yaw` degrees - a way's end kept shut until something is ready.
        public static GameObject Bar(Transform parent, string sectionId, string name, Vector3 at, float yaw, float width)
        {
            var bar = new GameObject(name);
            bar.transform.SetParent(parent, false);
            bar.transform.localPosition = at + Vector3.up * Lift;
            bar.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            Solid(bar.transform, "Rail", new Vector3(0f, RailHigh * .5f, 0f), new Vector3(width, RailHigh, RailThick), false, false);
            EndRail(bar.transform, LookOf(sectionId), width, 0f);
            return bar;
        }

        // One straight piece from a to b (its top's middle line), a little longer either end so that pieces meeting
        // at a bend leave no wedge open.
        static GameObject Span(Transform parent, string name, Vector3 a, Vector3 b, float width, int sides, bool capped, Look look, bool hung = false)
        {
            Vector3 along = b - a;
            float length = along.magnitude;
            if (length < .01f) return null;
            var facing = Quaternion.LookRotation(along / length, Vector3.up);
            var piece = new GameObject(name);
            piece.transform.SetParent(parent, false);
            piece.transform.localPosition = (a + b) * .5f;
            piece.transform.localRotation = facing;
            bool sloped = Mathf.Abs(b.y - a.y) > .01f;
            float full = length + Overlap * 2f;
            // What is drawn first: its piers and legs look for the floor under them, and must not find this deck.
            Dress(piece.transform, look, width, full, sides, !sloped, hung);
            Solid(piece.transform, "Deck", new Vector3(0f, -Thick * .5f, 0f), new Vector3(width, Thick, full), true, sloped);
            float side = width * .5f - RailThick * .5f;
            if ((sides & LeftRail) != 0) Solid(piece.transform, "Rail L", new Vector3(-side, RailHigh * .5f, 0f), new Vector3(RailThick, RailHigh, full), false, false);
            if ((sides & RightRail) != 0) Solid(piece.transform, "Rail R", new Vector3(side, RailHigh * .5f, 0f), new Vector3(RailThick, RailHigh, full), false, false);
            if (capped)
            {
                float end = full * .5f - RailThick * .5f;
                Solid(piece.transform, "Rail end", new Vector3(0f, RailHigh * .5f, end), new Vector3(width, RailHigh, RailThick), false, false);
                EndRail(piece.transform.Find("Look"), look, width, end);
            }
            return piece;
        }

        // A box that is stood on or leaned against and not drawn.
        static void Solid(Transform parent, string name, Vector3 at, Vector3 size, bool floor, bool sloped)
        {
            var box = new GameObject(name);
            box.transform.SetParent(parent, false);
            box.transform.localPosition = at;
            box.AddComponent<BoxCollider>().size = size;
            if (floor) box.AddComponent<CourseFloor>().sloped = sloped;
            box.AddComponent<NoClimbSurface>();
        }
    }

    // A push gate swings open by itself over Seconds (set open in one step its leaves would sweep whoever stands by).
    public sealed class ReliefOpen : MonoBehaviour
    {
        const float Seconds = 2f;
        PushGate gate;

        void Awake() => gate = GetComponent<PushGate>();

        void Update()
        {
            if (gate == null || gate.IsOpen) { enabled = false; return; }
            gate.SetProgress(gate.Progress + Time.deltaTime / Seconds);
        }
    }
}
