using System;
using System.Collections.Generic;
using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;
using UnityEngine.Rendering;
using Random = UnityEngine.Random;
using B = ChessFight.PawnRush.RoyalJewelWorkshopBuilder;
using R = ChessFight.Network.JewelClawRules;
using T = ChessFight.PawnRush.RoyalJewelWorkshopTimes;

namespace ChessFight.PawnRush
{
    // Each device's warning and effects (RoyalJewelWorkshopFx.cs says what and why). Places are in the builder's frame.
    public sealed partial class RoyalJewelWorkshopFx
    {
        sealed class ClawFx
        {
            public RawStoneClaw claw;
            public Transform shade;
            public Material look;
            public JewelClawPhase phase;
            public bool shut;
            public float gritDebt, runDebt;
            public Vector3 at;
        }

        sealed class CartFx
        {
            public Transform model;
            public Vector3 rest;
            public Quaternion turn;
            public float sparkDebt, dustDebt, waterDebt, runDebt, shakeDebt;
        }

        sealed class FrameFx
        {
            public Transform model;
            public Quaternion turn;
            public Vector3 rest;
            public bool tipped, was;
            public float inFor = -1f, debt;
        }

        sealed class LightFx
        {
            public Vector3 from, to;
            public float debt;
        }

        // a ring or a hoop somebody goes through
        sealed class Gate
        {
            public Vector3 at, half;
            public Quaternion turn;
            public int inside;
            public float debt;
            public bool ring;
        }

        const string ShadeShader = "RoyalJewelWorkshopFx/JewelShade";   // Resources, so a build keeps it
        const float ShadeHalf = T.ClawGrabR / .8f, ShadeY = .045f;
        static readonly int ColorId = Shader.PropertyToID("_Color"), SoftId = Shader.PropertyToID("_Soft"), JawsId = Shader.PropertyToID("_Jaws"), SideId = Shader.PropertyToID("_Side");

        readonly List<ClawFx> claws = new List<ClawFx>();
        readonly CartFx[] carts = { new CartFx(), new CartFx(), new CartFx() };
        readonly FrameFx[] frames = new FrameFx[PrismFrames.Frames];
        readonly List<LightFx> lights = new List<LightFx>();
        readonly List<Gate> gates = new List<Gate>();
        readonly float[] sieveDebt = new float[8], stoneDebt = new float[T.StoneN], stoneIn = new float[T.StoneN];
        PolishArm[] arms = Array.Empty<PolishArm>();
        float[] armDebt = Array.Empty<float>(), armSide = Array.Empty<float>();
        PrismFrames prisms;
        readonly bool[] prismLit = new bool[2];
        float airDebt, lookIn;

        void FindDevices(RoyalJewelWorkshopDressing d)
        {
            var shader = Resources.Load<Shader>(ShadeShader) ?? Shader.Find("ChessFight/VFX/Jewel Shade");
            foreach (var claw in d.GetComponentsInChildren<RawStoneClaw>(true))
            {
                var one = new ClawFx { claw = claw };
                if (shader != null) Shade(one, shader);
                claws.Add(one);
            }
            for (int c = 0; c < carts.Length; c++)
                foreach (var cart in d.FindAll("JW saw cart " + (c + 1)))
                {
                    carts[c].model = RoyalJewelWorkshopDressing.ModelOn(cart, "JW_SawCart");
                    if (carts[c].model == null) continue;
                    carts[c].rest = carts[c].model.localPosition;
                    carts[c].turn = carts[c].model.localRotation;
                }
            arms = d.GetComponentsInChildren<PolishArm>(true);
            armDebt = new float[arms.Length];
            armSide = new float[arms.Length];
            foreach (var beam in d.GetComponentsInChildren<JewelBeam>(true))
            {
                var way = beam.Way.points;
                for (int i = 0; i + 2 < way.Length; i++) lights.Add(new LightFx { from = way[i] + Vector3.down * T.RideUp, to = way[i + 1] + Vector3.down * T.RideUp });
                Vector3 go = way[1] - way[0];
                go.y = 0f;
                go.Normalize();
                gates.Add(new Gate { ring = true, at = beam.Plate + Vector3.up * 1.1f, half = new Vector3(.75f, 1f, .75f), turn = Quaternion.LookRotation(go) });
                Vector3 end = way[way.Length - 2], lead = end - way[way.Length - 3];
                lead.y = 0f;
                gates.Add(new Gate { at = end, half = new Vector3(T.HoopR * .8f, T.HoopR * .8f, .35f), turn = Quaternion.LookRotation(lead.sqrMagnitude > .01f ? lead : go) });
            }
            prisms = d.GetComponentInChildren<PrismFrames>(true);
            for (int k = 0; k < frames.Length; k++)
            {
                frames[k] = new FrameFx();
                int p = k / PrismFrames.PerPrism;
                foreach (var pivot in d.FindAll("JW catching frame " + (p + 1) + "-" + (k % PrismFrames.PerPrism + 1)))
                {
                    frames[k].model = RoyalJewelWorkshopDressing.ModelOn(pivot, "JW_CatchingFrame" + (p + 1));
                    if (frames[k].model == null) continue;
                    frames[k].turn = frames[k].model.localRotation;
                    frames[k].rest = frames[k].model.localPosition;
                }
                if (prisms == null || k >= prisms.Count) continue;
                var way = prisms.Corners(k, false);
                lights.Add(new LightFx { from = way[0] + Vector3.down * T.RideUp, to = way[1] + Vector3.down * T.RideUp });
                prisms.Mouth(k, out Vector3 centre, out Vector3 half, out Quaternion turn);
                gates.Add(new Gate { ring = true, at = centre, half = half, turn = turn });
            }
        }

        // The state everything is in now, so nothing goes off for what happened before.
        void Restart(double now)
        {
            was = now;
            foreach (var c in claws) { c.phase = c.claw.State.Phase; c.shut = true; }
            if (prisms == null) return;
            for (int k = 0; k < frames.Length; k++) frames[k].tipped = frames[k].was = prisms.Tipped(k);
            for (int p = 0; p < 2; p++) prismLit[p] = prisms.Lit(p);
        }

        // ------------------------------------------------------------------ ① the claws that pick players

        void Shade(ClawFx one, Shader shader)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = "JW fx claw shadow";
            DestroyImmediate(go.GetComponent<Collider>());
            one.shade = go.transform;
            one.shade.SetParent(frame, false);
            one.shade.localRotation = Quaternion.Euler(90f, 0f, 0f);    // uv x along the frame's x, uv y along its z
            one.shade.localScale = new Vector3(ShadeHalf * 2f, ShadeHalf * 2f, 1f);
            one.look = new Material(shader) { name = "JW fx claw shadow" };
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = one.look;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }

        void Claws(double now, float dt)
        {
            foreach (var c in claws)
            {
                if (c.claw == null || c.claw.Hub == null) continue;
                var s = c.claw.State;
                R.Advance(ref s, c.claw.Index, now);
                Vector3 hub = c.claw.Hub.localPosition, top = c.claw.Trolley.localPosition;
                Vector3 floor = new Vector3(hub.x, B.YardY, hub.z);
                float since = (float)(now - s.Since);
                Shadow(c, s, hub, since);
                bool close = Close(floor);
                bool changed = s.Phase != c.phase;
                c.phase = s.Phase;
                if (changed && s.Phase == JewelClawPhase.Shut) c.shut = false;
                bool meets = s.Phase == JewelClawPhase.Shut && !c.shut && since >= (float)R.GrabAt;
                if (meets) c.shut = true;
                Vector3 v = (top - c.at) / Mathf.Max(dt, 1e-3f);
                c.at = top;
                if (!close) continue;
                if (changed && since < .3f) Turned(c, s.Phase, hub, top, floor, now);
                if (meets) Met(hub, floor);
                // running: dust and grit shaken off the runways, a spark or two where the bridge brakes hard
                float speed = Mathf.Min(8f, new Vector2(v.x, v.z).magnitude);
                bool following = s.Phase == JewelClawPhase.Track;
                for (int i = Due(ref c.gritDebt, following ? 5f + speed * 1.5f : speed > .8f ? 3f : 0f, dt); i > 0; i--)
                {
                    float x = Random.value < .4f ? top.x : T.ClawRunX[Random.Range(0, 2)];
                    Chip(new Vector3(x + Random.Range(-.3f, .3f), T.ClawBridgeY - .15f, top.z + Random.Range(-.25f, .25f)), Random.insideUnitSphere * .3f, x < T.CauseX0 ? -T.PitD : B.YardY, Stone, .08f);
                }
                if (Mathf.Abs(v.z) > 2.5f && v.magnitude < 20f)
                    for (int i = Due(ref c.runDebt, 14f, dt); i > 0; i--)
                        Spark(new Vector3(T.ClawRunX[1], T.ClawBridgeY + .14f, top.z), new Vector3(Random.Range(-.6f, .6f), Random.Range(.2f, 1f), -Mathf.Sign(v.z) * Random.Range(1f, 2.5f)), .35f);
            }
        }

        // Its shadow: as wide as the jaws reach from the moment it follows somebody.
        void Shadow(ClawFx c, in JewelClawState s, Vector3 hub, float since)
        {
            if (c.shade == null) return;
            float dark, soft;
            switch (s.Phase)
            {
                case JewelClawPhase.Track: dark = Mathf.Lerp(.3f, .62f, (float)s.Low); soft = Mathf.Lerp(.55f, .22f, (float)s.Low); break;
                case JewelClawPhase.Lock: { float u = T.Ease(since / .18f); dark = Mathf.Lerp(.62f, .8f, u); soft = Mathf.Lerp(.22f, .04f, u); break; }
                case JewelClawPhase.Drop: dark = Mathf.Lerp(.8f, .9f, since / (float)R.DropS); soft = .03f; break;
                case JewelClawPhase.Shut: dark = .9f; soft = .03f; break;
                case JewelClawPhase.Lift: { float u = T.Ease(since / (float)R.LiftS); dark = Mathf.Lerp(.9f, .14f, u); soft = Mathf.Lerp(.05f, .6f, u); break; }
                default: dark = Mathf.Lerp(.14f, .2f, (float)s.Low); soft = .6f; break;
            }
            // gone over the pit
            float over = Mathf.Clamp01((hub.x + ShadeHalf - T.CauseX0) / 1.2f);
            bool on = dark * over > .01f && Close(hub, 45f);
            if (c.shade.gameObject.activeSelf != on) c.shade.gameObject.SetActive(on);
            if (!on) return;
            // from Lock on exactly where the jaws come down, not under the swinging hub
            bool still = s.Phase >= JewelClawPhase.Lock && s.Phase <= JewelClawPhase.Lift;
            float x = still ? (float)s.X : hub.x, z = still ? (float)s.Z : hub.z;
            c.shade.localPosition = new Vector3(x, B.YardY + ShadeY, z);
            c.look.SetColor(ColorId, new Color(.02f, .018f, .03f, dark * over));
            c.look.SetFloat(SoftId, soft);
            c.look.SetFloat(JawsId, Mathf.Lerp(.28f, .74f, (float)R.Open(s, s.Since + since)));
            c.look.SetVector(SideId, new Vector4((T.CauseX0 - x) / (ShadeHalf * 2f) + .5f, (T.CauseX1 - x) / (ShadeHalf * 2f) + .5f, 0f, 0f));
        }

        void Turned(ClawFx c, JewelClawPhase phase, Vector3 hub, Vector3 top, Vector3 floor, double now)
        {
            switch (phase)
            {
                case JewelClawPhase.Track:   // it wakes: a jolt up at the trolley
                    for (int i = Many(3); i > 0; i--) Puff(top + Random.insideUnitSphere * .4f, Vector3.down * .5f + Random.insideUnitSphere * .3f, .5f, 1.2f, Dust);
                    for (int i = Many(5); i > 0; i--) Chip(top + Random.insideUnitSphere * .4f, Random.insideUnitSphere * .6f, B.YardY, Stone, .09f);
                    break;
                case JewelClawPhase.Lock:    // the brake bites: dust off the crane, grit raining inside the shadow, the jaws flash
                    for (int i = Many(6); i > 0; i--) Puff(top + Random.insideUnitSphere * .5f, Vector3.down * Random.Range(.6f, 1.4f) + Random.insideUnitSphere * .4f, .6f, 1.3f, Dust);
                    for (int i = Many(16); i > 0; i--)
                    {
                        Vector2 o = Random.insideUnitCircle * T.ClawGrabR * .9f;
                        Chip(new Vector3(hub.x + o.x * .5f, Random.Range(hub.y, top.y), hub.z + o.y * .5f), new Vector3(o.x * .6f, -1f, o.y * .6f), B.YardY, Stone, .11f);
                    }
                    for (int i = Many(8); i > 0; i--) Spark(new Vector3(T.ClawRunX[1], T.ClawBridgeY + .14f, top.z), new Vector3(Random.Range(-1.5f, .5f), Random.Range(.5f, 2f), Random.Range(-1.5f, 1.5f)));
                    for (int j = 0; j < 3; j++)
                    {
                        Vector3 way = Quaternion.Euler(0f, j * 120f, 0f) * Vector3.forward;
                        Glint(hub + way * 1.25f + Vector3.down * 1.1f, Vector3.zero, .5f, .4f, Glass);
                    }
                    break;
                case JewelClawPhase.Drop:
                    for (int i = Many(3); i > 0; i--) Puff(hub + Vector3.up * .6f + Random.insideUnitSphere * .3f, Vector3.up * .6f, .5f, .7f, Dust);
                    break;
                case JewelClawPhase.Shut:    // down: the air it brought goes out over the floor
                    Ring(floor, T.ClawGrabR * .75f, 12f, .8f, 1.7f, StoneDust);
                    break;
                case JewelClawPhase.Let:     // over the pit: grit off the jaws, then dust up from where it fell
                    for (int i = Many(5); i > 0; i--) Chip(hub + Vector3.down * 1.1f + Random.insideUnitSphere * .4f, Vector3.down * .5f, -T.PitD, Stone);
                    var pit = new Vector3(T.ClawDropX, -T.PitKill - 1.2f, hub.z);
                    later.Add((now + .95, () => { if (Close(pit)) for (int i = Many(9); i > 0; i--) Puff(pit + Random.insideUnitSphere * .8f, Random.insideUnitSphere * .8f + Vector3.up * 1.4f, 1.3f, 1.8f, StoneDust); }));
                    break;
            }
        }

        // The jaws' tips meet.
        void Met(Vector3 hub, Vector3 floor)
        {
            Vector3 at = hub + Vector3.down * 1.35f;
            for (int i = Many(14); i > 0; i--)
            {
                Vector3 d = Random.onUnitSphere;
                Spark(at + d * .15f, new Vector3(d.x * 2.6f, Mathf.Abs(d.y) * 2f, d.z * 2.6f));
            }
            for (int i = Many(8); i > 0; i--)
            {
                Vector2 o = Random.insideUnitCircle;
                Chip(floor + new Vector3(o.x * .6f, .1f, o.y * .6f), new Vector3(o.x * 2f, Random.Range(1f, 2.6f), o.y * 2f), B.YardY, Stone, .1f);
            }
            Glint(at, Vector3.zero, .7f, .3f, Glass);
        }

        // ------------------------------------------------------------------ ① the sieves

        void Sieves(double now, float dt)
        {
            for (int k = 0; k < T.LineSieves[0]; k++)
            {
                Vector2 rest = T.SieveAt(0, k);
                float shift = T.SieveShift(k, now);
                Vector3 at = new Vector3(rest.x + T.LineDir[0].x * shift, B.YardY - T.SieveThick - .1f, rest.y + T.LineDir[0].y * shift);
                bool turns = Passed(now, T.SieveT * .5f, T.SieveT * .25f - SieveLead);
                if (!Close(at, 24f)) continue;
                for (int i = Due(ref sieveDebt[k], 5f, dt); i > 0; i--) Sift(at, .2f);
                if (!turns) continue;
                for (int i = Many(16); i > 0; i--) Sift(at, .6f);
                for (int i = Many(4); i > 0; i--) Puff(Over(at), Vector3.down * .7f, .8f, 1.5f, StoneDust);
            }
        }

        static Vector3 Over(Vector3 sieve) => sieve + new Vector3(Random.Range(-.45f, .45f) * T.SieveL, 0f, Random.Range(-.45f, .45f) * T.SieveW);

        void Sift(Vector3 sieve, float fast)
        {
            Vector3 at = Over(sieve);
            bool gem = Random.value < .35f;
            Chip(at, Vector3.down * fast + Random.insideUnitSphere * .2f, -T.PitD + 1f, gem ? Gems[Random.Range(0, Gems.Length)] : Stone, gem ? .13f : .09f);
            if (gem && Random.value < .3f) Glint(at, Vector3.down * 2f, .14f, .5f, Glass);
        }

        // ------------------------------------------------------------------ ② ④ ⑤ the lights, their rings and hoops

        void Lights(double now, float dt)
        {
            foreach (var l in lights)
            {
                Vector3 way = l.to - l.from;
                float length = way.magnitude;
                way /= Mathf.Max(.01f, length);
                float s = Mathf.Clamp(Vector3.Dot(eyeAt - l.from, way), 0f, length);
                if (!Close(l.from + way * s, 26f)) continue;
                for (int i = Due(ref l.debt, 9f, dt); i > 0; i--)
                {
                    float at = Mathf.Clamp(s + Random.Range(-14f, 14f), 0f, length);
                    float life = Mathf.Min(1.4f, (length - at) / 4f + .2f);
                    Glint(l.from + way * at + Random.insideUnitSphere * .4f, way * 4f, .15f, life, Color.Lerp(Glass, Gems[Random.Range(0, 2)], .4f));
                }
            }
            lookIn -= dt;
            bool look = lookIn <= 0f;
            if (look) lookIn = .12f;
            foreach (var g in gates)
            {
                if (!Close(g.at, 22f)) { g.inside = 0; continue; }
                if (g.ring)
                    for (int i = Due(ref g.debt, 5f, dt); i > 0; i--)
                    {
                        float a = Random.value * Mathf.PI * 2f;
                        Glint(new Vector3(g.at.x + Mathf.Cos(a) * T.RingD * .5f, g.at.y - 1f, g.at.z + Mathf.Sin(a) * T.RingD * .5f), Vector3.up * Random.Range(.4f, .9f), .15f, 1.3f, Glass);
                    }
                if (!look) continue;
                int n = WorkshopReach.Drivers(frame.TransformPoint(g.at), g.half, frame.rotation * g.turn).Count;
                if (n > g.inside) Sparkle(g.at, g.ring ? .6f : .9f, g.ring ? 14f : 20f);
                g.inside = n;
            }
        }

        // ------------------------------------------------------------------ ④ ⑤ the polishing arms

        void ArmsFx(double now, float dt)
        {
            for (int k = 0; k < arms.Length; k++)
            {
                var way = arms[k] != null ? arms[k].Way : null;
                if (way == null) continue;
                Vector3 on = way.Point(arms[k].S, out Vector3 along) + Vector3.down * T.RideUp;
                along.y = 0f;
                Vector3 right = Vector3.Cross(Vector3.up, along.normalized);
                float side = T.ArmSide(arms[k].Index, now), before = armSide[k];
                armSide[k] = side;
                if (!Close(on)) continue;
                float lift = T.ArmHang - Mathf.Sqrt(Mathf.Max(0f, T.ArmHang * T.ArmHang - side * side)), v = Mathf.Clamp((side - before) / dt, -4f, 4f);
                Vector3 pad = on + right * side + Vector3.up * lift;
                for (int i = Due(ref armDebt[k], 7f, dt); i > 0; i--)
                    Drop(pad + right * Random.Range(-.45f, .45f) + Vector3.down * .5f, right * v * .6f, pad.y - 6f, Polish, .1f);
                // flung out where it turns, a flash where it goes through the light
                if (Passed(now, T.ArmT * .5f, T.ArmT * (.25f - T.ArmPhase[arms[k].Index])))
                    for (int i = Many(12); i > 0; i--)
                        Drop(pad + right * Mathf.Sign(side) * .45f + Vector3.up * Random.Range(-.5f, .4f), right * Mathf.Sign(side) * Random.Range(1f, 3f) + Vector3.up * Random.Range(0f, 1.6f), pad.y - 6f, Polish, .13f);
                if (before != 0f && before * side < 0f) Sparkle(on, .5f, 10f, 0f);
            }
        }

        // ------------------------------------------------------------------ ③ the stone-saw carts

        void Carts(double now, float dt)
        {
            for (int c = 0; c < carts.Length; c++)
            {
                var f = carts[c];
                float u = (float)T.Mod(now + T.CartAt[c], T.CartT), x = T.CartX(c, now), z = T.CartZ[c];
                const float saw = T.CartLoad + T.CartGo, back = saw + T.CartSaw;
                float shake = u >= back - CartLead && u < back ? (u - back + CartLead) / CartLead : u < T.CartLoad && u > T.CartLoad - .3f ? .35f : 0f;
                if (f.model != null)
                {
                    // the model alone jolts (its body and what it pushes stay on the clock), harder until it goes
                    float a = shake * .035f, w = (float)T.Mod(now, 10.0);
                    f.model.localPosition = f.rest + new Vector3(Mathf.Sin(w * 71f) * a - shake * shake * .06f, Mathf.Abs(Mathf.Sin(w * 53f)) * a * .5f, Mathf.Sin(w * 89f) * a * .5f);
                    f.model.localRotation = f.turn * Quaternion.Euler(0f, 0f, Mathf.Sin(w * 61f) * shake * .5f);
                }
                var at = new Vector3(x, B.SawY, z);
                bool warns = Passed(now, T.CartT, back - CartLead - T.CartAt[c]), goes = Passed(now, T.CartT, back - T.CartAt[c]), stops = Passed(now, T.CartT, -T.CartAt[c]);
                if (!Close(at)) continue;
                if (u >= saw && u < back - CartLead)
                {
                    // the blade (its axis across) bites the stone's east end; what it throws goes west over the stone's top and off its sides
                    Vector3 bite = new Vector3(B.HallX1 - 1.75f, B.SawY + T.CartStoneTop + .35f, z);
                    for (int i = Due(ref f.sparkDebt, 70f, dt); i > 0; i--)
                        Spark(bite + new Vector3(Random.Range(-.1f, .4f), 0f, Random.Range(-.08f, .08f)), new Vector3(-Random.Range(1.5f, 6f), Random.Range(.4f, 3.4f), Random.Range(-2.6f, 2.6f)), 1f, .06f);
                    for (int i = Due(ref f.dustDebt, 7f, dt); i > 0; i--)
                        Puff(bite + Random.insideUnitSphere * .25f, new Vector3(-Random.Range(.6f, 1.8f), Random.Range(.1f, .8f), Random.Range(-.6f, .6f)), .9f, 1.6f, StoneDust);
                    for (int i = Due(ref f.waterDebt, 14f, dt); i > 0; i--)
                        Drop(bite + Random.insideUnitSphere * .15f, new Vector3(-Random.Range(.5f, 2.5f), Random.Range(.5f, 2f), Random.Range(-1.2f, 1.2f)), B.SawY, Water, .06f);
                }
                if (warns)   // the chain snaps taut towards the lip
                {
                    for (int i = Many(5); i > 0; i--) Glint(new Vector3(x - T.CartLen * .5f - Random.Range(0f, 2.5f), B.SawY + .15f, z), Vector3.zero, .3f, .3f, Glass);
                    Wheels(at, -1f, 5f, .5f);
                }
                if (shake > 0f)
                    for (int i = Due(ref f.shakeDebt, 70f * shake, dt); i > 0; i--)
                    {
                        // off the stone's sides and the end that comes first
                        float side = Random.value < .5f ? -1f : 1f;
                        bool end = Random.value < .4f;
                        Vector3 from = end ? new Vector3(x - T.CartStoneHalf - .1f, 0f, z + Random.Range(-.8f, .8f)) : new Vector3(x + Random.Range(-1f, 1f) * T.CartStoneHalf, 0f, z + side * 1.05f);
                        from.y = B.SawY + Random.Range(T.CartClear + .2f, T.CartStoneTop);
                        Chip(from, (end ? Vector3.left : Vector3.forward * side) * Random.Range(.3f, 1f), B.SawY, StoneBit, .12f);
                        if (i % 4 == 0) Puff(from, Vector3.down * .4f + (end ? Vector3.left : Vector3.forward * side) * .4f, .5f, .8f, StoneDust);
                    }
                bool runs = u >= T.CartLoad && u < saw || u >= back;
                float way = u >= back ? -1f : 1f;
                if (goes) Wheels(at, -1f, 7f, 1.6f);
                if (runs)
                    for (int i = Due(ref f.runDebt, u >= back ? 30f : 12f, dt); i > 0; i--)
                        Puff(at + new Vector3(way * T.CartLen * .45f, .15f, (Random.value < .5f ? -1f : 1f) * T.CartDepth * .45f), new Vector3(-way * .5f, .3f, Random.Range(-.4f, .4f)), .8f, 1f, Dust);
                if (stops)
                {
                    Wheels(at, -1f, 8f, 1.4f);
                    for (int i = Many(6); i > 0; i--) Chip(at + new Vector3(Random.Range(-2f, 2f), 1f, Random.Range(-1f, 1f)), Vector3.left * 1.2f, B.SawY, StoneBit, .11f);
                }
            }
        }

        void Wheels(Vector3 cart, float way, float n, float speed)
        {
            for (int i = Many(n); i > 0; i--)
                Puff(cart + new Vector3(way * T.CartLen * .5f, .15f, Random.Range(-.5f, .5f) * T.CartDepth), new Vector3(way * speed, .35f, Random.Range(-.5f, .5f)), .7f, 1.2f, Dust);
        }

        // ------------------------------------------------------------------ ⑤ the grindstones

        RoyalJewelWorkshopWater water;
        bool waterSought;

        void Stones(float dt)
        {
            const float r = T.StoneD * .5f, sink = 50f;   // degrees from its top to the water, either side
            if (water == null && !waterSought) { waterSought = true; water = GetComponent<RoyalJewelWorkshopWater>(); }
            if (water != null) return;                    // the solved water throws its own (JW_WaterSWE.compute)
            for (int k = 0; k < T.StoneN; k++)
            {
                Vector2 p = T.StoneAt(k), w = T.StoneWay(k);
                Vector3 middle = new Vector3(p.x, B.GrindY + T.StoneOver - r, p.y);
                if (!Close(middle, 20f)) continue;
                float runs = Mathf.Sign(T.TopAlong(k));
                Vector3 way = new Vector3(w.x, 0f, w.y) * runs, across = Vector3.Cross(Vector3.up, way);
                const float level = B.GrindY - .45f;
                // up out of the water on the side it comes from, let go along its rim
                for (int i = Due(ref stoneDebt[k], 40f, dt); i > 0; i--)
                {
                    float a = Random.Range(8f, sink) * Mathf.Deg2Rad;
                    Vector3 rim = Vector3.up * Mathf.Cos(a) - way * Mathf.Sin(a), along = way * Mathf.Cos(a) + Vector3.up * Mathf.Sin(a);
                    Drop(middle + rim * (r + .03f) + across * Random.Range(-.5f, .5f) * T.StoneW, along * Random.Range(1.3f, 2.9f) + rim * Random.Range(.1f, .6f), level, Water, .12f);
                    if (Random.value < .1f) Puff(middle + rim * (r + .05f) + across * Random.Range(-.4f, .4f) * T.StoneW, along * 1.2f, .55f, .8f, Mist);
                }
                // and into it on the other
                for (int i = Due(ref stoneIn[k], 16f, dt); i > 0; i--)
                {
                    Vector3 rim = Vector3.up * Mathf.Cos(sink * Mathf.Deg2Rad) + way * Mathf.Sin(sink * Mathf.Deg2Rad);
                    Drop(middle + rim * r + across * Random.Range(-.5f, .5f) * T.StoneW, way * Random.Range(.4f, 1.2f) + Vector3.up * Random.Range(.8f, 1.7f), level, Water, .085f);
                }
            }
        }

        // ------------------------------------------------------------------ ⑥ ⑦ the prisms' frames

        void Prisms(float dt)
        {
            if (prisms == null) return;
            for (int k = 0; k < frames.Length && k < prisms.Count; k++)
            {
                var f = frames[k];
                f.was = f.tipped;
                f.tipped = prisms.Tipped(k);
                Vector3 floor = prisms.FrameFloor(k), way = prisms.Outward(k), hinge = floor - way * B.CatchOut * .5f;
                bool right = prisms.RightOf(k / PrismFrames.PerPrism) == k % PrismFrames.PerPrism;
                bool close = Close(floor);
                // somebody in a wrong one (every PC sees them there): it holds for T.TipS more
                bool inside = close && !right && !f.tipped &&
                              WorkshopReach.Drivers(frame.TransformPoint(floor + Vector3.up * .9f), new Vector3(1.1f, .9f, .55f), frame.rotation * Quaternion.LookRotation(way)).Count > 0;
                f.inFor = inside ? Mathf.Max(0f, f.inFor) + dt : -1f;
                float shake = inside ? Mathf.Clamp01(.35f + f.inFor / T.TipS * .65f) : 0f;
                if (f.model != null)
                {
                    // the model alone rattles on its catch (the side by the wall; it tips about its outer edge), under 3 cm at the feet
                    float w = Mathf.Repeat(Time.time, 10f);
                    var sag = Quaternion.AngleAxis(shake * (.45f + Mathf.Sin(w * 67f) * .35f), Vector3.Cross(Vector3.up, way));
                    f.model.localRotation = sag * f.turn;
                    f.model.localPosition = f.rest + new Vector3(Mathf.Sin(w * 83f), 0f, Mathf.Sin(w * 59f)) * shake * .012f;
                }
                if (!close) continue;
                Vector3 across = Vector3.Cross(Vector3.up, way);
                if (inside)
                    for (int i = Due(ref f.debt, 40f * shake, dt); i > 0; i--)
                    {
                        Vector3 at = hinge + across * Random.Range(-.5f, .5f) * B.CatchW + Vector3.up * Random.Range(-.1f, .1f);
                        if (i % 3 == 0) Puff(at, Vector3.down * .5f + way * .3f, .4f, .9f, Dust);
                        else Chip(at, way * Random.Range(0f, .8f) + Vector3.up * .3f, floor.y - 5f, Stone, .1f);
                    }
                if (f.tipped && !f.was)
                {
                    for (int i = Many(12); i > 0; i--) Puff(floor + across * Random.Range(-1.1f, 1.1f), way * Random.Range(.5f, 1.8f) + Vector3.down * Random.Range(.2f, 1.2f), .9f, 1.4f, StoneDust);
                    for (int i = Many(14); i > 0; i--) Chip(floor + across * Random.Range(-1.1f, 1.1f), way * Random.Range(.5f, 2.2f) + Vector3.up * Random.value, floor.y - 7f, Stone, .14f);
                    for (int i = Many(12); i > 0; i--) Spark(hinge + across * (Random.value < .5f ? -1f : 1f) * B.CatchW * .5f, way * Random.Range(.5f, 2f) + Random.insideUnitSphere * 1.5f);
                }
            }
            for (int p = 0; p < 2; p++)
            {
                bool lit = prisms.Lit(p);
                if (lit && !prismLit[p])
                {
                    Vector3 at = prisms.FrameFloor(p * PrismFrames.PerPrism + prisms.RightOf(p)) + Vector3.up * 1.6f;
                    if (Close(at)) Sparkle(at, 1.2f, 26f);
                }
                prismLit[p] = lit;
            }
        }

        // ------------------------------------------------------------------ the hall's air: stone dust hanging in it round the camera

        void Air(float dt)
        {
            if (eye == null || eyeAt.x < B.HallX0 || eyeAt.x > B.HallX1 || eyeAt.z < -8f || eyeAt.z > B.HallZ1 + 4f) return;
            for (int i = Due(ref airDebt, 3f, dt); i > 0; i--)
            {
                Vector3 at = eyeAt + new Vector3(Random.Range(-9f, 9f), Random.Range(-2f, 4f), Random.Range(-9f, 9f));
                if ((at - eyeAt).sqrMagnitude < 6f) continue;
                Glint(at, Random.insideUnitSphere * .12f + Vector3.down * .05f, .035f, 4.5f, new Color(.55f, .53f, .48f, 1f));
            }
        }
    }
}
