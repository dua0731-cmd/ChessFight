using System;
using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using T = ChessFight.PawnRush.RoyalMenagerieTimes;

namespace ChessFight.PawnRush
{
    public sealed partial class RoyalMenagerieDressing
    {
        AnimationClip[] crabClips;

        // the crab FBX's own clips (AN_Crab_*, its takes)
        AnimationClip[] CrabClips => crabClips ??= Resources.LoadAll<AnimationClip>(AnimalFolder + "Crab");
    }

    // A beach crab's clips (R1121, 12-21 night: baked by the crab's rigging session from its Blender tests -
    // ArtSource/PawnRush/RoyalMenagerieModels/animals/crab/NOTES.md, 'Unity 클립'), sampled, never played. Crab k walks
    // AN_Crab_Walk<k> at the shared clock's time in its 10 s file cycle (frame 0 = setting out; BeachCrab carries it), and
    // its gestures - feeding, looking round, a claw at a neighbour - come from a hash of (crab, cycle, slot), so every PC
    // sees the same crab do the same thing at the same moment. Its grip (12-22, '집게 판정') is BeachCrab's: the strike, the
    // lift, the shake or the miss it does now, from when it began, the body turned as it says (the model turns about the
    // crab's middle), and in the shake what the clip cannot hold (CrabGrip.Hold): the shell pressed down and tipped by the
    // arm's push, each stroke's own width and slant at the shoulder. The feet stand still on the sand all the while: the
    // body turns, steps and is pressed over them, and they step after it by themselves (Feet). Its threat display follows
    // the pawns this PC sees (no bytes online): both claws or the near one up when a pawn comes within 2 m of the point
    // 1.25 m before it, down when it goes.
    // The acts ride a layer masked to the claws, eyestalks and mouth parts over the walk. A grip cuts a display, a display
    // cuts a hashed gesture (which is over then, 12-22 night: taken up again half way through, a claw jumped); each goes on
    // from where and how fast the last one was drawn (Leave), a grip clip that carries on from the last one
    // (CrabGrip.CarriesOn) as it is.
    [DefaultExecutionOrder(1090)]
    public sealed class CrabMotion : MonoBehaviour
    {
        // NOTES.md 'Unity 클립': a slot's chance of a gesture, the gestures' weights, the two slots of a cycle (s into it:
        // walking out, walking back)
        const int Crabs = 4;
        const double PAct = .40, BothShare = .79;
        static readonly (string name, double w)[] Acts = { ("feed", .45), ("look", .35), ("spar", .20) };
        static readonly (double lo, double hi)[] Slots = { (.3, 2.0), (5.3, 7.0) };
        static readonly HashSet<string> Masked = new HashSet<string>
        {
            "claw_merus_l", "claw_propodus_l", "claw_dactyl_l", "claw_merus_r", "claw_propodus_r", "claw_dactyl_r",
            "eyestalk_l", "eyestalk_r", "mouth_l", "mouth_r",
        };
        // from one act onto the next, and onto a strike (its wind-up); the display's point before the crab, in and out (a
        // little apart, so a pawn on the line does not flicker the claws)
        const float Onto = .3f, OntoStrike = .17f, DisplayAhead = 1.25f, DisplayIn = 2f, DisplayOut = 2.25f;
        static readonly string[] Ups = { "AN_Crab_Display_L_Up", "AN_Crab_Display_R_Up", "AN_Crab_Display_Both_Up" };
        static readonly string[] Downs = { "AN_Crab_Display_L_Down", "AN_Crab_Display_R_Down", "AN_Crab_Display_Both_Down" };

        public static bool PoseUnseen;   // a check poses it whether or not a camera sees it
        // a check's pictures: its gesture clock moved on by this (s; 0 in the game, where nothing sets it)
        public static double CheckShift;
        public static bool CheckQuiet;   // a check's: no pawn sets anything off and its grip is not drawn (its own gestures only)

        enum Show { None, Up, Down }

        BeachCrab crab;
        Transform model, leg, body;
        Quaternion legRest, turnRest = Quaternion.identity;
        Vector3 placeRest;
        bool placed;
        Renderer[] drawn = Array.Empty<Renderer>();
        readonly Dictionary<string, AnimationClip> clips = new Dictionary<string, AnimationClip>();
        readonly Dictionary<string, Transform> bones = new Dictionary<string, Transform>();

        PlayableGraph graph;
        AnimationLayerMixerPlayable layers;
        AnimationMixerPlayable gestures;
        AnimationClipPlayable walk;
        readonly List<AnimationClipPlayable> gestureClips = new List<AnimationClipPlayable>();
        readonly Dictionary<string, int> inputOf = new Dictionary<string, int>();

        // the gestures of the cycle `cachedN`: clip and start (clock time) per slot; when its claws last did anything else
        int cachedN = int.MinValue;
        readonly string[] slotClip = new string[2];
        readonly double[] slotAt = new double[2];
        double busyAt = double.NegativeInfinity;

        // what this PC's pawns set off, with which claw (0 its left, 1 its right, 2 both)
        Show show;
        int showSide;
        double showAt;

        // what the layer plays now (its input, -1 none), started at (clock), its seconds for each of the clock's
        int curIn = -1;
        double curAt;
        float curRate = 1f;

        // The layer's bones, each turn in its parent: as drawn the last time and the time before (clock), as the new act had it
        // then and has it now; and, from one act onto the next, what is left between them (turns as vectors, rad and rad/s),
        // from blendAt on, gone in blendT.
        Transform[] claws = Array.Empty<Transform>();
        Quaternion[] turnLast, turnBefore, turnWas, turnNow;
        Vector3[] turnLeft, leftRate;
        double lastAt = double.NaN, beforeAt = double.NaN, blendAt;
        float blendT;

        // the shell's push, on top of the walk clip's body (its frame), and where the model stands (world)
        Vector3 sunk, stoodAt;
        Quaternion tipped = Quaternion.identity;
        Vector3 sunkGoes, tipGoes;   // how fast (m/s; a turn as a vector, rad/s)

        public int Clips => clips.Count;
        public bool Live { get; private set; }
        public float LegSwing { get; private set; }   // the most a walking leg has turned from its rest (degrees)
        public string Now => curIn >= 0 ? gestureClips[curIn].GetAnimationClip().name : "walk";
        // how far the model was moved and turned onto the device's frame (its claw shoulders onto CrabGrip's), m and deg
        public float SetOff { get; private set; }
        public float SetTurn { get; private set; }

        // the last pose: clock time, the grip clip drawn without a blend (null: none), s into it, the body's turn (deg) and
        // step (its crab's frame, m)
        public double PosedAt { get; private set; }
        public string PosedGrip { get; private set; }
        public double PosedGripAt { get; private set; }
        public float PosedYaw { get; private set; }
        public Vector3 PosedLunge { get; private set; }
        public float PosedRaise { get; private set; }

        public void Configure(BeachCrab c, Transform m, AnimationClip[] all)
        {
            crab = c;
            model = m;
            foreach (var clip in all)
            {
                if (clip == null) continue;
                string name = clip.name;
                int bar = name.LastIndexOf('|');
                if (bar >= 0) name = name.Substring(bar + 1);
                if (name.StartsWith("AN_Crab_", StringComparison.Ordinal)) clips[name] = clip;
            }
            drawn = m.GetComponentsInChildren<Renderer>(true);
            foreach (var t in m.GetComponentsInChildren<Transform>(true))
                if (!bones.ContainsKey(t.name)) bones[t.name] = t;
            if (bones.TryGetValue("leg2_merus_l", out leg)) legRest = leg.localRotation;
            body = Bone("body");
            Place();
        }

        // The model onto the device's frame: its claw shoulders at rest (from the skin's bind poses; the FBX comes in
        // standing in its first take's first frame) where CrabGrip has them - the facing the dressing gave it from its
        // shoulders leaves it about 5 degrees off (they are not mirror images), and its strikes are judged in this frame.
        void Place()
        {
            var host = transform.parent;
            var skin = MenagerieRest.Full(model);
            if (host == null || skin == null) return;
            var rest = MenagerieRest.World(skin);
            Transform l = Bone("claw_merus_l"), r = Bone("claw_merus_r");
            if (l == null || r == null || !rest.TryGetValue(l, out var lm) || !rest.TryGetValue(r, out var rm)) return;
            Quaternion inv = Quaternion.Inverse(host.rotation);
            Vector3 la = inv * ((Vector3)lm.GetColumn(3) - host.position), ra = inv * ((Vector3)rm.GetColumn(3) - host.position);
            Vector3 have = la - ra, want = CrabGrip.ShoulderL - CrabGrip.ShoulderR;
            have.y = want.y = 0f;
            float turn = Vector3.SignedAngle(have, want, Vector3.up);
            var spin = Quaternion.AngleAxis(turn, Vector3.up);
            Vector3 mid = spin * ((la + ra) * .5f), wantMid = (CrabGrip.ShoulderL + CrabGrip.ShoulderR) * .5f;
            transform.localRotation = Quaternion.AngleAxis(turn, Vector3.up) * transform.localRotation;
            transform.position += host.rotation * (wantMid - mid);
            turnRest = transform.localRotation;
            placeRest = transform.localPosition;
            placed = true;
            SetTurn = turn;
            SetOff = (wantMid - mid).magnitude;
        }

        void OnDestroy()
        {
            if (graph.IsValid()) graph.Destroy();
        }

        void LateUpdate()
        {
            if (crab == null || model == null || clips.Count == 0) return;
            double t = crab.Clock + CheckShift;
            bool seen = PoseUnseen;
            if (!seen) foreach (var r in drawn) if (r != null && r.isVisible) { seen = true; break; }
            if (!seen)
            {
                show = Show.None;
                return;
            }
            if (!graph.IsValid() && !Build()) return;
            bool grip = !CheckQuiet && crab.Does != BeachCrab.Act.Walk;
            if (CheckQuiet || grip) show = Show.None;
            else Sense(t);
            Want(t, grip, out string want, out double wantAt);
            int wantIn = want != null && inputOf.TryGetValue(want, out int w) ? w : -1;
            bool turns = wantIn != curIn || wantIn >= 0 && wantAt != curAt, blends = false, goesOn = false;
            if (turns)
            {
                bool carriesOn = wantIn >= 0 && curIn >= 0 && CrabGrip.CarriesOn(gestureClips[curIn].GetAnimationClip().name, want);
                goesOn = carriesOn && t - lastAt < .25;
                blends = !carriesOn && t - lastAt > 1e-4 && t - lastAt < .25;
                curRate = grip ? crab.ClipRate : 1f;
                curIn = wantIn;
                curAt = wantAt;
                if (blends)
                {
                    Play(lastAt);
                    for (int i = 0; i < claws.Length; i++) turnWas[i] = claws[i].localRotation;
                }
            }
            Play(t);
            if (blends) for (int i = 0; i < claws.Length; i++) turnNow[i] = claws[i].localRotation;
            // the body's turn (its aim, the way it sets someone down) about the crab's middle, its reach out toward its aim; and
            // the crab where it is at this very moment (its mover is drawn up to a physics step behind)
            var host = transform.parent;
            float yaw = CheckQuiet ? 0f : crab.YawAt(t);   // (walking: toward whoever comes, 12-25)
            Vector3 lunge = grip ? crab.LungeAt(t) : Vector3.zero, ahead = Vector3.zero;
            if (CheckShift == 0.0) ahead = Quaternion.Inverse(host.rotation) * (crab.At(t) - host.position);
            if (ahead.sqrMagnitude > .25f) ahead = Vector3.zero;
            stoodAt = host.position + host.rotation * ahead;
            transform.localRotation = Quaternion.AngleAxis(-yaw, Vector3.up) * turnRest;
            if (placed) transform.localPosition = placeRest + ahead + lunge;
            Quaternion frame = host.rotation * Quaternion.AngleAxis(-yaw, Vector3.up);
            // the shell under the arm's push; gone in a moment when whoever it held is
            // (12-23: from the way it was going - let go half way down, it turned round in one frame, its eyes 2.8 m/s)
            float dt = Time.deltaTime;
            if (grip && crab.Does == BeachCrab.Act.Shake)
            {
                Vector3 sunkWas = sunk, tipWas = Turn(tipped);
                tipped = crab.Catch.BodyOnWalk(t, out sunk);
                if (dt > 1e-4f)
                {
                    sunkGoes = Vector3.ClampMagnitude((sunk - sunkWas) / dt, 2f);
                    tipGoes = Vector3.ClampMagnitude((Turn(tipped) - tipWas) / dt, 4f);
                }
            }
            else
            {
                Vector3 tip = Turn(tipped);
                Back(ref sunk, ref sunkGoes, dt);
                Back(ref tip, ref tipGoes, dt);
                tipped = Turned(tip);
            }
            bool pushed = sunk.sqrMagnitude > 1e-8f || Quaternion.Angle(tipped, Quaternion.identity) > .02f;
            bool feet = ClipFeet(t, yaw, lunge);
            if (pushed && body != null)
            {
                body.position += frame * sunk;
                body.rotation = frame * tipped * Quaternion.Inverse(frame) * body.rotation;
            }
            // (off its place in the file by what is left of its steps toward someone, its feet are the walk's again: the body
            // moves over them)
            if (feet && (Feet(t) || pushed || yaw != 0f || crab.OffAt(t) != Vector3.zero)) StandOnFeet();
            // the striking arm turned at its shoulder: raised toward the neck's height (12-22 3rd; CrabGrip.Raised - the same
            // turn), and each stroke's own width and slant
            float raise = grip ? crab.RaiseAt(t) : 0f;
            Transform shoulder = grip ? Bone(crab.Side == 0 ? "claw_merus_l" : "claw_merus_r") : null;
            if (shoulder != null)
            {
                Quaternion on = frame * crab.ArmAt(t, out Quaternion arm);
                shoulder.rotation = on * arm * Quaternion.Inverse(on) * shoulder.rotation;
            }
            // (one that carries on from the last pose: with what was left before it. Taken up late on another PC, 0.17 s before the
            // shake, the claw jumped as that was dropped, 12-25)
            if (turns && !goesOn) Leave(t, !blends ? 0f : grip && crab.Does == BeachCrab.Act.Strike ? OntoStrike : Onto);
            bool clear = TurnClaws(t);
            PosedAt = t;
            PosedYaw = yaw;
            PosedLunge = lunge;
            PosedRaise = shoulder != null ? raise : 0f;
            bool clean = grip && curIn >= 0 && clear;
            PosedGrip = clean ? want : null;
            PosedGripAt = clean ? wantAt : 0.0;
            Live = true;
            if (leg != null) LegSwing = Mathf.Max(LegSwing, Quaternion.Angle(legRest, leg.localRotation));
        }

        // Back to nothing from where it is and as fast as it goes, without passing it twice (a critically damped spring, exact).
        static void Back(ref Vector3 x, ref Vector3 v, float dt)
        {
            const float W = 12f;
            Vector3 c = v + x * W;
            float e = Mathf.Exp(-W * dt);
            x = (x + c * dt) * e;
            v = (v - c * (W * dt)) * e;
        }

        // The walk at clock t, and the act over it.
        void Play(double t)
        {
            walk.SetTime(Math.Min(T.Mod(t, T.CrabCycle), walk.GetAnimationClip().length));
            for (int i = 0; i < gestureClips.Count; i++) gestures.SetInputWeight(i, i == curIn ? 1f : 0f);
            if (curIn >= 0) gestureClips[curIn].SetTime(Held(curIn, (t - curAt) * curRate));
            layers.SetInputWeight(1, curIn >= 0 ? 1f : 0f);
            graph.Evaluate(0f);
        }

        // Onto a new act (12-22 night; a crossfade in 0.1 s jerked where it began and ended, and dropped what was left of one
        // cut short): what is between the claws, eyes and mouth as they were drawn last and as the new act had them then, and
        // how fast that was changing, taken off over `takes` s (0: at once).
        void Leave(double t, float takes)
        {
            blendT = takes;
            blendAt = lastAt;
            if (takes <= 0f) return;
            double step = lastAt - beforeAt;
            for (int i = 0; i < claws.Length; i++)
            {
                Vector3 goes = Turn(turnNow[i] * Quaternion.Inverse(turnWas[i])) / (float)(t - lastAt);
                Vector3 went = step > 1e-4 && step < .25 ? Turn(turnLast[i] * Quaternion.Inverse(turnBefore[i])) / (float)step : Vector3.zero;
                turnLeft[i] = Turn(turnLast[i] * Quaternion.Inverse(Turned(goes * (float)(lastAt - t)) * claws[i].localRotation));
                leftRate[i] = Vector3.ClampMagnitude(went - goes, 1.5f / takes);
            }
        }

        // What is left of it at clock t; true when nothing is, and the claws are the act's own.
        bool TurnClaws(double t)
        {
            float s = blendT > 0f && t > blendAt - .1 ? Mathf.Max(0f, (float)(t - blendAt) / blendT) : 1f, k = 1f - s;
            for (int i = 0; s < 1f && i < claws.Length; i++)
                claws[i].localRotation = Turned(turnLeft[i] * (k * k * (1f + 2f * s)) + leftRate[i] * (blendT * s * k * k)) * claws[i].localRotation;
            if (!(t - lastAt <= 1e-4 && t >= lastAt))
            {
                (turnLast, turnBefore) = (turnBefore, turnLast);
                beforeAt = lastAt;
                lastAt = t;
            }
            for (int i = 0; i < claws.Length; i++) turnLast[i] = claws[i].localRotation;
            return s >= 1f;
        }

        // A turn as a vector (its axis, rad long), and back.
        static Vector3 Turn(Quaternion q)
        {
            Vector3 v = q.w < 0f ? new Vector3(-q.x, -q.y, -q.z) : new Vector3(q.x, q.y, q.z);
            float s = v.magnitude;
            return s < 1e-6f ? v * 2f : v * (2f * Mathf.Atan2(s, Mathf.Abs(q.w)) / s);
        }

        static Quaternion Turned(Vector3 v) => Quaternion.AngleAxis(v.magnitude * Mathf.Rad2Deg, v);

        // ---- for a check (12-22): its gestures by the same hash, its bones, a point in its crab's frame

        public int Index => crab != null ? crab.Index : -1;
        public double CheckClock => crab != null ? crab.Clock + CheckShift : 0.0;
        public float ClipLength(string clip) => Length(clip);
        public static string GestureOf(int crab, int n, int slot, out double start) => Pick(crab, n, slot, out start);
        public Transform Bone(string name) => name != null && bones.TryGetValue(name, out var b) ? b : null;

        // a world point in its crab's frame (metres from its middle on the beach; +x its claws' way, +z its left), as drawn now
        public Vector3 InCrab(Vector3 world)
        {
            var host = crab != null ? crab.transform : transform.parent;
            return Quaternion.Inverse(host.rotation) * (world - (Live ? stoodAt : host.position));
        }

        // ---- its feet on the sand (12-22 night)

        // The walk clip plants them for a body that walks its file and nothing else. In an act the body turns up to 25 degrees in
        // a quarter second, stands still, hurries back: on the clip's beat a foot was left up to 0.45 m past what its leg
        // reaches, and slid (12-22 late). So in an act each foot goes by itself, as a crab's do: it stays where it is on the
        // sand until the body leaves it Comfort behind or its leg gets near its length, then steps - StepMin s at the least,
        // the quicker the body the quicker - to where the body will be in the middle of its next stand, the feet beside it
        // standing meanwhile. The leg is posed from how it stands in the middle of a step (the clip's own walks on), bent to
        // its foot. A foot the clip had nearly put down (Lands of the way through the air) lands first.
        // Back on its file each goes over to the walk. One that can wait until the walk lifts it goes up with it; one that
        // cannot (its leg gets too short) steps to where the walk has it stand, down with the walk's own foot or after it. The
        // place is settled as it lifts: moved to the walk's while it was coming down, it slid 7 cm (12-22). None goes up while
        // more than UpMost of the others are, or will be (all eight were in the air at times). 12-25, stepping out toward people:
        // from HurryUp of them on a step takes no longer than it has to, and even one whose leg gets too short waits while more
        // than UpMost are up (one foot was left on the sand for a frame or two).
        // This PC's picture only: nothing is judged by it. Its twin without Unity:
        // ArtSource/PawnRush/RoyalMenagerieModels/animals/crab/check/crab_sim.py (feet).
        const float Comfort = .28f, NearLength = .93f, LandLength = .86f, AllLength = .985f, StepAhead = .14f, MustAhead = .035f;
        const float StepMin = .13f, StepMax = .3f, StepShare = .42f, StepV = 7f, HurryV = 9f, StepHigh = .12f, Lands = .7f, PoseT = .12f;
        const float Settled = .8f;   // of its way: from here on where it lands stays put (followed to the end, the last frame took it 3 cm along the sand, 12-23)
        const float Lifting = .15f, Look = .04f;   // the walk is just lifting a foot (of its way through the air); s
        const int UpMost = 4, HurryUp = 3;
        static readonly int[] Beside = { 1, 4, 0, 2, 1, 3, 2, 7, 5, 0, 4, 6, 5, 7, 6, 3 };

        // the clip's feet (its file's frame), and off them on its beat: what is left of its own steps, gone with the next lift
        readonly Vector3[] footClip = new Vector3[CrabGrip.Legs], footOff = new Vector3[CrabGrip.Legs], footNow = new Vector3[CrabGrip.Legs];
        // by itself (the beach's frame: the file's, still): where it is, or where and how fast it left off, and is going
        readonly bool[] own = new bool[CrabGrip.Legs], steps = new bool[CrabGrip.Legs], home = new bool[CrabGrip.Legs];
        readonly Vector3[] footAt = new Vector3[CrabGrip.Legs], stepFrom = new Vector3[CrabGrip.Legs], stepSpeed = new Vector3[CrabGrip.Legs];
        readonly Vector3[] stepTo = new Vector3[CrabGrip.Legs], stepPull = new Vector3[CrabGrip.Legs], footWas = new Vector3[CrabGrip.Legs];
        readonly double[] stepAt = new double[CrabGrip.Legs], stepMid = new double[CrabGrip.Legs];
        readonly float[] stepT = new float[CrabGrip.Legs], ownShare = new float[CrabGrip.Legs], legLong = new float[CrabGrip.Legs];
        readonly float[] inAir = new float[CrabGrip.Legs];       // how far the walk has each through the air now (0: it stands)
        readonly Vector3[] hipOff = new Vector3[CrabGrip.Legs];   // its hip from the body's middle, before the body's turn
        readonly float[] urge = new float[CrabGrip.Legs];
        readonly Quaternion[,] standing = new Quaternion[CrabGrip.Legs, 4];
        Transform[,] legs;
        double feetAt = double.NaN;
        Vector3 fileAt;

        // For a check: how many feet are off the sand now, how many steps it has taken by itself.
        public int FeetUp { get; private set; }
        public int OwnSteps { get; private set; }

        // The body at clock t (the beach's frame, m; its turn): where leg i's foot belongs under it then, and its hip.
        readonly struct Pose
        {
            readonly Quaternion turn;
            public readonly Vector3 At;

            public Pose(BeachCrab crab, double t)
            {
                turn = Quaternion.AngleAxis(-crab.YawAt(t), Vector3.up);
                At = crab.StepAt(t) + crab.LungeAt(t) + new Vector3(0f, 0f, T.CrabShift(t));
            }

            public Vector3 Under(int leg) => turn * CrabGrip.LegSpot(leg) + At;
            public Vector3 Of(Vector3 local) => turn * local + At;
            public Vector3 Back(Vector3 p) => Quaternion.Inverse(turn) * (p - At);
        }

        // The legs' bones, and how each stands in the middle of a step: its joints, how far it reaches from there.
        void FindLegs()
        {
            legs = new Transform[CrabGrip.Legs, 5];
            string[] parts = { "merus", "carpus", "propodus", "dactyl", "tip" };
            for (int i = 0; i < CrabGrip.Legs; i++)
            {
                for (int j = 0; j < 5; j++) legs[i, j] = Bone(CrabGrip.LegBone(i, parts[j]));
                if (!Whole(i)) continue;
                CrabGrip.LegAt(crab.Index, i, 1.0, out _, out float toMid);
                walk.SetTime(1.0 + toMid);
                graph.Evaluate(0f);
                for (int j = 0; j < 4; j++) standing[i, j] = legs[i, j].localRotation;
                legLong[i] = new Chain(legs, i).Longest();
            }
        }

        bool Whole(int i) => legs[i, 0] != null && legs[i, 1] != null && legs[i, 2] != null && legs[i, 3] != null && legs[i, 4] != null;

        // The clip's feet as it has them now, before the shell is pressed; false when nothing is to be done with them.
        bool ClipFeet(double t, float yaw, Vector3 lunge)
        {
            if (CheckShift != 0.0 || !placed)
            {
                feetAt = double.NaN;
                return false;
            }
            fileAt = crab.FileAt(t);
            Quaternion inv = Quaternion.Inverse(transform.parent.rotation), back = Quaternion.AngleAxis(yaw, Vector3.up);
            Vector3 stood = crab.StepAt(t) + lunge;
            for (int i = 0; i < CrabGrip.Legs; i++)
                if (legs[i, 4] != null) footClip[i] = back * (inv * (legs[i, 4].position - fileAt) - stood);
            return true;
        }

        // Whether it does nothing but walk its file at clock t, as far as it knows now (a strike: until it has closed; 12-25:
        // stepping out toward whoever comes: until nobody does).
        bool WalksAt(double t) => CheckQuiet || (crab.Does == BeachCrab.Act.Miss ? t >= crab.DoesAt + CrabGrip.MissT : crab.Does != BeachCrab.Act.Strike)
                                                && (crab.Catch == null || t >= crab.Catch.BackAt) && crab.InFile(t);

        // Where each foot is to be now; false when the clip has them all there already.
        bool Feet(double t)
        {
            float dt = (float)(t - feetAt);
            bool fresh = !(dt > -1e-4f && dt < .25f), off = false, mixed = false;
            feetAt = t;
            bool acts = !WalksAt(t);
            Quaternion inv = Quaternion.Inverse(transform.parent.rotation);
            Vector3 along = new Vector3(0f, 0f, T.CrabShift(t));
            var body = new Pose(crab, t);
            int up = 0, high = FeetUp;
            for (int i = 0; i < CrabGrip.Legs; i++) mixed |= own[i] && !fresh && !acts;
            for (int i = 0; i < CrabGrip.Legs; i++)
            {
                if (!Whole(i)) continue;
                hipOff[i] = body.Back(inv * (legs[i, 0].position - fileAt) + along);
                float was = inAir[i], air = inAir[i] = CrabGrip.LegAt(crab.Index, i, t, out _, out _);
                Vector3 clip = footClip[i] + along;
                if (fresh)
                {
                    own[i] = acts;
                    steps[i] = false;
                    footOff[i] = footNow[i] = Vector3.zero;
                    footAt[i] = footWas[i] = acts ? body.Under(i) : clip;
                    ownShare[i] = acts ? 1f : 0f;
                }
                if (mixed && !(own[i] && steps[i]))
                {
                    // walking again: up with the walk as it lifts this one, or its already where it stands; held down while
                    // too many are up
                    bool lifts = air > 0f && air < Lifting && (own[i] || was <= 0f), goes = high < UpMost;
                    if (lifts && goes) high++;
                    if (own[i] && (lifts ? goes : air <= 0f && (footAt[i] - clip).sqrMagnitude < 1e-4f))
                    {
                        own[i] = false;
                        footNow[i] = footAt[i] - clip;
                        footOff[i] = footNow[i] / (1f - Ease5(air));
                    }
                    else if (!own[i] && lifts && !goes)
                    {
                        own[i] = true;
                        footAt[i] = footWas[i];
                        footAt[i].y = 0f;
                    }
                }
                if (!own[i])
                {
                    // on the clip's beat
                    if (air <= 0f) footOff[i] = footNow[i];
                    else footNow[i] = footOff[i] * (1f - Ease5(air));
                    footAt[i] = clip + footNow[i];
                    if (acts && air <= Lands)
                    {
                        // by itself from here on: where it stands, or on through the air as fast as it goes
                        own[i] = true;
                        if (air > 0f) StepOn(i, t, dt);
                        else footAt[i].y = 0f;
                    }
                }
                else if (steps[i])
                {
                    float s = (float)(t - stepAt[i]) / stepT[i];
                    double land = stepAt[i] + stepT[i];
                    if (home[i] && s < Lands && !WalksAt(land))
                    {
                        // on its way back to the walk, and the next act has begun
                        footAt[i] = Through(i, s);
                        StepOn(i, t, dt);
                    }
                    else
                    {
                        if (s < Settled) stepTo[i] = Vector3.SmoothDamp(stepTo[i], Goal(i, land, stepMid[i], home[i]), ref stepPull[i], .04f, float.MaxValue, Mathf.Max(1e-4f, dt));
                        if (s < 1f) footAt[i] = Through(i, s);
                        else
                        {
                            steps[i] = false;
                            footAt[i] = stepTo[i];
                            footAt[i].y = 0f;
                        }
                    }
                }
                ownShare[i] = Mathf.MoveTowards(ownShare[i], own[i] ? 1f : 0f, fresh ? 0f : Mathf.Max(0f, dt) / PoseT);   // (fresh: dt may be NaN, and would stay in it)
                if (own[i] ? steps[i] : air > 0f) up++;
            }
            up = LiftFeet(t, up);
            FeetUp = up;
            for (int i = 0; i < CrabGrip.Legs; i++)
            {
                footWas[i] = footAt[i];
                off |= own[i] || ownShare[i] > 0f || footNow[i].sqrMagnitude > 1e-7f;
            }
            return off;
        }

        static float Ease5(float k) => k * k * k * (10f + k * (6f * k - 15f));

        // Which feet go now: those the body leaves behind most first, while the ones beside them stand; one whose leg would be
        // too short a moment on, while no more than UpMost are up. Walking again: those that cannot wait for the walk.
        int LiftFeet(double t, int up)
        {
            int stands = 0;
            for (int i = 0; i < CrabGrip.Legs; i++) if (own[i] && !steps[i] && Whole(i)) stands++;
            if (stands == 0) return up;
            bool walks = WalksAt(t);
            Pose ahead = new Pose(crab, t + StepAhead), soon = new Pose(crab, t + MustAhead);
            for (int i = 0; i < CrabGrip.Legs; i++)
            {
                urge[i] = 0f;
                if (!own[i] || steps[i] || !Whole(i)) continue;
                if (walks)
                {
                    urge[i] = Waits(i, t, out float left) ? 0f : 3f - left;
                    continue;
                }
                Vector3 behind = footAt[i] - ahead.Under(i);
                behind.y = 0f;
                float far = (footAt[i] - ahead.Of(hipOff[i])).magnitude / (legLong[i] * NearLength);
                urge[i] = Mathf.Max(behind.magnitude / Comfort, far > 1f ? 1f + (far - 1f) * 5f : 0f);
            }
            for (int n = 0; n < CrabGrip.Legs; n++)
            {
                int i = -1;
                for (int k = 0; k < CrabGrip.Legs; k++) if (urge[k] > 1f && (i < 0 || urge[k] > urge[i])) i = k;
                if (i < 0) break;
                int near = (Up(Beside[i * 2]) ? 1 : 0) + (Up(Beside[i * 2 + 1]) ? 1 : 0);
                bool must = up <= UpMost && (footAt[i] - soon.Of(hipOff[i])).magnitude > legLong[i] * AllLength;
                if (must || walks || up < UpMost && near == 0 || urge[i] > 1.25f && up <= UpMost && near < 2)
                {
                    float takes = Takes(i, t, 1f, out double mid);
                    if (!walks && up >= HurryUp) takes = Hurried(i, t, takes, mid);
                    bool full = (walks || WalksAt(t + takes)) && Busy(i, t, takes) > UpMost;
                    if (full)
                    {
                        takes = Hurried(i, t, takes, mid);
                        full = Busy(i, t, takes) > UpMost;
                    }
                    if (must || !full)
                    {
                        Step(i, t, Vector3.zero, takes, mid);
                        up++;
                    }
                }
                urge[i] = 0f;
            }
            return up;
        }

        // Walking again: whether foot i can stand where it is until the walk lifts it, and how long (s, at most 1) before its
        // leg gets too short. Only its file moves the body then.
        bool Waits(int i, double t, out float left)
        {
            Vector3 leg = footAt[i] - new Pose(crab, t).Of(hipOff[i]);
            float from = T.CrabShift(t);
            for (left = 0f; left < 1f; left += .05f)
            {
                if (inAir[i] <= 0f && CrabGrip.LegAt(crab.Index, i, t + left, out _, out _) > 0f) return true;
                if ((leg - new Vector3(0f, 0f, T.CrabShift(t + left) - from)).magnitude > legLong[i] * AllLength) return false;
            }
            return false;
        }

        // The most of the other feet that will be up at once in the `takes` s from clock t: in steps of their own, or the walk's.
        int Busy(int i, double t, float takes)
        {
            int most = 0;
            for (int n = Mathf.CeilToInt(takes / Look); n >= 0; n--)
            {
                double at = t + Mathf.Min(n * Look, takes);
                int up = 0;
                for (int j = 0; j < CrabGrip.Legs; j++)
                    if (j != i && Whole(j) && (own[j] && steps[j] ? at < stepAt[j] + stepT[j]
                                               : (!own[j] || inAir[j] <= 0f) && CrabGrip.LegAt(crab.Index, j, at, out _, out _) > 0f)) up++;
                most = Mathf.Max(most, up);
            }
            return most;
        }

        bool Up(int i) => own[i] ? steps[i] : footAt[i].y > .02f;

        // Foot i steps from where it is, `takes` s, to where it is to stand with its middle at clock `mid`.
        void Step(int i, double t, Vector3 speed, float takes, double mid)
        {
            stepAt[i] = t;
            stepT[i] = takes;
            stepMid[i] = mid;
            stepFrom[i] = footAt[i];
            stepSpeed[i] = speed;
            stepPull[i] = Vector3.zero;
            home[i] = WalksAt(t + takes);
            stepTo[i] = Goal(i, t + takes, mid, home[i]);
            steps[i] = true;
            OwnSteps++;
        }

        // One in the air goes on through it as fast as it went, by itself from here.
        void StepOn(int i, double t, float dt)
        {
            Vector3 speed = dt > 1e-4f ? Vector3.ClampMagnitude((footAt[i] - footWas[i]) / dt, 8f) : Vector3.zero;
            Step(i, t, speed, Takes(i, t, .75f, out double mid), mid);
        }

        // How long a step of foot i from where it is takes, begun at clock t, and the middle (clock) of its next stand.
        float Takes(int i, double t, float share, out double mid)
        {
            float v = (new Pose(crab, t + .25).Under(i) - new Pose(crab, t).Under(i)).magnitude / .25f, stand = Mathf.Min(.8f, 2f * Comfort / Mathf.Max(v, .05f));
            float takes = Mathf.Clamp(StepShare * stand, StepMin, StepMax);
            for (int n = 0; n < 2; n++)   // a long one takes its time
                takes = Mathf.Max(takes, 1.5f * Way(i, t + takes, t + takes + .5 * Math.Min(stand, .6)) / StepV);
            takes = Mathf.Max(takes * share, StepMin * .8f);
            if (WalksAt(t + takes))   // down with the walk's own foot, if that is in the air then
                for (int n = 0; n <= 20; n++)
                    if (CrabGrip.StandsAt(crab.Index, i, t + takes + .02 * (n + 1), out _))
                    {
                        takes += .02f * n;
                        break;
                    }
            mid = t + takes + .5 * Math.Min(stand, .6);
            return takes;
        }

        // The same step in as little as it can take.
        float Hurried(int i, double t, float takes, double mid) =>
            Mathf.Min(takes, Mathf.Max(StepMin * .8f, 1.5f * Way(i, t + takes, mid) / HurryV));

        // How far (m) foot i has to go to land at clock `land`.
        float Way(int i, double land, double mid)
        {
            Vector3 way = Goal(i, land, mid, WalksAt(land)) - footAt[i];
            way.y = 0f;
            return way.magnitude;
        }

        // Where foot i is to land at clock `land`: where the walk has it stand, if it walks by then (homeward).
        Vector3 Goal(int i, double land, double mid, bool homeward) =>
            homeward && CrabGrip.StandsAt(crab.Index, i, land + .02, out Vector3 spot) ? spot : Land(i, land, mid);

        // Under the body at `mid`, the middle of its next stand, but no further ahead of it at clock `land` than Comfort and well
        // within its leg's reach as it lands and a moment on.
        Vector3 Land(int i, double land, double mid)
        {
            var then = new Pose(crab, land);
            Vector3 to = then.Under(i);
            to += Vector3.ClampMagnitude(new Pose(crab, mid).Under(i) - to, Comfort * .95f);
            for (int n = 0; n < 2; n++)
            {
                if (n == 1) then = new Pose(crab, land + .08);
                Vector3 hip = then.Of(hipOff[i]), way = to - hip;
                float most = legLong[i] * LandLength;
                way.y = 0f;
                most = Mathf.Sqrt(Mathf.Max(.01f, most * most - hip.y * hip.y));
                if (way.sqrMagnitude <= most * most) continue;
                to = hip + way * (most / way.magnitude);
                to.y = 0f;
            }
            return to;
        }

        // Foot i `s` of the way through its step: off as fast as it went, over, and to a stop where it lands; straight up off the
        // sand and straight down onto it, as the walk's go (a foot that skims it slides).
        Vector3 Through(int i, float s)
        {
            float s2 = s * s, s3 = s2 * s;
            Vector3 from = stepFrom[i], way = stepTo[i] - from, p = from + way * (3f * s2 - 2f * s3) + stepSpeed[i] * ((s3 - 2f * s2 + s) * stepT[i]);
            way.y = 0f;
            float high = 4f * StepHigh * Mathf.Min(1f, .35f + way.magnitude / .6f), rise = from.y > .02f || from.y > 0f && stepSpeed[i].y < 0f ? stepSpeed[i].y * stepT[i] : high;   // (one just off the sand: as from it)
            p.y = Mathf.Max(0f, (1f - s) * (from.y + (rise + from.y) * s + (high - 2f * from.y - rise) * s2));
            return p;
        }

        void StandOnFeet()
        {
            Quaternion file = transform.parent.rotation;
            Vector3 along = new Vector3(0f, 0f, T.CrabShift(feetAt));
            for (int i = 0; i < CrabGrip.Legs; i++)
            {
                if (!Whole(i)) continue;
                if (ownShare[i] > 0f)
                    for (int j = 0; j < 4; j++) legs[i, j].localRotation = Quaternion.Slerp(legs[i, j].localRotation, standing[i, j], Mathf.SmoothStep(0f, 1f, ownShare[i]));
                StretchLeg(i, fileAt + file * (own[i] ? footAt[i] - along : footClip[i] + footNow[i]));
            }
        }

        // A leg from its hip to its foot, bent at its joints in its own plane: `deg` at the foot's end, the carpus taking the
        // most of it.
        readonly struct Chain
        {
            const float First = .6f, Second = .75f;   // the shares of the bend by then: .6 at the carpus, .15, .25
            readonly Vector3 a, b, e, f;
            public readonly Vector3 N;
            public readonly float Have;
            public bool Flat => N.sqrMagnitude < 1e-10f;

            public Chain(Transform[,] legs, int i)
            {
                Vector3 hip = legs[i, 0].position, k1 = legs[i, 1].position, k2 = legs[i, 2].position, k3 = legs[i, 3].position, tip = legs[i, 4].position;
                a = k1 - hip;
                b = k2 - k1;
                e = k3 - k2;
                f = tip - k3;
                N = Vector3.Cross(a, tip - hip).normalized;
                Have = (tip - hip).magnitude;
            }

            public Quaternion At(int joint, float deg) => Quaternion.AngleAxis(deg * (joint == 1 ? First : joint == 2 ? Second : 1f), N);
            public Vector3 End(float deg) => a + At(1, deg) * b + At(2, deg) * e + At(3, deg) * f;
            // the way of bending that makes it longer
            public float Longer => End(1f).sqrMagnitude > End(-1f).sqrMagnitude ? 1f : -1f;

            public float Longest()
            {
                if (Flat) return Have;
                float most = Have, way = Longer;
                for (int k = 1; k <= 35; k++)
                {
                    float reach = End(way * 2f * k).magnitude;
                    if (reach < most) break;
                    most = reach;
                }
                return most;
            }
        }

        // The leg bent or straightened at its joints in its own plane until it is as long as it has to be (the merus-carpus
        // joint most), then swung at the hip onto its foot's place.
        void StretchLeg(int i, Vector3 to)
        {
            Transform m = legs[i, 0], c = legs[i, 1], p = legs[i, 2], d = legs[i, 3];
            var leg = new Chain(legs, i);
            Vector3 hip = m.position;
            float want = (to - hip).magnitude, have = leg.Have;
            if (leg.Flat || want < 1e-3f) return;
            float bend = 0f;
            if (Mathf.Abs(want - have) > 1e-4f)
            {
                float way = want > have ? leg.Longer : -leg.Longer, last = have, lo = 0f, hi = 0f;
                for (int k = 1; k <= 20; k++)
                {
                    float deg = way * 5f * k, reach = leg.End(deg).magnitude;
                    if (want > have && reach < last) { hi = lo; break; }   // as long as it gets
                    hi = deg;
                    if (want > have ? reach >= want : reach <= want) break;
                    lo = deg;
                    last = reach;
                }
                for (int k = 0; k < 12 && hi != lo; k++)
                {
                    float mid = (lo + hi) * .5f, reach = leg.End(mid).magnitude;
                    if (want > have ? reach < want : reach > want) lo = mid;
                    else hi = mid;
                }
                bend = hi;
            }
            Quaternion swing = Quaternion.FromToRotation(leg.End(bend), to - hip);
            Quaternion rm = m.rotation, rc = c.rotation, rp = p.rotation, rd = d.rotation;
            m.rotation = swing * rm;
            c.rotation = swing * leg.At(1, bend) * rc;
            p.rotation = swing * leg.At(2, bend) * rp;
            d.rotation = swing * leg.At(3, bend) * rd;
        }

        double Held(int input, double s) => Math.Max(0.0, Math.Min(s, gestureClips[input].GetAnimationClip().length));

        float Length(string clip) => clip != null && clips.TryGetValue(clip, out var c) ? c.length : 0f;

        bool Build()
        {
            if (!clips.TryGetValue("AN_Crab_Walk" + ((crab.Index % Crabs + Crabs) % Crabs), out var walkClip)) return false;
            var animator = model.GetComponent<Animator>();
            if (animator == null) animator = model.gameObject.AddComponent<Animator>();
            animator.runtimeAnimatorController = null;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.enabled = true;
            graph = PlayableGraph.Create("RM crab " + crab.Index);
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            var output = AnimationPlayableOutput.Create(graph, "crab", animator);
            layers = AnimationLayerMixerPlayable.Create(graph, 2);
            walk = AnimationClipPlayable.Create(graph, walkClip);
            walk.SetApplyFootIK(false);
            graph.Connect(walk, 0, layers, 0);
            layers.SetInputWeight(0, 1f);
            var names = new List<string>();
            foreach (var name in clips.Keys) if (!name.StartsWith("AN_Crab_Walk", StringComparison.Ordinal)) names.Add(name);
            names.Sort(StringComparer.Ordinal);
            gestures = AnimationMixerPlayable.Create(graph, names.Count);
            for (int i = 0; i < names.Count; i++)
            {
                var p = AnimationClipPlayable.Create(graph, clips[names[i]]);
                p.SetApplyFootIK(false);
                graph.Connect(p, 0, gestures, i);
                gestures.SetInputWeight(i, 0f);
                gestureClips.Add(p);
                inputOf[names[i]] = i;
            }
            graph.Connect(gestures, 0, layers, 1);
            layers.SetInputWeight(1, 0f);
            layers.SetLayerMaskFromAvatarMask(1, Mask());
            output.SetSourcePlayable(layers);
            graph.Play();
            FindLegs();
            var layer = new List<Transform>();
            foreach (var name in Masked) if (Bone(name) != null) layer.Add(Bone(name));
            claws = layer.ToArray();
            turnLast = new Quaternion[claws.Length];
            turnBefore = new Quaternion[claws.Length];
            turnWas = new Quaternion[claws.Length];
            turnNow = new Quaternion[claws.Length];
            turnLeft = new Vector3[claws.Length];
            leftRate = new Vector3[claws.Length];
            return true;
        }

        // every transform of the model, on only for the claws, the eyestalks and the mouth parts (the clips key every
        // bone: unmasked, a gesture would hold the legs at rest)
        AvatarMask Mask()
        {
            var all = model.GetComponentsInChildren<Transform>(true);
            var mask = new AvatarMask { transformCount = all.Length };
            for (int i = 0; i < all.Length; i++)
            {
                mask.SetTransformPath(i, PathOf(all[i]));
                mask.SetTransformActive(i, Masked.Contains(all[i].name));
            }
            return mask;
        }

        string PathOf(Transform t)
        {
            if (t == model) return "";
            string path = t.name;
            for (var p = t.parent; p != null && p != model; p = p.parent) path = p.name + "/" + path;
            return path;
        }

        // the pawns this PC sees: one near the front raises the claws until none is
        void Sense(double t)
        {
            var frame = crab.transform;
            float nearest = float.MaxValue, side = 0f;
            Vector3 front = frame.TransformPoint(new Vector3(DisplayAhead, T.CrabH * .5f, 0f));
            foreach (var one in MenagerieReach.Launchables(front, new Vector3(DisplayOut, 1.6f, DisplayOut), frame.rotation))
            {
                Vector3 p = frame.InverseTransformPoint(one.LaunchFrom);
                float d = new Vector2(p.x - DisplayAhead, p.z).magnitude;
                if (d < nearest) { nearest = d; side = p.z; }
            }
            // (one that only brushes by: the claws come down from as high as they got, and go up again from where they are)
            float up = Length(Ups[showSide]), down = Length(Downs[showSide]);
            if (show != Show.Up && nearest <= DisplayIn)
            {
                float left = show == Show.Down && down > 0f ? 1f - Mathf.Clamp01((float)(t - showAt) / down) : 0f;
                if (left <= 0f)
                {
                    int n = (int)Math.Floor(t / T.CrabCycle);
                    showSide = MixHash(crab.Index, n, 6) >= BothShare ? 2 : side > 0f ? 0 : 1;
                }
                show = Show.Up;
                showAt = t - left * up;
            }
            else if (show == Show.Up && nearest > DisplayOut)
            {
                float got = up > 0f ? Mathf.Clamp01((float)(t - showAt) / up) : 1f;
                show = Show.Down;
                showAt = t - (1f - got) * down;
            }
            else if (show == Show.Down && t - showAt >= down) show = Show.None;
        }

        // what the gesture layer plays now and since when (clock time), or null
        void Want(double t, bool grip, out string clip, out double at)
        {
            if (busyAt > t) busyAt = double.NegativeInfinity;   // (a clock set back)
            if (grip || show != Show.None)
            {
                busyAt = t;
                clip = grip ? crab.Clip : (show == Show.Up ? Ups : Downs)[showSide];
                at = grip ? crab.DoesAt : showAt;
                return;
            }
            int n = (int)Math.Floor(t / T.CrabCycle);
            if (n != cachedN)
            {
                cachedN = n;
                for (int s = 0; s < Slots.Length; s++)
                {
                    slotClip[s] = Pick(crab.Index, n, s, out double start);
                    slotAt[s] = n * (double)T.CrabCycle + start;
                }
            }
            for (int s = 0; s < Slots.Length; s++)
                if (slotClip[s] != null && t >= slotAt[s] && t < slotAt[s] + Length(slotClip[s]) && slotAt[s] > busyAt)
                {
                    clip = slotClip[s];
                    at = slotAt[s];
                    return;
                }
            clip = null;
            at = 0.0;
        }

        // ---- the gestures' hash, as rm_anim_crab_acts.py has it (NOTES.md 'Unity 클립': the same numbers on every PC)

        // FNV-1a over each int's 4 little-endian bytes, then murmur3's fmix32; in [0, 1)
        internal static double MixHash(int a, int b, int c) => Finish(Bytes(Bytes(Bytes(2166136261u, a), b), c));

        static double MixHash(int a, int b, int c, int d) => Finish(Bytes(Bytes(Bytes(Bytes(2166136261u, a), b), c), d));

        static uint Bytes(uint h, int x)
        {
            unchecked
            {
                for (int i = 0; i < 4; i++)
                {
                    h ^= (uint)((x >> (8 * i)) & 0xFF);
                    h *= 16777619u;
                }
                return h;
            }
        }

        static double Finish(uint h)
        {
            unchecked
            {
                h ^= h >> 16;
                h *= 0x85EBCA6Bu;
                h ^= h >> 13;
                h *= 0xC2B2AE35u;
                h ^= h >> 16;
                return (h >> 8) / 16777216.0;
            }
        }

        static string BasePick(int crab, int n, int slot)
        {
            if (MixHash(crab, n, slot, 1) >= PAct) return null;
            double u = MixHash(crab, n, slot, 2), acc = 0.0;
            foreach (var a in Acts)
            {
                acc += a.w;
                if (u < acc) return a.name;
            }
            return Acts[Acts.Length - 1].name;
        }

        static string PickName(int crab, int n, int slot, int depth = 6)
        {
            string name = BasePick(crab, n, slot);
            if (name == null) return null;
            // a chorus: all four gesture in this slot -> all four do crab 0's
            bool all = true;
            for (int k = 0; k < Crabs; k++)
                if (BasePick(k, n, slot) == null) { all = false; break; }
            if (all) return BasePick(0, n, slot);
            // never its own gesture of the slot before: then one of the other two, by their weights
            int pn = slot > 0 ? n : n - 1, ps = slot > 0 ? slot - 1 : Slots.Length - 1;
            if (depth > 0 && PickName(crab, pn, ps, depth - 1) == name)
            {
                double sum = 0.0;
                foreach (var a in Acts) if (a.name != name) sum += a.w;
                double u = MixHash(crab, n, slot, 5) * sum, acc = 0.0;
                string last = null;
                foreach (var a in Acts)
                    if (a.name != name)
                    {
                        acc += a.w;
                        last = a.name;
                        if (u < acc) return a.name;
                    }
                return last;
            }
            return name;
        }

        // the crab's gesture in slot `slot` of cycle n: its clip and start (s into the cycle), or null
        static string Pick(int crab, int n, int slot, out double start)
        {
            start = 0.0;
            string name = PickName(crab, n, slot);
            if (name == null) return null;
            var (lo, hi) = Slots[slot];
            start = lo + (hi - lo) * MixHash(crab, n, slot, 3);
            switch (name)
            {
                case "feed": return MixHash(crab, n, slot, 4) < .5 ? "AN_Crab_Feed_L" : "AN_Crab_Feed_R";
                case "look": return "AN_Crab_Look";
                default:
                {
                    // a claw at a neighbour: crab k's left is crab k + 1
                    string side = crab == 0 ? "L" : crab == Crabs - 1 ? "R" : MixHash(crab, n, slot, 4) < .5 ? "L" : "R";
                    // two neighbours both sparring face each other and start together: pairs 0-1 and 2-3 first, then 1-2
                    bool taken0 = false, taken1 = false, taken2 = false, taken3 = false;
                    foreach (var (a, b) in new[] { (0, 1), (2, 3), (1, 2) })
                    {
                        bool ta = a == 0 ? taken0 : a == 1 ? taken1 : a == 2 ? taken2 : taken3;
                        bool tb = b == 0 ? taken0 : b == 1 ? taken1 : b == 2 ? taken2 : taken3;
                        if (ta || tb || PickName(a, n, slot) != "spar" || PickName(b, n, slot) != "spar") continue;
                        foreach (int k in new[] { a, b })
                            switch (k) { case 0: taken0 = true; break; case 1: taken1 = true; break; case 2: taken2 = true; break; default: taken3 = true; break; }
                        if (crab == a || crab == b)
                        {
                            side = crab == a ? "L" : "R";
                            start = lo + (hi - lo) * MixHash(a, n, slot, 3);
                        }
                    }
                    return "AN_Crab_Spar_" + side;
                }
            }
        }
    }
}
