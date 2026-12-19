using System.Collections.Generic;
using ChessFight.ProtectKing;
using UnityEngine;
using B = ChessFight.PawnRush.KnightStablesBuilder;
using T = ChessFight.PawnRush.KnightStablesTimes;
using Random = UnityEngine.Random;

namespace ChessFight.PawnRush
{
    // The chimney sparks against the bodies (R1072, 2026-12-17; the user: "굴뚝 불티 맞을 때 그냥 밀려 나는 느낌이야 이걸
    // 온라인에서 어떻게 타격감을 입힐 지 생각해서 레그돌이랑 불티 사이 물리엔진에 상호작용을 넣어").
    // Online the host simulates every ragdoll and the others draw its snapshots, their obstacles run at the snapshots'
    // stamped time (SteamPawnRushLink, R126) - so:
    //   the physics, on the PC that judges (ObstacleClock.Authority: the host; offline, this PC): the gust's hit is the
    //     device's, unchanged (ForgeChimneys: 6 m/s west, 1.5 up, down 1.2 s, one even push on every part of the body -
    //     "그냥 밀려 나는 느낌"). Here that same push is shared out unevenly: the parts above the hips are thrown on, the
    //     feet held back, one side turned - the whole body's momentum unchanged (it goes as far) but it tumbles and
    //     twists instead of sliding. Then, for 0.6 s, each spark that touches one of its parts pushes that part where it
    //     touched (the particle system's own collision with the physics scene), no more than 0.6 m/s on the whole body.
    //     Nobody the gust has not hit is pushed by a spark: outside the 3 m the red patch shows, sparks only look.
    //     What happens travels to the other PCs as the ragdoll snapshots already do: no new byte.
    //   the look, on every PC (its own sparks, from the shared clock, on the bodies it draws - other players' included):
    //     the sparks bounce off bodies, the catwalk and the rail; the gust opens with a fast blast from the vent, so the
    //     push comes with sparks you see; whoever is in the gust (the device's box, at the drawn time - the host's judge)
    //     gets the hit: a flash and a light on the body, a spray of sparks off it, soot, and the part it took it on
    //     smoulders for 1.6 s (embers and smoke trailing as it tumbles). Sparks that touch anyone sizzle off them.
    public sealed partial class KnightStablesFx
    {
        // Counted for the Play check.
        public int SparkContacts { get; private set; }   // sparks that touched a body

        // R1072 12-19 (the user: "④ 진행", the stables' sounds): a gust has just struck this body here, on every PC (the body,
        // the part it took it on) - KnightStablesSound's sizzle.
        public static event System.Action<GameObject, Transform> Scorched;
        public int Struck { get; private set; }          // bodies hit by a gust (the look)
        public int Tumbles { get; private set; }         // bodies sent tumbling (the physics, the judging PC)
        public double TumbleAt { get; private set; } = double.NaN;
        public GameObject TumbleWho { get; private set; }

        const float Tilt = 3.4f, Twist = 1.3f;            // m/s: the parts above the hips thrown on, one side turned
        const float SparkPush = .35f, SparkBudget = .6f;  // m/s: one spark on one part; all sparks on the whole body
        const float SparkWindow = .6f;                    // s after the hit that sparks push
        const float BlastLead = .1f;                      // s the blast leaves before the gust

        sealed class Hit { public GameObject who; public float at, budget; public Rigidbody[] bodies; }
        readonly List<Hit> hits = new List<Hit>();
        readonly List<ParticleCollisionEvent> contacts = new List<ParticleCollisionEvent>(32);
        readonly Collider[] inGust = new Collider[32];
        readonly HashSet<GameObject>[] struckIn = { new HashSet<GameObject>(), new HashSet<GameObject>(), new HashSet<GameObject>() };
        long[] struckGust = { long.MinValue, long.MinValue, long.MinValue };
        readonly Dictionary<GameObject, float> sizzled = new Dictionary<GameObject, float>();

        ParticleSystem flashes;
        Light[] pops = new Light[0];
        float[] popAt = new float[0];
        int nextPop, nextSmoulder;

        sealed class Smoulder { public Transform root; public ParticleSystem embers, smoke; public float until; }
        Smoulder[] smoulders = new Smoulder[0];

        void OnEnable() => ForgeChimneys.Swept += OnSwept;
        void OnDisable() => ForgeChimneys.Swept -= OnSwept;

        void SetHits()
        {
            flashes = System("KS spark flash (fx)", frame, 60, out var fr);
            var fm = flashes.main;
            fm.gravityModifier = 0f;
            var fade = flashes.colorOverLifetime;
            fade.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(new Color(1f, .9f, .7f), 0f), new GradientColorKey(new Color(1f, .45f, .1f), 1f) },
                      new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
            fade.color = g;
            var grow = flashes.sizeOverLifetime;
            grow.enabled = true;
            grow.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, .6f), new Keyframe(1f, 1.4f)));
            fr.sharedMaterial = Additive("KS spark flash", 2.2f);
            fr.renderMode = ParticleSystemRenderMode.Billboard;
            fr.maxParticleSize = 1f;

            pops = new Light[3];
            popAt = new float[3];
            for (int i = 0; i < pops.Length; i++)
            {
                var l = new GameObject("KS spark hit light " + (i + 1)).AddComponent<Light>();
                l.transform.SetParent(frame, false);
                l.type = LightType.Point;
                l.color = new Color(1f, .55f, .2f);
                l.range = 3.2f;
                l.shadows = LightShadows.None;
                l.enabled = false;
                pops[i] = l;
                popAt[i] = -10f;
            }

            smoulders = new Smoulder[6];
            var smokeLook = smoke != null ? smoke.GetComponent<ParticleSystemRenderer>().sharedMaterial : null;
            for (int i = 0; i < smoulders.Length; i++)
            {
                var root = new GameObject("KS smoulder " + (i + 1)).transform;
                root.SetParent(frame, false);
                var s = new Smoulder { root = root, until = -1f };
                s.embers = Emitter("embers", root, 60, out var er);
                var em = s.embers.main;
                em.startLifetime = new ParticleSystem.MinMaxCurve(.35f, .8f);
                em.startSize = new ParticleSystem.MinMaxCurve(.025f, .055f);
                em.startSpeed = new ParticleSystem.MinMaxCurve(.2f, .9f);
                em.gravityModifier = -.05f;
                em.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, .7f, .3f), new Color(1f, .35f, .08f));
                er.sharedMaterial = sparks != null ? sparks.GetComponent<ParticleSystemRenderer>().sharedMaterial : null;
                er.renderMode = ParticleSystemRenderMode.Stretch;
                er.velocityScale = .06f;
                er.lengthScale = 1.2f;
                s.smoke = Emitter("smoke", root, 40, out var sr);
                var sm = s.smoke.main;
                sm.startLifetime = new ParticleSystem.MinMaxCurve(.8f, 1.3f);
                sm.startSize = new ParticleSystem.MinMaxCurve(.18f, .32f);
                sm.startSpeed = new ParticleSystem.MinMaxCurve(.2f, .5f);
                sm.gravityModifier = -.06f;
                sm.startColor = new ParticleSystem.MinMaxGradient(new Color(.3f, .29f, .28f, .38f), new Color(.42f, .4f, .38f, .3f));
                var grow2 = s.smoke.sizeOverLifetime;
                grow2.enabled = true;
                grow2.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, .6f), new Keyframe(1f, 2f)));
                var fade2 = s.smoke.colorOverLifetime;
                fade2.enabled = true;
                var g2 = new Gradient();
                g2.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                           new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, .15f), new GradientAlphaKey(0f, 1f) });
                fade2.color = g2;
                sr.sharedMaterial = smokeLook;
                sr.renderMode = ParticleSystemRenderMode.Billboard;
                smoulders[i] = s;
            }
        }

        // A smouldering spot's emitter: on its own clock, in the world (it trails as the body tumbles), off until a hit.
        static ParticleSystem Emitter(string name, Transform parent, int max, out ParticleSystemRenderer r)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = true;
            main.duration = 1f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = max;
            var emission = ps.emission;
            emission.rateOverTime = 0f;
            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = .12f;
            r = go.GetComponent<ParticleSystemRenderer>();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            ps.Play();
            return ps;
        }

        // The sparks collide with the physics scene: they bounce off the catwalk, the rail, the roofs and the bodies, and
        // tell us when they touch one (SparkTouch below).
        void Collide(ParticleSystem ps)
        {
            var col = ps.collision;
            col.enabled = true;
            col.type = ParticleSystemCollisionType.World;
            col.mode = ParticleSystemCollisionMode.Collision3D;
            col.quality = ParticleSystemCollisionQuality.High;   // the bodies move: every collider every frame
            col.enableDynamicColliders = true;
            col.collidesWith = ~(1 << 2);                          // not Ignore Raycast
            col.maxCollisionShapes = 128;
            col.radiusScale = .5f;
            col.dampen = new ParticleSystem.MinMaxCurve(.25f, .5f);
            col.bounce = new ParticleSystem.MinMaxCurve(.25f, .55f);
            col.lifetimeLoss = .15f;
            col.colliderForce = 0f;                                 // the pushes are ours (only the judged, only on the host)
            col.sendCollisionMessages = true;
            ps.gameObject.AddComponent<SparkTouch>().fx = this;
        }

        sealed class SparkTouch : MonoBehaviour
        {
            public KnightStablesFx fx;
            void OnParticleCollision(GameObject other) { if (fx != null) fx.Touched(other); }
        }

        // ------------------------------------------------------------------ the physics (the judging PC)

        void OnSwept(ForgeChimneys device, int chimney, GameObject who, Vector3 push)
        {
            if (!Application.isPlaying || who == null || device == null || device != chimneys) return;
            var bodies = who.GetComponentsInChildren<Rigidbody>();
            if (bodies.Length < 2) { Remember(who, bodies); return; }
            var hips = who.GetComponentInChildren<ChessFight.Gameplay.ICharacterDriver>()?.FollowTarget;
            Vector3 centre = hips != null ? hips.position : who.transform.position;
            Vector3 along = Vector3.ProjectOnPlane(push, Vector3.up);
            if (along.sqrMagnitude < 1e-4f) along = -frame.right;
            along.Normalize();
            Vector3 side = Vector3.Cross(Vector3.up, along);
            float turn = Random.value < .5f ? -1f : 1f;
            // each part's share: the higher, the more it is thrown on; one side on, the other back (a twist)
            var change = new Vector3[bodies.Length];
            Vector3 sum = Vector3.zero;
            float mass = 0f;
            for (int i = 0; i < bodies.Length; i++)
            {
                var rb = bodies[i];
                if (rb == null || rb.isKinematic) continue;
                Vector3 rel = rb.worldCenterOfMass - centre;
                float high = Mathf.Clamp(rel.y / .55f, -1f, 1.2f);
                float across = Mathf.Clamp(Vector3.Dot(rel, side) / .35f, -1f, 1f);
                change[i] = along * (Tilt * high + Twist * turn * across) + Vector3.up * (.6f * Mathf.Max(0f, high));
                sum += change[i] * rb.mass;
                mass += rb.mass;
            }
            if (mass <= 0f) return;
            Vector3 even = sum / mass;   // taken off every part: the whole body goes as far as the device's push alone
            for (int i = 0; i < bodies.Length; i++)
            {
                var rb = bodies[i];
                if (rb == null || rb.isKinematic) continue;
                rb.AddForce(change[i] - even, ForceMode.VelocityChange);
            }
            Tumbles++;
            TumbleAt = Time.timeAsDouble;
            TumbleWho = who;
            Remember(who, bodies);
        }

        void Remember(GameObject who, Rigidbody[] bodies)
        {
            float total = 0f;
            foreach (var rb in bodies) if (rb != null) total += rb.mass;
            hits.RemoveAll(h => h.who == null || h.who == who || Time.time - h.at > SparkWindow);
            hits.Add(new Hit { who = who, at = Time.time, budget = total * SparkBudget, bodies = bodies });
        }

        Hit Judged(GameObject who)
        {
            foreach (var h in hits) if (h.who == who && Time.time - h.at <= SparkWindow && h.budget > 0f) return h;
            return null;
        }

        // ------------------------------------------------------------------ sparks touching bodies (every PC)

        void Touched(GameObject other)
        {
            if (sparks == null || !Application.isPlaying) return;
            int n = sparks.GetCollisionEvents(other, contacts);
            if (n == 0) return;
            var first = contacts[0].colliderComponent as Collider;
            var actor = ImportedObstacleActor.Find(first != null ? first : other.GetComponent<Collider>());
            if (actor == null || actor.gameObject == null) return;   // the catwalk, a wall: they only bounce
            var who = actor.gameObject;
            SparkContacts += n;
            var judged = ChessFight.Gameplay.ObstacleClock.Authority ? Judged(who) : null;
            for (int k = 0; k < n; k++)
            {
                var c = contacts[k];
                if (judged != null && c.colliderComponent is Collider part && part.attachedRigidbody is Rigidbody rb && !rb.isKinematic)
                {
                    float dv = Mathf.Min(SparkPush, judged.budget / Mathf.Max(.01f, rb.mass));
                    if (dv > 0f && c.velocity.sqrMagnitude > .01f)
                    {
                        rb.AddForceAtPosition(c.velocity.normalized * dv * rb.mass, c.intersection, ForceMode.Impulse);
                        judged.budget -= dv * rb.mass;
                    }
                }
            }
            // a sizzle off them, now and then (not one for every spark)
            if (sizzled.TryGetValue(who, out float last) && Time.time - last < .06f) return;
            sizzled[who] = Time.time;
            var at = contacts[0].intersection;
            var off = contacts[0].normal.sqrMagnitude > .01f ? contacts[0].normal : Vector3.up;
            for (int i = 0; i < 3; i++)
                Spark(at + off * .03f, (off * R(1.5f, 3.5f) + Random.insideUnitSphere * 1.5f + Vector3.up * .8f), R(.04f, .07f), R(.15f, .35f));
            if (flashes != null) flashes.Emit(new ParticleSystem.EmitParams { position = at, startSize = R(.12f, .2f), startLifetime = .06f }, 1);
        }

        // ------------------------------------------------------------------ the hit (every PC, at the drawn time)

        // Whoever is in a gust (the device's box, the device's frame) is hit once a gust: on the judging PC the device
        // has just pushed them, on the others the snapshot it is drawing is the host's at this same time.
        void StrikeChimneys(double c)
        {
            if (chimneys == null) return;
            var at = chimneys.transform;
            for (int i = 0; i < lanes.Length && i < struckIn.Length; i++)
            {
                if (T.Chimney(i, c) != 2) continue;
                long gust = T.ChimneyGust(i, c);
                if (gust != struckGust[i]) { struckGust[i] = gust; struckIn[i].Clear(); }
                Vector3 centre = new Vector3((B.CatX0 + B.CatX1) * .5f, B.RoofY + 1f, T.ChimneyZ[i]);
                Vector3 half = new Vector3((B.CatX1 - B.CatX0) * .5f + .1f, 1f, T.GustL * .5f);
                int n = Physics.OverlapBoxNonAlloc(at.TransformPoint(centre), half, inGust, at.rotation, ~0, QueryTriggerInteraction.Ignore);
                for (int k = 0; k < n; k++)
                {
                    var actor = ImportedObstacleActor.Find(inGust[k]);
                    if (actor == null || !actor.isActiveAndEnabled || actor.gameObject == null || !struckIn[i].Add(actor.gameObject)) continue;
                    Strike(i, actor);
                }
            }
        }

        void Strike(int chimney, ImportedObstacleActor actor)
        {
            Struck++;
            var who = actor.gameObject;
            // where it takes it: the part of the body nearest the vent at chest height
            Vector3 vent = Vent(chimney);
            Vector3 aim = actor.Position + Vector3.up * 1.05f, chest = aim;
            Transform part = who.transform;
            float best = float.MaxValue;
            foreach (var col in who.GetComponentsInChildren<Collider>())
            {
                if (col == null || !col.enabled || col.isTrigger) continue;
                Vector3 p = col.bounds.center;
                float d = (p - aim).sqrMagnitude;
                if (d < best) { best = d; part = col.transform; chest = p; }
            }
            Vector3 away = (chest - vent);
            away.y = 0f;
            away = away.sqrMagnitude > 1e-4f ? away.normalized : -frame.right;
            // the flash and its light
            if (flashes != null)
            {
                flashes.Emit(new ParticleSystem.EmitParams { position = chest - away * .15f, startSize = .95f, startLifetime = .1f }, 1);
                for (int i = 0; i < 3; i++)
                    flashes.Emit(new ParticleSystem.EmitParams { position = chest + Random.insideUnitSphere * .25f, startSize = R(.3f, .5f), startLifetime = R(.06f, .12f) }, 1);
            }
            if (pops.Length > 0)
            {
                nextPop = (nextPop + 1) % pops.Length;
                pops[nextPop].transform.position = chest - away * .4f;
                popAt[nextPop] = Time.time;
                pops[nextPop].enabled = true;
            }
            // a spray of sparks off the body, onward and up, and soot
            for (int i = 0; i < 34; i++)
                Spark(chest + Random.insideUnitSphere * .2f, away * R(2.5f, 8f) + Vector3.up * R(.5f, 4f) + Random.insideUnitSphere * 2.5f, R(.05f, .1f), R(.3f, .8f));
            Puff(dust, chest, away * 1.4f + Vector3.up * .5f, 4, .45f, new Color(.2f, .19f, .18f, .5f), .7f, 1.2f);
            // the part it took it on smoulders
            if (smoulders.Length > 0)
            {
                nextSmoulder = (nextSmoulder + 1) % smoulders.Length;
                var s = smoulders[nextSmoulder];
                s.root.SetParent(part, false);
                s.root.localPosition = Vector3.zero;
                s.until = Time.time + 1.6f;
                var e1 = s.embers.emission; e1.rateOverTime = 26f;
                var e2 = s.smoke.emission; e2.rateOverTime = 12f;
            }
            Scorched?.Invoke(who, part);
        }

        void HitLights()
        {
            for (int i = 0; i < pops.Length; i++)
            {
                if (pops[i] == null || !pops[i].enabled) continue;
                float u = (Time.time - popAt[i]) / .22f;
                if (u >= 1f) { pops[i].enabled = false; continue; }
                pops[i].intensity = 7f * (1f - u) * (1f - u);
            }
            foreach (var s in smoulders)
            {
                if (s == null || s.until < 0f) continue;
                if (s.root == null) { s.until = -1f; continue; }   // went with a body that was taken away
                float left = s.until - Time.time;
                float k = Mathf.Clamp01(left / .8f);
                var e1 = s.embers.emission; e1.rateOverTime = 26f * k;
                var e2 = s.smoke.emission; e2.rateOverTime = 12f * k;
                if (left <= 0f || s.root.parent == null)
                {
                    s.until = -1f;
                    s.root.SetParent(frame, true);   // what it gave off stays in the world and fades
                }
            }
        }

        // The gust's front: a fast blast from the vent and a flash in it, so the push comes with sparks you see.
        void Blast(int chimney)
        {
            var vent = Vent(chimney);
            for (int i = 0; i < 42; i++)
                Spark(vent + frame.rotation * new Vector3(R(-.1f, .05f), R(-.35f, .35f), R(-.35f, .35f)),
                      frame.rotation * new Vector3(R(-22f, -14f), R(.2f, 2.6f), R(-2.2f, 2.2f)), R(.07f, .13f), R(.5f, 1.1f));
            if (flashes != null) flashes.Emit(new ParticleSystem.EmitParams { position = vent - frame.right * .3f, startSize = 1.3f, startLifetime = .12f }, 1);
        }
    }
}
