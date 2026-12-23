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

    // A tiger on its meat line (R1121), sampled from its clips, never played: the gallop (12-22: baked by the tiger's rigging
    // session from its Blender test - ArtSource/PawnRush/RoyalMenagerieModels/animals/tiger/NOTES.md 'Unity 클립') and,
    // since the user's decision 4 of 12-22, a clip for each of its other stages (NOTES.md '둑 위 클립', '사용자 피드백 반영
    // (12-22)'): the wiggle on the top, the catch at the rail (slowing onto the meat, a bite, down flat), eating there,
    // getting up and turning round with the meat in its mouth, the catch on the top, eating there and turning round. The clips are in place: MeatLineTiger carries the body along its line, turns and pitches it. The gallop's
    // phase is the distance run (one 4.38 m stride a clip), so the paws never slide whatever the speed; on the bank's slope
    // the downhill gallop is blended in by the line's pitch; each run's lead leg is the test's or its mirror by a hash of
    // (tiger, k, run), the same on every PC. Every other clip is sampled at the time into its stage on the device's clock
    // (double, wound into the cycle, then float: PITFALLS 158), so it is the same on every PC and its end meets the next
    // clip's start; the gallop takes over from the wiggle over its first 0.45 m and hands over to and from the others over
    // 0.1 s, its paws following the ground all the while (its distance runs on through a catch's slide). The mover lowers the body's middle as it lies (MeatLineTiger.Middle, 0.45 m lying flat): the model is lifted back by as
    // much, so the clips' ground is the ground. While it has the meat, a copy of its lump lies under its paws or hangs in
    // its mouth (PlaceMeat).
    [DefaultExecutionOrder(1090)]
    public sealed class TigerMotion : MonoBehaviour
    {
        const int TigerId = 2;                          // the hash's animal (tiger/NOTES.md 'Unity 클립')
        const float Stride = 4.38f, BankDeg = 22.74f, FadeIn = .45f, Blend = .1f, LieDrop = .45f;
        const int Wiggle = 4, Catch = 5, EatRail = 6, TurnRail = 7, CatchTop = 8, EatTop = 9;
        static readonly string[] Inputs = { "AN_Tiger_Run", "AN_Tiger_RunDown", "AN_Tiger_Run_M", "AN_Tiger_RunDown_M",
                                            "AN_Tiger_Wiggle", "AN_Tiger_Catch", "AN_Tiger_EatRail", "AN_Tiger_TurnRail",
                                            "AN_Tiger_CatchTop", "AN_Tiger_EatTop" };
        // its mouth in the clips' frame (Blender: x its left, -y ahead, z up; m): the middle of the head's and the jaw's tips
        // at rest
        static readonly Vector3 Mouth = new Vector3(0f, -1.687f, 1.2275f);
        const float TurnMixLift = .16f;
        // the meat handed over without a jump (12-22): the clips' bites at the rail and on the top (rm_anim_tiger_bank.py
        // catch, catch_top: the jaw shut on it), pulled out of its mouth by the winch over the run up's first Handback, let
        // fall where the lump shows again over the top's last TopLetGo (12-23: 0.15 s each before - it was gone in a blink)
        const float CatchBite = .3f, TopBite = .27f, Handback = .3f, TopLetGo = .26f;

        public static bool PoseUnseen;   // a check poses it whether or not a camera sees it

        MeatLineTiger tiger;
        Transform model, pivot, jaw;
        Vector3 pivotAt;
        Renderer[] drawn = Array.Empty<Renderer>();
        Dictionary<string, AnimationClip> clips = new Dictionary<string, AnimationClip>();
        Transform[] bones = Array.Empty<Transform>();
        Quaternion[] restTurn = Array.Empty<Quaternion>();
        // the clips' frame in the pivot's (from the bind poses): their origin on the ground, their left, ahead and up
        Vector3 clipAt, clipLeft, clipAhead, clipUp = Vector3.up;
        float clipScale = 1f;
        Vector3 mouthInJaw;
        Transform meatCopy, copyStand, realStand;
        Quaternion realSeenTurn = Quaternion.identity;
        RoyalMenagerieDressing.MeatLineRope rope;
        bool realSeen;
        readonly List<Renderer> realHidden = new List<Renderer>();

        PlayableGraph graph;
        AnimationMixerPlayable mixer;
        readonly AnimationClipPlayable[] playables = new AnimationClipPlayable[Inputs.Length];

        public int Clips => clips.Count;
        public int ClipsWanted => Inputs.Length;
        public bool Live { get; private set; }
        // a check's (12-23): its bones, each at rest in the pivot's frame, and the meat as it is seen (its copy, or the line's lump)
        public IReadOnlyList<Transform> Bones => bones;
        public Matrix4x4 RestOf(int bone) => restInPivot[bone];
        public Transform Pivot => pivot;
        public bool MeatHeld => meatCopy != null && meatCopy.gameObject.activeInHierarchy;
        public Transform MeatSeen => MeatHeld ? (copyStand != null ? copyStand : meatCopy)
                                   : tiger != null && tiger.Meat != null && tiger.Meat.gameObject.activeInHierarchy ? (realStand != null ? realStand : tiger.Meat) : null;
        Matrix4x4[] restInPivot = Array.Empty<Matrix4x4>();
        public float Swing { get; private set; }      // the most any bone has turned from its rest (degrees)
        public string SwingBone { get; private set; }
        public string Now { get; private set; } = "-";
        public float Phase { get; private set; }      // the stride's phase now (0..1)
        public float Refaced { get; private set; }    // how far its spine turned it from the shoulders' guess (degrees)
        public float ClipGround { get; private set; } = float.NaN;   // the clips' ground over the box's bottom at rest (m)
        public readonly SortedSet<string> Played = new SortedSet<string>(StringComparer.Ordinal);
        // a check's: the lowest point of the full mesh over the ground in each stage but the runs (m), and the meat's use
        public readonly SortedDictionary<string, float> Lowest = new SortedDictionary<string, float>(StringComparer.Ordinal);
        public readonly SortedDictionary<string, string> LowestWhere = new SortedDictionary<string, string>(StringComparer.Ordinal);
        public int MeatFrames { get; private set; }
        public T.TigerDoes Does { get; private set; }       // its stage now and the time into it (s), for a check's pictures
        public float StageAge { get; private set; }
        public float StageLeft { get; private set; }
        // a check's (12-22): the meat seen (the lump, or the copy while it eats) - its fastest move from one frame to the next
        // on the device clock (m/s; a jump shows as hundreds) and turn (deg/s), where; the copy's far edge from the winch's
        // stand on the top (m, + clear) and how often it caught the lump; the bones' and the body's fastest (m/s)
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
        Transform meatSeenWhat;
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
            pivotAt = pivot.localPosition;
            Refaced = MenagerieFace.Along(pivot, m, Vector3.forward);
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
                if (jaw != null && world.TryGetValue(jaw, out var jawRest))
                    mouthInJaw = jawRest.inverse.MultiplyPoint3x4(pivot.TransformPoint(InClip(Mouth)));
            }
            FindBones(world);
            full = skin;
        }

        static float Safe(float v) => Mathf.Abs(v) < 1e-6f ? 1f : v;

        // A point of the clips' frame (Blender m) in the pivot's.
        Vector3 InClip(Vector3 p) => clipAt + clipScale * (p.x * clipLeft - p.y * clipAhead + p.z * clipUp);

        void OnDestroy()
        {
            if (graph.IsValid()) graph.Destroy();
        }

        void LateUpdate()
        {
            if (tiger == null || model == null || clips.Count < Inputs.Length) return;
            bool seen = PoseUnseen;
            if (!seen) foreach (var shown in drawn) if (shown != null && shown.isVisible) { seen = true; break; }
            if (!seen) return;
            if (!graph.IsValid() && !Build()) return;
            double now = tiger.Clock;
            int k = tiger.Index;
            long turn = T.TigerTurn(k, now);
            var does = T.Tiger(k, now, out float r, out _, out float pitch, out float lie, out float lumpR, out _, out float u, out float length);
            Does = does;
            StageAge = u;
            StageLeft = length - u;
            Gallop(k, turn, does, r, pitch, u, out float run, out float d, out float down);
            // the other clip where the gallop is not all of it: the stage's own (the wiggle and eating at the rail sampled
            // over this turn's length: TigerBeat), the wiggle's end in the run down, the turn's end in the run up
            int other; float otherAt;
            float ClipLength(int i) => playables[i].GetAnimationClip().length;
            switch (does)
            {
                case T.TigerDoes.Wiggle: other = Wiggle; otherAt = u * ClipLength(Wiggle) / Safe(length); break;
                case T.TigerDoes.Down: other = Wiggle; otherAt = ClipLength(Wiggle); break;
                case T.TigerDoes.Catch: other = Catch; otherAt = u; break;
                case T.TigerDoes.EatRail: other = EatRail; otherAt = u * ClipLength(EatRail) / Safe(length); break;
                case T.TigerDoes.TurnRail: other = TurnRail; otherAt = TurnRailClip(u); break;
                case T.TigerDoes.Up: other = TurnRail; otherAt = ClipLength(TurnRail); break;
                case T.TigerDoes.CatchTop: other = CatchTop; otherAt = u; break;
                default: other = EatTop; otherAt = EatTopClip(u); break;
            }
            for (int i = 0; i < playables.Length; i++) mixer.SetInputWeight(i, 0f);
            string said = "";
            if (run > 0f)
            {
                bool mirror = MixHash(TigerId, k, (int)T.TigerRun(k, now, does), 1) < .5;
                Phase = (float)T.Mod(d / Stride, 1.0);   // the double clock is already wound into r (PITFALLS 158)
                if (does == T.TigerDoes.TurnRail || does == T.TigerDoes.Up || does == T.TigerDoes.CatchTop)
                {
                    GaitPlan(k, turn);
                    Phase = Mathf.Repeat(Strides(GaitDistance(k, turn, does, u, now)), 1f);
                }
                int a = mirror ? 2 : 0;
                mixer.SetInputWeight(a, run * (1f - down));
                mixer.SetInputWeight(a + 1, run * down);
                for (int i = 0; i < 4; i++) playables[i].SetTime(Phase * playables[i].GetAnimationClip().length);
                said = Inputs[down >= .5f ? a + 1 : a] + " at " + Phase.ToString("F2") + (down > 0f && down < 1f ? " (downhill " + down.ToString("F2") + ")" : "");
                if (run * (1f - down) > 0f) Played.Add(Inputs[a]);
                if (run * down > 0f) Played.Add(Inputs[a + 1]);
            }
            if (run < 1f)
            {
                playables[other].SetTime(Mathf.Clamp(otherAt, 0f, ClipLength(other)));
                mixer.SetInputWeight(other, 1f - run);
                said += (said.Length > 0 ? " + " : "") + Inputs[other] + " at " + otherAt.ToString("F2") + " s" + (run > 0f ? " (" + (1f - run).ToString("F2") + ")" : "");
                Played.Add(Inputs[other]);
            }
            graph.Evaluate(0f);
            Now = said + " [" + does + "]";
            // the mover lowers the middle by 0.45 m lying flat: lifted back, the clips' ground on the ground
            var host = tiger.transform;
            float frame = host.parent != null ? host.parent.lossyScale.y : 1f;
            // (and halfway from the gallop into a catch, the legs mixed between a stride and the brake fold through the
            // ground: lifted by up to 0.16 m for those few frames - the Play check measured 0.14 m under without it)
            bool catching = does == T.TigerDoes.Catch || does == T.TigerDoes.CatchTop;
            float mixLift = catching ? TurnMixLift * 4f * run * (1f - run) : 0f;
            float drawnLie = DrawnLie(k, now, lie);
            pivot.position = host.TransformPoint(pivotAt) + host.up * ((LieDrop * drawnLie + mixLift) * frame);
            Act(does, u, length, k, turn, now, lumpR, pitch, run);
            PlaceMeat(does, u, k, lumpR);
            if (PoseUnseen) { WatchMouth(); WatchTremble(does, u, now); WatchMeat(does, u, now); WatchBones(does, u, now); }
            Live = true;
            if (PoseUnseen)
            {
                for (int i = 0; i < bones.Length; i++)
                {
                    float a = Quaternion.Angle(restTurn[i], bones[i].localRotation);
                    if (a > Swing) { Swing = a; SwingBone = bones[i].name; }
                }
                if (does != T.TigerDoes.Down && does != T.TigerDoes.Up) MeasureLowest(does, drawnLie, frame);
            }
        }

        // The lie its mover's body is drawn at: a physics body, drawn between its last two steps (a step behind the clock).
        // Lifted back by the clock's own lie, each jump of the device's lie (0 to 0.6 onto the top, 0.6 to 0.25 into the
        // wiggle) popped the picture by up to 0.27 m for a step - the Play check saw the meat in its mouth jump with it.
        static float DrawnLie(int k, double now, float lie)
        {
            double dt = Time.fixedDeltaTime, late = Time.timeAsDouble - Time.fixedTimeAsDouble;
            if (!Application.isPlaying || dt <= 0.0 || late < 0.0 || late > dt * 1.5) return lie;
            double stepped = now - late;
            T.Tiger(k, stepped - dt, out _, out _, out _, out float was, out _);
            T.Tiger(k, stepped, out _, out _, out _, out float then, out _);
            return Mathf.Lerp(was, then, (float)(late / dt));
        }

        // How much it gallops (0..1), the ground distance run so far in this run along its strayed track (m: the stride's
        // phase, so the paws never slide at any speed) and the downhill gallop's share: in from the wiggle over its first
        // FadeIn metres, on through a catch's slide while it fades out over its first 0.1 s (Blend), in at the turn's last
        // 0.1 s at the run up's first stride (d = 0), and out over a catch on the top's first 0.1 s.
        static void Gallop(int k, long turn, T.TigerDoes does, float r, float pitch, float u, out float run, out float d, out float down)
        {
            run = 0f;
            d = 0f;
            down = 0f;
            switch (does)
            {
                case T.TigerDoes.Down:
                    d = T.TigerTrack(k, turn, false, r);
                    run = Mathf.Clamp01(d / FadeIn);
                    down = Mathf.Clamp01(pitch / BankDeg);
                    return;
                case T.TigerDoes.Catch:
                    d = T.TigerTrack(k, turn, false, T.TigStop + T.TigCatchSlide) + T.Slid(u, T.TigVCatch, T.TigCatchSlide);
                    run = 1f - T.Ease(u / Blend);
                    return;
                case T.TigerDoes.TurnRail:
                    run = T.Ease((u - (T.TigTurnRail - UpBlend)) / UpBlend);
                    return;
                case T.TigerDoes.Up:
                    d = T.TigerTrack(k, turn, true, r);
                    run = 1f;
                    return;
                case T.TigerDoes.CatchTop:
                    d = T.TigerTrack(k, turn, true, T.TigTop - T.TigCatchTopSlide) + T.Slid(u, T.TigVCatchTop, T.TigCatchTopSlide);
                    run = 1f - T.Ease(u / Blend);
                    return;
            }
        }

        // The clips' own time in the turn at the rail and in the meal on the top: the device turns it round more slowly than
        // they were made for (12-23: 0.95 and 0.75 s, not 0.6 and 0.5), its steps with it so they stay on the ground.
        const float ClipTurnFrom = .25f, ClipTurnFor = .6f, ClipTurnEnd = 1f, ClipTopTurn = .9f, ClipTopEnd = 1.4f;
        static float TurnRailClip(float u)
        {
            float to = T.TigTurnFrom + T.TigTurnFor;
            if (u < T.TigTurnFrom) return u * ClipTurnFrom / T.TigTurnFrom;
            if (u < to) return ClipTurnFrom + (u - T.TigTurnFrom) * ClipTurnFor / T.TigTurnFor;
            return ClipTurnFrom + ClipTurnFor + (u - to) * (ClipTurnEnd - ClipTurnFrom - ClipTurnFor) / (T.TigTurnRail - to);
        }
        static float EatTopClip(float u)
        {
            float from = T.TigEatTop - T.TigTopTurnFor;
            return u < from ? u * ClipTopTurn / from : ClipTopTurn + (u - from) * (ClipTopEnd - ClipTopTurn) / T.TigTopTurnFor;
        }

        static bool MeatShown(T.TigerDoes does, float u)
        {
            switch (does)
            {
                case T.TigerDoes.Catch: return u >= CatchBite - .02f;
                case T.TigerDoes.EatRail: case T.TigerDoes.TurnRail: case T.TigerDoes.CatchTop: case T.TigerDoes.EatTop: return true;
                case T.TigerDoes.Up: return u < Handback;
                default: return false;
            }
        }

        // The meat it eats, a copy of the line's lump (the lump is hidden while the copy has it), never jumping (12-22):
        //   at the rail: the lump stopped on its line, its bone toward the tiger - bitten where it lies as the tiger slows onto
        //     it, swung across under its paws and eaten there, carried round in its mouth, and pulled out of it onto the line
        //     by the winch as it runs up (the lump shows there and runs on ahead);
        //   on the top: the lump stopping there swings across between its paws, is bitten and eaten (clear of the winch's
        //     stand), picked up, carried round and let fall where the lump shows as the wiggle starts, turned as that will be.
        // Where it is: Act (12-23).
        void PlaceMeat(T.TigerDoes does, float u, int k, float lumpR)
        {
            var lump = tiger.Meat;
            if (lump == null || jaw == null) return;
            bool shown = acted && MeatShown(does, u);
            // the lump's stand's turn as last drawn: the copy takes over from that
            if (realStand == null)
            {
                var facing = lump.GetComponentInChildren<RoyalMenagerieDressing.MeatLumpFacing>(true);
                if (facing != null)
                {
                    realStand = facing.transform;
                    if (lump.parent != null) facing.Settle(lump.parent.TransformPoint(T.LineGround(k, T.HillR, .3f)));
                }
            }
            if (!shown && realStand != null && realHidden.Count == 0 && lump.gameObject.activeInHierarchy)
            {
                realSeenTurn = realStand.rotation;
                realSeen = true;
            }
            if (meatCopy == null)
            {
                if (!shown) { HideLump(false); return; }
                MakeCopy(k);              // before the lump is hidden: the copy takes its renderers as they draw
            }
            bool took = shown && !meatCopy.gameObject.activeSelf;
            HideLump(shown);
            if (meatCopy.gameObject.activeSelf != shown) meatCopy.gameObject.SetActive(shown);
            if (took && (does == T.TigerDoes.Catch || does == T.TigerDoes.CatchTop)) Catches++;
            if (rope == null && lump.parent != null)
            {
                var ropeAt = lump.parent.Find("RM meat rope " + k + " (model)");
                if (ropeAt != null) rope = ropeAt.GetComponent<RoyalMenagerieDressing.MeatLineRope>();
            }
            if (rope != null) rope.Holder = shown ? (copyStand != null ? copyStand : meatCopy) : null;   // the rope tied to what it holds
            if (!shown) return;
            MeatFrames++;
            meatCopy.SetPositionAndRotation(meatAt, copyStand != null ? meatTurn * Quaternion.Inverse(copyStand.localRotation) : meatTurn);
            if (PoseUnseen && does == T.TigerDoes.EatTop && u > .05f && u < .66f) MeasureWinch(k);
        }

        // ------------------------------------------------------------------ 12-23: over the clips
        // The user (12-23): "호랑이는 내려 올때 완벽한데 올라갈 때 아직도 부자연 스러운 부분이 좀 있음. 또한 고기를 물고 돌 때 아직 여전히
        // 부자연스러움 입도 덜덜 떨리고 고기를 무는 것 같이 않음". The clips stay as they are (the wiggle and the run down are theirs
        // alone); from the catch at the rail to the drop on the top this is laid over them, all of it a function of the
        // device's clock like the clips:
        //   its mouth: the clips' chewing swung the jaw 10 to 43 degrees and back ten times a second, and their turn snapped the
        //     head 94 degrees to the side in 0.1 s. Now it opens, shuts on the bone's lashing and holds it; the head leads the
        //     turn a little, hangs with the weight and pulls twice as it eats.
        //   the meat: it hung on the tip of the muzzle and turned with the body. Now the bone lies across between the teeth, the
        //     ham hanging on its right, and it goes where the head goes (it trails a little in the turn).
        //   its paws in the run up: planted on the ground where they come down and there until they lift (GaitPaw), its strides
        //     shorter off the mark, up the bank and onto the top (StridesRun); off with its hind paws where it stood.
        const float GripX = .42f, GripUp = .06f;                          // the lashing in the meat's own frame: along the bone, over its middle (m)
        static readonly Vector3 Grip = new Vector3(0f, -1.54f, 1.145f);   // ... and in the clips' frame at rest: across its canines, the jaw at GripJaw
        static readonly Vector3 Fang = new Vector3(0f, -1.635f, 1.108f), LowFang = new Vector3(0f, -1.654f, 1.208f);
        const float GripJaw = 32f, OpenJaw = 45f;
        const float LieTurn = 120f, LieLeft = -.175f, LieAhead = 1.63f;   // the meat it eats: its bone this far round from ahead to its left; its middle (m)

        Transform root, spine2, spine3, neck1, neck2, head;
        sealed class Leg { public Transform upper, lower, end, tip; public float left; }
        readonly Leg[] legs = new Leg[4];                                 // left and right fore, left and right hind
        Quaternion headRest = Quaternion.identity, jawRest = Quaternion.identity;
        Vector3 gripInHead, fangInHead, fangInJaw;
        readonly Vector3[] pawAt = new Vector3[4], endAt = new Vector3[4], pawTo = new Vector3[4];
        readonly Quaternion[] pawTurn = new Quaternion[4], endTurn = new Quaternion[4], pawTip = new Quaternion[4];
        Vector3 meatAt;
        Quaternion meatTurn = Quaternion.identity;
        bool acted;

        // a check's: is the meat between its teeth now; how far the lashing's middle is from the bite, how far the bone's
        // middle line is from each fang (m); the jaw's opening and the head's turn from the body's (degrees)
        public bool Biting { get; private set; }
        public float GripOff { get; private set; }
        public float FangGap { get; private set; }
        public float LowFangGap { get; private set; }
        public float JawOpen { get; private set; }
        public Vector2 HeadTurn { get; private set; }

        void FindBones(Dictionary<Transform, Matrix4x4> world)
        {
            var by = new Dictionary<string, Transform>();
            foreach (var b in bones) by[b.name] = b;
            Transform B(string n) => by.TryGetValue(n, out var b) ? b : null;
            root = B("root"); spine2 = B("spine_02"); spine3 = B("spine_03"); neck1 = B("neck_01"); neck2 = B("neck_02"); head = B("head");
            string[] side = { "_l", "_r" };
            for (int i = 0; i < 4; i++)
                legs[i] = i < 2 ? new Leg { upper = B("upperarm" + side[i]), lower = B("forearm" + side[i]), end = B("hand" + side[i]), tip = B("finger" + side[i]), left = i == 0 ? .28f : -.28f }
                                : new Leg { upper = B("thigh" + side[i - 2]), lower = B("shin" + side[i - 2]), end = B("foot" + side[i - 2]), tip = B("toe" + side[i - 2]), left = i == 2 ? .32f : -.32f };
            acted = root != null && spine2 != null && spine3 != null && neck1 != null && neck2 != null && head != null && jaw != null;
            foreach (var l in legs) acted &= l.upper != null && l.lower != null && l.end != null && l.tip != null;
            if (!acted) return;
            Quaternion toPivot = Quaternion.Inverse(pivot.rotation);
            headRest = toPivot * world[head].rotation;
            jawRest = toPivot * world[jaw].rotation;
            Vector3 In(Transform b, Vector3 p) => world[b].inverse.MultiplyPoint3x4(pivot.TransformPoint(InClip(p)));
            gripInHead = In(head, Grip);
            fangInHead = In(head, Fang);
            fangInJaw = In(jaw, LowFang);
        }

        // The tiger's own frame, in the pivot's: metres to its left, ahead and up.
        Vector3 Way(float left, float ahead, float up) => left * clipLeft + ahead * clipAhead + up * clipUp;
        Vector3 Spot(Vector3 laud) => pivot.TransformPoint(clipAt + clipScale * Way(laud.x, laud.y, laud.z));
        Vector3 Laud(Vector3 world)
        {
            Vector3 v = (pivot.InverseTransformPoint(world) - clipAt) / clipScale;
            return new Vector3(Vector3.Dot(v, clipLeft), Vector3.Dot(v, clipAhead), Vector3.Dot(v, clipUp));
        }
        // turned to its left, its nose up, its right side down (degrees)
        Quaternion Turned(float left, float up, float right) =>
            Quaternion.AngleAxis(-left, clipUp) * Quaternion.AngleAxis(up, clipLeft) * Quaternion.AngleAxis(-right, clipAhead);
        // The meat's stand in the pivot's frame with its bone's end `round` degrees from ahead to the left, raised `raise`.
        Quaternion Bone(float round, float raise)
        {
            float a = round * Mathf.Deg2Rad, e = raise * Mathf.Deg2Rad;
            Vector3 level = Way(Mathf.Sin(a), Mathf.Cos(a), 0f);
            Vector3 x = level * Mathf.Cos(e) + clipUp * Mathf.Sin(e), y = clipUp * Mathf.Cos(e) - level * Mathf.Sin(e);
            return Quaternion.LookRotation(Vector3.Cross(x, y), y);
        }
        static float Step(float t, float from, float to) => T.Ease((t - from) / (to - from));
        static float Hill(float x) => x <= 0f || x >= 1f ? 0f : 16f * x * x * (1f - x) * (1f - x);

        // The pulls at the meat as it eats, x = 0 .. 1 through the meal: taken up, held, torn off.
        static float Pull(float x, float from, float to) => Step(x, from, from + .16f) * (1f - Step(x, to - .1f, to));

        void Act(T.TigerDoes does, float u, float length, int k, long turn, double now, float lumpR, float pitch, float run)
        {
            Biting = false;
            if (!acted || does == T.TigerDoes.Down || does == T.TigerDoes.Wiggle) return;
            for (int i = 0; i < 4; i++)
            {
                pawAt[i] = pawTo[i] = legs[i].tip.position;
                pawTurn[i] = pawTip[i] = legs[i].tip.rotation;
                endAt[i] = legs[i].end.position;
                endTurn[i] = legs[i].end.rotation;
            }
            if (run > 0f && does != T.TigerDoes.Catch) GaitPaws(does, u, k, turn, now, run);

            // the meal and the turn on one clock each: bitten at `bit`, eaten over meal 0 .. 1, up with it at `up`, turning
            // from `from` for `turning`, let go at `off`
            float w = 0f, open = 0f, openW = 0f, lay = 0f, up = 0f, meal = 0f, beat = 0f, lead = 0f, trail = 0f, late = 0f, load = 0f;
            switch (does)
            {
                case T.TigerDoes.Catch:
                    w = Step(u, .05f, .27f);
                    open = u < .24f ? OpenJaw * Step(u, .05f, .21f) : Mathf.Lerp(OpenJaw, GripJaw, Step(u, .25f, .34f));
                    openW = Step(u, .03f, .12f);
                    lay = Step(u, .28f, .68f);
                    break;
                case T.TigerDoes.EatRail:
                    w = openW = 1f; lay = Step(u + T.TigCatch, .28f, .68f); meal = u / Safe(length); beat = u;
                    break;
                case T.TigerDoes.TurnRail:
                    w = openW = lay = 1f; up = Step(u, 0f, .38f);
                    Swinging(u, T.TigTurnFrom, T.TigTurnFor, out lead, out trail, out late);
                    load = Step(u, T.TigTurnRail - .24f, T.TigTurnRail);
                    break;
                case T.TigerDoes.Up:
                    w = 1f - Step(u, .14f, .5f); lay = up = 1f;
                    open = u < .07f ? Mathf.Lerp(GripJaw, OpenJaw, Step(u, 0f, .07f)) : OpenJaw * (1f - Step(u, .14f, .46f));
                    openW = u < .5f ? 1f : 0f;
                    Swinging(u + T.TigTurnRail, T.TigTurnFrom, T.TigTurnFor, out lead, out trail, out late);
                    load = 1f - Step(u, 0f, .24f);
                    break;
                case T.TigerDoes.CatchTop:
                    w = Step(u, .03f, .28f);
                    open = u < .25f ? OpenJaw * Step(u, .04f, .2f) : Mathf.Lerp(OpenJaw, GripJaw, Step(u, .27f, .37f));
                    openW = Step(u, .02f, .1f);
                    lay = Step(u, 0f, .42f);
                    break;
                case T.TigerDoes.EatTop:
                    lay = Step(u + T.TigCatchTop, 0f, .42f); meal = u / .74f; beat = u; up = Step(u, .66f, .98f);
                    w = 1f - Step(u, T.TigEatTop - .17f, T.TigEatTop);
                    openW = 1f;
                    Swinging(u, T.TigEatTop - T.TigTopTurnFor, T.TigTopTurnFor, out lead, out trail, out late);
                    float let = T.TigEatTop - TopLetGo;
                    open = u < let ? 0f : u < let + .08f ? Mathf.Lerp(GripJaw, OpenJaw, Step(u, let, let + .08f)) : Mathf.Lerp(OpenJaw, 1f, Step(u, let + .08f, T.TigEatTop));
                    break;
            }
            float pull = Mathf.Max(Pull(meal, .1f, .5f), Pull(meal, .54f, .96f)) * (1f - up);
            float shake = 5f * pull * Mathf.Sin(2f * Mathf.PI * 1.9f * beat);
            if (open == 0f && openW > 0f && (does == T.TigerDoes.EatRail || does == T.TigerDoes.TurnRail || does == T.TigerDoes.EatTop))
                open = GripJaw + 2.5f * (1f - pull) * Step(meal, 0f, .1f) * (1f - Step(meal, .86f, .98f)) * Mathf.Sin(2f * Mathf.PI * 1.8f * beat);      // it works at it, slowly

            // its body: drawn back as it pulls, into the turn, down on its haunches before it is off, and lower over the bank
            float bank = does == T.TigerDoes.Up ? Mathf.Clamp01(-pitch / BankDeg) : 0f;
            Shift(Way(0f, -.05f * pull - .1f * load, .02f * pull - .09f * load - .05f * bank) * clipScale, -5f * bank + 3f * load);
            Twist(spine2, Turned(.16f * lead, 0f, 0f));
            Twist(spine3, Turned(.16f * lead + .3f * shake, 3f * pull, 0f));
            if (bank > 0f) { Twist(neck1, Turned(0f, -11f * bank, 0f)); Twist(head, Turned(0f, 2f * bank, 0f)); }
            for (int i = 0; i < 4; i++) Reach(i);

            // where the meat lies: from where the line left it, swung across under its paws, one end up as it pulls
            var lump = tiger.Meat;
            if (lump == null) return;
            Vector3 LumpAt(float r) => lump.parent != null ? lump.parent.TransformPoint(T.LineGround(k, r, .3f)) : lump.position;
            bool top = does == T.TigerDoes.CatchTop || does == T.TigerDoes.EatTop;
            Quaternion body = pivot.rotation;
            float raise = 20f * pull;
            Vector3 from = Laud(LumpAt(!top ? T.LumpRail : float.IsNaN(lumpR) ? T.LumpTop : lumpR));
            Vector3 lies = Vector3.Lerp(from, new Vector3(LieLeft, LieAhead - .05f * pull, from.z + .02f * pull), lay);
            Quaternion lump0 = realSeen ? realSeenTurn : body * Bone(top ? 0f : 180f, 0f);
            Quaternion lying = Quaternion.Slerp(lump0, body * Bone(LieTurn + shake, raise), lay);
            float size = pivot.lossyScale.y;
            Vector3 grip = lying * new Vector3(GripX, GripUp, 0f) * size;

            // its head: down across the bone as it eats; up with it, looking into the turn, its nose down with the weight
            Quaternion eats = body * Turned(24f * lay + shake, Mathf.Lerp(-38f, -24f, pull), .8f * raise);
            Vector3 eatsAt = Spot(lies) + grip;
            float down = does == T.TigerDoes.EatTop ? Step(u, T.TigEatTop - .42f, T.TigEatTop - TopLetGo) : 0f;
            Quaternion carries = body * Turned(lead - .25f * trail, -9f - 7f * Hill(up) * (up < 1f ? 1f : 0f) - 22f * down, 7f + .2f * trail);
            Vector3 inHead = Quaternion.Inverse(head.rotation) * (head.TransformPoint(gripInHead) - head.position);
            Vector3 carriesAt = neck1.position + body * (Turned(.5f * lead, 0f, 0f) * Way(0f, Mathf.Cos((9f - 34f * down) * Mathf.Deg2Rad), Mathf.Sin((9f - 34f * down) * Mathf.Deg2Rad))) * (.345f * clipScale * size)
                                + carries * headRest * inHead;
            Quaternion headTo = Quaternion.Slerp(eats, carries, up) * headRest;
            Vector3 mouthTo = Vector3.Lerp(eatsAt, carriesAt, up);
            // (the clip's own head where this fades in and out)
            Vector3 mouthWas = head.TransformPoint(gripInHead);
            Quaternion headWas = head.rotation, turnTo = Quaternion.Slerp(headWas, headTo, w);
            Vector3 to = Vector3.Lerp(mouthWas, mouthTo, w);
            if (w > 0f)
            {
                TwoBones(neck1, neck2, head, to - turnTo * inHead, .995f);
                head.rotation = turnTo;
            }
            if (openW > 0f)
                jaw.rotation = Quaternion.Slerp(jaw.rotation, head.rotation * Quaternion.Inverse(headRest) * Turned(0f, -open, 0f) * jawRest, openW);

            // the meat: in its teeth from the bite until it lets go
            Vector3 mouth = head.TransformPoint(gripInHead);
            Quaternion headBy = head.rotation * Quaternion.Inverse(headRest);
            Quaternion carried = headBy * Bone(90f + trail, 17f - .4f * Mathf.Abs(trail) + late);
            meatTurn = Quaternion.Slerp(lying, carried, up);
            Vector3 inTeeth = mouth - meatTurn * new Vector3(GripX, GripUp, 0f) * size;
            float bitten = does == T.TigerDoes.Catch ? Step(u, CatchBite - .02f, CatchBite + .08f) : does == T.TigerDoes.CatchTop ? Step(u, TopBite - .02f, TopBite + .08f) : 1f;
            meatAt = Vector3.Lerp(Spot(lies), inTeeth, bitten);
            float gone = 0f;
            if (does == T.TigerDoes.Up)
            {
                // pulled out of its mouth by the winch, the bone first
                gone = Step(u, .04f, Handback);
                meatAt = Vector3.Lerp(meatAt, LumpAt(float.IsNaN(lumpR) ? T.LumpRail : lumpR), gone);
                meatTurn = Quaternion.Slerp(meatTurn, LumpTurn(meatTurn), gone);
            }
            else if (does == T.TigerDoes.EatTop && u > T.TigEatTop - TopLetGo)
            {
                // let fall where the line's lump shows as the wiggle starts, turned as that is
                float x = (u - (T.TigEatTop - TopLetGo)) / TopLetGo;
                gone = T.Ease(x);
                Vector3 there = LumpAt(T.HillR), fell = Vector3.Lerp(meatAt, there, gone);
                fell += Vector3.up * (Mathf.Lerp(meatAt.y, there.y, x * x) - fell.y);
                meatAt = fell;
                meatTurn = Quaternion.Slerp(meatTurn, LumpTurn(meatTurn), gone);
            }
            Biting = bitten >= 1f && gone <= 0f && MeatShown(does, u);
        }

        // The turn's lead (its head's, degrees to the left: - it turns to its right), the ham's trailing after it and its swing
        // up and down once it has stopped.
        static void Swinging(float u, float from, float during, out float lead, out float trail, out float late)
        {
            lead = -34f * Hill((u - from + .12f) / (during + .1f));
            float x = Mathf.Clamp01((u - from - .1f) / during), after = u - from - .1f - during;
            trail = 14f * 4f * x * (1f - x);
            late = 0f;
            if (after > 0f)
            {
                trail -= 6f * Mathf.Exp(-after / .22f) * Mathf.Sin(2f * Mathf.PI * after / .62f);
                late = 5f * Mathf.Exp(-after / .22f) * Mathf.Sin(2f * Mathf.PI * after / .5f);
            }
        }

        // The line's own lump's turn as its stand is turned, in the world (as it was, without one).
        Quaternion LumpTurn(Quaternion or) => realStand != null ? realStand.rotation : or;

        // The body moved (m, the pivot's frame) and turned nose up about its middle.
        void Shift(Vector3 by, float noseUp)
        {
            if (by.sqrMagnitude < 1e-12f && Mathf.Abs(noseUp) < 1e-4f) return;
            Vector3 about = Spot(new Vector3(0f, 0f, .85f));
            Quaternion q = pivot.rotation * Turned(0f, noseUp, 0f) * Quaternion.Inverse(pivot.rotation);
            root.SetPositionAndRotation(about + q * (root.position - about) + pivot.TransformVector(by), q * root.rotation);
        }

        // A bone turned by a turn given in the tiger's frame.
        void Twist(Transform bone, Quaternion by) => bone.rotation = pivot.rotation * by * Quaternion.Inverse(pivot.rotation) * bone.rotation;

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

        // A leg to its paw's place: the paw as it was turned (and with the ground), the heel or wrist over it as the clip has
        // it, given toward the hip where the leg would not reach.
        void Reach(int i)
        {
            var l = legs[i];
            Quaternion with = pawTip[i] * Quaternion.Inverse(pawTurn[i]);
            Vector3 over = with * (endAt[i] - pawAt[i]), hip = l.upper.position, toHip = hip - pawTo[i];
            float most = ((l.lower.position - hip).magnitude + (l.end.position - l.lower.position).magnitude) * .995f;
            Quaternion give = Quaternion.identity;
            if ((pawTo[i] + over - hip).magnitude > most)
            {
                Quaternion all = Quaternion.FromToRotation(over, toHip);
                float lo = 0f, hi = 1f;
                for (int n = 0; n < 12; n++)
                {
                    float mid = (lo + hi) * .5f;
                    if ((pawTo[i] + Quaternion.Slerp(Quaternion.identity, all, mid) * over - hip).magnitude > most) lo = mid; else hi = mid;
                }
                give = Quaternion.Slerp(Quaternion.identity, all, hi);
            }
            TwoBones(l.upper, l.lower, l.end, pawTo[i] + give * over, .9995f);
            l.end.rotation = give * with * endTurn[i];
            l.tip.rotation = pawTip[i];
        }

        // Each paw of the gallop (AN_Tiger_Run; its mirror has them left for right): down at phase `on` this far ahead of the
        // middle, up at `off`; and in the stride it starts off with (GaitFrom), where it is and how high.
        struct Beat { public float on, off, atOn, atOff, at, high; }
        static readonly Beat[] Beats =
        {
            new Beat { on = .0625f, off = .365f, atOn = 1.63f, atOff = .31f, at = .57f, high = .29f },
            new Beat { on = -.0625f, off = .27f, atOn = 1.63f, atOff = .29f, at = .87f, high = .32f },
            new Beat { on = .49f, off = .76f, atOn = -.44f, atOff = -1.59f }, new Beat { on = .55f, off = .85f, atOn = -.30f, atOff = -1.57f },
        };
        const float GaitFrom = .57f, GaitTo = .1f, UpBlend = .15f, Sole = .09f;
        // where its paws are as it is off (the turn's end) and as the catch on the top takes over (m ahead of its middle)
        static readonly float[] OffAt = { 1.05f, 1.02f, -.7f, -.62f }, OnTopAt = { 1.33f, 1.28f, -.5f, -.43f };

        // The run up's strides: how many it has made d metres on, from GaitFrom (its forepaws up, off its hind ones) to GaitTo
        // on the top (its forepaws just down): 4.38 m each on the lane, shorter off the mark, up the bank and at the end, and
        // all of them a little longer or shorter so they come out whole.
        const float GaitOff = 3.5f, GaitOffBy = .7f, GaitEnd = 3f, GaitEndBy = .6f, GaitBankBy = .24f, GaitBankIn = 2.5f;
        static float StridesRaw(float d, float all, float bank)
        {
            float x = Mathf.Clamp01(d / GaitOff), y = Mathf.Clamp01((d - (all - GaitEnd)) / GaitEnd), z = (d - bank) / GaitBankIn, zc = Mathf.Clamp01(z);
            float s = d + GaitOffBy * GaitOff / 3f * (1f - (1f - x) * (1f - x) * (1f - x)) + GaitEndBy * GaitEnd / 3f * y * y * y
                      + GaitBankBy * GaitBankIn * (zc * zc * zc - .5f * zc * zc * zc * zc + Mathf.Max(0f, z - 1f));
            if (d < 0f) s += GaitOffBy * d;
            if (d > all) s += GaitEndBy * (d - all);
            return s / Stride;
        }
        float gaitAll, gaitBank, gaitBy;
        int gaitWhole;
        long gaitTurn = long.MinValue;

        void GaitPlan(int k, long turn)
        {
            if (gaitTurn == turn) return;
            gaitTurn = turn;
            gaitAll = T.TigerTrack(k, turn, true, T.TigTop - T.TigCatchTopSlide);
            gaitBank = T.TigerTrack(k, turn, true, T.BankFoot);
            float raw = StridesRaw(gaitAll, gaitAll, gaitBank);
            gaitWhole = Mathf.RoundToInt(raw + GaitFrom - GaitTo);
            gaitBy = (gaitWhole + GaitTo - GaitFrom) / raw;
        }

        float Strides(float d) => GaitFrom + gaitBy * StridesRaw(d, gaitAll, gaitBank);

        float StridesAt(float strides)
        {
            float lo = -4f, hi = gaitAll + 4f;
            for (int i = 0; i < 22; i++) { float mid = (lo + hi) * .5f; if (Strides(mid) < strides) lo = mid; else hi = mid; }
            return (lo + hi) * .5f;
        }

        // How far up it is as its body is drawn (a physics body: a step behind the clock).
        static float GaitDistance(int k, long turn, T.TigerDoes does, float u, double now)
        {
            float step = Application.isPlaying ? Time.fixedDeltaTime : 0f;
            if (does == T.TigerDoes.CatchTop && u >= step) return T.TigerTrack(k, turn, true, T.TigTop - T.TigCatchTopSlide) + T.Slid(u - step, T.TigVCatchTop, T.TigCatchTopSlide);
            if (does == T.TigerDoes.TurnRail || u < step && does == T.TigerDoes.Up) return 0f;
            T.Tiger(k, now - step, out float r, out _, out _, out _, out _);
            return T.TigerTrack(k, turn, true, r);
        }

        void GaitPaws(T.TigerDoes does, float u, int k, long turn, double now, float run)
        {
            var map = tiger.transform.parent;
            if (map == null) return;
            GaitPlan(k, turn);
            float d = GaitDistance(k, turn, does, u, now), strides = Strides(d);
            bool mirror = GaitMirror(k, now, does);
            for (int i = 0; i < 4; i++)
            {
                var b = Beats[mirror ? i ^ 1 : i];
                Vector3 own = Laud(pawAt[i]);
                float n = Mathf.Floor(strides - b.on), x = strides - b.on - n, during = b.off - b.on, at, high = 0f;
                bool starts = does == T.TigerDoes.TurnRail;
                // (off its hind paws as it stood, their heels up: their toes' joints 5 cm higher than flat on the ground)
                float heel = n <= 0f && i >= 2 ? .055f : 0f;
                if (x < during) { at = PawDown(i, b, n); high = heel; }
                else
                {
                    float Share(float ahead, float phase) => (ahead - b.atOff + Stride * (phase - during)) / (b.atOn - b.atOff + Stride * (1f - during));
                    float f = starts ? 0f : Mathf.Clamp(Share(own.y, x), 0f, 1.04f);
                    high = starts ? b.high : Mathf.Max(heel * Mathf.Clamp01(1f - f), own.z - Sole);
                    float left = PawDown(i, b, n);
                    if (n <= 0f && i < 2)
                    {
                        float f0 = Share(b.at, GaitFrom - b.on);
                        left = b.at;
                        f = starts ? 0f : Mathf.Clamp01((f - f0) / (1f - f0));
                    }
                    at = Mathf.LerpUnclamped(left, PawDown(i, b, n + 1f), f);
                }
                Vector3 p = T.TigerTrackPoint(k, turn, true, at, legs[i].left, out Vector3 along);
                Vector3 there = map.TransformPoint(p + Vector3.up * (Sole + high));
                Quaternion ground = Quaternion.FromToRotation(tiger.transform.forward, map.TransformDirection(along));
                float w = i >= 2 && starts ? Mathf.Clamp01(run * 4f) : run;
                pawTo[i] = Vector3.Lerp(pawAt[i], there, w);
                pawTip[i] = Quaternion.Slerp(Quaternion.identity, ground, w) * pawTurn[i];
            }
        }

        // Where paw i is down for the nth time (m along the run's ground track).
        float PawDown(int i, Beat b, float n)
        {
            if (n <= 0f) return OffAt[i];
            if (n >= gaitWhole) return gaitAll + OnTopAt[i];
            return StridesAt(b.on + n + (b.off - b.on) * .5f) + (b.atOn + b.atOff) * .5f + (i >= 2 ? .08f : 0f);
        }

        static bool GaitMirror(int k, double now, T.TigerDoes does) =>
            MixHash(TigerId, k, (int)T.TigerRun(k, now, does), 1) < .5;

        // A check's: the bite, and how the mouth and the head are turned.
        void WatchMouth()
        {
            if (!acted) return;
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
            Vector3 upper = head.TransformPoint(fangInHead), lower = jaw.TransformPoint(fangInJaw);
            GripOff = (head.TransformPoint(gripInHead) - (seen.position + seen.rotation * new Vector3(GripX, GripUp, 0f) * size)).magnitude;
            FangGap = Off(upper);
            LowFangGap = Off(lower);
        }

        // ... and over the check: how often a second its jaw and its head go back and forth by 3 degrees or more (a tremble:
        // the clips' chewing 18 times), how fast the head turns on the body (deg/s), how far the bite strays from the
        // lashing and the fangs from the bone's middle line while it holds the meat (m), its paws' lowest in the run up.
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

        void WatchTremble(T.TigerDoes does, float u, double now)
        {
            if (!acted) return;
            if (does == T.TigerDoes.Down || does == T.TigerDoes.Wiggle) { jawTurns.Clear(); yawTurns.Clear(); pitchTurns.Clear(); mouthClock = double.NaN; return; }
            string where = "tiger " + tiger.Index + " " + does + " at " + u.ToString("F2") + " s";
            int j = jawTurns.Add(JawOpen, now), h = Mathf.Max(yawTurns.Add(HeadTurn.x, now), pitchTurns.Add(HeadTurn.y, now));
            if (Mathf.Max(j, h) > Mathf.Max(JawTurnsMost, HeadTurnsMost)) TurnsWhere = where;
            JawTurnsMost = Mathf.Max(JawTurnsMost, j);
            HeadTurnsMost = Mathf.Max(HeadTurnsMost, h);
            Quaternion by = Quaternion.Inverse(pivot.rotation) * head.rotation;
            double dt = now - mouthClock;
            if (dt > 1e-4 && dt < .05)
            {
                float v = (float)(Quaternion.Angle(mouthHead, by) / dt);
                if (v > HeadFastest) { HeadFastest = v; HeadFastestWhere = where; }
            }
            mouthClock = now;
            mouthHead = by;
            if (Biting)
            {
                BiteFrames++;
                GripOffMost = Mathf.Max(GripOffMost, GripOff);
                FangLeast = Mathf.Min(FangLeast, Mathf.Min(FangGap, LowFangGap));
                FangMost = Mathf.Max(FangMost, Mathf.Max(FangGap, LowFangGap));
            }
            if (does == T.TigerDoes.Up && tiger.transform.parent != null)
                foreach (var l in legs)
                {
                    Vector3 p = tiger.transform.parent.InverseTransformPoint(l.tip.position);
                    float b = T.Bearing(p);
                    PawLowest = Mathf.Min(PawLowest, p.y - T.Ground(T.Radius(p), b < 0f ? b + 360f : b) - Sole);
                }
        }

        // A check's (12-22, the user's "튀는 곳"): every bone's fastest move from one frame to the next on the device clock
        // (m/s; frames the clock skipped - a picture taken - are left out, and so is the first tenth of a second it is there:
        // physics has not stepped it yet), and the body's, where.
        void WatchBones(T.TigerDoes does, float u, double now)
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
                    if (i == bones.Length) { if (v > BodyFastest) { BodyFastest = v; BodyFastestWhere = "tiger " + (tiger.Index + 1) + " " + does + " at " + u.ToString("F2") + " s, clock " + now.ToString("F2") + ", over " + (dt * 1000).ToString("F1") + " ms"; } }
                    else if (v > BoneFastest)
                    {
                        BoneFastest = v;
                        BoneFastestWhere = bones[i].name + ", " + does + " at " + u.ToString("F2") + " s (" + Now + ")";
                    }
                }
                boneAt[i] = p;
            }
            boneClock = now;
        }

        void MakeCopy(int k)
        {
            var lump = tiger.Meat;
            meatCopy = Instantiate(lump.gameObject, pivot, false).transform;
            meatCopy.name = "RM tiger's meat (eaten) " + k;
            foreach (var c in meatCopy.GetComponentsInChildren<Component>(true))
                if (c is Collider || c is RoyalMenagerieDressing.MeatLumpFacing) Destroy(c);
            var lossy = lump.lossyScale;
            meatCopy.localScale = new Vector3(lossy.x, lossy.y, lossy.z);
            meatCopy.localPosition = Vector3.zero;
            meatCopy.localRotation = Quaternion.identity;
            meatCopy.gameObject.SetActive(true);
            // the lump's stand (the dressing turns it along the line) and its copy: the copy is turned so its stand is the
            // stand's turn where the two hand over
            var facing = lump.GetComponentInChildren<RoyalMenagerieDressing.MeatLumpFacing>(true);
            realStand = facing != null ? facing.transform : null;
            if (realStand != null)
                foreach (Transform c in meatCopy) if (c.name == realStand.name) { copyStand = c; break; }
        }

        // The line's lump not drawn while the copy has it (the mover still shows it there): its renderers that drew, put
        // back as they were.
        void HideLump(bool hide)
        {
            if (hide == (realHidden.Count > 0) || tiger.Meat == null) return;
            if (hide)
            {
                foreach (var rr in tiger.Meat.GetComponentsInChildren<Renderer>(true))
                    if (rr.enabled) { rr.enabled = false; realHidden.Add(rr); }
                if (realHidden.Count == 0) realHidden.Add(null);       // nothing drew: still marked hidden
            }
            else
            {
                foreach (var rr in realHidden) if (rr != null) rr.enabled = true;
                realHidden.Clear();
            }
        }

        // A check's: the meat as seen (the copy, or the lump while it draws), its fastest move and turn from frame to frame.
        void WatchMeat(T.TigerDoes does, float u, double now)
        {
            Transform seen = null;
            if (meatCopy != null && meatCopy.gameObject.activeInHierarchy) seen = copyStand != null ? copyStand : meatCopy;
            else if (tiger.Meat != null && tiger.Meat.gameObject.activeInHierarchy && realHidden.Count == 0) seen = realStand != null ? realStand : tiger.Meat;
            if (seen == null) { meatSeenBefore = false; return; }
            Vector3 p = seen.position;
            Quaternion q = seen.rotation;
            double dt = now - meatSeenClock;
            if (meatSeenBefore && dt > 1e-4 && dt < .2)
            {
                float v = (float)((p - meatSeenAt).magnitude / dt), w = (float)(Quaternion.Angle(q, meatSeenTurn) / dt);
                if (v > MeatFastest)
                {
                    MeatFastest = v;
                    MeatFastestWhere = does + " at " + u.ToString("F2") + " s, " + (p - meatSeenAt).magnitude.ToString("F3") + " m in "
                                       + (dt * 1000.0).ToString("F1") + " ms, " + (seen == meatSeenWhat ? "the same" : "from the other") + " meat";
                }
                if (w > MeatTurnFastest)
                {
                    MeatTurnFastest = w;
                    MeatTurnFastestWhere = does + " at " + u.ToString("F3") + " s, " + Quaternion.Angle(q, meatSeenTurn).ToString("F1") + " deg in "
                                           + (dt * 1000.0).ToString("F1") + " ms, " + (seen == meatSeenWhat ? "the same" : "from the other") + " meat";
                }
            }
            meatSeenBefore = true;
            meatSeenWhat = seen;
            meatSeenAt = p;
            meatSeenTurn = q;
            meatSeenClock = now;
        }

        // A check's: how far the laid meat is from its line's winch stand (m), each against each of the stand's parts in the
        // stand's own frame (its boxes there are tight: the stand stands square to the line); below 0 they overlap.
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
            foreach (var rr in meatCopy.GetComponentsInChildren<Renderer>(false)) if (rr.enabled) Grow(ref meat, ref any, toStand, rr);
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

        // A check's: the lowest point of the full mesh over the ground under the box (the lane, the top: level), baked
        // (the mesh is not readable), every fourth frame; where it is, in the body's frame (m ahead of its middle, m left).
        void MeasureLowest(T.TigerDoes does, float lie, float frame)
        {
            if (full == null || Time.frameCount % 4 != 0) return;
            if (baked == null) baked = new Mesh { name = "RM tiger check bake" };
            full.BakeMesh(baked, true);
            baked.GetVertices(bakedVerts);
            var host = tiger.transform;
            Matrix4x4 skinAt = Matrix4x4.TRS(full.transform.position, full.transform.rotation, Vector3.one);
            Vector3 up = host.up, floor = host.position - up * (frame * (T.TigH * .5f - LieDrop * lie));
            float low = float.MaxValue;
            Vector3 lowAt = Vector3.zero;
            foreach (var v in bakedVerts)
            {
                Vector3 w = skinAt.MultiplyPoint3x4(v);
                float h = Vector3.Dot(w - floor, up) / Safe(frame);
                if (h < low) { low = h; lowAt = w; }
            }
            if (low == float.MaxValue) return;
            string key = does.ToString();
            if (!Lowest.TryGetValue(key, out float was) || low < was)
            {
                Vector3 off = host.InverseTransformPoint(lowAt);
                Lowest[key] = low;
                LowestWhere[key] = off.z.ToString("F2") + " m ahead, " + (-off.x).ToString("F2") + " m left, at " + Now;
            }
        }

        void OnDisable()
        {
            HideLump(false);
            if (rope != null) rope.Holder = null;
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
                graph.Connect(playables[i], 0, mixer, i);
                mixer.SetInputWeight(i, i == 0 ? 1f : 0f);
            }
            output.SetSourcePlayable(mixer);
            graph.Play();
            return true;
        }

        // FNV-1a over each int's 4 little-endian bytes, then murmur3's fmix32; in [0, 1) (the crab's MixHash,
        // crab/NOTES.md 'Unity 클립')
        static double MixHash(params int[] k)
        {
            unchecked
            {
                uint h = 2166136261u;
                foreach (int x in k)
                    for (int i = 0; i < 4; i++) { h ^= (uint)((x >> (8 * i)) & 0xFF); h *= 16777619u; }
                h ^= h >> 16; h *= 0x85EBCA6Bu;
                h ^= h >> 13; h *= 0xC2B2AE35u;
                h ^= h >> 16;
                return (h >> 8) / 16777216.0;
            }
        }
    }
}
