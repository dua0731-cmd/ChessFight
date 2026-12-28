using System;
using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;
using Random = UnityEngine.Random;
using T = ChessFight.PawnRush.RoyalMenagerieTimes;

namespace ChessFight.PawnRush
{
    // R1121 12-28, sign 2: the four elephants on the chess board and the one by the wall (the list's B2, B3, C18 - C36). What
    // each does and since when is the host's word already on every PC; a foot, an ear and a tail are heard where the model has
    // them (the grey box has none of those).
    public sealed partial class RoyalMenagerieSound
    {
        const float SpinFrom = T.LiftT + T.StareT + T.PullT, WallRackB = 82f;

        sealed class Sole { public Transform bone; public bool down, known; public Vector3 was; public float low = 99f, moved; }

        sealed class Elephant
        {
            public HuntingElephant device;
            public ElephantMotion motion;
            public Transform head, tip;
            public readonly Transform[] ears = new Transform[2];
            public Transform tail;
            public readonly Sole[] soles = new Sole[4];
            public HuntingElephant.Does did;
            public float u = -1f, rumbleIn = 2f, snuffIn = 2f, fan, swish;
            public Vector3 held;
        }

        readonly List<Elephant> elephants = new List<Elephant>();
        readonly List<Vector3> elephantAt = new List<Vector3>();
        Elephant wall;
        float breatheIn = 2f, munchIn = 4f, pullIn = 7f;
        static readonly string[] SoleNames = { "hand_l", "hand_r", "foot_l", "foot_r" };

        void FindElephants()
        {
            if (elephants.Count == 0)
                foreach (var d in frame.GetComponentsInChildren<HuntingElephant>(true)) elephants.Add(new Elephant { device = d, did = d.Doing });
            bool all = wall != null;
            foreach (var e in elephants) all &= e.motion != null;
            if (all) return;
            foreach (var m in frame.GetComponentsInChildren<ElephantMotion>(true))
            {
                if (m.Model == null) continue;
                Elephant e = null;
                if (m.Device == null) { if (wall != null) continue; e = wall = new Elephant(); }
                else foreach (var one in elephants) if (one.device == m.Device) e = one;
                if (e == null || e.motion != null) continue;
                e.motion = m;
                foreach (var t in m.Model.GetComponentsInChildren<Transform>(true))
                {
                    int k = Array.IndexOf(SoleNames, t.name);
                    if (k >= 0 && e.soles[k] == null) e.soles[k] = new Sole { bone = t };
                    else if (t.name == "trunk_tip") e.tip = t;
                    else if (t.name == "head") e.head = t;
                    else if (t.name == "ear_01_l") e.ears[0] = t;
                    else if (t.name == "ear_01_r") e.ears[1] = t;
                    else if (t.name == "tail_03") e.tail = t;
                }
            }
        }

        static Vector3 HeadOf(Elephant e) => e.head != null ? e.head.position : e.device != null ? e.device.transform.position + Vector3.up * 3.4f : Vector3.zero;

        void Elephants(bool ticks, float dt)
        {
            elephantAt.Clear();
            foreach (var e in elephants) elephantAt.Add(e.device.transform.position + Vector3.up * 2f);
            for (int i = 0; i < elephants.Count; i++)
            {
                var e = elephants[i];
                var d = e.device;
                var home = d.transform.parent;
                var does = d.Doing;
                float u = (float)(d.Clock - d.Since), was = does != e.did ? -1f : e.u;
                bool near = Among(elephantAt[i], elephantAt, 2);
                bool At(float s) => ticks && was < s && u >= s;
                Vector3 Tip() => e.tip != null ? e.tip.position : home.TransformPoint(d.RingAt + Vector3.up);
                if (!Gone(d.Caught)) e.held = Chest(d.Caught, e.held);
                Vector3 Held() { if (!Gone(d.Caught)) e.held = Chest(d.Caught, e.held); return e.held; }
                switch (does)
                {
                    case HuntingElephant.Does.Track:
                        if (ticks && does != e.did && (e.did == HuntingElephant.Does.Idle || e.did == HuntingElephant.Does.Back))
                        {
                            Ride(Take("RmElephantNotice", 2), () => HeadOf(e), 5f, 22f);                                       // B2
                            e.rumbleIn = Random.Range(1.6f, 3f);
                        }
                        if ((e.rumbleIn -= dt) <= 0f && ticks)
                        {
                            e.rumbleIn = Random.Range(3f, 5f);
                            if (near) Ride(Take("RmElephantRumble", 2), () => HeadOf(e), 5f, 22f, Random.Range(.8f, 1f));      // C20
                        }
                        break;
                    case HuntingElephant.Does.Lock:
                        if (At(0f)) Ride("RmTrunkInhale", Tip, 5f, 22f);                                                    // B3
                        if (At(.10f)) Ride(Take("RmTrunkReach", 2), Tip, 5f, 20f);                                           // C21
                        break;
                    case HuntingElephant.Does.Hold:
                        if (At(0f))
                        {
                            e.held = Chest(d.Caught, home.TransformPoint(d.ClosedAt));
                            Ride(Take("RmTrunkCoil", 2), Held, 6f, 24f);                                                     // C22
                        }
                        if (At(.12f)) Ride("RmTrunkLift", Held, 5f, 20f);                                                    // C23
                        if (At(T.LiftT)) Ride("RmTrunkPeer", () => HeadOf(e), 4f, 14f);                                      // C24
                        if (At(T.LiftT + T.StareT)) Ride("RmTrunkUnwind", Held, 6f, 24f);                                    // C25
                        if (At(SpinFrom)) Ride("RmPawnSpin", Held, 5f, 20f);                                                 // C26
                        if (At(SpinFrom + .25f)) Ride(Take("RmElephantTrumpet", 3), Tip, 8f, 45f);                           // C27
                        break;
                    case HuntingElephant.Does.Empty:
                        if (At(0f)) Ride(Take("RmTrunkEmpty", 2), Tip, 5f, 20f);                                             // C28
                        break;
                }
                if (e.motion != null && ticks)
                {
                    if (near) Soles(e, dt);
                    if (near && Off(elephantAt[i]) < 16f) Habits(e, d.Index, d.Clock, does == HuntingElephant.Does.Idle || does == HuntingElephant.Does.Back, d.Grazing && e.motion.GrazeWeight > .5f, dt);
                }
                e.did = does;
                e.u = u;
            }
        }

        // C18, C19: a foot come down (RoyalMenagerieFx's own rule), on the square that lies under it.
        void Soles(Elephant e, float dt)
        {
            foreach (var f in e.soles)
            {
                if (f == null || f.bone == null) continue;
                Vector3 p = Local(f.bone.position), v = (p - f.was) / dt;
                bool jumped = !f.known || (p - f.was).sqrMagnitude > 1f;
                f.was = p;
                f.known = true;
                f.low = Mathf.Min(f.low, p.y);
                bool was = f.down;
                f.down = was ? p.y < f.low + .10f : p.y < f.low + .035f;
                if (jumped) continue;
                v.y = 0f;
                if (!f.down) { f.moved = Mathf.Max(f.moved, v.magnitude); continue; }
                if (!was && f.moved > .6f)
                    Play(Take(!OnBoard(p) || Light(p) ? "RmElephantStepMarble" : "RmElephantStepWood", 3), f.bone.position, 5f, 24f, Mathf.Lerp(.55f, 1f, f.moved / 4f), Random.Range(.94f, 1.05f));
                f.moved = 0f;
            }
        }

        // C29 - C31: an ear's flap and the tail's swish as the model's habits have them, its trunk over the floor.
        void Habits(Elephant e, int seed, double clock, bool idle, bool grazes, float dt)
        {
            var h = ElephantFidget.At(seed, clock);
            if (e.fan < .5f && h.fan >= .5f)
            {
                var ear1 = e.ears[0] != null && e.ears[1] != null && Off(e.ears[1].position) < Off(e.ears[0].position) ? e.ears[1] : e.ears[0];
                if (ear1 != null) Play(Take("RmElephantEar", 3), ear1.position, 3f, 14f, Random.Range(.7f, 1f), Random.Range(.94f, 1.06f));
            }
            e.fan = h.fan;
            float swish = Mathf.Abs(h.tail);
            if (e.swish < .55f && swish >= .55f && e.tail != null) Play(Take("RmElephantTail", 2), e.tail.position, 2f, 10f, 1f, Random.Range(.92f, 1.08f));
            e.swish = swish;
            if (!idle || !(grazes || h.sniff > .5f || Mathf.Abs(h.sweep) > .5f) || e.tip == null) return;
            if ((e.snuffIn -= dt) > 0f) return;
            e.snuffIn = Random.Range(2.2f, 4f);
            Ride(Take("RmTrunkSnuffle", 3), () => e.tip.position, 3f, 12f, Random.Range(.7f, 1f));
        }

        // C32, C33, C36: the big one by the wall, its breath and its hay.
        void WallElephant(bool ticks, float dt)
        {
            if (wall == null || !ticks) return;
            Vector3 head = HeadOf(wall);
            if (Off(head) > 22f) return;
            if ((breatheIn -= dt) <= 0f)
            {
                breatheIn = Random.Range(3.8f, 5.2f);
                Ride(Take("RmWallElephantBreath", 2), () => HeadOf(wall), 4f, 18f, Random.Range(.8f, 1f));
            }
            if ((pullIn -= dt) <= 0f)
            {
                pullIn = Random.Range(9f, 14f);
                munchIn = 1.6f;
                Play(Take("RmHayPull", 2), World(T.P(WallRackB, T.TierR0 - .3f, 3.5f)), 3f, 12f);
            }
            if ((munchIn -= dt) <= 0f)
            {
                munchIn = Random.Range(1.5f, 2.6f);
                Ride(Take("RmWallElephantMunch", 3), () => HeadOf(wall) - Vector3.up * .6f, 4f, 16f, Random.Range(.75f, 1f));
            }
            Habits(wall, 100, ObstacleClock.Now, false, false, dt);
        }
    }
}
