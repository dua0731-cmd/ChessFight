using System;
using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;
using B = ChessFight.PawnRush.FlagDrillYardBuilder;
using T = ChessFight.PawnRush.FlagDrillYardTimes;

namespace ChessFight.PawnRush
{
    // Zone 1's rigged people played from the shared clock (R1080, 12-13; the user: "몸은 앞에 있는데 걷는 동작이 뒤로 가고
    // 있어서 이상해 ... 애니메이션을 극 사실 주의로 해서 기물 전체를 다듬어"). Their clips (Rig/fdy_clips_z1.py) are built for
    // the clock: each frame these set which clip shows and where in it, from the device the man belongs to, so every recruit
    // of a block is in step with the block's march, the hoisters heave on their rope's call and the drill instructor's signals
    // fall on the flags' times - in Play and on the edit-mode pictures (IDrillYardPicture) alike. Pictures only: nothing here
    // touches a collider or the clock's devices.
    //  - DrillStep (each recruit): 'march' (a double-time pace, 0.6 s) through the leg, 'about_turn' through the turn, and
    //    while the block turns about on the spot each man turns on his own spot (the block's turn would swing the outer files
    //    round its middle at up to 9 m/s); at the end of the turn every man stands on his opposite's spot, and as all nine
    //    are in the same pose the swap does not show.
    //  - HalyardCrew (each halyard's two hoisters): 'heave', 'haul', 'release' and 'slack_idle' from T.Rope's clock, the
    //    _R or _L set by the side the rope runs on, and the taut rope drawn on the builder's line (the top of the judgement
    //    fence, block to mast) with a short bight out to each man's fists; the builder's straight rope picture is hidden
    //    (its fence stays as built). R1080 12-13: the rope used to run through the fists and so sat up to 0.5 m above the
    //    fence beside the hoisters, where it is jumped: now the line a player reads is the fence's own top.
    //  - InstructorClock: 'drill_cycle' at the clock mod 10.2 s.
    public static class FlagDrillYardPeople
    {
        // Lays the clocks on zone 1's placed people (FlagDrillYardDressing.Z1's place step, after every model is in).
        public static void Wire(FlagDrillYardDressing d, IList<GameObject> hoisters, IList<GameObject> instructors)
        {
            foreach (var host in d.FindAll("FDY recruit"))
                for (int i = 0; i < host.childCount; i++)
                {
                    var c = host.GetChild(i);
                    if (c.name.EndsWith(" (model)", StringComparison.Ordinal) && c.GetComponent<DrillStep>() == null)
                        c.gameObject.AddComponent<DrillStep>();
                }
            foreach (var go in instructors)
                if (go != null && go.transform.parent.GetComponent<InstructorClock>() == null)
                    go.transform.parent.gameObject.AddComponent<InstructorClock>();
            var crews = new Dictionary<int, List<Transform>>();
            foreach (var go in hoisters)
            {
                if (go == null) continue;
                var pivot = go.transform.parent;
                int k = HalyardOf(pivot.localPosition);
                if (k < 0) continue;
                if (!crews.TryGetValue(k, out var men)) crews[k] = men = new List<Transform>();
                men.Add(pivot);
            }
            foreach (var kv in crews)
            {
                var crew = new GameObject("FDY halyard crew " + (kv.Key / 3 + 1) + "." + (kv.Key % 3 + 1)).AddComponent<HalyardCrew>();
                crew.transform.SetParent(d.transform, false);
                crew.Configure(d.transform, kv.Key / 3, kv.Key % 3, kv.Value);
            }
        }

        // The halyard (row * 3 + aisle) whose hoisters stand at this spot (Content's frame: 0.45 m south of its rope).
        static int HalyardOf(Vector3 at)
        {
            int row = -1;
            float best = 2f;
            for (int r = 0; r < B.MastZ.Length; r++)
            {
                float d = Mathf.Abs(B.MastZ[r] - (at.z + .45f));
                if (d < best) { best = d; row = r; }
            }
            if (row < 0) return -1;
            for (int a = 0; a < 3; a++)
                if (at.x > T.AisleX0[a] && at.x < T.AisleX1[a]) return row * 3 + a;
            return -1;
        }
    }

    // A rigged person whose clip and clip time are set from the clock each frame (the Animation does not run on its own).
    public abstract class PersonClock : MonoBehaviour, IDrillYardPicture
    {
        readonly Dictionary<string, AnimationState> states = new Dictionary<string, AnimationState>();

        public abstract void PosePicture(double time);

        void Update() => PosePicture(ObstacleClock.Now);

        // Shows `clip` of the model under `man` at `time` seconds; false when the model has no such clip.
        protected bool Show(Transform man, string clip, float time)
        {
            var anim = man.GetComponentInChildren<Animation>(true);
            if (anim == null) return false;
            string key = man.GetInstanceID() + "/" + clip;
            if (!states.TryGetValue(key, out var st))
            {
                st = null;
                foreach (AnimationState s in anim)
                {
                    int bar = s.name.LastIndexOf('|');
                    if (s.name == clip || (bar >= 0 && s.name.Substring(bar + 1) == clip)) { st = s; break; }
                }
                states[key] = st;
            }
            if (st == null) return false;
            if (!st.enabled || st.weight < 1f)
            {
                anim.Play(st.name);
                st.wrapMode = WrapMode.ClampForever;
            }
            st.speed = 0f;
            st.time = Mathf.Clamp(time, 0f, st.length);
            if (!Application.isPlaying) anim.Sample();
            return true;
        }
    }

    // ① A recruit of a drill block (on its "(model)" pivot under the block's "FDY recruit").
    public sealed class DrillStep : PersonClock
    {
        public const float Pace = .6f;      // the 'march' clip: one pace of each foot (16 to a 9.6 s leg)

        DrillBlock block;
        Vector3 rest;
        bool ready;

        public override void PosePicture(double time)
        {
            if (!ready)
            {
                block = GetComponentInParent<DrillBlock>();
                rest = transform.localPosition;
                ready = true;
            }
            if (block == null) return;
            float u = (float)T.Mod(block.Clock(time), T.About);
            bool turning = u >= T.Leg;
            Show(transform, turning ? "about_turn" : "march", turning ? u - T.Leg : (float)T.Mod(u, Pace));
            transform.localPosition = rest;
            if (!turning) return;
            // The block has turned e * 180 about its middle: turn this man's spot back by as much, so he turns where he stood.
            float e = T.Ease((u - T.Leg) / T.AboutTurn);
            Vector3 c = block.transform.position;
            transform.position = c + Quaternion.AngleAxis(-180f * e, Vector3.up) * (transform.position - c);
        }
    }

    // ① The drill instructor on the balcony (on his "(model)" pivot).
    public sealed class InstructorClock : PersonClock
    {
        public override void PosePicture(double time) => Show(transform, "drill_cycle", (float)T.Mod(time, T.About));
    }

    // ② One halyard's two hoisters and the rope through their fists.
    public sealed class HalyardCrew : PersonClock
    {
        const float Pull = 1.1f, Release = .6f, Idle = 4f, Thick = .05f, Bight = .3f;

        Transform content;
        int row, aisle;
        string side;
        Transform[] men = new Transform[0];
        Transform[][] fists;
        Renderer rope;
        GameObject taut;
        Transform[] pieces = new Transform[0];

        public void Configure(Transform contentRoot, int rowIndex, int aisleIndex, List<Transform> crew)
        {
            content = contentRoot;
            row = rowIndex;
            aisle = aisleIndex;
            float lowX = T.RopeLowX(row, aisle), highX = T.RopeHighX(row, aisle);
            float dir = Mathf.Sign(highX - lowX);
            // They face the block (-dir along x) south of the rope: facing west the rope is on their right.
            side = dir > 0f ? "_R" : "_L";
            // the man farther from the high end first (he takes the rope from the block)
            crew.Sort((p, q) => Mathf.Abs(q.localPosition.x - highX).CompareTo(Mathf.Abs(p.localPosition.x - highX)));
            men = crew.ToArray();
            fists = new Transform[men.Length][];
            for (int i = 0; i < men.Length; i++)
                fists[i] = new[] { Bone(men[i], "hand.L"), Bone(men[i], "hand.R"), Bone(men[i], "forearm.L"), Bone(men[i], "forearm.R") };
            string name = "FDY halyard taut " + (row + 1) + "." + (aisle + 1);
            var found = new List<Transform>();
            foreach (var t in content.GetComponentsInChildren<Transform>(true))
                if (t.name == name) found.Add(t);
            if (found.Count == 0) return;
            taut = found[0].gameObject;
            rope = taut.GetComponentInChildren<Renderer>(true);
            if (rope == null) return;
            rope.enabled = false;                       // drawn again below, through the fists
            pieces = new Transform[men.Length * 3 + 1];
            for (int i = 0; i < pieces.Length; i++)
            {
                var p = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                p.name = "FDY hauled rope (model)";   // " (model)": a picture of the dressing, never covered or counted as grey box
                var col = p.GetComponent<Collider>();
                if (Application.isPlaying) Destroy(col); else DestroyImmediate(col);
                p.transform.SetParent(taut.transform, false);
                pieces[i] = p.transform;
            }
        }

        static Transform Bone(Transform man, string name)
        {
            foreach (var t in man.GetComponentsInChildren<Transform>(true))
                if (t.name == name) return t;
            return null;
        }

        // 0 slack (`local` the time since its haul ended), 1 the heave (`local` into it), 2 the haul (`local` into it): T.Rope's
        // own clock, with the times inside each part.
        static int Part(int row, int aisle, double t, out float local)
        {
            float u = (float)T.Mod(t - T.RowAt[row], T.RopeCycle), start = 0f, mine = 0f;
            for (int k = 0; k < 3; k++)
            {
                int a = row % 2 == 0 ? k : 2 - k;
                if (a == aisle) mine = start;
                start += T.Heave + T.Haul[a];
            }
            float since = (float)T.Mod(u - mine, T.RopeCycle), span = T.Heave + T.Haul[aisle];
            if (since < T.Heave) { local = since; return 1; }
            if (since < span) { local = since - T.Heave; return 2; }
            local = since - span;
            return 0;
        }

        public override void PosePicture(double time)
        {
            int part = Part(row, aisle, time, out float local);
            for (int i = 0; i < men.Length; i++)
            {
                if (men[i] == null) continue;
                if (part == 1) Show(men[i], "heave" + side, local);
                else if (part == 2) Show(men[i], "haul" + side, Mathf.Repeat(local, Pull));
                else if (local < Release) Show(men[i], "release" + side, local);
                else Show(men[i], "slack_idle", (float)T.Mod(time + 1.7 * i + .9 * aisle, Idle));
            }
            if (!Application.isPlaying) DrawRope();
        }

        void LateUpdate() => DrawRope();   // after the Animation has posed the fists

        // Along the fence's top from the block to the mast (the builder's line, exactly where the rope picture was), with a
        // bight out of the line to each man's fists: line -> fists -> line, Bight either side of the point by the man.
        void DrawRope()
        {
            if (rope == null || pieces.Length == 0 || taut == null || !taut.activeInHierarchy) return;
            float lowX = T.RopeLowX(row, aisle), highX = T.RopeHighX(row, aisle), dir = Mathf.Sign(highX - lowX);
            float z = B.MastZ[row], x0 = lowX + dir * B.MastR, x1 = highX - dir * B.MastR;
            Vector3 OnLine(float x)
            {
                float u = Mathf.Clamp01((x - x0) / (x1 - x0));
                return content.TransformPoint(new Vector3(Mathf.Lerp(x0, x1, u), Mathf.Lerp(T.RopeLow, T.RopeHigh, u) + .03f, z));
            }
            var at = new List<Vector3> { OnLine(x0) };
            for (int i = 0; i < men.Length; i++)
            {
                float s = men[i].lossyScale.y, mx = content.InverseTransformPoint(men[i].position).x;
                at.Add(OnLine(mx - dir * Bight * s));
                at.Add(Fist(i, s));
                at.Add(OnLine(mx + dir * Bight * s));
            }
            at.Add(OnLine(x1));
            var mat = rope.sharedMaterial;
            for (int i = 0; i < pieces.Length && i + 1 < at.Count; i++)
            {
                Vector3 a = at[i], b = at[i + 1], d = b - a;
                var p = pieces[i];
                p.SetPositionAndRotation((a + b) * .5f, d.sqrMagnitude > 1e-8f ? Quaternion.FromToRotation(Vector3.up, d) : Quaternion.identity);
                Vector3 ps = p.parent != null ? p.parent.lossyScale : Vector3.one;
                float k = Mathf.Abs(ps.x) > 1e-5f ? 1f / ps.x : 1f;
                p.localScale = new Vector3(Thick * k, d.magnitude * .5f * k, Thick * k);
                var r = p.GetComponent<Renderer>();
                if (r.sharedMaterial != mat) r.sharedMaterial = mat;
            }
        }

        // The middle of the man's two fists (each a little past its wrist, along the forearm).
        Vector3 Fist(int i, float s)
        {
            var f = fists[i];
            if (f[0] == null || f[1] == null) return men[i].position + Vector3.up * (1.3f * s) + men[i].forward * (.25f * s);
            Vector3 l = f[0].position, r = f[1].position;
            if (f[2] != null) l += (l - f[2].position).normalized * (.06f * s);
            if (f[3] != null) r += (r - f[3].position).normalized * (.06f * s);
            return (l + r) * .5f;
        }
    }
}
