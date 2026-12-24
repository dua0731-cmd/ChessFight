using ChessFight.Game;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab.Editor
{
    /// <summary>
    /// The practice yard's automatic check, 꾸미기's rides and sprays (YardRide, CourtAppearance; R1135): the toy horse got on by its key,
    /// driven along a wall it stands in, against one and back out, got off; a spray on a floor that is opened under it; and, with
    /// another PC simulating the yard, what this PC asks of it and shows. No key is pressed, and the player's own 꾸미기 is not
    /// touched: a copy of it that is never saved wears the horse.
    /// </summary>
    public static partial class PracticeYardValidation
    {
        static GameObject rideWall;

        static void WearForTest(bool on)
        {
            if (CourtCloset.InTest != on) CourtCloset.ToggleTest();
            if (!on) return;
            if (!CourtCloset.Worn(4)) CourtCloset.Wear(4);
            if (!CourtCloset.Worn(6)) CourtCloset.Wear(6);
        }

        // The key as the course reads it.
        static void RideKey() => YardRide.Read(Yard.Local, true);

        // So many steps of 1/60 s with these move keys held.
        static void DriveRide(float forward, int steps)
        {
            var seat = Yard.Local;
            for (int i = 0; i < steps; i++)
            {
                seat.Move = new Vector2(0f, forward);
                seat.Vehicle.Step(Yard, seat, 1f / 60f);
            }
            seat.Move = Vector2.zero;
        }

        static void WallAt(Vector3 middle, Vector3 along)
        {
            if (rideWall == null) rideWall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            rideWall.transform.SetPositionAndRotation(middle, Quaternion.LookRotation(along));
            rideWall.transform.localScale = new Vector3(0.4f, 5f, 30f);
            Physics.SyncTransforms();
        }

        static GameObject Spray => GameObject.Find("Court spray");   // finds it only while it shows

        static void AddRideSteps()
        {
            Add("rides: at the start", 0.2f, () =>
            {
                WearForTest(true);
                Put(Spawner.StartPosition, Spawner.StartRotation.eulerAngles.y);
            });
            Add("rides: the key", 1f, () => RideKey());
            Add("rides: on the toy horse", 0.3f, () =>
            {
                var ride = Yard.Local.Vehicle;
                Check("RD1 the ride's key gets the pawn on its toy horse", ride.Active && ride.Type == YardRide.Horse && Yard.Local.Mounted && !Spawner.enabled,
                      "type " + ride.Type + ", spawner " + (Spawner.enabled ? "on" : "off"));
                if (!ride.Active) return;
                Vector3 from = ride.Model.position, ahead = Flat(ride.Model.forward).normalized, side = Vector3.Cross(Vector3.up, ahead);
                Picture("89_ride_horse", from + ahead * 3.2f + side * 1.8f + Vector3.up * 0.9f, from + Vector3.up * 0.3f, 50f);
                // Its middle 30 cm from a wall at its side: half of it stands in the wall.
                WallAt(from + side * 0.5f, ahead);
                DriveRide(1f, 40);
                float went = Vector3.Dot(ride.Model.position - from, ahead);
                Check("RD2 got on beside a wall, it drives along it", went > 1.5f, M(went) + " m in 0.67 s");
                // The same wall across its way, 30 cm ahead.
                Vector3 at = ride.Model.position;
                WallAt(at + ahead * 0.5f, side);
                float most = 0f;
                for (int i = 0; i < 30; i++) { DriveRide(1f, 1); most = Mathf.Max(most, Vector3.Dot(ride.Model.position - at, ahead)); }
                DriveRide(-1f, 40);
                float back = -Vector3.Dot(ride.Model.position - at, ahead);
                Check("RD3 a wall ahead that it stands in: not through it, but back out", most < 0.05f && back > 0.5f, M(most) + " m on, then " + M(back) + " m back");
                Object.Destroy(rideWall);
                RideKey();
            });
            Add("rides: off again", 0.4f, () =>
            {
                Check("RD4 the key gets it off, and the pawn has its own keys", !Yard.Local.Vehicle.Active && Yard.Local.RideRequest == 0 && Spawner.enabled && !Pawn.NetworkPuppet,
                      "spawner " + (Spawner.enabled ? "on" : "off") + ", puppet " + Pawn.NetworkPuppet);
                // A floor of its own to stand on, a metre up.
                rideWall = GameObject.CreatePrimitive(PrimitiveType.Cube);
                rideWall.transform.position = Spawner.StartPosition + Vector3.up * 0.9f;
                rideWall.transform.localScale = new Vector3(6f, 0.2f, 6f);
                Physics.SyncTransforms();
                Put(Spawner.StartPosition + Vector3.up * 1f, Spawner.StartRotation.eulerAngles.y);
            });
            Add("spray: on that floor", 1f, () => Pawn.Appearance.TryShow(6));
            Add("spray: the floor opened", 0.5f, () =>
            {
                Check("SP1 the spray is on the floor under the pawn", Spray != null && Mathf.Abs(Spray.transform.position.y - rideWall.transform.position.y - 0.1f) < 0.1f,
                      Spray != null ? V(Spray.transform.position) : "none");
                rideWall.GetComponent<Collider>().enabled = false;
            });
            Add("spray: gone with it", 0.8f, () =>
            {
                Check("SP2 it goes with a floor that is opened under it", Spray == null, Spray != null ? "still there" : "gone");
                Object.Destroy(rideWall);
                WearForTest(false);
                Put(Spawner.StartPosition, Spawner.StartRotation.eulerAngles.y);
            });
            Add("rides: at the start again", 0.6f, () => { });
        }

        static void AddRemoteRideSteps()
        {
            Add("the online yard: a ride called off", 0.1f, () =>
            {
                WearForTest(true);
                var me = Yard.Local;
                me.RideRequest = 0;
                RideKey();
                byte asked = me.RideRequest;
                RideKey();
                byte after = me.RideRequest;
                // The simulating PC's word that it got on, of the first press, comes only now (standing: speed 0 is 14).
                me.Vehicle.Present(me, YardRide.Horse | 14u << 11);
                Check("RDN1 its key twice within the ping: the ride that shows late is not asked for again", asked == YardRide.Horse && after == 0
                      && me.Vehicle.Active && me.RideRequest == 0, "asked " + asked + ", called off " + after + ", then " + me.RideRequest);
            });
            Add("the online yard: a ride asked for", 0.4f, () =>
            {
                Check("RDN2 it is off as soon as the packets say so", !Yard.Local.Vehicle.Active, "type " + Yard.Local.Vehicle.Type);
                RideKey();
                Check("RDN3 the key asks the simulating PC", Yard.Local.RideRequest == YardRide.Horse, "asked " + Yard.Local.RideRequest);
            });
            Add("the online yard: a ride not given", 1.2f, () =>
            {
                Check("RDN4 with no ride given it is not asked for any more, so the next press asks anew", Yard.Local.RideRequest == 0 && !Yard.Local.Vehicle.Active,
                      "asked " + Yard.Local.RideRequest);
                WearForTest(false);
            });
        }
    }
}
