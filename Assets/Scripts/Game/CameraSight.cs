using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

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
    // (CameraSeeThrough: the cabinet's rolling shelves, tower columns and railings, paternoster cabins) - there was no
    // window where they hid the piece. Now each thing on a sight line is judged by what it is (Hit):
    //   - the floor: entered under the piece's floor line (its feet + CameraCutaway.FloorUp) - the floor it stands on, a
    //     deck seen from under, a ledge in front of its feet: Blocked, never cut;
    //   - a wall: a broad thing, both of its two longer sides at least WallSide (its collider's own box) - a room's or a
    //     passage's wall, a floor plate, a ceiling, a ramp, a big block: Blocked, never cut (the camera comes in to it as
    //     before the window);
    //   - an obstacle: anything else, long in one way at most - a column, a crate or a crate row, a shelf, a railing, a
    //     low partition, a beam, a frame, a device's part - and every part the camera passes through: Cut, when its drawn
    //     models are found (Drawn) - the round window (CameraCutaway) takes them out of its picture and the camera stays
    //     where it is;
    //   - nothing drawn there (between a balustrade's balusters, an invisible blocker, glass): Clear where the sections
    //     have listed their models (CameraVisuals), else - and for a wall-sized model - Blocked, as before the window.
    // A line is Blocked if anything on it is, else Cut if anything is, else Clear. The piece is shown where enough points
    // are not Blocked (Shown); a wall hiding its middle (SeenStay) brings the camera in. And the sweep's own answer is
    // checked too: where a wall off the boom, a part the camera passes through or a floor seen from under hides the piece
    // from there, the camera comes in to the furthest spot nearer that shows it.
    //
    // The drawn models of a thing (Drawn): the collider's own renderer and those of the small object it is part of
    // (climbing at most CompactClimb parents while one holds at most CompactChildren children, CompactRenderers renderers
    // and CompactSize m - never the object the piece stands on); for a collider not drawn itself (a dressed map's grey
    // box, a railing drawn as balusters beside its block, the cabinet's rollers) the models standing where the line goes
    // into it, through its middle and out (CameraVisuals, listed by the sections); for a model's camera shell
    // (CameraSolids) that model. Never the piece's own body, the floor (models that stay under the
    // floor line) or what it stands on; a wall-sized model is never taken out (only a wall-sized one there: Blocked).
    public static class CameraSight
    {
        // Off: the camera stands in front of the first wall, as before R1127 ③ (a switch for comparing in the scans).
        public static bool Enabled = true;

        // R1127 ⑤: 2 / 1 -> 3 / 2 - the points that are left to count are those hidden by walls (obstacles are seen
        // through the window): a wall over the piece's middle (the four points of its centre line) brings the camera in.
        public const int SeenEnough = 3, SeenStay = 2;
        // The spots' spacing (m) and how many at most (a longer boom: wider apart), the depth of the world under a spot,
        // the step past a face just met, how many faces a line counts at most; the nearest spot the camera comes in to
        // for the view alone.
        const float Step = .3f, FloorReach = 40f, Skin = .03f, Closest = .3f;
        const int Spots = 10, Faces = 10;
        // R1127 ⑤: what is a wall (both longer sides at least this, m), and the small object a thing is part of.
        public const float WallSide = 3f;
        const int CompactClimb = 3, CompactChildren = 16, CompactRenderers = 40;
        const float CompactSize = 6f;
        // R1127 ⑤: what the piece stands on (a ray this far down from its steady point), the models left drawn as its
        // floor (their top within FloorSkip of the floor line, or within SupportTop of the point under its feet), and the
        // ring of points round it whose lines find the obstacles at the window's edge (Look).
        const float SupportReach = 1.2f, FloorSkip = .05f, SupportTop = .3f, RingRadius = .6f;
        const int Ring = 8;
        // The six points on the piece, over its steady point (OrbitCamera.SteadyPoint: the hips' height, 0.26 m over the
        // feet; the head's top 0.6 m over it): up, and out to the side (the view's right).
        static readonly Vector2[] Marks = { new Vector2(0f, .45f), new Vector2(0f, .25f), new Vector2(0f, .05f), new Vector2(0f, -.17f),
                                            new Vector2(-.2f, .25f), new Vector2(.2f, .25f) };

        // How a sight line is covered.
        public enum Cover { Clear, Cut, Blocked }

        // The piece this frame: whose body is its own, its floor line and what it stands on.
        struct Piece
        {
            public Transform own, support;
            public Vector3 supportPoint;
            public float floorLine;
        }

        // The small object a thing is part of (Drawn): its top, all its renderers, and the thing's own.
        sealed class Part
        {
            public Transform root;
            public Renderer[] all, own;
        }

        static readonly RaycastHit[] met = new RaycastHit[16];
        static readonly RaycastHit[] lineMet = new RaycastHit[64];
        static readonly RaycastHit[] shellMet = new RaycastHit[16];
        static readonly List<Renderer> scratch = new List<Renderer>(), near = new List<Renderer>();
        static readonly Dictionary<int, Part> parts = new Dictionary<int, Part>();
        static readonly Dictionary<int, bool> walls = new Dictionary<int, bool>();
        static int pieceFrame = -1;
        static Vector3 pieceBody;
        static Transform pieceOwn;
        static Piece piece;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Enabled = true;
            parts.Clear();
            walls.Clear();
            pieceFrame = -1;
            pieceOwn = null;
            piece = default;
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
                if (Count(eye, body, right, p, need, false) >= need && Under(eye, own) && Inside(pivot, eye, own) == 0)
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

        // Whether an eye at `eye` (on the boom from `pivot`) is in the clear: as Farthest's spots, the piece aside.
        public static bool Clear(Vector3 pivot, Vector3 eye, float radius, Transform own, Collider[] found) =>
            Enabled && !OrbitCamera.Touching(eye, radius, own, found) && Under(eye, own) && Inside(pivot, eye, own) == 0;

        // Whether an eye at `eye` must not be eased away from: within `near` of something, inside something, or none of
        // the piece shown (in plain view or through the round window).
        public static bool Lost(Vector3 pivot, Vector3 eye, float near, Vector3 body, Vector3 right, Transform own, Collider[] found) =>
            OrbitCamera.Touching(eye, near, own, found) || Inside(pivot, eye, own) != 0 || !Shown(eye, body, right, 1, own);

        // Whether at least `need` of the six points on the piece are shown from `eye`: in plain view, or seen only through
        // obstacles the round window takes out.
        public static bool Shown(Vector3 eye, Vector3 body, Vector3 right, int need, Transform own) =>
            Count(eye, body, right, PieceAt(body, own), need, false) >= need;

        // How many of the six are shown (the editor's scans and the check).
        public static int ShownCount(Vector3 eye, Vector3 body, Vector3 right, Transform own) =>
            Count(eye, body, right, PieceAt(body, own), Marks.Length, false);

        // R1127 ⑤, for the round window: from `eye`, how many of the six points are in plain view, seen only through
        // obstacles (their drawn models into `cut`), and hidden; with `ring` (or any point cut) also the lines to Ring
        // points RingRadius round the window's centre in the view's plane (`up`: the view's up), whose obstacles go into
        // `cut` too - what stands at the window's edge, next to the piece.
        public static void Look(Vector3 eye, Vector3 body, Vector3 right, Vector3 up, Transform own, bool ring, List<Renderer> cut,
                                out int clear, out int cuts, out int blocked)
        {
            clear = cuts = blocked = 0;
            var p = PieceAt(body, own);
            foreach (var m in Marks)
                switch (Line(eye, body + right * m.x + Vector3.up * m.y, p, cut))
                {
                    case Cover.Clear: clear++; break;
                    case Cover.Cut: cuts++; break;
                    default: blocked++; break;
                }
            if (!ring && cuts == 0) return;
            Vector3 centre = body + Vector3.up * CameraCutaway.CentreUp;
            for (int k = 0; k < Ring; k++)
            {
                float a = k * (2f * Mathf.PI / Ring);
                Line(eye, centre + (right * Mathf.Cos(a) + up * Mathf.Sin(a)) * RingRadius, p, cut);
            }
        }

        // The six points' lines from `eye`, counted until `enough` are shown or can no longer be (`any`: until one is
        // shown, then).
        static int Count(Vector3 eye, Vector3 body, Vector3 right, in Piece p, int enough, bool any)
        {
            int seen = 0, left = Marks.Length;
            foreach (var m in Marks)
            {
                if (Line(eye, body + right * m.x + Vector3.up * m.y, p, null) != Cover.Blocked) seen++;
                left--;
                if (seen >= enough || (seen + left < enough && (!any || seen > 0))) break;
            }
            return seen;
        }

        // R1127 ⑤: the piece at `body` this frame (one ray down, once a frame for a piece).
        static Piece PieceAt(Vector3 body, Transform own)
        {
            if (pieceFrame == Time.frameCount && pieceBody == body && pieceOwn == own) return piece;
            pieceFrame = Time.frameCount;
            pieceBody = body;
            pieceOwn = own;
            piece = new Piece { own = own, floorLine = body.y - CameraCutaway.FeetBelow + CameraCutaway.FloorUp };
            int n = Physics.RaycastNonAlloc(body + Vector3.up * .05f, Vector3.down, met, SupportReach, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                if (Ignored(met[i].collider, own) || met[i].distance >= best) continue;
                best = met[i].distance;
                piece.support = met[i].collider.transform;
                piece.supportPoint = met[i].point;
            }
            return piece;
        }

        // R1127 ⑤: how the line from `from` to `to` is covered (the obstacles' drawn models into `cut`, if given).
        static Cover Line(Vector3 from, Vector3 to, in Piece p, List<Renderer> cut)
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
                var cover = Hit(c.transform, c, lineMet[i].point, CameraSeeThrough.Skips(c), p, cut, d, from + d * length);
                if (cover > worst) worst = cover;
            }
            if (worst == Cover.Blocked) return worst;
            int m = CameraSolids.All(from, d, length, shellMet);
            for (int i = 0; i < m && worst != Cover.Blocked; i++)
            {
                // a model's camera shell: that model (a shell whose model is gone is a wall, as before)
                var model = CameraSolids.SourceOf(shellMet[i].collider);
                var cover = model == null ? Cover.Blocked : Hit(model, null, shellMet[i].point, false, p, cut, d, from + d * length);
                if (cover > worst) worst = cover;
            }
            return worst;
        }

        // R1127 ⑤: one thing met at `point` - a collider of the game's (`c`, on `t`) or a model's camera shell (`t`: the
        // model, `c` null); `through`: a part the camera passes through (CameraSeeThrough); the line goes on along `d` to
        // `end`.
        static Cover Hit(Transform t, Collider c, Vector3 point, bool through, in Piece p, List<Renderer> cut, Vector3 d, Vector3 end)
        {
            if (point.y < p.floorLine) return Cover.Blocked;
            if (!CameraCutaway.Works) return through ? Cover.Clear : Cover.Blocked;
            if (!through && (c != null ? Wall(c) : WallModel(t))) return Cover.Blocked;
            int drawn = Drawn(t, c, point, d, end, through, p, cut);
            if (drawn > 0) return Cover.Cut;
            if (drawn < 0) return Cover.Blocked;
            return through || CameraVisuals.Count > 0 ? Cover.Clear : Cover.Blocked;
        }

        // The other pieces (LooksThrough) and the piece's own body.
        static bool Ignored(Collider c, Transform own) =>
            c == null || (own != null && c.transform.IsChildOf(own)) || (OrbitCamera.LooksThrough != null && OrbitCamera.LooksThrough(c));

        // R1127 ⑤: the drawn models of a thing on `t` (collider `c`, null for a shell's model) that a line met at `point`
        // going along `d` to `end`, into `cut` (if given): 1 if any (obstacle-sized, or of any size with `anySize`), -1 if
        // only wall-sized ones, 0 if none.
        static int Drawn(Transform t, Collider c, Vector3 point, Vector3 d, Vector3 end, bool anySize, in Piece p, List<Renderer> cut)
        {
            var part = PartOf(t);
            int taken = 0;
            bool wall = false;
            foreach (var r in part.own) Take(r, anySize, p, cut, ref taken, ref wall);
            if (taken > 0)
            {
                // drawn itself: the rest of the small object it is part of too (not if the piece stands on that object)
                if (part.root != t && (p.support == null || !p.support.IsChildOf(part.root)))
                    foreach (var r in part.all) Take(r, anySize, p, cut, ref taken, ref wall);
                return 1;
            }
            if (wall || c == null) return wall ? -1 : 0;
            // not drawn itself - a dressed map's grey box, a railing drawn as balusters: the models standing where the line
            // goes in, through the middle and out (it comes out where a line back from `end` goes in)
            Vector3 exit = c.Raycast(new Ray(end, -d), out var back, Vector3.Distance(end, point)) ? back.point : point;
            Models(point, anySize, p, cut, ref taken, ref wall);
            Models((point + exit) * .5f, anySize, p, cut, ref taken, ref wall);
            Models(exit, anySize, p, cut, ref taken, ref wall);
            return taken > 0 ? 1 : wall ? -1 : 0;
        }

        static void Models(Vector3 at, bool anySize, in Piece p, List<Renderer> cut, ref int taken, ref bool wall)
        {
            CameraVisuals.At(at, near);
            foreach (var r in near) Take(r, anySize, p, cut, ref taken, ref wall);
        }

        static void Take(Renderer r, bool anySize, in Piece p, List<Renderer> cut, ref int taken, ref bool wall)
        {
            if (!Drawable(r, p)) return;
            if (!anySize && WallModel(r)) { wall = true; return; }
            taken++;
            cut?.Add(r);
        }

        // A renderer drawn for the camera that may be taken out: a mesh, not the piece's own, not its floor nor what it
        // stands on.
        static bool Drawable(Renderer r, in Piece p)
        {
            if (r == null || !r.enabled || r.forceRenderingOff || r.shadowCastingMode == ShadowCastingMode.ShadowsOnly
                || !(r is MeshRenderer || r is SkinnedMeshRenderer) || !r.gameObject.activeInHierarchy) return false;
            if (p.own != null && r.transform.IsChildOf(p.own)) return false;
            var b = r.bounds;
            if (b.max.y <= p.floorLine + FloorSkip) return false;
            if (p.support != null && Mathf.Abs(b.max.y - p.supportPoint.y) < SupportTop
                && Mathf.Abs(p.supportPoint.x - b.center.x) <= b.extents.x + .1f && Mathf.Abs(p.supportPoint.z - b.center.z) <= b.extents.z + .1f)
                return false;
            return true;
        }

        // The small object `t` is part of (cached by `t`; a few thousand at most).
        static Part PartOf(Transform t)
        {
            int id = t.GetInstanceID();
            if (parts.TryGetValue(id, out var part) && part.root != null) return part;
            if (parts.Count > 2048) parts.Clear();
            t.GetComponentsInChildren(false, scratch);
            part = new Part { root = t, own = scratch.ToArray() };
            part.all = part.own;
            var up = t.parent;
            for (int level = 0; level < CompactClimb && up != null; level++, up = up.parent)
            {
                if (up.childCount > CompactChildren) break;
                up.GetComponentsInChildren(false, scratch);
                if (scratch.Count > CompactRenderers || !Small(scratch)) break;
                part.root = up;
                part.all = scratch.ToArray();
            }
            parts[id] = part;
            return part;
        }

        static bool Small(List<Renderer> list)
        {
            bool any = false;
            var box = new Bounds();
            foreach (var r in list)
            {
                if (r == null) continue;
                if (!any) { box = r.bounds; any = true; }
                else box.Encapsulate(r.bounds);
            }
            var s = box.size;
            return Mathf.Max(s.x, Mathf.Max(s.y, s.z)) <= CompactSize;
        }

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

        // The same for a drawn model (its mesh's box; else its box in the world).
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
            Entered(pivot, eye, own, false) - Entered(eye, pivot, own, false) + 1000 * (Entered(pivot, eye, own, true) - Entered(eye, pivot, own, true));

        static int Entered(Vector3 from, Vector3 to, Transform own, bool shells)
        {
            Vector3 d = to - from;
            float length = d.magnitude;
            if (length < 1e-3f) return 0;
            d /= length;
            int count = 0;
            float s = 0f;
            for (int i = 0; i < Faces && s < length; i++)
            {
                RaycastHit hit;
                if (shells)
                {
                    if (!CameraSolids.Meets(from + d * s, d, length - s, out hit)) break;
                    count++;
                }
                else
                {
                    if (!Physics.Raycast(from + d * s, d, out hit, length - s, ~0, QueryTriggerInteraction.Ignore)) break;
                    if (OrbitCamera.Stops(hit.collider, own)) count++;
                }
                s += hit.distance + Skin;
            }
            return count;
        }
    }
}
