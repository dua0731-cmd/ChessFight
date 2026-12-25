using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using ChessFight.Network;
using UnityEditor;
using UnityEngine;

namespace ChessFight.RagdollLab.Editor
{
    /// <summary>
    /// R1171: writes Resources/SwordBodies.asset, what Sword Fight goes by of every piece's body (<see cref="SwordBodies"/>),
    /// from the models as they are now, worn and scaled as a pawn wears them there. Meant for one time, on the models that the
    /// mode was finished with: when the asset is there already it only says how far the models are from it.
    ///   Unity -batchmode -projectPath &lt;project&gt; -executeMethod ChessFight.RagdollLab.Editor.SwordBodyMeasure.Run -quit
    /// </summary>
    public static class SwordBodyMeasure
    {
        const string PawnPrefab = "Assets/Prefabs/RagdollPawn.prefab", Asset = "Assets/Resources/" + SwordBodies.Name + ".asset";

        [MenuItem("ChessFight/Development/Ragdoll Lab/Measure Sword Fight Bodies")]
        public static void Run()
        {
            var bodies = Measure(out float metres);
            var kept = AssetDatabase.LoadAssetAtPath<SwordBodies>(Asset);
            if (kept != null)
            {
                Debug.Log("[SwordBodies] kept already; the models beside it:" + Compare(kept.bodies, bodies, metres));
                return;
            }
            kept = ScriptableObject.CreateInstance<SwordBodies>();
            kept.bodies = bodies;
            AssetDatabase.CreateAsset(kept, Asset);
            AssetDatabase.SaveAssets();
            Debug.Log("[SwordBodies] written:" + Compare(bodies, bodies, metres));
        }

        // metres: how much a unit of the bones' own space is (the skeleton stands under a scaled armature).
        static SwordBodies.Body[] Measure(out float metres)
        {
            var bodies = new List<SwordBodies.Body>();
            var root = PrefabUtility.LoadPrefabContents(PawnPrefab);
            try
            {
                var pawn = root.GetComponent<RagdollPawn>();
                var own = pawn.skin.sharedMesh;
                metres = pawn.skin.rootBone.lossyScale.x;
                foreach (PieceKind piece in Enum.GetValues(typeof(PieceKind)))
                {
                    pawn.skin.sharedMesh = own;
                    if (piece != PieceKind.Pawn)
                    {
                        var look = Resources.Load<GameObject>("PieceModels/" + piece).GetComponentInChildren<SkinnedMeshRenderer>(true);
                        pawn.skin.sharedMesh = pawn.PieceMeshAtHeight(piece, look.sharedMesh, own, out _);
                    }
                    var body = SwordFightPawn.MeasureBody(piece, pawn.skin);
                    if (body == null) throw new InvalidOperationException(piece + " has nothing to measure");
                    bodies.Add(body);
                }
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
            return bodies.ToArray();
        }

        static string Compare(SwordBodies.Body[] kept, SwordBodies.Body[] now, float metres)
        {
            var said = new StringBuilder();
            foreach (var a in kept)
            {
                var b = Array.Find(now, x => x.piece == a.piece);
                if (b == null) continue;
                float worst = 0f;
                for (int i = 0; i < Mathf.Min(a.reach.Length, b.reach.Length); i++) worst = Mathf.Max(worst, Mathf.Abs(a.reach[i] - b.reach[i]));
                said.Append(string.Format(CultureInfo.InvariantCulture,
                    "\n{0}: right mitten at {1:F5} {2:F5} {3:F5} m from its wrist, now off by {4:F5}, the left by {5:F5}; the body from {6:F5} m, "
                    + "now {7:F5}, in {8} cells, now {9}, one off by {10:F5} m",
                    a.piece, a.rightMitten.x * metres, a.rightMitten.y * metres, a.rightMitten.z * metres,
                    Vector3.Distance(a.rightMitten, b.rightMitten) * metres, Vector3.Distance(a.leftMitten, b.leftMitten) * metres,
                    a.lowest * metres, b.lowest * metres, a.reach.Length, b.reach.Length, worst * metres));
            }
            return said.ToString();
        }
    }
}
