using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;
using UnityEngine.Rendering;
using T = ChessFight.PawnRush.PortraitGalleryTimes;

namespace ChessFight.PawnRush
{
    // G3 / G4 / G5 effects (pg-air, 2026-12-13; the user "이제 연출과 효과를 넣을 거야 ... 그런 표현을 자연스럽게"). Pictures
    // only: every effect follows what the devices already show on every PC - the obstacle clock (the racks, the crews) and
    // the seesaw's synced angle - and moves only the hung models' pivots (never a device's object, collider or timing).
    // No new online bytes. Four world-space particle systems made once that the moments emit into.
    //   G3  the paint in the restorer's two buckets lags the plank's tilt and sloshes; when the plank stops or turns, paint
    //       drops jump from the buckets and dust puffs off the trestle's axle and the end that went down.
    //   G4  a rack's wheels throw a few sparks on its rail while it slides and a burst when it stops; the panel then swings
    //       on its rail and settles. The climbing rack scrapes sparks and grit off its foot going in and out.
    //   G5  a crew's cradle leans with the board it swings over and sways once it is laid, gliding to its next board
    //       instead of jumping; dust and splinters where a board is lifted, a thud of dust where it is laid.
    public sealed partial class PortraitGalleryDressing
    {
        static readonly System.Action<PortraitGalleryDressing> AirFx = d =>
        {
            if (!Application.isPlaying) return;
            d.gameObject.AddComponent<PortraitGalleryAirFx>().Set(d);
        };
    }

    public sealed class PortraitGalleryAirFx : MonoBehaviour
    {
        ParticleSystem sparks, paint, chips;   // the dust is the gallery's one (PortraitGalleryDust, pg-shell 12-13)
        readonly List<Material> made = new List<Material>();
        static Texture2D dot;

        // G3
        SeesawPlank seesaw;
        Transform plankFrame;
        readonly List<(Transform t, Vector3 pos, Quaternion rot, Vector3 centre, Color colour)> paints = new List<(Transform, Vector3, Quaternion, Vector3, Color)>();
        float slosh, sloshV, lastAngle, lastRate;
        double lastSplash;

        // G4: each rack's root and its model pivot's resting pose
        sealed class Rack
        {
            public HangingRack device;
            public Transform root, model;
            public Vector3 pos, hinge;
            public Quaternion rot;
            public float lastOut, swing, swingAt, dir;
            public bool moving;
        }
        readonly List<Rack> racks = new List<Rack>();

        // G5
        BeamBoards beam;
        readonly Transform[] crewModels = new Transform[T.Crews];
        readonly Vector3[] crewPos = new Vector3[T.Crews];
        readonly Quaternion[] crewRot = new Quaternion[T.Crews];
        readonly long[] crewStep = new long[T.Crews];
        readonly int[] crewS = new int[T.Crews];
        readonly float[] crewR = new float[T.Crews], laidAt = new float[T.Crews];

        public void Set(PortraitGalleryDressing d)
        {
            if (dot == null) dot = RoyalVaultLighting.SoftDot();
            var root = new GameObject("PG air effects").transform;
            root.SetParent(transform, false);
            chips = MakeSystem(root, "Splinters", Alpha(new Color(.62f, .42f, .22f, .95f)), 150, 1f, false);
            // paint: drawn stretched along its flight (a liquid's streak, not a dot), full colour, big enough to read
            // from the course (12-13: the dots were too small to see)
            paint = MakeSystem(root, "Paint drops", Alpha(new Color(1f, 1f, 1f, 1f)), 160, 1.4f, true);
            var pr = paint.GetComponent<ParticleSystemRenderer>();
            pr.velocityScale = .07f;
            pr.lengthScale = 1.3f;
            sparks = MakeSystem(root, "Sparks", Additive(new Color(4f, 2.4f, 1f)), 300, 1.1f, true);

            seesaw = d.GetComponentInChildren<SeesawPlank>(true);
            if (seesaw != null)
            {
                plankFrame = seesaw.transform.Find("PG seesaw plank");
                var host = d.FindAll("PG restorer");
                var model = host.Count > 0 ? PortraitGalleryDressing.ModelOn(host[0], "pg_g3_restorer") : null;
                if (model != null)
                    foreach (var r in model.GetComponentsInChildren<Renderer>(true))
                    {
                        int at = r.name.LastIndexOf('#');
                        if (at < 0 || !ColorUtility.TryParseHtmlString(r.name.Substring(at), out var c)) continue;
                        var t = r.transform;
                        paints.Add((t, t.localPosition, t.localRotation, t.InverseTransformPoint(r.bounds.center), c));
                    }
                lastAngle = seesaw.Angle;
                slosh = -lastAngle;
            }

            foreach (var device in d.GetComponentsInChildren<HangingRack>(true))
            {
                var root_ = device.transform;
                Transform model = null;
                foreach (Transform child in root_)
                    if (child.name.EndsWith(" (model)")) { model = child; break; }
                if (model == null) continue;
                // the hinge: the top of the panel, over its middle (the carriage's wheels on the rail)
                var bounds = Bounds(model, root_);
                racks.Add(new Rack
                {
                    device = device, root = root_, model = model, pos = model.localPosition, rot = model.localRotation,
                    hinge = new Vector3(bounds.center.x, bounds.max.y, bounds.center.z), lastOut = device.Out(ObstacleClock.Now)
                });
            }

            beam = d.GetComponentInChildren<BeamBoards>(true);
            double now = ObstacleClock.Now;
            for (int c = 0; c < T.Crews; c++)
            {
                var host = d.FindAll("PG hanging crew " + (c + 1));
                var model = host.Count > 0 ? PortraitGalleryDressing.ModelOn(host[0], "pg_g5_crew") : null;
                crewModels[c] = model;
                if (model != null) { crewPos[c] = model.localPosition; crewRot[c] = model.localRotation; }
                crewStep[c] = T.CrewStep(c, now);
                T.Crew(c, now, out crewS[c], out crewR[c]);
                laidAt[c] = -10f;
            }
        }

        void LateUpdate()
        {
            double now = ObstacleClock.Now;
            float dt = Mathf.Max(1e-4f, Time.deltaTime);
            Seesaw(dt);
            Racks(now, dt);
            Crews(now);
        }

        // ------------------------------------------------------------------ G3

        void Seesaw(float dt)
        {
            if (seesaw == null) return;
            float angle = seesaw.Angle, rate = (angle - lastAngle) / dt;
            // the paint wants to stay level: a spring on how far it leans against the plank, lagging and overshooting
            float target = -angle;
            sloshV += ((target - slosh) * 38f - sloshV * 3.2f) * dt;
            slosh += sloshV * dt;
            slosh = Mathf.Clamp(slosh, -angle - 9f, -angle + 9f);
            var axis = plankFrame != null ? plankFrame.right : seesaw.transform.right;
            foreach (var p in paints)
            {
                if (p.t == null) continue;
                p.t.localPosition = p.pos;
                p.t.localRotation = p.rot;
                p.t.RotateAround(p.t.TransformPoint(p.centre), axis, slosh);
            }
            // the plank stopping or turning: a jolt
            bool jolt = Mathf.Abs(lastRate) > 1.5f &&   // the restorer alone tilts it at about 2.3 deg/s
                         (Mathf.Abs(rate) < .3f || Mathf.Sign(rate) != Mathf.Sign(lastRate));
            if (jolt && Time.timeAsDouble - lastSplash > .6)
            {
                lastSplash = Time.timeAsDouble;
                float strength = Mathf.Clamp01(.35f + Mathf.Abs(lastRate) / T.SeeRate);
                sloshV += Mathf.Sign(lastRate) * 60f * strength;
                foreach (var p in paints)
                {
                    if (p.t == null) continue;
                    var top = p.t.TransformPoint(p.centre) + Vector3.up * .03f;
                    // thrown out over the lip on the side the paint ran to, a few big gobs and a spray of small ones
                    var lip = Vector3.ProjectOnPlane(axis, Vector3.up).sqrMagnitude > 0f
                        ? Vector3.Cross(axis, Vector3.up).normalized * -Mathf.Sign(lastRate) : Vector3.zero;
                    for (int i = 0; i < 2 + (int)(3 * strength); i++)   // a few drops (12-13)
                    {
                        bool gob = i < 1;
                        var v = (Vector3.up * 2.1f + lip * 1.2f + Random.insideUnitSphere * .8f) * Random.Range(.6f, 1.1f);
                        Emit(paint, top + lip * .08f + Random.insideUnitSphere * .05f, v,
                             gob ? Random.Range(.11f, .16f) : Random.Range(.06f, .1f), Random.Range(.5f, .8f), p.colour);
                    }
                }
                if (plankFrame != null)
                {
                    PortraitGalleryDust.Puff(seesaw.transform.position - seesaw.transform.up * .3f, Vector3.down * .4f, 2, .3f);
                    float end = angle >= 0f ? T.SeeHalf : -T.SeeHalf;   // + : the west end went down
                    Dust(plankFrame.TransformPoint(new Vector3(0f, -.15f, end * .95f)), 10, .6f, .6f);
                }
            }
            lastRate = rate;
            lastAngle = angle;
        }

        // ------------------------------------------------------------------ G4

        void Racks(double now, float dt)
        {
            float t = Time.time;
            foreach (var r in racks)
            {
                if (r.root == null || r.model == null) continue;
                float o = r.device.Out(now), v = (o - r.lastOut) / dt;
                bool moving = Mathf.Abs(v) > .02f;
                var wheel = r.root.TransformPoint(r.hinge);
                if (moving)
                {
                    // the wheels on the rail: a few sparks as it rolls, more as it speeds
                    if (Random.value < .25f + Mathf.Clamp01(Mathf.Abs(v) * 1.5f) * .6f)
                        foreach (float dx in new[] { -1.9f, 1.9f })
                            Sparks(wheel + r.root.right * dx, -r.root.up + r.root.right * -Mathf.Sign(v), 2, 2.4f);
                    if (r.device.Gate < 0 && Random.value < .7f)
                    {
                        // the climbing rack's foot drags on the step's face
                        var foot = r.root.TransformPoint(new Vector3(Random.Range(-.5f, .1f), .06f, Random.Range(-.2f, .2f)));
                        Sparks(foot, r.root.up + r.root.right * -Mathf.Sign(v), 2, 2.6f);
                        if (Random.value < .12f) PortraitGalleryDust.Mote(foot, Random.insideUnitSphere * .2f + Vector3.up * .25f, .25f, 1f);
                    }
                    // its foot lags behind as it is pulled (+ lean: the panel's foot toward +x)
                    r.dir = Mathf.Sign(v);
                    r.swing = -r.dir * Mathf.Min(1f, Mathf.Abs(v)) * 1.2f;
                    r.swingAt = -1f;
                }
                else if (r.moving)
                {
                    // it stops: a burst off the wheels and the panel swings on, settling
                    foreach (float dx in new[] { -1.9f, 1.9f })
                        Sparks(wheel + r.root.right * dx, -r.root.up + r.root.right * r.dir, 7, 3f);
                    r.swingAt = t;
                    r.swing = 3.2f * r.dir;                                       // the foot runs on the way it went
                }
                float lean = r.swingAt < 0f ? r.swing : r.swing * Mathf.Exp(-(t - r.swingAt) / .7f) * Mathf.Cos((t - r.swingAt) * 2f * Mathf.PI / 1.15f);
                r.model.localPosition = r.pos;
                r.model.localRotation = r.rot;
                r.model.RotateAround(wheel, r.root.forward, lean);
                r.moving = moving;
                r.lastOut = o;
            }
        }

        // ------------------------------------------------------------------ G5

        void Crews(double now)
        {
            if (beam == null) return;
            var frame = beam.transform;
            float t = Time.time;
            for (int c = 0; c < T.Crews; c++)
            {
                long step = T.CrewStep(c, now);
                T.Crew(c, now, out int s, out float r);
                int from = T.Source(s), to = T.Target(s);
                float before = crewR[c];
                if (step != crewStep[c])
                {
                    // the step ended: whatever it laid is down
                    if (before < T.BoardStep - .02f) Laid(c, frame, crewS[c]);
                    before = 0f;
                }
                float lift = T.BoardWarn, laid = T.BoardStep - .02f;
                if (before < lift && r >= lift)
                {
                    var at = frame.TransformPoint(new Vector3(0f, .05f, BeamBoards.SlotZ(from)));
                    Dust(at, 12, .7f, .7f);
                    for (int i = 0; i < 3; i++)
                        Emit(chips, at + Random.insideUnitSphere * .5f, Random.insideUnitSphere * 1.4f + Vector3.up * 1.6f, Random.Range(.03f, .06f), Random.Range(.6f, 1f), Color.white);
                }
                if (before < laid && r >= laid) Laid(c, frame, s);
                crewStep[c] = step;
                crewS[c] = s;
                crewR[c] = r;

                var model = crewModels[c];
                if (model == null) continue;
                // lean with the board's swing (toward where it goes), sway once it is laid, glide toward the next board
                float u = r - T.BoardWarn - T.BoardLift, lean = 0f;
                if (u > 0f && u < T.BoardSwing && to >= 0) lean = Mathf.Sin(u / T.BoardSwing * Mathf.PI) * 4f * Mathf.Sign(BeamBoards.SlotZ(to) - BeamBoards.SlotZ(from));
                float since = t - laidAt[c];
                if (since < 3f) lean += -2.2f * Mathf.Exp(-since / .8f) * Mathf.Sin(since * 2f * Mathf.PI / 1.4f);
                float glide = 0f;
                float layFrom = T.BoardWarn + T.BoardLift + T.BoardSwing;
                if (r > layFrom && from > 0) glide = T.Ease((r - layFrom) / T.BoardLay) * (BeamBoards.SlotZ(from - 1) - BeamBoards.SlotZ(from));
                model.localPosition = crewPos[c] + new Vector3(0f, 0f, glide);
                model.localRotation = crewRot[c];
                var host = model.parent;
                model.RotateAround(host.TransformPoint(new Vector3(0f, 1.4f, glide)), host.right, lean);
            }
        }

        void Laid(int c, Transform frame, int s)
        {
            if (s < 0) return;
            int from = T.Source(s), to = T.Target(s);
            float z = to >= 0 ? BeamBoards.SlotZ(to) : BeamBoards.SlotZ(from) + 1.6f;
            Dust(frame.TransformPoint(new Vector3(0f, .02f, z)), 16, .8f, .9f);
            laidAt[c] = Time.time;
        }

        // ------------------------------------------------------------------ parts

        static Bounds Bounds(Transform model, Transform frame)
        {
            bool any = false;
            var b = new Bounds();
            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
            {
                if (r is ParticleSystemRenderer) continue;
                var w = r.bounds;
                foreach (var x in new[] { w.min.x, w.max.x })
                    foreach (var y in new[] { w.min.y, w.max.y })
                        foreach (var z in new[] { w.min.z, w.max.z })
                        {
                            var p = frame.InverseTransformPoint(new Vector3(x, y, z));
                            if (!any) { b = new Bounds(p, Vector3.zero); any = true; }
                            else b.Encapsulate(p);
                        }
            }
            return b;
        }

        void Sparks(Vector3 at, Vector3 dir, int count, float speed)
        {
            for (int i = 0; i < count; i++)
            {
                var v = (dir.normalized + Random.insideUnitSphere * .7f).normalized * speed * Random.Range(.5f, 1.2f);
                Emit(sparks, at, v, Random.Range(.02f, .04f), Random.Range(.2f, .45f), Color.white);
            }
        }

        // A ring of dust off a board or a plank's end (the gallery's dust: wide, low, spreading along the surface).
        static void Dust(Vector3 at, int count, float radius, float speed)
        {
            PortraitGalleryDust.Floor(at, radius * Mathf.Max(.6f, speed), Mathf.Max(1, count / 4), .4f);   // a little only (12-13)
        }

        static void Emit(ParticleSystem ps, Vector3 at, Vector3 velocity, float size, float life, Color colour)
        {
            if (ps == null) return;
            ps.Emit(new ParticleSystem.EmitParams { position = at, velocity = velocity, startSize = size, startLifetime = life, startColor = colour }, 1);
        }

        Material Additive(Color tint)
        {
            var m = ChessFight.Game.LitMaterials.NewAdditiveParticles(dot, tint);
            if (m != null) made.Add(m);
            return m;
        }

        Material Alpha(Color tint)
        {
            var m = ChessFight.Game.LitMaterials.NewAdditiveParticles(dot, tint);
            if (m == null) return null;
            ChessFight.Game.LitMaterials.MakeTransparent(m, false);
            made.Add(m);
            return m;
        }

        // A world-space system that only Emit fills (the vault's, RoyalVaultShow.MakeSystem).
        static ParticleSystem MakeSystem(Transform parent, string name, Material mat, int max, float gravity, bool stretch)
        {
            var go = new GameObject("FX " + name);
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = max;
            main.gravityModifier = gravity;
            main.startSpeed = 0f;
            main.startLifetime = 1f;
            main.startSize = .1f;
            var em = ps.emission;
            em.enabled = false;
            var shape = ps.shape;
            shape.enabled = false;
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(.85f, .5f), new GradientAlphaKey(0f, 1f) });
            col.color = new ParticleSystem.MinMaxGradient(g);
            var size = ps.sizeOverLifetime;
            size.enabled = !stretch;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, .6f, 1f, 1.4f));
            var drag = ps.limitVelocityOverLifetime;
            drag.enabled = true;
            drag.drag = stretch ? 1.2f : 2f;
            drag.limit = 100f;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.renderMode = stretch ? ParticleSystemRenderMode.Stretch : ParticleSystemRenderMode.Billboard;
            if (stretch) { r.velocityScale = .04f; r.lengthScale = 1f; }
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            ps.Play();
            return ps;
        }

        void OnDestroy()
        {
            foreach (var m in made) if (m != null) Destroy(m);
        }
    }
}
