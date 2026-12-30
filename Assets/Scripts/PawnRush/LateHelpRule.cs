using System.Collections.Generic;
using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.PawnRush
{
    /// <summary>
    /// R1258 (dy, 2026-12-30; 폰 러쉬 추가판 only): who is helped, and when. The moment the first of all comes into the last section (the
    /// throne room), whoever is far behind becomes the pawn on the 7th rank; whoever is still out there a while later too. Coming in,
    /// each of them turns into the pawn that refused its promotion - the farther behind it was, the bigger; one that was only a little
    /// late stays as it is. Judged where the match is simulated; every PC tells the camera where the hall is.
    /// </summary>
    [DefaultExecutionOrder(-40)]
    public sealed class LateHelpRule : MonoBehaviour
    {
        const float Behind = 24f;                    // m of the way still to go, as the first comes in
        const float StillOut = 7f;                   // s after that: whoever is not in yet
        const float GiantFrom = 40f, GiantFull = 140f;   // m behind: the smallest giant, the biggest
        const float LateFrom = 11f, LateFull = 34f;      // or s after the first one
        const float Least = 6.5f, Most = 13.5f;          // times a pawn's size
        const float LeastSeconds = 15f, MostSeconds = 19f;

        sealed class Late { public float Behind; public bool Seventh, In; }

        CrownFinish finish;
        PawnRushRound round;
        PawnRushSection hall;
        float lookAt, firstIn = -1f;
        readonly Dictionary<CrownFinish.Runner, Late> known = new Dictionary<CrownFinish.Runner, Late>();
        readonly Dictionary<ProgressPath, List<Vector3>[]> paths = new Dictionary<ProgressPath, List<Vector3>[]>();

        /// <summary>For the tests: nobody has come in yet.</summary>
        public void Restart()
        {
            firstIn = -1f;
            known.Clear();
        }

        void Awake() => finish = GetComponent<CrownFinish>();

        void OnDestroy()
        {
            if (hall != null && LateHelp.Hall == hall.transform) LateHelp.Hall = null;
        }

        void FindHall()
        {
            if (hall != null && hall.isActiveAndEnabled || Time.time < lookAt) return;
            lookAt = Time.time + 1f;
            hall = null;
            foreach (var s in FindObjectsByType<PawnRushSection>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                if (s.Kind == PawnRushSection.SlotKind.Final) hall = s;
            if (hall == null) return;
            round = FindFirstObjectByType<PawnRushRound>();
            paths.Clear();
            Restart();
            Bounds box = default;
            bool any = false;
            foreach (var beat in hall.Beats)
            {
                var b = new Bounds();
                b.SetMinMax(beat.min, beat.max);
                if (!any) box = b; else box.Encapsulate(b);
                any = true;
            }
            if (!any) box = new Bounds(new Vector3(0f, 12f, 25f), new Vector3(24f, 40f, 50f));
            // The beats' boxes stand a metre out of the walls.
            box.SetMinMax(new Vector3(box.min.x + 1f, box.min.y, Mathf.Max(box.min.z, hall.EntryLocal.position.z) + 1.6f), new Vector3(box.max.x - 1f, box.max.y, box.max.z - 2.6f));
            LateHelp.Hall = hall.transform;
            LateHelp.HallBox = box;
        }

        void FixedUpdate()
        {
            if (!PawnRushPlus.On || finish == null) return;
            FindHall();
            if (hall == null || !finish.Authority || finish.Winner != PawnRushFinish.None) return;
            if (LateHelp.Seventh == null || LateHelp.Giant == null) return;
            foreach (var r in finish.Runners)
            {
                if (r == null || (r.Team != Teams.White && r.Team != Teams.Black)) continue;
                var body = r.Driver is Object o && o == null ? null : r.Driver?.FollowTarget;
                if (body == null) continue;
                if (!known.TryGetValue(r, out var late)) known[r] = late = new Late();
                if (late.In) continue;
                bool inside = Inside(body.position);
                if (firstIn < 0f)
                {
                    if (!inside) continue;
                    late.In = true;
                    First(r);
                    continue;
                }
                float since = Time.time - firstIn;
                if (!inside)
                {
                    if (!late.Seventh && since > StillOut && Remaining(r, body.position) > 6f) Help(r, late);
                    continue;
                }
                late.In = true;
                if (!late.Seventh) continue;
                LateHelp.Seventh(r.Driver, false);
                float k = Mathf.Max(Mathf.InverseLerp(GiantFrom, GiantFull, late.Behind), Mathf.InverseLerp(LateFrom, LateFull, since));
                if (k > 0f) LateHelp.Giant(r.Driver, Mathf.Lerp(Least, Most, k), Mathf.Lerp(LeastSeconds, MostSeconds, k));
            }
        }

        /// <summary>The first of all is in: how far is everyone else?</summary>
        void First(CrownFinish.Runner first)
        {
            firstIn = Time.time;
            Debug.Log($"[PawnRush] 알현실 첫 도착: {first.Name}");
            foreach (var r in finish.Runners)
            {
                if (r == null || r == first || (r.Team != Teams.White && r.Team != Teams.Black)) continue;
                var body = r.Driver is Object o && o == null ? null : r.Driver?.FollowTarget;
                if (body == null) continue;
                if (!known.TryGetValue(r, out var late)) known[r] = late = new Late();
                if (Inside(body.position)) { late.In = true; continue; }
                late.Behind = Remaining(r, body.position);
                if (late.Behind > Behind) Help(r, late);
            }
        }

        void Help(CrownFinish.Runner r, Late late)
        {
            late.Seventh = true;
            LateHelp.Seventh(r.Driver, true);
        }

        bool Inside(Vector3 at)
        {
            Vector3 l = hall.transform.InverseTransformPoint(at), door = hall.EntryLocal.position;
            var box = LateHelp.HallBox;
            return l.z > door.z + .4f && l.z < box.max.z + 6f && l.x > box.min.x - 3f && l.x < box.max.x + 3f && l.y > door.y - 9f && l.y < box.max.y + 2f;
        }

        /// <summary>Metres of the way still to go to the throne room's door.</summary>
        float Remaining(CrownFinish.Runner r, Vector3 at)
        {
            float straight = Vector3.Distance(at, hall.EntryWorld.position);
            if (round == null || !round.HasBuilt) return straight;
            var here = round.SectionAt(at, out _);
            if (here == null || here == hall) return straight;
            float left = 0f;
            bool counting = false;
            foreach (var s in round.Sections)
            {
                if (s == null || s == hall) continue;
                if (s != here && !counting) continue;
                var path = PathOf(s, r.Team);
                if (path == null) left += counting ? 40f : 0f;
                else left += ProgressPath.Length(path) - (counting ? 0f : ProgressPath.Along(path, at, out _));
                counting = true;
            }
            return Mathf.Max(left, straight);
        }

        List<Vector3> PathOf(PawnRushSection s, int team)
        {
            var path = s.GetComponentInChildren<ProgressPath>(true);
            if (path == null || path.Count < 2) return null;
            if (!paths.TryGetValue(path, out var both)) paths[path] = both = new[] { path.World(Teams.White), path.World(Teams.Black) };
            return both[team == Teams.Black ? 1 : 0];
        }
    }
}
