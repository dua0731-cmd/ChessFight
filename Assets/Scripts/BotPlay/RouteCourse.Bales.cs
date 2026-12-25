using ChessFight.PawnRush;
using UnityEngine;
using B = ChessFight.PawnRush.KnightStablesBuilder;
using T = ChessFight.PawnRush.KnightStablesTimes;

namespace ChessFight.BotPlay
{
    // The stables' hay stair on the prepared ways (R1152; HayPiles): two flights of bales, nine metres wide, the three lowest steps of
    // each taken away one after another every fifteen seconds and thrown back again. A person's piece up it is good for the moment
    // they went up at - by the whole stair, by the wall that is left of it - and for the one place across it: twelve bots took 23 s
    // each there where people take five, one behind the other (12-25). Which steps are there now and in a second everybody can see,
    // so the bots go by that, side by side (RoutePilot.Bales.cs).
    public sealed partial class RouteCourse
    {
        public sealed class Bales
        {
            public const int Lanes = 5;
            public const float Lane0 = B.InX0 + .9f, Wide = 1.4f;   // (east of them stand the two hands who throw the bales)
            const float Runs = 2.9f;                      // m/s to the next step
            public const float Hop = .65f;                // m that a jump alone gets up
            const float Strikes = T.HayLift + .4f * T.HayFall;   // s after it is picked up that a bale floors whoever is where it falls

            public static Bales Find(PawnRushSection section)
            {
                var of = section.GetComponentInChildren<HayPiles>(true);
                return of != null && of.isActiveAndEnabled && of.Piles == 2 ? new Bales() : null;
            }

            public static float Z0(int pile) => pile == 0 ? B.Pile1Z : B.Pile2Z;
            static int Steps(int pile) => pile == 0 ? B.Pile1N : B.Pile2N;
            static float Base(int pile) => pile == 0 ? 0f : B.LandingY;
            public static float LaneX(int lane) => Lane0 + lane * Wide;

            // The flight those feet are before or on (-1: neither).
            public static int Pile(Vector3 p, float feet)
            {
                if (p.x < B.InX0 - .3f || p.x > B.InX1 + .3f || feet < -.4f) return -1;
                if (p.z < B.LandingZ0 + .3f) return p.z > B.AisleZ0 + .4f && (p.x < -32f || p.z > B.AisleZ1 - .4f) ? 0 : -1;   // (clear of the last horse)
                return p.z < B.LoftZ0 + .5f && feet > B.LandingY - .5f ? 1 : -1;
            }

            // How high it is up to at a step, by the bales that are there at a time (feet; section frame).
            public static float Top(int pile, int step, double t) =>
                step < 0 || T.HayColumn(pile, step, t, out _) != 0 ? Base(pile) : Base(pile) + (Mathf.Min(step, Steps(pile) - 1) + 1) * T.BaleH;

            public static int Step(int pile, float z) => z < Z0(pile) ? -1 : Mathf.Min((int)((z - Z0(pile)) / T.BaleD), Steps(pile));

            // s till the bale comes down where a step is missing; till a step that is there is taken (99: not a loose one).
            static float Falls(int pile, int step, double t) => step < 0 || step >= T.HayLoose ? 99f : (float)T.Mod(T.HayThrow[T.HayLoose - 1 - step] + Strikes - (t - T.HayAt[pile]), T.HayCycle);
            static float Taken(int pile, int step, double t) => step < 0 || step >= T.HayLoose ? 99f : (float)T.Mod(T.HayTake[step] - (t - T.HayAt[pile]), T.HayCycle);

            // The next step that is higher than those feet from there on, and how much (none: 0).
            public static int Next(int pile, float z, float feet, double t, out float rise)
            {
                rise = 0f;
                for (int j = Step(pile, z - .1f) + 1; j < Steps(pile); j++)
                    if ((rise = Top(pile, j, t) - feet) > .2f) return j;
                rise = 0f;
                return -1;
            }

            static float Climbs(float rise) => rise < Hop ? .42f : rise < 1.2f ? .9f : rise < 1.7f ? 1.2f : 1.6f;

            // Going up from there now: is it past the loose steps before one of them is taken from under it or comes down on it?
            // (Once it is on its way, only what is sure to do so turns it back.)
            public static bool Goes(int pile, float z, float feet, double t, bool going)
            {
                float spare = going ? -.1f : .15f;
                for (int n = 0; n < 8; n++)
                {
                    int here = Step(pile, z), j = Next(pile, z, feet, t, out float rise);
                    if (here >= T.HayLoose || j < 0) return true;
                    float at = Z0(pile) + j * T.BaleD - .3f, run = Mathf.Max(0f, at - z) / Runs, up = Climbs(rise);
                    // (over the gaps, and at the foot of that step while it goes up it)
                    for (int i = Mathf.Max(0, here); i < j; i++)
                    {
                        float from = Mathf.Max(0f, (Z0(pile) + i * T.BaleD - .3f - z) / Runs), till = i == j - 1 ? run + up : (Z0(pile) + (i + 1) * T.BaleD + .3f - z) / Runs;
                        bool there = T.HayColumn(pile, i, t, out _) == 0;
                        float when = there ? Taken(pile, i, t) : Falls(pile, i, t);
                        if (when > from - spare && when < till + (there ? spare - .35f : spare)) return false;
                    }
                    // (and the step itself is there till it is on the next)
                    if (Taken(pile, j, t) < run + up + spare + .15f) return false;
                    t += run + up;
                    z = Mathf.Max(z, Z0(pile) + j * T.BaleD + .3f);
                    feet = Top(pile, j, t);
                }
                return true;
            }

            // How far forward it can stand and wait for that: before the first step that is up, unless a bale comes down there or the
            // one it would stand on goes meanwhile; else before the flight.
            public static float Waits(int pile, float z, float feet, double t)
            {
                int j = Next(pile, z, feet, t, out _);
                if (j > 0)
                {
                    float at = Z0(pile) + j * T.BaleD - .5f;
                    bool safe = true;
                    for (int i = Mathf.Max(0, Step(pile, z)); i < j; i++) if (T.HayColumn(pile, i, t, out _) != 0 && Falls(pile, i, t) < 2.8f) safe = false;
                    if (safe && Falls(pile, j - 1, t) > 2.8f) return at;
                }
                return Z0(pile) - .6f;
            }

            // Who goes up where.
            public readonly RoutePilot[,] In = new RoutePilot[2, Lanes];
            public readonly double[,] Till = new double[2, Lanes];

            public bool Open(int pile, int lane, RoutePilot who, double now) => In[pile, lane] == null || In[pile, lane] == who || Till[pile, lane] <= now || Till[pile, lane] > now + 2.0;

            public void Say(int pile, int lane, RoutePilot who, double now)
            {
                Leave(who, pile, lane);
                In[pile, lane] = who;
                Till[pile, lane] = now + .5;
            }

            public void Leave(RoutePilot who, int pile = -1, int lane = -1)
            {
                for (int k = 0; k < 2; k++) for (int i = 0; i < Lanes; i++) if (In[k, i] == who && !(k == pile && i == lane)) In[k, i] = null;
            }
        }

        public Bales Hay { get; private set; }         // (null: this course has none)
    }
}
