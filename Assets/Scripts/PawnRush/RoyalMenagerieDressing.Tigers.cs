using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using T = ChessFight.PawnRush.RoyalMenagerieTimes;

namespace ChessFight.PawnRush
{
    public sealed partial class RoyalMenagerieDressing
    {
        AnimationClip[] tigerClips;

        // the tiger FBX's own clips (AN_Tiger_*, its takes)
        AnimationClip[] TigerClips => tigerClips ??= Resources.LoadAll<AnimationClip>(AnimalFolder + "Tiger");
    }

    // A rigged animal turned on its pivot by its spine at rest (bind poses: spine_01's root to neck_01's root, both on the
    // middle line in the tiger's and the crocodile's rigs) rather than by its shoulders as posed: the tiger's rest
    // shoulders are 0.12 m apart along its length (the Tripo model), and an FBX with takes comes in posed by its first one.
    static class MenagerieFace
    {
        // The pivot (a child of the host, with the model under it) turned so the spine points along `facing` (the host's
        // frame, level); returns how far it turned from where it was (degrees), or NaN without the bones.
        public static float Along(Transform pivot, Transform model, Vector3 facing, string back = "spine_01", string front = "neck_01")
        {
            var skin = MenagerieRest.Full(model);
            Quaternion was = pivot.localRotation;
            pivot.localRotation = Quaternion.identity;
            Vector3? b = null, f = null;
            foreach (var kv in MenagerieRest.World(skin))
            {
                if (kv.Key.name == back) b = kv.Value.GetColumn(3);
                else if (kv.Key.name == front) f = kv.Value.GetColumn(3);
            }
            if (b == null || f == null) { pivot.localRotation = was; return float.NaN; }
            Vector3 dir = pivot.InverseTransformVector(f.Value - b.Value);
            dir.y = 0f;
            facing.y = 0f;
            if (dir.sqrMagnitude < 1e-8f || facing.sqrMagnitude < 1e-8f) { pivot.localRotation = was; return float.NaN; }
            pivot.localRotation = Quaternion.Euler(0f, Vector3.SignedAngle(dir, facing, Vector3.up), 0f);
            return Quaternion.Angle(was, pivot.localRotation);
        }
    }

    // A tiger on its meat line (R1121), drawn from its clips, never played: sampled at the device clock's time, so the same on
    // every PC (double, wound into its turn, then float: PITFALLS 158). 2026-12-25, the user: "호랑이 애니메이션이 여전히 부자연스러워 1. 고기를
    // 잡고 돌 때 2. 올라갈 때 여전히 느려 보임 ... 모든 동작을 자연스럽게 수정 할 것". Six stages, one clip each and nothing mixed between them:
    //   the wiggle on the top, the spring off it, the gallop down (level and downhill mixed by the slope), the meal at the rail (braked
    //   onto the meat, bitten, hauled at twice, round on its haunches and off), the gallop up (its own, 12-25), the meal on the
    //   top (a haul, round, the meat laid down, into the crouch) - ArtSource/PawnRush/RoyalMenagerieModels/animals/tiger/
    //   rm_anim_tiger_meal.py, NOTES.md '2026-12-25'. Where one ends and the next begins it is the same pose: the meals leave
    //   off and take up in the gallop's flight, no paw on the ground (TigerMoves.Gate), or in the crouch.
    // The clips are in place; RoyalMenagerieTimes.TigerNow carries the body, by the same tables the clips were made with. Here
    // it is set on the ground:
    //   the body along the ground under its shoulders and hips (the rounded foot and crest: a middle alone would nod), half as
    //   far over as the slope across it, and into the bends of the run up;
    //   its paws where they come down, there until they lift, each on its own bit of ground (Paws);
    //   its mouth on the bone as it bites, wherever the ground has the lump, and the lump in its teeth from then until it
    //   lets go (Bite). There is one lump: the line's own (before 12-25 a copy took over from it).
    [DefaultExecutionOrder(1090)]
    public sealed class TigerMotion : MonoBehaviour
    {
        const float BankDeg = 22.74f, Half = .75f;      // the downhill gallop's slope; its girdles this far from its middle (m)
        const int Run = 0, RunUp = 4, Wiggle = 6, Spring = 7, Rail = 9, Rail2 = 11, Top = 13;     // each run's and movement's mirror image follows it
        static readonly string[] Inputs = { "AN_Tiger_Run", "AN_Tiger_RunDown", "AN_Tiger_Run_M", "AN_Tiger_RunDown_M", "AN_Tiger_RunUp", "AN_Tiger_RunUp_M",
                                            "AN_Tiger_Wiggle", "AN_Tiger_Spring", "AN_Tiger_Spring_M", "AN_Tiger_Rail", "AN_Tiger_Rail_M", "AN_Tiger_Rail2", "AN_Tiger_Rail2_M",
                                            "AN_Tiger_Top", "AN_Tiger_Top_M" };

        public static bool PoseUnseen;   // a check poses it whether or not a camera sees it

        MeatLineTiger tiger;
        Transform model, pivot, jaw;
        Quaternion faced = Quaternion.identity;         // the pivot's turn in its host's frame: the spine along the host's ahead
        Renderer[] drawn = Array.Empty<Renderer>();
        Dictionary<string, AnimationClip> clips = new Dictionary<string, AnimationClip>();
        Transform[] bones = Array.Empty<Transform>();
        Quaternion[] restTurn = Array.Empty<Quaternion>();
        // the clips' frame in the pivot's (from the bind poses): their origin on the ground, their left, ahead and up
        Vector3 clipAt, clipLeft, clipAhead, clipUp = Vector3.up;
        float clipScale = 1f;

        PlayableGraph graph;
        AnimationMixerPlayable mixer;
        readonly AnimationClipPlayable[] playables = new AnimationClipPlayable[Inputs.Length];
        readonly float[] lengths = new float[Inputs.Length];

        public int Clips => clips.Count;
        public int ClipsWanted => Inputs.Length;
        public bool Live { get; private set; }
        // a check's (12-23): its bones, each at rest in the pivot's frame, and the meat
        public IReadOnlyList<Transform> Bones => bones;
        public Matrix4x4 RestOf(int bone) => restInPivot[bone];
        public Transform Pivot => pivot;
        public bool MeatHeld { get; private set; }
        public Transform MeatSeen => tiger != null ? tiger.Meat : null;
        Matrix4x4[] restInPivot = Array.Empty<Matrix4x4>();
        public float Swing { get; private set; }      // the most any bone has turned from its rest (degrees)
        public string SwingBone { get; private set; }
        public string Now { get; private set; } = "-";
        public float Phase { get; private set; }      // the stride's phase now (0..1)
        public float Refaced { get; private set; }    // how far its spine turned it from the shoulders' guess (degrees)
        public float ClipGround { get; private set; } = float.NaN;   // the clips' ground over the box's bottom at rest (m)
        public readonly SortedSet<string> Played = new SortedSet<string>(StringComparer.Ordinal);
        // a check's: the lowest point of the full mesh over the ground in each stage (m), and the frames it has had the meat
        public readonly SortedDictionary<string, float> Lowest = new SortedDictionary<string, float>(StringComparer.Ordinal);
        public readonly SortedDictionary<string, string> LowestWhere = new SortedDictionary<string, string>(StringComparer.Ordinal);
        public int MeatFrames { get; private set; }
        public T.TigerDoes Does { get; private set; }       // its stage now and the time into it (s), for a check's pictures
        public float StageAge { get; private set; }
        public float StageLeft { get; private set; }
        // a check's (12-22): the meat's fastest move from one frame to the next on the device clock (m/s; a jump shows as hundreds)
        // and turn (deg/s), where; how far it keeps from the winch's stand on the top (m, + clear) and how often it was caught;
        // the bones' and the body's fastest (m/s)
        public float MeatFastest { get; private set; }
        public float MeatTurnFastest { get; private set; }
        public string MeatTurnFastestWhere { get; private set; } = "-";
        public string MeatFastestWhere { get; private set; } = "-";
        public float WinchClear { get; private set; } = float.PositiveInfinity;
        public string WinchClearWhat { get; private set; } = "";
        public int Catches { get; private set; }
        public float BoneFastest { get; private set; }
        public string BoneFastestWhere { get; private set; } = "-";
        public float BodyFastest { get; private set; }
        public string BodyFastestWhere { get; private set; } = "-";
        Vector3[] boneAt;
        double boneClock = double.NaN, boneFrom = double.NaN;
        bool meatSeenBefore;
        Vector3 meatSeenAt;
        Quaternion meatSeenTurn;
        double meatSeenClock;
        Renderer[] winchDrawn;
        Transform winchStand;
        SkinnedMeshRenderer full;
        Mesh baked;
        readonly List<Vector3> bakedVerts = new List<Vector3>();

        public void Configure(MeatLineTiger t, Transform m, Transform greyRump, AnimationClip[] all)
        {
            // greyRump: the grey rump's tail swing stood in for the clips out of the runs before 12-22; every stage has one now
            tiger = t;
            model = m;
            pivot = m.parent;
            Refaced = MenagerieFace.Along(pivot, m, Vector3.forward);
            faced = Quaternion.Inverse(t.transform.rotation) * pivot.rotation;
            clips = RoyalMenagerieDressing.ClipsNamed(all, "AN_Tiger_");
            drawn = m.GetComponentsInChildren<Renderer>(true);
            // its rest from its bind poses: an FBX with takes comes in standing in its first take's first frame
            var skin = MenagerieRest.Full(m);
            var world = MenagerieRest.World(skin);
            var list = new List<Transform>(world.Keys);
            bones = list.ToArray();
            restTurn = new Quaternion[bones.Length];
            restInPivot = new Matrix4x4[bones.Length];
            var at = new Dictionary<string, Vector3>();
            for (int i = 0; i < bones.Length; i++)
            {
                var b = bones[i];
                Matrix4x4 parent = b.parent == null ? Matrix4x4.identity
                                 : world.TryGetValue(b.parent, out var p) ? p : b.parent.localToWorldMatrix;
                Matrix4x4 local = parent.inverse * world[b];
                Vector3 f = local.GetColumn(2), u = local.GetColumn(1);
                restTurn[i] = f.sqrMagnitude > 1e-10f && u.sqrMagnitude > 1e-10f ? Quaternion.LookRotation(f, u) : b.localRotation;
                at[b.name] = pivot.InverseTransformPoint(world[b].GetColumn(3));
                restInPivot[i] = pivot.worldToLocalMatrix * world[b];
                if (b.name == "jaw") jaw = b;
            }
            // the clips' frame from the rig's rest (Blender: root at the origin, spine_01 at (0, 0.55, 1.19), neck_01 at
            // (0, -0.80, 1.26), the thighs at x +-0.24)
            if (at.TryGetValue("root", out var root) && at.TryGetValue("spine_01", out var back) && at.TryGetValue("neck_01", out var front)
                && at.TryGetValue("thigh_l", out var thighL) && at.TryGetValue("thigh_r", out var thighR))
            {
                clipUp = Vector3.up;
                clipAhead = Vector3.ProjectOnPlane(front - back, clipUp).normalized;
                clipLeft = Vector3.ProjectOnPlane(thighL - thighR, clipUp);
                clipLeft = (clipLeft - Vector3.Dot(clipLeft, clipAhead) * clipAhead).normalized;
                clipScale = (front - back).magnitude / new Vector3(0f, 1.35f, .0694f).magnitude;
                clipAt = root;
                ClipGround = t.transform.InverseTransformPoint(pivot.TransformPoint(root)).y + T.TigH * .5f;
            }
            FindBones(world);
            full = skin;
        }

        // A point of the clips' frame (Blender m) in the pivot's.
        Vector3 InClip(Vector3 p) => clipAt + clipScale * (p.x * clipLeft - p.y * clipAhead + p.z * clipUp);

        void OnDestroy()
        {
            if (graph.IsValid()) graph.Destroy();
        }

        void LateUpdate()
        {
            if (tiger == null || model == null || clips.Count < Inputs.Length || !found) return;
            bool seen = PoseUnseen;
            if (!seen) foreach (var shown in drawn) if (shown != null && shown.isVisible) { seen = true; break; }
            if (!seen) return;
            if (!graph.IsValid() && !Build()) return;
            var map = tiger.transform.parent;
            if (map == null) return;
            // its box is a physics body, drawn between its last two steps: a step behind the clock. So is all of this.
            double now = tiger.DrawnClock;
            int k = tiger.Index;
            var s = T.TigerNow(k, now);
            Does = s.does;
            StageAge = s.age;
            StageLeft = s.length - s.age;
            Stand(map, k, s, out float down);
            Pose(s, down);
            Paws(map, k, s);
            Bite(map, k, s);
            if (PoseUnseen) Watch(map, s, now);
            Live = true;
        }

        // The body on the ground: its middle where the clock has it, along the ground under its shoulders and hips, half over with
        // the slope across; and into the bends as it runs up.
        void Stand(Transform map, int k, in T.TigerState s, out float down)
        {
            Vector3 middle = T.LineSpot(k, s.m, s.side), ahead = T.Level(s.yaw), right = T.Level(s.yaw + 90f);
            float fore = T.OnGround(middle + ahead * Half).y, hind = T.OnGround(middle - ahead * Half).y;
            float over = T.OnGround(middle + right * .3f).y - T.OnGround(middle - right * .3f).y;
            float pitch = Mathf.Atan2(hind - fore, 2f * Half) * Mathf.Rad2Deg, roll = Mathf.Atan2(over, .6f) * Mathf.Rad2Deg * .5f;
            if (s.does == T.TigerDoes.Up)
            {
                float inTo = T.Ease(s.run / 2.5f) * T.Ease((s.runs - s.run) / 2.5f);
                roll -= Mathf.Clamp(Mathf.Atan(T.TigerTrackTurns(k, s.turn, true, s.run) * T.TigVUp * T.TigVUp / 9.81f) * Mathf.Rad2Deg * .5f, -12f, 12f) * inTo;
            }
            middle.y = (fore + hind) * .5f;
            // (12-25, second: off the spring, which ends in the level gallop's flight, into the downhill one over 0.16 s - all of it came in
            // in one frame, and the whole tiger with it by 2 to 5 cm)
            down = s.does == T.TigerDoes.Down ? Mathf.Clamp01(pitch / BankDeg) * T.Ease(s.age / .16f) : 0f;
            pivot.rotation = map.rotation * Quaternion.Euler(pitch, s.yaw, roll) * faced;
            pivot.position = map.TransformPoint(middle) - pivot.TransformVector(clipAt);
        }

        void Pose(in T.TigerState s, float down)
        {
            for (int i = 0; i < playables.Length; i++) mixer.SetInputWeight(i, 0f);
            int other = s.other ? 1 : 0;
            switch (s.does)
            {
                case T.TigerDoes.Down: case T.TigerDoes.Up:
                {
                    bool up = s.does == T.TigerDoes.Up;
                    Phase = Mathf.Repeat(Strides(s, s.run) - TigerMoves.ClipFrom, 1f);
                    int a = up ? RunUp + other : Run + 2 * other;
                    Set(a, Phase * lengths[a], 1f - down);
                    if (!up) Set(a + 1, Phase * lengths[a + 1], down);
                    Now = Inputs[down >= .5f ? a + 1 : a] + " at " + Phase.ToString("F2") + (down > 0f && down < 1f ? " (downhill " + down.ToString("F2") + ")" : "");
                    break;
                }
                case T.TigerDoes.Wiggle:
                    Set(Wiggle, s.age / Mathf.Max(1e-3f, s.length) * lengths[Wiggle], 1f);
                    Now = Inputs[Wiggle];
                    break;
                default:
                {
                    int a = (s.does == T.TigerDoes.Spring ? Spring : s.does == T.TigerDoes.EatRail ? s.wide ? Rail2 : Rail : Top) + other;
                    Set(a, s.at, 1f);
                    Now = Inputs[a] + " at " + s.at.ToString("F2") + " s";
                    break;
                }
            }
            Now += " [" + s.does + "]";
            graph.Evaluate(0f);
        }

        void Set(int clip, float at, float weight)
        {
            if (weight <= 0f) return;
            playables[clip].SetTime(Mathf.Clamp(at, 0f, lengths[clip]));
            mixer.SetInputWeight(clip, weight);
            Played.Add(Inputs[clip]);
        }

        // ------------------------------------------------------------------ its paws

        // A run's strides d metres on: from the flight it leaves the movement before it in to the flight it meets the next in, a
        // whole number of them (each a little longer or shorter than the clip's).
        static float Strides(in T.TigerState s, float d) => TigerMoves.Gate + Whole(s) * d / s.runs;
        static float StrideAt(in T.TigerState s, float strides) => (strides - TigerMoves.Gate) * s.runs / Whole(s);
        static int Whole(in T.TigerState s) => Mathf.Max(1, Mathf.RoundToInt(s.runs / (s.does == T.TigerDoes.Up ? TigerMoves.StrideUp : TigerMoves.StrideDown)));

        // Every paw on the ground there is under it: where the clip has it, and standing, where it came down. In a run it comes
        // down where the clip has it in the middle of its stand, and swings from the one place to the next; in the movements its
        // places are the movement's own (TigerMove.paws).
        void Paws(Transform map, int k, in T.TigerState s)
        {
            Vector3 middle = T.LineSpot(k, s.m, s.side), ahead = T.Level(s.yaw);
            Quaternion ground = Quaternion.LookRotation(pivot.TransformDirection(clipAhead), pivot.TransformDirection(clipUp));
            bool runs = s.does == T.TigerDoes.Down || s.does == T.TigerDoes.Up;
            for (int i = 0; i < 4; i++)
            {
                var l = legs[i];
                l.upper.localPosition = l.root;                   // (Reach had moved it)
                pawAt[i] = l.tip.position;
                pawTurn[i] = l.tip.rotation;
                endAt[i] = l.end.position;
                endTurn[i] = l.end.rotation;
                Vector3 own = Laud(pawAt[i]);
                Vector3 place = Ahead(middle, ahead, own.y, own.x);
                stands[i] = float.NaN;
                if (runs) place += InStride(k, s, i, own.x, place);
                else if (s.does != T.TigerDoes.Wiggle) place = InMove(k, s, i, place);
                Vector3 normal = T.GroundUp(place), along = Vector3.ProjectOnPlane(ahead, normal);
                // (a toe's joint never lower than it stands: between the two gallops' poses it dipped 4 cm into the bank's edge)
                place = T.OnGround(place) + normal * Mathf.Max(own.z, ToeStands);
                pawTo[i] = map.TransformPoint(place);
                pawTip[i] = Quaternion.LookRotation(map.TransformDirection(along), map.TransformDirection(normal)) * Quaternion.Inverse(ground) * pawTurn[i];
                Reach(i);
            }
        }

        const float ToeStands = .09f;                     // a toe's joint over the ground its paw stands on (m; the clips' PAD)

        // `on` metres ahead of p and `left` to the left of it, level.
        static Vector3 Ahead(Vector3 p, Vector3 way, float on, float left) => p + way * on + new Vector3(-way.z, 0f, way.x) * left;

        // One stand of a run's paw: when (strides) and where ahead of its middle (m) it comes down and leaves the ground, whether
        // it is whole within the run, and where the paw is all through it. (12-25: how far downhill it is there and then, one
        // number a stand; as steep as it was at the moment, the stand slid 19 cm over the bank's foot.)
        struct Stood { public float on, off, front, back; public bool whole; public Vector3 at; }

        // How far to its left a run's paws stand (m; the clips' PAW_W: left fore, right fore, left hind, right hind, in either hand
        // the same). Not where the pose has the paw: between the flat gallop and the downhill one that swung 10 cm to the side.
        static readonly float[] RunLeft = { .26f, -.26f, .29f, -.29f };

        Stood StandAt(int k, in T.TigerState s, int i, float n)
        {
            bool up = s.does == T.TigerDoes.Up;
            int beat = (s.other ? i ^ 1 : i) * 4;
            float[] flat = up ? TigerMoves.RunUpBeats : TigerMoves.RunBeats, steep = up ? TigerMoves.RunUpBeats : TigerMoves.RunDownBeats;
            float down = 0f;
            if (!up)
            {
                Vector3 p = T.TigerTrackAt(k, s.turn, up, StrideAt(s, n + (flat[beat] + flat[beat + 1] + steep[beat] + steep[beat + 1]) * .25f), out Vector3 way);
                down = Mathf.Clamp01(Mathf.Atan2(T.OnGround(p - way * Half).y - T.OnGround(p + way * Half).y, 2f * Half) * Mathf.Rad2Deg / BankDeg);
            }
            float B(int c) => Mathf.Lerp(flat[beat + c], steep[beat + c], down);
            Stood st;
            st.on = n + B(0);
            st.off = n + B(1);
            st.front = B(2);
            st.back = B(3);
            st.whole = st.on >= TigerMoves.Gate && st.off <= TigerMoves.Gate + Whole(s);
            st.at = OnTrack(k, s, (st.on + st.off) * .5f, (st.front + st.back) * .5f, RunLeft[i]);
            return st;
        }

        static Vector3 OnTrack(int k, in T.TigerState s, float strides, float ahead, float left)
        {
            Vector3 p = T.TigerTrackAt(k, s.turn, s.does == T.TigerDoes.Up, StrideAt(s, strides), out Vector3 way);
            return Ahead(p, way, ahead, left);
        }

        // How far a paw is from where the clip has it (level; now, in the run's strides).
        Vector3 InStride(int k, in T.TigerState s, int i, float left, Vector3 clip)
        {
            float strides = Strides(s, s.run), n = Mathf.Floor(strides);
            Stood last = StandAt(k, s, i, n), next;
            if (strides < last.on) { next = last; last = StandAt(k, s, i, n - 1f); }
            else next = StandAt(k, s, i, n + 1f);

            if (strides <= last.off)
            {
                if (!last.whole) return Vector3.zero;
                stands[i] = last.on;
                return last.at - clip;
            }
            // off the clip's own place as the one ends and the other begins
            float from = last.whole ? last.off : TigerMoves.Gate, to = next.whole ? next.on : TigerMoves.Gate + Whole(s);
            Vector3 offLast = last.whole ? last.at - OnTrack(k, s, last.off, last.back, left) : Vector3.zero;
            Vector3 offNext = next.whole ? next.at - OnTrack(k, s, next.on, next.front, left) : Vector3.zero;
            return Vector3.Lerp(offLast, offNext, T.Ease((strides - from) / Mathf.Max(1e-3f, to - from)));
        }

        // Where a paw is in a movement: its own place from PawTakes of a second after it came down until it leaves the ground, and
        // from there back to the clip's within PawLeaves (12-25: let go before it left, a forepaw slid 4 cm; drawn there before
        // it came down, a foreleg jerked as the movement began).
        const float PawTakes = .05f, PawLeaves = .06f;
        Vector3 InMove(int k, in T.TigerState s, int i, Vector3 clip)
        {
            var paws = (s.does == T.TigerDoes.Spring ? TigerMoves.Spring : s.does == T.TigerDoes.EatRail ? T.RailOf(s) : TigerMoves.Top).paws[s.other ? i ^ 1 : i];
            Vector3 place = clip;
            for (int n = 0; n + 3 < paws.Length; n += 4)
            {
                if (s.at < paws[n] || s.at >= paws[n + 1] + PawLeaves) continue;
                if (s.at <= paws[n + 1]) stands[i] = n / 4;
                // (where the crouch on the top has it: the clip's own in either hand - the crouch has no mirror image)
                if (paws[n] < 0f || paws[n + 1] > 90f) continue;
                place += (T.TigerMoveSpot(k, s, paws[n + 2], paws[n + 3]) - clip)
                         * (T.Ease((s.at - paws[n]) / PawTakes) - T.Ease((s.at - paws[n + 1]) / PawLeaves));
            }
            return place;
        }


        // ------------------------------------------------------------------ its mouth and the meat

        const float GripX = .42f, GripUp = .06f;                          // the lashing in the meat's own frame: along the bone, over its middle (m)
        static readonly Vector3 Grip = new Vector3(0f, -1.54f, 1.145f);   // ... and in the clips' frame at rest: across its canines, the jaw at 32 degrees
        static readonly Vector3 Fang = new Vector3(.073f, -1.621f, 1.092f), LowFang = new Vector3(.062f, -1.647f, 1.214f);    // the left canines' tips (the right ones: mirrored)

        Transform neck1, neck2, head;
        sealed class Leg { public Transform upper, lower, end, tip; public Vector3 root; }
        readonly Leg[] legs = new Leg[4];                                 // left and right fore, left and right hind
        Quaternion headRest = Quaternion.identity, jawRest = Quaternion.identity;
        Vector3 gripInHead;
        readonly Vector3[] fangInHead = new Vector3[2], fangInJaw = new Vector3[2];
        readonly Vector3[] pawAt = new Vector3[4], endAt = new Vector3[4], pawTo = new Vector3[4];
        readonly Quaternion[] pawTurn = new Quaternion[4], endTurn = new Quaternion[4], pawTip = new Quaternion[4];
        readonly float[] stands = new float[4];                           // which stand each paw is in (NaN: in the air)
        bool found;

        public bool Biting { get; private set; }          // the meat is held by its teeth now
        public float GripOff { get; private set; }        // ... how far the lashing is from where it bit (m)
        public float FangGap { get; private set; }        // ... its upper and its lower fangs from the bone's middle line (m)
        public float LowFangGap { get; private set; }
        public float JawOpen { get; private set; }        // the jaw's angle on the head (degrees)
        public Vector2 HeadTurn { get; private set; }     // the head's turn on the body: to its left, up (degrees)

        // Its head onto the lump as it bites (the clips have it on level ground), and the lump in its teeth until it lets go.
        void Bite(Transform map, int k, in T.TigerState s)
        {
            var lump = tiger.Meat;
            Biting = MeatHeld = false;
            if (lump == null) return;
            var l = T.TigerLump(k, s);
            Vector3 at = map.TransformPoint(T.LumpAt(k, l, out Quaternion turn));
            turn = map.rotation * turn;
            Vector3 lashing = turn * new Vector3(GripX, GripUp, 0f) * pivot.lossyScale.y;
            bool rail = s.does == T.TigerDoes.EatRail, meal = rail || s.does == T.TigerDoes.EatTop;
            float bite = (rail ? T.RailOf(s) : TigerMoves.Top).bite;
            if (meal && s.at < bite + .4f)
            {
                float w = s.at < bite + .08f ? T.Ease((s.at - bite + .18f) / .18f) : 1f - T.Ease((s.at - bite - .08f) / .32f);
                if (w > 0f)
                {
                    Quaternion was = head.rotation;
                    TwoBones(neck1, neck2, head, head.position + (at + lashing - head.TransformPoint(gripInHead)) * w, .995f);
                    head.rotation = was;
                }
            }
            if (l.held > 0f) at = Vector3.Lerp(at, head.TransformPoint(gripInHead) - lashing, l.held);
            lump.SetPositionAndRotation(at, turn);
            MeatHeld = l.held > 0f;
            Biting = l.held >= 1f;
            if (MeatHeld) MeatFrames++;
        }

        void FindBones(Dictionary<Transform, Matrix4x4> world)
        {
            var by = new Dictionary<string, Transform>();
            foreach (var b in bones) by[b.name] = b;
            Transform B(string n) => by.TryGetValue(n, out var b) ? b : null;
            neck1 = B("neck_01"); neck2 = B("neck_02"); head = B("head");
            string[] side = { "_l", "_r" };
            for (int i = 0; i < 4; i++)
                legs[i] = i < 2 ? new Leg { upper = B("upperarm" + side[i]), lower = B("forearm" + side[i]), end = B("hand" + side[i]), tip = B("finger" + side[i]) }
                                : new Leg { upper = B("thigh" + side[i - 2]), lower = B("shin" + side[i - 2]), end = B("foot" + side[i - 2]), tip = B("toe" + side[i - 2]) };
            found = neck1 != null && neck2 != null && head != null && jaw != null;
            foreach (var l in legs) found &= l.upper != null && l.lower != null && l.end != null && l.tip != null;
            if (!found) return;
            foreach (var l in legs) l.root = l.upper.localPosition;       // (no clip moves it)
            Quaternion toPivot = Quaternion.Inverse(pivot.rotation);
            headRest = toPivot * world[head].rotation;
            jawRest = toPivot * world[jaw].rotation;
            Vector3 In(Transform b, Vector3 p) => world[b].inverse.MultiplyPoint3x4(pivot.TransformPoint(InClip(p)));
            gripInHead = In(head, Grip);
            for (int i = 0; i < 2; i++)
            {
                var right = new Vector3(i == 0 ? 1f : -1f, 1f, 1f);
                fangInHead[i] = In(head, Vector3.Scale(Fang, right));
                fangInJaw[i] = In(jaw, Vector3.Scale(LowFang, right));
            }
        }

        // A place in the tiger's own frame: metres to its left, ahead and up.
        Vector3 Laud(Vector3 world)
        {
            Vector3 v = (pivot.InverseTransformPoint(world) - clipAt) / clipScale;
            return new Vector3(Vector3.Dot(v, clipLeft), Vector3.Dot(v, clipAhead), Vector3.Dot(v, clipUp));
        }

        // Two bones bent so the third's joint comes to `to`, the bend's side kept.
        static void TwoBones(Transform a, Transform b, Transform c, Vector3 to, float straight)
        {
            Vector3 pa = a.position, pb = b.position, pc = c.position;
            float ab = (pb - pa).magnitude, bc = (pc - pb).magnitude;
            Vector3 d = to - pa;
            float far = Mathf.Clamp(d.magnitude, Mathf.Abs(ab - bc) * 1.02f + 1e-4f, (ab + bc) * straight);
            if (d.sqrMagnitude < 1e-10f) return;
            Vector3 way = d.normalized, side = Vector3.ProjectOnPlane(pb - pa, (pc - pa).normalized);
            side = Quaternion.FromToRotation((pc - pa).normalized, way) * side;
            side = Vector3.ProjectOnPlane(side, way);
            if (side.sqrMagnitude < 1e-10f) side = Vector3.ProjectOnPlane(Vector3.up, way);
            side.Normalize();
            float along = (ab * ab - bc * bc + far * far) / (2f * far), off = Mathf.Sqrt(Mathf.Max(0f, ab * ab - along * along));
            Vector3 nb = pa + way * along + side * off, nc = pa + way * far;
            a.rotation = Quaternion.FromToRotation(pb - pa, nb - pa) * a.rotation;
            b.rotation = Quaternion.FromToRotation(c.position - b.position, nc - b.position) * b.rotation;
        }

        // A leg to its paw's place: the paw as it was turned (and with the ground), the heel or wrist over it as the clip has it.
        // Where the leg would not reach: a hind paw's heel is given toward the hip, and the hip slides after what is short even so.
        // A foreleg's shoulder goes first, as a cat's does, RootGives at most, then its wrist bows (12-25, second: the wrist first,
        // its heel went 5 cm into the hill's edge) - and the shoulder starts a little before the arm is straight (Short): an arm
        // straight one frame and folding the next threw its elbow out. Its wrist bowed all the way and the paw still short of its
        // place (12-25, third: about one run down in thirty, the first forepaw off the spring), the shoulder goes on, RootAtMost at
        // most: the paw came down 2 to 3 cm short of where it then stood. (RootGives was .06: with the paw at its place the bowed
        // wrist's heel went 5.1 cm into the hill's edge.)
        const float RootGives = .08f, HipGives = .06f, RootAtMost = .11f, NearlyStraight = .07f;

        // How far a foreleg's shoulder goes for a reach of d with an arm `most` long: from a little before it is straight on.
        static float Short(float d, float most)
        {
            float soft = most * NearlyStraight, from = most - soft;
            return d <= from ? 0f : d - from - soft * (1f - Mathf.Exp(-(d - from) / soft));
        }

        void Reach(int i)
        {
            var l = legs[i];
            bool fore = i < 2;
            Quaternion with = pawTip[i] * Quaternion.Inverse(pawTurn[i]);
            Vector3 over = with * (endAt[i] - pawAt[i]), hip = l.upper.position, toHip = hip - pawTo[i];
            float most = ((l.lower.position - hip).magnitude + (l.end.position - l.lower.position).magnitude) * .995f;
            Quaternion give = Quaternion.identity;
            bool Bows(Quaternion by)
            {
                float d = (pawTo[i] + by * over - hip).magnitude;
                return fore ? Short(d, most) > RootGives : d > most;
            }
            if (Bows(give))
            {
                Quaternion all = Quaternion.FromToRotation(over, toHip);
                float lo = 0f, hi = 1f;
                for (int n = 0; n < 12; n++)
                {
                    float mid = (lo + hi) * .5f;
                    if (Bows(Quaternion.Slerp(Quaternion.identity, all, mid))) lo = mid; else hi = mid;
                }
                give = Quaternion.Slerp(Quaternion.identity, all, hi);
            }
            Vector3 far = pawTo[i] + give * over - hip;
            l.upper.position = hip + far.normalized * Mathf.Clamp(fore ? Short(far.magnitude, most) : far.magnitude - most, 0f, fore ? RootAtMost : HipGives);

            TwoBones(l.upper, l.lower, l.end, pawTo[i] + give * over, .9995f);
            l.end.rotation = give * with * endTurn[i];
            l.tip.rotation = pawTip[i];
        }

        // ------------------------------------------------------------------ a check's

        void Watch(Transform map, in T.TigerState s, double now)
        {
            WatchMouth();
            WatchTremble(s, now);
            WatchPaws(map, s);
            WatchMeat(s, now);
            WatchBones(s, now);
            WatchBars(map, s);
            if (s.does == T.TigerDoes.EatTop) MeasureWinch(tiger.Index);
            for (int i = 0; i < bones.Length; i++)
            {
                float a = Quaternion.Angle(restTurn[i], bones[i].localRotation);
                if (a > Swing) { Swing = a; SwingBone = bones[i].name; }
            }
            MeasureLowest(map, s);
        }

        // The bite, and how the mouth and the head are turned.
        void WatchMouth()
        {
            Quaternion inBody = Quaternion.Inverse(pivot.rotation), headBy = inBody * head.rotation * Quaternion.Inverse(headRest), jawBy = inBody * jaw.rotation * Quaternion.Inverse(jawRest);
            JawOpen = Quaternion.Angle(headBy, jawBy);
            Vector3 nose = headBy * clipAhead;
            HeadTurn = new Vector2(Mathf.Atan2(Vector3.Dot(nose, clipLeft), Vector3.Dot(nose, clipAhead)) * Mathf.Rad2Deg, Mathf.Asin(Mathf.Clamp(Vector3.Dot(nose, clipUp), -1f, 1f)) * Mathf.Rad2Deg);
            var seen = MeatHeld ? MeatSeen : null;
            if (seen == null) return;
            // (the bone's middle line as drawn: from the ham's end to the knuckles)
            float size = pivot.lossyScale.y;
            Vector3 a = seen.position + seen.rotation * new Vector3(.25f, GripUp, 0f) * size, b = seen.position + seen.rotation * new Vector3(.6f, GripUp, 0f) * size;
            float Off(Vector3 p) => (p - a - (b - a) * Mathf.Clamp01(Vector3.Dot(p - a, b - a) / (b - a).sqrMagnitude)).magnitude;

            GripOff = (head.TransformPoint(gripInHead) - (seen.position + seen.rotation * new Vector3(GripX, GripUp, 0f) * size)).magnitude;
            FangGap = Mathf.Min(Off(head.TransformPoint(fangInHead[0])), Off(head.TransformPoint(fangInHead[1])));
            LowFangGap = Mathf.Min(Off(jaw.TransformPoint(fangInJaw[0])), Off(jaw.TransformPoint(fangInJaw[1])));

        }

        // Over the check: how often a second its jaw and its head go back and forth by 3 degrees or more (a tremble: the clips'
        // chewing of 12-22, 18 times), how fast the head turns on the body (deg/s), how far the bite strays from the lashing
        // and the fangs from the bone's middle line while it holds the meat (m); its paws' lowest, and how far one on the
        // ground slides there (m, 12-25).
        public int JawTurnsMost { get; private set; }
        public int HeadTurnsMost { get; private set; }
        public string TurnsWhere { get; private set; } = "-";
        public float HeadFastest { get; private set; }
        public string HeadFastestWhere { get; private set; } = "-";
        public int BiteFrames { get; private set; }
        public float GripOffMost { get; private set; }
        public float FangLeast { get; private set; } = float.PositiveInfinity;
        public float FangMost { get; private set; }
        public float PawLowest { get; private set; } = float.PositiveInfinity;
        public float PawSlide { get; private set; }
        public string PawSlideWhere { get; private set; } = "-";
        public int PawStands { get; private set; }

        sealed class BackAndForth
        {
            readonly Queue<double> turns = new Queue<double>();
            float far;
            int way;
            public void Clear() { turns.Clear(); way = 0; far = float.NaN; }
            public int Add(float v, double t)
            {
                if (float.IsNaN(far)) far = v;
                if (way == 0) { if (Mathf.Abs(v - far) >= 3f) { way = v > far ? 1 : -1; far = v; } }
                else if ((v - far) * way > 0f) far = v;
                else if (Mathf.Abs(v - far) >= 3f) { turns.Enqueue(t); way = -way; far = v; }
                while (turns.Count > 0 && turns.Peek() < t - 1.0) turns.Dequeue();
                return turns.Count;
            }
        }
        readonly BackAndForth jawTurns = new BackAndForth(), yawTurns = new BackAndForth(), pitchTurns = new BackAndForth();
        double mouthClock = double.NaN;
        Quaternion mouthHead;

        void WatchTremble(in T.TigerState s, double now)
        {
            string where = "tiger " + tiger.Index + " " + s.does + " at " + s.age.ToString("F2") + " s";
            if (s.does == T.TigerDoes.Wiggle) { jawTurns.Clear(); yawTurns.Clear(); pitchTurns.Clear(); }
            else
            {
                int j = jawTurns.Add(JawOpen, now), h = Mathf.Max(yawTurns.Add(HeadTurn.x, now), pitchTurns.Add(HeadTurn.y, now));
                if (s.does == T.TigerDoes.Down) h = 0;          // (its head keeps level as it gallops: that is not trembling)
                if (Mathf.Max(j, h) > Mathf.Max(JawTurnsMost, HeadTurnsMost)) TurnsWhere = where;
                JawTurnsMost = Mathf.Max(JawTurnsMost, j);
                HeadTurnsMost = Mathf.Max(HeadTurnsMost, h);
            }
            Quaternion by = Quaternion.Inverse(pivot.rotation) * head.rotation;
            double dt = now - mouthClock;
            if (dt > 1e-4 && dt < .05)
            {
                float v = (float)(Quaternion.Angle(mouthHead, by) / dt);
                if (v > HeadFastest) { HeadFastest = v; HeadFastestWhere = where; }
            }
            mouthClock = now;
            mouthHead = by;
            if (!Biting) return;
            BiteFrames++;
            GripOffMost = Mathf.Max(GripOffMost, GripOff);
            FangLeast = Mathf.Min(FangLeast, Mathf.Min(FangGap, LowFangGap));
            FangMost = Mathf.Max(FangMost, Mathf.Max(FangGap, LowFangGap));
        }

        // As drawn, after the legs have reached: a paw's joint over the ground less the clip's own height of a standing one, and
        // how far it has gone from where it was when this stand of it began.
        readonly Vector3[] stoodAt = new Vector3[4];
        readonly float[] stoodIn = { float.NaN, float.NaN, float.NaN, float.NaN };
        T.TigerDoes stoodDoes;
        const float Sole = .09f;
        void WatchPaws(Transform map, in T.TigerState s)
        {
            for (int i = 0; i < 4; i++)
            {
                Vector3 p = map.InverseTransformPoint(legs[i].tip.position);
                PawLowest = Mathf.Min(PawLowest, p.y - T.OnGround(p).y - Sole);
                if (float.IsNaN(stands[i])) { stoodIn[i] = float.NaN; continue; }
                if (stands[i] != stoodIn[i] || s.does != stoodDoes) { stoodIn[i] = stands[i]; stoodAt[i] = p; PawStands++; continue; }
                Vector3 off = p - stoodAt[i];
                off.y = 0f;
                if (off.magnitude <= PawSlide) continue;
                PawSlide = off.magnitude;
                PawSlideWhere = "tiger " + tiger.Index + "'s " + legs[i].tip.name + ", " + s.does + " at " + s.age.ToString("F2") + " s";
            }
            stoodDoes = s.does;
        }

        // 12-22, the user's "튀는 곳": every bone's fastest move from one frame to the next on the device clock (m/s; frames the
        // clock skipped - a picture taken - are left out, and so is the first tenth of a second it is there: physics has not
        // stepped it yet), and the body's, where.
        void WatchBones(in T.TigerState s, double now)
        {
            if (double.IsNaN(boneFrom)) boneFrom = now + .1;
            if (boneAt == null || boneAt.Length != bones.Length + 1) { boneAt = new Vector3[bones.Length + 1]; boneClock = double.NaN; }
            double dt = now - boneClock;
            bool timed = dt > 1e-4 && dt < .05 && now > boneFrom;
            for (int i = 0; i <= bones.Length; i++)
            {
                Vector3 p = i < bones.Length ? bones[i].position : tiger.transform.position;
                if (timed)
                {
                    float v = (float)((p - boneAt[i]).magnitude / dt);
                    if (i == bones.Length)
                    {
                        if (v > BodyFastest)
                        {
                            BodyFastest = v;
                            BodyFastestWhere = "tiger " + (tiger.Index + 1) + " " + s.does + " at " + s.age.ToString("F2") + " s, clock " + now.ToString("F2") + ", over " + (dt * 1000).ToString("F1") + " ms";
                        }
                    }
                    else if (v > BoneFastest)
                    {
                        BoneFastest = v;
                        BoneFastestWhere = bones[i].name + ", " + s.does + " at " + s.age.ToString("F2") + " s (" + Now + ")";
                    }
                }
                boneAt[i] = p;
            }
            boneClock = now;
        }

        // How near anything of it - its joints, its fangs, its tail's tip, the ham in its teeth - comes to the bars beside it (m,
        // level): the pit's rail before it and along bearing 270, the komodo's pen along bearing 214 (12-25: the first tiger turned
        // round with its head and the meat through those).
        public float BarsLeast { get; private set; } = float.PositiveInfinity;
        public string BarsLeastWhere { get; private set; } = "-";
        Transform tail5, tail6;

        void WatchBars(Transform map, in T.TigerState s)
        {
            string at = s.does + " at " + s.age.ToString("F2") + " s";
            void Near(Vector3 world, float wide, string what)
            {
                Vector3 p = map.InverseTransformPoint(world);
                float r = T.Radius(p), b = T.Bearing(p);
                float off = r > T.BankFoot ? r * Mathf.Sin(Mathf.DeltaAngle(214f, b) * Mathf.Deg2Rad)
                                           : Mathf.Min(r - T.RailR, r * Mathf.Sin(Mathf.DeltaAngle(b, 270f) * Mathf.Deg2Rad));
                if (off - wide < BarsLeast) { BarsLeast = off - wide; BarsLeastWhere = "tiger " + tiger.Index + "'s " + what + ", " + at; }
            }
            foreach (var b in bones)
            {
                Near(b.position, 0f, b.name);
                if (b.name == "tail_05") tail5 = b; else if (b.name == "tail_06") tail6 = b;
            }
            if (tail5 != null && tail6 != null) Near(2f * tail6.position - tail5.position, 0f, "tail's tip");
            for (int i = 0; i < 2; i++) Near(head.TransformPoint(fangInHead[i]), 0f, "fangs");
            if (MeatHeld && MeatSeen != null) Near(MeatSeen.position, .29f, "meat");
        }

        // The meat's fastest move and turn from frame to frame.

        bool heldBefore;
        void WatchMeat(in T.TigerState s, double now)
        {
            if (MeatHeld && !heldBefore) Catches++;
            heldBefore = MeatHeld;
            Transform seen = MeatSeen;
            if (seen == null || !seen.gameObject.activeInHierarchy) { meatSeenBefore = false; return; }
            Vector3 p = seen.position;
            Quaternion q = seen.rotation;
            double dt = now - meatSeenClock;
            if (meatSeenBefore && dt > 1e-4 && dt < .2)
            {
                float v = (float)((p - meatSeenAt).magnitude / dt), w = (float)(Quaternion.Angle(q, meatSeenTurn) / dt);
                string where = "tiger " + tiger.Index + " " + s.does + " at " + s.age.ToString("F2") + " s, ";
                if (v > MeatFastest) { MeatFastest = v; MeatFastestWhere = where + (p - meatSeenAt).magnitude.ToString("F3") + " m in " + (dt * 1000.0).ToString("F1") + " ms"; }
                if (w > MeatTurnFastest) { MeatTurnFastest = w; MeatTurnFastestWhere = where + Quaternion.Angle(q, meatSeenTurn).ToString("F1") + " deg in " + (dt * 1000.0).ToString("F1") + " ms"; }
            }
            meatSeenBefore = true;
            meatSeenAt = p;
            meatSeenTurn = q;
            meatSeenClock = now;
        }

        // How far the meat is from its line's winch stand (m), each against each of the stand's parts in the stand's own frame
        // (its boxes there are tight: the stand stands square to the line); below 0 they overlap.
        void MeasureWinch(int k)
        {
            var frame = tiger.Meat != null ? tiger.Meat.parent : null;
            if (frame == null) return;
            if (winchDrawn == null)
            {
                string name = "RM winch stand " + k;
                foreach (var t in frame.root.GetComponentsInChildren<Transform>(true)) if (t.name == name) { winchStand = t; break; }
                winchDrawn = winchStand != null ? winchStand.GetComponentsInChildren<Renderer>(false) : Array.Empty<Renderer>();
            }
            if (winchStand == null) return;
            Matrix4x4 toStand = winchStand.worldToLocalMatrix;
            Bounds meat = default;
            bool any = false;
            foreach (var rr in tiger.Meat.GetComponentsInChildren<Renderer>(false)) if (rr.enabled) Grow(ref meat, ref any, toStand, rr);
            if (!any) return;
            foreach (var rr in winchDrawn)
            {
                if (rr == null || !rr.enabled) continue;
                Bounds part = default;
                bool got = false;
                Grow(ref part, ref got, toStand, rr);
                float gap = Gap(part, meat);
                if (gap < WinchClear) { WinchClear = gap; WinchClearWhat = rr.name + ", tiger " + k + " at " + StageAge.ToString("F2") + " s"; }
            }
        }

        // The lowest point of the full mesh over the ground under it, baked (the mesh is not readable), every fourth frame;
        // where it is, in the body's frame (m ahead of its middle, m left).
        void MeasureLowest(Transform map, in T.TigerState s)
        {
            if (full == null || Time.frameCount % 4 != 0) return;
            if (baked == null) baked = new Mesh { name = "RM tiger check bake" };
            full.BakeMesh(baked, true);
            baked.GetVertices(bakedVerts);
            Matrix4x4 skinAt = map.worldToLocalMatrix * Matrix4x4.TRS(full.transform.position, full.transform.rotation, Vector3.one);
            Vector3 floor = map.InverseTransformPoint(pivot.TransformPoint(clipAt)), up = map.InverseTransformDirection(pivot.TransformDirection(clipUp));
            float low = float.MaxValue;
            Vector3 lowAt = Vector3.zero;
            foreach (var v in bakedVerts)
            {
                Vector3 p = skinAt.MultiplyPoint3x4(v);
                if (Vector3.Dot(p - floor, up) > .2f) continue;
                float h = p.y - T.OnGround(p).y;
                if (h < low) { low = h; lowAt = p; }
            }
            if (low == float.MaxValue) return;
            string key = s.does.ToString();
            if (!Lowest.TryGetValue(key, out float was) || low < was)
            {
                Vector3 off = Laud(map.TransformPoint(lowAt));
                Lowest[key] = low;
                LowestWhere[key] = off.y.ToString("F2") + " m ahead, " + off.x.ToString("F2") + " m left, at " + Now;
            }
        }

        // A renderer's own box, its corners carried into another frame, added to a box there.
        static void Grow(ref Bounds into, ref bool any, Matrix4x4 to, Renderer rr)
        {
            Bounds lb = rr.localBounds;
            Matrix4x4 m = to * rr.transform.localToWorldMatrix;
            for (int i = 0; i < 8; i++)
            {
                Vector3 c = m.MultiplyPoint3x4(new Vector3((i & 1) == 0 ? lb.min.x : lb.max.x, (i & 2) == 0 ? lb.min.y : lb.max.y, (i & 4) == 0 ? lb.min.z : lb.max.z));
                if (any) into.Encapsulate(c);
                else { into = new Bounds(c, Vector3.zero); any = true; }
            }
        }

        // How far apart two boxes are along the axis they part most (m); below 0 they overlap by that much.
        static float Gap(Bounds a, Bounds b) =>
            Mathf.Max(Mathf.Max(a.min.x - b.max.x, b.min.x - a.max.x),
                      Mathf.Max(Mathf.Max(a.min.y - b.max.y, b.min.y - a.max.y), Mathf.Max(a.min.z - b.max.z, b.min.z - a.max.z)));

        void OnDisable()
        {
            if (baked != null) Destroy(baked);
            baked = null;
        }

        bool Build()
        {
            for (int i = 0; i < Inputs.Length; i++) if (!clips.ContainsKey(Inputs[i])) return false;
            var animator = model.GetComponent<Animator>();
            if (animator == null) animator = model.gameObject.AddComponent<Animator>();
            animator.runtimeAnimatorController = null;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.enabled = true;
            graph = PlayableGraph.Create("RM tiger " + tiger.Index);
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            var output = AnimationPlayableOutput.Create(graph, "tiger", animator);
            mixer = AnimationMixerPlayable.Create(graph, Inputs.Length);
            for (int i = 0; i < Inputs.Length; i++)
            {
                playables[i] = AnimationClipPlayable.Create(graph, clips[Inputs[i]]);
                playables[i].SetApplyFootIK(false);
                lengths[i] = clips[Inputs[i]].length;
                graph.Connect(playables[i], 0, mixer, i);
                mixer.SetInputWeight(i, i == 0 ? 1f : 0f);
            }
            output.SetSourcePlayable(mixer);
            graph.Play();
            return true;
        }
    }
}
