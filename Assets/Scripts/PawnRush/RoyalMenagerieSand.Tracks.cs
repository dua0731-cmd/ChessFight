using System;
using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;
using T = ChessFight.PawnRush.RoyalMenagerieTimes;

namespace ChessFight.PawnRush
{
    // R1121 12-27 - what steps into the crabs' beach (RoyalMenagerieSand.cs): the crabs' feet as they are drawn this frame, and
    // whatever of a pawn comes down on it. Each presses its print into a map over the beach (RM_SandTracks.compute, 2.5 cm
    // cells) and throws up some sand (RM_SandKick.shader). The prints' walls slump and they fill in some twenty seconds.
    public sealed partial class RoyalMenagerieSand
    {
        const int CellsX = 320, CellsZ = 736, MostTreads = 48, MendEvery = 3;
        const float FillT = 20f, Deepest = .032f, Highest = .016f, PastT = 14f;

        // a crab's foot
        sealed class Tip { public Transform tip, knuckle; public bool down, known; public Vector3 was, printed; public float pressed, low = 99f, moved; }
        sealed class Walker { public CrabMotion motion; public BeachCrab crab; public readonly Tip[] tips = new Tip[CrabGrip.Legs]; }
        // of a pawn: a foot, its hips, chest or head
        sealed class Limb { public ICharacterDriver of; public Limb other; public float side; public Rigidbody body; public Collider shape; public bool foot, down; public Vector3 at, ahead, stepped, was; public float stamped, steppedAt, falls; }

        ComputeShader tread;
        RenderTexture tracks;
        int clear, mend, press, sinceMend, next, left;
        float lookAgain, lastTread = -99f, mendDt;
        bool away = true;
        double began;
        readonly Vector4[] kickAt = new Vector4[Kicks], kickGo = new Vector4[Kicks];
        readonly List<Walker> walkers = new List<Walker>();
        readonly Dictionary<Rigidbody, Limb> limbs = new Dictionary<Rigidbody, Limb>();
        readonly List<Rigidbody> gone = new List<Rigidbody>();

        public int CrabSteps { get; private set; }     // prints of the crabs' feet, of pawns' feet, throws of sand
        public int PawnSteps { get; private set; }
        public int Throws { get; private set; }
        public Action<Vector3, float> Dusty;           // where (world) and how hard sand was thrown: the haze over it (RoyalMenagerieFx)
        float Clock => (float)(Time.timeAsDouble - began);

        void InitTracks()
        {
            began = Time.timeAsDouble - 10.0;
            var compute = Resources.Load<ComputeShader>(Folder + "RM_SandTracks");
            Texture map = Texture2D.blackTexture;                       // (0: nobody has been here)
            if (compute != null && compute.HasKernel("Tread") && compute.IsSupported(compute.FindKernel("Tread")) &&
                SystemInfo.SupportsRandomWriteOnRenderTextureFormat(RenderTextureFormat.RFloat))
            {
                tread = Instantiate(compute);
                clear = tread.FindKernel("Clear"); mend = tread.FindKernel("Mend"); press = tread.FindKernel("Tread");
                tracks = new RenderTexture(CellsX, CellsZ, 0, RenderTextureFormat.RFloat, RenderTextureReadWrite.Linear)
                { name = "RM beach tracks", enableRandomWrite = true, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
                Wipe();
                map = tracks;
            }
            else Debug.LogWarning("[왕실 동물원 모래] Resources/" + Folder + "RM_SandTracks 셰이더가 없거나 안 됨: 발자국이 남지 않음");
            foreach (var m in new[] { sand, grains, kick }) m.SetTexture("_Tracks", map);
        }

        void Wipe()
        {
            tracks.Create();
            foreach (int k in new[] { clear, mend, press }) tread.SetTexture(k, "_Tracks", tracks);
            tread.Dispatch(clear, CellsX / 8, CellsZ / 8, 1);
        }

        // Who is about: looked for once a second while somebody watches.
        void Look()
        {
            if (walkers.Count == 0)
                foreach (var m in transform.parent.GetComponentsInChildren<CrabMotion>(true))
                {
                    var crab = m.GetComponentInParent<BeachCrab>();
                    if (crab == null) continue;
                    var w = new Walker { motion = m, crab = crab };
                    for (int i = 0; i < w.tips.Length; i++) w.tips[i] = new Tip { tip = m.Bone(CrabGrip.LegBone(i, "tip")), knuckle = m.Bone(CrabGrip.LegBone(i, "dactyl")) };
                    walkers.Add(w);
                }
            foreach (var body in FindObjectsByType<Rigidbody>(FindObjectsSortMode.None))
            {
                if (limbs.ContainsKey(body)) continue;
                bool foot = body.name.StartsWith("Foot_", StringComparison.Ordinal);
                if (!foot && body.name != "Hips" && body.name != "Chest" && body.name != "Head") continue;
                var of = body.GetComponentInParent<ICharacterDriver>();
                if (of == null) continue;
                Collider shape = null;
                foreach (var c in body.GetComponentsInChildren<Collider>())
                    if (!c.isTrigger && c.attachedRigidbody == body) { shape = c; break; }
                if (shape == null) continue;
                var made = new Limb { of = of, side = !foot ? 0f : body.name.EndsWith("L", StringComparison.Ordinal) ? -1f : 1f, body = body, shape = shape, foot = foot };
                if (foot)
                    foreach (var kv in limbs)
                        if (kv.Value.foot && ReferenceEquals(kv.Value.of, of)) { made.other = kv.Value; kv.Value.other = made; }
                limbs[body] = made;
            }
            gone.Clear();
            foreach (var kv in limbs) if (kv.Key == null || kv.Value.shape == null) gone.Add(kv.Key);
            foreach (var g in gone) limbs.Remove(g);
        }

        void Feet(float dt)
        {
            if (tread != null && !tracks.IsCreated()) Wipe();
            if (Time.time >= lookAgain) { lookAgain = Time.time + 1f; Look(); }
            mendDt += dt;
            if (tread != null && ++sinceMend >= MendEvery)
            {
                if (Time.time - lastTread < FillT + 2f)
                {
                    tread.SetVector("_Mending", new Vector4(Deepest / FillT, Highest / FillT, mendDt, Mathf.Clamp01(mendDt * 3f)));
                    tread.Dispatch(mend, CellsX / 8, CellsZ / 8, 1);
                }
                sinceMend = 0;
                mendDt = 0f;
            }
            left = MostTreads;
            if (away && walkers.Count > 0) { away = false; Before(); }
            foreach (var w in walkers) Crab(w, dt);
            foreach (var kv in limbs) Pawn(kv.Value, dt);
            kick.SetVectorArray("_KickAt", kickAt);
            kick.SetVectorArray("_KickGo", kickGo);
        }

        // Nobody watched until now: the prints the walk has left over the last PastT seconds, the older the fainter.
        void Before()
        {
            if (tread == null) return;
            foreach (var w in walkers)
            {
                double now = w.crab.Clock;
                Quaternion turn = w.crab.transform.rotation;
                Vector3 start = w.crab.FileAt(now) - turn * new Vector3(0f, 0f, T.CrabShift(now));
                for (int leg = 0; leg < CrabGrip.Legs; leg++)
                {
                    long last = long.MinValue;
                    for (double t = now - PastT; t < now; t += .1)
                    {
                        if (!CrabGrip.StandsAt(w.crab.Index, leg, t, out Vector3 spot)) continue;
                        CrabGrip.LegAt(w.crab.Index, leg, t, out long stand, out _);
                        if (stand == last) continue;
                        last = stand;
                        Vector3 p = transform.InverseTransformPoint(start + turn * spot), out_ = transform.InverseTransformDirection(turn * CrabGrip.LegSpot(leg));
                        if (BedAt(p).y > 0f) Stamp(p, Flat(out_), Print(1f - (float)(now - t) / FillT), 32);
                    }
                }
            }
            lastTread = Time.time;
        }

        static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v.sqrMagnitude > 1e-6f ? v.normalized : Vector3.forward;
        }

        // A crab's print: the hard point of its leg, slanted out.
        static Vector4 Print(float fresh) => new Vector4(.105f, .062f, Deepest * fresh, Highest * fresh);

        void Crab(Walker w, float dt)
        {
            if (w.motion == null || w.crab == null) return;
            Vector3 middle = transform.InverseTransformPoint(w.crab.transform.position);
            for (int i = 0; i < w.tips.Length; i++)
            {
                var f = w.tips[i];
                if (f.tip == null) continue;
                Vector3 p = transform.InverseTransformPoint(f.tip.position), v = (p - f.was) / dt;
                bool jumped = !f.known || (p - f.was).sqrMagnitude > .25f;      // drawn again after a while, or the clock moved
                f.was = p;
                f.known = true;
                f.low = Mathf.Min(f.low, p.y);
                bool was = f.down;
                float slides = new Vector2(v.x, v.z).magnitude;
                f.down = was ? p.y < f.low + .06f && slides < 1.6f : p.y < f.low + .035f && slides < 1.1f;
                if (jumped) { f.down = p.y < f.low + .035f; if (f.down) f.printed = p; continue; }
                var bedHere = BedAt(p);
                if (f.down)
                {
                    if (bedHere.y <= 0f) continue;
                    if (was && (p - f.printed).sqrMagnitude < .0025f && Time.time - f.pressed < .35f) continue;
                    Vector3 out_ = f.knuckle != null ? p - transform.InverseTransformPoint(f.knuckle.position) : p - middle;
                    Stamp(p, Flat(out_), Print(1f), 16);
                    f.printed = p;
                    f.pressed = lastTread = Time.time;
                    if (was) continue;
                    CrabSteps++;
                    // down: sand out all round, more the way it was going
                    float hard = Mathf.Clamp(.45f + .16f * f.moved, .4f, 1f);
                    Throw(new Vector3(p.x, bedHere.x, p.z), new Vector3(v.x, 0f, v.z) * .10f, hard);
                    f.moved = 0f;
                    continue;
                }
                f.moved = Mathf.Max(f.moved, v.magnitude);
                // up: what lay on it runs off, carried a little the way it goes
                if (was && bedHere.y > 0f) Throw(new Vector3(p.x, bedHere.x + .015f, p.z), new Vector3(Mathf.Clamp(v.x, -2f, 2f), Mathf.Clamp(v.y, 0f, 2f), Mathf.Clamp(v.z, -2f, 2f)) * .32f, .3f);
            }
        }

        void Pawn(Limb l, float dt)
        {
            if (l.body == null || l.shape == null) return;
            Vector3 middle = transform.InverseTransformPoint(l.body.position);
            if (Mathf.Abs(middle.x) > HalfX + 1f || Mathf.Abs(middle.z) > HalfZ + 1f || middle.y < -1f || middle.y > 4f) { l.down = false; l.was = middle; return; }
            var b = l.shape.bounds;
            Vector3 sole = transform.InverseTransformPoint(new Vector3(b.center.x, b.min.y, b.center.z));
            float fell = (l.was.y - middle.y) / dt;
            l.was = middle;
            var bedHere = BedAt(sole);
            bool was = l.down;
            l.down = bedHere.y > 0f && sole.y > -.4f && sole.y < (l.foot ? was ? .085f : .055f : bedHere.x);
            if (!l.down) { l.falls = Mathf.Max(l.falls * .9f, fell); return; }
            float moved = Vector3.Distance(sole, l.at);
            if (left <= 0) return;
            // a foot gliding along makes one print after another, clear of the other foot's; whatever stands keeps its print open
            bool crowded = l.foot && moved > .15f && l.other != null && Time.time - l.other.steppedAt < 2f && Vector3.Distance(sole, l.other.at) < .20f;
            if (was && (moved < (l.foot ? .40f : .03f) || crowded))
            {
                if (Time.time - l.stamped < .4f || moved > .1f && l.foot) return;
                Stamp(l.at, l.ahead, Shape(l), 40);
                l.stamped = lastTread = Time.time;
                return;
            }
            // the toes point the way it goes (a foot's own axes turn with the ankle); standing still, the way it last went
            float took = Time.time - l.steppedAt;
            Vector3 way = sole - l.stepped, ahead = Flat(transform.InverseTransformDirection(l.body.transform.forward));
            way.y = 0f;
            bool goes = took < 1.2f && way.magnitude > .12f && way.magnitude < 2.5f;
            if (l.foot) ahead = goes ? way.normalized : l.ahead.sqrMagnitude > .5f ? l.ahead : ahead;
            l.ahead = ahead;
            if (goes) sole += new Vector3(ahead.z, 0f, -ahead.x) * (l.side * .045f);        // left and right of its way
            var shape = Shape(l);
            int n = was && !l.foot && moved < 1.5f ? Mathf.Clamp(Mathf.CeilToInt(moved / .08f), 1, 10) : 1;     // slid: all the way
            for (int i = 1; i <= n && left > 0; i++) Stamp(n == 1 ? sole : Vector3.Lerp(l.at, sole, i / (float)n), ahead, shape, 40);
            l.at = sole;
            l.stamped = lastTread = Time.time;
            float landed = Mathf.Clamp01((l.falls - 1f) / 5f);
            Vector3 went = goes ? way / Mathf.Max(took, .1f) : Vector3.zero;
            l.falls = 0f;
            Vector3 from = new Vector3(sole.x, bedHere.x, sole.z);
            if (l.foot)
            {
                PawnSteps++;
                l.stepped = sole;
                l.steppedAt = Time.time;
                Throw(from, -went * .16f, Mathf.Clamp01(.28f + .10f * went.magnitude + .7f * landed));
            }
            else if (!was) Throw(from, Vector3.zero, Mathf.Clamp01(.35f + landed));
            else if (moved > .03f && UnityEngine.Random.value < .3f) Throw(from, went * .1f, .4f);
        }

        static Vector4 Shape(Limb l)
        {
            if (l.foot) return new Vector4(.135f, .088f, Deepest * .9f, Highest * .9f);
            var e = l.shape.bounds.extents;
            float round = Mathf.Clamp(Mathf.Min(e.x, e.z), .13f, .28f);
            return new Vector4(round, round, Deepest * .8f, Highest);
        }

        void Stamp(Vector3 at, Vector3 ahead, Vector4 shape, int patch)
        {
            if (tread == null) return;
            const float cell = 2f * HalfX / CellsX;
            left--;
            tread.SetVector("_Foot", new Vector4(at.x, at.z, ahead.x, ahead.z));
            tread.SetVector("_Shape", shape);
            tread.SetInts("_At", Mathf.FloorToInt((at.x + HalfX) / cell) - patch / 2, Mathf.FloorToInt((at.z + HalfZ) / cell) - patch / 2, 0, 0);
            tread.Dispatch(press, patch / 8, patch / 8, 1);
        }

        void Throw(Vector3 from, Vector3 goes, float hard)
        {
            hard = Mathf.Clamp01(hard * RoyalMenagerieFx.Amount);
            if (hard <= 0f) return;
            kickAt[next] = new Vector4(from.x, from.y, from.z, Clock);
            kickGo[next] = new Vector4(goes.x, goes.y, goes.z, hard);
            next = (next + 1) % Kicks;
            Throws++;
            Dusty?.Invoke(transform.TransformPoint(from), hard);
        }

        // ---- the checks

        // How much of the beach is pressed down now (m²), and heaped up, read back from the map.
        public (float pressed, float heaped) Trodden()
        {
            if (tracks == null) return (-1f, -1f);
            var was = RenderTexture.active;
            RenderTexture.active = tracks;
            var t = new Texture2D(CellsX, CellsZ, TextureFormat.RFloat, false, true);
            t.ReadPixels(new Rect(0f, 0f, CellsX, CellsZ), 0, 0);
            RenderTexture.active = was;
            int down = 0, up = 0;
            foreach (float v in t.GetRawTextureData<float>()) { if (v < -.008f) down++; else if (v > .004f) up++; }
            Destroy(t);
            const float cell = 2f * HalfX / CellsX;
            return (down * cell * cell, up * cell * cell);
        }

        // How high a foot's point is as it stands, the lowest of each (m over the judged floor): the prints are taken from these.
        public (float least, float most) FeetLow()
        {
            float a = 99f, z = -99f;
            foreach (var w in walkers) foreach (var f in w.tips) if (f.tip != null && f.known) { a = Mathf.Min(a, f.low); z = Mathf.Max(z, f.low); }
            return (a, z);
        }

        public void WipeNow() { if (tread != null) Wipe(); }
        public int Crabs => walkers.Count;
        public Renderer[] Drawn => new Renderer[] { sandDrawn, grainDrawn, kickDrawn };
        public (float height, float press) BedUnder(Vector3 zoo) { var p = BedAt(transform.InverseTransformPoint(transform.parent.TransformPoint(zoo))); return (p.x, p.y); }
    }
}
