using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;
using Random = UnityEngine.Random;
using B = ChessFight.PawnRush.RookRampartBuilder;
using T = ChessFight.PawnRush.RookRampartTimes;

namespace ChessFight.PawnRush
{
    // The rook rampart's dust (R1153, 2026-12-24; the map skill's warnings by real signs - the user 12-18 "예고를 다른 실사로",
    // "금빛 효과는 넣지마" - and its small bursts at the moment a device acts). Pictures only, each PC's own particles, read off the
    // devices' clock and places (the same on every PC): no collider, no judging, no online byte.
    //   trapdoors      the glowing rims of the grey box are gone. The lids rattle on their hinges as before (MurderHoles), and
    //                  from the moment they do dust jumps out of the gaps all round them; slammed shut they blow it away.
    //   siege ladders  pushed over, a ladder throws up earth where it hits the bank.
    //   siege towers   the drop-bridge claps down on the wall.
    //   drill rooks    they grind to a halt, and leave dust behind where they started.
    //   knight crane   the knight set down on the inner wall.
    [DefaultExecutionOrder(1100)]   // after the movers' own LateUpdate
    public sealed class RookRampartFx : MonoBehaviour
    {
        public static bool Enabled = true;
        public static float Amount = 1f;   // every count times this (pictures, slow PCs)

        /// <summary>The grey box's warning colour the dust stands for.</summary>
        public const string Covers = "RR trapdoor rattle rim";

        const string DustMaterial = "KnightStables/Materials/KS_HoofDust";   // URP particles Simple Lit, soft, as the other maps' dust
        const float WatchDistance = 70f;
        static readonly Color Stone = new Color(.86f, .82f, .74f, .62f), Earth = new Color(.66f, .47f, .33f, .6f), Wood = new Color(.72f, .6f, .46f, .6f);

        enum Kind { Rook, Knight, Bridge }

        // A device whose own movement tells when it starts, stops or lands.
        sealed class Watched
        {
            public Transform t;
            public Kind kind;
            public Vector3 last;
            public float speed, angle;
        }

        readonly List<Watched> watched = new List<Watched>();
        readonly int[] lids = new int[B.HolesX * B.HolesZ];
        readonly float[] ladders = new float[T.Ladders.Length];
        ParticleSystem dust;
        Material material;
        Texture2D picture;
        bool started;
        double last;

        public static void AddTo(GameObject content)
        {
            if (Enabled && content.GetComponent<RookRampartFx>() == null) content.AddComponent<RookRampartFx>();
        }

        void Awake()
        {
            var source = Resources.Load<Material>(DustMaterial);
            if (source == null)
            {
                Debug.LogWarning("[룩 성벽길 효과] 먼지 재질이 없습니다: Resources/" + DustMaterial);
                enabled = false;
                return;
            }
            dust = Dust(source);
            Watch(transform);
        }

        void Watch(Transform t)
        {
            string n = t.name;
            if (n.EndsWith(" (model)", System.StringComparison.Ordinal)) return;
            if (n.StartsWith("RR drill rook ", System.StringComparison.Ordinal) && n.EndsWith(")", System.StringComparison.Ordinal)) watched.Add(new Watched { t = t, kind = Kind.Rook });
            else if (n == "RR knight crane") watched.Add(new Watched { t = t, kind = Kind.Knight });
            else if (n == "RR siege tower A bridge" || n == "RR siege tower B bridge") watched.Add(new Watched { t = t, kind = Kind.Bridge });
            for (int i = 0; i < t.childCount; i++) Watch(t.GetChild(i));
        }

        void OnDestroy()
        {
            if (material != null) Destroy(material);
            if (picture != null) Destroy(picture);
        }

        // ------------------------------------------------------------------ the moments

        void LateUpdate()
        {
            double now = ObstacleClock.Now;
            float dt = (float)(now - last);
            last = now;
            var eye = Camera.main;
            // The first frame, a jump of the clock or a pause: only take note, so that nothing bursts late.
            bool quiet = !started || dt <= 0f || dt > .25f || eye == null;
            started = true;
            Vector3 from = eye != null ? transform.InverseTransformPoint(eye.transform.position) : Vector3.zero;
            Trapdoors(now, quiet, from);
            Ladders(now, quiet, from);
            foreach (var w in watched) Follow(w, dt, quiet, from);
        }

        static bool Near(Vector3 at, Vector3 from) => (at - from).sqrMagnitude < WatchDistance * WatchDistance;

        void Trapdoors(double now, bool quiet, Vector3 from)
        {
            for (int i = 0; i < B.HolesX; i++)
                for (int j = 0; j < B.HolesZ; j++)
                {
                    int n = i * B.HolesZ + j, was = lids[n], state = T.Trapdoor(i, j, now);
                    lids[n] = state;
                    if (quiet || state == was || state == 2) continue;
                    var mid = new Vector3(B.GateX0 + (i + .5f) * B.Hole, B.W1, B.HolesZ0 + (j + .5f) * B.Hole);
                    if (!Near(mid, from)) continue;
                    bool shut = state == 0;
                    // out of the gaps along its four edges: a quick jump at the rattle, a flat blow when it falls shut
                    for (int k = Count(shut ? 9 : 14); k > 0; k--)
                    {
                        float a = Random.Range(-1f, 1f), e = Random.value < .5f ? -1f : 1f, half = B.Hole * .5f;
                        bool side = Random.value < .5f;
                        var edge = side ? new Vector3(e * half, .05f, a * half) : new Vector3(a * half, .05f, e * half);
                        var out_ = new Vector3(side ? e : 0f, 0f, side ? 0f : e);
                        var way = shut ? out_ * Random.Range(.8f, 1.7f) + Vector3.up * Random.Range(.1f, .5f) : out_ * Random.Range(-.3f, .5f) + Vector3.up * Random.Range(1.2f, 2.3f);
                        Puff(mid + edge, way, Random.Range(.3f, .55f), Random.Range(.6f, 1.1f), Random.value < .5f ? Stone : Wood);
                    }
                }
        }

        void Ladders(double now, bool quiet, Vector3 from)
        {
            const float lands = T.Wind + T.Tip;
            for (int i = 0; i < ladders.Length; i++)
            {
                float was = ladders[i], phase = T.LadderPhase(i, now);
                ladders[i] = phase;
                if (quiet || was >= lands || phase < lands || phase > lands + .3f) continue;
                var foot = new Vector3(T.Ladders[i], B.Mound, B.LadderFootZ);
                if (!Near(foot, from)) continue;
                for (int k = Count(16); k > 0; k--)
                {
                    float along = Random.Range(.25f, 1f), side = Random.value < .5f ? -1f : 1f;
                    var at = foot + new Vector3(side * Random.Range(.1f, .45f), .1f, -along * B.LadderL);
                    Puff(at, new Vector3(side * Random.Range(.5f, 1.5f), Random.Range(.3f, 1f), -Random.Range(0f, .5f)) * (.5f + along * .7f), Random.Range(.4f, .8f),
                         Random.Range(.8f, 1.5f), Earth);
                }
            }
        }

        void Follow(Watched w, float dt, bool quiet, Vector3 from)
        {
            if (w.t == null) return;
            var at = transform.InverseTransformPoint(w.t.position);
            var way = at - w.last;
            w.last = at;
            float speed = quiet ? 0f : way.magnitude / dt, was = w.speed;
            w.speed = speed;
            if (w.kind == Kind.Bridge)
            {
                float angle = Quaternion.Angle(Quaternion.identity, w.t.localRotation), before = w.angle;
                w.angle = angle;
                if (quiet || before < 2f || angle > .5f || !Near(at, from)) return;
                for (int k = Count(14); k > 0; k--)
                {
                    float side = Random.Range(-1f, 1f);
                    Puff(at + new Vector3(side * 1.8f, .05f, B.BridgeL - Random.Range(0f, .7f)), new Vector3(side * Random.Range(.6f, 1.5f), Random.Range(.2f, .7f), Random.Range(.3f, 1.3f)),
                         Random.Range(.35f, .7f), Random.Range(.8f, 1.3f), Stone);
                }
                return;
            }
            if (quiet || !Near(at, from)) return;
            if (w.kind == Kind.Rook)
            {
                bool starts = was < .2f && speed > .2f, stops = was > 4f && speed < 1f;
                if (!starts && !stops) return;
                way.Normalize();
                for (int k = Count(12); k > 0; k--)
                {
                    // round the side it comes from when it starts, round its front when it stops
                    float a = Random.Range(-1.2f, 1.2f);
                    var out_ = Quaternion.AngleAxis(a * Mathf.Rad2Deg, Vector3.up) * (starts ? -way : way);
                    Puff(at + out_ * 1.45f + Vector3.up * .08f, out_ * Random.Range(.6f, 1.8f) + Vector3.up * Random.Range(.1f, .6f), Random.Range(.35f, .7f), Random.Range(.7f, 1.2f), Stone);
                }
                return;
            }
            // the knight comes down on the inner wall (not at its low end, where nothing is under it)
            if (was > .8f && speed < .15f && Mathf.Abs(at.y - B.W3) < .4f)
                for (int k = Count(18); k > 0; k--)
                {
                    var out_ = Quaternion.AngleAxis(Random.Range(0f, 360f), Vector3.up) * Vector3.forward;
                    Puff(new Vector3(at.x, B.W3 + .08f, at.z) + out_ * B.KnightR, out_ * Random.Range(.7f, 1.9f) + Vector3.up * Random.Range(.1f, .5f), Random.Range(.4f, .75f),
                         Random.Range(.8f, 1.4f), Stone);
                }
        }

        static int Count(int n) => Mathf.RoundToInt(n * Mathf.Max(0f, Amount));

        // at, way: the section's frame
        void Puff(Vector3 at, Vector3 way, float size, float life, Color tint)
        {
            float v = Random.Range(.92f, 1.05f);
            dust.Emit(new ParticleSystem.EmitParams
            {
                position = transform.TransformPoint(at),
                velocity = transform.TransformDirection(way),
                startSize = size,
                startLifetime = life,
                rotation = Random.Range(0f, 360f),
                startColor = new Color(tint.r * v, tint.g * v, tint.b * v, tint.a * Random.Range(.75f, 1.1f)),
            }, 1);
        }

        // ------------------------------------------------------------------ the dust (the clock tower's, RoyalClockTowerFx.Dust)

        ParticleSystem Dust(Material source)
        {
            var go = new GameObject("RR dust (fx)");
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startSpeed = 0f;
            main.maxParticles = 500;
            main.gravityModifier = .02f;
            main.ringBufferMode = ParticleSystemRingBufferMode.PauseUntilReplaced;
            var emission = ps.emission;
            emission.rateOverTime = 0f;
            var shape = ps.shape;
            shape.enabled = false;
            var sheet = ps.textureSheetAnimation;
            sheet.enabled = true;
            sheet.mode = ParticleSystemAnimationMode.Grid;
            sheet.numTilesX = 4;
            sheet.numTilesY = 2;
            sheet.animation = ParticleSystemAnimationType.WholeSheet;
            sheet.frameOverTime = new ParticleSystem.MinMaxCurve(0f, .999f);
            sheet.cycleCount = 1;
            var grow = ps.sizeOverLifetime;
            grow.enabled = true;
            grow.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, .55f, 3f, 3f), new Keyframe(.35f, 1.4f, 1.2f, 1.2f), new Keyframe(1f, 2.1f, .7f, .7f)));
            var fade = ps.colorOverLifetime;
            fade.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, .06f), new GradientAlphaKey(.6f, .5f), new GradientAlphaKey(0f, 1f) });
            fade.color = g;
            var turn = ps.rotationOverLifetime;
            turn.enabled = true;
            turn.z = new ParticleSystem.MinMaxCurve(-.4f, .4f);
            var slow = ps.limitVelocityOverLifetime;
            slow.enabled = true;
            slow.limit = 5f;
            slow.drag = 2.4f;
            slow.multiplyDragByParticleSize = false;
            slow.multiplyDragByParticleVelocity = false;
            picture = Billows();
            material = new Material(source) { name = "RR dust", mainTexture = picture };
            if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", picture);
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = material;
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.sortMode = ParticleSystemSortMode.Distance;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.maxParticleSize = 1.5f;
            r.normalDirection = .25f;
            ps.Play();
            return ps;
        }

        // Eight billows, 4 x 2: a warped noise under a soft fall-off it breaks up (the stables' dust, 12-18).
        static Texture2D Billows()
        {
            const int Tile = 96, Wide = 4 * Tile, High = 2 * Tile;
            var t = new Texture2D(Wide, High, TextureFormat.RGBA32, true) { name = "RR dust atlas", wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
            var px = new Color32[Wide * High];
            for (int f = 0; f < 8; f++)
            {
                int ox = f % 4 * Tile, oy = f / 4 * Tile;
                float sx = 7.9f + f * 11.9f, sy = 3.1f + f * 6.1f;
                for (int y = 0; y < Tile; y++)
                    for (int x = 0; x < Tile; x++)
                    {
                        float u = (x + .5f) / Tile * 2f - 1f, v = (y + .5f) / Tile * 2f - 1f;
                        float wx = Noise(sx + u * 1.5f, sy + v * 1.5f, 3) - .5f, wy = Noise(sx + 5.2f + u * 1.5f, sy + 1.3f + v * 1.5f, 3) - .5f;
                        float n = Noise(sx + 9.4f + u * 2.2f + wx, sy + 3.7f + v * 2.2f + wy, 4);
                        float edge = Mathf.Clamp01((Mathf.Exp(-(u * u + v * v + .5f * (n - .5f)) * 3.2f) - .04f) / .96f);
                        float k = Mathf.Clamp01((n + .15f * edge - .38f) / .36f), a = edge * k * k * (3f - 2f * k);
                        byte light = (byte)(Mathf.Clamp01(.8f + .2f * v + .25f * (n - .5f) - .18f * a) * 255f);
                        px[(oy + y) * Wide + ox + x] = new Color32(light, light, light, (byte)(Mathf.Clamp01(a) * 255f));
                    }
            }
            t.SetPixels32(px);
            t.Apply(true, true);
            return t;
        }

        static float Noise(float x, float y, int octaves)
        {
            float s = 0f, amp = .5f, sum = 0f, fr = 1f;
            for (int o = 0; o < octaves; o++) { s += amp * Mathf.PerlinNoise(x * fr, y * fr); sum += amp; amp *= .5f; fr *= 2.03f; }
            return s / sum;
        }
    }
}
