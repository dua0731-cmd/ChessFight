using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;
using T = ChessFight.PawnRush.RoyalIcePondTimes;

namespace ChessFight.PawnRush
{
    // R1120 12-26 - footprints in the pavilion's snow. The user: "눈 바닥을 입자로 해서 걸을 때도 발자국 남게 해서 생동감 살려줘".
    // Whatever of a character comes down into the snow - a sole, or its hips, chest and head when it dives or lies - is pressed
    // into a map over the roof (IP_SnowTracks.compute, 2.5 cm cells) which the cover and the grains on it read: a sole flattened
    // to a thin crust, its rim pushed up, and a few crumbs kicked up at each step (RoyalIcePondWorks.Kick). They come back in
    // about twenty seconds, or at once where the plough goes. Pictures only: each PC presses its own from the characters it
    // draws (the feet of the others are where their PC says), nothing is sent, nothing is slower to walk on.
    public sealed partial class RoyalIcePondSnow
    {
        const int Cells = 512, Patch = 40, MostTreads = 40;
        const float Back = 20f, SnowOver = .10f, Close = 45f;

        sealed class Limb { public ICharacterDriver of; public Limb other; public float side; public Rigidbody body; public Collider shape; public bool foot, down; public Vector3 at, ahead, stepped; public float stamped, steppedAt; }

        ComputeShader tread;
        RenderTexture tracks;
        int clear, mend, press;
        float lookAgain, lastTread = -99f;
        RoyalIcePondWorks works;
        readonly Dictionary<Rigidbody, Limb> limbs = new Dictionary<Rigidbody, Limb>();
        readonly List<Rigidbody> gone = new List<Rigidbody>();

        public int Steps { get; private set; }

        void InitTracks()
        {
            var compute = Resources.Load<ComputeShader>(Folder + "IP_SnowTracks");
            Texture map = Texture2D.blackTexture;                       // (0: nobody has been here)
            if (compute != null && compute.HasKernel("Tread") && compute.IsSupported(compute.FindKernel("Tread")) &&
                SystemInfo.SupportsRandomWriteOnRenderTextureFormat(RenderTextureFormat.RFloat))
            {
                tread = Instantiate(compute);
                clear = tread.FindKernel("Clear"); mend = tread.FindKernel("Mend"); press = tread.FindKernel("Tread");
                tracks = new RenderTexture(Cells, Cells, 0, RenderTextureFormat.RFloat, RenderTextureReadWrite.Linear)
                { name = "IP pavilion snow tracks", enableRandomWrite = true, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
                Wipe();
                map = tracks;
            }
            else Debug.LogWarning("[왕실 얼음 연못 눈] Resources/" + Folder + "IP_SnowTracks 셰이더가 없거나 안 됨: 발자국이 남지 않음");
            cover.SetTexture("_Tracks", map);
            floor.SetTexture("_Tracks", map);
        }

        void Wipe()
        {
            tracks.Create();
            foreach (int k in new[] { clear, mend, press }) tread.SetTexture(k, "_Tracks", tracks);
            tread.Dispatch(clear, Cells / 8, Cells / 8, 1);
        }

        void Look()
        {
            foreach (var body in FindObjectsByType<Rigidbody>(FindObjectsSortMode.None))
            {
                if (limbs.ContainsKey(body)) continue;
                bool foot = body.name.StartsWith("Foot_", System.StringComparison.Ordinal);
                if (!foot && body.name != "Hips" && body.name != "Chest" && body.name != "Head") continue;
                var of = body.GetComponentInParent<ICharacterDriver>();
                if (of == null) continue;
                Collider shape = null;
                foreach (var c in body.GetComponentsInChildren<Collider>())
                    if (!c.isTrigger && c.attachedRigidbody == body) { shape = c; break; }
                if (shape == null) continue;
                var made = new Limb { of = of, side = !foot ? 0f : body.name.EndsWith("L", System.StringComparison.Ordinal) ? -1f : 1f, body = body, shape = shape, foot = foot };
                if (foot)
                    foreach (var kv in limbs)
                        if (kv.Value.foot && ReferenceEquals(kv.Value.of, of)) { made.other = kv.Value; kv.Value.other = made; }
                limbs[body] = made;
            }
            gone.Clear();
            foreach (var kv in limbs) if (kv.Key == null || kv.Value.shape == null) gone.Add(kv.Key);
            foreach (var g in gone) limbs.Remove(g);
        }

        void Tracks(float dt)
        {
            if (tread == null) return;
            if (!tracks.IsCreated()) Wipe();
            var eye = Camera.main;
            if (!RunUnseen && (eye == null || (eye.transform.position - transform.position).sqrMagnitude > Close * Close)) return;
            if (Time.time >= lookAgain) { lookAgain = Time.time + 1f; Look(); }
            if (Time.time - lastTread < Back + 1f)
            {
                tread.SetVector("_Sweep", Sweep);
                tread.SetVector("_Mending", new Vector4(1f / Back, .03f / Back, dt, 0f));
                tread.Dispatch(mend, Cells / 8, Cells / 8, 1);
            }
            int left = MostTreads;
            foreach (var kv in limbs)
            {
                var l = kv.Value;
                if (l.body == null || l.shape == null) continue;
                if ((l.body.position - transform.position).sqrMagnitude > 100f) { l.down = false; continue; }
                var b = l.shape.bounds;
                var sole = transform.InverseTransformPoint(new Vector3(b.center.x, b.min.y, b.center.z));
                float over = sole.y - T.PavRoofY(Mathf.Sqrt(sole.x * sole.x + sole.z * sole.z));     // above what it stands on
                bool was = l.down;
                l.down = sole.x * sole.x + sole.z * sole.z < Eave * Eave && over > -.5f && over < (l.foot ? was ? .075f : .045f : SnowOver - .01f);
                if (!l.down) continue;
                float moved = Vector3.Distance(sole, l.at);
                if (left <= 0) continue;
                // a foot gliding along makes one print after another, clear of the other foot's, not a groove; whatever stands
                // keeps its print open
                bool crowded = l.foot && moved > .15f && l.other != null && Time.time - l.other.steppedAt < 2f && Vector3.Distance(sole, l.other.at) < .21f;
                if (was && (moved < (l.foot ? .42f : .03f) || crowded))
                {
                    if (Time.time - l.stamped < .4f || moved > .1f && l.foot) continue;
                    Stamp(l.at, l.ahead, Shape(l));
                    l.stamped = lastTread = Time.time;
                    left--;
                    continue;
                }
                var ahead = transform.InverseTransformDirection(l.body.transform.forward);
                ahead.y = 0f;
                ahead = ahead.sqrMagnitude > .01f ? ahead.normalized : Vector3.forward;
                // the toes point the way it goes (a foot's own axes turn with the ankle); standing still, the way it last went
                float took = Time.time - l.steppedAt;
                var way = sole - l.stepped;
                way.y = 0f;
                bool goes = took < 1.2f && way.magnitude > .12f && way.magnitude < 2.5f;
                if (l.foot) ahead = goes ? way.normalized : l.ahead.sqrMagnitude > .5f ? l.ahead : ahead;
                l.ahead = ahead;
                if (goes) sole += new Vector3(ahead.z, 0f, -ahead.x) * (l.side * .05f);        // left and right of its way
                var shape = Shape(l);
                // dragged or slid: all the way from where it was
                int n = was && !l.foot && moved < 1.5f ? Mathf.Clamp(Mathf.CeilToInt(moved / .08f), 1, 10) : 1;
                for (int i = 1; i <= n && left > 0; i++, left--) Stamp(n == 1 ? sole : Vector3.Lerp(l.at, sole, i / (float)n), ahead, shape);
                l.at = sole;
                l.stamped = lastTread = Time.time;
                if (!l.foot) continue;
                Steps++;
                var went = goes ? way / Mathf.Max(took, .1f) : Vector3.zero;
                l.stepped = sole;
                l.steppedAt = Time.time;
                if (works == null && transform.parent != null) works = transform.root.GetComponentInChildren<RoyalIcePondWorks>();
                if (works != null) works.Kick(transform.TransformPoint(sole + Vector3.up * (SnowOver * .7f)), transform.TransformDirection(went));
            }
        }

        static Vector4 Shape(Limb l)
        {
            if (l.foot) return new Vector4(.140f, .095f, 1f, .022f);
            var e = l.shape.bounds.extents;
            float round = Mathf.Clamp(Mathf.Min(e.x, e.z), .13f, .28f);
            return new Vector4(round, round, .85f, .03f);
        }

        void Stamp(Vector3 at, Vector3 ahead, Vector4 shape)
        {
            const float cell = 2f * MapHalf / Cells;
            tread.SetVector("_Foot", new Vector4(at.x, at.z, ahead.x, ahead.z));
            tread.SetVector("_Shape", shape);
            tread.SetInts("_At", Mathf.FloorToInt((at.x + MapHalf) / cell) - Patch / 2, Mathf.FloorToInt((at.z + MapHalf) / cell) - Patch / 2, 0, 0);
            tread.Dispatch(press, Patch / 8, Patch / 8, 1);
        }

        // The checks: how much of the roof's snow is pressed down now (m²), read back from the map.
        public float Trodden()
        {
            if (tracks == null) return -1f;
            var was = RenderTexture.active;
            RenderTexture.active = tracks;
            var t = new Texture2D(Cells, Cells, TextureFormat.RFloat, false, true);
            t.ReadPixels(new Rect(0f, 0f, Cells, Cells), 0, 0);
            RenderTexture.active = was;
            int n = 0;
            foreach (float v in t.GetRawTextureData<float>()) if (v < -.3f) n++;
            Destroy(t);
            const float cell = 2f * MapHalf / Cells;
            return n * cell * cell;
        }
    }
}
