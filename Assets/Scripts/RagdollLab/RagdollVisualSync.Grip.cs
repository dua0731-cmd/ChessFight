using System.Collections.Generic;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    // R1155 (12-26, dy: "적을 붙잡을 때 팔이 적에 닿아있는게 아니라 너무 공중에 떠있는 모습"): a mitten that holds a pawn lies on it.
    // A hand is welded to the body it takes hold of from up to 5 cm away (PawnHand, grabContactDistance), that body is a pawn's
    // whatever piece is drawn over it, and a piece's mitten turns about the piece's own shoulder: drawn, a holding mitten hung
    // 3 to 24 cm off the one it held, and up to 35 cm on the PCs that draw the host's puppets (measured on all 36 pairs).
    // So once both are posed, the mitten goes onto the drawn body of the one it holds - one spot of it, for as long as the grip
    // lasts - and the arm is drawn out (or in) to it, as it is to a hold on a wall. Drawing only: the bodies, their joints and
    // what they weigh on each other are untouched.
    public partial class RagdollVisualSync
    {
        const float GripEase = 0.1f;       // s that a mitten takes onto the body
        const float GripBack = 0.2f;       // s back to its own place
        const float GripPress = 0.01f;     // m that it is pressed in, so that it touches from every side
        const float GripLongest = 0.56f;   // m from the shoulder to the mitten's middle: farther an arm is not drawn
        const float GripStray = 0.14f;     // m that the hand may stray from its spot, or the spot out of reach, before it takes another
        const float GripPause = 0.1f;      // s between two looks for a spot, while there is none within reach
        // Which spot it takes (BestSpot): just under the held one's own shoulders, where the piece is slim, instead of on the flare of
        // its skirt where the palm is; half round to this hand's side, as two hands take somebody by the waist.
        const float GripBelow = 0.08f;     // m under those shoulders
        const float GripRise = 0.16f;      // m that it may go up or down the body from the palms for that
        const float GripAround = 0.12f;    // m that a radian off that half way round costs
        const float GripShort = 0.2f;      // and a m of arm
        const float SpotApart = 0.045f;    // m between two spots of a body

        /// <summary>One mitten of a mesh, and the arm stub it is on.</summary>
        sealed class Mitten
        {
            public Vector3 ball;                   // its middle, in its bone's space
            public float radius;                   // m
            public float stub;                     // m from the shoulder to the stub's end, unstretched
        }

        sealed class Grip
        {
            public int arm = -1, hand = -1;        // this side's entries
            public Mesh worn;                      // the mesh that the mitten belongs to
            public Mitten mitten;
            public RagdollPawn on;                 // the one it lies on (null: nobody)
            public int spot;
            public float lift;                     // m that the mitten is kept off the spot, so that nothing beside it sinks in
            public float stray;                    // m from the palm to the spot when it was chosen
            public float look;                     // Time.time of the next look for a spot
            public float eased = 1f;               // 0..1: how far it has come from there to where it goes now
            public Vector3 from;                   // where it came from, in the chest body's space
            public Vector3 drawn;                  // where it was drawn last, in the chest body's space
        }

        readonly Grip[] grips = { new Grip(), new Grip() };
        int posedIn = -1, aheadIn = -1;    // the frame it was posed in last, and one in which a captor had it posed before its own turn

        /// <summary>This one's skeleton as it is drawn this frame, for the one whose mittens lie on it.</summary>
        void PoseAhead()
        {
            if (posedIn == Time.frameCount || pawn.VisualHeld || !isActiveAndEnabled) return;
            Pose();
            posedIn = aheadIn = Time.frameCount;
        }

        /// <summary>After this pawn is posed: each mitten that holds a pawn, onto it.</summary>
        void DrawGrips()
        {
            for (int side = 0; side < 2; side++)
            {
                Grip g = grips[side];
                RagdollPawn on = pawn.GripOf(side, out Vector3 palm, out Vector3 other);
                if (on == null && g.on == null && g.eased >= 1f) continue;   // nothing held, nothing to come back from
                if (!Measure(g, side)) continue;
                Transform arm = stretch[g.arm], hand = entries[g.hand].bone, chest = pawn.bodies[(int)BodyId.Chest].transform;
                Vector3 shoulder = arm.position, free = hand.TransformPoint(g.mitten.ball), goal = free;
                RagdollVisualSync body = on != null ? on.VisualSync : null;
                if (body != null) body.PoseAhead();
                bool lies = false;
                Vector3 at = default, normal = default;
                if (body != null && g.on == on && body.SpotAt(g.spot, out at, out normal))
                    lies = Vector3.Distance(palm, at) < g.stray + GripStray && Vector3.Distance(shoulder, at) < GripLongest + GripStray;
                if (body != null && !lies && Time.time >= g.look)
                {
                    g.look = Time.time + GripPause;
                    if (body.BestSpot(palm, other, shoulder, chest, side == 0 ? -1f : 1f, g.mitten.radius, out int spot, out float lift))
                    {
                        Turn(g, on, g.on != null || g.eased < 1f ? g.drawn : chest.InverseTransformPoint(free));
                        lies = body.SpotAt(spot, out at, out normal);
                        g.spot = spot;
                        g.lift = lift;
                        g.stray = Vector3.Distance(palm, at);
                    }
                }
                if (!lies && g.on != null) Turn(g, null, g.drawn);
                if (lies) goal = at + normal * (g.mitten.radius - GripPress + g.lift);
                g.eased = Mathf.MoveTowards(g.eased, 1f, Time.deltaTime / (lies ? GripEase : GripBack));
                float s = g.eased * g.eased * (3f - 2f * g.eased);
                Vector3 middle = s < 1f ? Vector3.Lerp(chest.TransformPoint(g.from), goal, s) : goal;
                g.drawn = chest.InverseTransformPoint(middle);
                if (lies || s < 1f) DrawArmTo(g, arm, hand, free, middle, side == 0 ? -1f : 1f);
            }
        }

        static void Turn(Grip g, RagdollPawn on, Vector3 from)
        {
            g.on = on;
            g.from = from;
            g.eased = 0f;
        }

        /// <summary>The drawn arm turned about its shoulder and drawn out (or in) until its mitten's middle is at a place.</summary>
        void DrawArmTo(Grip g, Transform arm, Transform hand, Vector3 now, Vector3 to, float outward)
        {
            Vector3 shoulder = arm.position, way = to - shoulder;
            float reach = Mathf.Min(way.magnitude, GripLongest);
            if (reach < 0.02f) return;
            // The stub is stretched along the arm body's own X: how much longer, so that the mitten is that far from the shoulder?
            Vector3 along = arm.rotation * new Vector3(outward, 0f, 0f), rest = now - shoulder;
            float ahead = Vector3.Dot(rest, along);
            float longer = -ahead + Mathf.Sqrt(Mathf.Max(0f, reach * reach - rest.sqrMagnitude + ahead * ahead));
            longer = Mathf.Max(longer, -0.6f * g.mitten.stub);
            Quaternion turn = Quaternion.FromToRotation(rest + along * longer, way);
            Vector3 handAt = shoulder + turn * (hand.position - shoulder + along * longer);
            hand.SetPositionAndRotation(handAt, turn * hand.rotation);
            arm.rotation = turn * arm.rotation;
            Vector3 scale = arm.localScale;
            arm.localScale = new Vector3(Mathf.Max(0.1f, scale.x + longer / Mathf.Max(0.02f, g.mitten.stub)), scale.y, scale.z);
        }

        static readonly Dictionary<Mesh, Mitten>[] mittensOf = { new Dictionary<Mesh, Mitten>(), new Dictionary<Mesh, Mitten>() };

        /// <summary>This side's mitten on the mesh that is worn now (false: it has none that can be measured).</summary>
        bool Measure(Grip g, int side)
        {
            SkinnedMeshRenderer skin = pawn.skin;
            Mesh mesh = skin != null && skin.enabled ? skin.sharedMesh : null;
            if (mesh == null || !mesh.isReadable) return false;
            if (g.worn == mesh) return g.mitten != null;
            g.worn = mesh;
            BodyId body = side == 0 ? BodyId.ArmL : BodyId.ArmR;
            for (int i = 0; i < entries.Length; i++)
            {
                if (entries[i].driverA == (int)body && stretch[i] != null) g.arm = i;
                if (entries[i].driverA == (int)body + 1 && IsHand(entries[i])) g.hand = i;
            }
            if (!mittensOf[side].TryGetValue(mesh, out g.mitten)) mittensOf[side][mesh] = g.mitten = MakeMitten(g, side, skin, mesh);
            return g.mitten != null;
        }

        /// <summary>Measured at rest, in the pawn's own space: a ball with a cuff, as thick as it is across the arm, at the arm's end.</summary>
        Mitten MakeMitten(Grip g, int side, SkinnedMeshRenderer skin, Mesh mesh)
        {
            if (g.arm < 0 || g.hand < 0) return null;
            Transform[] bones = skin.bones;
            int hand = System.Array.IndexOf(bones, entries[g.hand].bone), arm = System.Array.IndexOf(bones, entries[g.arm].bone);
            if (hand < 0 || arm < 0) return null;
            Matrix4x4 toPawn = transform.worldToLocalMatrix * skin.transform.localToWorldMatrix;
            Vector3[] vertices = mesh.vertices;
            BoneWeight[] weights = mesh.boneWeights;
            float outward = side == 0 ? -1f : 1f, shoulder = restAt[g.arm].x + pieceShift[g.arm].x, end = float.MinValue;
            Bounds mitten = default;
            bool any = false;
            for (int i = 0; i < weights.Length; i++)
            {
                if (weights[i].weight0 < 0.5f || weights[i].boneIndex0 != hand && weights[i].boneIndex0 != arm) continue;
                Vector3 at = toPawn.MultiplyPoint3x4(vertices[i]);
                if (weights[i].boneIndex0 == arm) end = Mathf.Max(end, (at.x - shoulder) * outward);
                else if (any) mitten.Encapsulate(at);
                else { mitten = new Bounds(at, Vector3.zero); any = true; }
            }
            if (!any || end <= 0f) return null;
            float radius = 0.25f * (mitten.size.y + mitten.size.z);
            Vector3 middle = mitten.center + new Vector3(outward * (mitten.extents.x - radius), 0f, 0f);
            return new Mitten { ball = mesh.bindposes[hand].MultiplyPoint3x4(toPawn.inverse.MultiplyPoint3x4(middle)), radius = radius, stub = end };
        }

        // ------------------------------------------------------------------ the body that is held

        /// <summary>Where a mitten may lie on a mesh: places on its faces about SpotApart from one another, on the body alone (hips
        /// to head; no arm, hand, foot or tuft of a mane). A place is what its face's three corners are, by these shares.</summary>
        sealed class Spots
        {
            public int count;
            public Vector3[] share;          // one a spot
            public Vector3[] at, normal;     // three a spot, in the mesh's space
            public BoneWeight[] weights;
            public Matrix4x4[] bind;
            public int[] bones;              // the ones that these weights name
        }

        static readonly Dictionary<Mesh, Spots> spotsOf = new Dictionary<Mesh, Spots>();
        Mesh spotMesh;
        Spots spots;
        Transform[] spotBones;

        /// <summary>What a mesh needs measured for its grips is measured once, when a pawn first wears it, not in the middle of a grab.
        /// Every frame looks, as others change what is worn: a piece put on, its smooth copy a moment later (GameCharacters).</summary>
        void ReadyGrips()
        {
            if (pawn.skin == null || pawn.skin.sharedMesh == spotMesh) return;
            HasSpots();
            for (int side = 0; side < 2; side++) Measure(grips[side], side);
        }

        bool HasSpots()
        {
            SkinnedMeshRenderer skin = pawn.skin;
            Mesh mesh = skin != null && skin.enabled ? skin.sharedMesh : null;
            if (mesh == null || !mesh.isReadable) return false;
            if (spotMesh == mesh) return spots != null;
            spotMesh = mesh;
            spotBones = skin.bones;
            if (!spotsOf.TryGetValue(mesh, out spots)) spotsOf[mesh] = spots = MakeSpots(mesh, spotBones, transform.worldToLocalMatrix * skin.transform.localToWorldMatrix);
            return spots != null;
        }

        static bool IsBody(Transform bone)
        {
            if (bone == null) return false;
            string name = bone.name;
            foreach (string part in BodyBones) if (name.EndsWith(part, System.StringComparison.Ordinal)) return true;
            return false;
        }

        static readonly string[] BodyBones = { "Hips", "Spine", "Spine1", "Spine2", "Neck", "Head" };

        static Spots MakeSpots(Mesh mesh, Transform[] bones, Matrix4x4 toPawn)
        {
            Vector3[] vertices = mesh.vertices, normals = mesh.normals;
            BoneWeight[] weights = mesh.boneWeights;
            Matrix4x4[] bind = mesh.bindposes;
            int[] faces = mesh.triangles;
            if (normals.Length != vertices.Length || weights.Length != vertices.Length || bones.Length < bind.Length) return null;
            var body = new bool[bones.Length];
            for (int i = 0; i < bones.Length; i++) body[i] = IsBody(bones[i]);
            var taken = new HashSet<Vector3Int>();
            var shares = new List<Vector3>();
            var corners = new List<int>();
            void Take(Vector3 at, Vector3 share, int i, int j, int k)
            {
                Vector3 cell = at / SpotApart;
                if (!taken.Add(new Vector3Int(Mathf.FloorToInt(cell.x), Mathf.FloorToInt(cell.y), Mathf.FloorToInt(cell.z)))) return;
                shares.Add(share);
                corners.Add(i);
                corners.Add(j);
                corners.Add(k);
            }
            // Its corners first; then the inside of the faces that are larger than two spots are apart (a low-poly body's are).
            var place = new Vector3[vertices.Length];
            for (int i = 0; i < vertices.Length; i++)
            {
                if (!body[weights[i].boneIndex0]) continue;
                place[i] = toPawn.MultiplyPoint3x4(vertices[i]);
                Take(place[i], new Vector3(1f, 0f, 0f), i, i, i);
            }
            for (int f = 0; f + 2 < faces.Length; f += 3)
            {
                int i = faces[f], j = faces[f + 1], k = faces[f + 2];
                if (!body[weights[i].boneIndex0] || !body[weights[j].boneIndex0] || !body[weights[k].boneIndex0]) continue;
                Vector3 a = place[i], b = place[j], c = place[k];
                float longest = Mathf.Max((a - b).sqrMagnitude, Mathf.Max((b - c).sqrMagnitude, (c - a).sqrMagnitude));
                if (longest <= SpotApart * SpotApart) continue;
                int parts = Mathf.Min(32, Mathf.CeilToInt(Mathf.Sqrt(longest) / SpotApart));
                for (int u = 0; u <= parts; u++)
                    for (int v = 0; u + v <= parts; v++)
                    {
                        Vector3 share = new Vector3(u, v, parts - u - v) / parts;
                        Take(a * share.x + b * share.y + c * share.z, share, i, j, k);
                    }
            }
            if (shares.Count == 0) return null;
            var made = new Spots
            {
                count = shares.Count, share = shares.ToArray(), bind = bind,
                at = new Vector3[corners.Count], normal = new Vector3[corners.Count], weights = new BoneWeight[corners.Count],
            };
            var moved = new SortedSet<int>();
            for (int c = 0; c < corners.Count; c++)
            {
                made.at[c] = vertices[corners[c]];
                made.normal[c] = normals[corners[c]];
                BoneWeight w = made.weights[c] = weights[corners[c]];
                if (w.weight0 > 0f) moved.Add(w.boneIndex0);
                if (w.weight1 > 0f) moved.Add(w.boneIndex1);
                if (w.weight2 > 0f) moved.Add(w.boneIndex2);
                if (w.weight3 > 0f) moved.Add(w.boneIndex3);
            }
            made.bones = new List<int>(moved).ToArray();
            foreach (int bone in made.bones) if (bone >= bind.Length || bones[bone] == null) return null;
            return made;
        }

        // This frame's bones as the mesh moves by them; filled by HasBones, before one or all of the spots are looked at.
        Matrix4x4[] spotSkin;

        bool HasBones()
        {
            if (!HasSpots()) return false;
            if (spotSkin == null || spotSkin.Length != spots.bind.Length) spotSkin = new Matrix4x4[spots.bind.Length];
            foreach (int bone in spots.bones)
            {
                if (spotBones[bone] == null) return false;
                spotSkin[bone] = spotBones[bone].localToWorldMatrix * spots.bind[bone];
            }
            return true;
        }

        /// <summary>A spot of this one as it is drawn now, and the way out from the body there.</summary>
        bool SpotAt(int spot, out Vector3 at, out Vector3 normal)
        {
            at = normal = default;
            if (spot < 0 || !HasBones() || spot >= spots.count) return false;
            Place(spot, out at, out normal);
            return true;
        }

        void Place(int spot, out Vector3 at, out Vector3 normal)
        {
            at = normal = default;
            Vector3 share = spots.share[spot];
            for (int c = 0; c < 3; c++)
            {
                if (share[c] <= 0f) continue;
                int corner = spot * 3 + c;
                BoneWeight w = spots.weights[corner];
                if (w.weight0 > 0f) Skin(w.boneIndex0, w.weight0 * share[c], corner, ref at, ref normal);
                if (w.weight1 > 0f) Skin(w.boneIndex1, w.weight1 * share[c], corner, ref at, ref normal);
                if (w.weight2 > 0f) Skin(w.boneIndex2, w.weight2 * share[c], corner, ref at, ref normal);
                if (w.weight3 > 0f) Skin(w.boneIndex3, w.weight3 * share[c], corner, ref at, ref normal);
            }
            normal = normal.normalized;
        }

        void Skin(int bone, float weight, int corner, ref Vector3 at, ref Vector3 normal)
        {
            at += spotSkin[bone].MultiplyPoint3x4(spots.at[corner]) * weight;
            normal += spotSkin[bone].MultiplyVector(spots.normal[corner]).normalized * weight;
        }

        // While a spot is looked for: where all of this one's are, and what each would cost.
        Vector3[] placeAt, placeNormal;
        float[] placeCost;
        const int GripTries = 12;

        /// <summary>
        /// The spot of this one that a hand takes (GripBelow and the ones after it), and how far off it a mitten must be kept so
        /// that nothing beside it - the flare of a skirt, a collar - sinks into it deeper than the spot does.
        /// </summary>
        bool BestSpot(Vector3 palm, Vector3 other, Vector3 shoulder, Transform captor, float side, float radius, out int spot, out float lift)
        {
            spot = -1;
            lift = 0f;
            if (!HasBones()) return false;
            if (placeAt == null || placeAt.Length < spots.count)
            {
                placeAt = new Vector3[spots.count];
                placeNormal = new Vector3[spots.count];
                placeCost = new float[spots.count];
            }
            // Up and down the body from the middle between the palms, so that both hands take it at one height; only a body that
            // lies across the captor's way is held by two places as far apart as the palms are.
            Vector3 up = pawn.bodies[(int)BodyId.Chest].transform.up, middle = 0.5f * (palm + other), axis = Shoulders(), outward = captor.right * side;
            float height = Vector3.Dot(middle, up) + Mathf.Clamp(Vector3.Dot(axis - middle, up) - GripBelow, -GripRise, GripRise)
                           + Vector3.Dot(palm - middle, up) * Mathf.Abs(Vector3.Dot(outward, up));
            Vector3 aim = Vector3.ProjectOnPlane(captor.position - axis, up).normalized + Vector3.ProjectOnPlane(outward, up);
            for (int i = 0; i < spots.count; i++)
            {
                Place(i, out placeAt[i], out placeNormal[i]);
                Vector3 back = shoulder - placeAt[i];
                float far = back.magnitude;
                if (Vector3.Dot(placeNormal[i], back) < 0.1f * far || far > GripLongest + radius)
                {
                    placeCost[i] = float.MaxValue;
                    continue;
                }
                placeCost[i] = Mathf.Abs(Vector3.Dot(placeAt[i], up) - height) + GripShort * far
                               + GripAround * Mathf.Deg2Rad * Vector3.Angle(Vector3.ProjectOnPlane(placeAt[i] - axis, up), aim);
            }
            float best = float.MaxValue;
            for (int k = 0; k < GripTries; k++)
            {
                int next = -1;
                for (int i = 0; i < spots.count; i++)
                    if (placeCost[i] < float.MaxValue && (next < 0 || placeCost[i] < placeCost[next])) next = i;
                if (next < 0) break;
                float off = Lift(next, radius), cost = placeCost[next] + off;
                placeCost[next] = float.MaxValue;
                if (cost >= best) continue;
                best = cost;
                spot = next;
                lift = off;
            }
            return spot >= 0;
        }

        float Lift(int spot, float radius)
        {
            float lift = 0f;
            for (int k = 0; k < 3; k++)
            {
                Vector3 middle = placeAt[spot] + placeNormal[spot] * (radius - GripPress + lift);
                float nearest = float.MaxValue;
                for (int i = 0; i < spots.count; i++) nearest = Mathf.Min(nearest, (placeAt[i] - middle).sqrMagnitude);
                float sunk = radius - Mathf.Sqrt(nearest) - GripPress;
                if (sunk < 0.002f) break;
                lift += sunk;
            }
            return lift;
        }

        /// <summary>The middle between this one's shoulders, as they are drawn.</summary>
        Vector3 Shoulders()
        {
            Vector3 sum = default;
            int n = 0;
            foreach (Transform arm in stretch)
            {
                if (arm == null) continue;
                sum += arm.position;
                n++;
            }
            return n > 0 ? sum / n : pawn.bodies[(int)BodyId.Chest].position;
        }
    }
}
