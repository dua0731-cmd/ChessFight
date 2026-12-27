using System;
using System.Collections.Generic;
using ChessFight.PawnRush;
using UnityEngine;

namespace ChessFight.BotPlay
{
    // What a danger marks (Tools/BotPlay/PLANNER_SPEC.md "Dangers"): where the feet of a standing pawn would be hit, pushed or
    // thrown. Everything is in world space. The marks are laid on the course's own floor (WayOcc) or asked for one spot
    // (WayProbe); the one who marks gives the danger's own size, the taker adds the pawn's body (0.35 m) and its margin.
    // low: a jump clears it (feet 0.6 m or more over the floor are safe); else nothing over that floor is.
    public interface IWayMarks
    {
        // A flat disc (or a ring from `inner` out) on the floor at `centre`: feet from `down` under to `up` over its height.
        void Disc(Vector3 centre, float radius, float up, float down, bool low, float inner = 0f);
        // A solid box: the body must not touch it.
        void Box(Vector3 centre, Quaternion rotation, Vector3 half, bool low);
        // A solid ball.
        void Ball(Vector3 centre, float radius, bool low);
        // Every floor spot inside `area` (feet) for which `hit` is true - no body added: it is asked for the feet themselves.
        void Where(Bounds area, Func<Vector3, bool> hit, bool low);
    }

    // What a prepared way's marks know beside that (RouteCourse): whether the feet asked for are in the air - a gap in a floor is
    // nothing to a body that is over it - or whether it hangs on a wall by its hands; and that only what floors one counts, not
    // what merely shoves (nowhere else is left to go).
    public interface IRouteMarks : IWayMarks
    {
        bool Air { get; }
        bool Hands { get; }
        bool Mild { get; }
    }

    // One danger the eyes cannot follow as an exact mover: it has no collider (a wind, a shock ring, a hot spot, a falling
    // meteor) or its collider is only watched (a pendulum, a charging knight, a rolling statue). Its own law - a function of
    // the obstacle clock and the section's seed - says where it is dangerous and when.
    public abstract class WayDanger
    {
        public string Type = "", Name = "";
        public int Section = -1;
        public Bounds Box;                 // everything it can ever mark (world)
        public Transform Root;             // the obstacle itself (its own colliders are then not watched as well)

        // The steady part (a rhythm anyone can learn): everything dangerous at some moment of [t - half, t + half].
        public virtual void Mark(IWayMarks into, double t, double half) { }

        // The same for the prepared ways (RouteCourse), where that is more than the live planner can do with.
        public virtual Bounds RouteBox => Box;
        public virtual void MarkRoute(IWayMarks into, double t, double half) => Mark(into, t, half);

        // The part nobody can know before its warning (a meteor's ring, a chandelier's shadow, a statue's glowing hole, a
        // carriage's red band): called every 0.1 s; how many events have become known since the last call...
        public virtual int Fresh(double now) => 0;
        // ...just those events' marks at [t - half, t + half], and the last moment any of them is dangerous.
        public virtual void MarkFresh(IWayMarks into, double t, double half) { }
        public virtual double FreshUntil => 0.0;

        // Every event that is known by now and not over yet, for whoever keeps no map of his own to lay each on as it shows: the
        // prepared ways ask about a place and a time. (They asked for the last batch, which the next call 0.1 s later replaces:
        // what had shown its warning was forgotten at once, and the stair's rolls hit bots that ran by their plan, 12-25.)
        public virtual void MarkKnown(IWayMarks into, double t, double half) { }
        public virtual double KnownUntil => double.NegativeInfinity;
    }

    public static partial class WayDangers
    {
        // Every danger of the round's sections (WayDangers.*.cs adds one method a kind).
        public static List<WayDanger> Build(PawnRushRound round, BotWorld world)
        {
            var list = new List<WayDanger>();
            BuildKnown(round, world, list);
            return list;
        }

        static partial void BuildKnown(PawnRushRound round, BotWorld world, List<WayDanger> into);
    }
}
