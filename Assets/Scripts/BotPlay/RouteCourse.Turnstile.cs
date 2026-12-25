using ChessFight.PawnRush;
using UnityEngine;
using B = ChessFight.PawnRush.PortraitGalleryBuilder;
using Clock = ChessFight.PawnRush.PortraitGalleryTimes;

namespace ChessFight.BotPlay
{
    // The portrait gallery's revolving portrait door on the prepared ways (R1152; RevolvingDoor): four wings on a hub that turn only
    // while somebody holds one and pushes - a quarter in 2 s by one, 1.3 by two, 1 by three - and are pushed back a quarter by a
    // servant every 10 s. It is not the clock's, so nothing foretells it: a piece through it waited at the wall for the gap that one
    // person once had, and stepped to and fro before it for half a minute (12-25). A quarter opens to the gallery in the west and,
    // a quarter turn clockwise on, to the passage in the north: in, a hand on the wing ahead, and round with it (RoutePilot.Turnstile.cs).
    public sealed partial class RouteCourse
    {
        public sealed class Turnstile
        {
            public const int Room = 3;                    // bodies a quarter has room for, and the door turns no faster for more
            public const float In = 270f, Out = 360f;     // which way (degrees, clockwise from north) it is open to
            public static readonly Vector3 C = B.DoorC;

            readonly RevolvingDoor door;
            readonly Rigidbody rotor;

            Turnstile(RevolvingDoor door, Rigidbody rotor) { this.door = door; this.rotor = rotor; }

            public static Turnstile Find(PawnRushSection section)
            {
                var door = section.GetComponentInChildren<RevolvingDoor>(false);
                if (door == null) return null;
                Rigidbody rotor;
                try { rotor = WayDangers.Read<Rigidbody>(door, "rotor"); }
                catch (System.Exception) { return null; }
                return rotor != null ? new Turnstile(door, rotor) : null;
            }

            public static float At(Vector3 p) => Mathf.Atan2(p.x - C.x, p.z - C.z) * Mathf.Rad2Deg;
            public static float Off(Vector3 p) => new Vector2(p.x - C.x, p.z - C.z).magnitude;
            public static Vector3 Polar(float deg, float r, float y) => new Vector3(C.x + Mathf.Sin(deg * Mathf.Deg2Rad) * r, y, C.z + Mathf.Cos(deg * Mathf.Deg2Rad) * r);

            // The quarter that way, clockwise; how far past the wing behind it; the wing ahead of a quarter, its middle.
            public int Quarter(float deg) => Mathf.FloorToInt(Mathf.Repeat(deg - (door.Angle + 45f), 360f) / 90f);
            public float Past(float deg) => Mathf.Repeat(deg - (door.Angle + 45f), 90f);
            public float Wing(int q) => door.Angle + 45f + 90f * (q + 1);
            public float Middle(int q) => door.Angle + 90f + 90f * q;

            public static bool Inside(Vector3 p) => p.x > B.HallX + .1f && p.z < B.PassZ0 + .15f && Off(p) < Clock.DoorR + .2f;
            // The floor before it, on the gallery's side; and the passage behind it.
            public static bool Before(Vector3 p) => p.x > B.HallX - 8f && p.x <= B.HallX + .1f && p.z > B.RowZ1[B.RowZ1.Length - 1] + .1f && p.z < B.StandZ0;
            public static bool Behind(Vector3 p) => p.z >= B.PassZ0 + .15f && p.x > B.PassX0 - .1f && p.x < B.PassX1 + .1f;

            // How many others are in that quarter, or about to be.
            public int Others(int q, RagdollLab.RagdollPawn me, Vector3 origin)
            {
                int n = 0;
                foreach (var o in RagdollLab.RagdollPawn.All)
                {
                    if (o == null || o == me || o.Hips == null) continue;
                    var p = o.Hips.position - origin;
                    if (Mathf.Abs(p.y) < 2f && Inside(p) && Quarter(At(p)) == q) n++;
                }
                return n;
            }

            // s till the servant's bell rings; 0 while it does and he pushes.
            public static float Quiet(double t)
            {
                float u = (float)Clock.Mod(t, Clock.ServantEvery);
                return Mathf.Max(0f, Clock.ServantEvery - Clock.ServantTurn - Clock.ServantWarn - u);
            }
            public static bool Pushed(double t) => Clock.Servant(t) == 2;

            public bool HeldBy(RagdollLab.RagdollPawn pawn)
            {
                for (int i = 0; i < 2; i++)
                {
                    var hand = i == 0 ? pawn.handL : pawn.handR;
                    if (hand != null && hand.IsHolding && hand.HeldBody == rotor) return true;
                }
                return false;
            }
        }

        public Turnstile Portrait { get; private set; }   // (null: this course has none)
    }
}
