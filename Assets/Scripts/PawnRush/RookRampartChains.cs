using System;
using System.Collections.Generic;
using ChessFight.Game;
using UnityEngine;
using UnityEngine.Rendering;

namespace ChessFight.PawnRush
{
    // The rook rampart's chains (R1153, 2026-12-25): the grey box hangs a crane's load on thin rods; the models hang it on iron
    // links. There is one model, a link made from the ring on the knight's own collar (ArtSource/PawnRush/RookRampartModels/join/
    // outfit.py, link). The lowest link is a large one, half sunk in the load, and the others keep their places over it: hauled
    // up, the load takes its chain along, and the upper links end one by one in the cart that runs on the gantry. Nothing is
    // stretched. Pictures only: no collider; the rods they follow are posed by the devices' clock (RookCrane, KnightCrane).
    [DefaultExecutionOrder(1100)]   // after the movers' own LateUpdate
    public sealed class RookRampartChains : MonoBehaviour
    {
        /// <summary>The grey box's rods.</summary>
        public static readonly string[] Rods = { "RR rook crane chain", "RR knight crane cable" };

        // Metres; outfit.py lays the look pictures' chains with the same (LINK).
        const float EyeSize = 1.4f, EyeAt = .25f, First = .884f, Pitch = .525f;
        const float Over = 2.9f;   // the cart's boards over a rod's upper end
        const int Most = 40;       // links: the longest chain is 17 m
        // The hanging rook's two rods end over the grey box's merlons, 3.35 m from its axis; the model's merlons have their middles
        // so much nearer to it, and the chains hung beside them in the air.
        const float Inward = .53f;

        sealed class Strand
        {
            public Transform rod, other, at;   // other: the second rod of a pair
            public Mesh mesh;
            public int shown;
        }

        readonly List<Strand> strands = new List<Strand>();
        int corners;   // of one link

        /// <summary>Triangles drawn when every link shows.</summary>
        public long Triangles => (long)strands.Count * (Most + 1) * corners / 3;

        public static RookRampartChains AddTo(GameObject content, MeshFilter link, Material iron, List<Transform> rods)
        {
            if (link == null || link.sharedMesh == null || rods.Count == 0) return null;
            if (!link.sharedMesh.isReadable)
            {
                Debug.LogWarning("[룩 성벽길 사슬] 고리 모델을 읽을 수 없습니다(가져오기 설정의 Read/Write): " + link.name);
                return null;
            }
            var chains = content.AddComponent<RookRampartChains>();
            chains.corners = (int)link.sharedMesh.GetIndexCount(0);
            foreach (var rod in rods)
            {
                // CameraSeeThrough: the follow camera looks past a chain (CameraShells makes no wall of it; its length changes besides).
                var at = new GameObject("RR chain (model)", typeof(MeshFilter), typeof(MeshRenderer), typeof(CameraSeeThrough)).transform;
                at.SetParent(rod.parent, false);
                var mesh = Links(link);
                at.GetComponent<MeshFilter>().sharedMesh = mesh;
                at.GetComponent<MeshRenderer>().sharedMaterial = iron;
                var other = rods.Find(r => r != rod && r.name == rod.name && r.parent == rod.parent);
                chains.strands.Add(new Strand { rod = rod, other = other, at = at, mesh = mesh });
            }
            chains.Pose();
            return chains;
        }

        // A whole chain along y in one mesh, the eye first and then link after link: how many of them show is how much of it is drawn.
        static Mesh Links(MeshFilter link)
        {
            var own = link.transform.localToWorldMatrix;   // the turn that undoes the FBX's axes
            var parts = new CombineInstance[Most + 1];
            parts[0] = new CombineInstance { mesh = link.sharedMesh, transform = Matrix4x4.TRS(Vector3.up * EyeAt, Quaternion.identity, Vector3.one * EyeSize) * own };
            for (int i = 0; i < Most; i++)
            {
                var turn = Quaternion.Euler(0f, i % 2 == 0 ? 90f : 0f, 0f);
                parts[i + 1] = new CombineInstance { mesh = link.sharedMesh, transform = Matrix4x4.TRS(Vector3.up * (First + i * Pitch), turn, Vector3.one) * own };
            }
            var mesh = new Mesh { name = "RR chain" };
            mesh.CombineMeshes(parts, true, true);
            return mesh;
        }

        void OnDestroy()
        {
            foreach (var s in strands)
                if (s.mesh != null) Destroy(s.mesh);
        }

        // A rod's lower end: Unity's cylinder is 2 high.
        static Vector3 Foot(Transform rod) => rod.localPosition - rod.localRotation * Vector3.up * Mathf.Abs(rod.localScale.y);

        void LateUpdate() => Pose();

        public void Pose()
        {
            foreach (var s in strands)
            {
                if (s.rod == null || s.at == null) continue;
                var turn = s.rod.localRotation;
                Vector3 foot = Foot(s.rod), way = 2f * (s.rod.localPosition - foot);
                if (s.other != null)
                {
                    var across = Vector3.ProjectOnPlane(Foot(s.other) - foot, Vector3.up).normalized * Inward;
                    foot += across;
                    turn = Quaternion.FromToRotation(way, way - across) * turn;
                    way -= across;
                }
                float length = way.magnitude;
                s.at.localPosition = foot;
                s.at.localRotation = turn;
                float room = length + Over / Mathf.Max(way.y / Mathf.Max(length, .01f), .5f) - First;
                int show = Mathf.Clamp(Mathf.FloorToInt(room / Pitch) + 1, 1, Most);
                if (show == s.shown) continue;
                s.shown = show;
                s.mesh.SetSubMesh(0, new SubMeshDescriptor(0, (show + 1) * corners));
            }
        }
    }
}
