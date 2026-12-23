using System.Collections.Generic;
using ChessFight.Network;
using UnityEngine;
using Kit = ChessFight.RagdollLab.SkillInkKit;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// The strongman's lift and throw (2026-11-27, the user: "집어들릴때 모션이 있어야함. 룩이 허리를 살짝 뒤로 젖히고, 두 팔로
    /// 상대를 붙잡은 뒤 하늘쪽으로 올려서 붙잡고 있는거고, 던질땐 팔을 앞으로 휘둘러 던지는거임"). The rook's drawn arms are turned
    /// after its skeleton is drawn (RagdollVisualSync.Posed - as the Sword Fight bishop's rescue arm is,
    /// SwordFightSkillFx.RopeHand.cs) and its body leans (WantPose):
    ///   grab (0.15 s)   both mittens reach for the enemy's chest, the rook rocking back a little;
    ///   lift (0.3 s)    they bring it up over the head, the rook leaning back at the waist (12°);
    ///   hold            the hands stay on it up there, the lean breathing with the weight;
    ///   throw           the arms go back over the head (0.12 s, leaning back 16°), then swing forward and down
    ///                   (0.2 s, the body pitching 14° forward into it), and come back down (0.3 s);
    ///   let go          (it slipped out, or the time is up) the arms come down in 0.3 s.
    /// Drawing only, from the JyStrong moments every PC has (2 grab, 3 throw, 4 slipped, 5 over).
    /// </summary>
    public partial class PawnRushSkillFx
    {
        sealed class ArmRig
        {
            public Transform helper, hand;
            public SkinnedMeshRenderer skin;
            Mesh builtFor;
            public Bounds mitt;

            public Vector3 Mitt => hand != null ? hand.TransformPoint(mitt.center) : Vector3.zero;

            public static ArmRig Of(RagdollPawn p, RagdollVisualSync sync, bool left)
            {
                if (p == null || sync == null) return null;
                var r = new ArmRig();
                int arm = left ? (int)BodyId.ArmL : (int)BodyId.ArmR;
                foreach (var e in sync.entries)
                {
                    if (e.bone == null) continue;
                    if (e.driverA == arm && e.bone.parent != null && e.bone.parent.name.EndsWith(" Stretch")) r.helper = e.bone.parent;
                    if (e.driverA == arm + 1) r.hand = e.bone;
                }
                if (r.hand == null) return null;
                r.skin = DrawnSkinOf(p);
                r.Refresh();
                return r;
            }

            /// <summary>The mitten measured again when the drawn piece changes.</summary>
            public void Refresh()
            {
                if (skin == null || skin.sharedMesh == builtFor) return;
                builtFor = skin.sharedMesh;
                int k = System.Array.IndexOf(skin.bones, hand);
                mitt = k >= 0 ? SwordFightPawn.MittenBounds(skin, k) : new Bounds(Vector3.zero, Vector3.one * 0.1f);
            }
        }

        static SkinnedMeshRenderer DrawnSkinOf(RagdollPawn pawn)
        {
            if (pawn == null) return null;
            if (pawn.skin != null && pawn.skin.enabled && pawn.skin.gameObject.activeInHierarchy) return pawn.skin;
            foreach (var s in pawn.GetComponentsInChildren<SkinnedMeshRenderer>())
                if (s.enabled && s.gameObject.activeInHierarchy) return s;
            return pawn.skin;
        }

        /// <summary>Turns a drawn arm so its mitten lies on the line from the drawn shoulder to <paramref name="target"/> (by
        /// <paramref name="w"/>, the shortest turn from the arm as drawn), the hand closing by <paramref name="grip"/>. Not across
        /// the face. (SwordFightSkillFx.AimDrawnArm's way.)</summary>
        static void AimArm(ArmRig h, RagdollPawn pawn, bool left, Vector3 target, float w, float grip)
        {
            if (h == null || h.hand == null || w <= 0f) return;
            Vector3 sh = h.helper != null ? h.helper.position : pawn.bodies[left ? (int)BodyId.ArmL : (int)BodyId.ArmR].transform.position;
            Vector3 from = h.Mitt - sh, to = target - sh;
            if (from.sqrMagnitude < 1e-6f || to.sqrMagnitude < 0.04f) return;
            Quaternion cr = Quaternion.Slerp(pawn.Hips.rotation, pawn.bodies[(int)BodyId.Chest].rotation, 0.5f);
            Vector3 l = Quaternion.Inverse(cr) * to.normalized;
            l.x = left ? Mathf.Min(l.x, 0.3f) : Mathf.Max(l.x, -0.3f);
            to = cr * l.normalized * to.magnitude;
            Quaternion turn = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(from, to), w);
            if (h.helper != null) h.helper.rotation = turn * h.helper.rotation;
            Vector3 hp = sh + turn * (h.hand.position - sh);
            Quaternion hr = turn * h.hand.rotation;
            Vector3 m = sh + turn * from, axis = (m - sh).normalized;
            Vector3 bend = Vector3.Cross(axis, Vector3.up);
            if (bend.sqrMagnitude < 1e-4f) bend = Vector3.Cross(axis, Vector3.forward);
            Quaternion g = Quaternion.AngleAxis(20f * grip * w, bend.normalized) * Quaternion.AngleAxis(35f * grip * w, axis);
            h.hand.SetPositionAndRotation(m + g * (hp - m), g * hr);
        }

        sealed class StrongArms
        {
            public RagdollPawn by, held;
            public float grabAt = -1e9f, throwAt = -1e9f, letGoAt = -1e9f;
            public Vector3 throwDir;
            public ArmRig left, right;
            public RagdollVisualSync sync;
            public System.Action hook;
            public bool running;
            public float emptyFor;   // R1138: s the rook's state has said these hands hold nobody
        }

        readonly Dictionary<RagdollPawn, StrongArms> strongArms = new Dictionary<RagdollPawn, StrongArms>();

        StrongArms ArmsOf(RagdollPawn by)
        {
            if (by == null) return null;
            if (strongArms.TryGetValue(by, out var a) && a.sync != null) return a;
            var sync = by.GetComponentInChildren<RagdollVisualSync>();
            if (sync == null) return null;
            a = new StrongArms { by = by, sync = sync, left = ArmRig.Of(by, sync, true), right = ArmRig.Of(by, sync, false) };
            var me = a;
            a.hook = () => PoseStrongArms(me);
            strongArms[by] = a;
            return a;
        }

        /// <summary>The grab (JyStrong 2): the hands go for <paramref name="held"/>.</summary>
        void StrongArmsGrab(RagdollPawn by, RagdollPawn held)
        {
            var a = ArmsOf(by);
            if (a == null) return;
            a.held = held;
            a.grabAt = Clock;
            a.throwAt = a.letGoAt = -1e9f;
            a.emptyFor = 0f;
            RunStrongArms(a);
        }

        /// <summary>The throw (JyStrong 3): back over the head, then forward along <paramref name="dir"/>.</summary>
        void StrongArmsThrow(RagdollPawn by, Vector3 dir)
        {
            if (by == null || !strongArms.TryGetValue(by, out var a)) return;
            a.throwAt = Clock;
            a.throwDir = FlatDirOr(dir);
            RunStrongArms(a);
        }

        /// <summary>Let go without a throw (JyStrong 4 slipped, 5 over): the arms come down.</summary>
        void StrongArmsLetGo(RagdollPawn by)
        {
            if (by == null || !strongArms.TryGetValue(by, out var a) || a.throwAt > a.grabAt) return;
            if (a.letGoAt < a.grabAt) a.letGoAt = Clock;
        }

        /// <summary>The lean each frame (and the arms' hook on while it lasts).</summary>
        void RunStrongArms(StrongArms a)
        {
            if (a.running) return;
            a.running = true;
            a.sync.Posed -= a.hook;
            a.sync.Posed += a.hook;
            kit.Run(30f, (fx, d) =>
            {
                var by = a.by;
                if (by != null && a.throwAt < a.grabAt && a.letGoAt < a.grabAt)
                {
                    // R1138: hands that opened without a word (a rope or a flattening on the rook, the water or a respawn's guard
                    // on the one held; a change of host): the rook's state tells whom it holds. A throw's word, or a slip's, is
                    // here sooner than this: at most 0.41 s after the state (PlaybackDelay.MaxMs and JumpBehindMs).
                    a.emptyFor = a.held != null && by.JyHolding == a.held ? 0f : a.emptyFor + d;
                    if (a.emptyFor > 0.5f)
                    {
                        a.letGoAt = Clock;
                        if (jyStrongs.TryGetValue(by, out var look)) look.held = null;   // (the one it held stops kicking)
                    }
                }
                float w = StrongArmsWeight(a, out float lean);
                if (by == null || a.sync == null || w <= 0f && Clock - Mathf.Max(a.throwAt, a.letGoAt) > 0.2f && Clock - a.grabAt > 0.5f)
                {
                    if (a.sync != null) a.sync.Posed -= a.hook;
                    a.running = false;
                    return false;
                }
                // The waist: back with the weight, forward into the throw (about the feet).
                if (Mathf.Abs(lean) > 0.05f)
                    WantPose(by, Quaternion.AngleAxis(lean, Vector3.Cross(Vector3.up, FlatDir(by.Facing))), false);
                return true;
            });
        }

        /// <summary>How much the arms are posed now (0..1), and the lean (degrees, back negative).</summary>
        float StrongArmsWeight(StrongArms a, out float lean)
        {
            float now = Clock;
            lean = 0f;
            if (a.throwAt >= a.grabAt)
            {
                float t = now - a.throwAt;
                if (t < 0.12f)
                {
                    lean = Mathf.Lerp(-12f, -16f, t / 0.12f);
                    return 1f;
                }
                if (t < 0.32f)
                {
                    lean = Mathf.Lerp(-16f, 14f, Kit.EaseOutBack(Mathf.Clamp01((t - 0.12f) / 0.2f)) * 0.9f);
                    return 1f;
                }
                float back = Mathf.Clamp01((t - 0.32f) / 0.3f);
                lean = Mathf.Lerp(14f, 0f, back);
                return 1f - back;
            }
            if (a.letGoAt >= a.grabAt)
            {
                float back = Mathf.Clamp01((now - a.letGoAt) / 0.3f);
                lean = Mathf.Lerp(-10f, 0f, back);
                return 1f - back;
            }
            float g = now - a.grabAt;
            if (g < 0.15f)
            {
                lean = -6f * (g / 0.15f);
                return g / 0.15f;
            }
            if (g < 0.45f)
            {
                lean = Mathf.Lerp(-6f, -12f, (g - 0.15f) / 0.3f);
                return 1f;
            }
            lean = -10f - 2f * Mathf.Sin((g - 0.45f) * 5f);
            return 1f;
        }

        /// <summary>After the rook's skeleton is drawn: both mittens to where they go now.</summary>
        void PoseStrongArms(StrongArms a)
        {
            var by = a.by;
            if (by == null) return;
            float w = StrongArmsWeight(a, out _);
            if (w <= 0f) return;
            a.left?.Refresh();
            a.right?.Refresh();
            Vector3 face = FlatDir(by.Facing), side = Vector3.Cross(Vector3.up, face);
            Vector3 head = by.bodies[(int)BodyId.Head].transform.position;
            Vector3 target;
            float grip = 1f;
            if (a.throwAt >= a.grabAt)
            {
                float t = Clock - a.throwAt;
                Vector3 way = a.throwDir.sqrMagnitude > 0.01f ? a.throwDir : face;
                Vector3 wound = head + Vector3.up * 0.8f - way * 0.45f, swung = head + way * 1.3f + Vector3.down * 0.25f;
                target = t < 0.12f ? Vector3.Lerp(head + Vector3.up * 0.9f, wound, t / 0.12f)
                    : Vector3.Lerp(wound, swung, Kit.EaseOutBack(Mathf.Clamp01((t - 0.12f) / 0.2f)) * 0.95f);
                grip = t < 0.2f ? 1f : 0f;   // (the hands open as it goes)
            }
            else if (a.held != null && a.letGoAt < a.grabAt)
            {
                float g = Clock - a.grabAt;
                Vector3 chest = a.held.bodies[(int)BodyId.Chest].transform.position;
                // The reach for it, then wherever it is (the host carries it up over the head).
                target = g < 0.15f ? Vector3.Lerp(head + face * 0.6f, chest, g / 0.15f) : chest;
            }
            else target = head + Vector3.up * 0.9f;
            // Each mitten a little to its own side of it, as two hands hold a body.
            AimArm(a.left, by, true, target - side * 0.22f, w, grip);
            AimArm(a.right, by, false, target + side * 0.22f, w, grip);
        }

        void DestroyStrongArms()
        {
            foreach (var a in strongArms.Values)
                if (a.sync != null) a.sync.Posed -= a.hook;
            strongArms.Clear();
        }
    }
}
