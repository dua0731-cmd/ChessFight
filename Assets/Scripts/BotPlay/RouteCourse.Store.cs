using System;
using ChessFight.PawnRush;
using UnityEngine;
using B = ChessFight.PawnRush.PortraitGalleryBuilder;
using Clock = ChessFight.PawnRush.PortraitGalleryTimes;

namespace ChessFight.BotPlay
{
    // The portrait gallery's picture store on the prepared ways (R1152; HangingRack): two racks that shut its passage for four seconds
    // in twelve, from the west to the east, and one at its end that is the only way up, there for eight seconds in fourteen and wide
    // enough for three abreast. The pieces took one bot up it at the moment a person had, 13 s a bot with the gates where people
    // took 8 (12-25). By their own clocks: through a gate by the side that shuts last, and three lanes up the rack, as many one
    // after the other as are up it before it slides in (RoutePilot.Store.cs).
    public sealed partial class RouteCourse
    {
        public sealed class PictureStore
        {
            public const int Gates = 2;
            public const float Before = .62f;             // m before a gate that one stands clear of it
            const float Body = .34f, Lane = 1.4f, Off = .27f;   // a body's half width; m from lane to lane of the climb; from its face to the hips that take hold
            const float Settled = .3f;                    // s before it is all the way out that it may be taken hold of
            public const float Climb = 2.9f;              // s up it and over its edge

            public readonly Face Rungs;                   // the climb: three abreast, out of the reach of each other's hands
            readonly float phase;

            PictureStore(Vector3 origin, float stand, float phase)
            {
                this.phase = phase;
                Rungs = new Face
                {
                    Hold = origin + new Vector3((B.StoreX0 + B.StoreX1) * .5f, B.StoreY + stand, Clock.ClimbZ - .1f - Off), Into = Vector3.forward, Along = Vector3.right,
                    Foot = origin.y + B.StoreY + stand, Top = origin.y + B.BeamY + stand, Breath = .55f, Lanes = new[] { Lane, 0f, -Lane }
                };
            }

            public static PictureStore Find(PawnRushSection section, Vector3 origin, float stand)
            {
                var all = section.GetComponentsInChildren<HangingRack>(false);
                return all.Length == Gates + 1 ? new PictureStore(origin, stand, WayDangers.PhaseOf(all[0])) : null;
            }

            // In the store's passage, on the climb or the first step of the floor over it.
            public static bool On(Vector3 p, float feet) =>
                p.x > B.StoreX0 - .1f && p.x < B.StoreX1 + .1f && p.z > B.StoreZ0 + .3f && p.z < B.StepZ + 1.5f && feet > B.StoreFloor(p.z) - .7f
                && (p.z > Clock.ClimbZ - 1.2f || feet < B.StoreFloor(p.z) + 1.5f);

            public static float GateAt(int gate) => Clock.GateZ[gate];

            // The gate ahead of it (Gates: none).
            public static int Gate(float z)
            {
                int i = 0;
                while (i < Gates && z > Clock.GateZ[i] + .05f) i++;
                return i;
            }

            // Is there room between a gate's edge and the passage's east wall for a body at x, from..to s from now?
            public bool Passes(int gate, float x, double t, float from, float to)
            {
                for (float s = from; ; s += .15f)
                {
                    s = Mathf.Min(s, to);
                    if (B.StoreX0 - .6f + Clock.PanelSlide * Clock.Gate(gate, t + phase + s) > x - Body) return false;
                    if (s >= to) return true;
                }
            }

            // s that one may still begin to go up it (0: not now), and s till one may again.
            public float Open(double t, out float till)
            {
                float u = (float)Clock.Mod(t + phase + Settled, Clock.ClimbCycle), last = Clock.ClimbOut + Settled - Climb;
                till = u < last ? 0f : Clock.ClimbCycle - u;
                return u < last ? last - u : 0f;
            }

            // Where one waits who is not next at a lane: in rows behind them, out of the reach of those who take hold.
            public static Vector3 Wait(int lane, int before)
            {
                int row = Mathf.Min(before, 3) - 1;
                return new Vector3((B.StoreX0 + B.StoreX1) * .5f + (1 - lane) * 1.25f, 0f, Clock.ClimbZ - .1f - Off - 1.5f - .9f * row);
            }
        }

        public PictureStore Store { get; private set; }          // (null: this course has none)
    }
}
