using System.Collections.Generic;
using ChessFight.Network;
using ChessFight.ProtectKing;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // R544 (승규 11-10, "온라인은 따로 만들어"): who is on a floating drum and how hard they land, the same way on every PC.
    // The host runs every piece's physics; a client draws them as puppets posed from the host's snapshots (RagdollPawn
    // puppet mode: kinematic bodies, no velocity of their own). So each PC watches the pieces it draws:
    //   the host's pieces   their physics velocity (ImportedObstacleActor.Velocity)
    //   a client's puppets  how far they moved since the last step, smoothed over the snapshots' steps
    // Pieces are followed from Watch m above the top, so a puppet's fall speed is known by the time it lands.
    // R1173: once a physics step, and heights are measured off the leaning top, not a level one.
    public sealed partial class GardenDrumDip
    {
        const float Watch = 4f;                  // m over the top where pieces are followed
        const float OnTop = .45f, OffTop = .65f; // m over the top: a piece's feet count as on it / off it again
        const float Under = .3f;                 // m under the top they may be
        const float Rearm = .5f;                 // s out of sight before a piece is followed afresh

        sealed class Track { public Vector3 last, velocity; public float seen; public bool on, fresh; }

        Vector2 load;                            // the standing pieces' offsets, summed (section east, north; 1 = the edge)
        readonly List<ImportedObstacleActor> standing = new List<ImportedObstacleActor>();
        readonly Dictionary<ImportedObstacleActor, Track> tracks = new Dictionary<ImportedObstacleActor, Track>();
        readonly HashSet<ImportedObstacleActor> seen = new HashSet<ImportedObstacleActor>();
        static readonly Collider[] hits = new Collider[256];   // twelve ragdolls' parts

        // R1194: the host's lean. A puppet's landing is read off its moves, so a client's drum was kicked a little harder or
        // softer than the host's and rocked apart from it for seconds. The client goes on stepping its own spring and takes off
        // what it is out by, a share a step (no jump); with no word (the host has gone) it is just its own spring again.
        const float LeanMost = 16f;              // degrees (GardenDrumRules.MaxTilt), in signed bytes: 0.13 a step, 0.7 cm at the rim
        const float Pull = 12f, PullSpeed = 40f; // 1/s, 1/s2: how fast the difference goes, and its speed with it
        double owedX, owedZ;                     // degrees still to take off

        public int NetBytes => 2;

        public void WriteNet(ref NetBlock block)
        {
            block.U8(Mathf.RoundToInt(Mathf.Clamp((float)rock.X / LeanMost, -1f, 1f) * 127f) + 128);
            block.U8(Mathf.RoundToInt(Mathf.Clamp((float)rock.Z / LeanMost, -1f, 1f) * 127f) + 128);
        }

        public void ReadNet(ref NetBlock block)
        {
            owedX = (block.ReadU8() - 128) / 127.0 * LeanMost - rock.X;
            owedZ = (block.ReadU8() - 128) / 127.0 * LeanMost - rock.Z;
        }

        void Follow(float dt)
        {
            if (calm) { owedX = owedZ = 0; return; }
            double share = 1.0 - System.Math.Exp(-Pull * dt), x = owedX * share, z = owedZ * share;
            rock.SpeedX += owedX * PullSpeed * dt;
            rock.SpeedZ += owedZ * PullSpeed * dt;
            rock.X += x;
            rock.Z += z;
            owedX -= x;
            owedZ -= z;
        }

        void Gather(float t, float dt)
        {
            standing.Clear();
            load = Vector2.zero;
            seen.Clear();
            var top = transform.position;        // its root is the middle of its top
            var up = transform.up;
            float reach = radius + .3f, low = radius * .3f;   // the low edge hangs under the middle
            int n = Physics.OverlapBoxNonAlloc(top + Vector3.up * ((Watch - low) * .5f), new Vector3(reach, (Watch + low) * .5f, reach),
                hits, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var actor = ImportedObstacleActor.Find(hits[i]);
                if (actor == null || !actor.isActiveAndEnabled || !seen.Add(actor)) continue;
                var p = actor.Position;
                // A piece the host simulates here has its own velocity; a puppet (kinematic) is read from its moves.
                bool simulated = actor.CanReceiveObstacle;
                if (!tracks.TryGetValue(actor, out var k) || t - k.seen > Rearm)
                {
                    k = new Track { last = p, velocity = simulated ? actor.Velocity : Vector3.zero, fresh = true };
                    tracks[actor] = k;
                }
                else if (simulated) k.velocity = actor.Velocity;
                else if (dt > 1e-4f)
                {
                    k.velocity = Vector3.Lerp(k.velocity, (p - k.last) / dt, 1f - Mathf.Exp(-12f * dt));
                    k.fresh = false;
                }
                k.last = p;
                k.seen = t;

                var off = p - top;
                float over = Vector3.Dot(off, up);
                off -= up * over;
                bool on = off.magnitude < radius + .2f && over > -Under && over < (k.on ? OffTop : OnTop);
                var flat = ToSection(off) / radius;
                var offset = Vector2.ClampMagnitude(new Vector2(flat.x, flat.z), 1f);
                // A puppet first seen already on it came on from the side, its fall unknown: a light landing.
                if (on && !k.on) Land(offset, k.fresh && !simulated ? 3f : -k.velocity.y);
                k.on = on;
                if (!on) continue;
                standing.Add(actor);
                load += offset;
            }
            // A piece gone from over the drum is off it, even if it comes back before it is followed afresh.
            foreach (var pair in tracks)
                if (!seen.Contains(pair.Key)) pair.Value.on = false;
            if (tracks.Count > 32) tracks.Clear();
        }
    }
}
