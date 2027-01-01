using System.Collections.Generic;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// 2026-12-31 (R1229, the knight's 달빛 행마; the user: "온라인에서 진짜 슬로우는 아닌데 이 스킬을 쓰는 사람이랑 상대편 우리팀에도 슬로우
    /// 처럼 보이게만 해줘"): time seems to run slowly, and does not. While a knight's path is laid and waits
    /// (<see cref="SwordFightSkillFx.MoonHolds"/>) each screen draws the other pieces as they were a moment ago, a longer and longer
    /// moment, so they are seen to move slowly; before the path is cut the pictures run to catch up, and the cut finds everyone where
    /// they are seen. Only pictures: no clock, body, key, judgement or packet is touched, each screen does it by itself.
    /// <list type="bullet">
    /// <item>This screen's own piece falls behind less than the others, so that it still answers its keys; the camera goes with the picture
    /// (<see cref="RagdollPawn.PictureBehind"/>), the mouse turns it as ever.</item>
    /// <item>The knight himself is not slowed: he moves while the others hardly do. Nor is one who cuts or uses a skill, as long as it does (its
    /// slash and its light are drawn where it really is), nor one that struck or was struck (its picture is held for a hit stop) from then
    /// on: the blow is seen where it landed.</item>
    /// <item>What is drawn late is put back before anything of the next frame runs (<see cref="SwordSlowLookBack"/>): the swords' places are
    /// read by the snapshots and the cuts.</item>
    /// </list>
    /// </summary>
    [DefaultExecutionOrder(120)]   // after the skeletons and the swords are drawn (100), before the camera goes to them (LabCamera, 150)
    public sealed class SwordSlowLook : MonoBehaviour
    {
        /// <summary>Off: nobody's picture falls behind (the night and the hanging splinters stay).</summary>
        public static bool On = true;

        /// <summary>The pace they are seen at and how far behind they get at most (s): the others, and this screen's own piece. (0.34 / 0.40 and
        /// 0.55 / 0.24 at first; the user, who had seen it: "아주 살짝만 더 느려도 될 거 같고".)</summary>
        internal const float Pace = 0.28f, Most = 0.46f, OwnPace = 0.50f, OwnMost = 0.28f;
        /// <summary>After this long (s) the first of it is over and they drift on nearly at their own pace; and how fast they catch up (s).</summary>
        const float Deep = 0.5f, Drift = 0.84f, CatchUp = 0.13f;

        internal SwordFightSkillFx Fx;
        float held;

        sealed class Frame
        {
            public float at;
            public Vector3 hips;
            public Vector3[] place, scale;
            public Quaternion[] turn;
        }

        sealed class Track
        {
            public SwordFightSkills who;
            public readonly List<Transform> parts = new List<Transform>();
            public readonly List<Frame> frames = new List<Frame>();
            public Vector3[] place, scale;   // as it really is this frame, in its parents' space
            public Quaternion[] turn;
            public float lag;
            public bool free, late;
        }

        readonly Dictionary<SwordFightSkills, Track> tracks = new Dictionary<SwordFightSkills, Track>();
        readonly List<SwordFightSkills> gone = new List<SwordFightSkills>();
        readonly Stack<Frame> spare = new Stack<Frame>();

        /// <summary>How far behind this one is drawn now (s).</summary>
        internal float Behind(SwordFightSkills s) => s != null && tracks.TryGetValue(s, out var t) ? t.lag : 0f;

        void Awake()
        {
            var back = gameObject.AddComponent<SwordSlowLookBack>();
            back.Look = this;
        }

        void LateUpdate()
        {
            PutBack();   // (nothing, unless no Update ran since)
            bool on = On && Fx != null && Fx.isActiveAndEnabled && Fx.MoonHolds();
            held = on ? held + Time.deltaTime : 0f;
            if (!on && tracks.Count == 0) return;
            var viewer = Fx != null ? Fx.ViewerPawn : null;
            if (on)
                foreach (var s in SwordFightSkills.All)
                    if (s != null && s.Pawn != null && s.Fighter != null && !tracks.ContainsKey(s)) tracks.Add(s, Began(s));
            gone.Clear();
            foreach (var pair in tracks)
            {
                var s = pair.Key;
                var t = pair.Value;
                if (s == null || s.Pawn == null || s.Fighter == null) { gone.Add(s); continue; }
                bool own = s.Pawn == viewer;
                if (s.Pawn.VisualHeld) t.free = true;
                bool slow = on && !t.free && s.Fighter.Alive && !Acts(s) && !Fx.MoonMoves(s.Pawn);
                float most = own ? OwnMost : Most, pace = held > Deep ? Drift : own ? OwnPace : Pace;
                if (slow) t.lag = Mathf.Min(most, t.lag + (1f - pace) * Time.deltaTime);
                else t.lag = Mathf.MoveTowards(t.lag, 0f, most / CatchUp * Time.deltaTime);
                if (!on && t.lag <= 0f) { gone.Add(s); continue; }
                Record(t);
                if (t.lag > 0f) Show(t);
                else s.Pawn.PictureBehind = Vector3.zero;
            }
            foreach (var s in gone) Ended(s);
        }

        static bool Acts(SwordFightSkills s) => s.Fighter.Cutting || s.Stage != SfStage.None && s.Stage != SfStage.Aim
            || s.EdgeStage != SfEdge.None && s.EdgeStage != SfEdge.Aim || s.ThirdStage != SfThird.None || s.UltActive;   // (UltActive: a joining PC has no UltStage)

        void OnDisable()
        {
            PutBack();
            gone.Clear();
            gone.AddRange(tracks.Keys);
            foreach (var s in gone) Ended(s);
        }

        Track Began(SwordFightSkills s)
        {
            var t = new Track { who = s };
            var skeleton = s.Pawn.GetComponentInChildren<RagdollVisualSync>();
            if (skeleton != null) skeleton.PosedParts(t.parts);
            s.Fighter.DrawnSwords(t.parts);
            int n = t.parts.Count;
            t.place = new Vector3[n]; t.scale = new Vector3[n]; t.turn = new Quaternion[n];
            return t;
        }

        void Ended(SwordFightSkills s)
        {
            if (tracks.TryGetValue(s, out var t))
                foreach (var f in t.frames) spare.Push(f);
            tracks.Remove(s);
            if (s != null && s.Pawn != null) s.Pawn.PictureBehind = Vector3.zero;
        }

        /// <summary>This frame as it was drawn.</summary>
        void Record(Track t)
        {
            float now = Time.time;
            if (t.frames.Count > 0 && now <= t.frames[t.frames.Count - 1].at) return;   // (the game stands still)
            int n = t.parts.Count;
            var f = spare.Count > 0 ? spare.Pop() : new Frame();
            if (f.place == null || f.place.Length != n) { f.place = new Vector3[n]; f.scale = new Vector3[n]; f.turn = new Quaternion[n]; }
            f.at = now;
            f.hips = t.who.Pawn.Hips.transform.position;
            for (int i = 0; i < n; i++)
            {
                var p = t.parts[i];
                if (p == null) continue;
                f.place[i] = p.position;
                f.turn[i] = p.rotation;
                f.scale[i] = p.localScale;
            }
            t.frames.Add(f);
            // One older than the picture stays, to come out of.
            while (t.frames.Count > 2 && t.frames[1].at < now - t.lag - 0.05f)
            {
                spare.Push(t.frames[0]);
                t.frames.RemoveAt(0);
            }
        }

        /// <summary>It is drawn as it was <see cref="Track.lag"/> seconds ago.</summary>
        void Show(Track t)
        {
            float when = Time.time - t.lag;
            int i = t.frames.Count - 1;
            while (i > 0 && t.frames[i].at > when) i--;
            Frame a = t.frames[i], b = t.frames[Mathf.Min(i + 1, t.frames.Count - 1)];
            float k = b.at > a.at ? Mathf.Clamp01((when - a.at) / (b.at - a.at)) : 0f;
            if ((b.hips - a.hips).sqrMagnitude > 1f) k = k < 0.5f ? 0f : 1f;   // put somewhere else: not through the air
            for (int p = 0; p < t.parts.Count; p++)
            {
                var part = t.parts[p];
                if (part == null) continue;
                t.place[p] = part.localPosition;
                t.turn[p] = part.localRotation;
                t.scale[p] = part.localScale;
            }
            for (int p = 0; p < t.parts.Count; p++)
            {
                var part = t.parts[p];
                if (part == null) continue;
                part.SetPositionAndRotation(Vector3.LerpUnclamped(a.place[p], b.place[p], k), Quaternion.SlerpUnclamped(a.turn[p], b.turn[p], k));
                part.localScale = Vector3.LerpUnclamped(a.scale[p], b.scale[p], k);
            }
            t.late = true;
            t.who.Pawn.PictureBehind = Vector3.LerpUnclamped(a.hips, b.hips, k) - t.who.Pawn.Hips.transform.position;
        }

        /// <summary>Everything drawn late is where it really is again.</summary>
        internal void PutBack()
        {
            foreach (var t in tracks.Values)
            {
                if (!t.late) continue;
                t.late = false;
                for (int p = 0; p < t.parts.Count; p++)
                {
                    var part = t.parts[p];
                    if (part == null) continue;
                    part.localPosition = t.place[p];
                    part.localRotation = t.turn[p];
                    part.localScale = t.scale[p];
                }
            }
        }
    }

    public partial class RagdollPawn
    {
        /// <summary>Where this one's picture is drawn, from its body (m): zero but while <see cref="SwordSlowLook"/> draws it late. For
        /// what goes with the picture (the camera, its name).</summary>
        public Vector3 PictureBehind { get; internal set; }
    }

    public partial class RagdollVisualSync
    {
        /// <summary>What is posed each frame, parents before their children.</summary>
        internal void PosedParts(List<Transform> into)
        {
            Setup();
            for (int i = 0; i < entries.Length; i++)
            {
                var part = stretch[i] != null ? stretch[i] : entries[i].bone;
                if (part != null && !into.Contains(part)) into.Add(part);
            }
        }
    }

    public partial class SwordFightPawn
    {
        /// <summary>The swords drawn with this one: in its hand, and the bishop's others.</summary>
        internal void DrawnSwords(List<Transform> into)
        {
            if (SwordBody != null && !SwordBody.isKinematic) return;   // a sword the physics moves is not drawn late: its place is its body's
            foreach (var t in new[] { sword, offSword, thrownSword }) if (t != null) into.Add(t);
        }
    }
}
