using System.Collections.Generic;
using ChessFight.Game;
using ChessFight.Gameplay;
using UnityEngine;
using Look = ChessFight.PawnRush.RoyalClockTowerLook;

namespace ChessFight.PawnRush
{
    // The receiving flask stands open (R1122, 2026-12-29, the user: "여기 통을 열고 실제 플레이어들이 들어갈 수 있게 하면 재밌을 듯",
    // "들어가고 한 1초 정도"): whoever walks off the exit's floor over it, or is thrown short off the cooling tank's lid by a circle
    // without the pressure, drops through its wide mouth into the gold, bobs there for FlaskTime s and is back on the last checkpoint.
    // Its glass is one closed ring of a wall round the axis (24 sides, not climbed, the camera looks through it); the gold is a
    // WaterZone that reports nothing (the pawn floats) with a kill volume just under its face, as in the garden's water. The mouth is
    // more than 8 m under nobody, but the gold is: the 8 m rule leaves the flask's inside out (FallDistanceRespawn.Except).
    // Beside the neck, on the shoulder outside, nobody can stand: four kill volumes there.
    public static partial class RoyalAlchemyLabBuilder
    {
        public static readonly Vector3 FlaskC = new Vector3(0f, 5.7f, 73.8f);       // the ball's middle
        public const float FlaskR = 4f, FlaskTime = 1f;
        public const float FlaskGold = 6.2f, FlaskLip = 14.71f, FlaskMouth = 1.86f;  // the gold's face, the lip's top (m up), the mouth's radius
        const float GoldHalf = 2.55f, GoldBed = 2.2f, GoldLong = 3.45f, GoldWide = 1.5f;                                // the gold's box: its corners stay inside the ball
        public static readonly Bounds FlaskInside = new Bounds(new Vector3(FlaskC.x, 8.6f, FlaskC.z), new Vector3(7.4f, 13.2f, 7.4f));

        // Radius and height over the ball's middle: up the outside, over the rolled lip, down the inside (al_flask.py's glass).
        static List<Vector2> FlaskWall()
        {
            var p = new List<Vector2>();
            for (int a = 0; a <= 150; a += 15) p.Add(new Vector2(FlaskR * Mathf.Sin(a * Mathf.Deg2Rad), -FlaskR * Mathf.Cos(a * Mathf.Deg2Rad)));
            foreach (var (r, y) in new[] { (1.80f, 3.74f), (1.62f, 4.15f), (1.52f, 4.8f), (1.50f, 5.6f), (1.53f, 6.5f), (1.64f, 7.4f), (1.82f, 8.1f), (2.02f, 8.55f),
                                           (2.28f, 8.70f), (2.22f, 8.93f), (2.04f, 9.01f), (1.90f, 8.90f),
                                           (FlaskMouth, 8.55f), (1.70f, 8.05f), (1.52f, 7.4f), (1.41f, 6.5f), (1.38f, 5.6f), (1.40f, 4.8f), (1.50f, 4.10f), (1.68f, 3.60f) })
                p.Add(new Vector2(r, y));
            for (int a = 150; a >= 0; a -= 15) p.Add(new Vector2(3.82f * Mathf.Sin(a * Mathf.Deg2Rad), -3.82f * Mathf.Cos(a * Mathf.Deg2Rad)));
            return p;
        }

        static Mesh flaskGlass;

        static Mesh FlaskGlassMesh()
        {
            if (flaskGlass != null) return flaskGlass;
            const int sides = 24;
            var line = FlaskWall();
            var at = new List<Vector3>();
            var f = new List<int>();
            foreach (var q in line)
                for (int s = 0; s < sides; s++)
                {
                    float a = 2f * Mathf.PI * s / sides;
                    at.Add(new Vector3(Mathf.Cos(a) * q.x, q.y, Mathf.Sin(a) * q.x));
                }
            for (int i = 0; i + 1 < line.Count; i++)
                for (int s = 0; s < sides; s++)
                {
                    int a = i * sides + s, b = i * sides + (s + 1) % sides, c = a + sides, d = b + sides;
                    if (line[i].x > 1e-4f) f.AddRange(new[] { a, c, b });
                    if (line[i + 1].x > 1e-4f) f.AddRange(new[] { b, c, d });
                }
            flaskGlass = new Mesh { name = "AL flask glass", vertices = at.ToArray(), triangles = f.ToArray() };
            flaskGlass.RecalculateNormals();
            flaskGlass.RecalculateBounds();
            return flaskGlass;
        }

        static void ReceivingFlask(CourseBuilder b, Transform at)
        {
            var glass = new GameObject("AL receiving flask");
            glass.transform.SetParent(at, false);
            glass.transform.localPosition = FlaskC;
            glass.AddComponent<MeshFilter>().sharedMesh = FlaskGlassMesh();
            glass.AddComponent<MeshRenderer>().sharedMaterial = Beacon;
            glass.AddComponent<MeshCollider>().sharedMesh = FlaskGlassMesh();
            glass.AddComponent<NoClimbSurface>();
            glass.AddComponent<CameraSeeThrough>();
            float r = Mathf.Sqrt(3.82f * 3.82f - (FlaskGold - FlaskC.y) * (FlaskGold - FlaskC.y));
            YardKit.Cylinder(at, "AL receiving flask gold", V(FlaskC.x, FlaskGold - .05f, FlaskC.z), Vector3.up, 2f * r, .1f, GoldRim, YardKit.Solid.None);

            Vector3 lo = V(FlaskC.x - GoldHalf, GoldBed, FlaskC.z - GoldHalf), hi = V(FlaskC.x + GoldHalf, FlaskGold, FlaskC.z + GoldHalf);
            var gold = b.Trigger<WaterZone>("AL flask gold", lo, hi);
            gold.Report = false;
            gold.gameObject.AddComponent<FlaskSplash>().Configure(GoldRim, r);
            // The ball is round, a zone is a box: two long ones across it, so that who comes down by the glass floats too
            // (12-29: two of eight who were thrown sank along it). What ends the dip is one box over all of them; outside the
            // glass there is only the fall into the store.
            for (int k = 0; k < 2; k++)
            {
                float x = k == 0 ? GoldLong : GoldWide, z = k == 0 ? GoldWide : GoldLong;
                var more = b.Trigger<WaterZone>("AL flask gold to the glass", V(FlaskC.x - x, 3.6f, FlaskC.z - z), V(FlaskC.x + x, FlaskGold, FlaskC.z + z));
                more.Report = false;
                more.transform.SetParent(gold.transform, true);
            }
            b.Trigger<KillVolume>("AL flask gold (1 s)", V(FlaskC.x - GoldLong, GoldBed, FlaskC.z - GoldLong), V(FlaskC.x + GoldLong, FlaskGold - .1f, FlaskC.z + GoldLong)).SetRespawnDelay(FlaskTime);
            for (int k = 0; k < 4; k++)
            {
                // four boxes round the neck, over the shoulder: x or z from 1.72 to 3.4 m out
                float s = k < 2 ? 1f : -1f;
                Vector3 a = (k & 1) == 0 ? V(-3.4f, 0f, s * 1.72f) : V(s * 1.72f, 0f, -3.4f), c = (k & 1) == 0 ? V(3.4f, 0f, s * 3.4f) : V(s * 3.4f, 0f, 3.4f);
                Vector3 min = Vector3.Min(a, c) + V(FlaskC.x, 8.1f, FlaskC.z), max = Vector3.Max(a, c) + V(FlaskC.x, 9.95f, FlaskC.z);
                b.Trigger<KillVolume>("AL flask shoulder (1 s)", min, max).SetRespawnDelay(FlaskTime);
            }
        }
    }

    // What a pawn throws up as it goes into the flask's gold: a crown, thick drops, two swells to the glass - gold, slower than
    // water. Every PC its own from the WaterZone's touch (WaterSplashAuto leaves this one alone); nothing is sent.
    [RequireComponent(typeof(WaterZone))]
    public sealed class FlaskSplash : MonoBehaviour
    {
        const int Drops = 34, Most = 3;
        const float Life = 1.5f, Gravity = 9.81f;

        sealed class Dip { public Vector3 At; public float Start, Hard; public Vector3[] Way; public float[] Size; }

        [SerializeField] Material gold;
        [SerializeField] float reach;                            // m to the glass
        readonly List<Dip> dips = new List<Dip>();
        readonly Dictionary<ICharacterDriver, float> last = new Dictionary<ICharacterDriver, float>();
        readonly Matrix4x4[] many = new Matrix4x4[Drops];
        static Mesh drop, crown, swell;
        Material metal;
        WaterZone zone;
        AudioSource voice;
        AudioClip clip;

        // The lab's own gold in place of the grey box's (RoyalAlchemyLabDressing.Devices.cs).
        public void Dress(Material with)
        {
            gold = with;
            if (metal != null) Destroy(metal);
            metal = null;
        }

        public int Count { get; private set; }                   // dips seen (the tests)

        public void Configure(Material of, float toGlass) { gold = of; reach = toGlass; }

        void OnEnable()
        {
            zone = GetComponent<WaterZone>();
            WaterZone.Touched += Touched;
        }

        void OnDisable()
        {
            WaterZone.Touched -= Touched;
            dips.Clear();
        }

        void OnDestroy() { if (metal != null) Destroy(metal); }

        void Touched(ICharacterDriver who, WaterZone where, Collider first)
        {
            if (first == null || where != zone && !where.transform.IsChildOf(transform)) return;
            float now = Time.time;
            if (last.TryGetValue(who, out float was) && now - was < 2f) return;
            if (last.Count > 64) last.Clear();
            last[who] = now;
            var body = first.attachedRigidbody;
            float fall = body != null && !body.isKinematic ? -body.linearVelocity.y : 11f;
            var c = first.bounds.center;
            Play(new Vector3(c.x, zone.SurfaceHeight, c.z), Mathf.InverseLerp(2f, 13f, fall));
        }

        public void Play(Vector3 at, float hard)
        {
            Count++;
            if (dips.Count >= Most) dips.RemoveAt(0);
            var d = new Dip { At = at, Start = Time.time, Hard = Mathf.Lerp(.55f, 1f, hard), Way = new Vector3[Drops], Size = new float[Drops] };
            for (int i = 0; i < Drops; i++)
            {
                float a = 2f * Mathf.PI * (i + Random.value) / Drops, up = Random.Range(3.2f, 6.2f), out_ = Random.Range(.5f, 1.7f);
                if (i % 5 == 0) { up *= 1.18f; out_ *= .3f; }     // the middle's, straight up
                d.Way[i] = new Vector3(Mathf.Cos(a) * out_, up, Mathf.Sin(a) * out_) * d.Hard;
                d.Size[i] = Random.Range(.05f, .15f) * (i % 5 == 0 ? 1.3f : 1f);
            }
            dips.Add(d);
            if (clip == null) clip = Resources.Load<AudioClip>("PawnRushGardenSfx/GardenSplash2");
            if (clip == null) return;
            if (voice == null)
            {
                var go = new GameObject("AL flask voice");
                go.transform.SetParent(transform, false);
                voice = go.AddComponent<AudioSource>();
                voice.playOnAwake = false;
                voice.spatialBlend = 1f;
                voice.rolloffMode = AudioRolloffMode.Linear;
                voice.minDistance = 5f;
                voice.maxDistance = 45f;
                SectionSoundGate.Gate(voice);
            }
            voice.transform.position = at;
            voice.pitch = Random.Range(.70f, .78f);               // thicker than water
            voice.PlayOneShot(clip, Mathf.Lerp(.35f, .6f, hard));
        }

        void LateUpdate()
        {
            if (dips.Count > 0) Show(Time.time);
        }

        void Show(float now)
        {
            dips.RemoveAll(d => now - d.Start > Life);
            if (metal == null)
            {
                if (gold == null) return;
                metal = new Material(gold) { enableInstancing = true };
            }
            if (drop == null) { drop = Ball(8, 6); crown = Wall(1f, 1.22f, 1f, 13); swell = Wave(); }
            var look = new RenderParams(metal) { layer = gameObject.layer, receiveShadows = true, worldBounds = new Bounds(transform.position, Vector3.one * 24f) };
            Vector3 middle = new Vector3(transform.position.x, zone.SurfaceHeight, transform.position.z);
            foreach (var d in dips)
            {
                float t = now - d.Start;
                int n = 0;
                for (int i = 0; i < Drops; i++)
                {
                    Vector3 p = d.At + d.Way[i] * t + Vector3.down * (.5f * Gravity * t * t), v = d.Way[i] + Vector3.down * (Gravity * t);
                    var off = new Vector2(p.x - middle.x, p.z - middle.z);
                    if (p.y < d.At.y - d.Size[i] || off.magnitude > (p.y > d.At.y + 2f ? 2.2f : reach - .1f)) continue;
                    float long_ = 1f + Mathf.Min(1.4f, v.magnitude * .22f), thin = 1f / Mathf.Sqrt(long_), size = d.Size[i] * Mathf.Clamp01(t / .05f);
                    many[n++] = Matrix4x4.TRS(p, Quaternion.FromToRotation(Vector3.up, v.normalized), new Vector3(thin, long_, thin) * size);
                }
                if (n > 0) Graphics.RenderMeshInstanced(look, drop, 0, many, n);
                float up = t / (.62f * d.Hard);
                if (up < 1f)
                {
                    float wide = .38f + 1.15f * d.Hard * Mathf.Sqrt(up), high = 1.35f * d.Hard * 4f * up * (1f - up);
                    Graphics.RenderMesh(look, crown, 0, Matrix4x4.TRS(d.At + Vector3.down * .04f, Quaternion.Euler(0f, d.Start * 97f % 360f, 0f), new Vector3(wide, Mathf.Max(.01f, high), wide)));
                }
                for (int k = 0; k < 2; k++)
                {
                    float s = t - .10f - .26f * k, r = .45f + 2.9f * s, low = (1f - k * .35f) * d.Hard * Mathf.Clamp01(s / .12f) * Mathf.Clamp01((reach - .15f - r) / .8f);
                    if (s > 0f && low > .01f) Graphics.RenderMesh(look, swell, 0, Matrix4x4.TRS(Vector3.Lerp(d.At, middle, Mathf.Clamp01(r / reach)), Quaternion.identity, new Vector3(r, low, r)));
                }
            }
        }

        static Mesh Make(List<Vector3> at, List<int> f)
        {
            var m = new Mesh { hideFlags = HideFlags.DontSave };
            m.SetVertices(at); m.SetTriangles(f, 0); m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }

        // `rows` of `sides` points each, closed round
        static List<int> Weave(int rows, int sides)
        {
            var f = new List<int>();
            for (int r = 0; r + 1 < rows; r++)
                for (int s = 0; s < sides; s++)
                {
                    int a = r * sides + s, b = r * sides + (s + 1) % sides;
                    f.AddRange(new[] { a, a + sides, b, b, a + sides, b + sides });
                }
            return f;
        }

        static Mesh Ball(int sides, int rings)
        {
            var at = new List<Vector3>();
            for (int r = 0; r <= rings; r++)
                for (int s = 0; s < sides; s++)
                {
                    float d = Mathf.PI * (1f - r / (float)rings), a = 2f * Mathf.PI * s / sides, w = Mathf.Max(.001f, Mathf.Sin(d));
                    at.Add(new Vector3(Mathf.Cos(a) * w, Mathf.Cos(d), Mathf.Sin(a) * w));
                }
            return Make(at, Weave(rings + 1, sides));
        }

        // The crown: thick at its foot, thin and in fingers at its top; outside, over the edge, inside.
        static Mesh Wall(float foot, float top, float high, int fingers)
        {
            int sides = fingers * 6;
            var at = new List<Vector3>();
            foreach (var (k, thick) in new[] { (0f, .16f), (.35f, .10f), (.72f, .06f), (1f, .012f), (1f, -.012f), (.72f, -.02f), (.35f, -.03f), (0f, -.05f) })
                for (int s = 0; s < sides; s++)
                {
                    float a = 2f * Mathf.PI * s / sides, finger = .72f + .28f * Mathf.Pow(.5f + .5f * Mathf.Cos(a * fingers), 1.6f) * (.75f + .25f * Mathf.Sin(a * 3f + 1f));
                    float r = Mathf.Lerp(foot, top, k * k) + thick;
                    at.Add(new Vector3(Mathf.Cos(a) * r, high * k * Mathf.Lerp(1f, finger, k), Mathf.Sin(a) * r));
                }
            return Make(at, Weave(8, sides));
        }

        // A low round swell on the gold's face, 1 m out, 9 cm high.
        static Mesh Wave()
        {
            var at = new List<Vector3>();
            foreach (var (r, y) in new[] { (1.13f, -.01f), (1.08f, .035f), (1.02f, .08f), (.97f, .09f), (.90f, .055f), (.82f, -.01f) })
                for (int s = 0; s < 40; s++)
                {
                    float a = 2f * Mathf.PI * s / 40f;
                    at.Add(new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r));
                }
            return Make(at, Weave(6, 40));
        }
    }
}
