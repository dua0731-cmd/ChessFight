using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;
using Random = UnityEngine.Random;
using T = ChessFight.PawnRush.RoyalMenagerieTimes;

namespace ChessFight.PawnRush
{
    // R1121 12-28, sign 5: the four crabs on their sand bar (the list's B6, C59 - C66), the four crocodiles and the plank bridge
    // over their pond (B7, C67 - C77). The host's word is on every PC already: a grip, a bite and the way down into the water are
    // timed from it.
    public sealed partial class RoyalMenagerieSound
    {
        const float LegsMost = 6f;                 // a crab's steps heard a second
        const float FallCaughtH = 1.85f, FallMissH = 1.7f, RollH = 2f, RollAgainH = 3.3f, SinkMissH = 2.4f;     // T.CrocHuntPath's times (h)

        sealed class Crab
        {
            public BeachCrab device;
            public BeachCrab.Act did;
            public double actAt, clock = double.NaN;
            public readonly long[] stands = new long[CrabGrip.Legs];
            public float legIn, bubbleIn = 3f, shift = -1f;
            public bool known;
        }

        sealed class Croc
        {
            public BridgeCrocodile device;
            public BridgeCrocodile.Does did;
            public bool judged;
            public float u = -1f, h = -1f, loud;
            public AudioSource swim;
        }

        readonly List<Crab> crabs = new List<Crab>();
        readonly List<Vector3> crabAt = new List<Vector3>(), crocAt = new List<Vector3>();
        readonly List<Croc> crocs = new List<Croc>();

        void FindPond()
        {
            foreach (var d in frame.GetComponentsInChildren<BeachCrab>(true)) crabs.Add(new Crab { device = d, did = d.Does, actAt = d.DoesAt });
            foreach (var d in frame.GetComponentsInChildren<BridgeCrocodile>(true)) crocs.Add(new Croc { device = d, did = d.Doing, judged = d.Judged, swim = Loop("RmCrocSwim", d.Index, 3f, 14f) });
        }

        // ------------------------------------------------------------------ the crabs

        void Crabs(bool ticks, float dt)
        {
            crabAt.Clear();
            foreach (var c in crabs) crabAt.Add(c.device.transform.position + Vector3.up * .8f);
            for (int i = 0; i < crabs.Count; i++)
            {
                var c = crabs[i];
                var d = c.device;
                var home = d.transform.parent;
                double now = d.Clock, was = c.clock;
                c.clock = now;
                bool near = Among(crabAt[i], crabAt, 2);
                Vector3 Claw() => home.TransformPoint(d.GripAt(d.Clock));
                Vector3 Held() => Chest(d.Held, Claw());
                if (ticks && !double.IsNaN(was))
                {
                    if (d.Does != c.did || d.DoesAt != c.actAt)
                    {
                        if (d.Does == BeachCrab.Act.Strike) Ride("RmClawOpen", Claw, 4f, 16f);                              // B6
                        else if (d.Does == BeachCrab.Act.Miss && c.did != BeachCrab.Act.Miss) Play(Take("RmClawMiss", 2), Claw(), 5f, 20f);   // C61
                        else if (d.Does == BeachCrab.Act.Lift && c.did != BeachCrab.Act.Lift && c.did != BeachCrab.Act.Shake)
                        {
                            Play(Take("RmClawSnap", 2), Claw(), 6f, 24f);                                                  // C60
                            Ride("RmCrabLift", Held, 5f, 18f);                                                             // C62
                        }
                    }
                    var hold = d.Catch;
                    if (hold != null && (d.Does == BeachCrab.Act.Shake || d.Does == BeachCrab.Act.Lift))
                    {
                        bool P(double at) => was < at && now >= at;
                        for (int j = 0; j < hold.Strokes; j++)
                            if (P(hold.ShakeAt + (hold.LetAt - hold.ShakeAt) * (j + .15) / (hold.Strokes + .5))) Ride(Take("RmCrabShake", 4), Held, 5f, 20f);   // C63
                        if (P(hold.LetAt)) Play("RmCrabSet", Held(), 4f, 16f);                                             // C64
                    }
                    if (near) Legs(c, now, dt);
                    float shift = T.CrabShift(now);
                    bool turns = c.shift >= 0f && d.Does == BeachCrab.Act.Walk && (shift >= T.CrabSwing && c.shift < T.CrabSwing || shift <= 0f && c.shift > 0f);
                    c.shift = shift;
                    if (turns && near)
                    {
                        Play(Take("RmCrabRock", 3), crabAt[i], 3f, 12f, Random.Range(.7f, 1f));                            // C65
                        if (Random.value < .5f) Ride(Take("RmCrabBubble", 2), () => d.transform.position + Vector3.up * .7f, 2f, 8f);   // C66
                    }
                    if (near && (c.bubbleIn -= dt) <= 0f)
                    {
                        c.bubbleIn = Random.Range(5f, 11f);
                        Ride(Take("RmCrabBubble", 2), () => d.transform.position + Vector3.up * .7f, 2f, 8f, Random.Range(.7f, 1f));
                    }
                }
                c.did = d.Does;
                c.actAt = d.DoesAt;
            }
        }

        // C59: the feet of the walk as they come down (CrabGrip.LegAt), so many a second at most.
        void Legs(Crab c, double now, float dt)
        {
            var d = c.device;
            c.legIn -= dt;
            for (int leg = 0; leg < CrabGrip.Legs; leg++)
            {
                float air = CrabGrip.LegAt(d.Index, leg, now, out long stand, out _);
                if (air > 0f || stand == c.stands[leg]) continue;
                c.stands[leg] = stand;
                if (!c.known || c.legIn > 0f || d.Does == BeachCrab.Act.Shake || d.Does == BeachCrab.Act.Lift) continue;
                c.legIn = 1f / LegsMost;
                Play(Take("RmCrabLeg", 5), d.transform.TransformPoint(CrabGrip.LegSpot(leg)), 3f, 14f, Random.Range(.7f, 1f), Random.Range(.92f, 1.1f));
            }
            c.known = true;
        }

        // ------------------------------------------------------------------ the crocodiles

        void Crocodiles(bool ticks, float dt)
        {
            crocAt.Clear();
            foreach (var c in crocs) crocAt.Add(Surface(c.device.transform.position));
            for (int i = 0; i < crocs.Count; i++)
            {
                var c = crocs[i];
                var d = c.device;
                var home = d.transform.parent;
                var does = d.Doing;
                float u = (float)(d.Clock - d.Since), was = does != c.did ? -1f : c.u, h = d.PathTime(d.Clock), h0 = c.h;
                c.u = u;
                c.h = h;
                Vector3 ring = home.TransformPoint(d.RingNow(d.Clock));
                Vector3 Self() => Surface(d.transform.position);
                Vector3 Held() => Gone(d.Held) ? home.TransformPoint(d.GripAt(d.Clock)) : Chest(d.Held, ring);
                bool At(float s) => was < s && u >= s;
                bool Way(float at) => h0 >= 0f && h >= 0f && h0 < at && h >= at;
                if (ticks)
                {
                    if (does == BridgeCrocodile.Does.Lock && At(0f)) Ride("RmCrocWell", () => home.TransformPoint(d.RingNow(d.Clock)), 5f, 22f);   // B7
                    if (does == BridgeCrocodile.Does.Bite)
                    {
                        if (At(0f))
                        {
                            Play(Take("RmCrocLunge", 2), ring, 6f, 28f);                                                   // C68
                            Play(Take("RmPlankThump", 2), ring, 4f, 20f);                                                  // C75
                            wetPlanks.Add((Local(ring), Time.time + WetFor));                                              // A14
                            Vector3 under = ring - Vector3.up * .5f;
                            for (int j = 0; j < 3; j++) After(1.6f + 1.5f * j + Random.Range(0f, .5f), Take("RmPlankDrip", 2), () => under, 2f, 8f, 1f - .2f * j);   // C77
                        }
                    }
                    if (d.Judged && !c.judged)
                    {
                        if (d.Caught)
                        {
                            Play(Take("RmCrocBite", 2), Held(), 7f, 28f);                                                  // C69
                            Ride("RmCrocDrag", Held, 5f, 22f);                                                             // C71
                            After(.18f, Take("RmPlankThump", 2), () => ring, 4f, 20f, .8f, .94f);
                        }
                        else Play(Take("RmCrocClack", 2), Held(), 6f, 24f);                                                // C70
                    }
                    if (d.Judged)
                    {
                        bool caught = d.Caught;
                        if (Way(caught ? FallCaughtH : FallMissH)) Play(Take("RmCrocFall", 2), Self(), 6f, 30f, caught ? 1f : .8f);   // C72
                        if (caught && (Way(RollH) || Way(RollAgainH))) Ride("RmCrocRoll", Self, 5f, 24f);                  // C73
                        if (Way(caught ? T.CrocLetGoH : SinkMissH)) Ride(Take("RmCrocSink", 2), Self, 3f, 14f);             // C74
                    }
                    if (does == BridgeCrocodile.Does.Wait && c.did == BridgeCrocodile.Does.Track) Ride(Take("RmCrocSink", 2), Self, 3f, 14f, .8f, 1.06f);   // to its post
                }
                bool swims = does != BridgeCrocodile.Does.Lock && does != BridgeCrocodile.Does.Bite && does != BridgeCrocodile.Does.Recover;
                float want = swims && Among(crocAt[i], crocAt, 2) ? Mathf.Clamp01(Mathf.Abs(d.Speed) / 2f) : 0f;
                c.loud = Mathf.MoveTowards(c.loud, want, dt * 1.5f);
                Hold(c.swim, "RmCrocSwim", crocAt[i], c.loud, Mathf.Lerp(.9f, 1.12f, Mathf.Abs(d.Speed) / 3f));              // C67
                c.did = does;
                c.judged = d.Judged;
            }
        }

        // The water over a crocodile.
        Vector3 Surface(Vector3 world)
        {
            var p = Local(world);
            p.y = T.PoolWater;
            return World(p);
        }
    }
}
