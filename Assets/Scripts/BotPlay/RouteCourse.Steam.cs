using System.Collections.Generic;
using ChessFight.PawnRush;
using UnityEngine;
using Lab = ChessFight.PawnRush.RoyalAlchemyLabBuilder;
using T = ChessFight.PawnRush.RoyalAlchemyLabTimes;

namespace ChessFight.BotPlay
{
    public sealed partial class RouteCourse
    {
        // The alchemy lab's steam (R1152): eleven circles that throw whoever stands on one on to the next floor, two at the end of either
        // pier every ten seconds, four on the forked landing and three on the tank's lid every five; the cooling worm that a hot slug
        // goes up every three; the rings of steam that go out over the top deck. (Its bellows, joints and pots: LabFloors.cs.)
        // Of the pressure fork a bot knows what everybody there sees: on the landing which rim is scorched, since it has thrown somebody
        // short, and which is gold (ForkPipes) - never which one has the pressure; on the lid the one that shows itself, while it does.
        public sealed class Steam
        {
            public const int Places = 4, Circles = 11, Spots = 7, Lanes = 2, Next = 3, Rows = 16;
            const float SpotOut = .647f;                  // of a circle's radius from its middle to six of its places (1.1 m; .7 on the lid); the seventh is the middle
            // m between two climbers on the worm, and from those to the next: as the hands take hold of a wall the body is upright on it at
            // once (RagdollPawn.ApplyClimbPose), and its head and hands, at 30 to 60 m/s, floor whoever is within a metre of it, and it too
            const float Lane = 1.4f, Clear = 1.1f, Near = .75f;   // (the slug strikes whoever stands within 0.6 m of the face as it leaves the foot: 12-30)
            const float Body = .3f;
            const float PierMouth = 4.4f;                 // m along a pier to where the tower's top ends beside it
            const float Touches = .935f;                  // of the way to where it is thrown its feet are on the floor's height
            static readonly int[] first = { 0, 2, 4, 8, Circles };
            static readonly float[] high = { Lab.L1, Lab.L3, Lab.L4, Lab.L4 };
            // the worm's face: its foot, the way out from it and along it; the bridge's end before it and the way back over that
            static readonly Vector3 outward = Lab.Polar(Vector2.zero, 1f, Lab.WormDeg, 0f), along = new Vector3(outward.z, 0f, -outward.x),
                                    foot = Lab.Polar(Lab.EastT, Lab.TowerR + Lab.WormDepth, Lab.WormDeg, Lab.L2), back = new Vector3(-Lab.EastDir.x, 0f, -Lab.EastDir.y);
            static readonly Vector3 over = Lab.OnAxis(0f, -14.5f, 0f);      // where the deck goes over into the forked landing

            readonly SteamJump[] jumps;
            readonly ForkPipes fork;
            public readonly RouteSeats Seats = new RouteSeats(Circles, Spots), Line = new RouteSeats(1, Rows);

            Steam(List<SteamJump> all, ForkPipes pipes) { jumps = all.ToArray(); fork = pipes; }

            public static Steam Find(PawnRushSection section)
            {
                if (section.GetComponentInChildren<RoyalAlchemyLabSection>(true) == null) return null;
                var pipes = section.GetComponentInChildren<ForkPipes>(true);
                if (pipes == null || pipes.Count != 7) return null;
                var all = new List<SteamJump>();
                for (int k = 0; k < 7; k++) all.Add(pipes[k]);
                var piers = new List<SteamJump>();
                foreach (var j in section.GetComponentsInChildren<SteamJump>(true)) if (!all.Contains(j)) piers.Add(j);
                if (piers.Count != 4) return null;
                piers.Sort((a, b) => (a.FloorAt.y * 100f + a.FloorAt.z).CompareTo(b.FloorAt.y * 100f + b.FloorAt.z));
                all.InsertRange(0, piers);
                return new Steam(all, pipes);
            }

            // ------------------------------------------------ the circles

            // The place with circles it is on (in the section's frame; feet so high over its floor): 0 the west pier, 1 the east one,
            // 2 the forked landing, 3 the tank's lid. -1: none.
            public static int PlaceAt(Vector3 p, float feet, float more = 0f)
            {
                for (int k = 0; k < Places; k++)
                {
                    if (Mathf.Abs(feet - high[k]) > .8f) continue;
                    bool on = k == 0 ? p.x > -24.2f - more && p.x < Lab.WestPierB.x + 2.3f && Mathf.Abs(p.z - Lab.WestPierB.z) < Lab.CircleSide + 2.3f
                        : k == 1 ? p.x < 25.4f + more && p.x > Lab.EastPierB.x - 2.3f && Mathf.Abs(p.z - Lab.EastPierB.z) < Lab.CircleSide + 2.3f
                        : k == 2 ? OnLanding(p, more)
                        : Flat(p - new Vector3(Lab.TankC.x, 0f, Lab.TankC.y)).magnitude < Lab.TankR + .4f;
                    if (on) return k;
                }
                return -1;
            }

            static bool OnLanding(Vector3 p, float more) => Lab.OnForkLanding(p, .1f + more) && Lab.AxisOf(p).magnitude < Lab.ForkR2 - .9f + more;

            public static int First(int place) => first[place];
            public static int End(int place) => first[place + 1];

            // What there is to see of it: 1 it carries over, -1 it does not, 0 nobody knows yet.
            public int Tells(int circle, double t)
            {
                if (circle < first[2]) return 1;
                int k = circle - first[2], left = 0;
                if (k >= 4) return !jumps[circle].Telling(t) ? 0 : jumps[circle].WeakOn(jumps[circle].NextFire(t)) ? -1 : 1;
                if (fork.Burst(k)) return -1;
                if (fork.Gold(k)) return 1;
                for (int i = 0; i < 4; i++)
                {
                    if (fork.Gold(i)) return -1;
                    if (!fork.Burst(i)) left++;
                }
                return left == 1 ? 1 : 0;
            }

            public float Radius(int circle) => jumps[circle].Radius;

            // On the lid, between its three circles and on none of them: where it waits for the one that shows itself.
            public static Vector3 Between(int k)
            {
                k = ((k % 5) + 5) % 5;
                return Lab.OnAxis(k == 0 ? 0f : (k % 2 == 0 ? .8f : -.8f), k == 0 ? .35f : k < 3 ? -.25f : -1.1f, Lab.L4);
            }

            // Seconds till it throws.
            public float Till(int circle, double t) => (float)(jumps[circle].Period - T.SinceFire(jumps[circle].Period, jumps[circle].Phase, t));

            public Vector3 Spot(int circle, int spot)
            {
                var at = jumps[circle].FloorAt;
                return spot >= Spots - 1 ? at : at + Quaternion.Euler(0f, 60f * spot + 30f, 0f) * new Vector3(SpotOut * jumps[circle].Radius, 0f, 0f);
            }

            // Seconds that place is worse than the best one. From the east pier the steam throws them over the very edge the top deck begins
            // at: from the first circle whoever stood at its back came down on that edge or short of it (29 of 42 fell; of those in front 1
            // of 6), from the second one all of them a metre behind it (10 of 30, one or two at a time).
            public float Worse(int circle, int spot)
            {
                if (circle < first[1] || circle >= first[2]) return 0f;
                var from = Spot(circle, spot);
                var to = jumps[circle].Landing + Flat(from - jumps[circle].FloorAt) * T.JumpSpread;
                float x = Mathf.Lerp(from.x, to.x, Touches) - Lab.StillC.x, z = Mathf.Lerp(from.z, to.z, Touches) - Lab.StillC.y, edge = Lab.DeckHi * Mathf.Deg2Rad;
                return 8f * Mathf.Clamp01((.6f - x * Mathf.Sin(edge) + z * Mathf.Cos(edge)) / .9f);
            }

            // Where it goes for that from there: along the pier first, which is narrower than its head.
            public Vector3 Toward(int circle, int spot, Vector3 p)
            {
                var at = Spot(circle, spot);
                if (circle >= first[2]) return at;
                bool west = circle < first[1];
                Vector3 a = west ? Lab.WestPierA : Lab.EastPierA, b = west ? Lab.WestPierB : Lab.EastPierB;
                float way = Mathf.Sign(b.x - a.x), beside = Mathf.Abs(p.z - Mathf.Lerp(a.z, b.z, (p.x - a.x) / (b.x - a.x)));
                bool off = beside > Lab.BridgeW * .5f - .3f;
                float head = b.x - way * (off ? 1.9f : 1.6f);
                if ((p.x - head) * way > 0f) return at;
                // (beside its middle line first of all back to that; not on it yet, on to it where the tower's round top still goes on
                // beside it: further out there is a corner with no floor)
                float x = p.x + way * (beside > .5f ? .6f : 2f);
                x = off ? a.x + way * PierMouth : way > 0f ? Mathf.Min(head + .4f, x) : Mathf.Max(head - .4f, x);
                return new Vector3(x, at.y, Mathf.Lerp(a.z, b.z, (x - a.x) / (b.x - a.x)) + (off ? 0f : Mathf.Clamp((at.z - b.z) * .2f, -.35f, .35f)));
            }

            // Over a circle, as high as the steam has it soon after it has thrown (feet over the floor; the frame's).
            public bool Rises(Vector3 p, float feet)
            {
                foreach (var j in jumps)
                    if (feet > j.FloorAt.y - .5f && feet < j.FloorAt.y + 4f && Flat(p - j.FloorAt).magnitude < j.Radius + 1.6f) return true;
                return false;
            }

            // Where whoever is thrown from there comes down: the nearest circle's landing (a gold or a brass ring on the floor over there).
            public Vector3 Landing(Vector3 p)
            {
                int best = 0;
                float least = float.MaxValue;
                for (int k = 0; k < Circles; k++)
                {
                    var q = p - jumps[k].FloorAt;
                    if (Mathf.Abs(q.y) > 3f || q.x * q.x + q.z * q.z >= least) continue;
                    least = q.x * q.x + q.z * q.z;
                    best = k;
                }
                return jumps[best].Landing + Flat(p - jumps[best].FloorAt) * T.JumpSpread;
            }

            // ------------------------------------------------ the worm

            public static Vector3 Into => -outward;

            // How far out from the worm's face it is, and how far along it from its middle.
            public static float Before(Vector3 p, out float aside)
            {
                var q = Flat(p - foot);
                aside = Vector3.Dot(q, along);
                return Vector3.Dot(q, outward);
            }

            // On the landing at its foot, or on the last metres of the bridge.
            public static bool AtWorm(Vector3 p, float feet)
            {
                if (Mathf.Abs(feet - Lab.L2) > .8f) return false;
                float before = Before(p, out float aside);
                if (before > -.4f && before < 3f && Mathf.Abs(aside) < 1.7f) return true;
                var q = Flat(p - Lab.WormFoot);
                float gone = Vector3.Dot(q, back);
                return gone > 0f && gone < 8.4f && Mathf.Abs(q.x * back.z - q.z * back.x) < Lab.BridgeW * .5f + .3f;
            }

            // Two abreast at its foot, a step clear of the slug; the next three behind them, and two by two along the bridge.
            public static Vector3 Row(int k)
            {
                if (k < Lanes) return foot + along * ((k - .5f) * Lane) + outward * Near;
                k -= Lanes;
                if (k < Next) return foot + along * ((k - 1) * .95f) + outward * (Near + Clear);
                k -= Next;
                float gone = 4f + k / 2 * 1.05f;
                return Lab.WormFoot + back * gone + new Vector3(-back.z, 0f, back.x) * (k % 2 == 0 ? .5f : -.5f);
            }

            public static int RankOf(int k) => k < Lanes ? 0 : k < Lanes + Next ? 1 : 2 + (k - Lanes - Next) / 2;

            // The way there from the bridge: along its middle as far as the landing, whose corner stands out beside it with nothing before it;
            // and to the far one of the two behind whoever is at the near one.
            public static Vector3 ToRow(int k, Vector3 p)
            {
                float gone = Vector3.Dot(Flat(p - Lab.WormFoot), back);
                if (RankOf(k) < 2 && gone > 2.6f) return Lab.WormFoot + back * Mathf.Max(1.9f, gone - 2.2f);
                if (k == Lanes - 1 && Before(p, out float aside) < Near + 1f && aside < -.1f) return foot + along * .2f + outward * (Near + 1.1f);
                return Row(k);
            }

            // Is there floor so far round it, on the landing or on the bridge? `middle`: the way to where there is most of it.
            public static bool Floored(Vector3 p, float round, out Vector3 middle)
            {
                float before = Before(p, out float aside), half = Lab.WormLanding * .5f, out1 = Lab.WormLanding - Lab.WormDepth;
                var q = Flat(p - Lab.WormFoot);
                float gone = Vector3.Dot(q, back);
                middle = gone > 2.6f ? back * gone - q : foot + outward * (out1 * .45f) - p;
                middle = Flat(middle).normalized;
                return before < out1 - round && before > -Lab.WormDepth && Mathf.Abs(aside) < half - round
                    || gone > 0f && Mathf.Abs(q.x * back.z - q.z * back.x) < Lab.BridgeW * .5f - round;
            }

            // Where the slug's middle is over the worm's foot (it knocks off whoever hangs there and it touches).
            public static float Slug(double t) => T.Slug(t);
            public static double Pumped(double t) => T.Mod(t, T.PumpCycle);

            // ------------------------------------------------ the rings of steam

            // On the top deck, short of the forked landing: how far from the still's middle, and where round it (degrees).
            public static bool OnDeck(Vector3 p, float feet, out float r, out float deg)
            {
                float x = p.x - Lab.StillC.x, z = p.z - Lab.StillC.y;
                r = Mathf.Sqrt(x * x + z * z);
                deg = Mathf.Repeat(Mathf.Atan2(z, x) * Mathf.Rad2Deg, 360f);
                return Mathf.Abs(feet - Lab.L4) < 1.4f && r > Lab.NeckR - .3f && r < Lab.DeckR1 + .5f && deg > Lab.DeckLo - 3f && deg < Lab.DeckHi + 4f && !OnLanding(p, 0f);
            }

            // Clockwise round the still from there, along the middle of the deck, and straight on to the landing at its end.
            public static Vector3 Round(Vector3 p, float r, float deg)
            {
                if (deg < 168f) return Flat(over - p).normalized;
                var o = Flat(p - new Vector3(Lab.StillC.x, 0f, Lab.StillC.y)) / r;
                return (new Vector3(o.z, 0f, -o.x) + o * Mathf.Clamp((5.8f - r) * .8f, -.6f, .6f)).normalized;
            }

            // The way to throw oneself down there: four metres and more of a straight line, so a little inwards; at the end out on to the landing.
            public static Vector3 Under(Vector3 p, float r, float deg)
            {
                if (deg < 176f) return Flat(over - p).normalized;
                var o = Flat(p - new Vector3(Lab.StillC.x, 0f, Lab.StillC.y)) / r;
                return (new Vector3(o.z, 0f, -o.x) - o * .34f * Mathf.Clamp01((r - 4.6f) / 1.2f)).normalized;
            }

            // Seconds till the next ring is at it, so far out (less than nothing: it is there now).
            public static float Meets(float r, double t)
            {
                float since = (float)T.Mod(t, T.LidCycle), wide = T.RingBand + Body, at = (r - wide - Lab.NeckR) / T.RingSpeed - since;
                return at + 2f * wide / T.RingSpeed < 0f ? at + (float)T.LidCycle : at;
            }

            // Whether the rings go out that way.
            public static bool Steamed(float deg) => deg > Lab.SteamFrom - 4f && (deg < Lab.QuietFrom + 3f || deg > Lab.QuietTo - 3f);
        }

        public Steam Stills { get; private set; }     // (null: this course has none)
    }
}
