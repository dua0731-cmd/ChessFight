using System;
using ChessFight.Gameplay;
using ChessFight.PawnRush;
using ChessFight.RagdollLab;
using UnityEngine;
using PawnState = ChessFight.RagdollLab.PawnState;
using KS = ChessFight.PawnRush.KnightStablesBuilder;
using KT = ChessFight.PawnRush.KnightStablesTimes;

namespace ChessFight.BotPlay
{
    // 나이트 마구간 ④ the east wing's roof: its landing (x 26.5 - 36, z 44 - 47, no rail on its east end), the ridge catwalk
    // (x 34 - 36, its east rail from z 47) and the three forge chimneys east of it (z 52, 61, 70: the vent glows 0.6 s, then
    // 0.7 s of sparks sweep its 3 m of catwalk west into the gutter, KnightStablesTimes.Chimney). s5 (12-19): 143 falls in
    // 12 bots under "4 대장간 굴뚝 불티", but none from the sparks - the bots went off the landing's east end onto the east roof
    // (36 degrees, not held) by a dive of the route's rules or a walk the way map planned on it, walked north along it under
    // the rail and slid off its eave (x 40, 19 m down), or stood in its corner at the tower (4 rescues). What a person does:
    //   - from the landing to the catwalk's middle line (x 35.1) by a walk, never east of it ("stables_roof_on");
    //   - on the catwalk, at each chimney: wait 0.6 m short of its gust's reach while the vent will glow or spark before it
    //     is through, and run through in the quiet after a gust ("stables_spark_wait", "stables_spark_go");
    //   - on the east roof: back along it, clear of the chimneys' feet (x 38.4), to the landing's open end and up onto the
    //     landing ("stables_roof_back").
    // Up to the tack wall's foot (z 79.3): RouteClimb from there. Off with -botNoStables.
    public sealed partial class PawnRushBotRunner
    {
        const float CatLine = 35.1f, SparkReach = KT.GustL * .5f + .4f, SparkV = 3f, RoofEnd = 79.3f, SlopeWalkX = 38.4f;

        // Chimney i quiet (not glowing, no sparks) all of [t0, t1].
        static bool ChimneyQuiet(int i, double t0, double t1)
        {
            for (double t = t0; t <= t1 + 1e-4; t += .04)
                if (KT.Chimney(i, t) != 0) return false;
            return true;
        }

        bool StablesRoof(Bot b, Stables s, StablesRun r, RagdollPawn pawn, Vector3 feet, float clock, ref PawnInput input)
        {
            bool slope = feet.x > KS.CatX1 - .05f && feet.x < KS.EastX1 + .3f && feet.z > KS.LandZ0 - .3f && feet.z < KS.CatZ1 + .3f
                         && feet.y > KS.EaveY - .8f && feet.y < KS.RoofY - .25f;
            bool landing = feet.x > KS.LandX0 && feet.x < KS.CatX1 + .1f && feet.z > KS.LandZ0 - .2f && feet.z < KS.LandZ1 + .3f;
            bool catwalk = feet.x > KS.CatX0 - .35f && feet.x < KS.CatX1 + .1f && feet.z >= KS.LandZ1 + .3f && feet.z < RoofEnd;
            bool deck = (landing || catwalk) && feet.y > KS.RoofY - .6f && feet.y < KS.RoofY + 1.6f;
            if (!slope && !deck)
            {
                r.Roof = r.Back = false;
                r.Spark = -1;
                return false;
            }
            if (pawn.State != PawnState.Active || !pawn.Grounded) return false;
            if (slope)
            {
                if (!r.Back)
                {
                    r.Back = true;
                    log.Line("stables_roof_back", clock).S("bot", b.Name).V("at", feet).End();
                }
                // (south along the roof below the chimneys' feet, then up its last metre onto the landing where no rail stands)
                var to = feet.z > KS.LandZ1 - .4f ? new Vector3(SlopeWalkX, feet.y, KS.LandZ0 + 1.4f) : new Vector3(CatLine, feet.y, KS.LandZ0 + 1.5f);
                StWalk(s, feet, to, Vector3.left, .6f, false, ref input);
                return true;
            }
            r.Back = false;
            if (!r.Roof)
            {
                r.Roof = true;
                log.Line("stables_roof_on", clock).S("bot", b.Name).V("at", feet).End();
            }
            if (landing && feet.z < KS.LandZ1 + .3f)
            {
                // (a walk to the catwalk's line north of the landing: no dive, nothing east of the line)
                StWalk(s, feet, new Vector3(CatLine, feet.y, KS.LandZ1 + 1.1f), Vector3.forward, 1.2f, false, ref input);
                return true;
            }
            // the next chimney whose gust's reach is not yet behind it
            int i = -1;
            for (int k = 0; k < KT.ChimneyZ.Length; k++)
                if (feet.z < KT.ChimneyZ[k] + SparkReach) { i = k; break; }
            if (i < 0)
            {
                StWalk(s, feet, new Vector3(CatLine, feet.y, RoofEnd + 1f), Vector3.forward, .8f, true, ref input);
                return true;
            }
            float a = KT.ChimneyZ[i] - SparkReach, e = KT.ChimneyZ[i] + SparkReach;
            var through = new Vector3(CatLine, feet.y, e + 1.2f);
            if (feet.z >= a - .05f || r.Spark == i)
            {
                // in its reach, or set off: on through it, running
                StWalk(s, feet, through, Vector3.forward, .2f, true, ref input);
                return true;
            }
            double now = ObstacleClock.Now;
            float margin = .08f + .04f * (b.Index % 3);
            float tIn = Mathf.Max(0f, a - feet.z) / SparkV, tOut = (e - feet.z) / SparkV + .15f;   // (+ the start from standing)
            if (ChimneyQuiet(i, now + tIn - margin, now + tOut + margin))
            {
                r.Spark = i;
                r.Sparks++;
                log.Line("stables_spark_go", clock).S("bot", b.Name).I("chimney", i).F("waited", r.SparkWait >= 0f ? clock - r.SparkWait : 0f, "0.#")
                   .F("z", feet.z, "0.#").I("state", KT.Chimney(i, now)).End();
                r.SparkWait = -1f;
                StWalk(s, feet, through, Vector3.forward, .2f, true, ref input);
                return true;
            }
            // short of its reach while it will glow or spark before this one is through
            float waitZ = a - .55f;
            if (r.SparkWait < 0f && feet.z > waitZ - .8f)
            {
                r.SparkWait = clock;
                log.Line("stables_spark_wait", clock).S("bot", b.Name).I("chimney", i).I("state", KT.Chimney(i, now)).F("z", feet.z, "0.#").End();
            }
            if (feet.z > waitZ) StWalk(s, feet, new Vector3(CatLine, feet.y, feet.z), Vector3.forward, .5f, false, ref input);
            else StWalk(s, feet, new Vector3(CatLine, feet.y, waitZ), Vector3.forward, .8f, feet.z < waitZ - 3f, ref input);
            return true;
        }
    }
}
