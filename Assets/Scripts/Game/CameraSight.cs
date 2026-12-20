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
    // distance, 0.3 m apart, at most Spots of them - a few hundred ray casts in the worst frame) where
    //   - the eye stands in the clear: nothing it stops at within the ball's radius (0.2 m); inside nothing (going out to
    //     it along the boom as many faces are met as coming back - a closed model or a box entered and not left is one
    //     more); something under it within FloorReach (not out past a building's walls, where the models have no outer
    //     faces, nor over the void round a course);
    //   - the piece is seen: of six points on it (head, chest, hips, feet, the chest's two sides) at least SeenEnough with
    //     nothing on the line from the eye - SeenStay at or nearer than where the camera stands already, so it does not
    //     go in for a moment's cover (a post, a worker's arm, a crate's corner sweeping by).
    // Else the boom's own answer: in front of the wall, from where the piece is in view (only thin things between).
    // OrbitCamera also asks Clear (is the eye where it stands still in the clear?) - in for the view alone it waits
    // (OrbitCamera.HideGrace) - and Lost (at once only if the eye is not in the clear or sees none of the piece).
    public static class CameraSight
    {
        // Off: the camera stands in front of the first wall, as before R1127 ③ (a switch for comparing in the scans).
        public static bool Enabled = true;

        public const int SeenEnough = 2, SeenStay = 1;
        // The spots' spacing (m) and how many at most (a longer boom: wider apart), the depth of the world under a spot,
        // the step past a face just met, how many faces a line counts at most.
        const float Step = .3f, FloorReach = 40f, Skin = .03f;
        const int Spots = 10, Faces = 10;
        // The six points on the piece, over its steady point (OrbitCamera.SteadyPoint: the hips' height, 0.26 m over the
        // feet; the head's top 0.6 m over it): up, and out to the side (the view's right).
        static readonly Vector2[] Marks = { new Vector2(0f, .45f), new Vector2(0f, .25f), new Vector2(0f, .05f), new Vector2(0f, -.17f),
                                            new Vector2(-.2f, .25f), new Vector2(.2f, .25f) };

        static readonly RaycastHit[] met = new RaycastHit[16];

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Enabled = true;

        // The furthest spot along `back` (unit) from `pivot`, past `safe` (the sweep's answer) and up to `reach`, that the
        // camera may stand at; `safe` if none. `standing`: where it stands now (under zero: nowhere - after a cut).
        public static float Farthest(Vector3 pivot, Vector3 back, float safe, float reach, float radius, Vector3 body, Vector3 right,
                                     float standing, Transform own, Collider[] found)
        {
            if (!Enabled || safe >= reach - .01f) return safe;
            float step = Mathf.Max(Step, (reach - safe) / Spots);
            for (float d = reach; d > safe + step * .5f; d -= step)
            {
                Vector3 eye = pivot + back * d;
                // (the cheap and the likely failures first: in something, the piece hidden; then the floor, then inside)
                if (OrbitCamera.Touching(eye, radius, own, found)) continue;
                if (Seen(eye, body, right, d <= standing + step * .5f ? SeenStay : SeenEnough, own) && Under(eye, own) && Inside(pivot, eye, own) == 0)
                    return d;
            }
            return safe;
        }

        // Whether an eye at `eye` (on the boom from `pivot`) is in the clear: as Farthest's spots, the piece aside.
        public static bool Clear(Vector3 pivot, Vector3 eye, float radius, Transform own, Collider[] found) =>
            Enabled && !OrbitCamera.Touching(eye, radius, own, found) && Under(eye, own) && Inside(pivot, eye, own) == 0;

        // Whether an eye at `eye` must not be eased away from: within `near` of something, inside something, or none of
        // the piece in view.
        public static bool Lost(Vector3 pivot, Vector3 eye, float near, Vector3 body, Vector3 right, Transform own, Collider[] found) =>
            OrbitCamera.Touching(eye, near, own, found) || Inside(pivot, eye, own) != 0 || !Seen(eye, body, right, 1, own);

        // Whether at least `need` of the six points on the piece have nothing the camera stops at on the line from `eye`.
        public static bool Seen(Vector3 eye, Vector3 body, Vector3 right, int need, Transform own)
        {
            int seen = 0, left = Marks.Length;
            foreach (var m in Marks)
            {
                if (Open(eye, body + right * m.x + Vector3.up * m.y, own)) seen++;
                left--;
                if (seen >= need) return true;
                if (seen + left < need) return false;
            }
            return false;
        }

        // How many seen of the six (the editor's scans and the check).
        public static int SeenCount(Vector3 eye, Vector3 body, Vector3 right, Transform own)
        {
            int seen = 0;
            foreach (var m in Marks) if (Open(eye, body + right * m.x + Vector3.up * m.y, own)) seen++;
            return seen;
        }

        static bool Open(Vector3 from, Vector3 to, Transform own)
        {
            Vector3 d = to - from;
            float length = d.magnitude - .05f;
            if (length <= 0f) return true;
            d.Normalize();
            int n = Physics.RaycastNonAlloc(from, d, met, length, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
                if (OrbitCamera.Stops(met[i].collider, own)) return false;
            return !CameraSolids.Meets(from, d, length, out _);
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
