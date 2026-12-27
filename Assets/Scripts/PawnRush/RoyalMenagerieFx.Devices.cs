using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Random = UnityEngine.Random;
using T = ChessFight.PawnRush.RoyalMenagerieTimes;

namespace ChessFight.PawnRush
{
    // R1121 12-27 - what each animal of the menagerie does to its floor and its air (RoyalMenagerieFx.cs: the list of it).
    public sealed partial class RoyalMenagerieFx
    {
        const string Folder = "RoyalMenagerie/Fx/";
        const float ShadeEdge = .8f, WetEdge = .62f, DryT = 6f;
        const float Board = .045f;      // the elephants' chess board is 2.5 cm over the floor they stand on (rm_z2_elephants.py)

        static readonly int ColorId = Shader.PropertyToID("_Color"), SoftId = Shader.PropertyToID("_Soft"), FromId = Shader.PropertyToID("_From"),
                            WetId = Shader.PropertyToID("_Wet"), DryId = Shader.PropertyToID("_Dry"), SeedId = Shader.PropertyToID("_Seed");
        static readonly Color ShadeColor = new Color(.20f, .25f, .37f, 1f);      // what the sky lights with the sun gone

        // a foot, told down by how it moves
        sealed class Foot { public Transform bone; public bool down, known; public Vector3 was; public float low = 99f, moved; }

        sealed class Elephant
        {
            public HuntingElephant device;
            public ElephantMotion motion;
            public Transform tip, tipBefore;
            public readonly Foot[] feet = new Foot[4];
            public Renderer shade;
            public Material mat;
            public HuntingElephant.Does did;
            public double acted = double.NaN;
            public float dustDue, strawDue, blowDue, dark;
        }

        sealed class Crocodile { public BridgeCrocodile device; public BridgeCrocodile.Does did; public Patch patch; public float dropDue; public bool stood; }
        sealed class Patch { public Renderer quad; public Material mat; public float wet, dried; public bool held; }
        sealed class Kangaroo { public PouchKangaroo device; public float phase = -1f; }
        sealed class Giraffe { public GiraffeMotion motion; public float phase = -1f, chewDue; }

        readonly List<Elephant> elephants = new List<Elephant>();
        readonly List<Crocodile> crocodiles = new List<Crocodile>();
        readonly List<Patch> patches = new List<Patch>();
        readonly List<Kangaroo> kangaroos = new List<Kangaroo>();
        readonly List<Giraffe> giraffes = new List<Giraffe>();
        readonly List<(OrangutanHand hand, bool[] judged)> hands = new List<(OrangutanHand, bool[])>();
        RoyalMenagerieSand sand;
        Mesh quad;

        public int Warned { get; private set; }      // grabs and bites whose warning was drawn here (the check's)
        public int Landed { get; private set; }      // hops, and hands laid down

        void FindDevices()
        {
            var shade = Resources.Load<Shader>(Folder + "RM_TrunkShade");
            var wet = Resources.Load<Shader>(Folder + "RM_WetPatch");
            quad = Quad();
            made.Add(quad);
            var motions = frame.GetComponentsInChildren<ElephantMotion>(true);
            foreach (var d in frame.GetComponentsInChildren<HuntingElephant>(true))
            {
                var e = new Elephant { device = d, did = d.Doing, acted = d.ActionAt };
                foreach (var m in motions) if (m.Device == d) e.motion = m;
                if (e.motion != null && e.motion.Model != null)
                    foreach (var t in e.motion.Model.GetComponentsInChildren<Transform>(true))
                    {
                        int k = Array.IndexOf(FootNames, t.name);
                        if (k >= 0 && e.feet[k] == null) e.feet[k] = new Foot { bone = t };
                        else if (t.name == "trunk_tip") e.tip = t;
                        else if (t.name == "trunk_09") e.tipBefore = t;
                    }
                if (shade != null && shade.isSupported)
                {
                    e.mat = New(shade);
                    e.mat.SetFloat("_Edge", ShadeEdge);
                    e.shade = Flat("RM elephant's trunk shade", e.mat, T.GrabR / ShadeEdge);
                    d.RingElsewhere = true;
                }
                elephants.Add(e);
            }
            bool wets = wet != null && wet.isSupported;
            foreach (var d in frame.GetComponentsInChildren<BridgeCrocodile>(true))
            {
                crocodiles.Add(new Crocodile { device = d, did = d.Doing });
                d.RingElsewhere = wets;
                if (!wets) continue;
                for (int i = 0; i < 2; i++)        // as many as can be wet at once: a bite and the one before it, drying
                {
                    var m = New(wet);
                    m.SetFloat("_Edge", WetEdge);
                    m.SetFloat(SeedId, patches.Count);
                    patches.Add(new Patch { mat = m, quad = Flat("RM wet planks", m, T.CrocGripR / WetEdge) });
                }
            }
            foreach (var d in frame.GetComponentsInChildren<PouchKangaroo>(true)) kangaroos.Add(new Kangaroo { device = d });
            foreach (var m in frame.GetComponentsInChildren<GiraffeMotion>(true)) giraffes.Add(new Giraffe { motion = m });
            foreach (var h in frame.GetComponentsInChildren<OrangutanHand>(true)) hands.Add((h, new[] { h.Judged }));
            sand = frame.GetComponentInChildren<RoyalMenagerieSand>(true);
            if (sand != null) sand.Dusty = SandHaze;
        }

        static readonly string[] FootNames = { "hand_l", "hand_r", "foot_l", "foot_r" };

        Material New(Shader shader)
        {
            var m = new Material(shader) { name = shader.name };
            made.Add(m);
            return m;
        }

        // A flat quad about its middle, `half` m to each side.
        Renderer Flat(string label, Material m, float half)
        {
            var go = new GameObject(label);
            go.transform.SetParent(frame, false);
            go.transform.localScale = new Vector3(half, 1f, half);
            go.AddComponent<MeshFilter>().sharedMesh = quad;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.enabled = false;
            return r;
        }

        static Mesh Quad()
        {
            var m = new Mesh
            {
                name = "RM fx quad",
                vertices = new[] { new Vector3(-1f, 0f, -1f), new Vector3(-1f, 0f, 1f), new Vector3(1f, 0f, 1f), new Vector3(1f, 0f, -1f) },
                triangles = new[] { 0, 1, 2, 0, 2, 3 },
            };
            m.bounds = new Bounds(Vector3.zero, new Vector3(2f, .1f, 2f));
            return m;
        }

        Vector3 InFrame(Transform of, Vector3 p) => frame.InverseTransformPoint(of.TransformPoint(p));
        Vector3 WayInFrame(Transform of, Vector3 d) => frame.InverseTransformDirection(of.TransformDirection(d));
        static Vector3 Level(Vector3 v) { v.y = 0f; return v; }

        void Restart(double now)
        {
            foreach (var e in elephants) { e.did = e.device.Doing; e.acted = e.device.ActionAt; e.dark = 0f; }
            foreach (var c in crocodiles) { c.did = c.device.Doing; c.stood = false; if (c.patch != null) c.patch.held = false; c.patch = null; }
            foreach (var k in kangaroos) k.phase = -1f;
            foreach (var g in giraffes) g.phase = -1f;
        }

        // ------------------------------------------------------------------ ③ the elephants

        void Elephants(float dt)
        {
            foreach (var e in elephants)
            {
                var d = e.device;
                if (d == null || !d.isActiveAndEnabled) { if (e.shade != null) e.shade.enabled = false; continue; }
                var home = d.transform.parent;
                var does = d.Doing;
                float u = (float)(d.Clock - d.Since);
                Vector3 at = InFrame(home, d.RingAt), of = InFrame(home, d.At);
                bool close = Close(at), tracks = does == HuntingElephant.Does.Track, locks = does == HuntingElephant.Does.Lock;
                bool shuts = (does == HuntingElephant.Does.Hold || does == HuntingElephant.Does.Empty) && u < .3f;
                // the shade: it gathers as the trunk comes down to them
                float k = locks ? T.Ease(u / (T.LockT * .55f)) : shuts ? 1f : 0f;
                float want = tracks ? .78f * T.Ease(u / .35f) : locks ? Mathf.Lerp(.78f, 1f, k) : shuts ? 1f * (1f - T.Ease(u / .3f)) : 0f;
                e.dark = locks || shuts ? want : Mathf.MoveTowards(e.dark, want, dt * 2.5f);
                if (e.shade != null)
                {
                    bool shown = e.dark > .004f && close;
                    if (e.shade.enabled != shown) e.shade.enabled = shown;
                    if (shown)
                    {
                        if (tracks || locks || shuts) e.shade.transform.localPosition = at + Vector3.up * Board;
                        Vector3 from = Level(of - at).normalized;
                        e.mat.SetColor(ColorId, new Color(ShadeColor.r, ShadeColor.g, ShadeColor.b, e.dark));
                        e.mat.SetFloat(SoftId, Mathf.Lerp(.30f, .09f, k));
                        e.mat.SetVector(FromId, new Vector4(from.x, from.z, Mathf.Lerp(.25f, 1f, k), 0f));
                    }
                }
                if (close && (tracks || locks)) BreatheIn(e, at, locks, u, dt);
                if (does != e.did && locks) Warned++;
                if (close && does != e.did && (does == HuntingElephant.Does.Hold || does == HuntingElephant.Does.Empty))
                {
                    // shut: what it drew in goes out again, more of it if there is nobody there
                    bool empty = does == HuntingElephant.Does.Empty;
                    Vector3 middle = InFrame(home, d.ClosedAt);
                    middle.y = at.y;
                    Ring(middle, .35f, empty ? 12f : 8f, .5f, 1.5f, Floor);
                    for (int i = Many(empty ? 9f : 5f); i > 0; i--)
                    {
                        Vector2 r = Random.insideUnitCircle.normalized;
                        Chip(middle + new Vector3(r.x, 0f, r.y) * .3f + Vector3.up * .15f, new Vector3(r.x * Random.Range(.6f, 1.8f), Random.Range(.8f, 2.2f), r.y * Random.Range(.6f, 1.8f)), at.y, Straw, .11f);
                    }
                }
                e.did = does;
                // the trumpet: its breath out of the trunk's end
                float trumpet = u - (T.LiftT + T.StareT + T.PullT);
                if (close && does == HuntingElephant.Does.Hold && trumpet > .25f && trumpet < 1.2f && e.tip != null && e.tipBefore != null)
                    for (int i = Due(ref e.blowDue, 26f, dt); i > 0; i--)
                    {
                        Vector3 way = frame.InverseTransformDirection(e.tip.position - e.tipBefore.position).normalized;
                        Puff(frame.InverseTransformPoint(e.tip.position) + way * .1f, way * Random.Range(1.8f, 3.2f) + Random.insideUnitSphere * .5f, .42f, .7f, Breath);
                    }
                if (e.motion != null && Close(of)) Steps(e, of.y, dt);
            }
        }

        // In over the floor to the middle, there just as the trunk shuts.
        void BreatheIn(Elephant e, Vector3 at, bool locks, float u, float dt)
        {
            float left = locks ? T.LockT - u : .8f;
            if (left < .1f) return;
            for (int i = Due(ref e.dustDue, locks ? 58f : 7f, dt); i > 0; i--)
            {
                Vector2 r = Random.insideUnitCircle.normalized * (T.GrabR * Random.Range(.72f, 1f));
                Vector3 from = at + new Vector3(r.x, .10f, r.y), to = at + new Vector3(r.x * .10f, .28f, r.y * .10f);
                float life = left * Random.Range(.75f, 1f);
                // round as it comes in, not straight
                Vector3 go = (to - from) / life, side = new Vector3(-go.z, 0f, go.x) * .22f;
                One(drawn, from, locks ? go + side : go * .55f + side * .4f, Random.Range(.30f, .46f), life, Floor);
            }
            for (int i = Due(ref e.strawDue, locks ? 46f : 5f, dt); i > 0; i--)
            {
                Vector2 r = Random.insideUnitCircle.normalized * (T.GrabR * Random.Range(.5f, 1f));
                Vector3 from = at + new Vector3(r.x, .04f, r.y), to = at + new Vector3(r.x * .06f, .45f, r.y * .06f);
                float life = left * Random.Range(.8f, 1f);
                Vector3 go = (to - from) / life, side = new Vector3(-go.z, 0f, go.x) * .22f;
                One(air, from, locks ? go + side : go * .45f, Random.Range(.09f, .17f), life, Straw, .22f);
            }
        }

        // Dust off a foot as it comes down.
        void Steps(Elephant e, float floor, float dt)
        {
            foreach (var f in e.feet)
            {
                if (f == null || f.bone == null) continue;
                Vector3 p = frame.InverseTransformPoint(f.bone.position), v = (p - f.was) / dt;
                bool jumped = !f.known || (p - f.was).sqrMagnitude > 1f;
                f.was = p;
                f.known = true;
                f.low = Mathf.Min(f.low, p.y);
                bool was = f.down;
                f.down = was ? p.y < f.low + .10f : p.y < f.low + .035f;
                if (jumped) continue;
                if (!f.down) { f.moved = Mathf.Max(f.moved, Level(v).magnitude); continue; }
                if (!was && f.moved > .6f) Ring(new Vector3(p.x, floor, p.z), .38f, Mathf.Lerp(2f, 5f, f.moved / 4f), .42f, .5f, Floor);
                f.moved = 0f;
            }
        }

        // ------------------------------------------------------------------ ⑤ the crocodiles under the bridge

        void Crocodiles(float dt)
        {
            foreach (var c in crocodiles)
            {
                var d = c.device;
                if (d == null || !d.isActiveAndEnabled) continue;
                var home = d.transform.parent;
                var does = d.Doing;
                float u = (float)(d.Clock - d.Since);
                bool rears = does == BridgeCrocodile.Does.Lock, bites = does == BridgeCrocodile.Does.Bite;
                Vector3 at = InFrame(home, d.RingNow(d.Clock));
                bool close = Close(at);
                if (rears && does != c.did)
                {
                    Release(c);
                    c.patch = Free();
                    c.stood = false;
                    Warned++;
                }
                bool stands = bites || rears && u >= T.CrocFollowT;
                if (c.patch != null && (rears || bites))
                {
                    c.patch.wet = Mathf.MoveTowards(c.patch.wet, stands ? 1f : .7f, dt * (stands ? 9f : 6f));
                    c.patch.quad.transform.localPosition = at + Vector3.up * .025f;
                }
                if (close && (rears || bites))
                {
                    if (stands && !c.stood)
                        for (int i = Many(24f); i > 0; i--) Spurt(at, 1f);
                    for (int i = Due(ref c.dropDue, stands ? 48f : 26f, dt); i > 0; i--) Spurt(at, stands ? .8f : .5f);
                }
                c.stood = stands;
                if (!rears && !bites && c.patch != null) Release(c);
                c.did = does;
            }
            foreach (var p in patches)
            {
                if (!p.held && p.wet > 0f)
                {
                    p.dried += dt / DryT;
                    if (p.dried >= 1f) p.wet = 0f;
                }
                bool shown = p.wet > .01f && Close(p.quad.transform.localPosition);
                if (p.quad.enabled != shown) p.quad.enabled = shown;
                if (!shown) continue;
                p.mat.SetFloat(WetId, p.wet);
                p.mat.SetFloat(DryId, Mathf.Clamp01(p.dried));
            }
        }

        // Water up between the planks.
        void Spurt(Vector3 at, float hard)
        {
            Vector2 r = Random.insideUnitCircle * T.CrocGripR;
            Drop(at + new Vector3(r.x, .03f, r.y), new Vector3(r.x * 1.1f, Random.Range(.8f, 2.3f) * hard + .4f, r.y * 1.1f), at.y, .058f);
        }

        static void Release(Crocodile c)
        {
            if (c.patch != null) c.patch.held = false;
            c.patch = null;
        }

        // The driest of those nobody holds.
        Patch Free()
        {
            Patch best = null;
            foreach (var p in patches)
                if (!p.held && (best == null || p.wet <= 0f && best.wet > 0f || p.wet > 0f == best.wet > 0f && p.dried > best.dried)) best = p;
            if (best == null) return null;
            best.held = true;
            best.wet = best.dried = 0f;
            return best;
        }

        // ------------------------------------------------------------------ ④ the kangaroos

        void Kangaroos(double now)
        {
            foreach (var k in kangaroos)
            {
                if (k.device == null) continue;
                int i = k.device.Index;
                float phase = T.RooPhase(i, k.device.Clock), from = k.phase;
                k.phase = phase;
                if (from < 0f) continue;
                var stances = KangarooTable.Stances[i];
                for (int s = 0; s < stances.Length; s++)
                {
                    bool lands = Between(from, phase, stances[s].Land), goes = Between(from, phase, stances[s].Off);
                    if (!lands && !goes) continue;
                    var other = lands ? stances[(s + stances.Length - 1) % stances.Length] : stances[(s + 1) % stances.Length];
                    Vector3 at = InFrame(k.device.transform.parent, stances[s].At), way = Level(InFrame(k.device.transform.parent, other.At) - at);
                    // (0 turning on the spot, 1 up or down the tier)
                    float far = Mathf.Clamp01(way.magnitude / 8f);
                    Landed++;
                    if (!Close(at)) continue;
                    if (lands)
                    {
                        Ring(at, .30f, Mathf.Lerp(3f, 16f, far), Mathf.Lerp(.36f, .90f, far), Mathf.Lerp(.5f, 1.9f, far), Earth);
                        for (int n = Many(9f * far); n > 0; n--)
                        {
                            Vector2 r = Random.insideUnitCircle.normalized;
                            Chip(at + new Vector3(r.x, 0f, r.y) * .3f + Vector3.up * .05f, new Vector3(r.x * Random.Range(.5f, 1.6f), Random.Range(.8f, 2.2f), r.y * Random.Range(.5f, 1.6f)), at.y, Straw, .09f);
                        }
                    }
                    else
                        for (int n = Many(Mathf.Lerp(2f, 9f, far)); n > 0; n--)       // kicked back, away from where it goes
                            Puff(at + Random.insideUnitSphere * .2f + Vector3.up * .15f, -way.normalized * Random.Range(.4f, 1.6f) * (.3f + far) + Vector3.up * .25f + Random.insideUnitSphere * .25f, Mathf.Lerp(.32f, .5f, far), .9f, Earth);
                }
            }
        }

        // ------------------------------------------------------------------ the giraffes

        void Giraffes(float dt)
        {
            foreach (var g in giraffes)
            {
                var m = g.motion;
                if (m == null || !m.Live || m.Pose == null) continue;
                float phase = m.Phase, from = g.phase;
                g.phase = phase;
                if (from < 0f || Mathf.Abs(phase - from) > 1f) continue;
                Vector3 mouth = frame.InverseTransformPoint(m.MouthTip);
                if (!Close(mouth)) continue;
                float age = T.GirBiteAge(m.Index, phase, m.Pose.Cycle), before = T.GirBiteAge(m.Index, from, m.Pose.Cycle), up = T.GirDown;
                // torn off (as its sprig shows: PlaceSprig), and pulled out of the rack as the neck comes up
                if (before < .38f && age >= .38f && age < .6f) Leaves(mouth, 4f, .5f);
                if (from < up - .1f && phase >= up - .1f) Leaves(mouth, 7f, .9f);
                if (m.Pose.Chew > .5f)
                    for (int i = Due(ref g.chewDue, 1.6f, dt); i > 0; i--) Leaves(mouth, 1f / Mathf.Max(Amount, .1f), .15f);
            }
        }

        void Leaves(Vector3 at, float n, float push)
        {
            for (int i = Many(n); i > 0; i--)
                One(leaves, at + Random.insideUnitSphere * .12f, Random.insideUnitSphere * push + Vector3.down * .1f, Random.Range(.09f, .17f), Random.Range(1.8f, 2.8f), Leaf, .3f);
        }

        // ------------------------------------------------------------------ ⑥ the orangutans' hands, ⑤ the beach

        void Orangutans()
        {
            foreach (var (hand, judged) in hands)
            {
                if (hand == null) continue;
                bool laid = hand.Judged && !judged[0];
                judged[0] = hand.Judged;
                if (!laid) continue;
                Landed++;
                Vector3 at = InFrame(hand.transform.parent, hand.Drop);
                if (Close(at)) Ring(at, .55f, 7f, .38f, .7f, Floor);
            }
        }

        void SandHaze(Vector3 world, float hard)
        {
            if (hard < .4f || Random.value > hard * .6f) return;
            Vector3 at = frame.InverseTransformPoint(world);
            if (Close(at)) Puff(at + Vector3.up * .08f, Random.insideUnitSphere * .2f + Vector3.up * .15f, .34f + .2f * hard, .9f, Sand);
        }
    }
}
