using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEditor;
using UnityEngine;
using T = ChessFight.PawnRush.RoyalIcePondTimes;
using Object = UnityEngine.Object;

namespace ChessFight.PawnRush.Editor
{
    // R1120 12-26 (the user: "얼음 연못 구간 전체가 온라인에도 똑같이 적용 되는 지 점검해"): each of the pond's places played twice. First as the
    // host: the real pawn simulated, its poses packed into the match's own snapshots (60 a second, one in eight lost) with the
    // obstacle time beside them. Then as a client: a puppet drawn from those bytes between two snapshots, the obstacles on
    // HostObstacleClock, nothing judged - and every machine, the pawn and what the pictures make of it held against the host's.
    // One process, no Steam, no second PC. (The pawn's assembly is not referenced here: read by name.)
    public static partial class RoyalIcePondEffectsCheck
    {
        const BindingFlags Every = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

        sealed class Act
        {
            public string name;
            public float seconds, at;          // the clock's round starts here ...
            public double cycle = 1.0;         // ... of this long
            public Vector3 from, facing = Vector3.forward, velocity;
            public Func<float, Vector3> pawnAt;   // (instead of from: read once the clock is set)
            public Func<float, CharacterCommand> command = _ => default;
            public bool wet;                   // it ends in the water: also played without IcePondSpeeds, and photographed
            public RampartMover ride;          // what the pawn is held against
        }

        sealed class Beat
        {
            public double clock;               // the obstacles' at the last physics step
            public Vector3[] places; public Quaternion[] turns;
            public Vector3 hips; public Vector3[] limbs;
        }

        sealed class Pictures
        {
            public int shaved, landings, prints, splashes, felt, floeLandings;
            public float wave, white; public Vector3 splash; public double firstWet = -1.0;
            public override string ToString() => "ice shaved " + shaved + ", landings on ice " + landings + ", prints in the snow " + prints + ", floe landings " + floeLandings
                + ", splashes " + splashes + (splashes > 0 ? " (" + F(splash.x) + ", " + F(splash.y) + ", " + F(splash.z) + " m/s)" : "") + ", frames the water felt it " + felt + ", highest wave by what floats " + F(wave * 100f) + " cm, bubbles and spray " + F(white);
        }

        static RampartMover[] movers;
        static Rigidbody[] moverBodies;
        static double fixedClock;              // what the obstacles last read in a physics step
        static double hostOffset;

        static double HostClock() { double t = Time.fixedTimeAsDouble + hostOffset; if (Time.inFixedTimeStep) fixedClock = t; return t; }

        static string Held(MonoBehaviour pawn) { var p = pawn.GetType().GetProperty("Grabbing", Every); return p != null ? p.GetValue(pawn).ToString() : "?"; }

        static MonoBehaviour Ragdoll(GameObject body) => body.GetComponentsInChildren<MonoBehaviour>().First(m => m.GetType().Name == "RagdollPawn");

        static Beat Now(Rigidbody[] parts) => new Beat
        {
            clock = fixedClock,
            places = moverBodies.Select(b => b.position).ToArray(), turns = moverBodies.Select(b => b.rotation).ToArray(),
            hips = parts[0].position, limbs = parts.Select(p => p.position).ToArray(),
        };

        // the host's at the same clock, between its two nearest frames (null: outside what was kept)
        static Beat HostAt(List<Beat> kept, double clock)
        {
            for (int i = 1; i < kept.Count; i++)
            {
                if (kept[i].clock < clock || kept[i - 1].clock > clock) continue;
                var a = kept[i - 1]; var b = kept[i];
                float t = b.clock > a.clock ? (float)((clock - a.clock) / (b.clock - a.clock)) : 0f;
                return new Beat
                {
                    clock = clock,
                    places = a.places.Select((p, k) => Vector3.Lerp(p, b.places[k], t)).ToArray(), turns = a.turns.Select((q, k) => Quaternion.Slerp(q, b.turns[k], t)).ToArray(),
                    hips = Vector3.Lerp(a.hips, b.hips, t), limbs = a.limbs.Select((p, k) => Vector3.Lerp(p, b.limbs[k], t)).ToArray(),
                };
            }
            return null;
        }

        static IEnumerator Online()
        {
            movers = placed.GetComponentsInChildren<RampartMover>();
            moverBodies = movers.Select(m => m.GetComponent<Rigidbody>()).ToArray();
            Log("      " + movers.Length + " machines: " + string.Join(", ", movers.GroupBy(m => m.GetType().Name).Select(g => g.Key + " " + g.Count())) + "; physics every " + F(Time.fixedDeltaTime * 1000f) + " ms");
            var water = placed.GetComponentInChildren<RoyalIcePondWater>(); var works = placed.GetComponentInChildren<RoyalIcePondWorks>();
            var snow = placed.GetComponentInChildren<RoyalIcePondSnow>(); var pool = placed.GetComponentInChildren<GardenSplashPool>();
            var ice = placed.GetComponentInChildren<IceFloor>(); var glaze = placed.GetComponentInChildren<GlazeBridge>();
            var eave = placed.GetComponentInChildren<EaveSnow>(); var roof = placed.GetComponentInChildren<RoofAvalanche>();
            Check("everything that judges or draws is there", water != null && water.Ready && works != null && snow != null && pool != null && ice != null && glaze != null && eave != null && roof != null, "water, works, snow, splash, ice, glaze, eave, avalanche");
            int[] Judged() => new[] { ice.Slips, glaze.Pushes, glaze.Slips, eave.Knocked, roof.Caught };
            var floes = movers.OfType<PondFloe>().ToArray();
            var outer = floes.First(f => f.Ring == 0);
            var carousel = movers.OfType<SkateCarousel>().First();

            var yardWay = (T.P(27f, 124f) - T.P(27f, 125f)).normalized;
            CharacterCommand Go(Vector3 way, bool sprint = true) => new CharacterCommand { Move = frame.TransformDirection(way.normalized), Sprint = sprint };
            var bridge = glaze.transform;
            Vector3 OnBridge(float down) => frame.InverseTransformPoint(bridge.TransformPoint(new Vector3(0f, glaze.Rise * (T.GlazeLen - down) / T.GlazeLen, T.GlazeLen - down)));
            Vector3 up = T.Dir(T.BridgeA);
            var acts = new[]
            {
                new Act { name = "the chute", seconds = 4f, from = T.Gate + V(0f, .08f, -.6f), command = t => Go(Vector3.forward) },
                new Act { name = "the ice way", seconds = 6f, from = T.P(27f, 125f, .2f), facing = yardWay, command = t => t < 2.4f ? Go(yardWay) : t < 3.6f ? default : Go(-yardWay) },
                new Act { name = "a saw's strip", seconds = 5f, wet = true, at = T.SawPause + 7f / T.SawV - 1.2f, cycle = T.SawCycle, from = T.RailPoint(0, 8f, .2f), facing = T.Dir(T.Rails[0]) },
                new Act { name = "the carousel", seconds = 4f, at = 9.9f, cycle = T.Turn, from = T.Grab, facing = -T.Dir(T.GrabAt), ride = carousel, command = t => new CharacterCommand { Grab = true } },
                new Act { name = "a floe", seconds = 4f, pawnAt = lead => frame.InverseTransformPoint(outer.transform.position) + V(0f, 1.4f, 0f), ride = outer },
                new Act { name = "the pavilion's snow", seconds = 5f, at = 1f, cycle = T.SnowTurn, from = T.P(4.2f, 200f, T.PavRoofY(4.2f) + .3f), facing = T.Dir(290f), command = t => t < 2.5f ? Go(T.Dir(290f), false) : default },
                new Act { name = "the glazed bridge", seconds = 5f, at = T.GlazeCycle - .8f, cycle = T.GlazeCycle, from = OnBridge(3f) + V(0f, .2f, 0f), facing = up, command = t => Go(up) },
                new Act { name = "the avalanche", seconds = 5f, wet = true, at = T.SlideCycle - 1f, cycle = T.SlideCycle, from = Roof(4f, 46.5f, .4f) },
                new Act { name = "a jump into the water", seconds = 2.5f, wet = true, from = T.P(16f, 150f, 3f), velocity = T.Dir(60f) * 4f + Vector3.up, facing = T.Dir(60f) },
            };
            double onlineSize = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            hostOffset = onlineSize - Time.fixedTimeAsDouble;
            ObstacleClock.Use(HostClock);
            var worst = movers.Select(m => m.GetType().Name).Distinct().ToDictionary(n => n, n => Vector2.zero);
            float pawnOff = 0f, limbOff = 0f, rideOff = 0f; bool held = false; int judgedOnClient = 0, compared = 0; int[] judgedOnHost = new int[5];
            var wets = new List<(string name, Pictures host, Pictures without, Pictures client)>();
            var dry = new List<(string name, Pictures host, Pictures client)>();
            Type poseType = null, wireType = null; MethodInfo pack = null, unpack = null, blend = null;
            int only = Array.IndexOf(Environment.GetCommandLineArgs(), "-ipAct");   // one place alone (its name or a part of it)
            string wanted = only >= 0 ? Environment.GetCommandLineArgs()[only + 1] : "";
            foreach (var act in acts)
            {
                if (!act.name.Contains(wanted)) continue;
                // ---------------------------------------------------------------- the host
                ObstacleClock.Authority = true;
                ObstacleClock.Use(HostClock);
                // (in the entry yard first: the pictures look for new pawns once a second)
                var body = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(PawnPath), frame.TransformPoint(V(5f, T.BankY + .3f, 4f)), Quaternion.LookRotation(frame.TransformDirection(act.facing)));
                for (int i = 0; i < 75; i++) yield return null;
                hostOffset += T.Mod(act.at - (Time.fixedTimeAsDouble + hostOffset), act.cycle);
                for (int i = 0; i < 4; i++) yield return null;
                var pawn = Ragdoll(body);
                var type = pawn.GetType();
                if (poseType == null)
                {
                    poseType = type.Assembly.GetType("ChessFight.RagdollLab.RagdollPose"); wireType = type.Assembly.GetType("ChessFight.RagdollLab.RagdollSnapshot");
                    var protocol = type.Assembly.GetType("ChessFight.RagdollLab.RagdollNetProtocol");
                    pack = protocol.GetMethod("Snapshot", Every); unpack = protocol.GetMethod("ReadSnapshot", Every); blend = poseType.GetMethod("Blend", Every);
                }
                var driver = body.GetComponentInChildren<ICharacterDriver>();
                if (driver is ITeamAssignable member) member.AssignTeam(0);
                SetPhysics(pawn, type);
                var parts = (Rigidbody[])type.GetField("bodies", Every).GetValue(pawn);
                driver.Teleport(frame.TransformPoint(act.pawnAt != null ? act.pawnAt(0f) : act.from), Quaternion.LookRotation(frame.TransformDirection(act.facing)));
                if (act.velocity != Vector3.zero) (driver as ILaunchable ?? body.GetComponentInChildren<ILaunchable>()).Launch(frame.TransformDirection(act.velocity));
                if (act.ride == carousel)
                {
                    // a step hung on the turning frame beside a handle: the pawn rides on it, takes hold, and the step goes
                    string how = "never";
                    foreach (float under in new[] { .75f, .6f, .9f, 1.05f })
                        foreach (float beside in new[] { .3f, .42f })
                        {
                            if (how != "never") continue;
                            var h = T.Handle(ObstacleClock.Now, 0);
                            var o = new Vector3(h.x - T.K.x, 0f, h.z - T.K.y).normalized;
                            var step = new GameObject("check: a step on the carousel");
                            step.transform.SetPositionAndRotation(frame.TransformPoint(h + o * (beside + .1f) + Vector3.down * (under + .05f)), Quaternion.LookRotation(frame.TransformDirection(-o)));
                            step.transform.SetParent(carousel.transform, true);
                            step.AddComponent<BoxCollider>().size = new Vector3(1.2f, .1f, 1f);
                            driver.SetCommand(default);
                            driver.Teleport(frame.TransformPoint(h + o * beside + Vector3.down * (under - .02f)), Quaternion.LookRotation(frame.TransformDirection(-o)));
                            for (int i = 0; i < 90 && how == "never"; i++)
                            {
                                var hold = act.command(0f);
                                var now = T.Handle(ObstacleClock.Now, 0);
                                var inwards = new Vector3(T.K.x - now.x, 0f, T.K.y - now.z).normalized;
                                hold.Move = frame.TransformDirection(inwards) * .25f;
                                driver.SetCommand(i < 15 ? default : hold);
                                yield return null;
                                if (Held(pawn) == "True") how = "from a step " + F(under) + " m under it, " + F(beside) + " m out";
                            }
                            Object.Destroy(step);
                        }
                    held = how != "never";
                    Log("      holding the carousel's handle: " + how);
                }
                var kept = new List<Beat>(); var bytes = new List<(double clock, byte[] data)>();
                var capture = type.GetMethod("CaptureNetworkPose", Every);
                var before = Judged();
                var hostSaw = new Pictures(); var tally = Tally(works, snow, pool, floes);
                int frames = Mathf.RoundToInt(act.seconds * 60f);
                for (int i = 0; i < frames; i++)
                {
                    driver.SetCommand(act.command(i / 60f));
                    yield return null;
                    kept.Add(Now(parts));
                    if (act.ride == carousel && i % 30 == 29) Log("         holding on after " + F((i + 1) / 60f) + " s: " + Held(pawn) + ", at " + F(frame.InverseTransformPoint(parts[0].position).x) + ", " + F(frame.InverseTransformPoint(parts[0].position).y) + ", " + F(frame.InverseTransformPoint(parts[0].position).z));
                    var pose = Activator.CreateInstance(poseType);
                    capture.Invoke(pawn, new[] { pose });
                    // as the physics has it, at the obstacle time beside it (the drawn transforms are up to a step behind)
                    poseType.GetField("hips").SetValue(pose, parts[0].position);
                    var turned = (Quaternion[])poseType.GetField("rotations").GetValue(pose);
                    for (int k = 0; k < turned.Length; k++) turned[k] = parts[k].rotation;
                    poseType.GetField("id").SetValue(pose, 7ul);
                    var list = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(poseType));
                    list.Add(pose);
                    if (i % 8 != 5 || i == frames - 1) bytes.Add((fixedClock, (byte[])((byte[])pack.Invoke(null, new object[] { 1ul, (uint)i + 1, (uint)(i * 1000 / 60), list, fixedClock })).Clone()));   // (its array is the next one's too)
                    See(hostSaw, tally, works, snow, pool, floes, water, act.wet && i % 3 == 0);
                    if (act.wet && hostSaw.firstWet < 0.0 && hostSaw.splashes > 0) hostSaw.firstWet = fixedClock;
                    if (act.wet && hostSaw.firstWet > 0.0 && Math.Abs(fixedClock - hostSaw.firstWet - .3) < .009) SplashShot(act.name, "host", parts[0].position);
                }
                var after = Judged();
                for (int k = 0; k < after.Length; k++) judgedOnHost[k] += after[k] - before[k];
                Vector3 went = frame.InverseTransformPoint(kept[kept.Count - 1].hips) - frame.InverseTransformPoint(kept[0].hips);
                Object.Destroy(body);
                for (int i = 0; i < (act.wet ? 300 : 90); i++) yield return null;

                // ---------------------------------------------------------------- the client(s)
                var snaps = bytes.Select(b =>
                {
                    var s = Activator.CreateInstance(wireType);
                    if (!(bool)unpack.Invoke(null, new[] { b.data, 1ul, s })) throw new InvalidOperationException("a snapshot was refused");
                    return s;
                }).ToArray();
                double Stamp(object s) => (double)wireType.GetField("obstacleTime").GetValue(s);
                object PoseOf(object s) => wireType.GetMethod("At").Invoke(s, new object[] { 0 });
                Pictures without = null;
                foreach (bool speeds in act.wet ? new[] { false, true } : new[] { true })
                {
                    IcePondSpeeds.On = speeds;
                    var clock = new HostObstacleClock();
                    double first = Stamp(snaps[0]), last = Stamp(snaps[snaps.Length - 1]);
                    clock.Sample(first, Time.timeAsDouble + 1.0 / 60.0, 1.0);
                    ObstacleClock.Authority = false;
                    ObstacleClock.Use(() => { double t = clock.Now(Time.timeAsDouble); if (Time.inFixedTimeStep) fixedClock = t; return t; });
                    var ghost = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(PawnPath), (Vector3)poseType.GetField("hips").GetValue(PoseOf(snaps[0])), Quaternion.identity);
                    var puppet = Ragdoll(ghost);
                    type.GetMethod("SetNetworkPuppet", Every).Invoke(puppet, new object[] { true });
                    var limbs = (Rigidbody[])type.GetField("bodies", Every).GetValue(puppet);
                    var apply = type.GetMethod("ApplyNetworkPose", Every);
                    var drawn = Activator.CreateInstance(poseType);
                    apply.Invoke(puppet, new[] { PoseOf(snaps[0]) });
                    // held at the first pose for a moment: the pictures look for new pawns once a second
                    for (int i = 0; i < 75; i++) { clock.Sample(first, Time.timeAsDouble + 1.0 / 60.0, 1.0); yield return null; }
                    var judgedBefore = Judged();
                    var saw = new Pictures(); var had = Tally(works, snow, pool, floes);
                    int at = 0; float actPawn = 0f, actRide = 0f; string worstAt = "";
                    for (int i = 0; ; i++)
                    {
                        double play = first + i / 60.0 + .0037;     // between the snapshots, never on one
                        if (play >= last) break;
                        while (at < snaps.Length - 2 && Stamp(snaps[at + 1]) < play) at++;
                        double a = Stamp(snaps[at]), b = Stamp(snaps[at + 1]);
                        blend.Invoke(null, new object[] { PoseOf(snaps[at]), PoseOf(snaps[at + 1]), Mathf.Clamp01((float)((play - a) / (b - a))), drawn });
                        apply.Invoke(puppet, new[] { drawn });
                        clock.Sample(play, Time.timeAsDouble + 1.0 / 60.0, 1.0);
                        yield return null;
                        See(saw, had, works, snow, pool, floes, water, act.wet && i % 3 == 0);
                        if (act.wet && speeds && Math.Abs(play - hostSaw.firstWet - .3) < .009) SplashShot(act.name, "client", limbs[0].position);
                        if (act.wet && !speeds && Math.Abs(play - hostSaw.firstWet - .3) < .009) SplashShot(act.name, "client_before", limbs[0].position);
                        compared++;
                        if (i < 8) continue;                             // the clock has just been put back to the start
                        var here = Now(limbs);
                        var there = HostAt(kept, here.clock);
                        if (there != null)
                            for (int k = 0; k < movers.Length; k++)
                            {
                                float off = Vector3.Distance(here.places[k], there.places[k]), turn = Quaternion.Angle(here.turns[k], there.turns[k]);
                                string kind = movers[k].GetType().Name;
                                worst[kind] = Vector2.Max(worst[kind], new Vector2(off, turn));
                            }
                        var pawnThere = HostAt(kept, play);
                        if (pawnThere == null) continue;
                        actPawn = Mathf.Max(actPawn, Vector3.Distance(here.hips, pawnThere.hips));
                        for (int k = 0; k < here.limbs.Length; k++) limbOff = Mathf.Max(limbOff, Vector3.Distance(here.limbs[k], pawnThere.limbs[k]));
                        if (act.ride == null) continue;
                        int m = Array.IndexOf(movers, act.ride);
                        float ridden = Vector3.Distance(Quaternion.Inverse(here.turns[m]) * (here.hips - here.places[m]), Quaternion.Inverse(pawnThere.turns[m]) * (pawnThere.hips - pawnThere.places[m]));
                        if (ridden > actRide) { actRide = ridden; worstAt = F(play - first) + " s"; }
                    }
                    var judgedAfter = Judged();
                    for (int k = 0; k < judgedAfter.Length; k++) judgedOnClient += judgedAfter[k] - judgedBefore[k];
                    pawnOff = Mathf.Max(pawnOff, actPawn); rideOff = Mathf.Max(rideOff, actRide);
                    if (speeds)
                        Log("      " + act.name + ": the pawn went (" + F(went.x) + ", " + F(went.y) + ", " + F(went.z) + ") m; judged on the host: slips " + (after[0] - before[0]) + ", glaze " + (after[1] - before[1]) + ", snow " + (after[3] - before[3]) + ", avalanche " + (after[4] - before[4])
                            + "; the client draws it " + F(actPawn * 100f) + " cm off at most" + (act.ride != null ? ", against what it rides " + F(actRide * 100f) + " cm (" + worstAt + ")" : ""));
                    Log("         host:   " + hostSaw); Log("         client" + (speeds ? "" : " (as it was)") + ": " + saw);
                    if (!speeds) without = saw;
                    else if (act.wet) wets.Add((act.name, hostSaw, without, saw));
                    else dry.Add((act.name, hostSaw, saw));
                    Object.Destroy(ghost);
                    double end = last;
                    double left = Time.fixedTimeAsDouble;
                    ObstacleClock.Use(() => { double t = end + Time.fixedTimeAsDouble - left; if (Time.inFixedTimeStep) fixedClock = t; return t; });
                    for (int i = 0; i < (act.wet ? 300 : 90); i++) yield return null;
                }
                IcePondSpeeds.On = true;
            }
            Check("something was compared", compared > (only < 0 ? 2000 : 100), compared + " frames drawn as a client");
            Check("every machine stands where the host has it", worst.Values.All(w => w.x < .03f && w.y < 2f), string.Join(", ", worst.Select(w => w.Key + " " + F(w.Value.x * 100f) + " cm / " + F(w.Value.y) + "°")));
            Check("the pawn is drawn where the host has it", pawnOff < .06f && limbOff < .25f, "hips " + F(pawnOff * 100f) + " cm, any limb " + F(limbOff * 100f) + " cm (one snapshot in eight lost)");
            Check("it stays on what it rides", (held || only >= 0 && !"the carousel".Contains(wanted)) && rideOff < .10f, F(rideOff * 100f) + " cm");
            Check("only the host judges", judgedOnClient == 0 && (only >= 0 || judgedOnHost[0] > 0 && judgedOnHost[1] > 0 && judgedOnHost[4] > 0), "client " + judgedOnClient + "; host: ice " + judgedOnHost[0] + ", glaze's push " + judgedOnHost[1] + " and slip " + judgedOnHost[2] + ", eave snow " + judgedOnHost[3] + ", avalanche " + judgedOnHost[4]);
            foreach (var w in wets)
                Check("the water feels a fall on the client too: " + w.name, w.host.splashes > 0 && w.client.splashes == w.host.splashes && w.client.felt > w.host.felt * .8f && w.client.felt < w.host.felt * 1.2f + 5f
                      && w.client.wave > w.host.wave * .6f && Vector3.Distance(w.client.splash, w.host.splash) < 2.5f,
                      "frames felt " + w.host.felt + " host / " + w.without.felt + " client before / " + w.client.felt + " client now; wave " + F(w.host.wave * 100f) + " / " + F(w.without.wave * 100f) + " / " + F(w.client.wave * 100f)
                      + " cm; the splash's speed off by " + F(Vector3.Distance(w.without.splash, w.host.splash)) + " before, " + F(Vector3.Distance(w.client.splash, w.host.splash)) + " m/s now");
            foreach (var d in dry)
            {
                bool Near(int a, int b, float loose) => Mathf.Abs(a - b) <= Mathf.Max(loose, .35f * Mathf.Max(a, b));
                Check("the same underfoot on the client: " + d.name, Near(d.host.shaved, d.client.shaved, 40f) && Near(d.host.landings, d.client.landings, 0f) && Near(d.host.prints, d.client.prints, 3f) && Near(d.host.floeLandings, d.client.floeLandings, 0f),
                      "ice shaved " + d.host.shaved + " / " + d.client.shaved + ", landings " + d.host.landings + " / " + d.client.landings + ", prints " + d.host.prints + " / " + d.client.prints + ", floe landings " + d.host.floeLandings + " / " + d.client.floeLandings);
            }

            // ---------------------------------------------------------------- the host leaves: this PC takes over on the ice
            {
                double from = onlineSize + 40.0, start = Time.fixedTimeAsDouble;
                ObstacleClock.Authority = false;
                ObstacleClock.Use(() => from + Time.fixedTimeAsDouble - start);
                var body = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(PawnPath), frame.TransformPoint(T.P(27f, 125f, .1f)), Quaternion.LookRotation(frame.TransformDirection(yardWay)));
                var pawn = Ragdoll(body); var type = pawn.GetType(); var driver = body.GetComponentInChildren<ICharacterDriver>();
                SetPhysics(pawn, type);
                type.GetMethod("SetNetworkPuppet", Every).Invoke(pawn, new object[] { true });
                for (int i = 0; i < 30; i++) yield return null;
                int slips = ice.Slips;
                var was = moverBodies.Select(b => b.position).ToArray();
                bool dryBefore = !(bool)type.GetProperty("OnSlipperyFloor", Every).GetValue(pawn);
                type.GetMethod("SetNetworkPuppet", Every).Invoke(pawn, new object[] { false });
                ObstacleClock.Authority = true;
                float leap = 0f; int down = 0, slippery = 0;
                for (int i = 0; i < 120; i++)
                {
                    driver.SetCommand(Go(yardWay));
                    yield return null;
                    for (int k = 0; k < moverBodies.Length; k++) { leap = Mathf.Max(leap, Vector3.Distance(moverBodies[k].position, was[k])); was[k] = moverBodies[k].position; }
                    if (type.GetProperty("State", Every).GetValue(pawn).ToString() == "Ragdoll") down++;
                    if ((bool)type.GetProperty("OnSlipperyFloor", Every).GetValue(pawn)) slippery++;
                }
                Check("a client that becomes the host goes on judging", dryBefore && ice.Slips > slips && slippery > 100 && down == 0 && leap < .25f, "ice " + (ice.Slips - slips) + " times in 2 s, slippery " + slippery + " of 120 frames, " + down + " frames down, the most a machine moved in a frame " + F(leap * 100f) + " cm");
                Object.Destroy(body);
            }
            ObstacleClock.Use(null);
            ObstacleClock.Authority = true;
            yield return null;
        }

        static void SetPhysics(MonoBehaviour pawn, Type type)
        {
            var feel = type.GetProperty("PawnRushPhysics", Every);
            if (feel != null) feel.SetValue(pawn, Activator.CreateInstance(feel.PropertyType));
            else { var field = type.GetField("PawnRushPhysics", Every); field.SetValue(pawn, Activator.CreateInstance(field.FieldType)); }
        }

        static int[] Tally(RoyalIcePondWorks works, RoyalIcePondSnow snow, GardenSplashPool pool, PondFloe[] floes) =>
            new[] { works.Shaved, works.Landings, snow.Steps, pool.Splashes, floes.Sum(f => f.Landings) };

        static void See(Pictures p, int[] had, RoyalIcePondWorks works, RoyalIcePondSnow snow, GardenSplashPool pool, PondFloe[] floes, RoyalIcePondWater water, bool measure)
        {
            var n = Tally(works, snow, pool, floes);
            p.shaved = n[0] - had[0]; p.landings = n[1] - had[1]; p.prints = n[2] - had[2]; p.floeLandings = n[4] - had[4];
            if (n[3] - had[3] > p.splashes && p.splashes == 0) p.splash = pool.LastVelocity;
            p.splashes = n[3] - had[3];
            if (water.InWater > 0) p.felt++;
            if (!measure || p.splashes == 0) return;
            var m = water.Measure();
            p.wave = Mathf.Max(p.wave, Mathf.Max(m.nextToFloats, m.highest));
            p.white = Mathf.Max(p.white, m.bubbles + m.spray);
        }

        static void SplashShot(string name, string who, Vector3 hips)
        {
            var p = frame.InverseTransformPoint(hips);
            p.y = T.WaterY;
            Shot("online_" + name.Replace("the ", "").Replace("a ", "").Replace("'s", "").Replace(' ', '_') + "_" + who, p + V(2.2f, 2.4f, -4f), p + V(0f, .2f, 0f), 45f);
        }
    }
}
