using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using Over = ChessFight.PawnRush.OrangutanBody.Over;
using T = ChessFight.PawnRush.RoyalMenagerieTimes;

namespace ChessFight.PawnRush
{
    // An orangutan's picture (R1121; 12-22, the user: "평소에 가만히 있는게 아니라 제자리에서 다리 손 몸 웃기게 움직이면서 ... 손가락
    // 움직임도 다 계산해서 자연스럽게 해"): the moves its body strings together (OrangutanBody), drawn from the clip made for each
    // - ArtSource/PawnRush/RoyalMenagerieModels/animals/orangutan/NOTES.md 'Unity 클립': rm_orang_moves.py, rm_orang_acts.py,
    // baked by rm_bake_orangutan_moves.py - sampled at the body's own times, never played. In the clips its feet, fists and
    // fingers are worked out against the floor, the riser beside it, its own body and the floor it carries people on
    // (RoyalMenagerieTimes.HandAt, the same numbers), and its root walks: the pivot stands where a move starts.
    // A move ends in the pose the next begins in. One left off half way is not faded into the next (two poses mixed take the
    // hands through the body and each other): what it was let go of in - how far each part was off the new move's pose at that
    // moment, and how fast - dies away on top of the new move (LetOf, Carry). The trunk joint by joint; a foot, or a hand that
    // is about there already, from where it stands; a hand far off as one arm, straight to where the new move first puts it
    // down, the fingers round in front and never the way that would wind the wrist up. The same as animals/orangutan/check/
    // orang_over.py works out, where every act left off at every tenth of a second is measured: change both.
    [DefaultExecutionOrder(1090)]
    public sealed class OrangutanMotion : MonoBehaviour
    {
        static readonly int Moves = T.OrangFor.Length;

        public static bool PoseUnseen;                            // a check poses it whether or not a camera sees it
        public static Action<OrangutanMotion, double> Posed;      // a check's: called each time it has been posed, with the clock time drawn

        OrangutanBody ape;
        Transform model, pivot, frame;                            // the frame: its home, right, up and ahead in metres
        Renderer[] drawn = Array.Empty<Renderer>();
        AnimationClip[] clips = Array.Empty<AnimationClip>();     // one a move
        Transform[] bones = Array.Empty<Transform>();
        Quaternion[] rest = Array.Empty<Quaternion>();

        PlayableGraph graph;
        AnimationMixerPlayable mixer;
        AnimationClipPlayable[] players = Array.Empty<AnimationClipPlayable>();
        int on = -1;                                              // the player that shows
        OrangutanBody.Leg shown;
        float into;

        public OrangutanBody Ape => ape;
        public Transform Model => model;
        public int Clips { get; private set; }
        public bool Live { get; private set; }
        public float Swing { get; private set; }      // the most any bone has turned from its rest (degrees)
        public string SwingBone { get; private set; }
        public string Now => Live ? shown.Move + " " + into.ToString("0.00", CultureInfo.InvariantCulture) + " s" : "-";
        public readonly SortedSet<string> Played = new SortedSet<string>(StringComparer.Ordinal);

        public void Configure(OrangutanBody body, Transform m, AnimationClip[] all)
        {
            ape = body;
            model = m;
            pivot = m.parent;
            frame = pivot.parent;
            // the model looks along its own +z: the shoulders' guess (RoyalMenagerieDressing.Animal) to the nearest quarter turn
            pivot.localRotation = Quaternion.Euler(0f, Mathf.Round(pivot.localEulerAngles.y / 90f) * 90f, 0f);
            var named = RoyalMenagerieDressing.ClipsNamed(all, "AN_Orangutan_");
            clips = new AnimationClip[Moves];
            for (int i = 0; i < Moves; i++)
                if (named.TryGetValue("AN_Orangutan_" + (T.OrangMove)i, out clips[i])) Clips++;
            drawn = m.GetComponentsInChildren<Renderer>(true);
            foreach (var r in drawn)
                if (r is SkinnedMeshRenderer skin) Widen(skin);
            // the rest each bone's turn is measured from (the check's): its bind pose, not the take it came in posed by
            var restOf = MenagerieRest.Local(MenagerieRest.Full(m));
            bones = new Transform[restOf.Count];
            rest = new Quaternion[restOf.Count];
            int at = 0;
            foreach (var kv in restOf) { bones[at] = kv.Key; rest[at] = kv.Value; at++; }
        }

        // Its culling box holds it however it stands: arms up, on its back, or walked to its squares.
        static void Widen(SkinnedMeshRenderer skin)
        {
            var box = skin.localBounds;
            var root = skin.rootBone != null ? skin.rootBone : skin.transform;
            float metre = 1f / Mathf.Max(1e-4f, Mathf.Abs(root.lossyScale.x));
            box.Expand(4f * metre);
            skin.localBounds = box;
        }

        void OnDestroy()
        {
            if (graph.IsValid()) graph.Destroy();
        }

        void LateUpdate()
        {
            if (ape == null || model == null || Clips < Moves || ape.Legs == 0) return;
            // the trunk's and the hands' interpolated poses are one physics step behind the clock: the model keeps to that time
            double t = ape.Clock - Time.fixedDeltaTime;
            int newest = ape.Newest(t);
            var leg = ape[newest];
            pivot.localPosition = new Vector3(0f, 0f, T.OrangAt(leg.At));
            bool seen = PoseUnseen;
            if (!seen) foreach (var r in drawn) if (r != null && r.isVisible) { seen = true; break; }
            if (!seen || !graph.IsValid() && !Build()) return;
            Show(newest, t);
            if (!Live || shown.Move != leg.Move) Played.Add(leg.Move.ToString());
            shown = leg;
            into = leg.Clip(t);
            Live = true;
            if (PoseUnseen)
                for (int i = 0; i < bones.Length; i++)
                {
                    float a = Quaternion.Angle(rest[i], bones[i].localRotation);
                    if (a > Swing) { Swing = a; SwingBone = bones[i].name; }
                }
            Posed?.Invoke(this, t);
        }

        bool Build()
        {
            if (!Bones()) return false;
            var animator = model.GetComponent<Animator>();
            if (animator == null) animator = model.gameObject.AddComponent<Animator>();
            animator.runtimeAnimatorController = null;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.enabled = true;
            graph = PlayableGraph.Create("RM orangutan " + ape.Orang);
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            var output = AnimationPlayableOutput.Create(graph, "orangutan", animator);
            players = new AnimationClipPlayable[Moves];
            mixer = AnimationMixerPlayable.Create(graph, players.Length);
            for (int i = 0; i < players.Length; i++)
            {
                players[i] = AnimationClipPlayable.Create(graph, clips[i]);
                players[i].SetApplyFootIK(false);
                graph.Connect(players[i], 0, mixer, i);
                mixer.SetInputWeight(i, 0f);
            }
            output.SetSourcePlayable(mixer);
            graph.Play();
            on = -1;
            return true;
        }

        // ------------------------------------------------------------------ its bones, and one pose of them

        const int Trunk = 9, Side = 19, Count = Trunk + 2 * Side;   // a side: 4 of its leg, 3 of its arm, 12 of its fingers
        const int Thigh = 0, Upper = 4, Fingers = 7;
        static readonly string[] TrunkNames = { "root", "hips", "spine_01", "spine_02", "spine_03", "neck_01", "head", "clavicle_l", "clavicle_r" };
        static readonly string[] SideNames =
        {
            "thigh", "calf", "foot", "ball", "upperarm", "lowerarm", "hand",
            "thumb_01", "thumb_02", "thumb_03", "index_01", "index_02", "index_03", "middle_01", "middle_02", "middle_03", "ring_01", "ring_02", "ring_03",
        };
        // the fingers' flesh about their bones, and the last bone's length (its left, its right): rm_orang_rig.py's
        static readonly float[] Pad = { .20f, .22f, .24f, .22f };
        static readonly float[] TipOf = { .480f, .296f, .356f, .263f, .450f, .298f, .340f, .271f };

        readonly Transform[] b = new Transform[Count];
        readonly Vector3[] tips = new Vector3[8];       // each finger's tip in its last bone
        float rootMetre = 1f, hipsMetre = 1f;           // a metre in the root's and the hips' own places

        static int Of(int side, int part) => Trunk + side * Side + part;     // side 0 its left, 1 its right

        bool Bones()
        {
            var named = new Dictionary<string, Transform>(StringComparer.Ordinal);
            foreach (var x in model.GetComponentsInChildren<Transform>(true)) if (!named.ContainsKey(x.name)) named[x.name] = x;
            for (int i = 0; i < Count; i++)
            {
                string name = i < Trunk ? TrunkNames[i] : SideNames[(i - Trunk) % Side] + (i < Trunk + Side ? "_l" : "_r");
                if (!named.TryGetValue(name, out b[i])) return false;
            }
            for (int side = 0; side < 2; side++)
                for (int f = 0; f < 4; f++)
                    tips[4 * side + f] = b[Of(side, Fingers + 3 * f + 2)].localPosition.normalized * (TipOf[4 * side + f] - .05f);   // on along the finger
            rootMetre = Mathf.Abs(frame.lossyScale.x / b[0].parent.lossyScale.x);
            hipsMetre = Mathf.Abs(frame.lossyScale.x / b[1].parent.lossyScale.x);
            return true;
        }

        // Every bone's turn in its parent, and its place and turn in the frame.
        sealed class Shot
        {
            public readonly Quaternion[] Turn = new Quaternion[Count], Lies = new Quaternion[Count];
            public readonly Vector3[] At = new Vector3[Count];
            public Vector3 Root, Hips;                   // these two's places in their parents
        }

        readonly Shot own = new Shot(), was = new Shot(), was0 = new Shot(), next = new Shot(), next0 = new Shot(), down = new Shot();

        void Read(Shot s)
        {
            Quaternion back = Quaternion.Inverse(frame.rotation);
            for (int i = 0; i < Count; i++)
            {
                s.Turn[i] = b[i].localRotation;
                b[i].GetPositionAndRotation(out Vector3 p, out Quaternion q);
                s.At[i] = frame.InverseTransformPoint(p);
                s.Lies[i] = back * q;
            }
            s.Root = b[0].localPosition;
            s.Hips = b[1].localPosition;
        }

        Vector3 Where(int bone) => frame.InverseTransformPoint(b[bone].position);

        // An arm or a leg in a pose: shoulder, elbow, wrist (hip, knee, ankle), the way it bends, how its three bones lie.
        struct Limb
        {
            public Vector3 S, E, W, Bend;
            public Quaternion Up, Low, End;

            public Limb(Shot s, int first)
            {
                S = s.At[first]; E = s.At[first + 1]; W = s.At[first + 2];
                Up = s.Lies[first]; Low = s.Lies[first + 1]; End = s.Lies[first + 2];
                Vector3 u = (W - S).normalized, e = E - S;
                Bend = (e - u * Vector3.Dot(e, u)).normalized;
            }

            public float Reach => (W - S).magnitude;
            public Quaternion Line => Quaternion.LookRotation(W - S, Bend);
            // its two bones' turns in the frames of their line and of the plane it bends in
            public Quaternion UpIn => Quaternion.Inverse(Quaternion.LookRotation(E - S, Vector3.Cross(W - S, Bend))) * Up;
            public Quaternion LowIn => Quaternion.Inverse(Quaternion.LookRotation(W - E, Vector3.Cross(W - S, Bend))) * Low;
        }

        // ------------------------------------------------------------------ a move, and what is left of the one before on top of it

        // Poses it as the leg `k` back has it at clock time t.
        void Show(int k, double t)
        {
            var leg = ape[k];
            float u = Mathf.Max(0f, (float)(t - leg.Seen));
            var let = leg.Over != Over.None && k + 1 < ape.Legs && u < OrangutanOver.Gone(leg) ? LetOf(k) : null;
            Own(leg, t, let != null ? own : null);
            if (let != null) Carry(let, u, own);
        }

        // Poses it as its clip has it at clock time t.
        void Own(in OrangutanBody.Leg leg, double t, Shot s)
        {
            pivot.localPosition = new Vector3(0f, 0f, T.OrangAt(leg.At));
            int i = (int)leg.Move;
            if (on != i)
            {
                if (on >= 0) mixer.SetInputWeight(on, 0f);
                mixer.SetInputWeight(i, 1f);
                on = i;
            }
            players[i].SetTime(Math.Min(leg.Clip(t), clips[i].length));
            graph.Evaluate(0f);
            if (s != null) Read(s);
        }

        sealed class Part
        {
            public Dying Line, At, End;                  // the line from its joint to its end with the way it bends; its end's place, and turn
            public Dying Toes;                           // a leg's
            public float Flat;                           // how far its foot has to go over the floor
            public bool Far, To;                         // an arm's: it goes as one arm; to where the move first puts its hand down (Down)
            public float Land;                           // over by then
            public Limb Down;
            public Vector3 Round;                        // the fingers' turn round in front, half way
            public float Swing;                          // its right arm's: how far it swings in ahead of its shoulder, half way (rad)
            public readonly float[] Aside = new float[Looks + 4], Over = new float[Looks + 4];   // and how much further in, or higher, its hand goes by the step beside it
            public Dying Reach, Roll;                    // x only: how much further it reached, how much more its forearm was rolled
            public readonly Dying[] Fingers = new Dying[12];
            public readonly Quaternion[] DownFingers = new Quaternion[12];
        }

        sealed class Let
        {
            public int Number = -1;                      // the leg it goes over to
            public Quaternion Root;                      // that one's own root at the moment
            public Dying RootAt, HipsAt;
            public readonly Dying[] Trunk = new Dying[OrangutanMotion.Trunk];
            public readonly Part[] Legs = { new Part(), new Part() }, Arms = { new Part(), new Part() };
        }

        readonly Let[] lets = { new Let(), new Let(), new Let(), new Let() };

        const float PerFrame = 60f;                      // what it was let go of in, and that a sixtieth of a second before
        const float FastTurn = 10f, FastLine = 6f, FastPlace = 8f, FastBody = 6f, FastRoll = 8f;   // the most of the speed it takes along (rad/s, m/s)
        const float FarPlace = .5f, FarTurn = .8f;       // a hand further off than this (m, rad) goes as one arm
        const float Longest = 2.7f, Shorter = .4f;       // an arm on its way: reaches no further, and is drawn in this much half way (m)
        const float LeadOut = .25f;                      // and its left leads outward (rad)
        const float RoundOut = .5f, RoundAhead = .6f;    // where the fingers point half way: at least this much out (its left) and ahead
        const float WristMost = 1.75f, WristMuch = .6f;  // rad
        const int Looks = 8;                             // its right hand's way by the step beside it is looked at so often
        const float SwingMost = .9f, Thick = .3f;        // rad; its fingers' flesh about their bones (m)

        // Worked out once, when the leg `k` back first shows.
        Let LetOf(int k)
        {
            var leg = ape[k];
            var let = lets[leg.Number & 3];
            if (let.Number == leg.Number) return let;
            // the first asks for the older leg's own (which uses these poses too) before it is kept
            Show(k + 1, leg.Seen - 1.0 / PerFrame);
            Read(was0);
            Show(k + 1, leg.Seen);
            Read(was);
            Own(leg, leg.Seen - 1.0 / PerFrame, next0);
            Own(leg, leg.Seen, next);
            float body = OrangutanOver.Body(leg.Over), head = OrangutanOver.Head(leg.Over), arms = OrangutanOver.Arms(leg.Over), fingers = OrangutanOver.Fingers(leg.Over);
            bool comes = leg.Over == Over.Come || leg.Over == Over.Swap;
            let.Root = next.Lies[0];
            Quaternion back = Quaternion.Inverse(next0.Lies[0] * Quaternion.Inverse(next.Lies[0]));   // its own root's turn in that sixtieth taken off
            for (int i = 0; i < Trunk; i++)
                let.Trunk[i] = Turning(Off(was.Turn[i], next.Turn[i]), Off(was0.Turn[i], next0.Turn[i]), FastTurn, i == 5 || i == 6 ? head : body);
            let.RootAt = Placing(was.Root - next.Root, was0.Root - next0.Root, FastBody * rootMetre, body);
            let.HipsAt = Placing(was.Hips - next.Hips, was0.Hips - next0.Hips, FastBody * hipsMetre, body);
            for (int side = 0; side < 2; side++)
            {
                float outward = side == 0 ? -1f : 1f;
                int f = Of(side, Thigh), h = Of(side, Upper);
                Limb a = new Limb(was, f), a0 = new Limb(was0, f), n = new Limb(next, f), n0 = new Limb(next0, f);
                var limb = let.Legs[side];
                limb.Line = Turning(Off(a.Line, n.Line), back * Off(a0.Line, n0.Line), FastLine, body);
                limb.At = Placing(a.W - n.W, back * (a0.W - n0.W), FastPlace, body);
                limb.End = Turning(Off(a.End, n.End), back * Off(a0.End, n0.End), FastTurn, body);
                limb.Toes = Turning(Off(was.Turn[f + 3], next.Turn[f + 3]), Off(was0.Turn[f + 3], next0.Turn[f + 3]), FastTurn, body);
                limb.Flat = new Vector2(a.W.x - n.W.x, a.W.z - n.W.z).magnitude;

                a = new Limb(was, h); a0 = new Limb(was0, h); n = new Limb(next, h); n0 = new Limb(next0, h);
                var arm = let.Arms[side];
                arm.Far = (a.W - n.W).magnitude > FarPlace || Off(a.End, n.End).magnitude > FarTurn;
                arm.To = arm.Far && comes;
                arm.Land = arms;
                arm.Round = Vector3.zero;
                arm.At = Placing(a.W - n.W, back * (a0.W - n0.W), FastPlace, arms);
                var way = new Way { S = n.S, Line1 = n.Line, W = n.W, End = n.End, LowIn = n.LowIn, Reach = a.Reach, A = (a.E - a.S).magnitude, C = (a.W - a.E).magnitude };
                Vector3 x;
                if (arm.To)
                {
                    arm.Land = Mathf.Max(OrangutanOver.Soonest, (float)(leg.Since - leg.Seen) + T.OrangLands(leg.Move, side));
                    Own(leg, leg.Seen + arm.Land, down);
                    n = arm.Down = new Limb(down, h);
                    Array.Copy(down.Turn, h + 3, arm.DownFingers, 0, 12);
                    way.S = a.S; way.W = n.W; way.End = n.End; way.LowIn = n.LowIn;
                    way.Line1 = Quaternion.LookRotation(n.W - a.S, n.Bend);
                    way.Off = Outside(Off(a.Line, way.Line1), way.Line1 * Vector3.forward, outward);
                    arm.Line = Turning(way.Off, Off(a0.Line, way.Line1), FastLine, arm.Land);
                    float roll = RolledOff(a, n);
                    arm.Roll = Placing(new Vector3(roll, 0f), new Vector3(roll - Wrap(roll - RolledOff(a0, n)), 0f), FastRoll, arm.Land);
                    way.Roll = roll;
                    x = Unwound(Off(a.End, n.End), way);
                    arm.End = Turning(x, Off(a0.End, n.End), FastTurn, arm.Land);
                    Vector3 d = Dying.Exp(x * .5f) * (down.At[Of(side, Fingers + 6)] - down.At[h + 2]).normalized;
                    Vector3 round = Between(d, new Vector3(outward * Mathf.Max(outward * d.x, side == 0 ? RoundOut : 0f), d.y, Mathf.Max(d.z, RoundAhead)).normalized);
                    for (float much = 1f; much > .1f; much -= .25f)
                        if (Wrist(x, round * much, way) < WristMost) { arm.Round = round * much; break; }
                    arm.Reach = Placing(new Vector3(a.Reach, 0f), new Vector3(a0.Reach, 0f), FastBody, arm.Land);
                }
                else
                {
                    way.Off = Off(a.Line, n.Line);
                    arm.Line = Turning(way.Off, back * Off(a0.Line, n0.Line), FastLine, arms);
                    float roll = RolledOff(a, n);
                    arm.Roll = Placing(new Vector3(roll, 0f), new Vector3(roll - Wrap(roll - RolledOff(a0, n0)), 0f), FastRoll, arms);
                    way.Roll = roll;
                    x = Off(a.End, n.End);
                    if (arm.Far) x = Unwound(x, way);
                    arm.End = Turning(x, back * Off(a0.End, n0.End), FastTurn, arms);
                    arm.Reach = Placing(new Vector3(a.Reach - n.Reach, 0f), new Vector3(a0.Reach - n0.Reach, 0f), FastBody, arms);
                }
                for (int j = 0; j < 12; j++)
                    arm.Fingers[j] = arm.To ? Turning(Off(was.Turn[h + 3 + j], arm.DownFingers[j]), Off(was0.Turn[h + 3 + j], arm.DownFingers[j]), FastTurn, arm.Land * .85f)
                                            : Turning(Off(was.Turn[h + 3 + j], next.Turn[h + 3 + j]), Off(was0.Turn[h + 3 + j], next0.Turn[h + 3 + j]), FastTurn, fingers);
            }
            Beside(let, leg);
            let.Number = leg.Number;
            return let;
        }

        readonly Shot[] looks = new Shot[Looks - 1];
        readonly float[] aside = new float[Looks + 1], over = new float[Looks + 1];

        // Its right hand goes there by the side of the next step up: how far it would be in that on its way, and the way round it.
        void Beside(Let let, in OrangutanBody.Leg leg)
        {
            var arm = let.Arms[1];
            int upper = Of(1, Upper);
            arm.Swing = 0f;
            Array.Clear(arm.Aside, 0, arm.Aside.Length);
            Array.Clear(arm.Over, 0, arm.Over.Length);
            for (int i = 1; i < Looks; i++) Own(leg, leg.Seen + arm.Land * i / Looks, looks[i - 1] ??= new Shot());
            float swing = 0f;
            for (int i = 1; i < Looks && arm.To; i++)             // an arm far off swings in ahead of its shoulder first
            {
                float s = (float)i / Looks;
                if (Dying.Bump(s) <= .4f) continue;
                Carry(let, arm.Land * s, looks[i - 1]);
                InTheStep(out float a, out float o);
                Vector3 d = Where(upper + 2) - Where(upper);
                swing = Mathf.Max(swing, Mathf.Max(a, o) / Mathf.Max(new Vector2(d.x, d.z).magnitude, .8f));
            }
            arm.Swing = Mathf.Min(SwingMost, swing);
            for (int i = 1; i < Looks; i++)
            {
                Carry(let, arm.Land * i / Looks, looks[i - 1]);
                InTheStep(out aside[i], out over[i]);
            }
            for (int i = 1; i < Looks; i++)                       // the most of every three next to each other
            {
                arm.Aside[i + 1] = Mathf.Max(aside[i - 1], Mathf.Max(aside[i], aside[i + 1]));
                arm.Over[i + 1] = Mathf.Max(over[i - 1], Mathf.Max(over[i], over[i + 1]));
            }
        }

        // How far its right hand, as it stands, is in the side of the next step up: how far it is to be further in, or higher (one of them is 0).
        void InTheStep(out float a, out float o)
        {
            float most = 0f, up = 0f;
            Look(Where(Of(1, Upper + 2)));
            for (int f = 0; f < 4; f++)
            {
                int q = Of(1, Fingers + 3 * f);
                Vector3 last = Where(q + 2);
                Look(Where(q));
                Look(Where(q + 1));
                Look(last);
                Look(last + Quaternion.Inverse(frame.rotation) * b[q + 2].rotation * tips[4 + f]);
            }
            a = most < up ? most : 0f;
            o = most < up ? 0f : up;

            void Look(Vector3 p)
            {
                float far = T.HomeR - p.z, into = (Mathf.Atan2(p.x, far) - T.OrangEdge * Mathf.Deg2Rad) * Mathf.Sqrt(p.x * p.x + far * far) + Thick;
                if (into <= 0f || p.y - Thick >= T.StepUp) return;
                most = Mathf.Max(most, into);
                up = Mathf.Max(up, T.StepUp + Thick - p.y);
            }
        }

        // What it was let go of in, u seconds ago, on top of the pose it stands in now (`own`).
        void Carry(Let let, float u, Shot own)
        {
            Quaternion y = own.Lies[0] * Quaternion.Inverse(let.Root), back = Quaternion.Inverse(y);   // carried round with the move's own root
            for (int i = 0; i < Trunk; i++) b[i].localRotation = let.Trunk[i].Turn(u) * own.Turn[i];
            b[0].localPosition = own.Root + let.RootAt.At(u);
            b[1].localPosition = own.Hips + let.HipsAt.At(u);
            for (int side = 0; side < 2; side++)
            {
                int f = Of(side, Thigh), h = Of(side, Upper);
                var part = let.Legs[side];
                var n = new Limb(own, f);
                Vector3 to = n.W + y * part.At.At(u);
                if (part.Flat > .15f) to.y += Mathf.Min(.35f, part.Flat * .5f) * Dying.Bump(u / part.At.Over);   // a foot is lifted over, not slid
                Set(f, Where(f), to, y * part.Line.Turn(u) * back * n.Line * Vector3.up, n, 0f, y * part.End.Turn(u) * back * n.End);
                b[f + 3].localRotation = part.Toes.Turn(u) * own.Turn[f + 3];

                part = let.Arms[side];
                bool there = !part.To || u >= part.Land;
                n = there ? new Limb(own, h) : part.Down;
                float s = u / part.Land, bump = Dying.Bump(s);
                Vector3 shoulder = Where(h), wrist, bend;
                Quaternion end;
                if (part.To)
                {
                    Vector3 d = n.W - shoulder;
                    Quaternion lead = side == 0 ? Quaternion.AngleAxis(-LeadOut * Mathf.Rad2Deg * bump, Vector3.forward) : Quaternion.AngleAxis(-part.Swing * Mathf.Rad2Deg * bump, Vector3.up);
                    Quaternion line = lead * part.Line.Turn(u) * Quaternion.LookRotation(d, n.Bend);
                    float all = d.magnitude, most = Mathf.Min(all, Longest);
                    wrist = shoulder + line * Vector3.forward * (most * (1f - Dying.Fall(s)) + part.Reach.At(u).x - Shorter * bump + (all - most) * Mathf.Clamp01((s - .7f) / .3f));
                    bend = line * Vector3.up;
                    end = Dying.Exp(part.Round * bump) * part.End.Turn(u) * n.End;
                }
                else
                {
                    Quaternion line = y * part.Line.Turn(u) * back * n.Line;
                    wrist = part.Far ? shoulder + line * Vector3.forward * (n.Reach + part.Reach.At(u).x) : n.W + y * part.At.At(u);
                    bend = line * Vector3.up;
                    end = y * part.End.Turn(u) * back * n.End;
                }
                if (side == 1)
                {
                    float soft = (1f - Dying.Fall(s * Looks)) * (1f - Dying.Fall((1f - s) * Looks));
                    wrist += new Vector3(-soft * Dying.Smooth(part.Aside, s * Looks), soft * Dying.Smooth(part.Over, s * Looks), 0f);
                }
                for (int j = 0; j < 12; j++) b[h + 3 + j].localRotation = part.Fingers[j].Turn(u) * (there ? own.Turn[h + 3 + j] : part.DownFingers[j]);
                Set(h, shoulder, wrist, bend, n, part.Roll.At(u).x, end);
                float lack = -Lowest(side, null) - Mathf.Max(0f, -Lowest(side, own));     // no finger further into the floor than the move itself has it
                if (lack <= 0f) continue;
                wrist.y += lack;
                Set(h, shoulder, wrist, bend, n, part.Roll.At(u).x, end);
            }
        }

        // Sets a limb: from s to w, bending toward `bend`, its bones lying in it as in `like`, the lower one rolled `roll` more (rad), its end turned so.
        void Set(int first, Vector3 s, Vector3 w, Vector3 bend, in Limb like, float roll, Quaternion end)
        {
            Bent(s, w, bend, (like.E - like.S).magnitude, (like.W - like.E).magnitude, out Vector3 e, out Vector3 at, out Vector3 n);
            Quaternion f = frame.rotation;
            b[first].rotation = f * Quaternion.LookRotation(e - s, n) * like.UpIn;
            b[first + 1].rotation = f * Quaternion.AngleAxis(roll * Mathf.Rad2Deg, at - e) * Quaternion.LookRotation(at - e, n) * like.LowIn;
            b[first + 2].rotation = f * end;
        }

        // Two bones, a and c long, from s to w: where they bend and end, and the plane's normal.
        static void Bent(Vector3 s, Vector3 w, Vector3 bend, float a, float c, out Vector3 e, out Vector3 at, out Vector3 n)
        {
            Vector3 u = w - s;
            float l = u.magnitude;
            u /= Mathf.Max(l, 1e-6f);
            l = Mathf.Clamp(l, Mathf.Abs(a - c) + .05f, (a + c) * .9985f);
            float along = (a * a - c * c + l * l) / (2f * l);
            Vector3 p = (bend - u * Vector3.Dot(bend, u)).normalized;
            e = s + u * along + p * Mathf.Sqrt(Mathf.Max(0f, a * a - along * along));
            at = s + u * l;
            n = Vector3.Cross(u, p);
        }

        // The lowest any finger of a hand comes (metres over the floor; the pads under the fists count from where they press): as it stands, or in a pose.
        float Lowest(int side, Shot s)
        {
            float low = float.PositiveInfinity;
            for (int f = 0; f < 4; f++)
            {
                int q = Of(side, Fingers + 3 * f + 1);
                Vector3 mid = s != null ? s.At[q] : Where(q), last = s != null ? s.At[q + 1] : Where(q + 1);
                Quaternion lies = s != null ? s.Lies[q + 1] : Quaternion.Inverse(frame.rotation) * b[q + 1].rotation;
                low = Mathf.Min(low, Mathf.Min(mid.y, Mathf.Min(last.y + .03f, (last + lies * tips[4 * side + f]).y + .06f)) - Pad[f]);
            }
            return low;
        }

        // ------------------------------------------------------------------ which way round

        static Vector3 Off(Quaternion q, Quaternion from) => Dying.Log(q * Quaternion.Inverse(from));
        static Dying Turning(Vector3 x, Vector3 x0, float most, float over) => new Dying(x, (x - Dying.Near(x0, x)) * PerFrame, most, over);
        static Dying Placing(Vector3 x, Vector3 x0, float most, float over) => new Dying(x, (x - x0) * PerFrame, most, over);
        static float Wrap(float a) => Mathf.Repeat(a + Mathf.PI, 2f * Mathf.PI) - Mathf.PI;

        // How far q turns about an axis (rad, within half a turn).
        static float Twist(Quaternion q, Vector3 axis)
        {
            float w = q.w, v = q.x * axis.x + q.y * axis.y + q.z * axis.z;
            return w < 0f ? 2f * Mathf.Atan2(-v, -w) : 2f * Mathf.Atan2(v, w);
        }

        // How much more a forearm is rolled than the same arm of `than` would be, bent like it.
        static float RolledOff(in Limb a, in Limb than) =>
            Twist(a.Low * Quaternion.Inverse(Quaternion.LookRotation(a.W - a.E, Vector3.Cross(a.W - a.S, a.Bend)) * than.LowIn), (a.W - a.E).normalized);

        static Vector3 Between(Vector3 a, Vector3 c)
        {
            Vector3 n = Vector3.Cross(a, c);
            float s = n.magnitude;
            return n / Mathf.Max(s, 1e-6f) * Mathf.Atan2(s, Vector3.Dot(a, c));
        }

        // The arm's way round that does not take it in across the body.
        static Vector3 Outside(Vector3 x, Vector3 along, float outward)
        {
            Vector3 y = Dying.Other(x);
            return Cost(y) < Cost(x) ? y : x;

            float Cost(Vector3 v)
            {
                float most = 0f;
                for (int k = 1; k < 4; k++) most = Mathf.Max(most, -outward * (Dying.Exp(v * (.25f * k)) * along).x);
                return v.magnitude + 5f * most;
            }
        }

        // An arm's way from where it was let go of: enough of it to tell how far the wrist is wound.
        struct Way
        {
            public Vector3 S, W, Off;          // the shoulder; the wrist's place in the end; how the line is off at first
            public Quaternion Line1, End, LowIn;
            public float Reach, Roll, A, C;
        }

        // the hand's way at these shares still to go, and when that is
        static readonly float[] Still = { 0f, .15f, .3f, .45f, .6f, .75f, .9f, 1f }, When = { 1f, .7556f, .6367f, .5334f, .4329f, .3263f, .1958f, 0f };

        // The most the wrist is twisted if the hand's turn x dies away along it, with that turn round in front half way.
        static float Wrist(Vector3 x, Vector3 round, in Way g)
        {
            float most = 0f, last = 0f, r = (g.W - g.S).magnitude;
            for (int i = 0; i < Still.Length; i++)
            {
                float k = Still[i];
                Quaternion line = Dying.Exp(g.Off * k) * g.Line1;
                Bent(g.S, g.S + line * Vector3.forward * Mathf.Min(Longest, Mathf.Lerp(r, g.Reach, k)), line * Vector3.up, g.A, g.C, out Vector3 e, out Vector3 w, out Vector3 n);
                Vector3 axis = (w - e).normalized;
                Quaternion low = Quaternion.AngleAxis(g.Roll * k * Mathf.Rad2Deg, axis) * Quaternion.LookRotation(axis, n) * g.LowIn;
                float a = Twist(Dying.Exp(round * Dying.Bump(When[i])) * Dying.Exp(x * k) * g.End * Quaternion.Inverse(low), axis);
                last = i == 0 ? a : last + Wrap(a - last);
                most = Mathf.Max(most, Mathf.Abs(last));
            }
            return most;
        }

        // The hand's short way round, unless that winds the wrist up.
        static Vector3 Unwound(Vector3 x, in Way g)
        {
            Vector3 y = Dying.Other(x);
            return Wrist(y, Vector3.zero, g) < Wrist(x, Vector3.zero, g) - WristMuch ? y : x;
        }
    }

    // Something off by X at a moment and moving by V a second: it dies away within Over, the speed first.
    public struct Dying
    {
        public Vector3 X, V;
        public float Over;

        public Dying(Vector3 x, Vector3 v, float most, float over)
        {
            X = x;
            V = Vector3.ClampMagnitude(v, most);
            Over = over;
        }

        public Vector3 At(float u)
        {
            float q = Mathf.Min(Over, .25f), s = Mathf.Clamp01(u / q);
            return X * Fall(u / Over) + V * (q * s * (1f - s) * (1f - s));
        }

        public Quaternion Turn(float u) => Exp(At(u));

        public static float Fall(float s) { s = Mathf.Clamp01(s); return (2f * s - 3f) * s * s + 1f; }
        public static float Bump(float s) { s = Mathf.Clamp01(s); s *= 1f - s; return 16f * s * s; }

        // A smooth curve (a uniform cubic B-spline) by the points c, the second of them at 0.
        public static float Smooth(float[] c, float x)
        {
            int k = Mathf.Clamp(Mathf.FloorToInt(x), 0, c.Length - 4);
            float a = Mathf.Clamp01(x - k), q = 1f - a;
            return (q * q * q * c[k] + (3f * a * a * a - 6f * a * a + 4f) * c[k + 1] + (-3f * a * a * a + 3f * a * a + 3f * a + 1f) * c[k + 2] + a * a * a * c[k + 3]) / 6f;
        }

        // A turn as a vector along its axis, as long as it turns (rad), and back.
        public static Vector3 Log(Quaternion q)
        {
            if (q.w < 0f) q = new Quaternion(-q.x, -q.y, -q.z, -q.w);
            var v = new Vector3(q.x, q.y, q.z);
            float s = v.magnitude;
            return s > 1e-7f ? v * (2f * Mathf.Atan2(s, q.w) / s) : Vector3.zero;
        }

        public static Quaternion Exp(Vector3 v)
        {
            float a = v.magnitude;
            if (a < 1e-7f) return Quaternion.identity;
            v *= Mathf.Sin(a * .5f) / a;
            return new Quaternion(v.x, v.y, v.z, Mathf.Cos(a * .5f));
        }

        // The same turn, said the other way round.
        public static Vector3 Other(Vector3 x) { float a = x.magnitude; return x * (1f - 2f * Mathf.PI / Mathf.Max(a, 1e-6f)); }
        // The way of saying x that is nearer to `to`.
        public static Vector3 Near(Vector3 x, Vector3 to) { Vector3 y = Other(x); return (y - to).sqrMagnitude < (x - to).sqrMagnitude ? y : x; }
    }

    // How long what a move was let go of in still shows on the next (seconds), by the way it goes over.
    static class OrangutanOver
    {
        public const float Soonest = .42f;      // no hand is down sooner
        // for a square; the other square; the end of a lying act; an empty hand that has somebody after all (OrangutanBody.Over)
        static readonly float[] body = { 0f, .50f, .40f, .40f, .30f }, head = { 0f, .55f, .40f, .40f, .30f },
                                arms = { 0f, .65f, .45f, .45f, .30f }, fingers = { 0f, .45f, .40f, .45f, .25f };

        public static float Body(Over o) => body[(int)o];
        public static float Head(Over o) => head[(int)o];
        public static float Arms(Over o) => arms[(int)o];
        public static float Fingers(Over o) => fingers[(int)o];

        // From then on after it was first seen a leg shows nothing but its own move.
        public static float Gone(in OrangutanBody.Leg leg)
        {
            float all = Mathf.Max(body[(int)leg.Over], Mathf.Max(head[(int)leg.Over], arms[(int)leg.Over]));
            if (leg.Over != Over.Come && leg.Over != Over.Swap) return all;
            return Mathf.Max(Mathf.Max(all, Soonest), (float)(leg.Since - leg.Seen) + Mathf.Max(T.OrangLands(leg.Move, 0), T.OrangLands(leg.Move, 1)));
        }
    }

    // An orangutan between the follow camera and the pawn it follows is drawn see-through (12-26, the user: "오랑우탄을 타면
    // 카메라가 in 되는 현상도 고쳐줘"). The camera no longer comes in for its hands and body (CameraSeeThrough), so looking away
    // from the one that carries you its back filled the screen. RM_A_Orangutan_See is its own material, blended; this PC's
    // camera only, eased; its shadow stays. Pictures only.
    [DefaultExecutionOrder(1100)]   // after OrbitCamera (150) and its pose
    public sealed class OrangutanSeeThrough : MonoBehaviour
    {
        const float Faint = .35f, Ease = 5f, Through = .5f;       // its alpha then; 1/s; metres of it in the way before it counts
        // about the model on the walking trunk: a little more than the box that is judged by
        static readonly Vector3 Middle = new Vector3(0f, 2.1f, 0f), Half = new Vector3(1.45f, 2.2f, 1.15f);
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        static readonly List<OrangutanSeeThrough> all = new List<OrangutanSeeThrough>();

        Transform trunk;
        SkinnedMeshRenderer[] skins = Array.Empty<SkinnedMeshRenderer>();
        Material[] solid = Array.Empty<Material>();
        Material faint;
        float alpha = 1f;
        ChessFight.Game.OrbitCamera orbit;

        public bool Faded => alpha < .99f;
        public static int FadedNow { get { int n = 0; foreach (var o in all) if (o.Faded) n++; return n; } }

        public void Configure(Transform walking, SkinnedMeshRenderer[] drawn)
        {
            trunk = walking;
            skins = drawn;
            solid = Array.ConvertAll(drawn, r => r.sharedMaterial);
            var like = Resources.Load<Material>("RoyalMenagerie/Materials/RM_A_Orangutan_See");
            if (like != null) faint = new Material(like) { name = like.name + " (own)" };
        }

        void OnEnable() => all.Add(this);

        void OnDisable()
        {
            all.Remove(this);
            Draw(1f);
        }

        void OnDestroy()
        {
            if (faint != null) Destroy(faint);
        }

        void LateUpdate()
        {
            if (faint == null || trunk == null) return;
            if (orbit == null || !orbit.isActiveAndEnabled)
            {
                var main = Camera.main;
                orbit = main != null ? main.GetComponent<ChessFight.Game.OrbitCamera>() : null;
            }
            var body = orbit != null ? orbit.Followed : null;
            bool hides = body != null && Hides(orbit.transform.position, body.position + Vector3.up * .3f);
            float want = hides ? Faint : 1f;
            if (alpha != want) Draw(Mathf.MoveTowards(alpha, want, Ease * Time.unscaledDeltaTime));
        }

        // Whether more than Through metres of the line from the eye to the pawn run inside it.
        bool Hides(Vector3 eye, Vector3 pawn)
        {
            Vector3 a = trunk.InverseTransformPoint(eye) - Middle, d = trunk.InverseTransformPoint(pawn) - Middle - a;
            float from = 0f, to = 1f;
            for (int i = 0; i < 3; i++)
            {
                if (Mathf.Abs(d[i]) < 1e-5f)
                {
                    if (Mathf.Abs(a[i]) > Half[i]) return false;
                    continue;
                }
                float u = (-Half[i] - a[i]) / d[i], v = (Half[i] - a[i]) / d[i];
                from = Mathf.Max(from, Mathf.Min(u, v));
                to = Mathf.Min(to, Mathf.Max(u, v));
            }
            return (to - from) * d.magnitude > Through;
        }

        void Draw(float a)
        {
            bool was = Faded;
            alpha = a;
            if (faint == null) return;
            if (Faded)
            {
                var c = faint.GetColor(BaseColor);
                c.a = alpha;
                faint.SetColor(BaseColor, c);
            }
            if (Faded == was) return;
            for (int i = 0; i < skins.Length; i++)
                if (skins[i] != null) skins[i].sharedMaterial = Faded ? faint : solid[i];
        }

        // A check's pictures: at once as a camera at `eye` following a pawn at `pawn` would have them; none: all solid.
        public static void LookNow(Vector3 eye, Vector3 pawn, bool any = true)
        {
            foreach (var o in all)
                if (o.trunk != null) o.Draw(any && o.Hides(eye, pawn) ? Faint : 1f);
        }
    }
}
