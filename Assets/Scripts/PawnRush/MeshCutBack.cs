using UnityEngine;

namespace ChessFight.PawnRush
{
    // R1203: a line no part of a model passes. What reaches past it is laid flat on it, in a copy of the mesh that goes with
    // the part (the models' own meshes are shared); a part wholly behind it is not drawn. For a court whose palace stands with
    // its back to a room with walls of its own (SectionCourtDock.GoOn): the palace's other side, its eaves and the gallery's
    // roof came in through that room's wall. Pictures only: colliders stay, and nothing of it is ever saved.
    [DisallowMultipleComponent]
    public sealed class MeshCutBack : MonoBehaviour
    {
        const float Hair = .001f;

        Mesh own;

        // Nothing of `part` past z `end` of `space`. Done once more, it finds nothing left to do.
        public static void To(MeshFilter part, Transform space, float end)
        {
            var mesh = part != null ? part.sharedMesh : null;
            if (mesh == null) return;
            var there = space.worldToLocalMatrix * part.transform.localToWorldMatrix;
            var box = mesh.bounds;
            float near = float.MaxValue, far = float.MinValue;
            for (int i = 0; i < 8; i++)
            {
                var corner = box.center + Vector3.Scale(box.extents, new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f));
                float z = there.MultiplyPoint3x4(corner).z;
                near = Mathf.Min(near, z);
                far = Mathf.Max(far, z);
            }
            if (far <= end + Hair) return;
            if (near >= end) { part.gameObject.SetActive(false); return; }
            if (!mesh.isReadable && !Application.isEditor)
            {
                Debug.LogWarning("[MeshCutBack] " + mesh.name + "을(를) 읽을 수 없어(Read/Write 꺼짐) 줄이지 않았습니다");
                return;
            }
            var back = there.inverse;
            var corners = mesh.vertices;
            for (int i = 0; i < corners.Length; i++)
            {
                var p = there.MultiplyPoint3x4(corners[i]);
                if (p.z <= end) continue;
                p.z = end;
                corners[i] = back.MultiplyPoint3x4(p);
            }
            var cut = Instantiate(mesh);
            cut.name = mesh.name + " (cut back)";
            cut.hideFlags = HideFlags.DontSave;
            cut.vertices = corners;
            cut.RecalculateBounds();
            part.sharedMesh = cut;
            if (!part.TryGetComponent<MeshCutBack>(out var keeper)) keeper = part.gameObject.AddComponent<MeshCutBack>();
            if (keeper.own != null) Destroy(keeper.own);
            keeper.own = cut;
        }

        void OnDestroy()
        {
            if (own != null) Destroy(own);
        }
    }
}
