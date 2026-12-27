using System.Collections;
using System.Reflection;
using ChessFight.PawnRush;
using UnityEngine;
using Clip = ChessFight.BotPlay.RouteBook.Clip;

namespace ChessFight.BotPlay
{
    // The king's cabinet's three pneumatic tubes (TubeWorks) on the prepared ways (R1152): whoever walks into a mouth is carried
    // up into the sorting box, and from there one mouth's mail goes on to the King's room, the other two mouths' down to the
    // reject balcony - which is another every match. The book has the way through the right one put in for all three
    // (build_routes.py TUBES). Which it is nobody knows till a rider has left the box: the tubes are glass, everybody sees it.
    public sealed partial class RouteCourse
    {
        TubeWorks tubes;
        FieldInfo ridesOf, rideMouth, rideLeg, rideKing;

        void FindTubes(PawnRushSection section)
        {
            tubes = section.GetComponentInChildren<TubeWorks>(true);
            if (tubes == null) return;
            const BindingFlags All = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            ridesOf = typeof(TubeWorks).GetField("rides", All);
            var ride = ridesOf.FieldType.GetGenericArguments()[0];
            rideMouth = ride.GetField("mouth", All);
            rideLeg = ride.GetField("leg", All);
            rideKing = ride.GetField("king", All);
            var mouths = WayDangers.Read<Vector3[]>(tubes, "mouths");
            for (int i = 0; i < mouths.Length; i++)
                glass.Add(new Square { Tubes = tubes, Room = i, Over = new Bounds(tubes.transform.TransformPoint(mouths[i]) + Vector3.up * (KingsCabinetHall.MouthH * .5f), Vector3.one) });
        }

        void WatchTubes()
        {
            if (tubes == null || tubes.Riding == 0) return;
            foreach (var ride in (IEnumerable)ridesOf.GetValue(tubes))
            {
                if ((int)rideLeg.GetValue(ride) != 2) continue;
                int mouth = (int)rideMouth.GetValue(ride);
                bool king = (bool)rideKing.GetValue(ride);
                int wrong = 0, all = 0;
                foreach (var q in glass)
                {
                    if (q.Tubes == null) continue;
                    if (q.Room == mouth) Tell(q, king ? 1 : 2);
                    else if (king) Tell(q, 2);
                    all++;
                    if (q.State == 2) wrong++;
                }
                if (wrong == all - 1) foreach (var q in glass) if (q.Tubes != null && q.State == 0) Tell(q, 1);
            }
        }

        // The mouth a piece goes into: the one its ride begins at.
        Square MouthOf(Clip c, out int row)
        {
            row = -1;
            if (tubes == null) return null;
            foreach (var a in c.Acts) if (a.What == RouteBook.Do.Thrown) { row = a.Down; break; }
            if (row < 0) return null;
            Square best = null;
            float least = 2f * 2f;
            foreach (var q in glass)
            {
                if (q.Tubes == null) continue;
                float d = (q.Over.center - Origin - c.R[row].P).sqrMagnitude;
                if (d < least) { least = d; best = q; }
            }
            return best;
        }
    }
}
