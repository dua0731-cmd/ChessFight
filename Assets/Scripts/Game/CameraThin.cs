using UnityEngine;

namespace ChessFight.Game
{
    // R1127 (12-20, the user after playing the portrait gallery: "굳이 카메라가 가까워지지 않아도 되는 부분(사소한 장애물이나 얇은
    // 기둥 같은)에도 카메라와 플레이어 캐릭터 사이에 장애물이 있다고 판단을 하는건지 카메라가 플레이어 캐릭터에게 급격히 가까워졌다
    // 멀어졌다 하는 현상이 발생해"). What the follow camera's pull-in counts as a wall, and what it looks past.
    //
    // The pull-in sweeps a ball back from the followed piece and, until now, stopped at whatever the ball touched first -
    // a banister post, a ladder's rung, a picture frame's bar, a beam's end as much as a wall. A thin thing does not hide
    // the piece, though, and the camera can stand beyond it; stopping at it only threw the view in and out as it went by.
    // So a touch is judged here: THIN - narrow and standing free - is looked past; everything else is a wall, as before.
    //
    //   narrow   round the touch the surface is under 0.3 m across one way (level or upright; along or across for a
    //            floor): lines dropped onto it 0.15 m to either side of the touch do not both meet it, and where one
    //            does, the line 0.3 m out on that side does not. So a round thing under 0.3 m across or a square one of
    //            0.2 m is narrow wherever it is touched, and one of 0.45 m or more never is (between the two it depends
    //            on where: a square post of 0.28 m is narrow met on a face, a wall met on a corner, where two of its
    //            faces are found). A post, a rail, a rung, a frame's bar, a board's edge. A wall's corner or a door's
    //            jamb is not (the wall goes on on one side), nor a stair's nosing, nor trim lying on a wall (the wall is
    //            right behind it, within 0.35 m): the lines meet whatever stops the camera there, not the touched thing
    //            alone. Tools/PawnRush/camera_thin_check.py runs the same arithmetic on such cases without Unity.
    //   free     the sweep's own line is out of it again within 0.9 m: not a wall met end on, nor a bar looked along.
    //
    // A model merged into one mesh (a timber frame: posts, beams and panels in one) is touched once by the sweep, at its
    // nearest part; if that part is thin, its mesh is followed on along the sweep (five lines, the ball's width) to its
    // first part that is not (Beyond). The models' camera-only shells are such meshes (CameraSolids).
    //
    // OrbitCamera.Free and CameraSolids.Free judge their touches with Wall; OrbitCamera also asks Blocked (does a wall
    // hide the piece from the eye?) and, for the lens, how far along the last thin thing it passed was (Begin / End).
    public static class CameraThin
    {
        // Off: every touch is a wall, as before R1127 (a switch for comparing in the scans).
        public static bool Enabled = true;

        // Narrow: how far to either side of the touch the surface is looked for (m; `Far` on a side where it was
        // found at `Near`), how far over the surface the lines start, how far behind the touch they still look.
        const float Near = .15f, Far = .3f, Lift = .15f, Depth = .35f;
        // Free: how far under the surface the sweep's line is followed, and how far along it must be out again.
        const float Inset = .02f, Pass = .9f;
        // A merged mesh followed on: the lines' offset either side of the sweep's own, the step into a part just met,
        // the parts looked past per line at most, and the least share of the sweep that runs into a wall (a wall met at
        // a shallower angle than this is taken as nearer than it is, never further).
        const float Side = .15f, Skin = .03f, Shallow = .25f;
        const int Parts = 6;

        static readonly RaycastHit[] met = new RaycastHit[16];
        static readonly float[] passed = new float[8];
        static int passedCount;
        static bool noting;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Enabled = true; passedCount = 0; noting = false; }

        // The sweep's touches, nearest first, up to the first wall: how far the ball goes. `hits` holds the sweep's `n`
        // touches; one that does not count has its distance set to zero or less by the caller.
        public static float Sweep(RaycastHit[] hits, int n, Vector3 from, Vector3 dir, float reach, float radius, Transform own)
        {
            float allowed = reach;
            while (true)
            {
                int k = -1;
                for (int i = 0; i < n; i++)
                    if (hits[i].distance > 0f && hits[i].distance < allowed && (k < 0 || hits[i].distance < hits[k].distance)) k = i;
                if (k < 0) return allowed;
                var touch = hits[k];
                hits[k].distance = -1f;
                allowed = Mathf.Min(allowed, Wall(touch, from, dir, reach, radius, own));
            }
        }

        // How far the ball goes for one touch: to the touch for a wall; no limit for a thin thing; for a thin part of a
        // merged mesh, to that mesh's first wall further along.
        public static float Wall(RaycastHit touch, Vector3 from, Vector3 dir, float reach, float radius, Transform own)
        {
            if (!Enabled) return touch.distance;
            // The surface's normal at the touch: from the touched point to the ball's centre (an edge has no normal of
            // its own); the sweep's own where the two do not agree on where the ball was.
            Vector3 normal = from + dir * touch.distance - touch.point;
            float gap = normal.magnitude;
            normal = gap > radius * .5f && gap < radius * 1.5f ? normal / gap : touch.normal;
            if (!At(touch.point, normal, dir, own)) return touch.distance;
            Note(touch.distance);
            if (!(touch.collider is MeshCollider mesh) || mesh.convex) return float.PositiveInfinity;
            return Beyond(mesh, from, dir, touch.distance, reach, radius, own);
        }

        // Whether what is touched at `point` (its surface facing `normal`) by something moving along `dir` is thin.
        public static bool At(Vector3 point, Vector3 normal, Vector3 dir, Transform own)
        {
            if (!Enabled || normal.sqrMagnitude < .25f) return false;
            Vector3 level = Vector3.Cross(normal, Vector3.up);
            if (level.sqrMagnitude < .01f) level = Vector3.Cross(normal, Vector3.right);
            level.Normalize();
            Vector3 over = point + normal * Lift;
            if (!Narrow(over, level, normal, own) && !Narrow(over, Vector3.Cross(normal, level), normal, own)) return false;
            // Free: looked back along the sweep's line from Pass beyond the touch, its far side is there.
            return Line(point - normal * Inset + dir * Pass, -dir, Pass + .05f, own);
        }

        // Along `axis` the surface does not reach Near on both sides of the touch, nor Far on either.
        static bool Narrow(Vector3 over, Vector3 axis, Vector3 normal, Transform own)
        {
            bool one = Line(over + axis * Near, -normal, Lift + Depth, own), other = Line(over - axis * Near, -normal, Lift + Depth, own);
            if (one && other) return false;
            if (one && Line(over + axis * Far, -normal, Lift + Depth, own)) return false;
            return !(other && Line(over - axis * Far, -normal, Lift + Depth, own));
        }

        // Whether a wall stands between `from` and `reach` along `dir` (unit): the nearest thing on that line that is
        // not thin, a few thin ones looked past. OrbitCamera: is the piece hidden from an eye there?
        public static bool Blocked(Vector3 from, Vector3 dir, float reach, Transform own)
        {
            float s = 0f;
            for (int part = 0; part < Parts && s < reach; part++)
            {
                if (!Nearest(from + dir * s, dir, reach - s, own, out var hit)) return false;
                if (!At(hit.point, hit.normal, dir, own)) return true;
                s += hit.distance + Skin;
            }
            return false;
        }

        // A thin part of `mesh` was touched `start` along the sweep: how far the ball goes before a part of it that is
        // not thin. Lines do it, not another sweep: a ball that starts in a mesh is not stopped by it at all.
        static float Beyond(MeshCollider mesh, Vector3 from, Vector3 dir, float start, float reach, float radius, Transform own)
        {
            Vector3 u = Vector3.Cross(dir, Vector3.up);
            if (u.sqrMagnitude < .01f) u = Vector3.Cross(dir, Vector3.right);
            u.Normalize();
            Vector3 v = Vector3.Cross(dir, u);
            float best = float.PositiveInfinity, end = reach + radius;
            for (int line = 0; line < 5; line++)
            {
                Vector3 origin = from;
                if (line > 0) origin += (line < 3 ? u : v) * ((line & 1) == 1 ? Side : -Side);
                float s = start;
                for (int part = 0; part < Parts && s < end; part++)
                {
                    if (!mesh.Raycast(new Ray(origin + dir * s, dir), out var hit, end - s)) break;
                    float along = s + hit.distance;
                    if (At(hit.point, hit.normal, dir, own))
                    {
                        Note(Mathf.Max(start, along - radius));
                        s = along + Skin;
                        continue;
                    }
                    // Where the ball's centre is when the ball meets that face's plane
                    float touch = (Vector3.Dot(from - hit.point, hit.normal) - radius) / Mathf.Max(-Vector3.Dot(hit.normal, dir), Shallow);
                    best = Mathf.Min(best, Mathf.Max(start, touch));
                    break;
                }
            }
            return best;
        }

        // Whether anything that stops the camera - a collider of the game's or a model's shell - is on the line.
        static bool Line(Vector3 from, Vector3 dir, float reach, Transform own)
        {
            int n = Physics.RaycastNonAlloc(from, dir, met, reach, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
                if (OrbitCamera.Stops(met[i].collider, own)) return true;
            return CameraSolids.Meets(from, dir, reach, out _);
        }

        // The nearest such thing on the line.
        static bool Nearest(Vector3 from, Vector3 dir, float reach, Transform own, out RaycastHit hit)
        {
            hit = default;
            bool any = false;
            int n = Physics.RaycastNonAlloc(from, dir, met, reach, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
                if (OrbitCamera.Stops(met[i].collider, own) && (!any || met[i].distance < hit.distance)) { hit = met[i]; any = true; }
            if (CameraSolids.Meets(from, dir, any ? hit.distance : reach, out var shell)) { hit = shell; any = true; }
            return any;
        }

        // ---- the thin things one sweep passed (OrbitCamera's lens: it does not come to rest in one) ----

        public static void Begin() { passedCount = 0; noting = true; }

        // How far along the last thin thing before `allowed` was touched; under zero: none.
        public static float End(float allowed)
        {
            noting = false;
            float last = -1f;
            for (int i = 0; i < passedCount; i++)
                if (passed[i] < allowed && passed[i] > last) last = passed[i];
            return last;
        }

        static void Note(float along)
        {
            if (noting && passedCount < passed.Length) passed[passedCount++] = along;
        }
    }
}
