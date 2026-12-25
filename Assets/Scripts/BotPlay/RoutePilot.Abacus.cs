using ChessFight.RagdollLab;
using UnityEngine;
using Beads = ChessFight.BotPlay.RouteCourse.Beads;
using H = ChessFight.PawnRush.KingsCabinetHall;

namespace ChessFight.BotPlay
{
    // Over the cabinet's abacus from bead to bead (RouteCourse.Abacus.cs): a hop as the next rod's bead will lie before it, one bot
    // to a bead, and between hops where the next one goes from.
    public sealed partial class RoutePilot
    {
        const float BeadAir = .68f;                   // s a hop on the level takes
        const float BeadPull = 5f;                    // m/s² the air has to give one for it at most (it has 6.5): else a step's run first
        const float BeadZ = -.1f;                     // m past a rod one stands on it, and comes down on it
        const float BeadsZ0 = H.BeltZ1 + .05f, BeadsZ1 = H.NorthLandZ0 + .15f;
        const float BrinkZ = H.SouthLandZ1 - .55f;    // where one stands on the landing before a hop
        const double BeadsFor = 60.0, BeadsOff = 5.0;
        bool beadHop;
        int beadRod, beadTo;                          // the rod it hops on to (H.Rods: the far side), and which bead of it
        float beadPlace;
        double beadAt;
        readonly bool[] beadTaken = new bool[H.BeadsPerRod];

        void LeaveBeads(double off = 0.0)
        {
            if (device != Device.Beads) return;
            course.Counting.Seats.Leave(this);
            beadHop = false;
            Release(Device.Beads, off);
        }

        // True: nothing else steers now.
        bool Abacus(ref PawnInput input, double T, ref bool jumped)
        {
            var s = course.BeadsNow();
            if (s == null) return false;
            var p = hips - course.Origin;
            float feet = p.y - course.Book.Stand;
            bool over = p.z > BeadsZ0 && p.z < BeadsZ1 && Mathf.Abs(p.x) < H.AbacusRail && feet > H.BeltTop - .3f && feet < H.BeltTop + 1.2f;
            if (!over || device != Device.Beads && p.z > H.NorthLandZ0 - .1f)
            {
                if (device == Device.Beads && p.z > H.NorthLandZ0) world.Line("route_beads")?.S("bot", name).S("what", "over").F("s", (float)(T - deviceFrom), "0.#").V("pos", p).End();
                LeaveBeads();
                return false;
            }
            if (!Engage(Device.Beads, T, "주판 건너기")) return false;
            if (T - deviceFrom > BeadsFor) { LeaveBeads(BeadsOff); return false; }
            if (beadHop)
            {
                float since = (float)(T - beadAt);
                if (ground && since > .3f) beadHop = false;
                else
                {
                    if (ground && since > .08f && since < .2f) { input.jump = true; jumped = true; }   // (it did not take: again)
                    Fly(ref input, s, p, T, since);
                    return true;
                }
            }
            if (!ground) { Catch(ref input, p, T); return true; }
            if (p.z > H.NorthLandZ0 - .1f) { Move(ref input, Vector3.forward * WayMap.RunTop, false); return true; }
            int rod = Mathf.RoundToInt((p.z - H.RodZ(0)) / H.RodEvery);
            if (p.z < H.RodZ(0) - H.BeadD * .5f - .12f) { FromLanding(ref input, s, p, T, ref jumped); return true; }
            rod = Mathf.Clamp(rod, 0, H.Rods - 1);
            int bead = 0;
            for (int j = 1; j < H.BeadsPerRod; j++) if (Mathf.Abs(p.x - Beads.X(rod, j, T)) < Mathf.Abs(p.x - Beads.X(rod, bead, T))) bead = j;
            s.Seats.Take(rod * H.BeadsPerRod + bead, 0, this, T);
            float x = Beads.X(rod, bead, T), off = p.x - x;
            // (as far as it still slides over the bead it lies on)
            Taken(s, rod, T);
            float go = s.Go(rod, p.x, T, beadTaken, 0f, out int to, out float place), wait = s.Wait(rod, bead, off, T, out float next);
            if (go < Beads.None && go <= wait + .4f && Off(ref input, s, rod + 1, to, place, p, T, H.RodZ(rod) + .3f, ref jumped)) return true;
            Waiting = true;
            var by = new Vector3(Beads.X(rod, bead, T + .1) + next - p.x, 0f, H.RodZ(rod) + BeadZ - p.z);
            if (by.magnitude < .07f) { input.aim = Vector3.forward; return true; }
            Move(ref input, Vector3.ClampMagnitude(by * 7f, WayMap.SprintTop), by.magnitude > .35f);
            input.aim = Vector3.forward;
            return true;
        }

        // On the belt's landing: to where a bead of the first rod will lie soonest and lead over soonest, and off as it does.
        void FromLanding(ref PawnInput input, Beads s, Vector3 p, double T, ref bool jumped)
        {
            Taken(s, -1, T);
            float least = Beads.None, x = p.x;
            int soon = 0;
            bool brink = p.z > BrinkZ - .15f;
            for (int d = brink ? 0 : 2; d <= 18; d++)
            {
                double at = T + d * Beads.Dt;
                float walk = Mathf.Max(0f, d - 1) * Beads.Dt * 2.2f;
                float go = d + s.Go(-1, p.x, at, d < 4 ? beadTaken : null, walk, out int j, out float place);
                if (go >= least) continue;
                least = go;
                soon = d;
                x = Beads.X(0, j, at + BeadAir) + place;
                if (d == 0) { beadTo = j; beadPlace = place; }
            }
            if (least < Beads.None && soon == 0 && Off(ref input, s, 0, beadTo, beadPlace, p, T, H.SouthLandZ1 - .1f, ref jumped)) return;
            Waiting = true;
            // (as near as a hop reaches; and not to the edge before its time in the crowd)
            float dx = x - p.x, by = Mathf.Abs(dx) > .3f ? dx - Mathf.Sign(dx) * .25f : 0f;
            var to = new Vector3(Mathf.Clamp(p.x + by, .4f - H.LandHalf, H.LandHalf - .4f), p.y, soon < 6 ? BrinkZ : BrinkZ - .3f);
            if (Flat(to - p).magnitude < .08f) { input.aim = Vector3.forward; return; }
            GoTo(ref input, course.Origin + to, WayMap.RunTop);
            input.aim = Vector3.forward;
        }

        // Which beads of the rod after this one somebody has, or stands on.
        void Taken(Beads s, int rod, double T)
        {
            for (int j = 0; j < H.BeadsPerRod; j++) beadTaken[j] = false;
            if (rod >= H.Rods - 1) return;
            double land = T + BeadAir;
            for (int j = 0; j < H.BeadsPerRod; j++) beadTaken[j] = !s.Seats.Open((rod + 1) * H.BeadsPerRod + j, 0, this, T);
            foreach (var o in RagdollPawn.All)
            {
                if (o == null || o == me || o.Hips == null) continue;
                var q = o.Hips.position - course.Origin;
                if (Mathf.Abs(q.z - H.RodZ(rod + 1)) > .6f || q.y < H.BeltTop || q.y > H.BeltTop + 1.6f) continue;
                for (int j = 0; j < H.BeadsPerRod; j++) if (Mathf.Abs(q.x - Beads.X(rod + 1, j, T)) < H.BeadW * .5f + .15f) beadTaken[j] = true;
            }
        }

        // On to that bead: off its feet, or first a step's run up to `edge` till the air can do the rest. False: no room for that.
        bool Off(ref PawnInput input, Beads s, int rod, int bead, float place, Vector3 p, double T, float edge, ref bool jumped)
        {
            beadRod = rod;
            beadTo = bead;
            beadPlace = place;
            beadAt = T;
            var way = Flat(Down(p) - p);
            if (2f * (way - Flat(vel) * BeadAir).magnitude / (BeadAir * BeadAir) > BeadPull)
            {
                if (p.z > edge) return false;
                Move(ref input, way.normalized * WayMap.SprintTop, true);
                input.aim = way.normalized;
                return true;
            }
            beadHop = true;
            input.jump = true;
            jumped = true;
            Leaps++;
            world.Line("route_beads")?.S("bot", name).S("what", "hop").I("rod", rod).I("bead", bead).F("off", place).V("pos", p).V("vel", vel).End();
            Fly(ref input, s, p, T, 0f);
            return true;
        }

        // Where the hop it is at comes down: on its bead, as that will lie then, or behind the brink of the far side.
        Vector3 Down(Vector3 p) => beadRod >= H.Rods
            ? new Vector3(Mathf.Clamp(p.x, .5f - H.NorthLandHalf, H.NorthLandHalf - .5f), 0f, H.NorthLandZ0 + .35f)
            : new Vector3(Beads.X(beadRod, beadTo, beadAt + BeadAir) + beadPlace, 0f, H.RodZ(beadRod) + BeadZ);

        void Fly(ref PawnInput input, Beads s, Vector3 p, double T, float since)
        {
            float rem = Mathf.Max(.1f, BeadAir - since);
            if (beadRod < H.Rods) s.Seats.Take(beadRod * H.BeadsPerRod + beadTo, 0, this, T);
            var want = Vector3.ClampMagnitude(Flat(Down(p) - p) / rem, WayMap.SprintTop);
            var ask = want + (want - Flat(vel)) * .7f;
            Move(ref input, ask, ask.magnitude > 2.4f);
            if (want.sqrMagnitude > .04f) input.aim = want.normalized;
        }

        // Shoved off: back over whatever is nearest under it.
        void Catch(ref PawnInput input, Vector3 p, double T)
        {
            var to = new Vector3(Mathf.Clamp(p.x, .4f - H.LandHalf, H.LandHalf - .4f), 0f, p.z < H.SouthLandZ1 + .2f ? H.SouthLandZ1 - .5f : H.NorthLandZ0 + .4f);
            float least = Flat(to - p).sqrMagnitude;
            for (int k = 0; k < H.Rods; k++)
            {
                if (Mathf.Abs(p.z - H.RodZ(k)) > H.RodEvery) continue;
                for (int j = 0; j < H.BeadsPerRod; j++)
                {
                    var at = new Vector3(Beads.X(k, j, T + .2), 0f, H.RodZ(k));
                    float d = Flat(at - p).sqrMagnitude;
                    if (d < least) { least = d; to = at; }
                }
            }
            var want = Flat(to - p) * 3f - Flat(vel) * .5f;
            Move(ref input, Vector3.ClampMagnitude(want, WayMap.SprintTop), false);
        }
    }
}
