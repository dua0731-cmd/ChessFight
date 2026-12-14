using System;
using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // The stage's show on the dressed hall (대연회장 연출 R845). R845 drew the curtain's pleats gathering and swinging, the
    // pelmet's tassels swaying, light leaking from the seam and the stage lights following the curtain; R1027 drew the
    // curtain open for good and R1045 took it away (the user 12-09: "커튼은 이제 의미 없으니 없애주고"), and the two
    // bassists in the pit with it. What is left: the stage lights over the orchestra, always up, and the four violinists
    // playing - each sways with the bar and turns with every bow stroke. (The timpanist plays in BanquetTimpaniShow.)
    // Every motion is a pure function of the shared obstacle clock (HANDOFF rule 7): nothing is sent, nothing adds up.
    [DefaultExecutionOrder(205)]
    public sealed class BanquetStageShow : MonoBehaviour
    {
        const float StageLight = 3.2f;

        Transform frame;
        Light[] stage = Array.Empty<Light>();

        // The time this show takes a frame (ms, smoothed) and how many bones it sets (none since R1045: the curtain's were
        // the only ones).
        public float Cost { get; private set; }
        public int Bones { get; private set; }
        readonly System.Diagnostics.Stopwatch watch = new System.Diagnostics.Stopwatch();
        // As last drawn: the stage lights (0..1), the players found, how far they lean from where they stand (degrees, the
        // most of them).
        public float Lit { get; private set; }
        public int Musicians { get; private set; }
        public float Playing { get; private set; }
        public int StageLights => stage.Length;

        public void Configure(GrandBanquetHallDressing dressing)
        {
            frame = dressing.transform;
            SetUpLights();
            SetUpMusicians();
            Debug.Log("[대연회장 무대 연출] 연주자 " + Musicians + "명 · 무대 조명 " + stage.Length + "개");
        }

        // The stage's lights: spots high over the rostrum (where the pelmet's line was) down onto the orchestra.
        void SetUpLights()
        {
            var lights = new GameObject("BH stage show lights").transform;
            lights.SetParent(frame, false);
            float x = GrandBanquetHallBuilder.StageX1 - 1.5f, y = GrandBanquetHallBuilder.StageY + 10.2f, floor = GrandBanquetHallBuilder.StageY;
            float z0 = GrandBanquetHallBuilder.StageZ0, z1 = GrandBanquetHallBuilder.StageZ1;
            var at = new[] { z0 + 3.5f, (z0 + z1) * .5f - 1.5f, z1 - 3.5f };
            stage = new Light[at.Length];
            for (int i = 0; i < at.Length; i++)
            {
                var s = new GameObject("BH stage light " + (i + 1)).AddComponent<Light>();
                s.transform.SetParent(lights, false);
                s.type = LightType.Spot;
                s.color = new Color(1f, .86f, .66f);
                s.range = 22f;
                s.spotAngle = 62f;
                s.innerSpotAngle = 30f;
                s.shadows = LightShadows.None;
                s.transform.localPosition = new Vector3(x, y, at[i]);
                s.transform.localRotation = Quaternion.LookRotation(new Vector3(-28.4f, floor + 1.5f, at[i]) - s.transform.localPosition);
                stage[i] = s;
            }
        }

        // ------------------------------------------------------------------ every frame

        void LateUpdate()
        {
            if (frame == null || !BanquetShowKit.Watched(frame)) return;   // R983: seen only from in or near the hall
            watch.Restart();
            double now = ObstacleClock.Now;
            float flicker = .94f + .06f * Mathf.PerlinNoise(Time.time * 1.3f, .3f);
            Lit = 1f;
            foreach (var s in stage)
                if (s != null) s.intensity = StageLight * flicker;
            Play(now);
            watch.Stop();
            Cost = Mathf.Lerp(Cost, (float)watch.Elapsed.TotalMilliseconds, Cost == 0f ? 1f : .05f);
        }

        // ------------------------------------------------------------------ the orchestra

        // The players (bh_musicians: the four violinists on the stage, each figurine one piece with its LODs, facing the
        // hall, +x; the model's two bassists are hidden, GrandBanquetHallDressing.NoBassists): a violinist sways with the
        // bar and turns with every bow stroke. A waltz's three beats to a bar at 1.6 s.
        const float Bar = 1.6f;

        sealed class Player
        {
            public Transform[] parts;
            public Vector3[] at;
            public Quaternion[] turn;
            public Vector3 foot;
            public float seed;
        }

        readonly List<Player> players = new List<Player>();

        void SetUpMusicians()
        {
            var model = GrandBanquetHallDressing.ModelOn(frame, "bh_musicians");
            var turnBack = Quaternion.Inverse(frame.rotation);
            foreach (var part in BanquetShowKit.Parts(model))
            {
                if (part.Key.IndexOf("violinist", StringComparison.OrdinalIgnoreCase) < 0) continue;
                var p = new Player { parts = new Transform[part.Value.Count] };
                p.at = new Vector3[p.parts.Length];
                p.turn = new Quaternion[p.parts.Length];
                var bounds = new Bounds();
                bool any = false;
                for (int i = 0; i < p.parts.Length; i++)
                {
                    var t = part.Value[i].transform;
                    p.parts[i] = t;
                    p.at[i] = frame.InverseTransformPoint(t.position);
                    p.turn[i] = turnBack * t.rotation;
                    if (t.TryGetComponent<Renderer>(out var r))
                    {
                        if (!any) { bounds = r.bounds; any = true; } else bounds.Encapsulate(r.bounds);
                    }
                }
                // its foot: under the middle of what is drawn
                var middle = frame.InverseTransformPoint(bounds.center);
                p.foot = new Vector3(middle.x, frame.InverseTransformPoint(bounds.min).y, middle.z);
                p.seed = Mathf.Repeat(p.foot.z * .173f, 1f);
                players.Add(p);
            }
            Musicians = players.Count;
        }

        void Play(double now)
        {
            float most = 0f;
            float beat = (float)(now % (Bar * 1000.0)) / Bar;                     // bars
            foreach (var p in players)
            {
                float b = beat + p.seed * .08f;
                float bar = 2f * Mathf.PI * b, stroke = 2f * Mathf.PI * b * 1.5f;   // a stroke a beat and a half
                float roll = 2.6f * Mathf.Sin(bar + p.seed * 2f);
                float pitch = -1.4f - 1.2f * Mathf.Pow(.5f + .5f * Mathf.Cos(bar), 3f);
                float yaw = 5f * Mathf.Sin(stroke);
                float bob = -.025f * Mathf.Pow(.5f + .5f * Mathf.Cos(bar), 4f);
                // x is the hall (forward): pitch about z leans toward it, roll about x sways, yaw about y turns
                var lean = Quaternion.AngleAxis(yaw, Vector3.up) * Quaternion.AngleAxis(pitch, Vector3.forward) * Quaternion.AngleAxis(roll, Vector3.right);
                var foot = p.foot + new Vector3(0f, bob, 0f);
                most = Mathf.Max(most, Quaternion.Angle(Quaternion.identity, lean));
                for (int i = 0; i < p.parts.Length; i++)
                {
                    if (p.parts[i] == null) continue;
                    p.parts[i].SetPositionAndRotation(frame.TransformPoint(foot + lean * (p.at[i] - p.foot)), frame.rotation * (lean * p.turn[i]));
                }
            }
            Playing = most;
        }
    }
}
