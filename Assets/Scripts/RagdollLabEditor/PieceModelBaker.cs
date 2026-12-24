using System.Collections.Generic;
using System.Text;
using ChessFight.Game;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace ChessFight.RagdollLab.Editor
{
    /// <summary>
    /// Bakes the artist's chess pieces onto the pawn's skeleton, for a pawn to wear (RagdollPawn.Piece).
    /// In Art/Pieces/&lt;Piece&gt;/: &lt;Piece&gt;_Rigged.fbx, the model weighted part by part onto the pawn's own Mixamo
    /// armature (Tools/PieceRig/rig_piece.py in Blender), and &lt;Piece&gt;.mat. Out: &lt;Piece&gt;_Skinned.asset, the
    /// mesh in the pawn skin's space with the pawn's bind poses, and Resources/PieceModels/&lt;Piece&gt;.prefab,
    /// which holds it with the material and six marks for RagdollVisualSync, in the pawn's rest space:
    /// where each arm stub leaves the body (LeftShoulder, RightShoulder), where its mitten begins
    /// (LeftWrist, RightWrist) and the middle of each foot (LeftFoot, RightFoot).
    /// The pawn's, the bishop's and the knight's bodies come from Tools/CharacterSkins/make.py instead (R1171): one skin from
    /// the body into arms and boots, so a file of theirs says itself where its six marks are. The knight's mane hangs on five
    /// bones of its own: their bind poses come after the pawn's in its mesh (PieceMane makes the bones for them).
    /// Menu: ChessFight/Development/Ragdoll Lab/Bake Piece Models, or Bake Character Skins for everything at once.
    /// </summary>
    public static class PieceModelBaker
    {
        const string Root = "Assets";
        const string PawnPrefab = Root + "/Prefabs/RagdollPawn.prefab";
        const string PiecesDir = Root + "/Art/Pieces";
        const string ModelsDir = Root + "/Resources/PieceModels";
        static readonly string[] Pieces = { "King", "Queen", "Rook", "Bishop", "Knight" };

        /// <summary>
        /// Every body that a match and the menus draw, baked again from its file (R1171): run it after
        /// Tools/CharacterSkins/make.py has written new ones. Also for -executeMethod.
        /// </summary>
        [MenuItem("ChessFight/Development/Ragdoll Lab/Bake Character Skins")]
        public static void BakeSkins()
        {
            BakePawnSkin();
            BakeAll();
            BakePawnRush();
            MenuPieceBaker.BakeAll();
        }

        /// <summary>
        /// The pawn's own skin (R1171): Art/Pawn/PawnSkin.fbx, with the weights it was made with, into the mesh that the pawn's
        /// prefab wears. Art/Pawn/Pawn.fbx stays what RagdollLabBuilder measures the ragdoll on: the joints, hulls and
        /// colliders come from the separate parts of that file.
        /// </summary>
        public static void BakePawnSkin() => OnPawn("[PawnSkin]", (pawn, skin, index) =>
        {
            Body body = Read(Root + "/Art/Pawn/PawnSkin.fbx", pawn, skin, index);
            if (body == null) return "no Art/Pawn/PawnSkin.fbx: the pawn keeps its old skin";
            Mesh mesh = Fill(body, Root + "/Art/PawnGenerated/PawnSkinned.asset", "PawnSkinned");
            return $"{body.vertices.Length} vertices, lowest point {LowestPoint(skin, mesh, pawn):0.000} m";
        });

        [MenuItem("ChessFight/Development/Ragdoll Lab/Bake Piece Models")]
        public static void BakeAll() => OnPawn("[PieceModels]", (pawn, skin, index) =>
        {
            var log = new StringBuilder();
            foreach (string piece in Pieces) log.Append(Bake(piece, pawn, skin, index)).Append("; ");
            return log.ToString();
        });

        /// <summary>Works on the pawn's prefab in its bind pose; index: its bones by name.</summary>
        static void OnPawn(string title, System.Func<Transform, SkinnedMeshRenderer, Dictionary<string, int>, string> work)
        {
            var pawn = PrefabUtility.LoadPrefabContents(PawnPrefab);
            string log;
            try
            {
                var skin = pawn.GetComponent<RagdollPawn>().skin;
                RagdollLabBuilder.ApplyBindPose(skin);
                var index = new Dictionary<string, int>();
                for (int i = 0; i < skin.bones.Length; i++)
                    if (skin.bones[i] != null) index[skin.bones[i].name] = i;
                log = work(pawn.transform, skin, index);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(pawn);
            }
            AssetDatabase.SaveAssets();
            Debug.Log(title + " " + log);
        }

        static string Bake(string piece, Transform pawn, SkinnedMeshRenderer pawnSkin, Dictionary<string, int> index)
        {
            string dir = PiecesDir + "/" + piece + "/";
            return Bake(piece, dir + piece + "_Rigged.fbx", AssetDatabase.LoadAssetAtPath<Material>(dir + piece + ".mat"),
                dir + piece + "_Skinned.asset", ModelsDir + "/" + piece + ".prefab", true, pawn, pawnSkin, index);
        }

        /// <summary>
        /// The Pawn Rush set (seoungtest R251): the same pieces and the pawn itself, weighted again by
        /// Tools/PieceRig/rig_pawnrush.py (Art/PawnRushRig/&lt;Name&gt;_Rigged_PawnRush.fbx), baked the same way into
        /// Art/PawnRushRig/&lt;Name&gt;_Skinned_PawnRush.asset and Resources/PieceModels/PawnRush/&lt;Name&gt;.prefab. Only a
        /// pawn with RagdollPawn.PawnRushPhysics wears them; the shared models above stay as they are.
        /// </summary>
        [MenuItem("ChessFight/Development/Ragdoll Lab/Bake Pawn Rush Piece Models")]
        public static void BakePawnRush() => OnPawn("[PieceModels PawnRush]", (pawn, skin, index) =>
        {
            var log = new StringBuilder();
            foreach (string piece in PawnRushNames)
            {
                // The pawn keeps its own material (its team's colour is set on the skin); its prefab only carries the mesh.
                var material = piece == "Pawn" ? skin.sharedMaterial
                    : AssetDatabase.LoadAssetAtPath<Material>(PiecesDir + "/" + piece + "/" + piece + ".mat");
                log.Append(Bake(piece, PawnRushDir + "/" + piece + "_Rigged_PawnRush.fbx", material,
                    PawnRushDir + "/" + piece + "_Skinned_PawnRush.asset", PawnRushModelsDir + "/" + piece + ".prefab",
                    piece != "Pawn", pawn, skin, index)).Append("; ");
            }
            return log.ToString();
        });

        const string PawnRushDir = Root + "/Art/PawnRushRig";
        const string PawnRushModelsDir = ModelsDir + "/PawnRush";
        static readonly string[] PawnRushNames = { "Pawn", "King", "Queen", "Rook", "Bishop", "Knight" };

        static string Bake(string piece, string fbxPath, Material material, string meshPath, string prefabPath, bool marks,
            Transform pawn, SkinnedMeshRenderer pawnSkin, Dictionary<string, int> index)
        {
            Body body = material != null ? Read(fbxPath, pawn, pawnSkin, index) : null;
            if (body == null) return piece + " has no model";
            Mesh mesh = Fill(body, meshPath, piece + "_Skinned");
            var holder = new GameObject(piece);
            try
            {
                var look = holder.AddComponent<SkinnedMeshRenderer>();
                look.sharedMesh = mesh;
                look.sharedMaterial = material;
                foreach (string side in marks ? new[] { "Left", "Right" } : new string[0])
                {
                    if (!Mark(holder.transform, side, body, index, pawnSkin.transform, pawn))
                        return piece + " has no " + side.ToLowerInvariant() + " arm and mitten";
                    if (!MarkFoot(holder.transform, side, body, index, pawnSkin.transform, pawn))
                        return piece + " has no " + side.ToLowerInvariant() + " foot";
                }
                PrefabUtility.SaveAsPrefabAsset(holder, prefabPath);
            }
            finally
            {
                Object.DestroyImmediate(holder);
            }
            string own = body.marks.Count > 0 ? $", {body.marks.Count} marks of its own" : "";
            return $"{piece} {body.vertices.Length} vertices, lowest point {LowestPoint(pawnSkin, mesh, pawn):0.000} m{own}";
        }

        /// <summary>A body read from its file: its mesh in the pawn skin's space, weighted to the pawn's bones (and after them its
        /// mane's), the bind poses of those bones, and the marks that the file brings (empty nodes named Mark + LeftShoulder and
        /// so on), in the pawn's rest space.</summary>
        sealed class Body
        {
            public Vector3[] vertices, normals;
            public Vector2[] uv;
            public int[] triangles;
            public BoneWeight[] weights;
            public Matrix4x4[] poses;
            public readonly Dictionary<string, Vector3> marks = new Dictionary<string, Vector3>();
        }

        static Body Read(string fbxPath, Transform pawn, SkinnedMeshRenderer pawnSkin, Dictionary<string, int> index)
        {
            var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            if (fbx == null) return null;
            var model = (GameObject)Object.Instantiate(fbx);
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(model, pawn.gameObject.scene);
            try
            {
                var skin = model.GetComponentInChildren<SkinnedMeshRenderer>();
                RagdollLabBuilder.ApplyBindPose(skin);
                // The same bones in the same rest pose, but the two FBX files' bone axes differ: line the
                // armatures up by the hips' position only.
                Transform hips = System.Array.Find(skin.bones, b => b != null && b.name == "mixamorig:Hips");
                model.transform.position += pawnSkin.bones[index["mixamorig:Hips"]].position - hips.position;

                Mesh source = skin.sharedMesh;
                Matrix4x4 toPawn = pawnSkin.transform.worldToLocalMatrix * skin.transform.localToWorldMatrix;
                var body = new Body
                {
                    vertices = source.vertices, normals = source.normals, uv = source.uv, triangles = source.triangles,
                    weights = source.boneWeights,
                };
                for (int i = 0; i < body.vertices.Length; i++)
                {
                    body.vertices[i] = toPawn.MultiplyPoint3x4(body.vertices[i]);
                    if (body.normals.Length > 0) body.normals[i] = toPawn.MultiplyVector(body.normals[i]).normalized;
                }
                int hipsIndex = index["mixamorig:Hips"];
                var poses = new List<Matrix4x4>(pawnSkin.sharedMesh.bindposes);
                int own = poses.Count;
                Matrix4x4 head = poses[index["mixamorig:Head"]];
                for (int k = 0; k < PieceMane.Tufts; k++)
                {
                    Transform tuft = System.Array.Find(skin.bones, b => b != null && PieceMane.TuftOf(b.name) == k);
                    if (tuft != null) poses.Add(PieceMane.Pose(head, pawnSkin.transform.InverseTransformPoint(tuft.position)));
                }
                body.poses = poses.ToArray();
                var remap = new int[skin.bones.Length];
                for (int i = 0; i < remap.Length; i++)
                {
                    string name = skin.bones[i] != null ? skin.bones[i].name : "";
                    remap[i] = index.TryGetValue(name, out int j) ? j : PieceMane.TuftOf(name) >= 0 ? own + PieceMane.TuftOf(name) : hipsIndex;
                }
                for (int i = 0; i < body.weights.Length; i++)
                {
                    BoneWeight w = body.weights[i];
                    w.boneIndex0 = remap[w.boneIndex0];
                    w.boneIndex1 = remap[w.boneIndex1];
                    w.boneIndex2 = remap[w.boneIndex2];
                    w.boneIndex3 = remap[w.boneIndex3];
                    body.weights[i] = w;
                }
                foreach (Transform node in skin.GetComponentsInChildren<Transform>(true))
                    if (node.name.StartsWith("Mark", System.StringComparison.Ordinal))
                        body.marks[node.name.Substring("Mark".Length)] = pawn.InverseTransformPoint(node.position);
                return body;
            }
            finally
            {
                Object.DestroyImmediate(model);
            }
        }

        // Filled in place: a new mesh copied over the old asset once left the old vertices in it.
        static Mesh Fill(Body body, string meshPath, string name)
        {
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            bool created = mesh == null;
            if (created) mesh = new Mesh { name = name };
            else mesh.Clear();
            mesh.indexFormat = body.vertices.Length > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.vertices = body.vertices;
            if (body.normals.Length > 0) mesh.normals = body.normals;
            mesh.uv = body.uv;
            mesh.subMeshCount = 1;
            mesh.SetTriangles(body.triangles, 0);
            mesh.boneWeights = body.weights;
            mesh.bindposes = body.poses;
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            if (created) AssetDatabase.CreateAsset(mesh, meshPath);
            else EditorUtility.SetDirty(mesh);
            return mesh;
        }

        static void Put(Transform holder, string name, Vector3 at)
        {
            var mark = new GameObject(name).transform;
            mark.SetParent(holder, false);
            mark.localPosition = at;
        }

        // Where this side's stub leaves the body (a little in from its inner end, as the pawn's own arm pivot
        // is) and where its mitten begins, both on the stub's middle line. An arm that grows out of the body has no
        // inner end to measure: its file brings the marks.
        static bool Mark(Transform holder, string side, Body body, Dictionary<string, int> index, Transform skin, Transform pawn)
        {
            if (body.marks.TryGetValue(side + "Shoulder", out Vector3 shoulder) && body.marks.TryGetValue(side + "Wrist", out Vector3 wrist))
            {
                Put(holder, side + "Shoulder", shoulder);
                Put(holder, side + "Wrist", wrist);
                return true;
            }
            Vector3[] vertices = body.vertices;
            BoneWeight[] weights = body.weights;
            int arm = index["mixamorig:" + side + "Arm"], hand = index["mixamorig:" + side + "Hand"];
            float armIn = float.MaxValue, handIn = float.MaxValue, sideX = 0f;
            var stub = new Bounds();
            bool any = false;
            for (int i = 0; i < vertices.Length; i++)
            {
                if (weights[i].weight0 < 0.5f) continue;
                Vector3 p = pawn.InverseTransformPoint(skin.TransformPoint(vertices[i]));
                if (weights[i].boneIndex0 == arm)
                {
                    armIn = Mathf.Min(armIn, Mathf.Abs(p.x));
                    sideX += p.x;
                    if (any) stub.Encapsulate(p);
                    else stub = new Bounds(p, Vector3.zero);
                    any = true;
                }
                else if (weights[i].boneIndex0 == hand) handIn = Mathf.Min(handIn, Mathf.Abs(p.x));
            }
            if (!any || handIn == float.MaxValue) return false;
            float sign = Mathf.Sign(sideX);
            Put(holder, side + "Shoulder", new Vector3(sign * (armIn + 0.012f), stub.center.y, stub.center.z));
            Put(holder, side + "Wrist", new Vector3(sign * handIn, stub.center.y, stub.center.z));
            return true;
        }

        // The middle of this side's foot, which it turns about.
        static bool MarkFoot(Transform holder, string side, Body body, Dictionary<string, int> index, Transform skin, Transform pawn)
        {
            if (body.marks.TryGetValue(side + "Foot", out Vector3 middle))
            {
                Put(holder, side + "Foot", middle);
                return true;
            }
            Vector3[] vertices = body.vertices;
            BoneWeight[] weights = body.weights;
            int foot = index["mixamorig:" + side + "Foot"];
            var bounds = new Bounds();
            bool any = false;
            for (int i = 0; i < vertices.Length; i++)
            {
                if (weights[i].weight0 < 0.5f || weights[i].boneIndex0 != foot) continue;
                Vector3 p = pawn.InverseTransformPoint(skin.TransformPoint(vertices[i]));
                if (any) bounds.Encapsulate(p);
                else bounds = new Bounds(p, Vector3.zero);
                any = true;
            }
            if (!any) return false;
            Put(holder, side + "Foot", bounds.center);
            return true;
        }

        // Worn by the pawn at rest, the piece's lowest point is on the pawn's ground: 0.
        static float LowestPoint(SkinnedMeshRenderer pawnSkin, Mesh mesh, Transform pawn)
        {
            Mesh own = pawnSkin.sharedMesh;
            PieceMane.Fit(pawnSkin, mesh);
            var baked = new Mesh();
            pawnSkin.BakeMesh(baked, true);
            PieceMane.Fit(pawnSkin, own);
            float lowest = float.MaxValue;
            foreach (Vector3 v in baked.vertices)
                lowest = Mathf.Min(lowest, pawn.InverseTransformPoint(pawnSkin.transform.TransformPoint(v)).y);
            Object.DestroyImmediate(baked);
            return lowest;
        }
    }
}
