using System;
using System.Collections.Generic;
using ChessFight.Gameplay;
using ChessFight.RagdollLab;
using UnityEngine;
using Act = ChessFight.BotPlay.RouteBook.Act;
using Clip = ChessFight.BotPlay.RouteBook.Clip;
using On = ChessFight.BotPlay.RouteBook.On;

namespace ChessFight.BotPlay
{
    // A wall of the course itself, that stands still from the floor before it to its edge. Once somebody is to go up it: how far it
    // goes on to either side with the same floor before it, the same face and the same edge on top, and so where several can go up
    // out of each other's reach (the clock tower's oil store and the war room's side wall have room for two). And up a wall that
    // stands still one need not wait for the moment at which a person once went: the kitchen's riser pipe is a metre wide, and
    // because the pump goes up and down beside it each bot waited for the pump as well, 5 s one after the other (12-25).
    // (-botRouteFaces tells of every wall the pieces of a course go up, 12-25: the others have none that is wider than one but the
    // stables' hay stair while its lowest steps are away, and there the bots go by the stair itself, RouteCourse.Bales.cs.)
    public sealed partial class RouteCourse
    {
        public sealed class Face
        {
            public Vector3 Hold, Into, Along;             // the hips there as the hands take it, at the person's own line; into it; to its right
            public float Foot, Top, Breath;               // the hips before it and up on it; the breath it takes
            public float[] Lanes;                         // m to the right of that line

            // The hips in a lane: before it, `back` m off from where the hands take it.
            public Vector3 At(int lane, float back) { var p = Hold + Along * Lanes[lane] - Into * back; p.y = Foot; return p; }
        }

        public const float FaceApart = 1.4f;              // m from one lane to the next: out of the reach of what the hands do (WallTurns)
        const float FaceStep = .35f, FaceFar = 6.3f, FaceTall = 1.6f, FaceEven = .13f;
        readonly Dictionary<int, Face> faces = new Dictionary<int, Face>();
        string narrow = "";                               // (why the last one looked at is no wider: for the log)
        public static readonly bool Wide = Array.IndexOf(BotPlayConfig.Args, "-botRouteFaces") >= 0;

        // The wall of a leap of a piece (null: none, or it moves).
        public Face FaceOf(Clip c, int act, double t0)
        {
            int key = c.Index * 64 + act;
            if (faces.TryGetValue(key, out var f)) return f;
            narrow = "";
            f = Look(c, c.Acts[act], t0);
            if (f != null) f = Known(f);
            faces[key] = f;
            if ((Explain || Wide) && f != null)
                world.Line("route_face")?.I("piece", c.Index).I("act", act).I("lanes", f.Lanes.Length).F("from", f.Lanes[0], "0.#").F("to", f.Lanes[f.Lanes.Length - 1], "0.#").F("rise", f.Top - f.Foot, "0.#").V("hold", f.Hold - Origin).V("into", f.Into).S("ends", narrow).End();
            else if (Explain) world.Line("route_face")?.I("piece", c.Index).I("act", act).I("lanes", 0).S("why", narrow).V("pos", c.R[c.Acts[act].Row].P).End();
            return f;
        }

        // The same wall as another piece goes up, a little to the side: that one, so that all who go up it stand in one line.
        readonly List<Face> known = new List<Face>();

        Face Known(Face f)
        {
            foreach (var k in known)
            {
                var q = f.Hold - k.Hold;
                float aside = Vector3.Dot(q, k.Along);
                if (Vector3.Dot(k.Into, f.Into) > .97f && Mathf.Abs(k.Foot - f.Foot) < .2f && Mathf.Abs(k.Top - f.Top) < .2f && Mathf.Abs(Vector3.Dot(q, k.Into)) < .4f
                    && aside > k.Lanes[0] - .7f && aside < k.Lanes[k.Lanes.Length - 1] + .7f && f.Lanes.Length <= k.Lanes.Length) return k;
            }
            known.Add(f);
            return f;
        }

        // -botRouteFaces: every wall the pieces of the course go up, how wide it is.
        public void AllFaces(double t)
        {
            var why = new SortedDictionary<string, int>();
            foreach (var c in Book.Clips)
                for (int i = 0; i < c.Acts.Length; i++)
                {
                    if (!c.Acts[i].Climbs) continue;
                    var f = FaceOf(c, i, t);
                    if (f != null || Explain) continue;
                    why.TryGetValue(narrow, out int n);
                    why[narrow] = n + 1;
                }
            foreach (var w in why) world.Line("route_narrow")?.S("why", w.Key).I("n", w.Value).End();
        }

        Face Look(Clip c, in Act a, double t0)
        {
            if (!a.Climbs || a.Held > 0 || a.Hung || a.Land >= c.R.Length || c.R[a.Land].Kind != On.Ground || c.R[a.Row].Kind != On.Ground) { narrow = "not a wall of the course from floor to floor"; return null; }
            Wall(c, a, t0, t0, out var hold, out var into);
            var foot = Origin + c.R[a.Row].P;
            // (square to it: a person's keys go up it at a slant)
            Spend(1);
            var eye = hold - into * .3f;
            eye.y = foot.y + .9f;
            if (!Ahead(eye, into, 2f, out var wall)) { narrow = "no wall before it"; return null; }
            var square = -Flat(wall.normal);
            if (square.magnitude < .8f || Vector3.Dot(square.normalized, into) < .7f) { narrow = "slants"; return null; }
            into = square.normalized;
            var f = new Face { Hold = hold, Into = into, Along = Vector3.Cross(Vector3.up, into), Top = Origin.y + c.R[a.Land].P.y, Breath = a.Breath };
            if (!eyes.StaticFloor(hold - into * .3f - Vector3.up * (hold.y - foot.y + Book.Stand), out float y)) { narrow = "no floor before it"; return null; }
            f.Foot = y + Book.Stand;
            if (f.Top - f.Foot < FaceTall || Mathf.Abs(f.Foot - foot.y) > .4f) { narrow = "too low"; return null; }
            if (!Holds(f, 0f, null, out var depth)) { narrow = "its own line: " + narrow; return null; }
            float right = Reach(f, 1f, depth);
            var ends = narrow;
            float left = Reach(f, -1f, depth);
            narrow = $"{right:0.0} {ends}, {-left:0.0} {narrow}";
            int more = Mathf.FloorToInt(right / FaceApart), less = Mathf.FloorToInt(left / FaceApart);
            f.Lanes = new float[more + less + 1];
            for (int i = 0; i < f.Lanes.Length; i++) f.Lanes[i] = (i - less) * FaceApart;
            return f;
        }

        // How far it goes on like that to one side.
        float Reach(Face f, float way, float[] depth)
        {
            float good = 0f;
            for (float s = FaceStep; s <= FaceFar + .01f && Holds(f, s * way, depth, out _); s += FaceStep) good = s;
            return good;
        }

        // The face `s` m to the right of the person's line: floor before it, the wall as far off as there at every height (`depth`;
        // null: that is what is asked for), nothing on it that no hand holds on to, and floor behind its edge.
        bool Holds(Face f, float s, float[] depth, out float[] here)
        {
            const float Every = .45f, Back = .55f;
            int n = Mathf.CeilToInt((f.Top - f.Foot - .1f) / Every);
            here = depth ?? new float[n];
            var p = f.Hold + f.Along * s - f.Into * Back;
            p.y = f.Foot;
            Spend(3 + n);
            if (!eyes.StaticFloor(p - Vector3.up * Book.Stand, out float y) || Mathf.Abs(y + Book.Stand - f.Foot) > .15f) { narrow = "floor"; return false; }
            for (int i = 0; i < n; i++)
            {
                var from = new Vector3(p.x, f.Foot - .1f + i * Every, p.z);
                if (!Ahead(from, f.Into, 1.7f, out var hit)) { narrow = $"gap at {i * Every:0.0}"; return false; }
                if (NoClimbSurface.Blocks(hit.collider) || GrabOnlySurface.Marks(hit.collider) || Mathf.Abs(hit.normal.y) > .57f || Vector3.Dot(hit.normal, f.Into) > -.9f) { narrow = $"no hold at {i * Every:0.0} on {hit.collider.name}"; return false; }
                if (depth == null) here[i] = hit.distance;
                else if (Mathf.Abs(hit.distance - depth[i]) > FaceEven) { narrow = $"uneven at {i * Every:0.0} on {hit.collider.name}"; return false; }
            }
            var on = f.Hold + f.Along * s + f.Into * .75f;
            on.y = f.Top - Book.Stand;
            if (eyes.StaticFloor(on, out float top) && Mathf.Abs(top - on.y) < .3f) return true;
            narrow = "edge";
            return false;
        }

        // The course's own wall that way; whoever stands before it, and what moves past it, is not that.
        static readonly RaycastHit[] ahead = new RaycastHit[24];
        bool Ahead(Vector3 from, Vector3 way, float far, out RaycastHit wall)
        {
            wall = default;
            bool any = false;
            for (int n = Physics.RaycastNonAlloc(from, way, ahead, far, ~0, QueryTriggerInteraction.Ignore) - 1; n >= 0; n--)
            {
                var h = ahead[n];
                if (any && h.distance >= wall.distance || eyes.IsMover(h.collider) || h.collider.GetComponentInParent<RagdollPawn>() != null) continue;
                wall = h;
                any = true;
            }
            return any;
        }

        // Nothing comes along a lane while somebody goes up it from t on.
        public bool Free(Face f, int lane, double t)
        {
            float secs = (f.Top - f.Foot) / BotClimb + .8f;
            for (float s = 0f; s <= secs; s += .3f)
            {
                var feet = f.At(lane, 0f) - Vector3.up * Book.Stand;
                feet.y += Mathf.Max(0f, s - .5f) * BotClimb;
                if (Struck(feet, t + s, BotEyes.RouteRadius)) return false;
            }
            return true;
        }
    }
}
