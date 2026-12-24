using ChessFight.RagdollLab;
using UnityEngine;
using B = ChessFight.PawnRush.GrandBanquetHallBuilder;
using Silver = ChessFight.BotPlay.RouteCourse.Dishes;

namespace ChessFight.BotPlay
{
    // Up from the banquet hall's long table in one of its two silver dishes (RouteCourse.Dishes.cs): straight into the one that
    // leaves first, by a jump-dive when its lid is about to come down, to a place of its own; off the cloth and beside it while both
    // are away; and out on to the dais as the lid lifts.
    public sealed partial class RoutePilot
    {
        const double DishesFor = 60.0, DishesOff = 8.0;
        const float DishIdle = 2.4f;                  // s to its turn from which it has time for somebody else
        const float DishDiveFrom = 2.7f, DishDiveTo = 5.4f, DishFlight = .85f;   // m to its middle that a jump-dive gets in; s it takes
        int dish = -1, dishSeat = -1;
        double dishAsk, dishDive = -1, dishAt;
        bool dishOn;

        void LeaveDishes(double off = 0.0)
        {
            if (device != Device.Dishes) return;
            course.Domes.Riders.Leave(this);
            dish = dishSeat = -1;
            dishDive = -1;
            dishOn = false;
            Release(Device.Dishes, off);
        }

        void TellDish(string what, Vector3 p, double T) =>
            world.Line("route_dish")?.S("bot", name).S("what", what).I("dish", dish).I("seat", dishSeat).F("s", (float)(T - deviceFrom), "0.#").V("pos", p).End();

        // True: nothing else steers now.
        bool OnDishes(ref PawnInput input, double T, ref bool dived, ref bool jumped)
        {
            var s = course.Domes;
            if (s == null) return false;
            var p = hips - course.Origin;
            float feet = p.y - course.Book.Stand;
            int on = s.On(p, feet, T);
            bool before = on < 0 && Silver.Before(p, feet);
            if (device != Device.Dishes && on < 0 && !before) return false;
            if (!Engage(Device.Dishes, T, "은뚜껑 접시 타기")) return false;
            if (p.z > B.DaisZ - .05f && feet > B.DaisY - .3f) { TellDish("over", p, T); LeaveDishes(); return false; }
            if (dishDive >= 0)
            {
                if (T - dishDive > .1f && T - dishDive < .45f && !ground)
                {
                    if (!dove) Dives++;
                    dove = dived = true;
                    input.move = input.aim = Flat(Silver.Middle(dish) - p).normalized;
                    input.shove = true;
                    return true;
                }
                if (T - dishDive <= .1f) { Move(ref input, Flat(Silver.Middle(dish) - p).normalized * WayMap.SprintTop, true); return true; }
                if (ground) { dove = false; dishDive = -1; }
            }
            if (!ground)
            {
                if (feet < B.TableY - 1f || T - lastGround > 1.6) { LeaveDishes(); return false; }
                return true;
            }
            if (on < 0 && !before || T - deviceFrom > DishesFor) { LeaveDishes(on >= 0 || before ? DishesOff : 0.0); return false; }
            if (on >= 0) { InDish(ref input, s, on, p, T); return true; }
            dishOn = false;
            ToDish(ref input, s, p, T, ref jumped);
            return true;
        }

        // On the table: the dish that leaves first of those with a place left, and to it once it can be gone into.
        void ToDish(ref PawnInput input, Silver s, Vector3 p, double T, ref bool jumped)
        {
            if (dish < 0 || T >= dishAsk || dishSeat < 0 || !s.Riders.Open(dish, dishSeat, this, T))
            {
                dishAsk = T + .3;
                int was = dish, best = -1, seat = -1;
                double least = double.PositiveInfinity;
                for (int k = 0; k < s.Count; k++)
                {
                    int free = k == was && dishSeat >= 0 && s.Riders.Open(k, dishSeat, this, T) ? dishSeat : -1;
                    for (int i = 0; i < Silver.Seats && free < 0; i++) if (s.Riders.Open(k, i, this, T)) free = i;
                    if (free < 0) continue;
                    double leaves = s.Leaves(k, Flat(Silver.Seat(k, free) - p).magnitude / 3.2f, T) - (k == was ? .8 : 0.0);
                    if (leaves >= least) continue;
                    least = leaves;
                    best = k;
                    seat = free;
                }
                if (best != was || seat != dishSeat) s.Riders.Leave(this);
                dish = best;
                dishSeat = seat;
            }
            Waiting = true;
            if (dish < 0) { StandBy(ref input, Spaced(course.Origin + AtHeight(Silver.Wait(0, Silver.Seats), p.y)), Vector3.forward, 2.5f); return; }
            s.Riders.Take(dish, dishSeat, this, T);
            var to = Flat(Silver.Seat(dish, dishSeat) - p);
            float far = to.magnitude, takes = far / 3.3f;
            if (s.Boards(dish, T + takes) && s.Boards(dish, T + System.Math.Max(0.0, takes - .35)))
            {
                Waiting = false;
                Move(ref input, to / Mathf.Max(.01f, far) * WayMap.SprintTop, true);
                return;
            }
            // (the lid is coming down: in under it on its belly, as people do)
            var mid = Flat(Silver.Middle(dish) - p);
            if (mid.magnitude > DishDiveFrom && mid.magnitude < DishDiveTo && s.Boards(dish, T + .4) && s.Boards(dish, T + DishFlight - .1) && T >= dishAt
                && Vector3.Dot(OwnVel, mid.normalized) > 2f)
            {
                input.jump = jumped = true;
                dishDive = T;
                dishAt = T + 3.0;
                dove = false;
                Leaps++;
                TellDish("dive", p, T);
                Move(ref input, mid.normalized * WayMap.SprintTop, true);
                return;
            }
            float till = 9f;
            for (float t = 0f; t < 9f; t += .2f) if (s.Boards(dish, T + t)) { till = t; break; }
            loose = till > DishIdle;
            var at = AtHeight(Silver.Wait(dish, dishSeat), p.y);
            StandBy(ref input, course.Origin + at, Vector3.forward, p.z < B.ClothZ1 + .3f ? WayMap.SprintTop : WayMap.RunTop, .45f);   // (off the cloth)
        }

        // In it: at its place till the lid lifts off at the dais.
        void InDish(ref PawnInput input, Silver s, int k, Vector3 p, double T)
        {
            if (!dishOn || k != dish || dishSeat < 0 || !s.Riders.Open(k, dishSeat, this, T))
            {
                if (k != dish) s.Riders.Leave(this);
                dish = k;
                dishSeat = -1;
                float least = float.MaxValue;
                for (int i = 0; i < Silver.Seats; i++)
                {
                    float d = Flat(Silver.Seat(k, i) - p).sqrMagnitude;
                    if (d < least && s.Riders.Open(k, i, this, T)) { least = d; dishSeat = i; }
                }
                if (!dishOn) { dishOn = true; TellDish("in", p, T); }
            }
            if (dishSeat >= 0) s.Riders.Take(k, dishSeat, this, T);
            float left = B.DaisZ + .2f - p.z;
            if (s.Lands(k, T) && s.Lands(k, T + left / 3.4f))
            {
                Move(ref input, new Vector3(0f, 0f, WayMap.SprintTop), true);
                return;
            }
            Waiting = true;
            float up = s.Up(k, T, out _);
            loose = up > .06f && up < B.ClocheRise - 1.5f;     // (shut in with the others)
            var at = dishSeat >= 0 ? Silver.Seat(k, dishSeat) : Silver.Middle(k);
            var off = Flat(at - p);
            input.aim = Vector3.forward;
            if (off.magnitude > .15f) Move(ref input, off.normalized * Mathf.Min(off.magnitude * 4f, Flat(p - Silver.Middle(k)).magnitude > Silver.Rim ? 3.2f : 2f), false);
        }
    }
}
