using System;
using System.Collections.Generic;
using ChessFight.Game;
using ChessFight.Gameplay;
using UnityEngine;
using Random = UnityEngine.Random;

namespace ChessFight.PawnRush
{
    // pg-top's staging (2026-12-13, the user: "마지막 구간 잘못들어가면 찢어지는 연출이라던가 그런 표현을 자연스럽게"):
    // pictures only, after PortraitRooms' and Louvers' own state - no judging, no time, no collider, no online byte of its
    // own. PortraitRooms' opened / torn bits come to every PC the same, so every PC sees the same moment; one that joins
    // with a portrait already torn or opened sees it as it is, without the moment.
    //   ⑦ a chute's canvas: the runner's push bellies it in, then it tears - shreds of the painting and linen fibres burst
    //     into the box and fall down the chute, the torn edges flap and settle, dust shakes off the frame's head; the box's
    //     floor drops on its front hinge (hanging, not gone) and dust comes up from the servants' way below.
    //   ⑦ the hidden door: the portrait swings in on its hinge as the runner pushes, the leaf behind swings on into the
    //     next room over a second, the light through it grows.
    //   G6: the servant (rigged) winds the crank while the louvers turn (their clock); dust sifts off a turning slat.
    public sealed partial class PortraitGalleryDressing
    {
        static readonly Action<PortraitGalleryDressing> AfterFxTop = d =>
        {
            var rooms = d.GetComponentInChildren<PortraitRooms>(true);
            if (rooms != null) rooms.gameObject.AddComponent<PortraitRoomsFx>().Set(d, rooms);
            var louvers = d.GetComponentInChildren<Louvers>(true);
            if (louvers != null) louvers.gameObject.AddComponent<LouversFx>().Set(d);
            // the servant at the crank (pg-floor's rig, pg_rig.py -- servant --clips pg_g6_clips:crank_clips): winds while
            // the louvers turn, by their clock, stands easy between
            if (!Servants)
                HideServants(d, "PG servant at the louvers' crank");   // R1083 12-16: the servant is not shown (Motion.cs)
            else if (RiggedPeople)
                foreach (var host in d.FindAll("PG servant at the louvers' crank"))
                    if (Rig(d, host, "pg_g6_crank_servant") is PortraitGalleryPerson p)
                        p.Drive = t => LouversFx.Turning(t) ? PortraitGalleryPerson.Loop("crank", t) : PortraitGalleryPerson.Loop("idle", t, 2.1);
        };
    }

    // Small shared bits: soft dot / puff textures and a pre-made particle system that only Emit()s.
    static class GalleryFx
    {
        static Texture2D dot;

        public static ParticleSystem Particles(Transform parent, string name, Texture2D texture, Color tint, int max, float gravity)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startSpeed = 0f;
            main.maxParticles = max;
            main.gravityModifier = gravity;
            var emission = ps.emission;
            emission.rateOverTime = 0f;
            var shape = ps.shape;
            shape.enabled = false;
            var r = go.GetComponent<ParticleSystemRenderer>();
            var shader = Shader.Find(LitMaterials.ParticlesUnlitName);
            if (shader != null && texture != null)
            {
                var m = new Material(shader) { mainTexture = texture, color = tint, name = name };
                LitMaterials.MakeTransparent(m, false);
                r.sharedMaterial = m;
            }
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            ps.Play();
            return ps;
        }

        public static void Fade(ParticleSystem ps, float peak, float end)
        {
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(peak, .08f), new GradientAlphaKey(end, 1f) });
            col.color = g;
        }

        public static Texture2D Dot => dot != null ? dot : dot = Draw(32, (x, y) => Mathf.Pow(Mathf.Clamp01(1f - Mathf.Sqrt(x * x + y * y)), 1.6f));


        static Texture2D Draw(int n, Func<float, float, float> mask)
        {
            var texture = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "Gallery fx" };
            var pixels = new Color32[n * n];
            for (int j = 0; j < n; j++)
                for (int i = 0; i < n; i++)
                    pixels[j * n + i] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(mask((i + .5f) / n * 2f - 1f, (j + .5f) / n * 2f - 1f)) * 255f));
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }

        public static float EaseOutBack(float t, float over = 1.2f)
        {
            t = Mathf.Clamp01(t) - 1f;
            return 1f + t * t * ((over + 1f) * t + over);
        }

        // A world pose kept, so a part can be turned about an edge each frame from where it hung.
        public struct Pose
        {
            public Vector3 position;
            public Quaternion rotation;
            public static Pose Of(Transform t) => new Pose { position = t.position, rotation = t.rotation };
            public void Put(Transform t, Vector3 pivot, Vector3 axis, float angle)
            {
                var q = Quaternion.AngleAxis(angle, axis);
                t.SetPositionAndRotation(pivot + q * (position - pivot), q * rotation);
            }
        }
    }

    // ⑦ The portrait rooms' moments. k = 2 p + d as in PortraitRooms; the builder's objects are found by name in the
    // order it made them (the same order the Hangs use).
    public sealed class PortraitRoomsFx : MonoBehaviour
    {
        const float Belly = .24f;             // s the canvas bellies in before it gives
        const float Flap = 1.6f;              // s the torn edges flap
        const float FloorDrop = .55f;         // s the box's floor takes to swing down
        const float FloorOpen = 78f;          // degrees it hangs at
        const float CanvasSwing = .28f;       // s the door's portrait swings in (then the leaf behind carries on)
        const float LeafSwing = 1.1f;         // s the leaf takes to its -100
        const float LeafOpen = -100f;         // the builder's open angle

        PortraitRooms rooms;
        int count;
        Transform[] canvas, torn, leaf, light, floor;
        Transform[] tornModel, floorModel;
        GalleryFx.Pose[] canvasPose, tornPose, floorPose;
        Vector3[] lightScale;
        bool[] wasTorn, wasOpen, known;
        float[] since;                         // Time.time the moment began, or -1
        ParticleSystem[] shreds;               // per chute: bits of its own painting
        Transform[][] frames;                  // the gilt frame round each portrait: the partition model's own pieces
        GalleryFx.Pose[][] framePose;
        const float FrameShake = .8f;          // s the frame rattles after a tear (a door: lighter)
        ParticleSystem fibres;

        public void Set(PortraitGalleryDressing d, PortraitRooms r)
        {
            rooms = r;
            count = r.Count;
            int n = 2 * count;
            canvas = Pick(d, "PG portrait canvas", n, 1);
            torn = Pick(d, "PG torn canvas", n, 1);
            leaf = Pick(d, "PG hidden door leaf", n, 2);
            light = Pick(d, "PG door light", n, 1);
            floor = Pick(d, "PG portrait box floor", n, 1);
            tornModel = new Transform[n];
            floorModel = new Transform[n];
            canvasPose = new GalleryFx.Pose[n];
            tornPose = new GalleryFx.Pose[n];
            floorPose = new GalleryFx.Pose[n];
            lightScale = new Vector3[n];
            shreds = new ParticleSystem[n];
            frames = new Transform[n][];
            framePose = new GalleryFx.Pose[n][];
            for (int k = 0; k < n; k++)
            {
                if (canvas[k] != null) canvasPose[k] = GalleryFx.Pose.Of(canvas[k]);
                if (torn[k] != null)
                {
                    tornModel[k] = PortraitGalleryDressing.ModelOn(torn[k], "pg_g7_torn_" + k);
                    if (tornModel[k] != null) tornPose[k] = GalleryFx.Pose.Of(tornModel[k]);
                }
                if (floor[k] != null)
                {
                    floorModel[k] = PortraitGalleryDressing.ModelOn(floor[k], "pg_g7_box_floor");
                    if (floorModel[k] != null) floorPose[k] = GalleryFx.Pose.Of(floorModel[k]);
                    // the dressed floor follows our hinge from now on, not the collider's on / off
                    var follow = floor[k].GetComponent<PortraitGalleryBoxFloorModel>();
                    if (follow != null && floorModel[k] != null) Destroy(follow);
                }
                if (light[k] != null) lightScale[k] = light[k].localScale;
                shreds[k] = Shreds(k);
                frames[k] = FramePieces(d, k);
                framePose[k] = new GalleryFx.Pose[frames[k].Length];
                for (int i = 0; i < frames[k].Length; i++) framePose[k][i] = GalleryFx.Pose.Of(frames[k][i]);
            }
            fibres = GalleryFx.Particles(transform, "PG tear fibres", GalleryFx.Dot, new Color(.93f, .88f, .76f, 1f), 160, .55f);
            GalleryFx.Fade(fibres, 1f, .5f);
            wasTorn = new bool[count];
            wasOpen = new bool[count];
            known = new bool[count];
            since = new float[n];
            for (int k = 0; k < n; k++) since[k] = -1f;
        }

        static Transform[] Pick(PortraitGalleryDressing d, string name, int n, int stride)
        {
            var all = d.FindAll(name);
            var list = new Transform[n];
            for (int k = 0; k < n; k++) list[k] = k * stride < all.Count ? all[k * stride] : null;
            return list;
        }

        // The gilt frame round portrait k: the pieces of pg_g7_partition_<p+1> named "... frame <d>" (pg_g7_rooms.
        // face_dressing), and their far halves (LOD1) under them move with them. Pictures only: the partition's
        // colliders are the builder's.
        static Transform[] FramePieces(PortraitGalleryDressing d, int k)
        {
            int p = k / 2, side = k % 2;
            var model = PortraitGalleryDressing.ModelOn(d.transform, "pg_g7_partition_" + (p + 1));
            var list = new List<Transform>();
            if (model == null) return list.ToArray();
            string prefix = "pg_g7_partition_" + (p + 1) + " frame " + side;
            foreach (var t in model.GetComponentsInChildren<Transform>(true))
                if (t.name.StartsWith(prefix, StringComparison.Ordinal) && (t.parent == null || !t.parent.name.StartsWith(prefix, StringComparison.Ordinal)))
                    list.Add(t);
            return list.ToArray();
        }

        void PoseFrame(int k, float age, float strength)
        {
            if (frames[k] == null || frames[k].Length == 0) return;
            int p = k / 2, d = k % 2;
            float x = PortraitGalleryTimes.DoorX(p, d), z = PortraitGalleryTimes.PartitionZ[p];
            float a = 0f, b = 0f;
            if (age >= 0f && age < FrameShake)
            {
                float fall = Mathf.Exp(-age * 5.5f) * strength;
                a = 1.1f * fall * Mathf.Sin(age * 31f);              // a rattle in its own plane
                b = .6f * fall * Mathf.Sin(age * 23f + 1.1f);        // and a nod in and out at its head
            }
            var pivot = Local(new Vector3(x, Floor, z));
            var q = Quaternion.AngleAxis(a, Axis(Vector3.forward)) * Quaternion.AngleAxis(b, Axis(Vector3.right));
            for (int i = 0; i < frames[k].Length; i++)
                frames[k][i].SetPositionAndRotation(pivot + q * (framePose[k][i].position - pivot), q * framePose[k][i].rotation);
        }

        // Shreds of chute k's own painting: small two-sided triangles whose UVs fall inside the canvas model's own patch
        // of the atlas, in its own material, tumbling.
        ParticleSystem Shreds(int k)
        {
            if (canvas[k] == null) return null;
            var model = PortraitGalleryDressing.ModelOn(canvas[k], "pg_g7_canvas_" + k);
            var mr = model != null ? model.GetComponentInChildren<MeshRenderer>(true) : null;
            var mf = mr != null ? mr.GetComponent<MeshFilter>() : null;
            if (mr == null || mf == null || mf.sharedMesh == null) return null;
            Rect uv = UvBounds(mf.sharedMesh);
            var ps = GalleryFx.Particles(transform, "PG tear shreds " + k, null, Color.white, 24, 1f);
            var r = ps.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Mesh;
            r.mesh = ShredMesh(uv, k);
            r.sharedMaterial = mr.sharedMaterial;
            r.alignment = ParticleSystemRenderSpace.World;
            var main = ps.main;
            main.startRotation3D = true;
            var spin = ps.rotationOverLifetime;
            spin.enabled = true;
            spin.separateAxes = true;
            spin.x = new ParticleSystem.MinMaxCurve(-6f, 6f);
            spin.y = new ParticleSystem.MinMaxCurve(-4f, 4f);
            spin.z = new ParticleSystem.MinMaxCurve(-6f, 6f);
            var drag = ps.limitVelocityOverLifetime;
            drag.enabled = true;
            drag.limit = 3.2f;
            drag.dampen = .08f;
            // they flutter as they fall (paper on the air), land on the servants' way's boards and slide a little to a stop
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = .9f;
            noise.frequency = .8f;
            noise.scrollSpeed = .4f;
            noise.quality = ParticleSystemNoiseQuality.Low;
            var hit = ps.collision;
            hit.enabled = true;
            hit.type = ParticleSystemCollisionType.World;
            hit.mode = ParticleSystemCollisionMode.Collision3D;
            hit.quality = ParticleSystemCollisionQuality.Low;
            hit.dampen = new ParticleSystem.MinMaxCurve(.55f, .8f);
            hit.bounce = new ParticleSystem.MinMaxCurve(0f, .08f);
            hit.radiusScale = .25f;
            hit.maxCollisionShapes = 32;
            var shrink = ps.sizeOverLifetime;
            shrink.enabled = true;
            shrink.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(.9f, 1f), new Keyframe(1f, 0f)));
            return ps;
        }

        static Rect UvBounds(Mesh mesh)
        {
            var uvs = mesh.uv;
            if (uvs == null || uvs.Length == 0) return new Rect(0f, 0f, 1f, 1f);
            Vector2 lo = uvs[0], hi = uvs[0];
            foreach (var u in uvs) { lo = Vector2.Min(lo, u); hi = Vector2.Max(hi, u); }
            return Rect.MinMaxRect(lo.x, lo.y, hi.x, hi.y);
        }

        // A ragged triangle 1 unit across (the particle's size scales it), facing both ways, its UVs a small patch of the
        // painting.
        static Mesh ShredMesh(Rect uv, int seed)
        {
            var rnd = new System.Random(1068 + seed);
            var v = new Vector3[] { new Vector3(-.5f, -.35f, 0f), new Vector3(.5f, -.25f, 0f), new Vector3(-.05f, .55f, 0f), new Vector3(.22f, .1f, 0f) };
            float px = (float)rnd.NextDouble() * .3f + .25f, py = (float)rnd.NextDouble() * .3f + .2f, w = .22f;   // the figure, not the sky
            var u = new Vector2[v.Length];
            for (int i = 0; i < v.Length; i++)
                u[i] = new Vector2(uv.xMin + uv.width * (px + (v[i].x + .5f) * w), uv.yMin + uv.height * (py + (v[i].y + .5f) * w));
            var mesh = new Mesh { name = "PG tear shred" };
            mesh.vertices = v;
            mesh.uv = u;
            mesh.triangles = new[] { 0, 2, 3, 0, 3, 1, 3, 2, 0, 1, 3, 0 };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        void LateUpdate()
        {
            if (rooms == null || wasTorn == null) return;
            float now = Time.time;
            for (int p = 0; p < count; p++)
            {
                bool t = rooms.Torn(p), o = rooms.Opened(p);
                int dDoor = rooms.Door(p), kDoor = 2 * p + dDoor, kChute = 2 * p + (1 - dDoor);
                if (!known[p])
                {
                    known[p] = true;
                    wasTorn[p] = t;
                    wasOpen[p] = o;
                    since[kChute] = since[kDoor] = -1f;
                }
                if (t && !wasTorn[p]) { since[kChute] = now; Tear(kChute); }
                if (o && !wasOpen[p]) since[kDoor] = now;
                if (!t && wasTorn[p]) since[kChute] = -1f;      // a new round: all whole again
                if (!o && wasOpen[p]) since[kDoor] = -1f;
                wasTorn[p] = t;
                wasOpen[p] = o;
                PoseChute(kChute, t, now);
                PoseDoor(kDoor, o, now);
                PoseFloor(kDoor, false, now);
            }
        }

        // the pivots: the canvas' hinge side (the leaf's own hinge, x - DoorW/2) and the box floor's front edge, in world
        Vector3 Local(Vector3 v) => transform.TransformPoint(v);
        Vector3 Axis(Vector3 v) => transform.TransformDirection(v);

        void PoseChute(int k, bool isTorn, float now)
        {
            int p = k / 2, d = k % 2;
            float x = PortraitGalleryTimes.DoorX(p, d), z = PortraitGalleryTimes.PartitionZ[p], y0 = Floor;
            float age = since[k] < 0f ? 1e6f : now - since[k];
            // the belly: the whole canvas shown again for a moment, pushed in and drawn tight
            bool belly = isTorn && age < Belly;
            if (canvas[k] != null)
            {
                if (belly && !canvas[k].gameObject.activeSelf) canvas[k].gameObject.SetActive(true);
                if (!belly && isTorn && canvas[k].gameObject.activeSelf) canvas[k].gameObject.SetActive(false);
                if (belly)
                {
                    float s = Mathf.Sin(age / Belly * Mathf.PI * .5f);
                    canvas[k].SetPositionAndRotation(canvasPose[k].position + Axis(Vector3.forward) * (.12f * s), canvasPose[k].rotation);
                }
                else canvas[k].SetPositionAndRotation(canvasPose[k].position, canvasPose[k].rotation);
            }
            if (torn[k] != null && isTorn && torn[k].gameObject.activeSelf == belly) torn[k].gameObject.SetActive(!belly);
            // the torn edges: flung into the box, then a damped flap about the hole's middle
            if (tornModel[k] != null)
            {
                float a = 0f;
                if (isTorn && age >= Belly && age < Belly + Flap)
                {
                    float f = age - Belly;
                    a = 9f * Mathf.Exp(-f * 3.2f) * Mathf.Cos(f * 17f);   // (a turn only: the model's origin is the section's, a scale would move it)
                }
                var pivot = Local(new Vector3(x, y0 + PortraitGalleryTimes.DoorTall * .5f, z + .06f));
                tornPose[k].Put(tornModel[k], pivot, Axis(Vector3.right), a);
            }
            PoseFloor(k, isTorn, now);
            PoseFrame(k, isTorn ? age : -1f, 1f);
        }

        float Floor => PortraitGalleryBuilder.SkyY;

        void PoseFloor(int k, bool dropped, float now)
        {
            if (floorModel[k] == null) return;
            int p = k / 2, d = k % 2;
            float x = PortraitGalleryTimes.DoorX(p, d), z = PortraitGalleryTimes.PartitionZ[p];
            float age = since[k] < 0f ? 1e6f : now - since[k] - Belly;
            float angle = 0f;
            if (dropped) angle = age < 0f ? 0f : FloorOpen * GalleryFx.EaseOutBack(age / FloorDrop, 2.2f);
            var pivot = Local(new Vector3(x, Floor, z));
            floorPose[k].Put(floorModel[k], pivot, Axis(Vector3.right), angle);
            if (!floorModel[k].gameObject.activeSelf) floorModel[k].gameObject.SetActive(true);
        }

        void PoseDoor(int k, bool isOpen, float now)
        {
            int p = k / 2, d = k % 2;
            float x = PortraitGalleryTimes.DoorX(p, d), z = PortraitGalleryTimes.PartitionZ[p];
            float age = since[k] < 0f ? 1e6f : now - since[k];
            // the portrait swings in on the hinge side for a moment, as one with the leaf behind
            bool swing = isOpen && age < CanvasSwing;
            if (canvas[k] != null)
            {
                if (swing && !canvas[k].gameObject.activeSelf) canvas[k].gameObject.SetActive(true);
                if (!swing && isOpen && canvas[k].gameObject.activeSelf) canvas[k].gameObject.SetActive(false);
                float a = swing ? -24f * Mathf.SmoothStep(0f, 1f, age / CanvasSwing) : 0f;
                var pivot = Local(new Vector3(x - PortraitGalleryTimes.DoorW * .5f, Floor, z));
                canvasPose[k].Put(canvas[k], pivot, Axis(Vector3.up), a);
            }
            PoseFrame(k, isOpen ? age - CanvasSwing * .5f : -1f, .35f);
            if (leaf[k] != null && isOpen)
            {
                float t = Mathf.Clamp01(age / LeafSwing);
                leaf[k].localRotation = Quaternion.Euler(0f, LeafOpen * GalleryFx.EaseOutBack(t, .9f), 0f);
            }
            if (light[k] != null && isOpen)
            {
                float g = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(age / LeafSwing));
                light[k].localScale = new Vector3(lightScale[k].x * Mathf.Max(.02f, g), lightScale[k].y, lightScale[k].z);
            }
        }

        void Tear(int k)
        {
            int p = k / 2, d = k % 2;
            float x = PortraitGalleryTimes.DoorX(p, d), z = PortraitGalleryTimes.PartitionZ[p], y0 = Floor;
            float W = PortraitGalleryTimes.DoorW, H = PortraitGalleryTimes.DoorTall;
            Vector3 fwd = Axis(Vector3.forward), up = Axis(Vector3.up), side = Axis(Vector3.right);
            var e = new ParticleSystem.EmitParams();
            // shreds of the painting: off the hole's edge, into the box and down the chute
            if (shreds[k] != null)
                for (int i = 0; i < 20; i++)
                {
                    float a = Random.Range(0f, Mathf.PI * 2f);
                    var at = new Vector3(x + Mathf.Cos(a) * W * .3f, y0 + H * .45f + Mathf.Sin(a) * H * .35f, z + .1f);
                    e.position = Local(at);
                    e.velocity = fwd * Random.Range(1.2f, 3.2f) + up * Random.Range(-.2f, 1.6f) + side * (Mathf.Cos(a) * Random.Range(.3f, 1.2f));
                    e.startLifetime = Random.Range(3.2f, 4.2f);   // the fall (3.5 m), then a moment lying on the boards
                    e.startSize = Random.Range(.2f, .42f);
                    e.rotation3D = new Vector3(Random.Range(0f, 360f), Random.Range(0f, 360f), Random.Range(0f, 360f));
                    e.startColor = Color.white;
                    shreds[k].Emit(e, 1);
                }
            e.rotation3D = Vector3.zero;
            e.rotation = 0f;
            // linen fibres from the torn edge
            for (int i = 0; i < 16; i++)
            {
                float a = Random.Range(0f, Mathf.PI * 2f);
                e.position = Local(new Vector3(x + Mathf.Cos(a) * W * .32f, y0 + H * .45f + Mathf.Sin(a) * H * .38f, z + .08f));
                e.velocity = fwd * Random.Range(.4f, 2f) + up * Random.Range(0f, 1f) + side * Random.Range(-.8f, .8f);
                e.startLifetime = Random.Range(.7f, 1.3f);
                e.startSize = Random.Range(.015f, .035f);
                fibres.Emit(e, 1);
            }
            // dust (the gallery's one dust, PortraitGalleryDust - faint, its own overall Scale): a little shaken off the
            // frame's head, a little up off the servants' way's boards below
            PortraitGalleryDust.Puff(Local(new Vector3(x, y0 + H + .12f, z - .05f)), (-fwd * .25f - up * .15f), 3, .3f);
            PortraitGalleryDust.Floor(Local(new Vector3(x, y0 - PortraitGalleryTimes.ChuteDrop, z + .5f)), W * .45f, 4, .45f);
        }
    }

    // G6: the crank's iron turns while the slats turn (the louvers' own clock), and dust sifts off a turning slat's edge.
    public sealed class LouversFx : MonoBehaviour
    {
        public static bool TurnCrankModel = false;
        Transform crank;
        GalleryFx.Pose crankPose;
        Vector3 crankPivot, crankAxis;
        float turned;
        float[] last;
        Transform[] slats;

        public void Set(PortraitGalleryDressing d)
        {
            var host = d.FindAll("PG louver crank");
            if (host.Count > 0)
            {
                // the crank's FBX is one mesh, its stand and gearbox with the wheel: turning it turns the stand too, so it
                // stays still until the wheel comes as a part of its own (crank stays null)
                crank = TurnCrankModel ? PortraitGalleryDressing.ModelOn(d.transform, "pg_g6_louver_crank") : null;
                crankPivot = host[0].position;
                crankAxis = host[0].parent != null ? host[0].parent.TransformDirection(Vector3.right) : Vector3.right;
                if (crank != null) crankPose = GalleryFx.Pose.Of(crank);
            }
            int n = PortraitGalleryTimes.SlatCount;
            slats = new Transform[n];
            for (int i = 0; i < n; i++)
            {
                var found = d.FindAll("PG louver " + (i + 1));
                slats[i] = found.Count > 0 ? found[0] : null;
            }
            last = new float[n];
            for (int i = 0; i < n; i++) last[i] = Slat(i);
        }

        static float Slat(int i) => PortraitGalleryTimes.Slat(i, ObstacleClock.Now);

        // Is any slat turning at obstacle time t (the same on every PC)?
        public static bool Turning(double t)
        {
            for (int i = 0; i < PortraitGalleryTimes.SlatCount; i++)
                if (Mathf.Abs(PortraitGalleryTimes.Slat(i, t) - PortraitGalleryTimes.Slat(i, t - .08)) > 1e-4f) return true;
            return false;
        }

        void LateUpdate()
        {
            if (last == null) return;
            float moved = 0f;
            for (int i = 0; i < last.Length; i++)
            {
                float s = Slat(i), ds = Mathf.Abs(s - last[i]);
                last[i] = s;
                moved += ds;
                // a little dust off the slat's edge while it turns (a few puffs a turn, not a stream)
                // (a mote's chance is PortraitGalleryDust.Scale times this)
                if (ds > 0f && slats[i] != null && Random.value < ds * 3f)
                    PortraitGalleryDust.Mote(slats[i].position + slats[i].right * Random.Range(-1.8f, 1.8f) + Vector3.down * .1f,
                                             Vector3.down * Random.Range(.2f, .5f) + Random.insideUnitSphere * .15f, .3f, 1.2f);
            }
            if (crank == null) return;
            // the crank turns as the louvers do: a turn and a half of the handle for every slat's quarter turn, summed
            turned += moved * 540f / Mathf.Max(1, last.Length) * 4f;
            crankPose.Put(crank, crankPivot, crankAxis, turned % 360f);
        }
    }
}
