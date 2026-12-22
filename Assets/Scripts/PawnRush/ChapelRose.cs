using System.Collections.Generic;
using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;
using RC = ChessFight.Network.RoyalChapelRules;

namespace ChessFight.PawnRush
{
    // ⑤ The rose window and its bridge of light (R1131 v3, 12-23). Everything is the shared clock's and the seed's
    // (RoyalChapelRules.PaneHolds), so nothing is sent: every PC turns the wheel of shutters alike, lets the sun through the
    // open petals and switches each pane's solid on while its light holds it - lit, or in shadow for less than CrackSeconds.
    //   What one sees   the wheel turning before the window (its closed petals boards, the bright glass behind them showing in
    //                   the open ones); each open petal's light on the lattice, a pale patch moving over it, and a thin ray
    //                   from the petal to its patch; the panes themselves: gold glass while lit, blinking red as they crack,
    //                   nothing once they are gone.
    // This object: the bridge's start, turned along it (x to the right, z along), at the galleries' height.
    public sealed class ChapelRose : MonoBehaviour, ISectionPart
    {
        [SerializeField] ChapelRound round;
        [SerializeField] int[] panes = new int[0];                       // RoyalChapelRules' pane numbers
        [SerializeField] Collider[] solids = new Collider[0];
        [SerializeField] Renderer[] looks = new Renderer[0];
        [SerializeField] Transform wheel;                                // turns about its own up (towards the wall)
        [SerializeField] GameObject[] shutters = new GameObject[0];      // a board per petal, on the wheel
        [SerializeField] MeshFilter patches;
        [SerializeField] Transform[] rays = new Transform[0];
        [SerializeField] Vector3 window;                                 // the window's middle in this object's frame

        const float PatchOver = .03f, RayThick = .05f;
        const int ArcSteps = 5, EyeSteps = 20;

        int dressed = -1;
        RC.Cue[] shown = new RC.Cue[0];
        Mesh sunlit;
        bool faced;                                                      // the light mesh has its faces
        readonly List<Vector3> corners = new List<Vector3>();
        readonly List<int> triangles = new List<int>();
        readonly List<int> open = new List<int>();

        int Seed => round != null ? round.Seed : 1;
        public int PaneCount => panes.Length;
        public int PaneOf(int i) => panes[i];
        public bool Holds(int i) => solids[i] != null && solids[i].enabled;
        public Transform Wheel => wheel;

        public void Configure(ChapelRound seed, int[] paneNumbers, Collider[] paneSolids, Renderer[] paneLooks, Transform shutterWheel, GameObject[] boards,
                              MeshFilter sunbeam, Transform[] sunrays, Vector3 windowMiddle)
        {
            round = seed;
            panes = paneNumbers;
            solids = paneSolids;
            looks = paneLooks;
            wheel = shutterWheel;
            shutters = boards;
            patches = sunbeam;
            rays = sunrays;
            window = windowMiddle;
        }

        public void OnSection(PawnRushSection section) => dressed = -1;

        void OnDestroy()
        {
            if (sunlit != null) Destroy(sunlit);
        }

        void FixedUpdate()
        {
            int seed = Seed, pattern = RC.ShutterPattern(seed), way = RC.ShutterWay(seed);
            double w = RC.WheelTime(ObstacleClock.Now, seed);
            for (int i = 0; i < panes.Length; i++)
            {
                bool holds = RC.PaneHoldsAt(w, pattern, way, panes[i]);
                if (solids[i] != null && solids[i].enabled != holds) solids[i].enabled = holds;
            }
        }

        void Update() => Show(ObstacleClock.Now);

        // The wheel, the light and the panes at a clock time.
        void Show(double now)
        {
            int seed = Seed, pattern = RC.ShutterPattern(seed), way = RC.ShutterWay(seed);
            if (dressed != pattern * 2 + (way > 0 ? 1 : 0)) Dress(pattern, way);
            double w = RC.WheelTime(now, seed);
            float turned = (float)(way * 360 * w / RC.WheelTurn);
            if (wheel != null) wheel.localRotation = Quaternion.Euler(0f, turned, 0f);
            bool blink = RoyalVaultRules.Blink(now);
            for (int i = 0; i < panes.Length; i++)
            {
                if (looks[i] == null) continue;
                var cue = RC.PaneLitAt(w, pattern, way, panes[i]) ? RC.Cue.Go : RC.PaneHoldsAt(w, pattern, way, panes[i]) ? RC.Cue.Warn : RC.Cue.Off;
                if (shown[i] != cue)
                {
                    shown[i] = cue;
                    if (cue != RC.Cue.Off) looks[i].sharedMaterial = cue == RC.Cue.Go ? RoyalVaultLook.CueGold : RoyalVaultLook.CueRed;
                }
                bool drawn = cue == RC.Cue.Go || cue == RC.Cue.Warn && blink;
                if (looks[i].enabled != drawn) looks[i].enabled = drawn;
            }
            Shine(turned, way);
        }

        // The wheel's boards for the round's pattern and way of turning, and the light mesh's faces.
        void Dress(int pattern, int way)
        {
            dressed = pattern * 2 + (way > 0 ? 1 : 0);
            shown = new RC.Cue[panes.Length];
            for (int i = 0; i < shown.Length; i++)
            {
                shown[i] = RC.Cue.Off;
                if (looks[i] != null) looks[i].enabled = false;
            }
            open.Clear();
            for (int k = 0; k < RC.Petals; k++)
            {
                bool lets = RC.PetalOpen(pattern, k);
                if (lets) open.Add(k);
                if (k >= shutters.Length || shutters[k] == null) continue;
                shutters[k].transform.localRotation = Quaternion.Euler(0f, way * 360f / RC.Petals * k, 0f);
                shutters[k].SetActive(!lets);
            }
            for (int r = 0; r < rays.Length; r++)
                if (rays[r] != null) rays[r].gameObject.SetActive(r < open.Count);
            if (patches == null) return;
            if (sunlit == null)
            {
                sunlit = new Mesh { name = "Cue sunbeam" };
                sunlit.MarkDynamic();
            }
            patches.sharedMesh = sunlit;
            sunlit.Clear();
            faced = false;
            corners.Clear();
            triangles.Clear();
            for (int n = 0; n < open.Count; n++)
                for (int i = 0; i < ArcSteps; i++)
                {
                    // inner i, outer i, outer i + 1, inner i + 1
                    int at = n * 2 * (ArcSteps + 1) + 2 * i;
                    triangles.Add(at); triangles.Add(at + 1); triangles.Add(at + 3);
                    triangles.Add(at); triangles.Add(at + 3); triangles.Add(at + 2);
                }
            int eye = open.Count * 2 * (ArcSteps + 1);
            for (int i = 0; i < EyeSteps; i++)
            {
                triangles.Add(eye);
                triangles.Add(eye + 1 + i);
                triangles.Add(eye + 1 + (i + 1) % EyeSteps);
            }
        }

        // Each open petal's patch of light on the lattice, the open middle's, and the rays to them.
        void Shine(float turned, int way)
        {
            if (sunlit == null) return;
            corners.Clear();
            float petal = 360f / RC.Petals;
            for (int n = 0; n < open.Count; n++)
            {
                float mid = way * petal * open[n] + turned;
                for (int i = 0; i <= ArcSteps; i++)
                {
                    float a = mid + petal * (i / (float)ArcSteps - .5f);
                    corners.Add(OnBridge(a, RC.PetalIn));
                    corners.Add(OnBridge(a, RC.PetalOut));
                }
                if (n >= rays.Length || rays[n] == null) continue;
                Vector3 from = window + WindowPoint(mid, RC.PetalMid), to = OnBridge(mid, RC.PetalMid);
                var along = to - from;
                rays[n].localPosition = (from + to) * .5f;
                rays[n].localRotation = Quaternion.LookRotation(along);
                rays[n].localScale = new Vector3(RayThick, RayThick, along.magnitude);
            }
            corners.Add(OnBridge(0f, 0));
            for (int i = 0; i < EyeSteps; i++) corners.Add(OnBridge(360f * i / EyeSteps, RC.EyeR));
            sunlit.SetVertices(corners);
            if (!faced)
            {
                faced = true;
                sunlit.SetTriangles(triangles, 0, false);
                sunlit.bounds = new Bounds(new Vector3(0f, 0f, (float)RC.LightLong * .5f), new Vector3(16f, 1f, (float)RC.LightLong + 8f));
            }
        }

        // The point of the bridge the window's point (angle, out) shines on, kept to the lattice and a step of the galleries.
        static Vector3 OnBridge(float angle, double r)
        {
            RC.WindowToBridge(r * RC.Sin(angle), r * RC.Cos(angle), out double s, out double d);
            return new Vector3((float)d, PatchOver, Mathf.Clamp((float)s, -1.2f, (float)RC.LightLong + 1.2f));
        }

        // A point of the window's plan, from its middle, in this object's frame (north is to the left along the bridge).
        static Vector3 WindowPoint(float angle, double r)
        {
            float north = (float)(r * RC.Sin(angle)), up = (float)(r * RC.Cos(angle)), h = Mathf.Sqrt(.5f);
            return new Vector3(-north * h, up, north * h);
        }
    }
}
