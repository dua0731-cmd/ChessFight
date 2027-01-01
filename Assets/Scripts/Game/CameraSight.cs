using System.Collections.Generic;
using UnityEngine;

namespace ChessFight.Game
{
    // R1127 ③ (12-20, the user after playing ②, a recording of the portrait gallery's first beat - the carried frames
    // among the crate rows: "아직도 불필요한 급격한 줌인 줌아웃이 너무 많이 발생해 … 액자 테두리에 카메라가 걸려서 자꾸 줌인
    // 줌아웃이 되는데, 플레이어 캐릭터가 어느정도 보인다면 굳이 줌인으로 장애물과 캐릭터 안쪽으로 카메라를 이동시키지 않아도
    // 괜찮아"). Where the follow camera may stand past the wall its boom met.
    //
    // The boom's sweep (OrbitCamera.Free) stops at the first wall it meets - a crate's end beside the way, a door's jamb,
    // the corner of a stack - and the camera came in to it, in between that thing and the piece, though from where it
    // stood the piece was in plain view round or over it. Now it stays out, at the furthest spot of its boom (up to its
    // distance, 0.3 m apart, at most Spots of them) where
    //   - the eye stands in the clear: nothing it stops at within the ball's radius (0.2 m); inside nothing (going out to
    //     it along the boom as many faces are met as coming back - a closed model or a box entered and not left is one
    //     more); something under it within FloorReach (not out past a building's walls, where the models have no outer
    //     faces, nor over the void round a course);
    //   - the piece is shown: of six points on it (head, chest, hips, feet, the chest's two sides) at least SeenEnough -
    //     SeenStay at or nearer than where the camera stands already.
    // Else the boom's own answer, in front of the wall.
    //
    // R1127 ⑤ (12-21, the user after playing ④'s round window in the King's Cabinet, seven pictures: "첨부 이미지처럼 되는
    // 곳이 있고 안되는 곳이 있어 … 코너 벽같은 곳에선 컷오프가 되다가 일정 수준 이상 가려지면 카메라가 가까워지는 것 같아.
    // 그럴거면 차라리 처음부터 가까워져야하는데, 컷오프가 되는 기준을 명확히 해야 해. 좁은 공간이나, 잠깐 캐릭터가 가려지는
    // 기둥이라던가 하는 부분에선 컷오프가 되어야 하고, 완전 벽이나, 조금 좁더라도 장애물이 있거나 한게 아닌 통로같은 개념이면
    // 컷오프를 하면 어색할거야"). ④ decided by how much was in the way (at most three things, 3 m of them along the line),
    // so a corner wall was cut while thin and came in when thick; it skipped the parts the camera passes through
    // (CameraSeeThrough: the cabinet's rolling shelves, tower columns and railings, paternoster cabins). Now each thing on
    // a sight line is judged by what it is (Hit):
    //   - the floor: entered under the piece's floor line (its feet + FloorUp) - the floor it stands on, a deck seen from
    //     under, a ledge in front of its feet: Blocked;
    //   - a wall: a broad thing, both of its two longer sides at least WallSide (its collider's own box; a model's camera
    //     shell: the model's mesh) - a room's or a passage's wall, a floor plate, a ceiling, a ramp, a big block: Blocked
    //     (the camera comes in to it);
    //   - an obstacle: anything else, long in one way at most - a column, a crate or a crate row, a shelf, a railing, a
    //     low partition, a beam, a frame, a device's part - and every part the camera passes through: Behind - the piece
    //     is shown through it, and the camera stays where it is.
    // A line is Blocked if anything on it is, else Behind if anything is, else Clear. The piece is shown where enough
    // points are not Blocked (Shown); a wall hiding its middle (SeenStay) brings the camera in. And the sweep's own answer
    // is checked too: where a wall off the boom, a part the camera passes through or a floor seen from under hides the
    // piece from there, the camera comes in to the furthest spot nearer that shows it.
    //
    // R1127 ⑥ (12-22, the user: "원형 창을 내는 방식으로 구현했었는데, 이거 대신 실루엣만 보이게 하는 식으로 수정해줘"):
    // what shows the piece behind an obstacle is its silhouette (CameraSilhouette) instead of ⑤'s round window. The rule
    // above stays; the window's search for the obstacles' drawn models to take out (and the sections' model lists it read)
    // is gone - the silhouette is drawn wherever anything hides the piece, so nothing needs finding.
    //
    // R1153 (12-25, the rook rampart's scan along the way twelve bots took): a map whose shells are only what stands out of
    // its grey boxes (CameraShells.OnlyOut) has open shells - a parapet's outer side without its inner one, which lies on its
    // box. Counting faces entered and left called every spot beyond such a parapet "inside" (the way out meets that side from
    // behind, the way back from in front), and the camera came in from 6 m to 2 m all along the keep's bridge. For those
    // shells the question is asked of the nearest face instead (InPart), and none of them is a floor or a wall (Line): what
    // hides the piece is for the grey boxes under them to say.
    public static class CameraSight
    {
        // Off: the camera stands in front of the first wall, as before R1127 ③ (a switch for comparing in the scans).
        public static bool Enabled = true;

        // R1127 ⑤: 2 / 1 -> 3 / 2 - the points that are left to count are those hidden by walls (the piece shows behind
        // obstacles - ⑥: as its silhouette): a wall over the piece's middle (the four points of its centre line) brings the
        // camera in.
        public const int SeenEnough = 3, SeenStay = 2;
        // The spots' spacing (m) and how many at most (a longer boom: wider apart), the depth of the world under a spot,
        // the step past a face just met, how many faces a line counts at most; the nearest spot the camera comes in to
        // for the view alone.
        const float Step = .3f, FloorReach = 40f, Skin = .03f, Closest = .3f;
        const int Spots = 10, Faces = 10;
        // R1153: how far past the eye a face of an open shell may still have the eye behind it (a model stands out of its grey
        // box by less than this).
        const float PartDeep = .8f;
        // R1153: an open shell has no faces within CameraShells.OnlyOut (0.1 m) of the grey boxes: a line that passes a grey box closer
        // than this may have come in there, behind faces that are not in the shell.
        const float PartGap = .13f;
        // R1127 ⑤: what is a wall (both longer sides at least this, m); the piece's floor line, FloorUp over its feet,
        // which are FeetBelow under its steady point (OrbitCamera.SteadyPoint, the hips' height).
        public const float WallSide = 3f, FloorUp = .15f, FeetBelow = .26f;
        // The six points on the piece, over its steady point (OrbitCamera.SteadyPoint: the hips' height, 0.26 m over the
        // feet; the head's top 0.6 m over it): up, and out to the side (the view's right).
        static readonly Vector2[] Marks = { new Vector2(0f, .45f), new Vector2(0f, .25f), new Vector2(0f, .05f), new Vector2(0f, -.17f),
                                            new Vector2(-.2f, .25f), new Vector2(.2f, .25f) };

        // R1258: how big the piece is drawn (CameraBody; OrbitCamera sets it every frame): the marks and the floor line go with it.
        internal static float Size = 1f;
        static Vector2 At(Vector2 mark) => Size == 1f ? mark : new Vector2(mark.x * Size, CameraBody.Up(mark.y, Size));

        // How a sight line is covered: in plain view, behind obstacles only (the piece shows - as its silhouette), hidden.
        public enum Cover { Clear, Behind, Blocked }

        // The piece this frame: whose body is its own, and its floor line.
        struct Piece
        {
            public Transform own;
            public float floorLine;
        }

        static readonly RaycastHit[] met = new RaycastHit[16];
        static readonly RaycastHit[] lineMet = new RaycastHit[64];
        static readonly RaycastHit[] shellMet = new RaycastHit[16];
        static readonly Dictionary<int, bool> walls = new Dictionary<int, bool>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Enabled = true;
            Size = 1f;
            walls.Clear();
        }

        // The furthest spot along `back` (unit) from `pivot`, past `safe` (the sweep's answer) and up to `reach`, that the
        // camera may stand at; else `safe`, or nearer when the piece is not shown from there (R1127 ⑤). `standing`: where
        // it stands now (under zero: nowhere - after a cut).
        public static float Farthest(Vector3 pivot, Vector3 back, float safe, float reach, float radius, Vector3 body, Vector3 right,
                                     float standing, Transform own, Collider[] found)
        {
            if (!Enabled) return safe;
            var p = PieceAt(body, own);
            float step = Mathf.Max(Step, (reach - safe) / Spots);
            for (float d = reach; d > safe + step * .5f; d -= step)
            {
                Vector3 eye = pivot + back * d;
                // (the cheap and the likely failures first: in something, the piece hidden; then the floor, then inside)
                if (OrbitCamera.Touching(eye, radius, own, found)) continue;
                int need = Need(d, standing, step);
                if (Count(eye, body, right, p, need, false) >= need && Under(eye, own) && !Within(pivot, eye, own))
                    return d;
            }
            // R1127 ⑤: the sweep's own answer, if the piece is shown from there; else the furthest spot nearer in that shows
            // it (enough of it, else any of it) - a wall off the boom, a part the camera passes through or the floor seen
            // from under hides it. The sweep has found the way in clear.
            float inStep = Mathf.Max(Step, safe / Spots);
            int there = Need(safe, standing, inStep);
            if (safe <= Closest + inStep * .5f || Count(pivot + back * safe, body, right, p, there, false) >= there)
                return safe;
            float some = -1f;
            for (float d = safe - inStep; d >= Closest; d -= inStep)
            {
                int need = Need(d, standing, inStep), seen = Count(pivot + back * d, body, right, p, need, some < 0f);
                if (seen >= need) return d;
                if (some < 0f && seen > 0) some = d;
            }
            return some > 0f ? some : safe;
        }

        static int Need(float d, float standing, float step) => d <= standing + step * .5f ? SeenStay : SeenEnough;

        // R1127 ⑦: the same for the eye alone, whatever of the piece is shown (it falls away under the floor's edge): where the camera
        // stands, else the nearest spot in the clear further out (up to `most`), else the furthest one nearer in, else the sweep's answer.
        public static float Stay(Vector3 pivot, Vector3 back, float safe, float standing, float most, float radius, Transform own, Collider[] found)
        {
            const float step = Step * .5f;
            for (float d = standing; Enabled && d <= most; d += step)
                if (Clear(pivot, pivot + back * d, radius, own, found)) return d;
            for (float d = standing - step; Enabled && d > safe; d -= step)
                if (Clear(pivot, pivot + back * d, radius, own, found)) return d;
            return safe;
        }

        // Whether an eye at `eye` (on the boom from `pivot`) is in the clear: as Farthest's spots, the piece aside.
        public static bool Clear(Vector3 pivot, Vector3 eye, float radius, Transform own, Collider[] found) =>
            Enabled && !OrbitCamera.Touching(eye, radius, own, found) && Under(eye, own) && !Within(pivot, eye, own);

        // What is wrong with an eye at `eye`, judged as Farthest's spots are; empty: nothing (for the editor's scans and films).
        public static string Fault(Vector3 pivot, Vector3 eye, float radius, Vector3 body, Vector3 right, Transform own, Collider[] found)
        {
            if (OrbitCamera.Touching(eye, radius, own, found)) return "touching";
            int seen = ShownCount(eye, body, right, own);
            if (seen < SeenEnough) return "shows " + seen;
            if (!Under(eye, own)) return "nothing under it";
            int inside = Inside(pivot, eye, own);
            return inside != 0 ? "inside " + inside : "";
        }

        // Whether nothing of the place is met on the straight way from one eye to another, going or coming (a face is met from its
        // front only): an eye that was in nothing is in nothing then either.
        public static bool Open(Vector3 from, Vector3 to, Transform own) => !Met(from, to, own) && !Met(to, from, own);

        static bool Met(Vector3 from, Vector3 to, Transform own)
        {
            Vector3 d = to - from;
            float length = d.magnitude;
            if (length < 1e-3f) return false;
            d /= length;
            int n = Physics.RaycastNonAlloc(from, d, lineMet, length, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
                if (OrbitCamera.Stops(lineMet[i].collider, own)) return true;
            return CameraSolids.Meets(from, d, length, out _);
        }

        // Whether at least `need` of the six points on the piece are shown from `eye`: in plain view, or behind obstacles
        // only (its silhouette shows there).
        public static bool Shown(Vector3 eye, Vector3 body, Vector3 right, int need, Transform own) =>
            Count(eye, body, right, PieceAt(body, own), need, false) >= need;

        // How many of the six are shown (the editor's scans and the check).
        public static int ShownCount(Vector3 eye, Vector3 body, Vector3 right, Transform own) =>
            Count(eye, body, right, PieceAt(body, own), Marks.Length, false);

        // R1127 ⑥: whether something of the place begins on one of the six lines from `eye` in its last `within` metres
        // before the piece's middle (CameraSilhouette; infinity: anywhere on it). The other pieces do not count, nor what has
        // no collider and no camera shell.
        public static bool Covered(Vector3 eye, Vector3 body, Vector3 right, Transform own, float within)
        {
            var p = PieceAt(body, own);
            foreach (var mark in Marks)
            {
                var m = At(mark);
                var to = body + right * m.x + Vector3.up * m.y;
                if (Line(Vector3.MoveTowards(to, eye, within), to, p) != Cover.Clear) return true;
            }
            return false;
        }

        // R1238: where the six lines from `eye` enter an obstacle - what CameraFade may draw see-through. Walls, the floor and the
        // other pieces are none.
        public struct Entry { public int line; public Vector3 point; public Collider by; }

        public static void Obstacles(Vector3 eye, Vector3 body, Vector3 right, Transform own, List<Entry> into)
        {
            var p = PieceAt(body, own);
            for (int k = 0; k < Marks.Length; k++)
            {
                Vector3 d = body + right * Marks[k].x + Vector3.up * Marks[k].y - eye;
                float length = d.magnitude;
                if (length <= .05f) continue;
                d /= length;
                length -= .05f;
                int n = Physics.RaycastNonAlloc(eye, d, lineMet, length, ~0, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < n; i++)
                {
                    var c = lineMet[i].collider;
                    if (!Ignored(c, own) && Hit(c.transform, c, lineMet[i].point, CameraSeeThrough.Skips(c), p) == Cover.Behind
                        || (lineMet[i].point.y >= p.floorLine && Rail(c, lineMet[i].point, p.floorLine)))
                        into.Add(new Entry { line = k, point = lineMet[i].point, by = c });
                }
                int m = CameraSolids.All(eye, d, length, shellMet);
                for (int i = 0; i < m; i++)
                {
                    var model = CameraSolids.SourceOf(shellMet[i].collider);
                    if (model != null && (CameraSolids.IsPart(shellMet[i].collider) || Hit(model, null, shellMet[i].point, false, p) == Cover.Behind))
                        into.Add(new Entry { line = k, point = shellMet[i].point });
                }
            }
        }

        // R1240: a wall by its box that is the railing of the floor the piece is on: thin, upright, its box reaching far down (the
        // water garden's ramp rails: 4 m tall, 1 m of it over the ramp). The camera goes on taking it for a wall (Hit); it may only
        // be drawn see-through, its uppermost RailTall metres.
        public const float RailTall = 1.3f, RailThick = .6f;

        static bool Rail(Collider c, Vector3 point, float floorLine)
        {
            if (!(c is BoxCollider box)) return false;
            var t = box.transform;
            var scale = t.lossyScale;
            var up = Quaternion.Inverse(t.rotation) * Vector3.up;
            int axis = Mathf.Abs(up.x) > Mathf.Abs(up.y) ? (Mathf.Abs(up.x) > Mathf.Abs(up.z) ? 0 : 2) : Mathf.Abs(up.y) > Mathf.Abs(up.z) ? 1 : 2;
            if (Mathf.Abs(up[axis]) < .8f) return false;
            bool thin = false;
            for (int i = 0; i < 3; i++) thin |= i != axis && box.size[i] * Mathf.Abs(scale[i]) <= RailThick;
            if (!thin) return false;
            float over = box.size[axis] * .5f - Mathf.Sign(up[axis]) * (t.InverseTransformPoint(point)[axis] - box.center[axis]);
            return point.y + over * Mathf.Abs(scale[axis]) / Mathf.Abs(up[axis]) <= floorLine - FloorUp + RailTall;
        }

        // The six points' lines from `eye`, counted until `enough` are shown or can no longer be (`any`: until one is
        // shown, then).
        static int Count(Vector3 eye, Vector3 body, Vector3 right, in Piece p, int enough, bool any)
        {
            int seen = 0, left = Marks.Length;
            foreach (var mark in Marks)
            {
                var m = At(mark);
                if (Line(eye, body + right * m.x + Vector3.up * m.y, p) != Cover.Blocked) seen++;
                left--;
                if (seen >= enough || (seen + left < enough && (!any || seen > 0))) break;
            }
            return seen;
        }

        // R1127 ⑤: the piece at `body`.
        static Piece PieceAt(Vector3 body, Transform own) => new Piece { own = own, floorLine = body.y - FeetBelow + FloorUp * Mathf.Min(1f, Size) };

        // R1127 ⑤: how the line from `from` to `to` is covered.
        static Cover Line(Vector3 from, Vector3 to, in Piece p)
        {
            Vector3 d = to - from;
            float length = d.magnitude;
            if (length <= .05f) return Cover.Clear;
            d /= length;
            length -= .05f;
            var worst = Cover.Clear;
            int n = Physics.RaycastNonAlloc(from, d, lineMet, length, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n && worst != Cover.Blocked; i++)
            {
                var c = lineMet[i].collider;
                if (Ignored(c, p.own)) continue;
                var cover = Hit(c.transform, c, lineMet[i].point, CameraSeeThrough.Skips(c), p);
                if (cover > worst) worst = cover;
            }
            if (worst == Cover.Blocked) return worst;
            int m = CameraSolids.All(from, d, length, shellMet);
            for (int i = 0; i < m && worst != Cover.Blocked; i++)
            {
                // a model's camera shell: that model (a shell whose model is gone is a wall, as before)
                var model = CameraSolids.SourceOf(shellMet[i].collider);
                var cover = model == null ? Cover.Blocked
                    : CameraSolids.IsPart(shellMet[i].collider) && CameraSilhouette.Works ? Cover.Behind
                    : Hit(model, null, shellMet[i].point, false, p);
                if (cover > worst) worst = cover;
            }
            return worst;
        }

        // R1127 ⑤ ⑥: one thing met at `point` - a collider of the game's (`c`, on `t`) or a model's camera shell (`t`: the
        // model, `c` null); `through`: a part the camera passes through (CameraSeeThrough). Without the silhouette (no
        // URP, switched off) whatever hides the piece is a wall, as in R1127 ③.
        static Cover Hit(Transform t, Collider c, Vector3 point, bool through, in Piece p)
        {
            if (point.y < p.floorLine) return Cover.Blocked;
            if (!CameraSilhouette.Works) return through ? Cover.Clear : Cover.Blocked;
            if (!through && (c != null ? Wall(c) : WallModel(t))) return Cover.Blocked;
            return Cover.Behind;
        }

        // The other pieces (LooksThrough) and the piece's own body.
        static bool Ignored(Collider c, Transform own) =>
            c == null || (own != null && c.transform.IsChildOf(own)) || (OrbitCamera.LooksThrough != null && OrbitCamera.LooksThrough(c));

        // R1127 ⑤: whether a collider is a wall by its own box (its sides scaled, however it is turned; cached).
        static bool Wall(Collider c)
        {
            int id = c.GetInstanceID();
            if (walls.TryGetValue(id, out bool wall)) return wall;
            if (walls.Count > 4096) walls.Clear();
            Vector3 local;
            switch (c)
            {
                case BoxCollider box: local = box.size; break;
                case MeshCollider mesh when mesh.sharedMesh != null: local = mesh.sharedMesh.bounds.size; break;
                case CapsuleCollider capsule:
                    float across = 2f * capsule.radius;
                    local = new Vector3(across, across, across);
                    local[Mathf.Clamp(capsule.direction, 0, 2)] = Mathf.Max(capsule.height, across);
                    break;
                case SphereCollider sphere: local = Vector3.one * (2f * sphere.radius); break;
                default: return walls[id] = IsWall(c.bounds.size);
            }
            return walls[id] = IsWall(Scaled(c.transform, local));
        }

        // The same for a model whose camera shell was met (its mesh's box; else its box in the world).
        static bool WallModel(Transform t) => t.TryGetComponent(out Renderer r) && WallModel(r);

        static bool WallModel(Renderer r)
        {
            int id = r.GetInstanceID();
            if (walls.TryGetValue(id, out bool wall)) return wall;
            if (walls.Count > 4096) walls.Clear();
            if (r is MeshRenderer && r.TryGetComponent(out MeshFilter filter) && filter.sharedMesh != null)
                return walls[id] = IsWall(Scaled(r.transform, filter.sharedMesh.bounds.size));
            return walls[id] = IsWall(r.bounds.size);
        }

        // A wall: the middle of its three sides (so both longer ones) at least WallSide.
        public static bool IsWall(Vector3 sides) =>
            sides.x + sides.y + sides.z - Mathf.Max(sides.x, Mathf.Max(sides.y, sides.z)) - Mathf.Min(sides.x, Mathf.Min(sides.y, sides.z)) >= WallSide;

        static Vector3 Scaled(Transform t, Vector3 local)
        {
            Vector3 s = t.lossyScale;
            return new Vector3(Mathf.Abs(local.x * s.x), Mathf.Abs(local.y * s.y), Mathf.Abs(local.z * s.z));
        }

        static bool Under(Vector3 eye, Transform own)
        {
            int n = Physics.RaycastNonAlloc(eye, Vector3.down, met, FloorReach, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
                if (OrbitCamera.Stops(met[i].collider, own)) return true;
            return CameraSolids.Meets(eye, Vector3.down, FloorReach, out _);
        }

        // Faces entered going from `pivot` out to `eye`, less those entered coming back: zero when the eye is inside
        // nothing (a line does not meet what it starts inside, nor a face from behind - each count is of faces entered).
        // A model open on the far side (one face, no back) counts as inside: the camera does not stand behind it.
        public static int Inside(Vector3 pivot, Vector3 eye, Transform own) =>
            Entered(pivot, eye, own, false) - Entered(eye, pivot, own, false) + 1000 * (Entered(pivot, eye, own, true) - Entered(eye, pivot, own, true))
            + (InPart(pivot, eye, own) ? 1000000 : 0);

        // R1127 ⑦: whether the eye itself is in something. (Inside's count is under zero where the aim point is: a board the piece
        // swings past, a model that stands out over the way. The eye, in the open six metres off, is not lost for that.)
        public static bool Within(Vector3 pivot, Vector3 eye, Transform own) =>
            Entered(pivot, eye, own, false) > Entered(eye, pivot, own, false) || Entered(pivot, eye, own, true) > Entered(eye, pivot, own, true)
            || InPart(pivot, eye, own);

        // R1153: whether the eye is in the part of a model that stands out of its grey box: the nearest face of an open shell,
        // towards the piece or a little further out, faces away from the eye with nothing of the place in between.
        static bool InPart(Vector3 pivot, Vector3 eye, Transform own)
        {
            if (!CameraSolids.AnyParts) return false;
            Vector3 d = eye - pivot;
            float length = d.magnitude;
            if (length < 1e-3f) return false;
            d /= length;
            return BehindPart(eye, -d, length, own) || BehindPart(eye, d, PartDeep, own);
        }

        // Looked from `eye` along `dir` (unit) as far as the first face that is turned to it, then back from there: a face met
        // on the way back is turned away from the eye. The place's own colliders end the look where a ball of PartGap touches them: a
        // line past a siege ladder's side met the model's far face without having met the near one (within a hand of the ladder's
        // collider, so not in the shell), and the camera, six metres off in the open, counted as being in the ladder.
        static bool BehindPart(Vector3 eye, Vector3 dir, float reach, Transform own)
        {
            int n = Physics.SphereCastNonAlloc(eye, PartGap, dir, lineMet, reach, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
                if (lineMet[i].distance > 0f && lineMet[i].distance < reach && OrbitCamera.Stops(lineMet[i].collider, own)) reach = lineMet[i].distance;
            if (CameraSolids.Meets(eye, dir, reach, out var facing)) reach = facing.distance;
            return CameraSolids.Meets(eye + dir * reach, -dir, reach, out var away) && CameraSolids.IsPart(away.collider);
        }

        static int Entered(Vector3 from, Vector3 to, Transform own, bool shells)
        {
            Vector3 d = to - from;
            float length = d.magnitude;
            if (length < 1e-3f) return 0;
            d /= length;
            int count = 0;
            if (shells)
            {
                float s = 0f;
                for (int i = 0; i < Faces && s < length; i++)
                {
                    if (!CameraSolids.Meets(from + d * s, d, length - s, out var hit)) break;
                    if (!CameraSolids.IsPart(hit.collider)) count++;
                    s += hit.distance + Skin;
                }
                return count;
            }
            // The place's own colliders each on its own (R1153). Followed from face to face with a Skin's step in between, as the
            // shells are, a line that enters one body within that step of another - the merlon on its sill, over the sill's edge -
            // missed the second one, on one of the two ways only: the eye in the open counted as inside, and the view leapt in.
            int n = Physics.RaycastNonAlloc(from, d, lineMet, length, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var body = lineMet[i].collider;
                if (!OrbitCamera.Stops(body, own)) continue;
                count++;
                if (!(body is MeshCollider mesh) || mesh.convex) continue;   // a box, a capsule, a hull: a line enters it once
                float s = lineMet[i].distance + Skin;
                for (int k = 1; k < Faces && s < length && body.Raycast(new Ray(from + d * s, d), out var again, length - s); k++)
                {
                    count++;
                    s += again.distance + Skin;
                }
            }
            return count;
        }
    }
}
