using System;
using ChessFight.RagdollLab;
using UnityEngine;
using On = ChessFight.BotPlay.RouteBook.On;

namespace ChessFight.BotPlay
{
    // Taken along by a part (12-25, seen in the first film of the garden: a bot at the tip of a turning beam, round and round
    // for eleven seconds). Whoever goes on wanting to get to a place inside its round is pressed against the beam by his own
    // legs and never comes off it: two or three of the twelve in every match there, for up to 80 s. A person throws himself off
    // it, ahead of it and out, before it is once round.
    public sealed partial class RoutePilot
    {
        const float SweptAt = 4.3f;                   // m/s over the floor that no legs make
        const double SweptFor = .2, SweptRun = .55;   // s of it before it is one; s it then runs out where there is no room to dive
        double sweptSince = -1, sweptLook, sweptTill = -1;
        Vector3 sweptWay;
        public int SweptOff;

        bool Swept(ref PawnInput input, RagdollPawn pawn, double T, ref bool dived, ref bool jumped)
        {
            if (T < sweptTill && T > sweptTill - 2.0)
            {
                Intent = "휩쓸림에서 벗어나기";
                Move(ref input, sweptWay * 3.6f, true);
                return true;
            }
            if (!ground || pawn.Riding || leaping || bounding || hanging || turning || scaling || ride != null || Engaged || gate != null
                || clip != null && going && clip.R[row].Kind != On.Ground || Flat(vel).magnitude < SweptAt) { sweptSince = -1; return false; }
            if (sweptSince < 0) sweptSince = T;
            if (T - sweptSince < SweptFor || T < sweptLook) return false;
            sweptLook = T + .1;
            if (!course.TakesAlong(hips, vel, T, out var part, out var go, out var outward)) return false;
            // ahead of it and out, the way that ends nearest to where it wants to be
            var goal = clip != null ? course.Place(clip, row, T) : hips + go;
            float best = float.MaxValue;
            var way = Vector3.zero;
            if (!exhausted && breath > .08f)
                for (int k = 0; k < 10; k++)
                {
                    float turn = (k < 5 ? 20f + 20f * k : -20f - 20f * (k - 5)) * (Vector3.Dot(Vector3.Cross(Vector3.up, go), outward) >= 0f ? 1f : -1f);
                    var w = Quaternion.AngleAxis(turn, Vector3.up) * go;
                    float along = Mathf.Max(0f, Vector3.Dot(Flat(vel), w));
                    if (!course.FliesOff(hips, w, Mathf.Min(HopFast, along + HopBoost), HopLift * Mathf.Lerp(.5f, 1f, along / 2.5f), T, part, out var end)) continue;
                    float cost = Flat(end - goal).magnitude + (k < 5 ? 0f : 3f);
                    if (cost < best) { best = cost; way = w; }
                }
            SweptOff++;
            bool thrown = best < float.MaxValue;
            world.Line("route_swept")?.S("bot", name).S("by", part.Name).F("secs", (float)(T - sweptSince), "0.##").F("v", Flat(vel).magnitude, "0.#").B("dive", thrown).I("piece", clip != null ? clip.Index : -1).V("pos", hips - course.Origin).End();
            Intent = "휩쓸림에서 벗어나기";
            if (thrown)
            {
                input.move = input.aim = way;
                input.shove = true;
                dived = true;
                Dives++;
            }
            else
            {
                sweptWay = outward;
                sweptTill = T + SweptRun;
                Move(ref input, outward * 3.6f, true);
                input.jump = true;
                jumped = true;
            }
            sweptSince = -1;
            sweptLook = T + .5;
            if (clip != null) Drop("swept");
            stood = null;
            return true;
        }
    }
}
