using System.Collections.Generic;
using ChessFight.Game;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // R1178: on a mini-game that stands in an obstacle section's court (SectionCourt). The court's pictures are laid round
    // the mini-game, under the mini-game's own root (the two frames are one), and the mini-game's room - its walls,
    // ceiling, gates' stonework, chandeliers, furniture, floors - gives way to them. What the game is played with stays:
    // its boards and pads, winches, ropes, bridges, towers, tubs, the teams' doors, the signs.
    //
    // Pictures only. Every collider of the mini-game stays where it was, but for the boxes of props that are not drawn
    // here and A's door, which stands 2.75 m before the others' and here goes back to their place in the wall.
    // MiniGameSectionBuilder.RebuildGames makes a game anew when the shared start, the seed or the team size changes, so
    // it calls Apply again at its end: each step does only what is not done yet.
    [DisallowMultipleComponent]
    public sealed class SectionCourtDock : MonoBehaviour
    {
        public const string FrameName = "Court sign frame";
        const string CountName = "Court count board";
        const float SignBack = .8f;                             // (station z .2, its own room's place, to -.6)
        public const float SignHeight = 3.9f;                   // the board's middle over the entry's floor, as the courts' sign_post models stand
        const float DoorZ = 27f;                            // the teams' doors' front face (MiniGameSectionBuilder.Station)

        [SerializeField] string courtId = "";
        [SerializeField] PawnRushSection host;

        Transform court, floor;
        int floorOf = -1;
        bool goesOn;                                        // a course follows, through a passage of this court's (R1192)
        float ends;                                         // ... whose own wall stands there (z; 0: none): the court ends before it (R1203)

        public string CourtId => courtId;
        // The obstacle section whose court this is.
        public PawnRushSection Host => host;
        public SectionCourtKit.Layout Layout => SectionCourtKit.Load(courtId);
        public Transform Court => court;

        public void Configure(string id, PawnRushSection section)
        {
            courtId = id;
            host = section;
        }

        // The room pictures of C and D that are the game's own things: they stay.
        static readonly string[] KeptHolders = { "MODEL_MoatWater", "MODEL_CurbRamps", "MODEL_MoatSound" };
        static readonly string[] KeptOfMoat =
        {
            "KIT_Parapet", "KIT_Pylon", "winch", "lane band", "lane stud", "lane tick", "pulley", "rope anchor", "rope ring", "lantern", "LIGHT", "SOCKET",
        };
        static readonly string[] KeptOfCapstanCourt = { "Pulley", "Capstan chain" };

        public void Apply(MiniGameSection owner)
        {
            var layout = Layout;
            var content = owner != null ? owner.transform.Find(MiniGameSection.ContentName) : null;
            if (layout == null || content == null) return;
            char game = PawnRushMissions.Ids[owner.GameIndex][0];
            if (court != null && court.name != SectionCourt.HolderName + " " + game)
            {
                // another game was put into this section (the prefab test's number keys)
                court.gameObject.SetActive(false);
                Destroy(court.gameObject);
                court = null;
                floorOf = -1;
            }
            if (court == null)
            {
                court = SectionCourtKit.Group(transform, SectionCourt.HolderName + " " + game);
                SectionCourtKit.Pictures(court, layout, game);
                if (goesOn) MakeRoom();
                SectionCourtKit.Bodies(court, layout, game);
                SectionCourtKit.Lamps(court, layout);
                SectionCourtKit.Shade(court, layout, game);
                SectionCourtKit.Horses(court, layout, host);
                SectionCourtKit.People(court, layout);
                SectionCourtKit.Fires(court, layout);
                SectionCourtLight.Dress(court, courtId);
            }
            var floors = new List<BoxCollider>();
            foreach (Transform child in Children(content)) Room(child, floors);
            MiniGameSectionBuilder.LookPastEntry(content);      // the camera stops at what the court has there instead (its `solid` pieces)
            foreach (var station in owner.Stations)
                if (station != null) Station(station, layout, floors);
            if (game == 'B')
                foreach (var station in owner.Stations)
                    if (station != null && station.Game != null) Lining(station.Game.transform.Find("MODEL_Env"));
            if (floorOf != owner.GameIndex)
            {
                floorOf = owner.GameIndex;
                if (floor != null) Destroy(floor.gameObject);
                floor = SectionCourtFloor.Lay(court, layout.floor, Patches(floors), Runner(owner.GameIndex), owner.GameIndex == PawnRushMissions.Drawbridge);
            }
        }

        // SectionPassage stands behind the way out: what the court shows only without one (the arms over against the teams'
        // doors) makes room for the next course's. `end` over 0: the next course is a room whose own wall is there, beside the
        // passage, and nothing of the court stands past it.
        public void GoOn(float end = 0f)
        {
            goesOn = true;
            ends = end;
            if (court != null) MakeRoom();
        }

        void MakeRoom()
        {
            var layout = Layout;
            var pictures = court.Find(SectionCourtKit.PicturesName);
            if (layout == null || pictures == null) return;
            foreach (var piece in layout.pieces)
            {
                var hung = piece != null && piece.passage == 2 ? pictures.Find(piece.name) : null;
                if (hung != null) hung.gameObject.SetActive(false);
            }
            if (ends <= 0f) return;
            foreach (var part in pictures.GetComponentsInChildren<MeshFilter>(true))
            {
                if (!part.TryGetComponent<SectionCourtSky>(out _)) { MeshCutBack.To(part, court, ends); continue; }
                // The court's sky stands right behind what is left of it: from where it was, the front of the room showed before it,
                // over the palace. (It is seen from the court alone.)
                var at = part.transform.localPosition;
                at.z = Mathf.Min(at.z, ends + .02f);
                part.transform.localPosition = at;
            }
        }

        // Two games build a part of themselves anew in the middle of a match, when the host's seed comes (G's road, I's
        // position), and dress it as in their own room, its signs with it: the court's part in that once more.
        public static void Again(MiniGameSection owner)
        {
            if (owner != null && owner.TryGetComponent<SectionCourtDock>(out var dock) && dock.court != null) dock.Apply(owner);
        }

        static List<Transform> Children(Transform parent)
        {
            var list = new List<Transform>();
            foreach (Transform child in parent) list.Add(child);
            return list;
        }

        // ------------------------------------------------------------------------------------------- the room
        // One thing right under the mini-game's Content: a floor body gives its picture up to the court's floor, the room's
        // pictures go, what the game needs stays.
        static void Room(Transform t, List<BoxCollider> floors)
        {
            if (t.name.StartsWith("Station_") || System.Array.IndexOf(KeptHolders, t.name) >= 0) return;
            if (t.name == "MODEL_EnvV2") { Parts(t, KeptOfMoat); return; }
            if (t.name == "MODEL_Court") { Holders(t, KeptOfCapstanCourt); return; }
            if (Floor(t, floors)) return;
            if (t.name.EndsWith("(walk)")) { floors.Add(t.GetComponent<BoxCollider>()); return; }   // the slope up to a raised aisle
            if (t.GetComponentInChildren<CourseFloor>(true) != null)
            {
                // a room holder with a floor in it (the raised aisle of G, H and I): its floors stay, all else goes
                foreach (var child in Children(t)) Room(child, floors);
                return;
            }
            if (t.GetComponentInChildren<Collider>(true) != null && t.GetComponentInChildren<Renderer>(true) == null) return;   // the walls, checkpoints, returns
            if (t.name.StartsWith("Central moat")) return;
            if (t.GetComponentInChildren<Renderer>(true) != null || t.GetComponentInChildren<Light>(true) != null) t.gameObject.SetActive(false);
        }

        // A floor's body keeps its collider only.
        static bool Floor(Transform t, List<BoxCollider> floors)
        {
            if (t.GetComponent<CourseFloor>() == null) return false;
            var box = t.GetComponent<BoxCollider>();
            if (box == null) return false;
            floors.Add(box);
            foreach (var renderer in t.GetComponentsInChildren<Renderer>(true)) renderer.enabled = false;
            return true;
        }

        // One model of many named parts (C's): those not kept stop drawing, and their prop boxes stop standing.
        static void Parts(Transform model, string[] kept)
        {
            foreach (var renderer in model.GetComponentsInChildren<Renderer>(true))
            {
                bool keep = false;
                for (var t = renderer.transform; t != null && t != model && !keep; t = t.parent)
                    foreach (var k in kept) keep |= t.name.StartsWith(k, System.StringComparison.OrdinalIgnoreCase);
                if (keep) continue;
                renderer.enabled = false;
                foreach (var box in renderer.GetComponents<Collider>()) box.enabled = false;
            }
        }

        // One holder of many holders (D's): those not kept go.
        static void Holders(Transform holder, string[] kept)
        {
            foreach (var child in Children(holder))
            {
                bool keep = false;
                foreach (var k in kept) keep |= child.name.StartsWith(k, System.StringComparison.Ordinal);
                if (!keep) child.gameObject.SetActive(false);
            }
        }

        // ------------------------------------------------------------------------------------------- a team's station
        void Station(MissionStation station, SectionCourtKit.Layout layout, List<BoxCollider> floors)
        {
            foreach (var body in station.GetComponentsInChildren<CourseFloor>(true))
            {
                string n = body.name;
                if (n == "Station floor" || n == "Aisle dais" || n == "Gate passage" || n == "Gate strip" || n.StartsWith("Palace station ramp")) Floor(body.transform, floors);
            }
            foreach (var edge in Children(station.transform))
                if (edge.name == "Gate passage edge" || edge.name == "Tunnel floor edge" || edge.name == "MODEL_RampStairs") edge.gameObject.SetActive(false);
            Door(station);
            foreach (var t in station.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "DEC_GameSign") Sign(station.transform, t, layout);
                if (t.name != "DEC_GateProgress") continue;
                if (station.Game is IProgressCount) CountBoard(t);
                if (station.GameIndex == PawnRushMissions.Drawbridge) ExitBoard(t);
            }
        }

        // The count over the exit's bar ("3 / 12") is written on the wall itself. In the mini-game's own room that wall is dark;
        // the courts' are pale stone, and the teams' light colours went under in it. Here it has a board, of the bar's iron.
        static void CountBoard(Transform bar)
        {
            var groove = bar.Find("Progress groove");
            if (groove == null || bar.Find(CountName) != null) return;
            var board = Instantiate(groove.gameObject, bar).transform;
            board.name = CountName;
            board.localPosition = new Vector3(0f, .46f, .02f);
            board.localScale = new Vector3(1.9f, .58f, .11f);
        }

        // C's bridge stands drawn up before its door until the game is won, and the exit board hung behind it: here the board
        // hangs over the bar, clear of the bridge's head (in the court's frame 6.4 m up, under the front's string course).
        static void ExitBoard(Transform bar)
        {
            var board = bar.Find("Team exit plaque");
            if (board == null) return;
            bar.localPosition = new Vector3(bar.localPosition.x, 5.15f, bar.localPosition.z);
            board.localPosition = new Vector3(0f, .83f, 0f);
            var back = board.Find("Backplate");
            if (back != null) back.localScale = new Vector3(3.8f, back.localScale.y, back.localScale.z);
        }

        // B's chasm: its stone lining goes up the room's side wall to .38 m over the floor, 1 cm before that wall and so on
        // the very plane of the courts' own stones. It is made 2.5 cm wider here, to end behind them.
        static void Lining(Transform chasm)
        {
            if (chasm != null) chasm.localScale = new Vector3(1.0025f, 1f, 1f);
        }

        // A's door goes back to where the other games' stand, so one wall fits them all.
        void Door(MissionStation station)
        {
            var gate = station.Gate;
            if (gate == null) return;
            var box = gate.GetComponent<BoxCollider>();
            if (box == null) return;
            float front = transform.InverseTransformPoint(gate.transform.TransformPoint(box.center - Vector3.forward * box.size.z * .5f)).z;
            if (gate.IsOpen || DoorZ - front < .5f || DoorZ - front > 5f) return;
            var back = transform.TransformVector(new Vector3(0f, 0f, DoorZ - front));
            gate.Shift(back);
            foreach (var barrier in station.GetComponentsInChildren<TeamBarrier>(true)) barrier.transform.position += back;
        }

        // The name board: the game's name (the room's belongs to a room that is not here), on the court's own posts. In its own
        // room it hung in the air just inside the station; on posts there it stood in the way along the station's edge (J's bots,
        // sent to an outer tub, pressed against them to the end of the match). It hangs over the ramp, a post on either side of
        // it, down on the entry's floor (their bodies: court_kit.sign_posts, the same z). The game it comes with stands on the
        // station's dais, so its height is taken from the station, which is at the entry's floor: from the game it was
        // Arena.DaisHeight too high, and the posts' feet hung that much over the floor (the user, 12-27).
        static void Sign(Transform station, Transform sign, SectionCourtKit.Layout layout)
        {
            if (sign.Find(FrameName) != null) return;
            sign.localPosition += Vector3.back * SignBack;
            var at = station.InverseTransformPoint(sign.position);
            sign.position = station.TransformPoint(new Vector3(at.x, SignHeight, at.z));
            var frame = SectionCourtKit.Group(sign, FrameName);
            if (layout.signPost != null && !string.IsNullOrEmpty(layout.signPost.model))
                SectionCourtKit.Hang(frame, new SectionCourtKit.Piece { model = layout.signPost.model, part = layout.signPost.part }, SectionCourtKit.SlotMap(layout));
        }

        // ------------------------------------------------------------------------------------------- the floor
        // The floors' bodies as the floor layer takes them, in the court's frame.
        List<SectionCourtFloor.Patch> Patches(List<BoxCollider> floors)
        {
            var patches = new List<SectionCourtFloor.Patch>();
            foreach (var box in floors)
            {
                var t = box.transform;
                var corners = new Vector3[4];
                for (int i = 0; i < 4; i++)
                    corners[i] = transform.InverseTransformPoint(t.TransformPoint(box.center + Vector3.Scale(box.size * .5f, new Vector3((i & 1) == 0 ? -1f : 1f, 1f, (i & 2) == 0 ? -1f : 1f))));
                float x0 = float.MaxValue, x1 = float.MinValue, z0 = float.MaxValue, z1 = float.MinValue, y0 = 0f, y1 = 0f;
                foreach (var c in corners)
                {
                    x0 = Mathf.Min(x0, c.x);
                    x1 = Mathf.Max(x1, c.x);
                    if (c.z < z0) { z0 = c.z; y0 = c.y; }
                    if (c.z > z1) { z1 = c.z; y1 = c.y; }
                }
                if (Mathf.Abs(y1 - y0) > .05f)
                {
                    // a ramp: from the floor it leaves to the one it reaches, its foot not under the lower one
                    float foot = Mathf.InverseLerp(y0, y1, Mathf.Max(y0, 0f)), z = Mathf.Lerp(z0, z1, foot);
                    patches.Add(new SectionCourtFloor.Patch(x0, x1, z, Mathf.Min(z1, 4f), Mathf.Max(y0, 0f), y1));
                }
                else patches.Add(new SectionCourtFloor.Patch(x0, x1, z0, z1, (y0 + y1) * .5f));
            }
            return patches;
        }

        // The runner up the middle to the closed gate: up to the board where one lies across the way (A), round the moat (C).
        static List<Vector2> Runner(int game) =>
            game == PawnRushMissions.Paint ? new List<Vector2> { new Vector2(0f, 5.8f) }
            : game == PawnRushMissions.Drawbridge ? new List<Vector2> { new Vector2(0f, 13.6f), new Vector2(20.7f, 23.7f) }
            : new List<Vector2> { new Vector2(0f, 23.7f) };
    }
}
