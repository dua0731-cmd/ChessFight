using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ChessFight.PawnRush
{
    public sealed partial class RoyalJewelWorkshopDressing
    {
        static readonly Action<RoyalJewelWorkshopDressing> AfterLight = d =>
        {
            if (RoyalJewelWorkshopLight.Enabled) d.gameObject.AddComponent<RoyalJewelWorkshopLight>().Set(d);
        };
    }

    // The royal jewel workshop's lights drawn as light (R1123, 2026-12-22; the user: "빛 쉐이더도 그래픽 올려", "빛은 흰색에 약간의
    // 금빛을 섞어줘서 조화를 이루게 하고 너가 할 수 있는 최대 그래픽을 해봐"). The builder's white boxes and end balls keep their
    // places, their poses (LightLine) and their names; only their material changes (JewelBeam.shader), and a flare stands where
    // a light leaves its jewel, turns at a mirror or meets a prism. The lights' segments go to every shader (JewelLight.hlsl)
    // for the water to mirror. A picture only: where a light is and whom it carries stay the builder's and the clock's.
    [DefaultExecutionOrder(1200)]
    public sealed class RoyalJewelWorkshopLight : MonoBehaviour
    {
        public static bool Enabled = true;
        const string ShaderPath = "RoyalJewelWorkshopFx/JewelBeam";
        const float Reach = 1.5f, FlareReach = 1.1f, PrismSpread = .035f;
        const int Lines = 16;                       // = JewelLight.hlsl's JW_LINES
        static readonly int LineA = Shader.PropertyToID("_JWLineA"), LineB = Shader.PropertyToID("_JWLineB"), LineCount = Shader.PropertyToID("_JWLineCount");

        Material beam, branch, flare;
        readonly List<LightLine> mirrored = new List<LightLine>();
        readonly Vector4[] a = new Vector4[Lines], b = new Vector4[Lines];

        public int Drawn { get; private set; }
        public int Flares { get; private set; }

        public void Set(RoyalJewelWorkshopDressing d)
        {
            var shader = Resources.Load<Shader>(ShaderPath);
            if (shader == null || !shader.isSupported)
            {
                Debug.LogWarning("[왕실 세공실 빛] Resources/" + ShaderPath + " 셰이더가 없거나 안 됨: 흰 막대 그대로");
                return;
            }
            beam = new Material(shader) { name = "JW light" };
            beam.SetFloat("_NearHide", RoyalJewelWorkshopTimes.NearHide);
            beam.SetFloat("_Reach", Reach);
            branch = new Material(beam) { name = "JW prism branch" };
            branch.SetFloat("_Spread", PrismSpread);
            flare = new Material(beam) { name = "JW light flare" };
            flare.SetFloat("_Point", 1f);
            flare.SetFloat("_Reach", FlareReach);

            foreach (var r in d.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (r.name.StartsWith("JW light (", StringComparison.Ordinal)) Draw(r, beam);
                else if (r.name.StartsWith("JW prism branch (", StringComparison.Ordinal)) Draw(r, branch);
                else if (r.name == "JW light's end") Draw(r, flare);
            }
            StartCoroutine(Gather(d));
        }

        // Where the lights run, some frames on: the three that leave a jewel get their LightLine as JewelBeam first poses them,
        // after the dressing (gathered at once, only the prisms' lights were ever mirrored).
        IEnumerator Gather(RoyalJewelWorkshopDressing d)
        {
            for (int i = 0; i < 5; i++) yield return null;
            var at = new List<(Transform parent, Vector3 where, float size)>();
            foreach (var r in d.GetComponentsInChildren<MeshRenderer>(true))
            {
                var line = r.GetComponent<LightLine>();
                if (line == null || r.name.Contains("beyond")) continue;
                bool onto = r.name.StartsWith("JW light (onto", StringComparison.Ordinal), on = r.name.StartsWith("JW prism branch (on", StringComparison.Ordinal);
                if (r.name.StartsWith("JW light (", StringComparison.Ordinal) || on) mirrored.Add(line);
                var parent = r.transform.parent;
                if (onto) at.Add((parent, line.To, .5f));                                                        // the prism
                else if (r.name.StartsWith("JW light (to the frame", StringComparison.Ordinal))
                {
                    // a mirror; the jewels have their own light in them (RoyalJewelWorkshopGems)
                    var first = parent.Find("JW light (to the mirror)");
                    if (first != null && first.gameObject.activeSelf && first.GetComponent<LightLine>() != null) at.Add((parent, line.From, .42f));
                }
                else if (on) at.Add((parent, line.From, .26f));                                                   // where a branch turns up out of its ring
            }
            foreach (var (parent, where, size) in at)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                go.name = "JW light flare";
                DestroyImmediate(go.GetComponent<Collider>());
                go.transform.SetParent(parent, false);
                go.transform.localPosition = where;
                go.transform.localScale = Vector3.one * size;
                Draw(go.GetComponent<MeshRenderer>(), flare);
                Flares++;
            }
        }

        void Draw(MeshRenderer r, Material m)
        {
            // an end ball is a sphere: the shader wants a cube's corners
            if (m == flare)
            {
                var cube = CubeMesh();
                if (cube != null) r.GetComponent<MeshFilter>().sharedMesh = cube;
            }
            r.sharedMaterial = m;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            Drawn++;
            Widen(r);
        }

        static Mesh cubeMesh;
        static Mesh CubeMesh()
        {
            if (cubeMesh != null) return cubeMesh;
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cubeMesh = go.GetComponent<MeshFilter>().sharedMesh;
            DestroyImmediate(go);
            return cubeMesh;
        }

        // The shader draws past the thin cube: its bounds must reach as far or it is culled too soon.
        static void Widen(Renderer r)
        {
            var s = r.transform.localScale;
            float x = Mathf.Max(Mathf.Abs(s.x), .01f), y = Mathf.Max(Mathf.Abs(s.y), .01f), z = Mathf.Max(Mathf.Abs(s.z), .01f);
            r.localBounds = new Bounds(Vector3.zero, new Vector3(1f + 2f * Reach / x, 1f + 2f * Reach / y, 1f + 2f * Reach / z));
        }

        void LateUpdate()
        {
            if (beam == null) return;
            int n = 0;
            foreach (var line in mirrored)
            {
                if (line == null || !line.gameObject.activeInHierarchy || n >= Lines) continue;
                var parent = line.transform.parent;
                Vector3 from = parent != null ? parent.TransformPoint(line.From) : line.From, to = parent != null ? parent.TransformPoint(line.To) : line.To;
                a[n] = new Vector4(from.x, from.y, from.z, RoyalJewelWorkshopTimes.BeamThick * .5f);
                b[n] = new Vector4(to.x, to.y, to.z, 1f);
                n++;
                Widen(line.Shown);
                if (line.FarShown != null) Widen(line.FarShown);
            }
            Shader.SetGlobalVectorArray(LineA, a);
            Shader.SetGlobalVectorArray(LineB, b);
            Shader.SetGlobalFloat(LineCount, n);
        }

        void OnDisable() => Shader.SetGlobalFloat(LineCount, 0f);

        void OnDestroy()
        {
            Destroy(beam);
            Destroy(branch);
            Destroy(flare);
        }
    }
}
