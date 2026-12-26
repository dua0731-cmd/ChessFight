using System;
using System.Collections.Generic;
using System.Linq;
using ChessFight.Gameplay;
using UnityEngine;
using RR = ChessFight.PawnRush.RookRampartBuilder;
using RT = ChessFight.PawnRush.RookRampartTimes;

namespace ChessFight.PawnRush.Editor
{
    // 1-5 the rook rampart (R1153): a pawn climbing a siege ladder as it is pushed off, one lying where a ladder falls, one in a
    // defender's way on the walk, one on a murder hole, one riding a siege tower on its first floor, one climbing inside the other
    // tower, one standing on a drop-bridge as it rises, one on the drill rooks' lines, one riding the rook crane, one holding on to
    // the knight's mane, one on each length of the king's banner as the gust comes. Every device runs on the obstacle clock and
    // nothing is sent but the knocks (CourseHitSound 110 - 112).
    public static partial class SectionOnlineCheck
    {
        static readonly Dictionary<string, int> rampartKnocks = new Dictionary<string, int>();

        static Plan RookRampart()
        {
            void Knock(string by) { rampartKnocks.TryGetValue(by, out int had); rampartKnocks[by] = had + 1; }
            Action<Runner, float> Again(float every) => (r, t) =>
            {
                if (t - r.at < every) return;
                r.at = t;
                Put(r, r.from, r.facing);
            };
            // Put where `place` says once in every cycle, as the device is `from` seconds into it.
            Action<Runner, float> At(Func<double, double> phase, double cycle, double from, Func<Vector3> place) => (r, t) =>
            {
                double u = phase(ObstacleClock.Now);
                bool now = u >= from && u < from + .5;
                if (!now) { r.step = 0; return; }
                if (r.step == 1) return;
                r.step = 1;
                r.at = t;
                Put(r, place(), r.facing);
            };
            Runner One(string name, Vector3 from, Vector3 facing, Action<Runner, float> does) => new Runner { name = name, from = from, facing = facing, does = does };
            Func<Runner, float, CharacterCommand> Climbs(Vector3 way, float seconds = 99f) => (r, t) =>
            {
                var c = t - r.at < seconds ? Go(way) : new CharacterCommand { Aim = frame.TransformDirection(way) };
                c.Grab = true;
                return c;
            };
            float Tower(int k, out float bridge) { RT.Siege(ObstacleClock.Now, RR.SiegeDelay[k], RR.SiegeZ0, RR.SiegeZ1(k), out float z, out bridge); return z; }

            // 1. the ladders: 5 s before the push, so that it hangs in the middle as the pole tips it over
            Vector3 foot = V(RT.Ladders[1], RR.Mound + .05f, RR.LadderFootZ - .8f);
            var climbs = One("siege ladder", foot, Vector3.forward, At(c => RT.LadderPhase(1, c), RT.PushCycle, RT.PushCycle - 5.0, () => foot));
            climbs.command = Climbs(Vector3.forward);
            var under = One("under a falling ladder", V(RT.Ladders[4] + .1f, RR.Mound + .05f, RR.LadderFootZ - 3f), Vector3.back, Again(9f));
            var walk = One("a defender's way", V((RT.Ladders[0] + RT.Ladders[1]) * .5f, RR.W1 + .05f, RR.DefenderZ), Vector3.left, Again(8f));
            // 2. the murder holes
            var hole = One("murder hole", V(RR.GateX0 + 2.5f * RR.Hole, RR.W1 + .05f, RR.HolesZ0 + 1.5f * RR.Hole), Vector3.right, Again(6.5f));
            // 3. the siege towers
            var rides = One("siege tower A, first floor", V(RR.SiegeX[0], RR.Floors[0] + .05f, RR.SiegeZ0 + .5f), Vector3.forward, null);
            rides.does = (r, t) =>
            {
                if (r.step == 1 && t - r.at < 24f) return;
                r.step = 1; r.at = t;
                Put(r, V(RR.SiegeX[0], RR.Floors[0] + .05f, Tower(0, out _) + .5f), r.facing);
            };
            var inside = One("siege tower B, its ladder", V(RR.SiegeX[1] - 1.5f, RR.Floors[0] + .05f, RR.SiegeZ0 - 2.45f), Vector3.forward, null);
            inside.does = (r, t) =>
            {
                if (r.step == 1 && t - r.at < 9f) return;
                r.step = 1; r.at = t;
                Put(r, V(RR.SiegeX[1] - 1.5f, RR.Floors[0] + .05f, Tower(1, out _) - 2.45f), r.facing);
            };
            inside.command = Climbs(Vector3.forward);
            // out onto the plank as it lies on the wall, and there it stays as the plank rises
            float hinge = RR.SiegeZ1(0) + RR.SiegeW * .5f + .08f;
            var plank = One("drop-bridge", V(RR.SiegeX[0] + 1f, RR.Floors[3] + .05f, RR.SiegeZ0 + 1.8f), Vector3.forward,
                            At(c => RT.Mod(c - RR.SiegeDelay[0], RT.SiegeCycle), RT.SiegeCycle, RT.Boarding + RT.Roll - 1.0, () => V(RR.SiegeX[0] + 1f, RR.Floors[3] + .05f, Tower(0, out _) + 1.8f)));
            plank.command = (r, t) =>
            {
                Tower(0, out float bridge);
                return bridge < 1f && r.Hips.z < hinge + 1.6f ? Go(Vector3.forward * .6f) : default;
            };
            // 4. the drill square
            Vector2 file = RR.SquareMid(RR.DrillIndex[0], 4), rank = RR.SquareMid(4, RR.DrillIndex[1]);
            // (one pawn, on a file's line and a rank's in turn: a round's snapshot holds twelve pawns, a thirteenth is never sent)
            Vector3 onFile = V(file.x, RR.BoardY + .05f, file.y), onRank = V(rank.x, RR.BoardY + .05f, rank.y);
            var swept = One("drill rooks, their lines", onFile, Vector3.left, (r, t) =>
            {
                if (t - r.at < 6.5f) return;
                r.at = t; r.step++;
                Put(r, r.step % 2 == 0 ? onFile : onRank, r.step % 2 == 0 ? Vector3.left : Vector3.forward);
            });
            // 5. the cranes
            var crown = One("rook crane", V(RR.RookCraneX, RR.W2 + .05f, RR.RcLowZ), Vector3.forward,
                            At(c => RT.Mod(c - RT.RcDelay, RT.RcCycle), RT.RcCycle, .5, () => V(RR.RookCraneX, RR.W2 + .05f, RR.RcLowZ)));
            // on its back as it has turned north, just before it leaps
            Vector3 mane = V(RR.KnightCraneX, RR.W2 + .35f, RR.KnLowZ - 1.95f);
            // (it waits on the wall's walk: under the knight's low end there is nothing to stand on while the knight is away)
            Vector3 beside = V(RR.KnightCraneX, RR.W2 + .05f, RR.Wall2Inner(RR.KnightCraneX) - 2.5f);
            var hangs = One("knight crane, its mane", beside, Vector3.forward, At(c => RT.Mod(c - RT.KnightDelay, 2.0 * RT.KnightCycle), 2.0 * RT.KnightCycle, RT.KnightTurn - .05, () => mane));
            var climb = Climbs(Vector3.forward, .8f);
            hangs.command = (r, t) => r.at > 0f ? climb(r, t) : default;
            // 6. the king's banner: 3 s before the gust
            float midZ = (RR.BannerZ0 + RR.BannerZ1) * .5f;
            Vector3 low = V(RR.GateHX0 - RR.LedgeDepth - .65f, RR.W3 + .05f, midZ), high = V(RR.GateHX0 - .6f, RR.LedgeY + .05f, midZ - 1f);
            var lower = One("king's banner, lower", low, Vector3.right, At(c => RT.Mod(c, RT.GustCycle), RT.GustCycle, 5.0, () => low));
            var upper = One("king's banner, upper", high, Vector3.right, At(c => RT.Mod(c, RT.GustCycle), RT.GustCycle, 5.0, () => high));
            lower.command = upper.command = Climbs(Vector3.right);

            return Jointed(new Plan
            {
                prefab = "Assets/Prefabs/PawnRushSections/Early_1-5_RookRampart.prefab", seconds = 60f,
                runners = new List<Runner> { climbs, under, walk, hole, rides, inside, plank, swept, crown, hangs, lower, upper },
                watch = s =>
                {
                    var list = new List<Watch>();
                    Vector3 In(Vector3 world) => frame.InverseTransformPoint(world);
                    void Seen(string name, Func<Vector3> grip) => list.Add(new Watch { name = name, state = () => "", holds = () => true, grip = grip });
                    var all = s.GetComponentsInChildren<Transform>(true);
                    Transform[] Named(string name) => all.Where(t => t.name == name).ToArray();
                    foreach (var l in s.GetComponentsInChildren<SiegeLadder>(true))
                    {
                        l.ShookOff += _ => Knock("a ladder");
                        var unheld = l.GetComponentInChildren<NoClimbSurface>(true);
                        list.Add(new Watch { name = "siege ladder " + (l.Index + 1) + ", can it be held", state = () => unheld.enabled ? "no" : "yes" });
                    }
                    foreach (var r in s.GetComponentsInChildren<DrillRook>(true)) r.Struck += _ => Knock("a drill rook");
                    foreach (var b in s.GetComponentsInChildren<KingsBanner>(true)) b.ThrewOff += _ => Knock("the banner");
                    foreach (var pole in Named("RR forked pole")) Seen(pole.parent.name.Substring(3) + ", its pole", () => In(pole.TransformPoint(0f, -LadderDefender.PoleLength * .5f, 0f)));
                    var floors = s.GetComponentsInChildren<Collider>(true).Where(c => c.name == "RR trapdoor floor").ToArray();
                    list.Add(new Watch { name = "murder holes, what holds", state = () => string.Concat(floors.Select(c => c.enabled ? "1" : "0")) });
                    var lids = Named("RR trapdoor lid");
                    list.Add(new Watch { name = "murder holes, their lids", state = () => string.Concat(lids.Select(t => Quaternion.Angle(t.localRotation, Quaternion.identity) > 45f ? "1" : "0")) });
                    foreach (string tower in new[] { "RR siege tower A", "RR siege tower B" })
                    {
                        var wheel = Named(tower + " wheel")[0]; var crew = Named(tower + " crew")[0];
                        Seen(tower.Substring(3) + ", a wheel's rim", () => In(wheel.position + wheel.rotation * V(.9f, 0f, 0f)));
                        Seen(tower.Substring(3) + ", its crew", () => In(crew.position + crew.rotation * V(0f, 1.5f, 0f)));
                    }
                    var lines = s.GetComponentsInChildren<Renderer>(true).Where(r => r.name.StartsWith("RR drill line ")).ToArray();
                    foreach (var line in lines) list.Add(new Watch { name = line.name.Substring(3), state = () => line.sharedMaterial != null ? line.sharedMaterial.name : "-" });
                    foreach (string part in new[] { "RR rook crane trolley", "RR rook crane chain", "RR knight crane trolley", "RR knight crane cable" })
                    {
                        var t = Named(part)[0];
                        Seen(part.Substring(3), () => In(t.position));
                    }
                    foreach (var spoke in Named("RR treadwheel wheel")) Seen("a treadwheel's rim", () => In(spoke.TransformPoint(0f, 2f, 0f)));
                    // The cloth leaps into the wind and out of it from one frame to the next (the same instant of the clock on every
                    // PC: the state below): its ends are compared but for that frame.
                    bool Steady() => RT.Windy(ObstacleClock.Now - .04) == RT.Windy(ObstacleClock.Now + .04);
                    void Blown(string name, Func<Vector3> grip) => list.Add(new Watch { name = name, state = () => RT.Windy(ObstacleClock.Now) ? "wind" : "calm", holds = Steady, grip = grip });
                    foreach (string cloth in new[] { "lower", "upper" })
                    {
                        var hem = Named("RR king's banner " + cloth + " strip 8")[0];
                        Blown("king's banner " + cloth + ", its hem", () => In(hem.position));
                    }
                    var pennant = Named("RR pennant")[0];
                    Blown("a pennant's end", () => In(pennant.TransformPoint(-2f, 0f, 0f)));
                    return list;
                },
                judged = s => new[] { "a ladder", "a drill rook", "the banner" }.ToDictionary(by => by, by => rampartKnocks.TryGetValue(by, out int n) ? n : 0),
                takeovers = new[] { 8f, 22.5f, 40f },
            });
        }
    }
}
