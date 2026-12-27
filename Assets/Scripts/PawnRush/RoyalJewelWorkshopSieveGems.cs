using System;
using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Random = UnityEngine.Random;
using T = ChessFight.PawnRush.RoyalJewelWorkshopTimes;

namespace ChessFight.PawnRush
{
    // The stones on the swinging sieves, loose (R1123, 2026-12-25; the user: "흔들체 부분 디테일 살려서 실제 보석도 흔들리게 해줘").
    // They were one baked mesh a sieve that rode along stiff. Now that mesh (JW_SieveStones<n>, jw_a03.sieve_load) is taken apart
    // into its stones and each is a body of its own: the sieve's swing leaves them behind, they slide over the net, roll, knock
    // against each other and the rim, hop as the sieve jerks round at each end, jump when a pawn lands among them and are
    // pushed aside by one that walks. A sieve's net shivers with the jerk.
    //
    // A picture: the bodies live in a physics scene of their own (as CameraSolids' shells), so no pawn, ragdoll, claw or
    // bot meets or finds them, and nothing of them is sent: two PCs see their own stones on the same sieves, as with the
    // grindstones' water. They are worked out in the sieve's own frame - the net stands still there and the swing, taken from
    // the obstacle clock, comes in as a push - so a clock of any size or a jump of it cannot throw them.
    // Drawn as one skinned mesh a sieve (a bone a stone): two or three draws, not sixty, and one more for the shade each
    // throws on the net's wires (JewelContact.shader: no sun comes down there, and without it they seemed to float).
    public sealed partial class RoyalJewelWorkshopDressing
    {
        static readonly Action<RoyalJewelWorkshopDressing> LooseStones = d =>
        {
            if (JewelSieveGems.Enabled) d.gameObject.AddComponent<JewelSieveGems>().Set(d);
        };
    }

    [DefaultExecutionOrder(1050)]
    public sealed class JewelSieveGems : MonoBehaviour
    {
        // Off: the stones ride stiff, as they are modelled (a switch for comparing).
        public static bool Enabled = true;

        // For the sounds (RoyalJewelWorkshopSound, 12-26): somebody came down on a net (where, how hard 0 .. 1), left one,
        // kicked a stone - as this PC sees it.
        public static event Action<JewelSieveGems, Vector3, float> CameDown, Kicked;
        public static event Action<JewelSieveGems, Vector3> WentOff;
        const float KickRest = .34f, KickWalk = .9f, KickSpeed = .55f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { CameDown = Kicked = null; WentOff = null; }

        // The swing is slow (.45 m each side in 6 s, a twentieth of g): stones that felt only that would lie still on any net. They
        // feel Swing times it, over a net so slippery that it moves them. JerkFrom .. JerkTo: around each turn (seconds from
        // it) the sieve jerks, and the stones hop.
        public const float Swing = 3.4f, Slip = .085f, JerkFrom = -.12f, JerkTo = .5f, HopLow = .35f, HopHigh = 1.05f, HopOften = 5f;
        public const float Near = 34f, StepTime = .025f, NetY = -.045f, WallH = 3f, Rim = .24f;
        // How much more than it is they feel the sieve tip and be shoved under a pawn (SieveGive), at most GiveMost (m/s2).
        const float TipFelt = 3f, ShoveFelt = 1.4f, GiveMost = 3.2f;
        const float Apart = 12f;                       // the sieves in the stones' own scene
        const float PawnR = .36f, PawnH = 1.7f, LandReach = 1.7f, LandHop = 1.9f;
        const int Feet = 6, MostSteps = 3;

        sealed class Stone
        {
            public Transform bone;
            public Rigidbody body;
            public Vector3 home, was, at;
            public Quaternion wasTurn, turn;
            public float size, longer, narrower;     // the last two: half its length and width as it lies
            public Vector3 lies;                    // the way it is longest, flat
        }

        sealed class Tray
        {
            public Transform sieve, net;
            public SieveGive give;
            public Vector3 netAt, origin;
            public SkinnedMeshRenderer view;
            public Mesh shade;
            public Vector3[] shadeAt;
            public Color32[] shadeDark;
            public readonly List<Stone> stones = new List<Stone>();
            public int index;
        }

        sealed class Foot
        {
            public Rigidbody body;
            public ICharacterDriver who;
            public Tray tray;
            public Vector3 at;
            public float fell, walks;                // walks: how fast it goes over the net (m/s)
        }

        readonly List<Tray> trays = new List<Tray>();
        readonly Foot[] feet = new Foot[Feet];
        readonly List<ICharacterDriver> pawns = new List<ICharacterDriver>();
        readonly List<UnityEngine.Object> made = new List<UnityEngine.Object>();
        Scene scene;
        PhysicsScene physics;
        Transform frame;
        Camera eye;
        JewelSieveChains chains;
        PhysicsMaterial slippery;
        Material shadeLook;
        float owed, scanIn, kickFrom;

        // For the check (RoyalJewelWorkshopGemCheck).
        public int Trays => trays.Count;
        public int Stones { get { int n = 0; foreach (var t in trays) n += t.stones.Count; return n; } }
        public int Steps { get; private set; }
        public int Landings { get; private set; }
        public int Strays { get; private set; }
        public double StepMs { get; private set; }
        public Vector3 StoneAt(int tray, int stone) => trays[tray].stones[stone].bone.localPosition;
        public Quaternion StoneTurn(int tray, int stone) => trays[tray].stones[stone].bone.localRotation;
        public int StonesOn(int tray) => trays[tray].stones.Count;

        public void Set(RoyalJewelWorkshopDressing d)
        {
            frame = d.transform.Find(RoyalJewelWorkshopBuilder.FrameName) ?? d.transform;
            for (int k = 0; k < T.LineSieves[0]; k++)
                foreach (var sieve in d.FindAll("JW sieve 1-" + (k + 1)))
                {
                    var model = RoyalJewelWorkshopDressing.ModelOn(sieve, "JW_SieveStones" + (k + 1));
                    var source = model != null ? model.GetComponentInChildren<MeshFilter>(true) : null;
                    if (source == null || source.sharedMesh == null || !source.sharedMesh.isReadable) continue;
                    if (!scene.IsValid()) MakeScene();
                    TakeApart(sieve, k, source);
                }
            if (trays.Count == 0) { enabled = false; return; }
            for (int i = 0; i < Feet; i++) feet[i] = MakeFoot();
        }

        void MakeScene()
        {
            scene = SceneManager.CreateScene("Jewel sieve stones " + GetInstanceID(), new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            physics = scene.GetPhysicsScene();
            slippery = new PhysicsMaterial("jewel on net")
            {
                dynamicFriction = Slip, staticFriction = Slip * 1.4f, bounciness = .22f,
                frictionCombine = PhysicsMaterialCombine.Minimum, bounceCombine = PhysicsMaterialCombine.Maximum,
            };
            made.Add(slippery);
            var look = Resources.Load<Shader>("RoyalJewelWorkshopFx/Gems/JewelContact");
            if (look == null || !look.isSupported) return;
            shadeLook = new Material(look) { name = "JW stones' shade" };
            made.Add(shadeLook);
        }

        // DontSave: Object.FindObjectsByType passes over them (the bots' eyes watch every Rigidbody it finds). They go in OnDestroy.
        GameObject Thing(string name, Vector3 at)
        {
            var go = new GameObject(name) { hideFlags = HideFlags.DontSave };
            SceneManager.MoveGameObjectToScene(go, scene);
            go.transform.position = at;
            made.Add(go);
            return go;
        }

        // ------------------------------------------------------------------ a sieve's mesh taken apart

        void TakeApart(Transform sieve, int index, MeshFilter source)
        {
            var skin = JewelPieces.Skin(source, sieve, out var weights, out List<List<Vector3>> corners);
            made.Add(skin);

            var tray = new Tray { sieve = sieve, index = index, give = sieve.GetComponent<SwingingSieve>()?.Give, origin = new Vector3(trays.Count * Apart, 0f, 0f) };
            var holder = new GameObject("JW loose stones").transform;
            holder.SetParent(sieve, false);
            var bones = new Transform[corners.Count];
            var binds = new Matrix4x4[corners.Count];
            for (int k = 0; k < bones.Length; k++)
            {
                var list = corners[k];
                Vector3 low = list[0], high = list[0];
                foreach (var p in list) { low = Vector3.Min(low, p); high = Vector3.Max(high, p); }
                Vector3 middle = (low + high) * .5f, size = high - low;
                bones[k] = new GameObject("stone").transform;
                bones[k].SetParent(holder, false);
                bones[k].localPosition = middle;
                binds[k] = Matrix4x4.Translate(-middle);
                tray.stones.Add(MakeStone(tray, bones[k], list, middle, size));
            }

            skin.boneWeights = weights;
            skin.bindposes = binds;
            var stiff = source.GetComponent<MeshRenderer>();
            tray.view = holder.gameObject.AddComponent<SkinnedMeshRenderer>();
            tray.view.sharedMesh = skin;
            tray.view.bones = bones;
            tray.view.rootBone = holder;
            tray.view.quality = SkinQuality.Bone1;
            tray.view.updateWhenOffscreen = false;
            tray.view.localBounds = new Bounds(new Vector3(0f, .4f, 0f), new Vector3(T.SieveL, 1.4f, T.SieveW));
            tray.view.skinnedMotionVectors = false;
            tray.view.sharedMaterials = stiff.sharedMaterials;
            tray.view.shadowCastingMode = ShadowCastingMode.Off;
            tray.view.receiveShadows = true;
            stiff.enabled = false;          // (no far half hangs under it then: AttachLods passes over what is not drawn)
            tray.net = RoyalJewelWorkshopDressing.ModelOn(sieve, "JW_Sieve");
            if (tray.net != null) tray.netAt = tray.net.localPosition;

            // the net and four walls at the rim's inner edge (high: a hopping stone comes back)
            float x = T.SieveL * .5f - Rim, z = T.SieveW * .5f - Rim;
            Wall(tray, new Vector3(0f, NetY - .5f, 0f), new Vector3(T.SieveL + 2f, 1f, T.SieveW + 2f));
            foreach (float side in new[] { -1f, 1f })
            {
                Wall(tray, new Vector3(side * (x + .5f), WallH * .5f, 0f), new Vector3(1f, WallH + 1f, T.SieveW + 2f));
                Wall(tray, new Vector3(0f, WallH * .5f, side * (z + .5f)), new Vector3(T.SieveL + 2f, WallH + 1f, 1f));
            }
            if (shadeLook != null) MakeShade(tray, holder);
            trays.Add(tray);
        }

        void MakeShade(Tray tray, Transform holder)
        {
            int n = tray.stones.Count;
            tray.shadeAt = new Vector3[n * 4];
            tray.shadeDark = new Color32[n * 4];
            var uv = new Vector2[n * 4];
            var tris = new int[n * 6];
            for (int i = 0; i < n; i++)
            {
                uv[i * 4] = new Vector2(-1f, -1f); uv[i * 4 + 1] = new Vector2(-1f, 1f); uv[i * 4 + 2] = new Vector2(1f, 1f); uv[i * 4 + 3] = new Vector2(1f, -1f);
                int o = i * 6, q = i * 4;
                tris[o] = q; tris[o + 1] = q + 1; tris[o + 2] = q + 2; tris[o + 3] = q; tris[o + 4] = q + 2; tris[o + 5] = q + 3;
            }
            tray.shade = new Mesh { name = "JW stones' shade" };
            tray.shade.MarkDynamic();
            tray.shade.vertices = tray.shadeAt;
            tray.shade.uv = uv;
            tray.shade.colors32 = tray.shadeDark;
            tray.shade.triangles = tris;
            tray.shade.bounds = new Bounds(Vector3.zero, new Vector3(T.SieveL, .2f, T.SieveW));
            made.Add(tray.shade);
            var go = new GameObject("JW stones' shade");
            go.transform.SetParent(holder.parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = tray.shade;
            var draw = go.AddComponent<MeshRenderer>();
            draw.sharedMaterial = shadeLook;
            draw.shadowCastingMode = ShadowCastingMode.Off;
            draw.receiveShadows = false;
            Shade(tray);
        }

        // Under each stone a patch as long and wide as it lies now, wider and fainter the higher it hops.
        static void Shade(Tray tray)
        {
            for (int i = 0; i < tray.stones.Count; i++)
            {
                var s = tray.stones[i];
                Vector3 at = s.bone.localPosition, way = s.bone.localRotation * s.lies;
                way.y = 0f;
                float flat = Mathf.Min(1f, way.magnitude), up = Mathf.Max(0f, at.y - NetY - s.narrower);
                way = flat > .05f ? way / way.magnitude : Vector3.right;
                float wide = 1.18f + up * 1.2f;
                Vector3 a = way * (Mathf.Lerp(s.narrower, s.longer, flat) * wide), b = new Vector3(-way.z, 0f, way.x) * (s.narrower * wide);
                Vector3 mid = new Vector3(at.x, NetY + .006f, at.z);
                int q = i * 4;
                tray.shadeAt[q] = mid - a - b; tray.shadeAt[q + 1] = mid - a + b; tray.shadeAt[q + 2] = mid + a + b; tray.shadeAt[q + 3] = mid + a - b;
                var dark = new Color32(255, 255, 255, (byte)(205f * Mathf.Exp(-up * 5f)));
                tray.shadeDark[q] = tray.shadeDark[q + 1] = tray.shadeDark[q + 2] = tray.shadeDark[q + 3] = dark;
            }
            tray.shade.SetVertices(tray.shadeAt);
            tray.shade.SetColors(tray.shadeDark);
        }

        void Wall(Tray tray, Vector3 at, Vector3 size)
        {
            var box = Thing("jewel sieve wall", tray.origin + at).AddComponent<BoxCollider>();
            box.size = size;
            box.sharedMaterial = slippery;
        }

        Stone MakeStone(Tray tray, Transform bone, List<Vector3> corners, Vector3 middle, Vector3 size)
        {
            // the way it lies: the line through its corners, seen from above
            float xx = 0f, zz = 0f, xz = 0f;
            foreach (var p in corners)
            {
                float px = p.x - middle.x, pz = p.z - middle.z;
                xx += px * px; zz += pz * pz; xz += px * pz;
            }
            float turn = .5f * Mathf.Atan2(2f * xz, xx - zz);
            Vector3 lies = new Vector3(Mathf.Cos(turn), 0f, Mathf.Sin(turn)), across = new Vector3(-lies.z, 0f, lies.x);
            float longer = 0f, narrower = 0f;
            foreach (var p in corners)
            {
                longer = Mathf.Max(longer, Mathf.Abs(Vector3.Dot(p - middle, lies)));
                narrower = Mathf.Max(narrower, Mathf.Abs(Vector3.Dot(p - middle, across)));
            }
            var go = Thing("jewel stone", tray.origin + middle);
            Collider solid;
            if (corners.Count <= 24 && longer < narrower * 1.7f && longer < .16f)
            {
                // a lump or a bit: a box a little inside it, a third of a hull's work
                var box = go.AddComponent<BoxCollider>();
                box.size = new Vector3(size.x * .82f, size.y * .9f, size.z * .82f);
                solid = box;
            }
            else solid = Hull(go, corners, middle);
            solid.sharedMaterial = slippery;
            solid.contactOffset = .004f;
            var body = go.AddComponent<Rigidbody>();
            body.mass = Mathf.Clamp(size.x * size.y * size.z * 1400f, .4f, 12f);
            body.linearDamping = .12f;
            body.angularDamping = .5f;
            body.maxAngularVelocity = 14f;
            body.maxDepenetrationVelocity = 1.5f;
            body.solverIterations = 4;
            body.solverVelocityIterations = 1;
            body.useGravity = false;                 // its own below: the game's changes with the character's tuning
            return new Stone { bone = bone, body = body, home = middle, was = middle, at = middle, wasTurn = Quaternion.identity, turn = Quaternion.identity,
                               size = Mathf.Max(size.x, Mathf.Max(size.y, size.z)), lies = lies, longer = longer, narrower = narrower };
        }

        MeshCollider Hull(GameObject go, List<Vector3> corners, Vector3 middle)
        {
            var shape = new Mesh { name = "jewel stone" };
            var own = new Vector3[corners.Count];
            for (int i = 0; i < own.Length; i++) own[i] = corners[i] - middle;
            shape.vertices = own;
            // a convex hull needs only the corners, but a mesh without a triangle is not taken
            var tris = new int[(own.Length - 2) * 3];
            for (int i = 0; i < own.Length - 2; i++) { tris[i * 3] = 0; tris[i * 3 + 1] = i + 1; tris[i * 3 + 2] = i + 2; }
            shape.triangles = tris;
            made.Add(shape);
            var hull = go.AddComponent<MeshCollider>();
            hull.convex = true;
            hull.sharedMesh = shape;
            return hull;
        }

        Foot MakeFoot()
        {
            var go = Thing("jewel sieve foot", Vector3.down * 50f);
            var capsule = go.AddComponent<CapsuleCollider>();
            capsule.radius = PawnR;
            capsule.height = PawnH;
            capsule.center = Vector3.up * PawnH * .5f;
            capsule.sharedMaterial = slippery;
            var body = go.AddComponent<Rigidbody>();
            body.isKinematic = true;
            return new Foot { body = body };
        }

        void OnDestroy()
        {
            foreach (var o in made) if (o != null) Destroy(o);
            if (scene.IsValid() && scene.isLoaded) SceneManager.UnloadSceneAsync(scene);
        }

        // ------------------------------------------------------------------ running

        static readonly System.Diagnostics.Stopwatch watch = new System.Diagnostics.Stopwatch();

        void LateUpdate()
        {
            float dt = Mathf.Min(Time.deltaTime, .1f);
            if (dt <= 0f || !physics.IsValid() || !Seen()) { owed = 0f; return; }
            double now = ObstacleClock.Now;
            Pawns(dt);
            owed += dt;
            int steps = Mathf.Min(MostSteps, Mathf.FloorToInt(owed / StepTime));
            watch.Restart();
            for (int i = 0; i < steps; i++) Step(now - (steps - 1 - i) * StepTime);
            owed -= steps * StepTime;
            if (owed > StepTime) owed = 0f;
            if (steps > 0) StepMs = watch.Elapsed.TotalMilliseconds / steps;
            float part = owed / StepTime;
            foreach (var tray in trays)
            {
                foreach (var s in tray.stones)
                    s.bone.SetLocalPositionAndRotation(Vector3.LerpUnclamped(s.was, s.at, part), Quaternion.SlerpUnclamped(s.wasTurn, s.turn, part));
                if (tray.shade != null) Shade(tray);
                if (tray.net != null) tray.net.localPosition = tray.netAt + Vector3.up * Shiver(tray.index, now);
            }
        }

        bool Seen()
        {
            if (eye == null || !eye.isActiveAndEnabled) eye = Camera.main;
            if (eye == null) return false;
            Vector3 at = frame.InverseTransformPoint(eye.transform.position);
            Vector2 a = T.SieveAt(0, 0), b = T.SieveAt(0, T.LineSieves[0] - 1);
            Vector3 near = new Vector3(Mathf.Clamp(at.x, Mathf.Min(a.x, b.x), Mathf.Max(a.x, b.x)), 0f, a.y);
            if ((at - near).sqrMagnitude > Near * Near) return false;
            foreach (var tray in trays) if (tray.view.isVisible) return true;
            return false;
        }

        // Seconds since (or, under 0, until) the turn nearest behind or just ahead: sieves turn every half round, all together.
        public static float SinceTurn(double now)
        {
            double half = T.SieveT * .5, u = (now - T.SieveT * .25 - JerkFrom) / half;
            return (float)((u - Math.Floor(u)) * half) + JerkFrom;
        }

        // The net's own shiver as its sieve jerks round (a centimetre, dying away): only the model, its floor stays.
        static float Shiver(int index, double now)
        {
            float t = SinceTurn(now);
            return t < 0f || t > .7f ? 0f : .011f * Mathf.Exp(-t * 6f) * Mathf.Sin(t * 62f + index);
        }

        void Step(double now)
        {
            float since = SinceTurn(now), w = Mathf.PI * 2f / T.SieveT;
            bool jerks = since >= JerkFrom && since <= JerkTo;
            Vector2 way = T.LineDir[0];
            foreach (var tray in trays)
            {
                // the sieve's speed changes by -w2 x its swing: seen from the net, the stones are pushed the other way
                float push = Swing * w * w * T.SieveShift(tray.index, now);
                Vector3 pull = new Vector3(way.x * push, -9.81f, way.y * push);
                if (tray.give != null && !tray.give.Still)
                {
                    // tipped, the net's down is not its middle's: they slide to the low side; shoved, they are left behind
                    Vector3 down = Quaternion.Inverse(tray.give.Swing * tray.give.Tilt) * Vector3.down * 9.81f, shoved = tray.give.Speeding;
                    var give = new Vector3(down.x * TipFelt - shoved.x * ShoveFelt, 0f, down.z * TipFelt - shoved.z * ShoveFelt);
                    pull += Vector3.ClampMagnitude(give, GiveMost) - Vector3.up * Mathf.Clamp(shoved.y, -7f, 7f);
                }
                foreach (var s in tray.stones)
                {
                    s.body.AddForce(pull, ForceMode.Acceleration);
                    if (!jerks || s.at.y > .25f || Random.value > HopOften * StepTime) continue;
                    float hop = Random.Range(HopLow, HopHigh) * (s.size < .16f ? 1.15f : s.size > .3f ? .7f : 1f);
                    Vector2 aside = Random.insideUnitCircle * .3f;
                    s.body.AddForce(new Vector3(aside.x, hop, aside.y), ForceMode.VelocityChange);
                    s.body.AddTorque(Random.insideUnitSphere * 5f, ForceMode.VelocityChange);
                }
            }
            foreach (var f in feet)
                if (f.tray != null) f.body.MovePosition(f.tray.origin + f.at);
            physics.Simulate(StepTime);
            Steps++;
            if (Kicked != null && Time.time >= kickFrom) Kicks();
            foreach (var tray in trays)
                foreach (var s in tray.stones)
                {
                    s.was = s.at;
                    s.wasTurn = s.turn;
                    s.at = s.body.position - tray.origin;
                    s.turn = s.body.rotation;
                    if (s.at.y > -.3f && s.at.y < WallH && Mathf.Abs(s.at.x) < T.SieveL * .5f && Mathf.Abs(s.at.z) < T.SieveW * .5f) continue;
                    // squeezed out between a pawn and the rim: back where it was modelled, from a little above
                    Strays++;
                    s.at = s.was = s.home + Vector3.up * .3f;
                    s.body.position = tray.origin + s.at;
                    s.body.linearVelocity = s.body.angularVelocity = Vector3.zero;
                }
        }

        // A stone sent off by a foot that walks into it: heard at most three a second.
        void Kicks()
        {
            foreach (var f in feet)
            {
                if (f.tray == null || f.walks < KickWalk || f.at.y > .3f) continue;
                foreach (var s in f.tray.stones)
                {
                    Vector3 at = s.body.position - f.tray.origin, off = at - f.at, v = s.body.linearVelocity;
                    off.y = v.y = 0f;
                    float reach = PawnR + s.longer + .06f;
                    if (off.sqrMagnitude > reach * reach || v.sqrMagnitude < KickSpeed * KickSpeed || Vector3.Dot(v, off) <= 0f) continue;
                    kickFrom = Time.time + KickRest;
                    Kicked?.Invoke(this, f.tray.sieve.TransformPoint(at), Mathf.InverseLerp(KickSpeed, 3f, v.magnitude));
                    return;
                }
            }
        }

        // ------------------------------------------------------------------ the pawns on them

        void Pawns(float dt)
        {
            scanIn -= dt;
            if (scanIn <= 0f)
            {
                scanIn = .1f;
                pawns.Clear();
                Vector2 a = T.SieveAt(0, 0), b = T.SieveAt(0, T.LineSieves[0] - 1), mid = (a + b) * .5f;
                pawns.AddRange(WorkshopReach.Drivers(frame.TransformPoint(new Vector3(mid.x, 1.4f, mid.y)),
                                                     new Vector3(Mathf.Abs(a.x - b.x) * .5f + 2.4f, 2f, T.SieveW * .5f + .4f), frame.rotation));
            }
            foreach (var f in feet)
                if (f.tray != null && (f.who == null || f.who is UnityEngine.Object o && o == null || !pawns.Contains(f.who))) Lift(f);
            foreach (var who in pawns)
            {
                if (who is UnityEngine.Object o && o == null || who.FollowTarget == null) continue;
                Foot mine = null, idle = null;
                foreach (var f in feet)
                {
                    if (f.tray != null && ReferenceEquals(f.who, who)) mine = f;
                    else if (f.tray == null && idle == null) idle = f;
                }
                Tray on = null;
                Vector3 at = default;
                foreach (var tray in trays)
                {
                    Vector3 p = tray.sieve.InverseTransformPoint(who.FollowTarget.position) + Vector3.down * T.PawnHips;
                    if (Mathf.Abs(p.x) > T.SieveL * .5f + .2f || Mathf.Abs(p.z) > T.SieveW * .5f + .2f || p.y < -.4f || p.y > 2.2f) continue;
                    on = tray;
                    at = p;
                    break;
                }
                if (on == null) { if (mine != null) Lift(mine); continue; }
                at.y = Mathf.Max(at.y, NetY + .01f);
                if (mine == null)
                {
                    if (idle == null) continue;
                    mine = idle;
                    mine.who = who;
                    mine.tray = on;
                    mine.fell = 0f;
                    mine.body.position = on.origin + at;
                }
                else if (mine.tray != on)
                {
                    WentOff?.Invoke(this, mine.tray.sieve.TransformPoint(mine.at));
                    mine.tray = on;
                    mine.body.position = on.origin + at;
                    mine.fell = 0f;
                }
                else
                {
                    float vy = (at.y - mine.at.y) / dt;
                    mine.fell = Mathf.Min(mine.fell * Mathf.Exp(-dt * 8f), vy);
                    mine.walks = new Vector2(at.x - mine.at.x, at.z - mine.at.z).magnitude / dt;
                    if (at.y < .16f && mine.fell < -1.6f) { Land(mine, at); mine.fell = 0f; }
                }
                mine.at = at;
            }
        }

        void Lift(Foot f)
        {
            WentOff?.Invoke(this, f.tray.sieve.TransformPoint(f.at));
            f.walks = 0f;
            f.tray = null;
            f.who = null;
            f.body.position = Vector3.down * 50f;
        }

        // Somebody comes down on the net: the stones round them jump, the nearer the higher.
        void Land(Foot f, Vector3 at)
        {
            Landings++;
            float hard = Mathf.InverseLerp(-1.2f, -5f, f.fell);
            if (chains == null) chains = GetComponent<JewelSieveChains>();
            if (chains != null) chains.Landed(f.tray.index, Mathf.Lerp(.45f, 1f, hard));
            CameDown?.Invoke(this, f.tray.sieve.TransformPoint(at), hard);
            foreach (var s in f.tray.stones)
            {
                Vector3 away = s.at - at;
                away.y = 0f;
                float far = away.magnitude;
                if (far > LandReach) continue;
                float share = (1f - far / LandReach) * Mathf.Lerp(.5f, 1f, hard);
                s.body.AddForce(away / Mathf.Max(.1f, far) * share * .8f + Vector3.up * LandHop * share * Random.Range(.7f, 1.15f), ForceMode.VelocityChange);
                s.body.AddTorque(Random.insideUnitSphere * 9f * share, ForceMode.VelocityChange);
            }
        }
    }
}
