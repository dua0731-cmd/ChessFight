using System;
using System.Collections.Generic;
using ChessFight.RagdollLab;
using UnityEngine;

namespace ChessFight.BotPlay
{
    // Lying in wait on top of a wall (12-25; dy: "harass each other ... as clever as people"): whoever stands up there and sees one of
    // the others on his way up now and then lets the race be for a moment, stands behind the place where he will come over the
    // edge, and takes hold of him there and throws him down again (WsAct Lurk, then the hold and the throw of an "edge" act,
    // SmartBot.Prey.cs). One look a climb, by its nature and by what that one has done to it. -botNoAmbush: none of it.
    public sealed partial class SmartBot
    {
        public static readonly bool NoAmbush = Array.IndexOf(BotPlayConfig.Args, "-botNoAmbush") >= 0;

        const float LurkFar = 5f, LurkDeep = 4.5f, LurkLeast = .5f;   // m to him along the floor; how far under the edge he may be yet, and must be
        const float LurkOver = .85f, LurkBehind = 1.05f;   // m from his hips on the wall to where he stands once he is up; from there to where it waits
        const float LurkUp = 1.25f;                   // m/s he comes up at, about
        double lurkNext, lurkSeen;
        Vector3 lurkAt, lurkRim;
        readonly Dictionary<SmartBot, double> lurkRolled = new Dictionary<SmartBot, double>();
        public int Lurks, LurkMeets;

        // One of them is coming up a wall whose top is this floor: does it wait for him there?
        bool Ambush(RagdollPawn pawn, ref PawnInput input)
        {
            if (NoAmbush || NoPounce || Ways == null || T < lurkNext) return false;
            lurkNext = T + .2;
            if (!pawn.Grounded || pawn.Grabbing || pawn.Stamina < .2f || wsBudget < 4f || Ways.Tied(T) != 0 || WsBrawled()) return false;
            var me = pawn.Hips.position;
            foreach (var x in world.Bots)
            {
                if (!Hittable(x) || !x.Pawn.Climbing || WsDist(x) > LurkFar) continue;
                float deep = me.y - x.Pawn.Hips.position.y;
                if (deep < LurkLeast || deep > LurkDeep || lurkRolled.TryGetValue(x, out double at) && T - at < 6.0 || WsSpent(x) || Enough(x)) continue;
                if (!LurkPlace(x, me)) continue;
                lurkRolled[x] = T;
                double odds = .08 + .4 * Malice + (Has(x).Go ? .3 : 0.0);
                if (rng.NextDouble() > odds || Flat(lurkAt - me).magnitude / 2.6f > deep / LurkUp + .4f || !world.Claim(this, x, T, T + 4.0)) continue;
                WsStart(x, "ambush", deep / LurkUp + 2.2f, "wall");
                wsAct = WsAct.Lurk;
                wsGrab = wsThrow = true;
                lurkSeen = T;
                lurkNext = T + 10.0 + 25.0 * (1f - Malice) * rng.NextDouble();
                Lurks++;
                return LurkStep(pawn, ref input);
            }
            return false;
        }

        // Where he comes over the edge, if that is this floor, and the place behind it, with floor all the way there and round it.
        bool LurkPlace(SmartBot x, Vector3 me)
        {
            if (!RouteCourse.Room()) return false;
            var course = Ways.Course;
            var into = Flat(x.Pawn.Facing).normalized;
            var rim = x.Pawn.Hips.position + into * LurkOver;
            rim.y = me.y;
            if (into.sqrMagnitude < .5f || !course.Under(rim, out var on) || Mathf.Abs(on.y - me.y) > .4f) return false;
            // (the edge between them, and not a wall that goes on up behind it)
            var brink = course.BrinkAt(on);
            if (brink.At > 1.2f || Vector3.Angle(brink.Way, -into) > 50f) return false;
            if (!course.Under(on + into * LurkBehind, out var at) || Mathf.Abs(at.y - on.y) > .3f || course.BrinkAt(at).At < .7f || !course.Walk(on, at) || !course.Walk(me, at)) return false;
            lurkRim = on;
            lurkAt = at;
            return true;
        }

        bool LurkStep(RagdollPawn pawn, ref PawnInput input)
        {
            var x = wsTarget;
            var me = pawn.Hips.position;
            bool climbs = x.Pawn.Climbing || x.Pawn.ToppingOut;
            if (climbs) { lurkSeen = T; if (x.Pawn.Climbing && T >= preyLook) { preyLook = T + .15; LurkPlace(x, me); } }
            else if (x.Pawn.State == PawnState.Active && x.Pawn.Grounded && Mathf.Abs(x.Pawn.Hips.position.y - me.y) < .6f)
            {
                // (there he is)
                LurkMeets++;
                world.Line("way_ambush")?.S("bot", Name).S("on", x.Name).F("waited", (float)(T - wsSince), "0.#").F("d", WsDist(x), "0.##").End();
                wsAct = WsAct.Chase;
                wsWhy = "edge";
                wsGrab = wsThrow = wsOver = true;
                wsUntil = T + 2.5;
                return WsAct_(pawn, ref input);
            }
            else if (T - lurkSeen > .4) { WsEnd("gone"); return false; }
            if (Ways.Course.Quiet(me, T, .8f) < .6f) { WsEnd("not_calm"); return false; }
            Intent = "벽 위에서 기다리기";
            var q = Flat(lurkAt - (me + Flat(pawn.Hips.linearVelocity) * .085f));
            float d = q.magnitude;
            var rim = Flat(lurkRim - me).normalized;
            // (a body faces the way it goes: there already, a step on the spot turns it to the edge)
            input.move = d >= .18f ? q / d * Mathf.Clamp01(d * 2.2f + .15f) : Vector3.Angle(Flat(pawn.Facing), rim) > 20f ? rim * .3f : Vector3.zero;
            input.sprint = d > 1.8f;
            input.aim = d > .9f ? q / d : rim;
            return true;
        }
    }
}
