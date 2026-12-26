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
        AnimationClip[] crocodileClips;

        // the crocodile FBX's own clips (AN_Crocodile_*, its takes)
        // - and (12-23) the hunt's from RM_A_CrocodileCatch.fbx in place of its own: the same up to the bite, the slide back
        // into the water, the death roll and the way off made again (rm_bake_crocodile_catch.py)
        AnimationClip[] CrocodileClips
        {
            get
            {
                if (crocodileClips != null) return crocodileClips;
                var all = new List<AnimationClip>(Resources.LoadAll<AnimationClip>(AnimalFolder + "Crocodile"));
                all.AddRange(Resources.LoadAll<AnimationClip>(AnimalFolder + "CrocodileCatch"));   // (the later of a name stays: ClipsNamed)
                return crocodileClips = all.ToArray();
            }
        }
    }

    // A crocodile's swim and hunt (R1121, 12-22: baked by the crocodile's rigging session from its Blender tests -
    // ArtSource/PawnRush/RoyalMenagerieModels/animals/crocodile/NOTES.md 'Unity 클립'), sampled, never played. The clips are
    // in place: BridgeCrocodile carries the model (its point and its yaw), the clips bend it.
    // 12-22 again, the user's video review ("악어도 마찬가지로 지금 애니메이션이 덜 된 부분이 중간중간 있어 동영상을 보고 중간에
    // 튀는 부분 전부 자연스럽게 다듬어 프레임별로"): the model keeps no path of its own any more - the device swims one body
    // all the way and the model sits on it. On its loop: AN_Crocodile_Swim_In (crocodiles 0, 1) or _Swim_Out (2, 3) at its
    // place on the loop. Off it (Track, Return): AN_Crocodile_Swim, its tail beat run on by how fast it swims (and drawn
    // onto the loop's beat on the way home, so the loop's clip takes over in step), its body bent into a C by how fast it
    // turns. Lying in wait (12-25, Wait): the hunt clip's Lock frame, alive (Lie). On the hunt test's path (Lock, Bite, Recover): AN_Crocodile_Hunt_R or _L - _R_Miss / _L_Miss once the bite
    // found nobody (the same frames up to the bite) - at the device's path time, on the path pose the device gives for
    // that very clock time. Every crossfade runs on the device's clock.
    [DefaultExecutionOrder(1090)]
    public sealed class CrocodileMotion : MonoBehaviour
    {
        const string Swim = "AN_Crocodile_Swim", SwimIn = "AN_Crocodile_Swim_In", SwimOut = "AN_Crocodile_Swim_Out",
                     HuntR = "AN_Crocodile_Hunt_R", HuntL = "AN_Crocodile_Hunt_L", MissR = "AN_Crocodile_Hunt_R_Miss", MissL = "AN_Crocodile_Hunt_L_Miss";
        // 12-22, third pass: each hunt clip's deep twin (DeepOf inputs on), blended with it by how deep the bite is
        // (BridgeCrocodile.Deep), as the device blends their paths
        const string DeepR = "AN_Crocodile_HuntDeep_R", DeepL = "AN_Crocodile_HuntDeep_L", DeepMissR = "AN_Crocodile_HuntDeep_R_Miss", DeepMissL = "AN_Crocodile_HuntDeep_L_Miss";
        static readonly string[] Inputs = { Swim, SwimIn, SwimOut, HuntR, HuntL, MissR, MissL, DeepR, DeepL, DeepMissR, DeepMissL };
        const int SwimAt = 0, LoopIn = 1, LoopOut = 2, FirstHunt = 3, DeepOf = 4;
        // crossfades (clock seconds): into a hunt, onto the loop, off the loop, anything else (the same pose both ends)
        const float IntoHunt = .25f, OntoLoop = .5f, OffLoop = .3f, Else = .15f, OffPost = .45f, Again = .3f;
        // the hunt clip's first frame (the Lock's) taken while it glides in, its tail still: from Poise m before its
        // Track's end (back to the swim past Unpoise, planned again further off). A crossfade into the hunt while it
        // climbs blended the swim's folded arms with arms swinging forward and flipped them in a frame (12-22: 6,510
        // deg/s at 0.74 s); this way the crossfade is done before the Lock, between two folded swims.
        const float Poise = T.CrocPoise, Unpoise = 1.2f;
        // the straight swim: one tail beat a clip at the loop's speed (59 frames at 30); off the loop it beats between
        // BeatMin and BeatMax a second, drawn onto the loop's beat (LoopBeats a loop, rm_bake_crocodile_clips.py) at most
        // BeatPull a second on the way home
        // (12-25: BeatMax 1.5 before - at 3.8 m/s its tail beat for 2.9)
        const float Stride = 59f / 30f * T.CrocV, BeatMin = .35f, BeatMax = 2f, BeatPull = .3f;
        static readonly int[] LoopBeats = { 6, 6, 9, 9 };
        // the C a turn bends it into: degrees a bone at TurnFull degrees a second (head's chain, tail's), eased over BendLag s
        // (12-25, second pass: a turn runs down it - its head goes first, each tail bone bends where the bones before it bent, as
        // much later as it swims there; the whole C at once before, like a bent rod)
        const float TurnFull = 90f, HeadBend = 6f, TailBend = 6f, BendLag = .09f, TailStarts = .3f, TailApart = .19f, BendLate = .8f;
        // The same pass ("악어가 여전히 부자연 스러움"): over any swim, the clips' own wave (their tail's end swings, the rest of it is a rod)
        // made whole: degrees each bone turns more about its up, in step with its own beat (their phases, read off the clip),
        // more the harder it swims, never twice the same; its body rolls and its legs trail with the beat; it leans into its
        // turns; its nose points the way it rises or sinks (it came up level, like a lift).
        static readonly string[] WaveChain = { "spine_02", "spine_03", "neck_01", "head", "tail_01", "tail_02", "tail_03", "tail_04", "tail_05", "tail_06", "tail_07", "tail_08" };
        static readonly float[] WaveMore = { 1.2f, 1.2f, 1.1f, 1.6f, 2.6f, 3.6f, 4.4f, 4.8f, 4.6f, 3.8f, 2.6f, 1.4f };
        static readonly float[] WavePhase = { -77f, -23f, 25f, 92f, 128f, 73f, 22f, -20f, -60f, -98f, -135f, -170f };
        const float WaveRoll = 2.6f, WaveLegs = 6f, Lean = 7f, NoseMost = 24f, WaveOn = .35f, WaveOff = .2f;
        const double WaveSwell = 5.3;
        // 2026-12-25 ("모든 동작을 자연스럽게"): as it lies in wait (Wait: the hunt clip on its Lock frame, one still picture until
        // now) it lives - a slow wave runs down its tail and keeps it there, its hind legs scull, its neck and head go after
        // whoever it watches, further than its body has turned (BridgeCrocodile.Eyes), its trunk rises and sinks a little as it
        // breathes; all of it gone again LieOff s into its rearing. Degrees a bone; the tail's grow toward its end.
        const float LieOn = .6f, LieOff = .22f, LieTail = 4.6f, LieTailLag = .62f, LieLegs = 7f, LieLook = 1.5f, LieBreath = 1.1f;
        const double LieBeat = 2.6, LieSwell = 7.1, LieBreathT = 4.3;
        static readonly string[] LookChain = { "spine_03", "neck_01", "head" }, LegsBack = { "thigh_l", "thigh_r" };
        static readonly string[] HeadChain = { "spine_02", "spine_03", "neck_01", "head" };
        static readonly string[] TailChain = { "tail_01", "tail_02", "tail_03", "tail_04", "tail_05", "tail_06", "tail_07", "tail_08" };

        public static bool PoseUnseen;   // a check poses it whether or not a camera sees it
        public static bool Measure;      // a check measures every bone and the root frame to frame (never set in a game)

        BridgeCrocodile croc;
        Transform model, pivot;
        Quaternion facing;
        Renderer[] drawn = Array.Empty<Renderer>();
        Dictionary<string, AnimationClip> clips = new Dictionary<string, AnimationClip>();
        Transform[] bones = Array.Empty<Transform>();
        Quaternion[] rest = Array.Empty<Quaternion>();
        Transform[] headChain = Array.Empty<Transform>(), tailChain = Array.Empty<Transform>(), lookChain = Array.Empty<Transform>(), legsBack = Array.Empty<Transform>();

        PlayableGraph graph;
        AnimationMixerPlayable mixer;
        readonly AnimationClipPlayable[] players = new AnimationClipPlayable[Inputs.Length];

        // the crossfade: what plays now (-1 none), switched at (clock) over `fade` from the weights every input had then.
        // 12-22, 5th pass: from all of them, not from one: a hunt given up 0.08 s in went loop -> swim -> loop inside the
        // first fade, and the loop clip's 72 % left was dropped in one frame (2,988 deg/s on tail_08, runs 13 - 15).
        int curIn = -1;
        readonly float[] weights = new float[Inputs.Length], from = new float[Inputs.Length];
        double switchedAt, lastT = double.NaN;
        float fade, beat, bend, beats, wave, turning, nose, highWas = float.NaN;
        // the turn it has been in, a sample every BendStep m it swims (as a share of TurnFull), the newest at bendAt, bendNext of
        // a step ago. (12-25, third look, Play online 2: tail_08 2,087 deg/s as it rears) by how far it has swum, not by how
        // long ago: its speed is anything as it rears, and the tail read another moment of the turn each frame; and the samples
        // were read bendNext the wrong way on, so its tail shivered through every turn. A tail bends where its body bent: by the way
        // it has come. BendLate: it goes on at this speed at least, or a turn on the spot would never leave it.
        const float BendStep = .025f;
        readonly float[] bendWas = new float[96];
        int bendAt;
        float bendNext, bendSlow, pace;
        bool slid;
        Transform rootBone;
        Transform[] waveChain = Array.Empty<Transform>(), legs = Array.Empty<Transform>();
        bool poised;
        // 12-22, 4th pass (run14: 3,194 deg/s on tail_08 as one gave up a runner): the hunt clip held on its Lock frame
        // (poised) and left before the Lock - given up, or planned again further off - fades out from that frame, not
        // its last one (the end of a bite's Recover)
        bool fromPoise;
        // 12-25: a bite at nothing goes over into the next rearing (or its lying in wait) before its clip's end: the clip that
        // fades out runs on from where it was then (outH s in, at outAt), as deep as it was
        double outAt = double.NaN;
        float outH, outDeep, pathWas = -1f, deepWas, lie, look;
        BridgeCrocodile.Does was = BridgeCrocodile.Does.Idle;

        public int Clips => clips.Count;
        public bool Live { get; private set; }
        public int Hunts { get; private set; }
        public float Refaced { get; private set; }    // how far its spine turned it from the shoulders' guess (degrees)
        public float Swing { get; private set; }      // the most any bone has turned from its rest (degrees)
        public string SwingBone { get; private set; }
        public string Now => curIn >= 0 ? Inputs[curIn] : "-";
        public int OnPath { get; private set; }       // frames posed on the test's path
        public float Reared { get; private set; }     // the highest the root rose over the water on the path, but for what it leapt after someone in the air (m)
        public float Leapt { get; private set; }      // the most of that (BridgeCrocodile.Rise)
        public float Bent { get; private set; }       // the most its turn bent it (degrees, the whole C)
        // for a check's pictures: how far into the hunt test it is (s, -1 off its path), and the model's pivot
        public float HuntAge => croc != null ? croc.PathTime(croc.Clock) : -1f;
        public Transform Pivot => pivot;
        public int Index => croc != null ? croc.Index : 0;
        public BridgeCrocodile Device => croc;
        public readonly SortedSet<string> Played = new SortedSet<string>(StringComparer.Ordinal);

        public void Configure(BridgeCrocodile c, Transform m, AnimationClip[] all)
        {
            croc = c;
            model = m;
            pivot = m.parent;
            Refaced = MenagerieFace.Along(pivot, m, Vector3.forward);
            facing = pivot.localRotation;
            clips = RoyalMenagerieDressing.ClipsNamed(all, "AN_Crocodile_");
            drawn = m.GetComponentsInChildren<Renderer>(true);
            var restOf = MenagerieRest.Local(MenagerieRest.Full(m));
            bones = new Transform[restOf.Count];
            rest = new Quaternion[restOf.Count];
            int at = 0;
            foreach (var kv in restOf) { bones[at] = kv.Key; rest[at] = kv.Value; at++; }
            headChain = Chain(HeadChain);
            tailChain = Chain(TailChain);
            lookChain = Chain(LookChain);
            legsBack = Chain(LegsBack);
            waveChain = Chain(WaveChain);
            legs = Chain(new[] { "thigh_l", "thigh_r", "upperarm_l", "upperarm_r" });
            rootBone = Array.Find(bones, x => x != null && x.name == "root");
        }

        Transform[] Chain(string[] names)
        {
            var found = new List<Transform>();
            foreach (var n in names)
            {
                var b = Array.Find(bones, x => x != null && x.name == n);
                if (b != null) found.Add(b);
            }
            return found.ToArray();
        }

        void OnDestroy()
        {
            if (graph.IsValid()) graph.Destroy();
        }

        void LateUpdate()
        {
            if (croc == null || model == null || clips.Count < Inputs.Length) return;
            // the device's interpolated pose is one physics step behind the clock: the model keeps to that time
            double t = croc.Clock - Time.fixedDeltaTime;
            float dt = double.IsNaN(lastT) ? 0f : Mathf.Clamp((float)(t - lastT), 0f, .25f);
            lastT = t;
            var does = croc.Doing;
            float h = croc.PathTime(t);
            // the pivot: on the device - or, on the test's path, where the path puts it at this very clock time
            if (Place(t, out var p))
            {
                OnPath++;
                Reared = Mathf.Max(Reared, p.y - T.PoolWater - croc.RiseNow(t));
                Leapt = Mathf.Max(Leapt, croc.RiseNow(t));
            }
            else
            {
                pivot.localPosition = Vector3.zero;
                pivot.localRotation = facing;
            }
            // (12-25, second pass: back in the water after a bite at nothing, turning away: it swims already)
            slid = h >= T.CrocAgainH && croc.Judged && !croc.Caught;
            Beat(does, t, dt);
            if (does == BridgeCrocodile.Does.Track && was != BridgeCrocodile.Does.Track || was == BridgeCrocodile.Does.Recover && (does == BridgeCrocodile.Does.Wait || does == BridgeCrocodile.Does.Lock)) Hunts++;
            if (Measure && croc.Judged && !judgedWas) Bites++;
            judgedWas = croc.Judged;
            bool offPost = was == BridgeCrocodile.Does.Wait;
            was = does;
            float bent = bend, went = Mathf.Max(BendLate, Mathf.Abs(croc.Speed)) * dt / BendStep, first = 1f - bendNext;
            bend += (Mathf.Clamp(croc.TurnRate / TurnFull, -1.3f, 1.3f) - bend) * (dt > 0f ? 1f - Mathf.Exp(-dt / BendLag) : 0f);
            bendSlow += (bend - bendSlow) * (1f - Mathf.Exp(-dt / .1f));
            pace += (Mathf.Abs(croc.Speed) - pace) * (1f - Mathf.Exp(-dt / .15f));
            for (bendNext += went; bendNext >= 1f; bendNext -= 1f, first += 1f) bendWas[bendAt = (bendAt + 1) % bendWas.Length] = Mathf.Lerp(bent, bend, first / went);
            // how much of the swim's life it has now: all of it swimming, half gliding in to its post or turning away after a bite at
            // nothing, none on the rest of the test's path (or lying there: Lie)
            bool swims = h < 0f && (does != BridgeCrocodile.Does.Wait || croc.Backing);
            wave = Mathf.MoveTowards(wave, slid ? .6f : !swims ? 0f : poised && does == BridgeCrocodile.Does.Track ? .55f : 1f, dt / (swims || slid ? WaveOn : WaveOff));
            turning = Mathf.MoveTowards(turning, slid || swims && does != BridgeCrocodile.Does.Idle ? 1f : 0f, dt / (swims || slid ? WaveOn : WaveOff));
            float high = pivot.position.y, climbs = dt > 1e-4f && !float.IsNaN(highWas) ? (high - highWas) / dt : 0f;
            highWas = high;
            nose += ((swims ? Mathf.Clamp(Mathf.Atan2(climbs, Mathf.Max(.8f, Mathf.Abs(croc.Speed))) * Mathf.Rad2Deg * (croc.Backing ? -.5f : .9f), -NoseMost, NoseMost) : 0f) - nose) * (1f - Mathf.Exp(-dt / .14f));

            bool seen = PoseUnseen;
            if (!seen) foreach (var r in drawn) if (r != null && r.isVisible) { seen = true; break; }
            if (!seen || !graph.IsValid() && !Build()) return;

            bool lying = does == BridgeCrocodile.Does.Wait && !croc.Backing;   // (backing off its post it swims already)
            float ease = lying ? LieOn : LieOff;
            lie = Mathf.MoveTowards(lie, lying ? 1f : 0f, dt / ease);
            look += (croc.Eyes - look) * (1f - Mathf.Exp(-dt / .12f));
            if (lying) poised = true;
            else if (does != BridgeCrocodile.Does.Track) poised = false;
            else if (croc.Left < Poise) poised = true;
            else if (croc.Left > Unpoise) poised = false;
            if (h >= 0f) fromPoise = false;
            else if (poised) fromPoise = true;
            int want = h >= 0f || poised ? Hunt() : does == BridgeCrocodile.Does.Idle ? (croc.Index < 2 ? LoopIn : LoopOut) : SwimAt;
            if (want != curIn)
            {
                // the hunt and the miss are one up to the bite: the miss takes over where it is
                // (12-25: not one judged again later - BridgeCrocodile.SeeAgain - that crossfades)
                bool same = curIn >= FirstHunt && want == curIn + 2 && curIn < FirstHunt + 2 && h < T.CrocBiteH + .12f;
                if (same)
                {
                    // its share and whatever still fades under it go on
                    from[want] += from[curIn];
                    from[curIn] = 0f;
                }
                else
                {
                    fade = curIn < 0 ? 0f : want >= FirstHunt ? (curIn >= FirstHunt ? Again : IntoHunt) : want == SwimAt ? (offPost ? OffPost : curIn >= FirstHunt ? Else : OffLoop) : OntoLoop;
                    // (the pose it leaves: as far into its clip as its last frame had it)
                    outAt = curIn >= FirstHunt && want >= FirstHunt && pathWas >= 0f ? t - dt : double.NaN;
                    outH = pathWas;
                    outDeep = deepWas;
                    Array.Copy(weights, from, from.Length);
                    switchedAt = t;
                }
                curIn = want;
            }
            pathWas = h;
            deepWas = croc.Deep;
            if (Measure) BiteHead(t, h);   // (poses it at the bite; this frame's own pose follows)
            Pose(t, h);
            Played.Add(Inputs[curIn]);
            if (curIn >= FirstHunt && T.CrocClip(croc.Deep) > 0f) Played.Add(Inputs[curIn + DeepOf]);
            Live = true;
            if (Measure) Gauge(t, dt, does, h);
            if (PoseUnseen)
                for (int i = 0; i < bones.Length; i++)
                {
                    float d = Quaternion.Angle(rest[i], bones[i].localRotation);
                    if (d > Swing) { Swing = d; SwingBone = bones[i].name; }
                }
        }

        // The pivot where the test's path has it at clock t; false (untouched) off the path.
        bool Place(double t, out Vector3 p)
        {
            if (!croc.PathPose(t, out p, out float yaw)) return false;
            var parent = croc.transform.parent;
            pivot.SetPositionAndRotation(parent.TransformPoint(p), parent.rotation * Quaternion.Euler(0f, yaw, 0f) * facing);
            return true;
        }

        // The bones at clock t, h s into the hunt test (-1 off its path): every input at its share and its time, and the C of
        // its turn, as much as the straight swim plays.
        void Pose(double t, float h)
        {
            float a = fade > 0f ? Mathf.Clamp01((float)(t - switchedAt) / fade) : 1f;
            for (int i = 0; i < weights.Length; i++)
            {
                weights[i] = (1f - a) * from[i] + (i == curIn ? a : 0f);
                mixer.SetInputWeight(i, 0f);
            }
            for (int i = 0; i < FirstHunt + DeepOf; i++)
                if (weights[i] > 0f) Weigh(i, weights[i], t, h);
            graph.Evaluate(0f);
            Bend(turning);
            Wave(t);
            Lie(t);
        }

        // Its small life as it lies in wait (LieOn ..), over the still frame.
        void Lie(double t)
        {
            float k = T.Ease(lie);
            if (k <= 1e-3f) return;
            Vector3 up = pivot.up, across = pivot.rotation * Quaternion.Inverse(facing) * Vector3.right;
            float swell = .65f + .35f * Turn(t, LieSwell, .3f), at = Phase(t, LieBeat);
            for (int i = 0; i < tailChain.Length; i++)
                tailChain[i].rotation = Quaternion.AngleAxis(k * swell * LieTail * (.35f + .65f * i / (tailChain.Length - 1f)) * Mathf.Sin(at - LieTailLag * i), up) * tailChain[i].rotation;
            for (int i = 0; i < legsBack.Length; i++)
                legsBack[i].rotation = Quaternion.AngleAxis(k * LieLegs * Mathf.Sin(at + Mathf.PI * i), across) * legsBack[i].rotation;
            float turn = k * look * LieLook / Mathf.Max(1, lookChain.Length), lift = k * LieBreath * Turn(t, LieBreathT, 0f);
            foreach (var b in lookChain) b.rotation = Quaternion.AngleAxis(turn, up) * Quaternion.AngleAxis(lift, across) * b.rotation;
        }

        // -1 .. 1 every `every` s at clock t, each crocodile's another; the angle itself (wound in double and then float: PITFALLS 158)
        float Turn(double t, double every, float from) => Mathf.Sin(Phase(t, every) + from * 2f * Mathf.PI);
        float Phase(double t, double every) => 2f * Mathf.PI * ((float)(T.Mod(t, every) / every) + croc.Index * .27f);

        int Hunt() => FirstHunt + (croc.Judged && !croc.Caught ? 2 : 0) + (croc.HuntRight ? 0 : 1);

        // An input at weight w, at its time now: a hunt clip shared with its deep twin by how deep the bite is.
        void Weigh(int input, float w, double t, float h)
        {
            if (input >= FirstHunt && input < FirstHunt + DeepOf)
            {
                float d = T.CrocClip(Left(input) ? outDeep : croc.Deep);
                mixer.SetInputWeight(input, w * (1f - d));
                mixer.SetInputWeight(input + DeepOf, w * d);
                players[input].SetTime(TimeOf(input, t, h));
                players[input + DeepOf].SetTime(TimeOf(input + DeepOf, t, h));
                return;
            }
            mixer.SetInputWeight(input, w);
            players[input].SetTime(TimeOf(input, t, h));
        }

        // The straight swim's tail beat (0 .. 1) off the loop: run on by its speed, drawn onto the loop's on the way home;
        // the loop's own as a Track begins, 0 where a hunt clip ends (its last frame is the swim's first). On the loop it
        // beats on with the loop while the swim still fades out (12-22, 5th pass: it stood still there, and jumped onto
        // the loop's beat when a hunt began inside that fade), and is the loop's own once it is gone.
        void Beat(BridgeCrocodile.Does does, double t, float dt)
        {
            bool fading = weights[SwimAt] > 0f;
            float loops = LoopBeats[croc.Index] / T.CrocLoopLength(croc.Index) * T.CrocV;
            if (does == BridgeCrocodile.Does.Track && was == BridgeCrocodile.Does.Idle && !fading) { beat = LoopBeat(t); beats = loops; }
            if ((does == BridgeCrocodile.Does.Return || does == BridgeCrocodile.Does.Track) && was == BridgeCrocodile.Does.Recover && wave <= 0f || slid && wave <= 0f) { beat = 0f; beats = BeatMin; }
            bool idle = does == BridgeCrocodile.Does.Idle;
            if (idle && !fading) { beat = LoopBeat(t); beats = loops; }
            if (does != BridgeCrocodile.Does.Track && does != BridgeCrocodile.Does.Return && !(idle && fading) && !croc.Backing && !slid)
            {
                // (rearing: its last tail beat dies down with its wave, it does not stop dead)
                if (idle) return;
                beats *= Mathf.Exp(-dt / .14f);
                if (wave > 0f) beat = Mathf.Repeat(beat + beats * dt, 1f);
                return;
            }
            // (12-25, second pass: backing off its post its wave runs up its tail, not down it: it pushed itself forward going back;
            // and a beat quickens and slows, it does not switch)
            // (turning on the spot is its tail's work too)
            float hz = Mathf.Clamp(Mathf.Max(Mathf.Abs(croc.Speed) / Stride, Mathf.Abs(croc.TurnRate) / 150f), BeatMin, BeatMax);
            if (croc.Backing) hz = -Mathf.Min(hz, .7f);
            beats += (hz - beats) * (1f - Mathf.Exp(-dt / .14f));
            float pull = does != BridgeCrocodile.Does.Track && !croc.Backing && !slid ? Mathf.Clamp(Mathf.DeltaAngle(beat * 360f, LoopBeat(t) * 360f) / 360f, -BeatPull, BeatPull) : 0f;
            beat = Mathf.Repeat(beat + (beats + pull) * dt, 1f);
        }

        // where the loop's clip is in its tail beat at clock t (its beats start with the loop)
        float LoopBeat(double t)
        {
            int k = croc.Index;
            float loop = T.CrocLoopLength(k), u = (float)T.Mod(t * T.CrocV + (k < 2 ? 0.0 : loop * .5), loop);
            return Mathf.Repeat(LoopBeats[k] * u / loop, 1f);
        }

        // the C: the head's chain into the turn, the tail's after it (about the body's up), each bone as it was turning when the
        // body before it was there
        void Bend(float k)
        {
            if (k < 1e-3f) return;
            Vector3 up = pivot.up;
            float now = bend, whole = 0f;
            // (its head a little ahead of its body: by how fast the turn grows)
            float ahead = Mathf.Clamp(now + (now - bendSlow) * .8f, -1.4f, 1.4f);
            for (int i = 0; i < headChain.Length; i++) Twist(headChain[i], HeadBend * k * Mathf.Lerp(now, ahead, (i + 1f) / headChain.Length), up, ref whole);
            for (int i = 0; i < tailChain.Length; i++) Twist(tailChain[i], -TailBend * k * Turned(TailStarts + TailApart * i), up, ref whole);
            if (rootBone != null) rootBone.rotation = Quaternion.AngleAxis(-Lean * k * now, Ahead) * rootBone.rotation;
            Bent = Mathf.Max(Bent, whole);
        }

        static void Twist(Transform b, float by, Vector3 up, ref float whole)
        {
            b.rotation = Quaternion.AngleAxis(by, up) * b.rotation;
            whole += Mathf.Abs(by);
        }

        // how it was turning `back` m before (a share of TurnFull)
        float Turned(float back)
        {
            float at = Mathf.Clamp(back / BendStep + 1f - bendNext, 0f, bendWas.Length - 2f);
            int i = (int)at, n = bendWas.Length;
            return Mathf.Lerp(bendWas[(bendAt - i + n) % n], bendWas[(bendAt - i - 1 + n) % n], at - i);
        }

        Vector3 Ahead => pivot.rotation * Quaternion.Inverse(facing) * Vector3.forward;

        // The swim's life over its clips (WaveMore ..): by its beat, whichever clip plays.
        void Wave(double t)
        {
            float k = T.Ease(wave);
            if (rootBone != null && Mathf.Abs(nose) > .05f) rootBone.rotation = Quaternion.AngleAxis(-nose, Quaternion.AngleAxis(90f, pivot.up) * Ahead) * rootBone.rotation;
            if (k <= 1e-3f) return;
            Vector3 up = pivot.up, ahead = Ahead, across = Quaternion.AngleAxis(90f, up) * ahead;
            float hard = k * Mathf.Lerp(.85f, 1.3f, (pace - T.CrocV * .8f) / 2.5f) * (1f + .22f * Turn(t, WaveSwell, .1f));
            float at = beat * 2f * Mathf.PI;
            if (rootBone != null) rootBone.rotation = Quaternion.AngleAxis(k * WaveRoll * Mathf.Sin(at + 1.1f), ahead) * rootBone.rotation;
            for (int i = 0; i < waveChain.Length; i++) waveChain[i].rotation = Quaternion.AngleAxis(-hard * WaveMore[i] * Mathf.Sin(at + WavePhase[i] * Mathf.Deg2Rad), up) * waveChain[i].rotation;
            for (int i = 0; i < legs.Length; i++) legs[i].rotation = Quaternion.AngleAxis(k * (croc.Backing ? 2.2f : 1f) * (i < 2 ? WaveLegs : .5f * WaveLegs) * Mathf.Sin(at + Mathf.PI * (i % 2) + .8f * (i / 2)), across) * legs[i].rotation;
        }

        // a clip's time now: the swim at its beat, a loop at its place on the loop, a hunt at the path's time (the Lock's
        // first frame gliding in, its end once off the path)
        double TimeOf(int input, double t, float h)
        {
            float length = players[input].GetAnimationClip().length;
            if (input == SwimAt) return beat * length;
            if (input >= FirstHunt && Left(input)) return Mathf.Min(outH + (float)(t - outAt), length);
            if (input >= FirstHunt) return h >= 0f ? Mathf.Min(h, length) : poised || fromPoise ? T.CrocLockH : length;
            // RoyalMenagerieTimes.Croc's u, wound in double and then float (PITFALLS 158), over its loop
            int k = croc.Index;
            float loop = T.CrocLoopLength(k);
            float u = (float)T.Mod(t * T.CrocV + (k < 2 ? 0.0 : loop * .5), loop);
            return Math.Min(u / loop * length, length);
        }

        // A hunt clip fading out under the next hunt's.
        bool Left(int input) => !double.IsNaN(outAt) && input >= FirstHunt && curIn >= FirstHunt && (input < FirstHunt + DeepOf ? input : input - DeepOf) != curIn;

        bool Build()
        {
            for (int i = 0; i < Inputs.Length; i++) if (!clips.ContainsKey(Inputs[i])) return false;
            var animator = model.GetComponent<Animator>();
            if (animator == null) animator = model.gameObject.AddComponent<Animator>();
            animator.runtimeAnimatorController = null;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.enabled = true;
            graph = PlayableGraph.Create("RM crocodile " + croc.Index);
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            var output = AnimationPlayableOutput.Create(graph, "crocodile", animator);
            mixer = AnimationMixerPlayable.Create(graph, Inputs.Length);
            for (int i = 0; i < Inputs.Length; i++)
            {
                players[i] = AnimationClipPlayable.Create(graph, clips[Inputs[i]]);
                players[i].SetApplyFootIK(false);
                graph.Connect(players[i], 0, mixer, i);
                mixer.SetInputWeight(i, 0f);
            }
            output.SetSourcePlayable(mixer);
            graph.Play();
            return true;
        }

        // ------------------------------------------------------------------ a check's measures (Measure only)
        // Frame to frame on the device's clock: how fast every bone moves (m/s) and turns (deg/s), how fast the root does
        // and how hard it speeds up or slows (m/s2), and how fast its shoulders slide sideways while it swims (m/s).
        // Frames under MeasureMin or over MeasureMax apart are skipped (a long batch frame is no motion), and so are the first
        // MeasureFrom s it is there: until physics has stepped it, it stands where it woke, and is then at its loop's speed
        // (12-22: 137 m/s2 at 0.03 s in a run of steady 1/60 s frames; the others began with a frame too long to count).
        const float MeasureMin = .004f, MeasureMax = .1f, MeasureFrom = .1f;
        double gaugeFrom = double.NaN;
        Vector3[] boneWas = Array.Empty<Vector3>();
        Quaternion[] boneTurnWas = Array.Empty<Quaternion>();
        Vector3 rootWas, rootVel;
        Quaternion rootTurnWas;
        bool measured, rootVelKnown;
        float rootDt;                                // how long the frame rootVel was measured over was (s)
        BridgeCrocodile.Does gaugeNow, gaugeBefore;   // the stage it is in and the one before (a slide's moment)
        public float BoneFastest { get; private set; }
        public string BoneFastestAt { get; private set; } = "-";
        public float BoneTurnFastest { get; private set; }
        public string BoneTurnFastestAt { get; private set; } = "-";
        public float RootFastest { get; private set; }
        public string RootFastestAt { get; private set; } = "-";
        public float RootHardest { get; private set; }
        public string RootHardestAt { get; private set; } = "-";
        public float RootTurnFastest { get; private set; }
        public string RootTurnFastestAt { get; private set; } = "-";
        public float Slip { get; private set; }
        public string SlipAt { get; private set; } = "-";
        public int Measured { get; private set; }

        // (12-22, third pass: the ring is where the jaws shut) the head bone against the hunt test's at the bite
        // (T.CrocBiteHead / CrocBiteSnout, blended by how deep the bite is): its base's distance, and how far its line turned
        // (the bone's local axis nearest the test's). (12-22, the user: "고치기", "바꾸기") in the pose worked out for the bite's own
        // moment, however far apart the frames round it are: put back between those two by a straight line it cut the
        // corner the jaws turn at - by up to 0.13 m over a 0.1 s frame (Play online, a picture just before the bite: 0.111 m).
        // Bites: how often the device's jaws shut while measured; BitesPosed: how many of them were measured.
        public int Bites { get; private set; }
        public int BitesPosed { get; private set; }
        public float BiteHeadOff { get; private set; }
        public float BiteHeadTurn { get; private set; }
        // how high over the planks its head bone was as the jaws shut, the least of its bites (-1: once not over them)
        public float HeadOver { get; private set; } = float.PositiveInfinity;
        public string BiteHeadAt { get; private set; } = "-";
        bool judgedWas;
        Transform headBone;
        float headWasH = -1f;
        static readonly Vector3[] Axes = { Vector3.up, Vector3.down, Vector3.right, Vector3.left, Vector3.forward, Vector3.back };
        static readonly string[] AxisNames = { "up", "down", "right", "left", "forward", "back" };

        void BiteHead(double t, float h)
        {
            if (headBone == null) headBone = Array.Find(bones, x => x != null && x.name == "head");
            if (headBone == null) return;
            const float at = 38f / 30f;   // the dump's frame for the bite (T.CrocBiteH 1.27)
            bool shut = headWasH >= 0f && headWasH < at && h >= at;
            headWasH = h;
            double tAt = t - (h - at);
            if (!shut || !Place(tAt, out _)) return;
            Pose(tAt, at);
            float d = T.CrocClip(croc.Deep);
            var parent = croc.transform.parent;
            Vector3 baseAt = parent.TransformPoint(croc.TestPoint(tAt, Vector3.Lerp(T.CrocBiteHead[0], T.CrocBiteHead[1], d)));
            Vector3 snoutAt = parent.TransformPoint(croc.TestPoint(tAt, Vector3.Lerp(T.CrocBiteSnout[0], T.CrocBiteSnout[1], d)));
            float off = (headBone.position - baseAt).magnitude, turn = 180f;
            string axis = "-";
            for (int i = 0; i < Axes.Length; i++)
            {
                float a = Vector3.Angle(headBone.rotation * Axes[i], snoutAt - baseAt);
                if (a < turn) { turn = a; axis = AxisNames[i]; }
            }
            BitesPosed++;
            Vector3 headAt = parent.InverseTransformPoint(headBone.position);
            HeadOver = Mathf.Min(HeadOver, Mathf.Abs(T.BridgeLocal(headAt).y) < T.BridgeW * .5f ? headAt.y - T.L2 : -1f);
            BiteHeadTurn = Mathf.Max(BiteHeadTurn, turn);
            if (off >= BiteHeadOff)
            {
                BiteHeadOff = off;
                BiteHeadAt = croc.Deep.ToString("0.00") + " m in" + ", " + (croc.HuntRight ? "R" : "L") + ", clock " + tAt.ToString("0.00") + ", its " + axis + " " + turn.ToString("0.0") + " deg off the snout's line";
            }
            Place(t, out _);
        }

        void Gauge(double t, float dt, BridgeCrocodile.Does does, float h)
        {
            if (boneWas.Length != bones.Length)
            {
                boneWas = new Vector3[bones.Length];
                boneTurnWas = new Quaternion[bones.Length];
            }
            Vector3 root = pivot.position;
            Quaternion turn = pivot.rotation * Quaternion.Inverse(facing);
            if (does != gaugeNow) { gaugeBefore = gaugeNow; gaugeNow = does; }
            string where = does + (h >= 0f ? " " + h.ToString("0.00") + " s in" : "") + " at " + t.ToString("0.00");
            if (double.IsNaN(gaugeFrom)) gaugeFrom = t + MeasureFrom;
            if (measured && t > gaugeFrom && dt >= MeasureMin && dt <= MeasureMax)
            {
                Measured++;
                for (int i = 0; i < bones.Length; i++)
                {
                    float v = (bones[i].position - boneWas[i]).magnitude / dt, w = Quaternion.Angle(boneTurnWas[i], bones[i].rotation) / dt;
                    if (v > BoneFastest) { BoneFastest = v; BoneFastestAt = bones[i].name + ", " + where; }
                    if (w > BoneTurnFastest) { BoneTurnFastest = w; BoneTurnFastestAt = bones[i].name + ", " + where; }
                }
                Vector3 vel = (root - rootWas) / dt;
                if (vel.magnitude > RootFastest) { RootFastest = vel.magnitude; RootFastestAt = where; }
                // (12-22, 5th pass) over the time between the two speeds, the middles of their two frames: over this frame
                // alone uneven frames blew it up - 86 m/s2 read as 132 with frames 5 .. 12 ms apart
                float hard = rootVelKnown ? (vel - rootVel).magnitude / ((dt + rootDt) * .5f) : 0f;
                if (hard > RootHardest) { RootHardest = hard; RootHardestAt = where; }
                float spin = Quaternion.Angle(rootTurnWas, turn) / dt;
                if (spin > RootTurnFastest) { RootTurnFastest = spin; RootTurnFastestAt = where; }
                if (does == BridgeCrocodile.Does.Track || does == BridgeCrocodile.Does.Return)
                {
                    // its shoulders' sideways speed: the root's plus the turn's at the shoulders, across the way it faces
                    Vector3 fwd = turn * Vector3.forward, across = Vector3.Cross(Vector3.up, fwd).normalized;
                    Vector3 shoulderWas = rootWas + rootTurnWas * Vector3.forward * T.CrocShoulder, shoulder = root + fwd * T.CrocShoulder;
                    float slide = Mathf.Abs(Vector3.Dot((shoulder - shoulderWas) / dt, across));
                    if (slide > Slip)
                    {
                        Slip = slide;
                        SlipAt = where + ", " + (t - croc.Since).ToString("0.000") + " s into it after " + gaugeBefore + ", its root turning " + spin.ToString("0")
                                 + " deg/s, joined its loop " + (t - croc.MergedAt).ToString("0.00") + " s before (over " + croc.MergeFor.ToString("0.00") + " s)";
                    }
                }
                rootVel = vel;
                rootDt = dt;
                rootVelKnown = true;
            }
            else rootVelKnown = false;
            for (int i = 0; i < bones.Length; i++)
            {
                boneWas[i] = bones[i].position;
                boneTurnWas[i] = bones[i].rotation;
            }
            rootWas = root;
            rootTurnWas = turn;
            measured = true;
        }
    }
}
