using System;
using ChessFight.Gameplay;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // The floors between the still and the towers (R1122, 2026-12-29; al_pier.py): the west pipe bridge and its six sliding joints, both
    // piers with their valve gantries and gauges, the east pipe bridge, the forked landing, the cooling tank, and the eleven steam circles.
    // A circle is a rim in its floor's hole with the grate inside: the rim's metal says plain, gold or burst, its triangle points the way it throws.
    public sealed partial class RoyalAlchemyLabDressing
    {
        static readonly Hang[] Pier =
        {
            new Hang
            {
                zone = "Pier", model = "AL_Pier",
                covers = new[] { "AL west bridge", "AL west pier", "AL east bridge", "AL east pier", "AL landings" },
                off = new[] { "AL pipe joints", "AL valve board", "AL valve gantry*", "AL gauge dial", "AL gauge red mark", "AL gauge needle bar", "AL valve wheel*", "AL fork branch", "AL fork trunk" },
            },
            new Hang { zone = "Pier", off = new[] { "AL fork circle*", "AL steam jumps (west) circle*", "AL steam jumps (east) circle*" } },
        };

        static readonly Action<RoyalAlchemyLabDressing> PierMoves = d =>
        {
            if (!d.Models.Exists(m => m.name == "AL_Pier (model)")) return;
            var joints = new GameObject("AL joints moving");
            joints.transform.SetParent(d.Frame, false);
            joints.AddComponent<AlchemyJoints>().Set(d);
            // The gauge's frame looks away from its reader (z), the model is read from -x; its board is thicker than the grey one.
            foreach (var face in d.All("AL valve gauge"))
            {
                face.localPosition -= face.localRotation * Vector3.forward * (.24f - .12f);
                void Turned(Transform on, string model)
                {
                    var t = new GameObject("AL gauge part").transform;
                    t.SetParent(on, false);
                    t.localRotation = Quaternion.Euler(0f, -90f, 0f);
                    d.HangOn(t, "Pier", model);
                }
                Transform needle = face.Find("AL gauge needle"), wheel = face.Find("AL valve wheel");
                needle.localPosition = Vector3.zero;
                wheel.localPosition = new Vector3(0f, -1.1f, 0f);
                Turned(face, "AL_Gauge");
                Turned(needle, "AL_Needle");
                Turned(wheel, "AL_Wheel");
            }
            // The gantry's posts are .56 m square, the grey ones .3: the collider as wide as what is seen.
            foreach (var post in d.All("AL valve gantry post"))
            {
                var s = post.localScale;
                post.localScale = new Vector3(.56f, s.y, .56f);
            }
            var forks = d.GetComponentInChildren<ForkPipes>(true);
            if (forks != null && d.Placed.ContainsKey("Rim1")) d.gameObject.AddComponent<AlchemyCircles>().Set(d, forks);
        };
    }

    // The six joints: the grey one slides .2 m at the walk's own height to warn and passes through the next floor on its way
    // down. Seen, it shivers and settles a few centimetres first, then drops clear of the floors and only then slides under them. When it opens and shuts,
    // and the collider, are PipeJoint's.
    public sealed class AlchemyJoints : MonoBehaviour, IAlchemyPicture
    {
        const float Settle = .035f, Drop = .7f, Slide = 1.4f, DropFor = .13f, SlideFrom = .1f, SlideFor = .2f;
        Transform[] joints;
        Vector3[] home;
        Vector3 along;

        public void Set(RoyalAlchemyLabDressing d)
        {
            along = (RoyalAlchemyLabBuilder.BridgeB - RoyalAlchemyLabBuilder.BridgeA).normalized;
            int n = RoyalAlchemyLabBuilder.JointsAt.Length;
            joints = new Transform[n];
            home = new Vector3[n];
            for (int k = 0; k < n; k++)
            {
                joints[k] = new GameObject("AL joint moving " + (k + 1)).transform;
                joints[k].SetParent(transform, false);
                joints[k].localRotation = Quaternion.LookRotation(along, Vector3.up);
                home[k] = RoyalAlchemyLabBuilder.BridgeA + along * RoyalAlchemyLabBuilder.JointsAt[k];
                d.HangOn(joints[k], "Pier", k == n - 1 ? "AL_JointEnd" : "AL_Joint");   // the last one ends along the athanor's rim
            }
            PosePicture(ObstacleClock.Now);
        }

        public static Vector2 Off(int joint, double time)      // x along the bridge, y down
        {
            double p = RoyalAlchemyLabTimes.JointPhase(joint, time), open = RoyalAlchemyLabTimes.JointOpen;
            if (RoyalAlchemyLabTimes.JointOpenAt(joint, time))
            {
                bool first = p < open * .5;
                float q = (float)(first ? p : open - p);
                return new Vector2(Slide * Mathf.SmoothStep(0f, 1f, (q - SlideFrom) / SlideFor), Mathf.Lerp(first ? Settle : 0f, Drop, Mathf.SmoothStep(0f, 1f, q / DropFor)));
            }
            if (!RoyalAlchemyLabTimes.JointTelling(joint, time)) return Vector2.zero;
            float t = (float)(p - (RoyalAlchemyLabTimes.JointCycle - RoyalAlchemyLabTimes.JointTell));
            return new Vector2(0f, Settle * Mathf.Clamp01(t / .12f) + .008f * Mathf.Sin(t * 75f) * Mathf.Clamp01(t / .05f));
        }

        void Update() => PosePicture(ObstacleClock.Now);

        public void PosePicture(double time)
        {
            if (joints == null) return;
            for (int k = 0; k < joints.Length; k++)
            {
                var off = Off(k, time);
                joints[k].localPosition = home[k] + along * off.x + Vector3.down * off.y;
            }
        }
    }

    // What the circles show, read off the devices: ③ ⑤'s rims are gold (they always carry); ⑦'s are plain until ForkPipes knows better - gold
    // with a gold grate for one that carries (on the tank's lid from TankTell s before it throws), black with a black pipe for one that has burst.
    public sealed class AlchemyCircles : MonoBehaviour, IAlchemyPicture
    {
        RoyalAlchemyLabDressing dress;
        ForkPipes forks;
        int[] shown;
        bool far;

        public void Set(RoyalAlchemyLabDressing d, ForkPipes pipes)
        {
            dress = d; forks = pipes;
            shown = new int[forks.Count];
            PosePicture(ObstacleClock.Now);
        }

        // 0 plain, 1 gold, 2 burst.
        public int State(int k, double time)
        {
            if (forks.Burst(k)) return 2;
            if (forks.Gold(k)) return 1;
            if (ForkPipes.PlaceOf(k) == 0 || forks[k] == null) return 0;
            var c = forks[k];
            long next = c.NextFire(time);
            return c.Telling(time) && !c.WeakOn(next) || RoyalAlchemyLabTimes.SinceFire(c.Period, c.Phase, time) < SteamJump.Burst && !c.WeakOn(next - 1) ? 1 : 0;
        }

        void Update() => PosePicture(ObstacleClock.Now);

        public void PosePicture(double time)
        {
            if (forks == null) return;
            bool all = far != dress.LodDone;                   // the far models have just come under the near ones
            if (all || !started)
            {
                far = dress.LodDone;
                started = all = true;
                for (int i = 1; i <= 4; i++) Metal("Rim" + i, "AL_IronLight", "AL_GoldSheet");
            }
            for (int k = 0; k < shown.Length; k++)
            {
                int now = State(k, time);
                if (!all && now == shown[k]) continue;
                shown[k] = now;
                bool land = ForkPipes.PlaceOf(k) == 0;
                string i = (land ? 5 + k : 1 + k - ForkPipes.PerPlace[0]).ToString(), small = land ? "" : "Small";
                Metal(small + "Rim" + i, "AL_IronLight", now == 1 ? "AL_GoldSheet" : now == 2 ? "AL_IronSheet" : null);
                Metal(small + "Grate" + i, "AL_IronSheet", now == 1 ? "AL_GoldSheet" : null);
                if (land) Metal("Riser" + (k + 1), null, now == 2 ? "AL_IronSheet" : null);
            }
        }

        bool started;
        readonly System.Collections.Generic.Dictionary<Renderer, Material[]> own = new System.Collections.Generic.Dictionary<Renderer, Material[]>();

        // `from` (null: all of it) in `to` instead; to null: as it was made.
        void Metal(string place, string from, string to)
        {
            if (!dress.Placed.TryGetValue(place, out var host) || host == null) return;
            foreach (var r in host.GetComponentsInChildren<Renderer>(true))
            {
                if (!own.TryGetValue(r, out var plain)) own[r] = plain = r.sharedMaterials;
                var mats = (Material[])plain.Clone();
                for (int i = 0; to != null && i < mats.Length; i++)
                    if (mats[i] != null && (from == null || mats[i].name == from)) mats[i] = dress.Named(to);
                r.sharedMaterials = mats;
            }
        }
    }
}
