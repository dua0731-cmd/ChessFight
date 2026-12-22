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
        const float EatTopLift = .72f, EatTopCarried = .85f, TurnMixLift = .16f;
        // the meat handed over without a jump (12-22): the clips' bites at the rail and on the top (rm_anim_tiger_bank.py
        // catch, catch_top: the jaw shut on it), taken up in the mouth as it gets up, pulled out of it by the winch over the
        // run up's first 0.15 s, dropped where the lump shows again over the top's last 0.15 s
        const float CatchBite = .3f, TopBite = .27f, TakeUp = .1f, TakeUpFor = .2f, Handback = .15f, TopLetGo = .15f;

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
                case T.TigerDoes.TurnRail: other = TurnRail; otherAt = u; break;
                case T.TigerDoes.Up: other = TurnRail; otherAt = ClipLength(TurnRail); break;
                case T.TigerDoes.CatchTop: other = CatchTop; otherAt = u; break;
                default: other = EatTop; otherAt = u; break;
            }
            for (int i = 0; i < playables.Length; i++) mixer.SetInputWeight(i, 0f);
            string said = "";
            if (run > 0f)
            {
                bool mirror = MixHash(TigerId, k, (int)T.TigerRun(k, now, does), 1) < .5;
                Phase = (float)T.Mod(d / Stride, 1.0);   // the double clock is already wound into r (PITFALLS 158)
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
            PlaceMeat(does, u, k, lumpR);
            if (PoseUnseen) { WatchMeat(does, u, now); WatchBones(does, u, now); }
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
                    run = T.Ease((u - (T.TigTurnRail - Blend)) / Blend);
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

        // The meat it eats, a copy of the line's lump (the lump is hidden while the copy has it), never jumping (12-22):
        //   at the rail: the lump stopped on its line, its bone toward the tiger - bitten where it lies as the tiger slows onto
        //     it (the clip's bite) and eaten there, taken up across its mouth as it gets up, carried round, and pulled out of
        //     its mouth onto the line by the winch over the run up's first 0.15 s (the lump shows there and runs on ahead);
        //   on the top: the lump stopped there - bitten where it lies as it slows onto it and eaten (clear of the winch's
        //     stand), picked up at 0.72 s, carried round in its mouth and dropped over the last 0.15 s where the lump shows as
        //     the wiggle starts, turned as the lump will be.
        void PlaceMeat(T.TigerDoes does, float u, int k, float lumpR)
        {
            var lump = tiger.Meat;
            if (lump == null || jaw == null) return;
            // the lump at radius r on its line, in the world, from the device's clock: its mover may not have placed it yet
            Vector3 LumpAt(float r) => lump.parent != null ? lump.parent.TransformPoint(T.LineGround(k, r, .3f)) : lump.position;
            Vector3 mouth = jaw.localToWorldMatrix.MultiplyPoint3x4(mouthInJaw);
            bool shown;
            switch (does)
            {
                case T.TigerDoes.Catch: shown = u >= CatchBite; break;
                case T.TigerDoes.EatRail: case T.TigerDoes.TurnRail: case T.TigerDoes.EatTop: shown = true; break;
                case T.TigerDoes.Up: shown = u < Handback; break;
                case T.TigerDoes.CatchTop: shown = u >= TopBite; break;
                default: shown = false; break;
            }
            // the lump's stand's turn as last drawn: the copy takes over from that
            if (realStand == null)
            {
                var facing = lump.GetComponentInChildren<RoyalMenagerieDressing.MeatLumpFacing>(true);
                if (facing != null)
                {
                    realStand = facing.transform;
                    facing.Settle(LumpAt(T.HillR));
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
            // the bone across under its paw, its end to the left ahead; the lump's own turn (its stand turned by the line)
            Quaternion lying = pivot.rotation * Quaternion.LookRotation(Vector3.Cross((clipLeft + clipAhead).normalized, clipUp), clipUp);
            Quaternion asLump = realStand != null && copyStand != null ? realStand.rotation * Quaternion.Inverse(copyStand.localRotation) : lying;
            Quaternion fromLump = realSeen && copyStand != null ? realSeenTurn * Quaternion.Inverse(copyStand.localRotation) : asLump;
            Vector3 rail = LumpAt(T.LumpRail), top = LumpAt(T.LumpTop), at;
            Quaternion turn;
            bool laidOnTop = false;
            switch (does)
            {
                case T.TigerDoes.Catch:
                case T.TigerDoes.EatRail:
                    at = rail;
                    turn = fromLump;
                    break;
                case T.TigerDoes.TurnRail:
                {
                    float f = T.Ease((u - TakeUp) / TakeUpFor);
                    at = Vector3.Lerp(rail, mouth, f);
                    turn = Quaternion.Slerp(fromLump, lying, f);
                    break;
                }
                case T.TigerDoes.Up:
                {
                    float f = T.Ease(u / Handback);
                    at = Vector3.Lerp(mouth, LumpAt(lumpR), f);
                    turn = Quaternion.Slerp(lying, asLump, f);
                    break;
                }
                case T.TigerDoes.CatchTop:
                    // (the last of the lump's easing to its stop, as it would have)
                    at = Vector3.Lerp(LumpAt(float.IsNaN(lumpR) ? T.LumpTop : lumpR), top, T.Ease((u - TopBite) / (T.TigCatchTop - TopBite)));
                    turn = fromLump;
                    break;
                default:
                {
                    // the top: where it lies, picked up, carried round, dropped where the lump shows
                    float laid = 1f - T.Ease((u - EatTopLift) / (EatTopCarried - EatTopLift));
                    at = Vector3.Lerp(mouth, top, laid);
                    turn = Quaternion.Slerp(lying, fromLump, laid);
                    float drop = T.Ease((u - (T.TigEatTop - TopLetGo)) / TopLetGo);
                    if (drop > 0f && lump.parent != null)
                    {
                        at = Vector3.Lerp(at, LumpAt(T.HillR), drop);
                        turn = Quaternion.Slerp(lying, asLump, drop);
                    }
                    laidOnTop = laid >= .999f;
                    break;
                }
            }
            meatCopy.SetPositionAndRotation(at, turn);
            if (PoseUnseen && laidOnTop) MeasureWinch(k);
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
