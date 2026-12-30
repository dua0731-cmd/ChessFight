using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // R1178 (the user, 12-24: "미니게임 구간을 이전 장애물 구간 안에 공간을 만들어서 배치하려고 해 ... 모든 장애물 구간 프리팹
    // (후반 구간은 미니게임이 더 없으니 제외) 끝에 초반(왕궁 앞 느낌 - 정원이나 마구간처럼), 중반(왕궁에 들어온 후 초입 -
    // 식당이나 대계단 같은)의 분위기와 느낌이 그대로 이어지도록 하려고 해 ... 왕궁 앞부터 왕좌에 도달하기까지의 일련의 과정,
    // 여정이 플레이어에게 느껴질 수 있도록"): the court at the end of an obstacle section, where the round's mini-game is played.
    //
    // Until then a mini-game stood in a room of its own behind a corridor, and that room looked the same whatever section
    // came before it. Now the section goes on past its exit into a court of its own stone, walls and roof, and the
    // mini-game's things - its boards, winches, towers, gates, signs - stand in it; the mini-game's room stays away.
    // Every early court ends at the front of the palace (the closed royal gate, the two teams' gates beside it: the
    // mini-game is how the palace is opened), every middle one at the gate of the upper palace.
    //
    // Nothing of a mini-game changes: its prefab, its bodies, its size (44 x 36 m), its entry and exit, its rules and what
    // it sends. It stands with its entry right on the section's exit, without the 10 m corridor that was between them
    // (PawnRushRound); the corridor behind the mini-game stays. SectionCourtDock, on the mini-game, lays the court round it.
    //
    // A section played on its own (the course prefab test, a section dropped into a scene) shows its court empty, with a
    // floor to walk on, so the prefab holds its end; the course prefab test can put a mini-game into it.
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-460)]
    [RequireComponent(typeof(PawnRushSection))]
    public sealed class SectionCourt : MonoBehaviour
    {
        public const string HolderName = "Section court";
        // The mini-game's floor and walls (MiniGameSectionBuilder.FloorsAndWalls).
        public const float Half = 22f, Depth = 36f, WallTop = 13f;

        [Tooltip("The court's folder and layout in Resources/PawnRushCourts.")]
        [SerializeField] string courtId = "";

        bool inRound, taken;

        public string CourtId => courtId;
        // Where the court stands (its frame: the origin on the section's exit, the way on +z), or null while there is none.
        public Transform Frame { get; private set; }

        public void Configure(string id) => courtId = id;

        // The court of `before` that takes `next` in, or null: no court there, none laid out, or no mini-game after it.
        public static SectionCourt For(PawnRushSection before, PawnRushSection next)
        {
            if (before == null || next == null || next.GetComponent<MiniGameSection>() == null) return null;
            var court = before.GetComponent<SectionCourt>();
            return court != null && SectionCourtKit.Load(court.courtId) != null ? court : null;
        }

        // In a round the court stands only round a mini-game; what else may follow the section keeps its corridor.
        public void JoinRound() => inRound = true;

        // `miniGame` stands on this section's exit: its room gives way to this court. Before it wakes.
        public void TakeIn(PawnRushSection miniGame)
        {
            inRound = taken = true;
            var dock = miniGame.GetComponent<SectionCourtDock>();
            if (dock == null) dock = miniGame.gameObject.AddComponent<SectionCourtDock>();
            dock.Configure(courtId, GetComponent<PawnRushSection>());
            Frame = miniGame.transform;
        }

        IEnumerator Start()
        {
            if (!Application.isPlaying) yield break;
            if (!inRound) StandAlone();
            if (inRound && !taken) yield break;
            Blind();
            Open();
            // The section's own models hang in its dressing's Start, after this one; both doings may be done twice.
            yield return null;
            Open();
        }

        // Before the section's dressing lays its stones (its Start): a cube nobody sees where the court is built on to it.
        void Blind()
        {
            var layout = SectionCourtKit.Load(courtId);
            if (layout == null || layout.blinds.Length == 0) return;
            var exit = GetComponent<PawnRushSection>().ExitLocal;
            foreach (var blind in layout.blinds)
            {
                var under = blind != null ? transform.Find(blind.under) : null;
                if (under == null) continue;
                Vector3 min = SectionCourtKit.V(blind.min), max = SectionCourtKit.V(blind.max);
                var cube = MiniGameParts.Part(under, PrimitiveType.Cube, Vector3.zero, max - min, null);
                cube.name = "Court blind";
                cube.transform.SetPositionAndRotation(transform.TransformPoint(exit.position + exit.rotation * ((min + max) * .5f)), transform.rotation * exit.rotation);
                cube.GetComponent<Renderer>().enabled = false;
            }
        }

        // What shut the section off over its way out (the end wall of a gallery's barrel, doors that open into the court)
        // goes: the court is behind it. What stands through the exit's plane into the court (the backs of the end wall's
        // windows) is pressed flat.
        void Open()
        {
            var layout = SectionCourtKit.Load(courtId);
            if (layout == null || layout.opens.Length == 0 && layout.trims.Length == 0 && layout.shifts.Length == 0) return;
            foreach (var t in GetComponentsInChildren<Transform>(true))
                if (System.Array.IndexOf(layout.opens, t.name) >= 0) t.gameObject.SetActive(false);
            var exit = GetComponent<PawnRushSection>().ExitLocal;
            if (layout.trims.Length > 0)
                foreach (var r in GetComponentsInChildren<MeshRenderer>(true))
                    foreach (var trim in layout.trims)
                    {
                        if (trim == null || trim.name.Length == 0 || !r.name.StartsWith(trim.name, System.StringComparison.Ordinal)) continue;
                        Press(r, exit, trim.to);
                        break;   // the first that fits: "keep bridge walk" before "keep bridge" (1-5)
                    }
            foreach (var shift in layout.shifts)
            {
                if (shift == null || shift.name.Length == 0) continue;
                foreach (var r in GetComponentsInChildren<MeshRenderer>(true))
                    if (r.name.StartsWith(shift.name, System.StringComparison.Ordinal)) Nudge(r, exit, shift);
            }
        }

        // One drawn part moved a hair in the exit's frame, once.
        void Nudge(MeshRenderer part, Pose exit, SectionCourtKit.Shift shift)
        {
            const string Name = "Court nudge";
            if (part.transform.parent == null || part.transform.parent.name == Name) return;
            var nudge = SectionCourtKit.Group(part.transform.parent, Name);
            nudge.position = transform.TransformPoint(exit.position);
            nudge.rotation = transform.rotation * exit.rotation;
            part.transform.SetParent(nudge, true);
            if (shift.grow.Length == 3) nudge.localScale = Vector3.Scale(nudge.localScale, SectionCourtKit.V(shift.grow));
            if (shift.by.Length == 3) nudge.position += nudge.rotation * SectionCourtKit.V(shift.by);
        }

        // One drawn part, its near end kept where it is along the way, its far end brought in to `to` (metres past the exit).
        void Press(MeshRenderer part, Pose exit, float to)
        {
            var mesh = part.GetComponent<MeshFilter>();
            if (mesh == null || mesh.sharedMesh == null) return;
            var box = mesh.sharedMesh.bounds;
            var inverse = Quaternion.Inverse(exit.rotation);
            float near = float.MaxValue, far = float.MinValue;
            for (int i = 0; i < 8; i++)
            {
                var corner = box.center + Vector3.Scale(box.extents, new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f));
                float z = (inverse * (transform.InverseTransformPoint(part.transform.TransformPoint(corner)) - exit.position)).z;
                near = Mathf.Min(near, z);
                far = Mathf.Max(far, z);
            }
            if (far <= to || near >= to - .05f) return;
            var press = SectionCourtKit.Group(part.transform.parent, "Court press");
            press.position = transform.TransformPoint(exit.position + exit.rotation * new Vector3(0f, 0f, near));
            press.rotation = transform.rotation * exit.rotation;
            part.transform.SetParent(press, true);
            press.localScale = Vector3.Scale(press.localScale, new Vector3(1f, 1f, (to - near) / (far - near)));
        }

        // The court with no mini-game in it: its pictures, one floor from wall to wall and the mini-games' walls.
        public Transform StandAlone()
        {
            var layout = SectionCourtKit.Load(courtId);
            if (layout == null || transform.Find(HolderName) != null) return null;
            var exit = GetComponent<PawnRushSection>().ExitLocal;
            var court = SectionCourtKit.Group(transform, HolderName, exit.position);
            court.localRotation = exit.rotation;
            var bodies = SectionCourtKit.Group(court, "Walls");
            SectionCourtKit.Box(bodies, "Court floor", new Vector3(-Half, -1f, 0f), new Vector3(Half, 0f, Depth), true);
            foreach (float side in new[] { -1f, 1f })
            {
                Wall(bodies, "Court wall", side, Half, Half + 1f, -1f, Depth);
                Wall(bodies, "Court entry", side, 6f, Half, -1f, 0f, true);   // (as MiniGameSectionBuilder's EntryWall: the camera looks past it)
                Wall(bodies, "Court exit", side, 6f, Half, Depth, Depth + 1f);
                Wall(bodies, "Court front", side, 14f, Half, 24f, 30f);
            }
            SectionCourtKit.Box(bodies, "Court front", new Vector3(-10f, -1f, 24f), new Vector3(10f, WallTop, 30f), false);
            SectionCourtKit.Box(bodies, "Court end", new Vector3(-6f, -1f, Depth), new Vector3(6f, WallTop, Depth + 1f), false);
            SectionCourtKit.Pictures(court, layout, (char)0);
            SectionCourtKit.Bodies(court, layout, (char)0);
            SectionCourtKit.Lamps(court, layout);
            SectionCourtKit.Shade(court, layout, (char)0);
            SectionCourtKit.Horses(court, layout, this);
            SectionCourtKit.People(court, layout);
            SectionCourtKit.Fires(court, layout);
            SectionCourtLight.Dress(court, courtId);
            Frame = court;
            SectionCourtFloor.Lay(court, layout.floor, new List<SectionCourtFloor.Patch> { new SectionCourtFloor.Patch(-Half, Half, 0f, Depth, 0f) },
                                  new List<Vector2> { new Vector2(0f, 23.6f) }, false);
            return court;
        }

        static void Wall(Transform parent, string name, float side, float x0, float x1, float z0, float z1, bool unseen = false) =>
            SectionCourtKit.Box(parent, name, new Vector3(side < 0f ? -x1 : x0, -1f, z0), new Vector3(side < 0f ? -x0 : x1, WallTop, z1), false, unseen);
    }
}
