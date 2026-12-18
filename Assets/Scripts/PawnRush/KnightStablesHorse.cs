using System;
using System.Collections.Generic;
using ChessFight.Game;
using ChessFight.Gameplay;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // R1072 12-17 (the user, with pictures of the aisle's horses and the bridge's saddled horses: "다음은 입구 말과 안장말이야
    // 시간 타이밍은 바꿔도 좋으니 애니메이션에 최적화스러운 움직임을 넣어줘"): a stables horse with bones -
    // ArtSource/PawnRush/KnightStables/Rules/horses/ks_r1072_horse_rig.py writes <asset>_rigged.fbx beside the still model
    // (the same mesh, skinned; Legacy clips, KnightStablesModelImport.cs). KnightStablesDressing.Horses.cs lays it in the still
    // one's place. A device poses it on its own clock (StallNeck: snort, lunge, hold, back; BuckingKnights: buck, fret, bow) with
    // Pose(); one no device drives stands in its idle loop on the obstacle clock, from a point and at a pace of its own (from
    // where it stands: the same on every PC, and a row of horses does not breathe in step).
    // 12-17 5th (the user: "말 판정 맞춰주고" and, with a picture of a pawn standing in the air beside a saddled horse, "판정이
    // 이상해 판정 제대로맞춰"): a horse a device drives has colliders of its own (Solidify, from <asset>_hitbox.json beside the
    // FBX - ks_r1072_horse_rig.py HITBOX): boxes and capsules on the bones they move with, so they are where its skin is in
    // every clip - the legs down to the hooves, the barrel, the back narrower over it (no standing in the air beside it), a
    // saddle's seat, the neck, the head; not the ears, the tail, the stirrups. Unclimbable; the back and the seat are floors;
    // the camera looks through the moving ones (CameraSeeThrough). The device's own grey collider goes (StallNeck.UseHorse,
    // BuckingKnights.UseHorse). Such a horse is posed even where nobody sees it (its colliders are where its clips put them).
    public sealed class KnightStablesHorse : MonoBehaviour, IStablesPicture
    {
        Animation anim;
        readonly Dictionary<string, AnimationState> states = new Dictionary<string, AnimationState>();
        Renderer skin;
        float offset, tempo = 1f;

        // A device poses it (its own idle stops).
        public bool Driven { get; set; }

        void Awake() => Ready();

        void Ready()
        {
            if (anim != null) return;
            anim = GetComponentInChildren<Animation>(true);
            skin = GetComponentInChildren<SkinnedMeshRenderer>(true);
            if (anim == null) return;
            anim.playAutomatically = false;
            anim.cullingType = AnimationCullingType.AlwaysAnimate;
            foreach (AnimationState st in anim)
            {
                int bar = st.name.LastIndexOf('|');
                states[bar >= 0 ? st.name.Substring(bar + 1) : st.name] = st;
                st.enabled = false;
                st.weight = 0f;
                st.speed = 0f;                       // the clock sets the time; a clip never runs by itself
                st.wrapMode = WrapMode.ClampForever;  // the loops are wrapped here (Loop)
            }
            var p = transform.position;
            offset = Mathf.Abs(p.x * 1.37f + p.z * .71f) % 8f;
            tempo = .94f + .12f * Mathf.Repeat(Mathf.Abs(p.x * 3.11f + p.y * 1.9f + p.z * 2.29f), 1f);
        }

        public bool Has(string clip) { Ready(); return states.ContainsKey(clip); }

        public float Length(string clip) { Ready(); return states.TryGetValue(clip, out var st) ? st.length : 0f; }

        // A looping clip's time at clock time t, from this horse's own point and pace.
        // R1072 (12-18 Steam test): wrapped in double before it becomes a float. Online the obstacle clock is the Steam
        // clock (about 1.8e9 s), where a float only holds every 128th second: the idle stood still for two minutes, then
        // jumped. The same numbers as before offline (Mathf.Repeat's own floor, in double).
        public float Loop(string clip, double t)
        {
            float len = Length(clip);
            if (len <= 0f) return 0f;
            double u = t * tempo + offset, r = u - System.Math.Floor(u / len) * len;
            return Mathf.Clamp((float)r, 0f, len);
        }

        // Clip `a` at `ta` seconds; with `b` at `tb` mixed in by `wb` (0 .. 1). A time past a clip's end holds its last pose.
        // `b` may be `a` at another time (12-18: a bucking knight thrown again mid-buck eases from its old buck into the new):
        // its twin state then plays the second time.
        public void Pose(string a, float ta, string b = null, float tb = 0f, float wb = 0f)
        {
            Ready();
            if (anim == null) return;
            if (b != null && b == a && wb > 0f) b = Twin(a);
            if (b == null || b == a || !states.ContainsKey(b)) wb = 0f;
            wb = Mathf.Clamp01(wb);
            if (!states.ContainsKey(a)) { a = b; ta = tb; wb = 0f; }
            if (a == null || !states.ContainsKey(a)) return;
            if (Application.isPlaying && skin != null && !skin.isVisible && solids.Count == 0) return;   // nobody sees it: no need to pose it
            foreach (var kv in states)
            {
                bool use = kv.Key == a || (wb > 0f && kv.Key == b);
                if (!use && kv.Value.enabled) { kv.Value.enabled = false; kv.Value.weight = 0f; }
            }
            Set(states[a], ta, 1f - wb);
            if (wb > 0f) Set(states[b], tb, wb);
            anim.Sample();
        }

        // A second state of clip `clip` (made the first time it is wanted), to mix the clip with itself.
        string Twin(string clip)
        {
            string twin = clip + " twin";
            if (states.ContainsKey(twin)) return twin;
            if (!states.TryGetValue(clip, out var st) || st.clip == null) return null;
            anim.AddClip(st.clip, twin);
            var tw = anim[twin];
            if (tw == null) return null;
            tw.enabled = false;
            tw.weight = 0f;
            tw.speed = 0f;
            tw.wrapMode = WrapMode.ClampForever;
            states[twin] = tw;
            return twin;
        }

        static void Set(AnimationState st, float t, float w)
        {
            st.enabled = true;
            st.weight = w;
            st.time = Mathf.Clamp(t, 0f, Mathf.Max(0f, st.length - .0005f));
        }

        // The clips it shows (for the validation's log): name, time and weight of each one in use.
        public string Describe()
        {
            Ready();
            var parts = new List<string>();
            foreach (var kv in states)
                if (kv.Value.enabled) parts.Add(kv.Key + " " + kv.Value.time.ToString("0.00") + " s x" + kv.Value.weight.ToString("0.00"));
            return parts.Count > 0 ? string.Join(", ", parts) : "nothing";
        }

        // Material slot `slot` of its skin (the saddled horse's ears: red while it is upset).
        public void Slot(int slot, Material m)
        {
            Ready();
            if (skin == null || m == null) return;
            var mats = skin.sharedMaterials;
            if (slot < 0 || slot >= mats.Length || mats[slot] == m) return;
            mats[slot] = m;
            skin.sharedMaterials = mats;
        }

        public Material SlotMaterial(int slot)
        {
            Ready();
            if (skin == null) return null;
            var mats = skin.sharedMaterials;
            return slot >= 0 && slot < mats.Length ? mats[slot] : null;
        }

        // Standing in its stall: the idle loop on the obstacle clock (in Edit mode the validation's pictures pose it at their
        // clock time: Idle).
        void LateUpdate()
        {
            if (!Driven) Idle(ObstacleClock.Now);
        }

        public void Idle(double t) => Pose("idle", Loop("idle", t));

        public void PosePicture(double time)
        {
            if (!Driven) Idle(time);
        }

        // ------------------------------------------------------------------ its colliders (12-17 5th)

        [Serializable] sealed class HitboxFile { public HitboxHead[] heads; public HitboxShape[] shapes; }
        [Serializable] sealed class HitboxHead { public string bone; public float[] at; }
        [Serializable] sealed class HitboxShape { public string name, bone, kind; public float[] c, s, a, b; public float r; public bool floor; }

        readonly List<Collider> solids = new List<Collider>();
        readonly List<CameraSeeThrough> bodySee = new List<CameraSeeThrough>();

        public bool Solid => solids.Count > 0;
        public IReadOnlyList<Collider> Solids => solids;

        // Its colliders from the rig script's shapes (in the horse's own frame: f forward, l left, z up). Where that frame stands
        // in the scene comes from its bones as they were bound to the skin (the skin's bind poses): the heads of Root, Neck1,
        // UpperArm.L, UpperArm.R and Pastern.L, known in both. Each shape goes under its bone, where it lies on that bone at
        // rest. `allSeeThrough`: the camera looks through every one (a lunging horse); else only through the neck and head
        // (they move in its idle) until SeeThroughBody turns the rest on too (a saddled horse while it bucks).
        public int Solidify(string json, bool allSeeThrough)
        {
            Ready();
            if (solids.Count > 0 || string.IsNullOrEmpty(json)) return solids.Count;
            var file = JsonUtility.FromJson<HitboxFile>(json);
            var smr = skin as SkinnedMeshRenderer;
            if (file?.heads == null || file.shapes == null || smr == null || smr.sharedMesh == null) return 0;
            var byName = new Dictionary<string, Transform>();
            foreach (var tr in GetComponentsInChildren<Transform>(true))
                if (!byName.ContainsKey(tr.name)) byName[tr.name] = tr;
            var bound = new Dictionary<Transform, int>();
            var bones = smr.bones;
            for (int i = 0; i < bones.Length; i++)
                if (bones[i] != null && !bound.ContainsKey(bones[i])) bound[bones[i]] = i;
            var binds = smr.sharedMesh.bindposes;
            Matrix4x4 Bind(Transform bone) =>
                bound.TryGetValue(bone, out int i) && i < binds.Length ? smr.transform.localToWorldMatrix * binds[i].inverse
                                                                       : bone.localToWorldMatrix;   // not on the skin: as it stands
            var model = new Dictionary<string, Vector3>();
            foreach (var h in file.heads)
                if (h?.at != null && h.at.Length == 3) model[h.bone] = new Vector3(h.at[0], h.at[1], h.at[2]);
            string[] need = { "Root", "Neck1", "UpperArm.L", "UpperArm.R", "Pastern.L" };
            foreach (var n in need)
                if (!model.ContainsKey(n) || !byName.ContainsKey(n)) { Debug.LogWarning("[나이트 마구간 말 판정] " + name + ": 뼈 " + n + " 없음"); return 0; }
            Vector3 W(string n) => Bind(byName[n]).GetColumn(3);
            // model -> scene: A (rotation and scale) from three directions known in both, then where its Root head is
            var P = Matrix4x4.identity;
            var Q = Matrix4x4.identity;
            (string, string)[] pairs = { ("Neck1", "Root"), ("UpperArm.L", "UpperArm.R"), ("UpperArm.L", "Pastern.L") };
            for (int j = 0; j < 3; j++)
            {
                var (a, b) = pairs[j];
                Vector3 pm = model[a] - model[b], pw = W(a) - W(b);
                P.SetColumn(j, new Vector4(pm.x, pm.y, pm.z, 0f));
                Q.SetColumn(j, new Vector4(pw.x, pw.y, pw.z, 0f));
            }
            if (Mathf.Abs(P.determinant) < 1e-6f) return 0;
            var A = Q * P.inverse;
            Vector3 origin = W("Root") - A.MultiplyVector(model["Root"]);
            Vector3 At(float[] v) => A.MultiplyVector(new Vector3(v[0], v[1], v[2])) + origin;
            Vector3 fw = A.MultiplyVector(Vector3.right), up = A.MultiplyVector(Vector3.forward);   // its f and z (x, z of the vectors)
            float scale = fw.magnitude;
            foreach (var s in file.shapes)
            {
                if (s == null || !byName.TryGetValue(s.bone ?? "", out var bone)) continue;
                Vector3 centre;
                Quaternion turn;
                bool box = s.kind == "box";
                if (box)
                {
                    if (s.c == null || s.s == null || s.c.Length != 3 || s.s.Length != 3) continue;
                    centre = At(s.c);
                    turn = Quaternion.LookRotation(fw, up);
                }
                else
                {
                    if (s.a == null || s.b == null || s.a.Length != 3 || s.b.Length != 3) continue;
                    Vector3 a = At(s.a), b = At(s.b), along = b - a;
                    centre = (a + b) * .5f;
                    turn = Quaternion.LookRotation(along, Mathf.Abs(Vector3.Dot(along.normalized, up.normalized)) > .95f ? fw : up);
                }
                var local = Bind(bone).inverse * Matrix4x4.TRS(centre, turn, Vector3.one);
                var go = new GameObject("KS horse " + s.name) { layer = bone.gameObject.layer };
                go.transform.SetParent(bone, false);
                go.transform.localPosition = local.GetColumn(3);
                go.transform.localRotation = Quaternion.LookRotation(local.GetColumn(2), local.GetColumn(1));
                go.transform.localScale = new Vector3(((Vector3)local.GetColumn(0)).magnitude, ((Vector3)local.GetColumn(1)).magnitude, ((Vector3)local.GetColumn(2)).magnitude);
                Collider col;
                if (box)
                {
                    var bc = go.AddComponent<BoxCollider>();
                    bc.size = new Vector3(s.s[1], s.s[2], s.s[0]) * scale;   // across, up, forward
                    col = bc;
                }
                else
                {
                    var cc = go.AddComponent<CapsuleCollider>();
                    cc.direction = 2;
                    cc.radius = s.r * scale;
                    cc.height = (At(s.b) - At(s.a)).magnitude + 2f * s.r * scale;
                    col = cc;
                }
                go.AddComponent<NoClimbSurface>();
                if (s.floor) go.AddComponent<CourseFloor>();
                var see = go.AddComponent<CameraSeeThrough>();
                bool moving = s.bone.StartsWith("Neck", StringComparison.Ordinal) || s.bone == "Head";
                if (!allSeeThrough && !moving) { see.enabled = false; bodySee.Add(see); }
                solids.Add(col);
            }
            return solids.Count;
        }

        // The camera looks through its body too (a saddled horse while it bucks: the whole of it moves) or not (it stands).
        public void SeeThroughBody(bool on)
        {
            foreach (var see in bodySee)
                if (see != null && see.enabled != on) see.enabled = on;
        }

        static readonly Collider[] found = new Collider[32];

        // Whatever is within `margin` of its colliders, into `into` (each once); how many.
        public int Overlap(Collider[] into, float margin)
        {
            int n = 0;
            foreach (var c in solids)
            {
                if (c == null || !c.enabled) continue;
                var tr = c.transform;
                int got = 0;
                if (c is BoxCollider bc)
                    got = Physics.OverlapBoxNonAlloc(tr.TransformPoint(bc.center), Vector3.Scale(bc.size, tr.lossyScale) * .5f + Vector3.one * margin,
                                                     found, tr.rotation, ~0, QueryTriggerInteraction.Ignore);
                else if (c is CapsuleCollider cc)
                {
                    float half = Mathf.Max(0f, cc.height * .5f - cc.radius);
                    Vector3 a = tr.TransformPoint(cc.center + Vector3.forward * half), b = tr.TransformPoint(cc.center - Vector3.forward * half);
                    got = Physics.OverlapCapsuleNonAlloc(a, b, cc.radius * tr.lossyScale.x + margin, found, ~0, QueryTriggerInteraction.Ignore);
                }
                for (int i = 0; i < got && n < into.Length; i++)
                    if (Array.IndexOf(into, found[i], 0, n) < 0) into[n++] = found[i];
            }
            return n;
        }
    }
}
