using System.Collections.Generic;
using System.Reflection;
using ChessFight.PawnRush;
using ChessFight.RagdollLab;
using UnityEngine;

namespace ChessFight.BotPlay
{
    // A great door pushed open (PushGate) on a route-only way: the war room's exit, whose leaves open only while someone
    // holds one and walks it open (8 s alone, sooner with more). The route ran into the shut leaves and the bot stood
    // there jumping until the rescue (wr5, 12-18: two bots 40 s each at the door). A person walks up to a leaf, takes hold
    // of it, leans in until there is room, lets go and goes through the middle. The way pilot does it on its ways
    // (WayPilot.Push); this is the same for a bot on the route.
    public sealed partial class SmartBot
    {
        sealed class Door
        {
            public PushGate Gate;
            public Vector3 Origin;
            public Quaternion Frame;
            public float Half, Open;
        }

        static readonly List<Door> doors = new List<Door>();
        static float doorsAt = -999f;
        public int DoorPushes, DoorThroughs;
        bool doorPushing;

        static float GateField(PushGate g, string name, float fallback)
        {
            var f = typeof(PushGate).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            return f != null && f.FieldType == typeof(float) ? (float)f.GetValue(g) : fallback;
        }

        static void FindDoors()
        {
            if (Time.time - doorsAt < 2f && Time.time >= doorsAt) return;
            doorsAt = Time.time;
            doors.Clear();
            foreach (var g in Object.FindObjectsByType<PushGate>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                var t = g.transform;
                var d = new Door { Gate = g, Origin = t.position, Frame = t.rotation, Half = GateField(g, "openingWidth", 8f) * .5f };
                // (a pawn fits through the middle once the leaves' inner corners leave a body's width: WayMap.GateLinks)
                float openAngle = GateField(g, "openAngle", 100f), thick = GateField(g, "thickness", .5f);
                d.Open = openAngle;
                for (float a = 1f; a < openAngle; a += 1f)
                    if (2f * d.Half * (1f - Mathf.Cos(a * Mathf.Deg2Rad)) - thick * Mathf.Sin(a * Mathf.Deg2Rad) >= .85f) { d.Open = a + 2f; break; }
                doors.Add(d);
            }
        }

        static bool HoldsGate(RagdollPawn pawn, PushGate g)
        {
            for (int i = 0; i < 2; i++)
            {
                var hand = i == 0 ? pawn.handL : pawn.handR;
                if (hand == null || !hand.IsHolding) continue;
                var c = hand.HeldCollider;
                if (c != null && c.GetComponentInParent<PushGate>() == g) return true;
            }
            return false;
        }

        // In front of a shut door the route goes through: the input to take a leaf and walk it open, then through (true).
        bool GateStep(RagdollPawn pawn, Vector3 routeTarget, out PawnInput input)
        {
            input = default;
            FindDoors();
            var feet = pawn.Hips.position - Vector3.up * HipHeight;
            foreach (var d in doors)
            {
                var g = d.Gate;
                if (g == null) continue;
                var q = Quaternion.Inverse(d.Frame) * (feet - d.Origin);
                if (q.z < -4f || q.z > 1f || Mathf.Abs(q.x) > d.Half + .8f || Mathf.Abs(q.y) > 2.5f) continue;
                if ((Quaternion.Inverse(d.Frame) * (routeTarget - d.Origin)).z < -.3f) continue;   // (the route is not through it)
                var through = Flat(d.Frame * Vector3.forward).normalized;
                bool holds = HoldsGate(pawn, g);
                if (g.IsOpen || g.Swing >= d.Open)
                {
                    if (holds) { input.move = through * .3f; input.aim = through; return true; }   // (the button up: the hands open)
                    if (doorPushing) { doorPushing = false; DoorThroughs++; }
                    if (q.z > .6f) return false;
                    // (through the middle, where the leaves leave room)
                    var mid = d.Origin + d.Frame * new Vector3(Mathf.Clamp(q.x, -.3f, .3f), q.y, Mathf.Max(q.z, -.6f) + .8f);
                    var to = Flat(mid - feet);
                    input.move = to.sqrMagnitude > .01f ? to.normalized : through;
                    input.aim = through;
                    Intent = "성문 지나가기";
                    return true;
                }
                Intent = "성문 밀기";
                if (holds)
                {
                    if (!doorPushing)
                    {
                        doorPushing = true;
                        DoorPushes++;
                        world.Line("way_door")?.S("bot", Name).F("swing", g.Swing, "0.#").I("pushers", g.Pushers).V("pos", feet).End();
                    }
                    input.grab = true;
                    input.move = through * .8f;
                    input.aim = through;
                    return true;
                }
                if (!pawn.Grounded) return false;
                // (to the leaf, in front of its ring on this side)
                float side = q.x >= 0f ? 1f : -1f;
                var spot = d.Origin + d.Frame * new Vector3(side * Mathf.Clamp(Mathf.Abs(q.x), .5f, 1.4f), q.y, -.75f);
                var toSpot = Flat(spot - feet);
                float dist = toSpot.magnitude;
                if (dist > .3f)
                {
                    input.move = toSpot / dist;
                    input.aim = dist < 1.2f ? through : toSpot / dist;
                    input.grab = dist < .8f;
                    input.sprint = dist > 2f;
                }
                else
                {
                    input.grab = true;
                    input.move = through * .6f;
                    input.aim = through;
                }
                return true;
            }
            doorPushing = false;
            return false;
        }
    }
}
