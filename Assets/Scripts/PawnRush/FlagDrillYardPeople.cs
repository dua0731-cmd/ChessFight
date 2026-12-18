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
    //  - HalyardCrew (each halyard's two hoisters, FlagDrillYardHoist.cs since R1080 12-18): hand over hand on the rope by
    //    arm IK, the rope a laid hemp tube through their fists into a coil, the halyards up the masts. The drawn rope keeps
    //    within about 0.15 m of the fence's top where it is jumped (R1080 12-13: it once sat 0.5 m above it).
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
            // R1080 12-18: one hemp rope, its heave (warning) copy and the sheaves' iron for every crew (made once here; the
            // crews hold them in fields, so the yard's lighting points them all at the same twins)
            Material rope = null, heave = null, iron = null;
            if (crews.Count > 0)
            {
                rope = FlagDrillYardRope.Make(false);
                heave = FlagDrillYardRope.Make(true);
                iron = FlagDrillYardRope.Iron();
            }
            foreach (var kv in crews)
            {
                var crew = new GameObject("FDY halyard crew " + (kv.Key / 3 + 1) + "." + (kv.Key % 3 + 1)).AddComponent<HalyardCrew>();
                crew.transform.SetParent(d.transform, false);
                crew.Configure(d, d.transform, kv.Key / 3, kv.Key % 3, kv.Value, rope, heave, iron);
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
}
