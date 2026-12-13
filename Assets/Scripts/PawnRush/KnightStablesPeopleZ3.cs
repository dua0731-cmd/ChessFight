using System.Collections.Generic;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // Zone 3's people as rigged figures (12-13, R1072 Z3; the zone session for the user: "나머지 작업도 모델링 시작해" - the
    // people in Blender, rigged with the flag yard's rig). Zone 1's hands are KnightStablesPeople; this is zone 3's own file
    // so the two sessions never edit the same lines.
    //
    //   KS groom (1, the wing-end tower over the tack wall)   not placed: the user, 12-13, "너가 블렌더에서 한 건 넣지마" - the
    //                                                          Blender-built groom (Rules/Z3/people/z3_r1072_groom.py, kept
    //                                                          there) stays out of the game; the builder's still figure stays.
    //   KS horse master (2, either side of the gate frame)    the user's Tripo models (12-13, rig-friendly Codex pictures in
    //                                                          r1072_masters/), cleaned by Rules/Z3/people/z3_r1072_masters.py:
    //                                                          Z3_A21_master_man_rigged at the north post facing south - he
    //                                                          looks east at the runners coming over the bridge, then points
    //                                                          the way out west with his right arm; Z3_A22_master_woman_rigged
    //                                                          at the south post facing north, waving them on. "idle" (8 s).
    //
    // The builder's still figure (a cylinder and a ball, M_StablesFigure) stays where it is with its renderers off; the
    // person stands on its feet. A picture only: no collider, the devices and the judgment are the builder's.
    public static class KnightStablesPeopleZ3
    {
        const string Folder = "KnightStables/Models/Z3/";

        // Off: the still figures (a switch for comparing).
        public static bool Enabled = true;

        public static int Made { get; private set; }

        static readonly Dictionary<string, Material> materials = new Dictionary<string, Material>();

        public static void Make(Transform content)
        {
            Made = 0;
            if (!Enabled || content == null) return;
            var masters = FindAll(content, "KS horse master");
            masters.Sort((a, b) => content.InverseTransformPoint(a.position).z.CompareTo(content.InverseTransformPoint(b.position).z));
            if (masters.Count == 2)
            {
                // the woman at the south post faces north, the man at the north post south: face to face across the gate
                Person(masters[0], "Z3_A22_master_woman_rigged", masters[1].position, "idle");
                Person(masters[1], "Z3_A21_master_man_rigged", masters[0].position, "idle");
            }
            if (Made > 0) Debug.Log("[나이트 마구간 입히기] 움직이는 사람 " + Made + "명 (구역 3: 말 주인)");
        }

        // A rigged body on the still figure `host` (its feet), facing `toward` (world, flattened), playing `clip` looped.
        static void Person(Transform host, string asset, Vector3 toward, string clip)
        {
            var fbx = Resources.Load<GameObject>(Folder + asset + "/" + asset);
            if (fbx == null) { Debug.LogWarning("[나이트 마구간 입히기] 리깅된 사람 없음: " + asset); return; }
            var pivot = new GameObject(asset + " (model)").transform;
            pivot.SetParent(host.parent, false);
            pivot.position = host.position;
            var face = toward - host.position;
            face.y = 0f;
            // fdy_rig's export: the figure's front is the pivot's +z
            pivot.rotation = face.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(face.normalized, Vector3.up) : host.rotation;
            var go = Object.Instantiate(fbx, pivot, false);
            go.name = fbx.name;
            foreach (var c in go.GetComponentsInChildren<Collider>(true))
                if (Application.isPlaying) Object.Destroy(c); else Object.DestroyImmediate(c);
            var mat = Paint(asset);
            if (mat != null)
                foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                {
                    var mats = r.sharedMaterials;
                    for (int i = 0; i < mats.Length; i++) mats[i] = mat;
                    r.sharedMaterials = mats;
                }
            Loop(go, clip);
            foreach (var r in host.GetComponentsInChildren<Renderer>(true)) r.forceRenderingOff = true;
            Made++;
        }

        // The palette picture beside the FBX (<asset>_BaseColor) as one URP Lit material.
        static Material Paint(string asset)
        {
            if (materials.TryGetValue(asset, out var m)) return m;
            var tex = Resources.Load<Texture2D>(Folder + asset + "/" + asset + "_BaseColor");
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (tex == null || shader == null) return materials[asset] = null;
            m = new Material(shader) { name = "KS_" + asset, enableInstancing = true };
            m.SetTexture("_BaseMap", tex);
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Smoothness", .35f);
            return materials[asset] = m;
        }

        // `clip` (Legacy: its take comes in as "rig|<clip>") the model's own looping clip, started now.
        static void Loop(GameObject go, string clip)
        {
            var anim = go.GetComponentInChildren<Animation>(true);
            if (anim == null) return;
            foreach (AnimationState st in anim)
            {
                int bar = st.name.LastIndexOf('|');
                if (st.name != clip && (bar < 0 || st.name.Substring(bar + 1) != clip)) continue;
                st.wrapMode = WrapMode.Loop;
                anim.wrapMode = WrapMode.Loop;
                anim.clip = st.clip;
                anim.playAutomatically = true;
                anim.Play(st.name);
                st.time = Random.value * st.length;   // the people never move in step
                if (!Application.isPlaying) anim.Sample();
                break;
            }
        }

        static List<Transform> FindAll(Transform t, string name, List<Transform> into = null)
        {
            into = into ?? new List<Transform>();
            if (t.name == name) into.Add(t);
            for (int i = 0; i < t.childCount; i++) FindAll(t.GetChild(i), name, into);
            return into;
        }
    }
}
