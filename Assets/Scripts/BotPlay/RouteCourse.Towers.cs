using System;
using ChessFight.PawnRush;
using UnityEngine;
using B = ChessFight.PawnRush.RookRampartBuilder;
using R = ChessFight.PawnRush.RookRampartTimes;

namespace ChessFight.BotPlay
{
    // The rampart's two siege towers on the prepared ways (R1152; SiegeTower, SiegeBridge): each stands at the outer wall's walk for
    // 4 s, rolls to the middle wall in 12, lets its bridge down on it for 3.4 and rolls back; three ladders inside lead up to the
    // bridge, for one pawn at a time. By pieces alone the crowd that waited for the first ladder stood half on the walk and half on
    // the tower's open back, and fell as it rolled off (16 of the 31 falls of a match, 12-24). By the towers' own clock everybody
    // has a place, and whoever would come up too late for the bridge waits for the other tower (RoutePilot.Towers.cs).
    public sealed partial class RouteCourse
    {
        public sealed class SiegeTowers
        {
            // (from a tower's middle, as RookRampartBuilder.SiegeTowers builds it, which keeps these to itself)
            public static readonly float[] LadderX = { -1.5f, 1.5f, -1.5f };
            public const float Half = B.SiegeW * .5f, Quay = B.SiegeZ0 - Half, BridgeHalf = 1.7f;
            public const int Top = 3, TopSeats = 6;

            // Who goes up with a tower: [tower * 2 + (trip & 1)], the first in line first at its first ladder; who waits at its
            // second and third one [tower * 2 + ladder - 1]; the places before its bridge.
            public readonly RouteLine[] Trips = new RouteLine[B.SiegeX.Length * 2], Steps = new RouteLine[B.SiegeX.Length * 2];
            public readonly RouteSeats Tops = new RouteSeats(B.SiegeX.Length, TopSeats);

            public SiegeTowers()
            {
                for (int i = 0; i < Trips.Length; i++) { Trips[i] = new RouteLine(0); Steps[i] = new RouteLine(0); }
            }

            public void Leave(RoutePilot p)
            {
                foreach (var l in Trips) l.Leave(p);
                foreach (var l in Steps) l.Leave(p);
                Tops.Leave(p);
            }

            // Where a tower's middle is, and how far its bridge is up (degrees).
            public static float Z(int tower, double t)
            {
                R.Siege(t, B.SiegeDelay[tower], B.SiegeZ0, B.SiegeZ1(tower), out float z, out _);
                return z;
            }

            public static float Bridge(int tower, double t)
            {
                R.Siege(t, B.SiegeDelay[tower], B.SiegeZ0, B.SiegeZ1(tower), out _, out float up);
                return up;
            }

            // Its trips, counted from where it stops at the outer wall; when it does; when its bridge is down on the other one.
            public static long Trip(int tower, double t) => (long)Math.Floor((t - B.SiegeDelay[tower]) / R.SiegeCycle);
            public static double Docks(int tower, long trip) => trip * (double)R.SiegeCycle + B.SiegeDelay[tower];
            public const float Lands = R.Boarding + R.Roll + R.BridgeMove, Lifts = Lands + R.BridgeOpen;

            // The tower those feet are in, or on whose bridge (-1: none).
            public static int On(Vector3 p, float feet, double t)
            {
                for (int k = 0; k < B.SiegeX.Length; k++)
                {
                    float x = Mathf.Abs(p.x - B.SiegeX[k]);
                    if (x > Half + .05f || feet < B.W1 - .5f || feet > B.Floors[Top] + 1.6f) continue;
                    float z = p.z - Z(k, t);
                    if (z > -Half - .02f && z < Half + .1f || z > 0f && z < Half + B.BridgeL + .2f && x < BridgeHalf + .2f && feet > B.Floors[Top] - .5f) return k;
                }
                return -1;
            }

            // On which of its floors (0-3).
            public static int Floor(float feet)
            {
                int f = Top;
                while (f > 0 && feet < B.Floors[f] - .5f) f--;
                return f;
            }
        }

        public SiegeTowers Siege { get; private set; }  // (null: this course has none)

        void FindTowers(PawnRushSection section)
        {
            if (section.GetComponentsInChildren<SiegeTower>(true).Length == B.SiegeX.Length) Siege = new SiegeTowers();
        }
    }
}
