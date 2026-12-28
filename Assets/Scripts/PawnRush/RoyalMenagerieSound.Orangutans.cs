using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;
using T = ChessFight.PawnRush.RoyalMenagerieTimes;

namespace ChessFight.PawnRush
{
    // R1121 12-28, sign 6: the four orangutans on the chess table (the list's C78 - C94). What each plays and when is its body's
    // legs (OrangutanBody: a clip and how far into it), the beats are the clips' own (rm_orang_acts.py, rm_orang_moves.py). THE
    // RIGHT HAND AND THE WRONG ONE SOUND THE SAME UNTIL 1.25 s (the picture tells them apart only then): Under, Lift and Peer come
    // from one place in the code whichever way it goes, Up and Down from 1.4 s on.
    public sealed partial class RoyalMenagerieSound
    {
        const float TellFrom = 1.4f;
        const float SnickerAfter = .5f;            // s after its hand let them go in the wrong place: it looks after them and chuckles

        // One beat of a move: s into its clip, whose sound (takes), from which bone, how far.
        readonly struct Hit
        {
            public readonly float at, near, far, gain;
            public readonly string name, bone;
            public readonly int takes;
            public Hit(float at, string name, int takes, string bone, float near, float far, float gain = 1f) { this.at = at; this.name = name; this.takes = takes; this.bone = bone; this.near = near; this.far = far; this.gain = gain; }
        }

        sealed class Ape
        {
            public OrangutanBody body;
            public OrangutanMotion motion;
            public readonly Dictionary<string, Transform> bones = new Dictionary<string, Transform>();
            public int number = -1;
            public float was;
        }

        readonly List<Ape> apes = new List<Ape>();
        readonly List<Vector3> apeAt = new List<Vector3>();
        static readonly string[] ApeBones = { "hand_l", "hand_r", "foot_l", "foot_r", "head", "hips" };
        static readonly Dictionary<T.OrangMove, Hit[]> ApeHits = NewHits();

        static Dictionary<T.OrangMove, Hit[]> NewHits()
        {
            var all = new Dictionary<T.OrangMove, Hit[]>();
            Hit[] Row(float from, float every, int n, string name, int takes, string bone, string other, float near, float far, float gain = 1f)
            {
                var row = new Hit[n];
                for (int i = 0; i < n; i++) row[i] = new Hit(from + every * i, name, takes, i % 2 == 0 ? bone : other, near, far, gain);
                return row;
            }
            Hit[] And(params Hit[][] of) { var l = new List<Hit>(); foreach (var o in of) l.AddRange(o); return l.ToArray(); }
            all[T.OrangMove.Drum] = Row(.72f, .165f, 8, "RmOrangDrum", 4, "hand_r", "hand_l", 5f, 22f);                                       // C78
            all[T.OrangMove.Disco] = Row(.68f, .68f, 5, "RmOrangDance", 3, "foot_r", "foot_l", 4f, 18f);                                      // C79
            all[T.OrangMove.Hula] = Row(.82f, .72f, 6, "RmOrangDance", 3, "foot_l", "foot_r", 4f, 18f, .85f);
            all[T.OrangMove.Nose] = new[] { new Hit(.85f, "RmOrangNose", 2, "head", 3f, 14f), new Hit(2.6f, "RmOrangNose", 2, "head", 3f, 14f, .8f) };   // C80
            all[T.OrangMove.Scratch] = Row(.8f, .8f, 3, "RmOrangScratch", 2, "hand_r", "hand_r", 3f, 14f);                                     // C81
            all[T.OrangMove.Peek] = new[] { new Hit(2.14f, "RmOrangKiss", 3, "head", 4f, 18f), new Hit(3.56f, "RmOrangKiss", 3, "head", 4f, 18f) };     // C82
            all[T.OrangMove.Hey] = new[]
            {
                new Hit(.8f, "RmOrangKiss", 3, "head", 4f, 18f), new Hit(1.6f, "RmOrangKiss", 3, "head", 4f, 18f, .8f),
                new Hit(2.26f, "RmPalmSet", 2, "hand_r", 4f, 14f, .5f), new Hit(2.6f, "RmPalmSet", 2, "hand_r", 4f, 14f, .5f),
            };
            all[T.OrangMove.Sit] = And(new[] { new Hit(.74f, "RmOrangFlop", 3, "hips", 4f, 18f) }, Row(1.02f, .58f, 5, "RmOrangBum", 3, "hand_l", "hand_r", 4f, 14f, .45f));   // C83
            all[T.OrangMove.Roll] = And(new[] { new Hit(.78f, "RmOrangFlop", 3, "hips", 4f, 18f), new Hit(1.18f, "RmOrangFlop", 3, "head", 4f, 18f, .8f) },
                Row(2.05f, .6f, 4, "RmOrangFlop", 3, "hips", "hips", 4f, 18f, .5f));
            all[T.OrangMove.Bum] = new[] { new Hit(.6f, "RmOrangFlop", 3, "hips", 4f, 18f, .8f), new Hit(2.76f, "RmOrangBum", 3, "hips", 4f, 18f), new Hit(3.22f, "RmOrangBum", 3, "hips", 4f, 18f) };   // C84
            // C85: its knuckles as they are put down; then its weight as it stops
            foreach (var m in new[] { T.OrangMove.Come1, T.OrangMove.Come0, T.OrangMove.Fwd, T.OrangMove.Dip })
            {
                var l = new List<Hit> { new Hit(T.OrangLands(m, 0), "RmOrangKnuckle", 3, "hand_l", 5f, 20f), new Hit(T.OrangLands(m, 1), "RmOrangKnuckle", 3, "hand_r", 5f, 20f, .85f) };
                if (m == T.OrangMove.Come1) l.Add(new Hit(1.23f, "RmOrangKnuckle", 3, "hand_l", 5f, 20f, .8f));
                if (m == T.OrangMove.Come0) { l.Add(new Hit(1.40f, "RmOrangKnuckle", 3, "hand_l", 5f, 20f, .9f)); l.Add(new Hit(1.98f, "RmOrangKnuckle", 3, "hand_r", 5f, 20f, .8f)); }
                all[m] = l.ToArray();
            }
            all[T.OrangMove.BackWave] = And(Row(.64f, .76f, 3, "RmOrangWave", 2, "hand_r", "hand_r", 3f, 14f), Row(.64f, .38f, 5, "RmOrangKnuckle", 3, "foot_l", "foot_r", 5f, 20f, .45f));   // C93
            all[T.OrangMove.BackMoon] = And(Row(.72f, .52f, 5, "RmOrangBum", 3, "hips", "hips", 4f, 18f), Row(.98f, .52f, 4, "RmOrangKnuckle", 3, "foot_l", "foot_r", 5f, 20f, .4f));
            all[T.OrangMove.BackTurn] = Row(1.26f, .52f, 5, "RmOrangKnuckle", 3, "hand_l", "hand_r", 5f, 20f, .6f);
            all[T.OrangMove.BackLaugh] = And(new[] { new Hit(.46f, "RmOrangLaugh", 3, "head", 8f, 34f) },
                Row(1.036f, .832f, 3, "RmOrangKnuckle", 3, "foot_l", "foot_r", 5f, 20f, .4f));                                                // C94: one long laugh, all the while it shakes (.56 - 2.9 s)
            return all;
        }

        void FindOrangutans()
        {
            foreach (var o in frame.GetComponentsInChildren<OrangutanBody>(true)) apes.Add(new Ape { body = o });
        }

        void FindApes()
        {
            bool all = true;
            foreach (var a in apes) all &= a.motion != null;
            if (all) return;
            foreach (var m in frame.GetComponentsInChildren<OrangutanMotion>(true))
                foreach (var a in apes)
                {
                    if (a.body != m.Ape || a.motion != null || m.Model == null) continue;
                    a.motion = m;
                    foreach (var t in m.Model.GetComponentsInChildren<Transform>(true))
                        if (System.Array.IndexOf(ApeBones, t.name) >= 0 && !a.bones.ContainsKey(t.name)) a.bones[t.name] = t;
                }
        }

        Vector3 Bone(Ape a, string name)
        {
            if (a.bones.TryGetValue(name, out var t) && t != null) return t.position;
            int o = a.body.Orang;
            return World(T.P(T.LaneB[o], T.HomeR - a.body.Ahead(a.body.Clock), T.StepY[o] + (name == "head" ? 2.4f : name == "hips" ? 1.2f : .3f)));
        }

        void Orangutans(bool ticks)
        {
            apeAt.Clear();
            foreach (var a in apes) apeAt.Add(Bone(a, "hips"));
            for (int i = 0; i < apes.Count; i++)
            {
                var a = apes[i];
                var o = a.body;
                if (o.Legs == 0) continue;
                double now = o.Clock;
                var leg = o[o.Newest(now)];
                float u = leg.Clip(now), was = leg.Number == a.number ? a.was : leg.From - .001f;
                bool fresh = leg.Number != a.number, first = a.number < 0;
                a.number = leg.Number;
                a.was = u;
                // (a leg heard of late, or the first look: what it is already past is not played)
                if (first || !ticks || fresh && u - was > .4f) continue;
                bool P(float at) => was < at && u >= at;
                if (leg.Does == OrangutanBody.Does.Carry) { Carry1(a, leg, P); continue; }
                if (leg.Does == OrangutanBody.Does.Miss)
                {
                    if (P(.08f)) Ride("RmPalmUnder", () => Bone(a, "hand_r"), 5f, 18f);
                    if (P(.75f)) Ride(Take("RmPalmEmpty", 2), () => Bone(a, "head"), 4f, 18f);                             // C92
                    continue;
                }
                if (!ApeHits.TryGetValue(leg.Move, out var hits) || leg.Move != T.OrangMove.BackLaugh && !Among(apeAt[i], apeAt, 2)) continue;   // (a laugh is always heard)
                foreach (var h in hits)
                {
                    if (!P(h.at)) continue;
                    if (h.name == "RmOrangLaugh") Ride(Take(h.name, h.takes), () => Bone(a, "head"), h.near, h.far, h.gain, Random.Range(.97f, 1.03f));   // it walks backwards meanwhile
                    else Play(Take(h.name, h.takes), Bone(a, h.bone), h.near, h.far, h.gain, Random.Range(.96f, 1.05f));
                }
            }
        }

        // The hand under them, up to its chin and over.
        void Carry1(Ape a, in OrangutanBody.Leg leg, System.Func<float, bool> passes)
        {
            Vector3 Palm() => Bone(a, "hand_r");
            if (passes(.07f)) Ride("RmPalmUnder", Palm, 5f, 18f);                                                         // C86
            if (passes(.4f)) Ride("RmPalmLift", Palm, 5f, 20f);                                                           // C87
            if (passes(1f)) Ride(Take("RmOrangPeer", 2), () => Bone(a, "head"), 4f, 16f);                                  // C88
            if (!passes(TellFrom) && a.was < TellFrom) return;
            var way = leg.Move == T.OrangMove.Up1 || leg.Move == T.OrangMove.Up0 ? T.OrangWay.Up
                : leg.Move == T.OrangMove.Down1 || leg.Move == T.OrangMove.Down0 ? T.OrangWay.Down : T.OrangWay.Flat;
            if (passes(TellFrom)) Ride(way == T.OrangWay.Up ? "RmPalmUp" : "RmPalmDown", Palm, 6f, 24f);                   // C89, C90
            if (passes(T.HandOpen(way))) Play(Take("RmPalmSet", 2), Palm(), 5f, 18f);                                      // C91
            if (way != T.OrangWay.Up && passes(T.HandOpen(way) + SnickerAfter)) Ride(Take("RmOrangSnicker", 2), () => Bone(a, "head"), 6f, 26f);   // C94b, the wrong hand only
        }
    }
}
