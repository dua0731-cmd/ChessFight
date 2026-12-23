using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // R1149: a way back that a pawn fits in. The start's and the checkpoints' spots are points of the level, and a look at every
    // one of them (12-23) found some inside what was built or moves there: six of the library's in the typewriter's slope, two
    // at its narrow portal, the King's cabinet's flap passing through six, its tower's column.
    // A pawn put into a wall stays there. Every way back asks here first (the match host's: a fall's, the stuck key's, a player
    // coming back; the playtests' too): a spot a standing pawn fits in is returned as it is. Else the nearest other spot of the
    // same checkpoint (or of the team's start) that is free, has its floor and nobody on it; else, where only something that
    // moves is in the way, a step aside; else the same place higher up, on what covers it (a slope); else one of the others the
    // same way; else the spot as it was. A spot with nothing under it (the solo way back to a checkpoint is the middle of its
    // trigger: over the hole of a stair tower) goes to a spot of its checkpoint that has its floor.
    public static class FreeSpot
    {
        // A standing pawn's trunk over its feet (not the shins: a step or a rough floor is no wall).
        const float Low = .45f, High = 1.05f, Trunk = .24f;
        // How far over a spot its floor may turn out to be, and how far off the floor of a spot may be.
        const float Rise = 1.2f, FloorOff = .35f, Fall = 6f, Foot = .2f;
        const float Same = .05f;

        static readonly Collider[] touched = new Collider[64];

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Hook() => PlaytestSpawner.FitSpot = Near;

        // The place to put `who` back on for the spot `at` (a point on the floor, where the feet go).
        public static Vector3 Near(Vector3 at, ICharacterDriver who = null)
        {
            bool fits = Fits(at, out bool built);
            if (fits && Under(at)) return at;
            var others = Others(at);
            others.Sort((a, b) => (a - at).sqrMagnitude.CompareTo((b - at).sqrMagnitude));
            foreach (var p in others) if (Fits(p, out _) && Floor(p) && !Taken(p, who)) return Said(at, p, "옆자리");
            if (fits) return at;
            Vector3 up;
            if (!built && Aside(at, who, out up)) return Said(at, up, "한 걸음 옆");
            if (Above(at, out up)) return Said(at, up, "그 위");
            foreach (var p in others) if (Above(p, out up) && !Taken(up, who)) return Said(at, up, "옆자리 위");
            foreach (var p in others) if (Fits(p, out _) && Floor(p)) return Said(at, p, "옆자리(누가 서 있음)");
            return at;
        }

        static Vector3 Said(Vector3 at, Vector3 to, string how)
        {
            Debug.Log($"[PawnRush] 되돌아갈 자리 {at:0.0}에 설 수 없어 {how} {to:0.0}(으)로 세움");
            return to;
        }

        // Nothing solid but characters in the way of a pawn standing there. built: something in the way stands still.
        static bool Fits(Vector3 at, out bool built)
        {
            built = false;
            bool fits = true;
            int n = Physics.OverlapCapsuleNonAlloc(at + Vector3.up * Low, at + Vector3.up * High, Trunk, touched, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                if (touched[i] == null || touched[i].GetComponentInParent<ICharacterDriver>() != null) continue;
                fits = false;
                if (touched[i].attachedRigidbody == null) built = true;
            }
            return fits;
        }

        // Anything at all to come down on under a spot.
        static bool Under(Vector3 at)
        {
            foreach (var hit in Physics.RaycastAll(at + Vector3.up * .6f, Vector3.down, .6f + Fall, ~0, QueryTriggerInteraction.Ignore))
                if (hit.collider.GetComponentInParent<ICharacterDriver>() == null) return true;
            return false;
        }

        // A step or three off the spot, the world's -z first, to where a pawn can be left standing with nothing built between.
        static bool Aside(Vector3 at, ICharacterDriver who, out Vector3 to)
        {
            to = at;
            for (int ring = 1; ring <= 3; ring++)
                for (int k = 0; k < 8; k++)
                {
                    var step = Quaternion.Euler(0f, (k % 2 == 0 ? k / 2 : -(k + 1) / 2) * 45f, 0f) * Vector3.back * (ring * .5f);
                    if (!Fits(at + step, out _) || !Stands(at + step) || Taken(at + step, who) || Wall(at, step)) continue;
                    to = at + step;
                    return true;
                }
            return false;
        }

        static bool Wall(Vector3 at, Vector3 step)
        {
            foreach (var hit in Physics.RaycastAll(at + Vector3.up * .75f, step.normalized, step.magnitude + Trunk, ~0, QueryTriggerInteraction.Ignore))
                if (hit.collider.attachedRigidbody == null && hit.collider.GetComponentInParent<ICharacterDriver>() == null) return true;
            return false;
        }

        // Another character standing there.
        static bool Taken(Vector3 at, ICharacterDriver who)
        {
            int n = Physics.OverlapCapsuleNonAlloc(at + Vector3.up * Low, at + Vector3.up * High, Trunk + .1f, touched, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var other = touched[i] != null ? touched[i].GetComponentInParent<ICharacterDriver>() : null;
                if (other != null && !ReferenceEquals(other, who)) return true;
            }
            return false;
        }

        // Its floor under it and a foot's width round it, none of it moving: not on the very edge (the King's cabinet's third
        // checkpoint is a metre from one), nor on a bead that is about to go.
        static bool Stands(Vector3 at) => Floor(at, true) && Floor(at + Vector3.right * Foot, true) && Floor(at + Vector3.left * Foot, true)
                                          && Floor(at + Vector3.forward * Foot, true) && Floor(at + Vector3.back * Foot, true);

        // A floor to stand on, about where the spot has it (still: one that does not move).
        static bool Floor(Vector3 at, bool still = false)
        {
            foreach (var hit in Physics.RaycastAll(at + Vector3.up * .6f, Vector3.down, .6f + FloorOff, ~0, QueryTriggerInteraction.Ignore))
                if (hit.normal.y > .6f && hit.point.y - at.y < FloorOff && (!still || hit.collider.attachedRigidbody == null)
                    && hit.collider.GetComponentInParent<ICharacterDriver>() == null) return true;
            return false;
        }

        // The lowest floor over the spot a pawn can stand on: the top of what it is inside of. Nothing that moves.
        static bool Above(Vector3 at, out Vector3 up)
        {
            up = at;
            bool found = false;
            foreach (var hit in Physics.RaycastAll(at + Vector3.up * (Rise + .1f), Vector3.down, Rise + .08f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.normal.y <= .6f || hit.collider.attachedRigidbody != null || (found && hit.point.y >= up.y)) continue;
                if (!Fits(hit.point, out _)) continue;
                up = hit.point;
                found = true;
            }
            return found;
        }

        // The other spots of what this one belongs to: its checkpoint's, or its team's at the start.
        static List<Vector3> Others(Vector3 at)
        {
            var list = new List<Vector3>();
            foreach (var cp in Object.FindObjectsByType<CourseCheckpoint>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                bool own = (cp.GetComponent<Checkpoint>().RespawnPosition - at).sqrMagnitude < Same * Same;
                for (int i = 0; i < cp.SpotCount && !own; i++) own = (cp.SpotWorld(i) - at).sqrMagnitude < Same * Same;
                if (!own) continue;
                for (int i = 0; i < cp.SpotCount; i++) if ((cp.SpotWorld(i) - at).sqrMagnitude >= Same * Same) list.Add(cp.SpotWorld(i));
                return list;
            }
            var starts = Object.FindObjectsByType<SpawnPoint>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            foreach (var s in starts)
            {
                if ((s.transform.position - at).sqrMagnitude >= Same * Same) continue;
                foreach (var o in starts) if (o != s && o.Team == s.Team) list.Add(o.transform.position);
                break;
            }
            return list;
        }
    }
}
