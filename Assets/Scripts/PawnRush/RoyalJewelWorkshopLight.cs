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

        // A prism's branch (the frames' order) and all that draws it: it goes out once its wrong frame has tipped.
        sealed class Branch
        {
            public readonly List<LightLine> lines = new List<LightLine>();
            public readonly List<Renderer> others = new List<Renderer>();
            public Material line, last, flare;   // last: the leg on to the frame, which lets go at its end
            public LightLine onto;
            public float on = 1f, outFor = -1f;
        }

        const float OutS = .55f, BackS = .3f;
        // A branch's last leg is drawn on past the frame's middle to just short of the glass behind it, and lets go on the way
        // there (12-26, the user: "빛이 끝 부분 처리를 자연스럽게" - it stopped in mid-air like a cut rod). Riding ends where it did.
        const float ToGlass = RoyalJewelWorkshopBuilder.CatchOut * .5f - .08f;
        static readonly int OnId = Shader.PropertyToID("_On"), EndAtId = Shader.PropertyToID("_EndAt");
        PrismFrames prisms;
        Branch[] branches = new Branch[0];

        /// <summary>How brightly the prisms' branch k shines: 1 lit, 0 out.</summary>
        public float On(int k) => k < branches.Length ? branches[k].on : 1f;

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
            Branches(d);
            StartCoroutine(Gather(d));
        }

        // The builder makes the branches in the frames' order, each of a branch's pieces under a name of its own.
        void Branches(RoyalJewelWorkshopDressing d)
        {
            prisms = d.GetComponentInChildren<PrismFrames>(true);
            if (prisms == null) return;
            branches = new Branch[prisms.Count];
            for (int k = 0; k < branches.Length; k++)
                branches[k] = new Branch
                {
                    line = new Material(branch) { name = "JW prism branch " + (k + 1) }, last = new Material(branch) { name = "JW prism branch's end " + (k + 1) },
                    flare = new Material(flare) { name = "JW light flare, branch " + (k + 1) },
                };
            var met = new Dictionary<string, int>();
            foreach (var r in d.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (!r.name.StartsWith("JW prism branch (", StringComparison.Ordinal) || r.name.Contains("beyond")) continue;
                met.TryGetValue(r.name, out int k);
                met[r.name] = k + 1;
                if (k >= branches.Length) continue;
                bool last = r.name.StartsWith("JW prism branch (on", StringComparison.Ordinal);
                var with = last ? branches[k].last : branches[k].line;
                r.sharedMaterial = with;
                var line = r.GetComponent<LightLine>();
                if (line == null) { branches[k].others.Add(r); continue; }
                branches[k].lines.Add(line);
                if (last)
                {
                    Vector3 way = line.To - line.From, flat = new Vector3(way.x, 0f, way.z);
                    line.Set(line.From, line.To + way * (ToGlass / Mathf.Max(flat.magnitude, .01f)), RoyalJewelWorkshopTimes.BeamThick);
                    branches[k].onto = line;
                }
                if (line.FarShown != null) line.FarShown.sharedMaterial = with;
            }
        }

        // Out: it gutters twice and is gone within OutS (a new round lights it again).
        void Dim(float dt)
        {
            if (prisms == null) return;
            for (int k = 0; k < branches.Length; k++)
            {
                var one = branches[k];
                float was = one.on;
                if (prisms.Tipped(k))
                {
                    one.outFor = one.outFor < 0f ? 0f : one.outFor + dt;
                    float t = one.outFor / OutS;
                    one.on = t < .14f ? .35f : t < .3f ? .95f : t < .42f ? .3f : t < .55f ? .7f : t < 1f ? .7f * (1f - t) / .45f : 0f;
                }
                else
                {
                    one.outFor = -1f;
                    one.on = Mathf.MoveTowards(one.on, 1f, dt / BackS);
                }
                if (one.on == was) continue;
                one.line.SetFloat(OnId, one.on);
                one.last.SetFloat(OnId, one.on);
                one.flare.SetFloat(OnId, one.on);
                bool gone = one.on <= 0f;
                foreach (var r in one.others) if (r != null) r.forceRenderingOff = gone;
            }
            // (a line's piece beyond the camera is made when first needed)
            foreach (var one in branches)
                foreach (var line in one.lines)
                {
                    if (line == null) continue;
                    bool gone = one.on <= 0f;
                    if (line.Shown != null && line.Shown.forceRenderingOff != gone) line.Shown.forceRenderingOff = gone;
                    if (line.FarShown != null && line.FarShown.forceRenderingOff != gone) line.FarShown.forceRenderingOff = gone;
                }
        }

        float Lit(LightLine line)
        {
            foreach (var one in branches) if (one.lines.Contains(line)) return one.on;
            return 1f;
        }

        // Where the lights run, some frames on: the three that leave a jewel get their LightLine as JewelBeam first poses them,
        // after the dressing (gathered at once, only the prisms' lights were ever mirrored).
        IEnumerator Gather(RoyalJewelWorkshopDressing d)
        {
            for (int i = 0; i < 5; i++) yield return null;
            var at = new List<(Transform parent, Vector3 where, float size, Branch of)>();
            foreach (var r in d.GetComponentsInChildren<MeshRenderer>(true))
            {
                var line = r.GetComponent<LightLine>();
                if (line == null || r.name.Contains("beyond")) continue;
                bool onto = r.name.StartsWith("JW light (onto", StringComparison.Ordinal), on = r.name.StartsWith("JW prism branch (on", StringComparison.Ordinal);
                if (r.name.StartsWith("JW light (", StringComparison.Ordinal) || on) mirrored.Add(line);
                var parent = r.transform.parent;
                if (onto)
                {
                    at.Add((parent, line.To, .5f, null));                                                               // the prism
                    at.Add((parent, line.From + Vector3.down * RoyalJewelWorkshopBuilder.LightStonePoint, .46f, null)); // the point of the ceiling's stone
                }
                else if (r.name.StartsWith("JW light (to the frame", StringComparison.Ordinal))
                {
                    // a mirror; the jewels have their own light in them (RoyalJewelWorkshopGems)
                    var first = parent.Find("JW light (to the mirror)");
                    if (first != null && first.gameObject.activeSelf && first.GetComponent<LightLine>() != null) at.Add((parent, line.From, .42f, null));
                }
                else if (on) at.Add((parent, line.From, .26f, Array.Find(branches, one => one.lines.Contains(line))));                                                   // where a branch turns up out of its ring
            }
            foreach (var (parent, where, size, of) in at)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                go.name = "JW light flare";
                DestroyImmediate(go.GetComponent<Collider>());
                go.transform.SetParent(parent, false);
                go.transform.localPosition = where;
                go.transform.localScale = Vector3.one * size;
                var shown = go.GetComponent<MeshRenderer>();
                Draw(shown, flare);
                if (of != null) { shown.sharedMaterial = of.flare; of.others.Add(shown); shown.forceRenderingOff = of.on <= 0f; }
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
            Dim(Time.deltaTime);
            foreach (var one in branches)
            {
                if (one.onto == null) continue;
                var parent = one.onto.transform.parent;
                Vector3 end = parent != null ? parent.TransformPoint(one.onto.To) : one.onto.To;
                one.last.SetVector(EndAtId, new Vector4(end.x, end.y, end.z, 1f));
            }
            int n = 0;
            foreach (var line in mirrored)
            {
                if (line == null || !line.gameObject.activeInHierarchy || n >= Lines) continue;
                float lit = Lit(line);
                if (lit <= 0f) continue;
                var parent = line.transform.parent;
                Vector3 from = parent != null ? parent.TransformPoint(line.From) : line.From, to = parent != null ? parent.TransformPoint(line.To) : line.To;
                a[n] = new Vector4(from.x, from.y, from.z, RoyalJewelWorkshopTimes.BeamThick * .5f);
                b[n] = new Vector4(to.x, to.y, to.z, lit);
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
            foreach (var one in branches) { Destroy(one.line); Destroy(one.last); Destroy(one.flare); }
        }
    }
}
