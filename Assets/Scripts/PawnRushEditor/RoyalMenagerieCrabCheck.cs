using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using ChessFight.Gameplay;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;
using T = ChessFight.PawnRush.RoyalMenagerieTimes;

namespace ChessFight.PawnRush.Editor
{
    // The beach crabs' part of the menagerie's checks (⑤, R1121), in a file of its own since 12-22 night, when the user had the
    // throw into the pond taken out: "게가 집게로 던지는 게 아니라 집게로 플레이어를 잡고 위 아래로 흔드는 애니메이션을 넣어".

    // How often something went down by at least Least (m), and how far each time: the strokes of a shake. (The crab's small
    // dip as it gathers itself before the first, at most 0.13 m, is not one.)
    public sealed class CrabStrokes
    {
        public const float Least = .15f;
        public readonly List<float> Falls = new List<float>();
        int way;
        float high, low;
        bool begun;

        public void See(float y)
        {
            if (!begun) { begun = true; high = low = y; }
            if (way >= 0)
            {
                high = Mathf.Max(high, y);
                if (y < high - Least) { way = -1; low = y; }
            }
            if (way <= 0)
            {
                if (y < low) low = y;
                else if (y > low + Least)
                {
                    if (way < 0) Falls.Add(high - low);
                    way = 1;
                    high = y;
                }
            }
        }

        // the last way down (onto the sand) counted
        public void End()
        {
            if (way < 0) Falls.Add(high - low);
            way = 1;
        }

        public void Clear()
        {
            Falls.Clear();
            way = 0;
            begun = false;
        }

        public string Text() => Falls.Count + " (" + string.Join(", ", Falls.ConvertAll(f => f.ToString("0.00", CultureInfo.InvariantCulture))) + " m)";
    }

    // Edit mode, nobody there: a great many catches worked out as BeachCrab works them out (CrabGrip.Hold) - every crab, both
    // claws near and far, the jaws closing every 0.47 s of its cycle - and each followed to its end: where and how it sets
    // whoever it holds down, how often it shakes them, that nothing in it jumps.
    public static class RoyalMenagerieCrabCourse
    {
        const float Step = .002f, StepMost = 12f;      // s between two looks; the claw's fastest (m/s): a leap of 2 cm is 10 more
        const float SetOff = .01f, SetSpeedMost = .1f, SoleMost = .06f, ApartLeast = .3f;

        static string F(double v) => v.ToString("0.###", CultureInfo.InvariantCulture);

        public static void Run(Action<string, bool, string> check)
        {
            int n = 0, followed = 0, dry = 0, wrong = 0;
            var strokes = new int[6];
            float rLow = float.MaxValue, rHigh = float.MinValue, xLow = float.MaxValue, xHigh = float.MinValue, yOff = 0f, slow = 0f, sole = float.MaxValue, fast = 0f, turned = 0f;
            float fallLow = float.MaxValue, fallHigh = 0f, walk = 0f, off = 0f, apart = float.MaxValue, leap = 0f;
            double shortest = double.MaxValue, longest = 0.0, backLate = 0.0;
            string soleAt = "", fastAt = "", wrongAt = "", leapAt = "", dryAt = "";
            for (int crab = 0; crab < 4; crab++)
                for (int i = 0; i < 48; i++)
                    for (int claw = 0; claw < 4; claw++)
                    {
                        int side = claw & 1, reach = claw >> 1;
                        // (the 1.8 billion s clock's size, its cycle's and its slots' phases both gone through)
                        double at = 1.8e9 + i * .47 + crab * 3.1 + claw * 41.3;
                        float round = ((i * 7 + claw * 3) % 5 - 2) * .5f * CrabGrip.TurnMost, raise = ((i * 3 + crab) % 5 - 2) * .5f;
                        raise *= raise > 0f ? CrabGrip.RaiseMost : CrabGrip.RaiseDown;
                        var out0 = CrabGrip.Turned(CrabGrip.Table(CrabGrip.StrikeClip(side, reach), CrabGrip.StrikeT, CrabGrip.Part.G), round);
                        out0.y = 0f;
                        var c = new CrabGrip.Hold(crab, side, reach, at, round, out0.normalized * ((i % 3 - 1) * CrabGrip.AimR), raise, null);
                        string what = "crab " + crab + (side == 0 ? " L" : " R") + (reach == 0 ? " near" : " far") + ", " + c.Strokes + " strokes, at " + F(T.Mod(at, T.CrabCycle)) + " s of its cycle";
                        n++;
                        strokes[c.Strokes]++;
                        shortest = Math.Min(shortest, c.LetAt - at);
                        longest = Math.Max(longest, c.LetAt - at);
                        // where they stand then: on the beach (its frame: x before the file, z out from the cage's middle)
                        Vector3 g = Spot(c, c.LetAt);
                        float r = new Vector2(g.x, g.z).magnitude;
                        rLow = Mathf.Min(rLow, r);
                        rHigh = Mathf.Max(rHigh, r);
                        xLow = Mathf.Min(xLow, g.x);
                        xHigh = Mathf.Max(xHigh, g.x);
                        yOff = Mathf.Max(yOff, Mathf.Abs(g.y - CrabGrip.SetH));
                        slow = Mathf.Max(slow, (Spot(c, c.LetAt) - Spot(c, c.LetAt - .02)).magnitude / .02f);
                        bool rock = (g.z < T.RockIn + CrabGrip.Girth || g.z > T.RockOut - CrabGrip.Girth) && g.x < g.z * Mathf.Tan(1.5f * Mathf.Deg2Rad) + .03f + CrabGrip.Girth - .01f;
                        if (rock || r < T.TierR0 + CrabGrip.Girth || r > T.TierR1 - CrabGrip.Girth) { dry++; if (dryAt.Length == 0) dryAt = what + ": " + g.ToString("0.00"); }
                        if ((i + claw) % 4 != 0) continue;
                        // the whole of it
                        followed++;
                        var beat = new CrabStrokes();
                        Vector3 was = Spot(c, at), stoodWas = c.StepAt(at);
                        for (double t = at + Step; t < c.BackAt + .1; t += Step)
                        {
                            if (t < c.EndAt)
                            {
                                Vector3 now = Spot(c, t);
                                float v = (now - was).magnitude / Step;
                                if (v > fast) { fast = v; fastAt = what + ", " + F(t - at) + " s on"; }
                                was = now;
                                if (t > c.ShakeAt && t <= c.LetAt)
                                {
                                    float a = c.LeanAt(t) * Mathf.Deg2Rad, under = now.y - .555f * Mathf.Cos(a) - .264f * Mathf.Abs(Mathf.Sin(a));
                                    if (under < sole) { sole = under; soleAt = what + ", " + F(t - c.ShakeAt) + " s into the shake"; }
                                }
                                // (someone caught high in the air comes down in the lift, before the first stroke)
                                if (t <= c.LetAt && (raise <= CrabGrip.RaiseDown || t >= c.ShakeAt)) beat.See(now.y);
                                turned = Mathf.Max(turned, Mathf.Abs(c.YawAt(t)));
                            }
                            Vector3 stood = c.StepAt(t);
                            float step = (stood - stoodWas).magnitude / Step;
                            if (step > leap) { leap = step; leapAt = what + ", " + F(t - at) + " s on"; }
                            stoodWas = stood;
                            off = Mathf.Max(off, Mathf.Abs(stood.z));
                            walk = Mathf.Max(walk, Mathf.Abs(T.CrabShift(t) + stood.z - T.CrabShift(t - Step) - c.StepAt(t - Step).z) / Step);
                            apart = Mathf.Min(apart, 4.5f - Mathf.Abs(stood.z) - 2f * 1.15f);
                        }
                        beat.End();
                        if (beat.Falls.Count != c.Strokes + 1) { wrong++; wrongAt = what + ": " + beat.Text(); }
                        foreach (float f in beat.Falls) { fallLow = Mathf.Min(fallLow, f); fallHigh = Mathf.Max(fallHigh, f); }
                        backLate = Math.Max(backLate, c.StepAt(c.BackAt + .01).magnitude);
                        // the next one caught while the crab still walks that step off
                        double again = c.EndAt + CrabGrip.RestT + CrabGrip.StrikeT;
                        stoodWas = c.StepAt(again - Step);
                        var next = new CrabGrip.Hold(crab, 1 - side, reach, again, 0f, Vector3.zero, 0f, c);
                        for (double t = again; t < next.BackAt + .1; t += Step)
                        {
                            Vector3 stood = next.StepAt(t);
                            float step = (stood - stoodWas).magnitude / Step;
                            if (step > leap) { leap = step; leapAt = what + ", in the next catch " + F(t - again) + " s on"; }
                            stoodWas = stood;
                        }
                    }
            check("E3 a crab's catch always ends on the sand before it (" + n + " worked out): clear of the beach's edges and the rock piles, the grip point " + F(CrabGrip.SetH) + " m over it and still",
                  dry == 0 && yOff <= SetOff && slow <= SetSpeedMost && longest <= 3.4,
                  "set down " + F(xLow) + " .. " + F(xHigh) + " m before the file, " + F(rLow) + " .. " + F(rHigh) + " m from the cage's middle (the beach " + F(T.TierR0) + " .. " + F(T.TierR1) + "), "
                      + dry + " off it" + (dry > 0 ? " (" + dryAt + ")" : "") + "; the height off by at most " + F(yOff) + " m, the claw then at most " + F(slow) + " m/s; from the shut to that " + F(shortest) + " .. " + F(longest) + " s");
            check("E3 every catch shakes them up and down 3 to 5 times and sets them down, its claw never leaping, their feet kept off the sand",
                  wrong == 0 && strokes[3] > 0 && strokes[4] > 0 && strokes[5] > 0 && fast <= StepMost && leap <= 3f && sole >= -SoleMost && apart >= ApartLeast && backLate < 1e-3,
                  followed + " followed every " + F(Step * 1000f) + " ms: " + wrong + " with another count" + (wrong > 0 ? " (" + wrongAt + ")" : "") + "; 3, 4 and 5 strokes: " + strokes[3] + ", " + strokes[4] + ", " + strokes[5]
                      + "; each way down " + F(fallLow) + " .. " + F(fallHigh) + " m; the claw at most " + F(fast) + " m/s (" + fastAt + "); their soles at the lowest " + F(sole) + " m over the sand (" + soleAt + "); the crab turned at most " + F(turned)
                      + " deg, off its file's place by at most " + F(off) + " m (" + F(apart) + " m left between two shells), its own steps at most " + F(leap) + " m/s (" + leapAt + "), walking at most " + F(walk) + " m/s");
        }

        // The grip point at clock t: x before the file, y over the sand, z from the cage's middle along the file's bearing.
        static Vector3 Spot(CrabGrip.Hold c, double t)
        {
            Vector3 p = c.StepAt(t) + c.Local(t, CrabGrip.Part.G);
            p.z += T.CrabMiddleR(c.Crab) + T.CrabShift(t);
            return p;
        }
    }

    // In Play: a crab's catch of a stand-in, of a standing real pawn and of one running at the file, from the strike until they
    // have stood on the sand a second: read every frame against the claw's own course, pictured at its moments.
    //   RM_CRAB_HZ=120    the physics at the game's rate instead of the scene's 50 Hz
    //   RM_CRAB_FILM=<n>  n small pictures a second of every strip, on sheets (rm_crab_<who>_<sheet>.jpg; which is which:
    //                     crab_film.txt), instead of its moments' pictures; RM_CRAB_VIEW=1 from before the crab, 2 close to the claw
    // (RM_ORANG=<s>, the orangutans' switch, lengthens the whole check: more catches)
    public static partial class RoyalMenageriePlayCheck
    {
        // ------------------------------------------------------------------ what it follows

        static int crabStage, sparA;
        static double crabNext;
        const double CrabSettle = .35;   // s from moving the gesture clock on to its picture (the blends done)

        static CrabStandIn crabPawn;
        static bool gripArmed;
        static double gripArmedAt;
        static float gripMaxDelta = -1f;
        const double GripArm = .3;       // s in Play: the frames held short from here on
        // s after the strike began: the claw wound up (its peak, frame 5), lunging open (10), just shut (13), lifting, held up;
        // a catch's own moments follow (GripMomentsOf), or a miss's
        static readonly (double at, string name)[] GripMoments = { (.17, "wind"), (.33, "lunge"), (.45, "shut"), (.70, "lift"), (.88, "held") };
        static readonly (double at, string name)[] MissMoments = { (1.15, "back"), (1.60, "on_guard") };
        // the camera's places from the pawn: (across the claw's way, + on its front side, along the claw's way from the
        // crab, up) m, so that the claw shutting on it is seen from the side; first from the file's back side (the giraffes'
        // trough box stands on the front side)
        static readonly Vector3[] GripEyes = { new Vector3(-2.9f, 0f, 2.1f), new Vector3(-2.4f, -.3f, 2f), new Vector3(2.3f, .3f, 1.5f), new Vector3(2.6f, 1f, 1.8f) };
        static float gripBoneOff, gripBoneRaise;
        static int gripBoneSamples;
        static string gripBoneWorst = "";
        // 12-22 2nd: every shut on someone as it happened (crab, whom, m from their middle, m over their feet, clock)
        static readonly List<(int crab, ILaunchable one, float off, float above, double at)> gripShuts = new List<(int, ILaunchable, float, float, double)>();
        static readonly Dictionary<BeachCrab, int> gripCaught = new Dictionary<BeachCrab, int>();
        // a standing pawn's middle within this of the grip point as the jaws close (12-22 2nd, the coordinator's measure)
        const float GripStandR = .05f;
        // from its hips to where the claw hangs them (m, from AlignT after the shut until it is let go, however fast the claw goes;
        // until 12-22 night 0.15 was let pass in the throw's swing); how far it may lean (deg), dig into the crab (m)
        const float RealFollowMost = .06f, RealLeanMost = 30f, RealDigMost = .05f;
        // where the jaws shut on it, its skin at most this far out from its middle (the shut fingers' round 0.155 and 2 cm squeezed)
        const float RealGirthMost = .175f;
        // set down: watched this long (s); standing then: its hips' height over the sand (0.232 at 50 Hz, 0.254 at 120 Hz), its
        // lean (deg), its speed (m/s); how high over the sand its soles are as the jaws open, how fast it is then
        const double StoodT = 1.0;
        const float StandLow = .19f, StandHigh = .29f, StandLeanMost = 10f, StandSpeedMost = .25f, SetHighMost = .08f, SetSpeedMost = .5f;
        // a foot that stands moves at most this (m) until it steps again, whatever the body does
        const float FootMost = .03f, OnSand = .01f;   // a foot no more than OnSand (m) over the beach stands on it
        const int StandLeast = 2;                     // feet on the sand at any moment
        // the most a bone's speed may change from one frame to the next (m/s), by CrabGauge.Groups: a tenth of a second's strike
        // takes a claw from nothing to 11 m/s, its feet's quickest steps go 1 m in 0.13 s
        static readonly float[] CrabJumpMost = { 10f, 10f, 2.5f, 8f, 2.5f };
        // the same of a real pawn's hips, head and feet as drawn, by PawnEye's phases: as the jaws shut on it (a run stopped by
        // the neck), hanging (the claw's own strokes change by up to 2.2), let go
        static readonly float[] PawnJumpMost = { float.MaxValue, 4.5f, 3.5f, 1.5f };

        static void CrabClear()
        {
            crabStage = 0;
            CrabMotion.CheckShift = 0.0;
            CrabMotion.CheckQuiet = false;
            crabPawn = null;
            GripTimeBack();
            gripArmed = false;
            foreach (var s in gripStrips) s.Drop();
            gripStrips.Clear();
            gripShuts.Clear();
            gripCaught.Clear();
            gripBoneSamples = 0;
            gripBoneOff = gripBoneRaise = 0f;
            gripBoneWorst = "";
            crabGauges.Clear();
            crabLinks.Clear();
            CrabCrossGone();
            crabCatches.Clear();
            crabSets.Clear();
            crabHeld.Clear();
            gripStandWent.Clear();
            WaterZone.Touched -= CrabDips;
            CrabRealGone();
            CrabRunGone();
            CrabPhysicsBack();
        }

        // 12-22 '집게 판정': one 1.2 m before the crab file's line where crab 1's claws reach as it walks by (a pawn-sized stand-in
        // a claw can hang from), one 0.85 m behind the line (inside the old pinch box, out of every claw's reach) and one 3.1 m
        // before the file at r 45 (beside it, out of reach). 12-22 2nd: a real pawn 4.5 m out from the first, where crab 2's
        // claws pass as crab 1's pass it. 12-22 3rd: real pawns running at crab 3.
        static void CrabPlace(Transform at)
        {
            var fileTurn = Quaternion.Euler(0f, T.CrabB, 0f);
            crabPawn = PlaceCrabPawn("before the crab file's line", at, T.P(T.CrabB, 41.5f, T.L2) + fileTurn * V(1.2f, 0f, 0f));
            onFile = Place("behind the crab file's line", at, T.P(T.CrabB, 41.5f, T.L2) + fileTurn * V(-.85f, 0f, 0f));
            offFile = Place("beside the crab file", at, T.P(T.CrabB + 4f, 45f, T.L2));   // (12-25: 3.1 m before it, 2.4 until they stepped out to meet people)
            CrabRealPlace(at, T.P(T.CrabB, 41.5f + 4.5f, T.L2) + fileTurn * V(1.2f, 0f, 0f), Quaternion.LookRotation(fileTurn * Vector3.left));
            CrabRunPlan();
            gripStrips.Add(new GripStrip { Prefix = "rm_play_crab_grip", Who = "the stand-in before its file", One = () => crabPawn });
            if (crabRealOne != null)
                gripStrips.Add(new GripStrip { Prefix = "rm_play_crab_real", Who = "the real pawn before its file", One = () => crabRealOne, Extra = CrabRealNow });
            WaterZone.Touched -= CrabDips;
            WaterZone.Touched += CrabDips;
            if (CrabFps > 0f)
            {
                File.WriteAllText(Path.Combine(RoyalMenagerieValidation.Folder, "crab_film.txt"), "");
                CrabLight();
            }
        }

        static float CrabFps => float.TryParse(Environment.GetEnvironmentVariable("RM_CRAB_FILM"), NumberStyles.Float, CultureInfo.InvariantCulture, out float v) ? v : 0f;

        // The film's sun (the check's own pictures make the same one, later).
        static void CrabLight()
        {
            if (RenderSettings.sun != null) return;
            RenderSettings.skybox = AssetDatabase.GetBuiltinExtraResource<Material>("Default-Skybox.mat");
            RenderSettings.ambientMode = AmbientMode.Skybox;
            RenderSettings.ambientIntensity = 1f;
            var sun = new GameObject("Play check sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.25f;
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(50f, 20f, 0f);
            RenderSettings.sun = sun;
            DynamicGI.UpdateEnvironment();
        }

        // ------------------------------------------------------------------ the stand-in

        // A pawn-sized stand-in (1 m, a pawn's shape drawn) before the file that a crab's claw can hang from (IMachineCarry).
        // Set down, it stands there a second, then is back home for the next catch. Nothing here throws it any more.
        sealed class CrabStandIn : MonoBehaviour, ICharacterDriver, IHitReceiver, ILaunchable, IMachineCarry
        {
            public float feet;
            public Vector3 home;
            public readonly List<(double at, Vector3 hips)> Carries = new List<(double, Vector3)>();
            public readonly List<(double at, Vector3 velocity, Vector3 feet)> Drops = new List<(double, Vector3, Vector3)>();
            public readonly List<(double at, Vector3 velocity)> Launches = new List<(double, Vector3)>();
            public bool gone;   // to a checkpoint, or by a skill: no claw has it any more
            float homeAt;
            public void SetCommand(in CharacterCommand command) { }
            public Transform FollowTarget => transform;
            public void Teleport(Vector3 position, Quaternion rotation) { }
            public void ApplyHit(Vector3 push, float knockdownSeconds, float staminaDamage, bool dropFromWallOrRide) { }
            public Vector3 LaunchFrom => transform.position + Vector3.down * feet;
            public void Launch(Vector3 velocity) => Launches.Add((ObstacleClock.Now, velocity));
            public bool Carry(Vector3 hips, Vector3 velocity, Vector3 facing, float lean)
            {
                if (gone) return false;
                Carries.Add((ObstacleClock.Now, hips));
                transform.position = hips;
                homeAt = 0f;
                return true;
            }
            public void Drop(Vector3 velocity)
            {
                Drops.Add((ObstacleClock.Now, velocity, LaunchFrom));
                homeAt = Time.time + (float)StoodT;
            }
            public Vector3 CarryMove => Vector3.zero;
            public bool CarrySprint(float dt) => false;
            public bool CarryShove => false;
            void FixedUpdate()
            {
                if (homeAt <= 0f || Time.time < homeAt) return;
                homeAt = 0f;
                transform.localPosition = home;
            }
        }

        static CrabStandIn PlaceCrabPawn(string name, Transform parent, Vector3 feetAt)
        {
            const float height = 1f;
            var go = new GameObject("R1121 stand-in " + name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = feetAt + Vector3.up * (height * .5f);
            go.AddComponent<BoxCollider>().size = new Vector3(.4f, height, .4f);
            // drawn as a pawn: its base, body, collar and head (no colliders)
            void Part(PrimitiveType type, float y, Vector3 size)
            {
                var p = GameObject.CreatePrimitive(type);
                Object.Destroy(p.GetComponent<Collider>());
                p.transform.SetParent(go.transform, false);
                p.transform.localPosition = new Vector3(0f, y - height * .5f, 0f);
                p.transform.localScale = size;
            }
            Part(PrimitiveType.Cylinder, .05f, new Vector3(.6f, .05f, .6f));
            Part(PrimitiveType.Cylinder, .38f, new Vector3(.3f, .22f, .3f));
            Part(PrimitiveType.Cylinder, .61f, new Vector3(.4f, .025f, .4f));
            Part(PrimitiveType.Sphere, .78f, new Vector3(.34f, .34f, .34f));
            var s = go.AddComponent<CrabStandIn>();
            s.feet = height * .5f;
            s.home = go.transform.localPosition;
            return s;
        }

        // ------------------------------------------------------------------ another PC's crabs (P16g)

        // Online only the host hangs anyone from a claw. Every other PC runs the same device over the pawns the host sends it,
        // with ObstacleClock.Authority off, and has to come to the same catch by itself. So: two crabs more, 60 m under the
        // beach, each of them twice - the host's, with a stand-in of its own before it, and the other PC's, stepped here with
        // Authority off, before it one that only shows where the host's was a moment ago, 60 times a second (as the snapshots
        // come; by the physics' steps, so a slow frame of this run changes nothing, 12-25). Strike after strike the
        // two are made to see something else: the same; the other's jaws close on nothing (it is shown aside) and the host's on
        // someone; the other way round; both catch them, and half way they are gone from the claw.
        sealed class CrabLink : MonoBehaviour
        {
            public enum Scene { Same, OnlyHost, OnlyThere, Gone }

            // one strike: the counts as it began (the host's catches, set-downs, misses, losses, then the other's) and what came of it
            public sealed class Turn
            {
                public Scene Scene;
                public int[] Had, Did;                                             // (Did null: not over)
                public double ShutAt, TookAt = double.NaN, LeftAt = double.NaN;    // clock: the jaws shut; the other PC's claw has someone from, until
                public double Later = double.NaN;                                  // the other's set-down after the host's (s)
                public float Apart;                                                // the shown neck from the other's claw at most (m)
                public bool Over => Did != null;

                public string Fault()
                {
                    int[] want = Scene == Scene.OnlyThere ? new[] { 0, 0, 1, 0 } : Scene == Scene.Gone ? new[] { 1, 0, 0, 1 } : new[] { 1, 1, 0, 0 };
                    for (int i = 0; i < 4; i++)
                        if (Did[i] != want[i] || Did[i + 4] != want[i]) return "[another count: " + string.Join(" ", Did) + "] ";
                    double took = TookAt - ShutAt, left = LeftAt - ShutAt;
                    if (Scene == Scene.OnlyHost ? !(took > .15 && took < .45) : !(took < .06)) return "[taken when?] ";
                    if (Scene == Scene.OnlyThere && !(left < .5)) return "[held on] ";
                    return Apart > ApartMost ? "[apart] " : Math.Abs(Later) > .02 ? "[later] " : "";
                }

                public string Text() => Fault() + Scene + ": in the other's claw from " + F(TookAt - ShutAt) + " to " + F(LeftAt - ShutAt) + " s after the shut, the neck at most " + F(Apart) + " m from it"
                                        + (double.IsNaN(Later) ? "" : ", let go " + F(Later) + " s after the host's");
            }

            public const float ApartMost = .06f;
            const float Aside = .16f;   // m: more than GripR
            static readonly MethodInfo Step = typeof(BeachCrab).GetMethod("FixedUpdate", BindingFlags.Instance | BindingFlags.NonPublic),
                                       Frame = typeof(BeachCrab).GetMethod("LateUpdate", BindingFlags.Instance | BindingFlags.NonPublic);

            public BeachCrab Host, There;
            public CrabStandIn One, Shown;
            public Vector3 Apart;       // from the host's world to the other's
            public Scene[] Plan;
            public CrabGauge HostGauge, ThereGauge;
            public double Born;                                     // scene time it was put down
            public readonly List<Turn> Turns = new List<Turn>();
            readonly GripStrip strip = new GripStrip { Who = "another PC's" };
            Vector3 home;
            int begun, filmed;
            double backAt = double.NaN;

            Turn Last => Turns.Count > 0 ? Turns[Turns.Count - 1] : null;
            int[] Counts() => new[] { Host.Catches, Host.SetDowns, Host.Misses, Host.Lost, There.Catches, There.SetDowns, There.Misses, There.Lost };

            // After each step of the physics: the other PC's crab steps over what it was last shown, then the next of it comes.
            System.Collections.IEnumerator Start()
            {
                home = One.transform.position;
                var step = new WaitForFixedUpdate();
                for (double shown = double.NegativeInfinity;;)
                {
                    yield return step;
                    bool was = ObstacleClock.Authority;
                    ObstacleClock.Authority = false;
                    try { Step.Invoke(There, null); }
                    finally { ObstacleClock.Authority = was; }
                    bool comes = Time.fixedTimeAsDouble - shown > 1.0 / 60.0 - 1e-4;
                    if (comes) { shown = Time.fixedTimeAsDouble; Net(); }
                    Count(comes);
                }
            }

            // What comes over the net.
            void Net()
            {
                double t = Host.Clock;
                var turn = Last;
                if (Host.Strikes > begun)
                {
                    begun = Host.Strikes;
                    if (turn != null && !turn.Over) End(turn);
                    Turns.Add(turn = new Turn { Scene = Plan[Turns.Count % Plan.Length], Had = Counts(), ShutAt = Host.DoesAt + CrabGrip.StrikeT });
                }
                // aside once both crabs have done with aiming, back as soon as their jaws are shut
                float u = turn != null ? (float)(t - turn.ShutAt) : 10f;
                Vector3 aside = Host.transform.forward * (Aside * T.Ease((u + CrabGrip.StrikeT - CrabGrip.LockT) / .09f) * (1f - T.Ease((u - .04f) / .12f)));
                Vector3 shown = Vector3.zero;
                if (turn != null && turn.Scene == Scene.OnlyHost) shown = aside;
                if (turn != null && turn.Scene == Scene.OnlyThere)
                {
                    One.transform.position = home + aside;
                    shown = -aside;
                }
                if (turn != null && turn.Scene == Scene.Gone && Host.Held != null && u > CrabGrip.LiftT + .9f)
                {
                    One.gone = true;
                    One.transform.position = home + Vector3.down * 20f;
                    backAt = t + 2.2;
                }
                if (t >= backAt)
                {
                    One.gone = false;
                    One.transform.position = home;
                    backAt = double.NaN;
                }
                Shown.transform.position = One.transform.position + Apart + shown;
                Frame.Invoke(There, null);
            }

            // After each frame.
            public void Look(bool drawn)
            {
                // (not before the copies have stepped with the clock: they are put down where their file begins, and on the online
                // clock the first step takes them up to 1.5 m along it at once, 12-23)
                if (drawn && Time.fixedTimeAsDouble > Born + .1) { HostGauge.Look(); ThereGauge.Look(); }
                else { HostGauge.Skip(); ThereGauge.Skip(); }
                var turn = Last;
                if (turn == null || turn.Over) return;
                double t = There.Clock;
                if (CrabFps > 0f && drawn && turn.Scene != Scene.Same)   // its film, from beside it
                {
                    if (filmed != Turns.Count)
                    {
                        filmed = Turns.Count;
                        strip.Films.Add(new CrabFilm("there" + Host.Index + "_" + Turns.Count + turn.Scene, 0));
                    }
                    strip.Crab = There;
                    strip.At = turn.ShutAt - CrabGrip.StrikeT;
                    strip.Films[strip.Films.Count - 1].Look(strip, t, Vector3.zero, Shown);
                }
            }

            // After each step: what came of the strike (`comes`: the other has just been shown where the host's hangs, at the step's end).
            void Count(bool comes)
            {
                var turn = Last;
                if (turn == null || turn.Over) return;
                double t = There.Clock, u = t - turn.ShutAt, ends = t + Time.fixedDeltaTime;
                if (There.Held != null)
                {
                    if (double.IsNaN(turn.TookAt)) turn.TookAt = t;
                    if (comes && u > .25 && turn.Scene != Scene.OnlyThere && !One.gone && Host.Held != null && ends < There.Catch.LetAt)
                        turn.Apart = Mathf.Max(turn.Apart, (CrabGrip.Neck(Shown, out _) - There.GripAt(ends)).magnitude);
                }
                else if (!double.IsNaN(turn.TookAt) && double.IsNaN(turn.LeftAt))
                {
                    turn.LeftAt = t;
                    if (Host.SetDowns > turn.Had[1] && There.SetDowns > turn.Had[5]) turn.Later = There.Catch.LetAt - Host.Catch.LetAt;
                }
                if (u > .1 && Host.Does == BeachCrab.Act.Walk && There.Does == BeachCrab.Act.Walk && There.Held == null) End(turn);
            }

            void End(Turn turn)
            {
                var now = Counts();
                turn.Did = Array.ConvertAll(now, x => x);
                for (int i = 0; i < now.Length; i++) turn.Did[i] -= turn.Had[i];
            }

            public void Drop() => strip.Drop();
        }

        static readonly List<CrabLink> crabLinks = new List<CrabLink>();

        static void CrabLinksPlace()
        {
            var root = new GameObject("R1121 crabs of another PC").transform;
            var clips = Resources.LoadAll<AnimationClip>("RoyalMenagerie/Animals/RM_A_Crab");
            var fileTurn = Quaternion.Euler(0f, T.CrabB, 0f);
            var crabs = zoo.GetComponentsInChildren<BeachCrab>();
            for (int i = 0; i < 2; i++)
            {
                var crab = Array.Find(crabs, x => x.Index == i + 1);
                if (crab == null) continue;
                Vector3 file = crab.FileAt(crab.Clock) - crab.transform.rotation * new Vector3(0f, 0f, T.CrabShift(crab.Clock));
                Vector3 before = zoo.TransformPoint(T.P(T.CrabB, 41.5f + 4.5f * i, T.L2) + fileTurn * V(1.2f, 0f, 0f));
                Vector3 host = new Vector3(60f * i, -60f, 0f), there = host + new Vector3(30f, 0f, 0f);
                var link = new GameObject("crab " + crab.Index).AddComponent<CrabLink>();
                link.transform.SetParent(root, false);
                link.Host = CrabCopy(crab, file + host, link.transform, clips, false, out var motion);
                link.HostGauge = new CrabGauge(motion);
                link.There = CrabCopy(crab, file + there, link.transform, clips, true, out motion);
                link.ThereGauge = new CrabGauge(motion);
                link.One = PlaceCrabPawn("the host's, crab " + crab.Index, link.transform, before + host);
                link.Shown = PlaceCrabPawn("as another PC shows it, crab " + crab.Index, link.transform, before + there);
                link.Apart = there - host;
                link.Born = Time.fixedTimeAsDouble;
                link.Plan = i == 0 ? new[] { CrabLink.Scene.OnlyThere, CrabLink.Scene.OnlyHost, CrabLink.Scene.Gone, CrabLink.Scene.Same }
                                   : new[] { CrabLink.Scene.Gone, CrabLink.Scene.Same, CrabLink.Scene.OnlyThere, CrabLink.Scene.OnlyHost };
                crabLinks.Add(link);
            }
        }

        // A crab once more, its model too, its file beginning at `file`; `still`: it is stepped by hand.
        static BeachCrab CrabCopy(BeachCrab crab, Vector3 file, Transform parent, AnimationClip[] clips, bool still, out CrabMotion motion)
        {
            var asleep = new GameObject("asleep");
            asleep.SetActive(false);
            var made = Object.Instantiate(crab.gameObject, asleep.transform);
            made.transform.SetPositionAndRotation(file, crab.transform.rotation);
            made.transform.localScale = crab.transform.lossyScale;
            var copy = made.GetComponent<BeachCrab>();
            copy.enabled = !still;
            foreach (var pose in made.GetComponentsInChildren<AnimalPose>(true)) Object.DestroyImmediate(pose);
            motion = made.GetComponentInChildren<CrabMotion>(true);
            var model = (Transform)typeof(CrabMotion).GetField("model", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(crab.GetComponentInChildren<CrabMotion>());
            Transform Same(Transform of) => of == crab.transform ? made.transform : Same(of.parent).GetChild(of.GetSiblingIndex());
            made.transform.SetParent(parent, true);   // awake from here on, where its file begins
            motion.Configure(copy, Same(model), clips);
            Object.Destroy(asleep);
            return copy;
        }

        static void CrabLinksJudge()
        {
            var over = new List<CrabLink.Turn>();
            var notes = new List<string>();
            var slid = new List<string>();
            bool moves = crabLinks.Count == 2;
            foreach (var link in crabLinks)
            {
                link.Drop();
                foreach (var turn in link.Turns)
                    if (turn.Over) { over.Add(turn); notes.Add("crab " + link.Host.Index + " " + turn.Text()); }
                foreach (var g in new[] { link.HostGauge, link.ThereGauge })
                {
                    string who = (g == link.HostGauge ? "the host's crab " : "the other's crab ") + link.Host.Index;
                    for (int a = 0; a < 2; a++)
                    {
                        moves &= g.Slid[a] <= FootMost && g.Down[a] >= StandLeast;
                        for (int i = 0; i < 5; i++)
                            if (g.Most[a, i, 2] > CrabJumpMost[i]) { moves = false; slid.Add("[" + who + ": " + CrabGauge.Groups[i] + " jumps " + F(g.Most[a, i, 2]) + " m/s, " + g.When[a, i, 2] + "]"); }
                    }
                    slid.Add(who + " " + g.Acting + " frames in its acts, its feet at most " + F(Mathf.Max(g.Slid[0], g.Slid[1])) + " m along the sand (" + g.SlidWhen[g.Slid[1] >= g.Slid[0] ? 1 : 0] + "), at least " + Mathf.Min(g.Down[0], g.Down[1]) + " on it, its shell "
                             + F(Mathf.Max(g.Most[0, 2, 2], g.Most[1, 2, 2])) + " m/s from one frame to the next");
                }
            }
            bool all = true;
            foreach (CrabLink.Scene scene in Enum.GetValues(typeof(CrabLink.Scene))) all &= over.Exists(x => x.Scene == scene);
            Check("P16g a PC that only draws the characters comes to the host's catches by itself (the device stepped with ObstacleClock.Authority off, before it the host's stand-in as it was a moment ago): seen as there; the host's catch its own jaws had missed taken up as they go up; one only it had caught given up as they stay down; one gone from the claw half way - each time the host's own count of catches, set-downs, misses and losses, the neck within "
                  + F(CrabLink.ApartMost) + " m of the claw, no foot sliding and nothing jumping (P16e, P16f)",
                  all && moves && over.TrueForAll(x => x.Fault() == ""),
                  over.Count + " strikes: " + string.Join("; ", notes) + "; " + string.Join("; ", slid));
        }

        // ------------------------------------------------------------------ a real pawn as it is drawn

        // From frame to frame (of 1/40 s at most: over a longer one a smooth swing changes as much as a jump, 12-25): how fast
        // its parts go and how much that changes at once, by itself, as the jaws shut on it (the
        // first ShutT s), hanging, and after it is let go; beside them the claw's grip point.
        sealed class PawnEye
        {
            public const int Free = 0, Shut = 1, Hangs = 2, After = 3;
            const double ShutT = .1;
            static readonly string[] Names = { "mixamorig:Hips", "mixamorig:Head", "mixamorig:LeftFoot", "mixamorig:RightFoot" }, Phases = { "by itself", "as the jaws shut", "hanging", "let go" };
            readonly Transform[] parts = new Transform[4];
            readonly Vector3[] at = new Vector3[5], went = new Vector3[5];
            readonly float[,] fast = new float[4, 5], jump = new float[4, 5];
            readonly string[,] when = new string[4, 5];
            double lookedAt = double.NaN;
            int run, held;               // frames in a row it was seen before this one; the claw on it, this one counted

            public PawnEye(GameObject go)
            {
                foreach (var t in go.GetComponentsInChildren<Transform>(true))
                    for (int i = 0; i < 4; i++) if (parts[i] == null && t.name == Names[i]) parts[i] = t;
            }

            // put somewhere else: nothing is read over it
            public void Moved() => run = -3;

            // a new catch: its own numbers
            public void Clear()
            {
                for (int i = 0; i < 5; i++)
                    for (int p = Shut; p <= After; p++) { fast[p, i] = jump[p, i] = 0f; when[p, i] = null; }
            }

            public void Look(BeachCrab by, CrabGrip.Hold course, bool gone)
            {
                double now = Time.timeAsDouble;
                float dt = (float)(now - lookedAt);
                if (dt < 1e-4f) return;
                lookedAt = now;
                bool follows = dt < .025f, holds = by != null && (by.Does == BeachCrab.Act.Lift || by.Does == BeachCrab.Act.Shake);
                run = follows ? run + 1 : Mathf.Min(run, 0);
                held = !holds ? 0 : follows ? held + 1 : 1;
                double since = course != null ? by.Clock - course.CaughtAt : 0.0;
                int phase = course == null ? Free : gone ? After : since < ShutT ? Shut : Hangs;
                for (int i = 0; i < 5; i++)
                {
                    if (i < 4 && parts[i] == null) continue;
                    Vector3 p = i < 4 ? parts[i].position : holds ? by.GripAt(by.Clock) : at[4];
                    Vector3 v = follows ? (p - at[i]) / dt : Vector3.zero;
                    int seen = i < 4 ? run : Mathf.Min(run, held - 1);
                    if (follows && seen > 0) fast[phase, i] = Mathf.Max(fast[phase, i], v.magnitude);
                    float at_once = (v - went[i]).magnitude;
                    if (follows && seen > 1 && at_once > jump[phase, i])
                    {
                        jump[phase, i] = at_once;
                        when[phase, i] = F(since) + " s";
                    }
                    at[i] = p;
                    went[i] = v;
                }
            }

            // the most a part of it changed its speed at once in a phase (m/s)
            public float Jump(int phase, out string part)
            {
                int most = 0;
                for (int i = 1; i < 4; i++) if (jump[phase, i] > jump[phase, most]) most = i;
                part = Names[most].Substring(10) + " " + F(jump[phase, most]) + " m/s at " + when[phase, most];
                return jump[phase, most];
            }

            public string Text()
            {
                string One(int phase, int i) => (i < 4 ? Names[i].Substring(10) : "the claw") + " " + F(fast[phase, i]) + " / " + F(jump[phase, i]) + (when[phase, i] != null ? " (" + when[phase, i] + ")" : "");
                string All(int phase) => Phases[phase] + ": " + string.Join(", ", Array.ConvertAll(new[] { 0, 1, 2, 3, 4 }, i => One(phase, i)));
                return "as drawn (m/s at most / changed at once from frame to frame, s after the shut): " + All(Shut) + "; " + All(Hangs) + "; " + All(After);
            }
        }

        // ------------------------------------------------------------------ one catch of a real pawn

        static readonly List<CrabCatch> crabCatches = new List<CrabCatch>();

        // From the shut until it has stood on the sand StoodT: its hips and its neck against where the claw has them (its
        // bodies as the physics' last step left them, the claw at the crab's clock then), the same as drawn, how often it went
        // up and down, how it leans, whether it digs into the crab or its feet into the sand; where it is set down and how it
        // stands after.
        sealed class CrabCatch
        {
            public readonly string Who;
            public readonly BeachCrab By;
            public readonly CrabGrip.Hold Course;
            readonly GameObject go;
            readonly ILaunchable one;
            readonly ICharacterDriver driver;
            readonly Transform hipsT, chestT, headT;
            readonly Rigidbody hips;
            readonly Collider[] parts, shell;
            readonly float ground;
            readonly CrabStrokes went = new CrabStrokes(), meant = new CrabStrokes();
            readonly CrabStepped steps;          // the strokes are counted by the physics' steps: a slow run draws too few frames (12-25)

            public int Frames;
            public float Follow, FollowIn, Across, Along, DrawnAcross, DrawnAlong, Lean, Dig, Sole = float.MaxValue;
            public string FollowWhen = "", AcrossWhen = "", AlongWhen = "", DrawnWhen = "", LeanWhen = "", DigBy = "", SoleWhen = "";
            public double LetAt = double.NaN;    // on its crab's clock, as seen
            public Vector3 SetAt;                // its hips then, the cage's frame
            readonly PawnEye eye;                // as drawn
            public float SetSole, SetSpeed, AfterSpeed, AfterLean, AfterMoved, StandHips, StandLean, StandSpeed;
            public string Near = "";             // what it stands against
            public bool Wet, Over;

            public bool Is(ICharacterDriver d) => ReferenceEquals(d, driver);

            public CrabCatch(string who, BeachCrab by, ILaunchable whom, ICharacterDriver itsDriver, GameObject its, float beach, PawnEye itsEye)
            {
                eye = itsEye;
                eye.Clear();
                Who = who;
                By = by;
                Course = by.Catch;
                one = whom;
                driver = itsDriver;
                go = its;
                ground = beach;
                hipsT = itsDriver.FollowTarget;
                hips = hipsT.GetComponent<Rigidbody>();
                chestT = hipsT.parent != null ? hipsT.parent.Find("Chest") : null;
                headT = hipsT.parent != null ? hipsT.parent.Find("Head") : null;
                parts = its.GetComponentsInChildren<Collider>();
                shell = by.GetComponentsInChildren<Collider>();
                steps = its.AddComponent<CrabStepped>();
                steps.Did = Step;
            }

            // before each step: its bodies as the last one left them, which is where the claw should have them now
            void Step()
            {
                if (hips == null || !double.IsNaN(LetAt)) return;
                if (ReferenceEquals(By.Held, one))
                {
                    went.See(hips.position.y);
                    meant.See(By.HangAt(By.Clock).y);
                    return;
                }
                // let go: how it was set down, now and not at the next frame (a tenth of a second on, in a slow run, it was
                // already finding its balance and read as dropped, 12-25)
                LetAt = By.Clock;
                went.End();
                meant.End();
                Object.Destroy(steps);
                SetAt = zoo.InverseTransformPoint(hips.position);
                SetSole = Soles();
                SetSpeed = hips.linearVelocity.magnitude;
            }

            public void Look(double stepped)
            {
                if (Over || go == null || hips == null) return;
                eye.Look(By, Course, !double.IsNaN(LetAt) || !ReferenceEquals(By.Held, one));
                if (double.IsNaN(LetAt) && ReferenceEquals(By.Held, one)) { Held(By.Clock - stepped); return; }
                if (double.IsNaN(LetAt)) return;     // (its next step writes that down)
                Vector3 v = hips.linearVelocity;
                Vector3 moved = zoo.InverseTransformPoint(hips.position) - SetAt;
                AfterMoved = Mathf.Max(AfterMoved, new Vector2(moved.x, moved.z).magnitude);
                AfterSpeed = Mathf.Max(AfterSpeed, v.magnitude);
                AfterLean = Mathf.Max(AfterLean, Vector3.Angle(hipsT.up, Vector3.up));
                if (By.Clock - LetAt < StoodT) return;
                StandHips = hips.position.y - ground;
                StandLean = Vector3.Angle(hipsT.up, Vector3.up);
                StandSpeed = v.magnitude;
                var near = new List<string>();
                foreach (var c in Physics.OverlapCapsule(new Vector3(hips.position.x, ground + .4f, hips.position.z), new Vector3(hips.position.x, ground + .8f, hips.position.z), .28f, ~0, QueryTriggerInteraction.Ignore))
                    if (!c.transform.IsChildOf(go.transform) && !near.Contains(c.name)) near.Add(c.name);
                Near = string.Join(", ", near);
                Over = true;
                Log("      " + Who + ": " + Text());
                Log("      " + Who + " " + eye.Text());
            }

            void Held(double c)
            {
                Frames++;
                bool on = c >= Course.CaughtAt + CrabGrip.AlignT;
                Vector3 want = By.HangAt(c);
                string when = F(c - Course.CaughtAt) + " s after the shut, the claw at " + F((By.GripAt(c + .005) - By.GripAt(c - .005)).magnitude / .01f) + " m/s";
                float off = (hips.position - want).magnitude;
                if (!on) FollowIn = Mathf.Max(FollowIn, off);
                else if (off > Follow) { Follow = off; FollowWhen = when; }
                Vector3 neck = CrabGrip.Neck(one, out Vector3 up);
                Apart(By.GripAt(c) - neck, up, out float across, out float along);
                if (on && across > Across) { Across = across; AcrossWhen = when; }
                if (on && along > Along) { Along = along; AlongWhen = when; }
                if (on && chestT != null && headT != null)
                {
                    Vector3 line = (headT.position - chestT.position).normalized;
                    Apart(By.GripAt(By.Clock) - (headT.position - line * CrabGrip.NeckUnderHead), line, out across, out along);
                    if (across > DrawnAcross) { DrawnAcross = across; DrawnWhen = when; }
                    DrawnAlong = Mathf.Max(DrawnAlong, along);
                }
                float lean = Vector3.Angle(hipsT.up, Vector3.up);
                if (lean > Lean) { Lean = lean; LeanWhen = when; }
                float sole = Soles();
                if (sole < Sole) { Sole = sole; SoleWhen = when; }
                foreach (var a in parts)
                {
                    if (a == null || !a.enabled || a.isTrigger) continue;
                    foreach (var b in shell)
                        if (b != null && b.enabled && !b.isTrigger
                            && Physics.ComputePenetration(a, a.transform.position, a.transform.rotation, b, b.transform.position, b.transform.rotation, out _, out float depth) && depth > Dig)
                        {
                            Dig = depth;
                            DigBy = a.name + " in " + b.name;
                        }
                }
            }

            static void Apart(Vector3 d, Vector3 up, out float across, out float along)
            {
                float a = Vector3.Dot(d, up);
                along = Mathf.Abs(a);
                across = (d - up * a).magnitude;
            }

            // the lowest of its bodies over the sand (m)
            float Soles()
            {
                float low = float.MaxValue;
                foreach (var p in parts) if (p != null && p.enabled && !p.isTrigger) low = Mathf.Min(low, p.bounds.min.y);
                return low - ground;
            }

            float SetR => T.Radius(SetAt);

            public List<string> Faults()
            {
                var f = new List<string>();
                if (LetAt < Course.LetAt - .001) f.Add("gone from the claw before it was let go");
                if (Follow > RealFollowMost) f.Add("its hips off the claw");
                if (Across > CrabGrip.GripR || Along > CrabGrip.NeckHalf) f.Add("its neck out of the jaws");
                if (went.Falls.Count != Course.Strokes + 1) f.Add("not shaken as often as the claw goes");
                if (Lean > RealLeanMost) f.Add("bent over");
                if (Dig > RealDigMost) f.Add("in the crab");
                if (SetSole > SetHighMost || SetSpeed > SetSpeedMost) f.Add("dropped, not set down");
                if (SetR < T.TierR0 + .2f || SetR > T.TierR1 - .2f || Mathf.Abs(SetAt.y - T.L2) > .4f) f.Add("not on the beach");
                if (Wet) f.Add("in the pond");
                if (StandHips < StandLow || StandHips > StandHigh || StandLean > StandLeanMost || StandSpeed > StandSpeedMost) f.Add("not standing a second later");
                if (Near.Length > 0) f.Add("against " + Near);
                for (int p = PawnEye.Shut; p <= PawnEye.After; p++)
                    if (eye.Jump(p, out string part) > PawnJumpMost[p]) f.Add("jumps as drawn: its " + part);
                return f;
            }

            public string Text()
            {
                var faults = Faults();
                return (faults.Count > 0 ? "[" + string.Join("; ", faults) + "] " : "") + "crab " + By.Index + " " + Course.Clip + " at clock " + F(Course.CaughtAt) + " s: shaken " + Course.Strokes + " times, let go " + F(LetAt - Course.CaughtAt) + " s after the shut ("
                    + F(Course.LetAt - Course.CaughtAt) + " meant), " + Frames + " frames; went down " + went.Text() + ", the claw's course " + meant.Text() + "; its hips at most " + F(Follow) + " m from where the claw hangs them (" + FollowWhen + "), " + F(FollowIn)
                    + " m while brought on; the grip point at most " + F(Across) + " m from its neck across its body (" + AcrossWhen + "), " + F(Along) + " m along it (" + AlongWhen + "); as drawn " + F(DrawnAcross) + " (" + DrawnWhen + ") and " + F(DrawnAlong)
                    + " m; leaning at most " + F(Lean) + " deg (" + LeanWhen + "), " + F(Dig) + " m in the crab" + (DigBy.Length > 0 ? " (" + DigBy + ")" : "") + ", its soles at the lowest " + F(Sole) + " m over the sand (" + SoleWhen + "); set down at " + SetAt.ToString("0.00")
                    + " (" + F(SetR) + " m from the cage's middle), its soles " + F(SetSole) + " m over the sand, at " + F(SetSpeed) + " m/s; in the second after at most " + F(AfterSpeed) + " m/s, " + F(AfterMoved) + " m along, leaning " + F(AfterLean)
                    + " deg; then its hips " + F(StandHips) + " m up, leaning " + F(StandLean) + " deg, " + F(StandSpeed) + " m/s" + (Near.Length > 0 ? ", against " + Near : "") + (Wet ? ", WET" : "");
            }
        }

        // any of the real pawns in the pond (nobody comes there from a crab any more)
        static void CrabDips(ICharacterDriver driver, WaterZone zone, Collider first)
        {
            if (driver == null || zone == null || !zone.name.StartsWith("RM pond", StringComparison.Ordinal)) return;
            foreach (var c in crabCatches) if (c.Is(driver)) c.Wet = true;
        }

        static CrabCatch CrabCaught(string who, BeachCrab by, ILaunchable one, ICharacterDriver driver, GameObject go, float beach, PawnEye eye)
        {
            var c = new CrabCatch(who, by, one, driver, go, beach, eye);
            crabCatches.Add(c);
            return c;
        }

        // ------------------------------------------------------------------ the standing real pawn

        // 12-22 2nd (the coordinator: the user looks at the real pawn): a RagdollPawn (Assets/Prefabs/RagdollPawn.prefab, the
        // elephant check's way: no physics profile, the scene's 50 Hz) 1.2 m before the file 4.5 m out from the stand-in,
        // where crab 2's claws pass as crab 1's pass the stand-in. Its shape round the grip point's heights; each catch
        // followed (CrabCatch); a second after it is set down it is put back home for the next.
        const string CrabRealPath = "Assets/Prefabs/RagdollPawn.prefab";
        static GameObject crabReal;
        static ICharacterDriver crabRealDriver;
        static ILaunchable crabRealOne;
        static Transform crabRealHead;
        static Vector3 crabRealHome;            // its feet, the zoo's frame
        static Quaternion crabRealFacing = Quaternion.identity;
        static CrabCatch crabRealCatch;         // the one it is in now
        static PawnEye crabRealEye;
        static bool crabRealProfiled;
        static float gripStandFollow, crabRealShutGirth = float.NaN;
        static readonly CrabStrokes gripStandWent = new CrabStrokes();
        static readonly List<string> gripStandNotes = new List<string>();
        static readonly List<string> crabRealNotes = new List<string>();

        static void CrabRealPlace(Transform frame, Vector3 feet, Quaternion facing)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(CrabRealPath);
            if (prefab == null) { Log("      no real pawn for the crab: nothing at " + CrabRealPath); return; }
            crabRealHome = feet;
            crabRealFacing = facing;
            crabReal = Object.Instantiate(prefab, frame.TransformPoint(feet), frame.rotation * facing);
            crabReal.name = "R1121 real pawn before the crab file";
            crabRealEye = new PawnEye(crabReal);
            crabRealDriver = crabReal.GetComponentInChildren<ICharacterDriver>();
            crabRealOne = crabRealDriver as ILaunchable;
            if (crabRealOne == null) crabRealOne = crabReal.GetComponentInChildren<ILaunchable>();
            if (crabRealDriver is ITeamAssignable member) member.AssignTeam(0);
            crabRealDriver?.SetCommand(default);
            // (its head's body. 12-25: this was P_Head, the pose it is asked for, which stays where it stood as the claw lifts it: in
            // a slow frame the line from its lifted hips to there passed up to 0.45 m beside it)
            Transform hipsAt = crabRealDriver?.FollowTarget;
            crabRealHead = hipsAt != null && hipsAt.parent != null ? hipsAt.parent.Find("Head") : null;
            Log("      a real pawn (" + CrabRealPath + ") stands 1.2 m before the crab file, 4.5 m out from the stand-in" + (crabRealDriver == null ? " - no ICharacterDriver on it" : ""));
        }

        static void CrabRealGone()
        {
            if (crabReal != null) Object.Destroy(crabReal);
            crabReal = null;
            crabRealDriver = null;
            crabRealOne = null;
            crabRealHead = null;
            crabRealCatch = null;
            crabRealProfiled = false;
            gripStandFollow = 0f;
            crabRealShutGirth = float.NaN;
            crabRealNotes.Clear();
            gripStandNotes.Clear();
        }

        // The body's line at a height (world): from its hips up toward its head body, level there.
        static Vector3 CrabRealAxis(float y)
        {
            Vector3 hips = crabRealDriver.FollowTarget.position;
            if (crabRealHead == null || Mathf.Abs(crabRealHead.position.y - hips.y) < .05f) return new Vector3(hips.x, y, hips.z);
            Vector3 p = Vector3.LerpUnclamped(hips, crabRealHead.position, (y - hips.y) / (crabRealHead.position.y - hips.y));
            p.y = y;
            return p;
        }

        // Its skin as drawn (every part it draws, skinned ones baked; world): the most it reaches out level from its body's
        // line within 2 cm of each height, and which part reaches that far.
        static float[] CrabRealGirth(float[] heights, string[] by)
        {
            var girth = new float[heights.Length];
            var axis = new Vector3[heights.Length];
            for (int k = 0; k < heights.Length; k++) axis[k] = CrabRealAxis(heights[k]);
            foreach (var r in crabReal.GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled) continue;
                Vector3[] vs = null;
                Matrix4x4 at = r.transform.localToWorldMatrix;
                if (r is SkinnedMeshRenderer skin)
                {
                    if (skin.sharedMesh == null) continue;
                    var baked = new Mesh();
                    skin.BakeMesh(baked, true);
                    vs = baked.vertices;
                    Object.Destroy(baked);
                    if (vs.Length == 0) continue;
                    // BakeMesh's space (with or without the renderer's scale) differs between Unity versions: the frame
                    // whose box matches the drawn one (the giraffe floor check's way)
                    var noScale = Matrix4x4.TRS(skin.transform.position, skin.transform.rotation, Vector3.one);
                    float bestOff = float.PositiveInfinity;
                    foreach (var cand in new[] { noScale, skin.transform.localToWorldMatrix })
                    {
                        var box = new Bounds(cand.MultiplyPoint3x4(vs[0]), Vector3.zero);
                        for (int i = 1; i < vs.Length; i += 7) box.Encapsulate(cand.MultiplyPoint3x4(vs[i]));
                        float off = (box.center - skin.bounds.center).magnitude + (box.size - skin.bounds.size).magnitude;
                        if (off < bestOff) { bestOff = off; at = cand; }
                    }
                }
                else if (r is MeshRenderer)
                {
                    var mf = r.GetComponent<MeshFilter>();
                    if (mf == null || mf.sharedMesh == null || !mf.sharedMesh.isReadable) continue;
                    vs = mf.sharedMesh.vertices;
                }
                if (vs == null) continue;
                foreach (var v in vs)
                {
                    Vector3 w = at.MultiplyPoint3x4(v);
                    for (int k = 0; k < heights.Length; k++)
                        if (Mathf.Abs(w.y - heights[k]) <= .02f)
                        {
                            float d = new Vector2(w.x - axis[k].x, w.z - axis[k].z).magnitude;
                            if (d > girth[k]) { girth[k] = d; if (by != null) by[k] = r.name; }
                        }
                }
            }
            return girth;
        }

        // Each frame: the real pawn against the crab holding it.
        static void CrabRealSample(BeachCrab[] crabs, double stepped)
        {
            if (crabReal == null || crabRealDriver == null || crabRealDriver.FollowTarget == null) return;
            double inPlay = Time.timeAsDouble - placedAt;
            Transform hipsT = crabRealDriver.FollowTarget;
            float ground = zoo.TransformPoint(crabRealHome).y;
            if (!crabRealProfiled && inPlay >= .5 && crabCatches.Count == 0 && crabRealCatch == null)
            {
                crabRealProfiled = true;
                // over its feet (LaunchFrom), every 4 cm
                float feetY = crabRealOne.LaunchFrom.y;
                var hs = new float[24];
                for (int i = 0; i < hs.Length; i++) hs[i] = .06f + .04f * i;
                var world = new float[hs.Length];
                for (int i = 0; i < hs.Length; i++) world[i] = feetY + hs[i];
                var who = new string[hs.Length];
                float[] girth = CrabRealGirth(world, who);
                var parts = new List<string>();
                for (int i = 0; i < hs.Length; i++) parts.Add(F(hs[i]) + " " + F(girth[i]) + (who[i] != null && (i == 0 || who[i] != who[i - 1]) ? " (" + who[i] + ")" : ""));
                float top = float.NegativeInfinity;
                foreach (var r in crabReal.GetComponentsInChildren<Renderer>()) if (r.enabled) top = Mathf.Max(top, r.bounds.max.y);
                crabRealNotes.Add("standing: its hips " + F(hipsT.position.y - ground) + " m over the beach, its feet (LaunchFrom) " + F(crabRealOne.LaunchFrom.y - ground)
                    + " m, its top " + F(top - ground) + " m; its girth (m out from its body's line) at heights over its feet: " + string.Join(", ", parts));
                Log("      the real pawn " + crabRealNotes[crabRealNotes.Count - 1]);
            }
            if (crabRealCatch == null)
            {
                var by = Array.Find(crabs, x => ReferenceEquals(x.Held, crabRealOne));
                if (by == null) { crabRealEye.Look(null, null, false); return; }
                double since = by.Clock - by.Catch.CaughtAt;
                string shut = "crab " + by.Index + " shut at clock " + F(by.Catch.CaughtAt) + " s: " + F(by.LastGripOff) + " m from its middle (its hips' line), " + F(by.LastGripAbove) + " m over its feet (LaunchFrom)";
                if (since <= .05)
                {
                    // the shape there, while it still stands (seen within 0.05 s of the shut)
                    Vector3 g = by.GripAt(by.Clock), feet = crabRealOne.LaunchFrom;
                    g.y = feet.y + by.LastGripAbove;     // (that height on it, wherever it has been lifted since)
                    Vector3 axis = CrabRealAxis(g.y);
                    float girth = CrabRealGirth(new[] { g.y }, null)[0];
                    crabRealShutGirth = float.IsNaN(crabRealShutGirth) ? girth : Mathf.Max(crabRealShutGirth, girth);
                    shut += ", " + F(g.y - ground) + " m over the beach (its feet " + F(ground - feet.y) + " m under it); the grip point " + F(new Vector2(g.x - axis.x, g.z - axis.z).magnitude)
                        + " m from its body's line there, its girth there " + F(girth) + " m (the shut fingers' round 0.155 m), leaning " + F(Vector3.Angle(hipsT.up, Vector3.up)) + " deg, seen " + F(since) + " s after it";
                }
                else shut += " (seen " + F(since) + " s after it: its shape there not measured)";
                crabRealNotes.Add(shut);
                Log("      the real pawn: " + shut);
                crabRealCatch = CrabCaught("the real pawn", by, crabRealOne, crabRealDriver, crabReal, ground, crabRealEye);
            }
            crabRealCatch.Look(stepped);
            if (!crabRealCatch.Over) return;
            // back home for the next, its strip's last pictures taken first (it is spared for 2 s)
            var strip = gripStrips.Find(s => s.Prefix == "rm_play_crab_real");
            if (strip != null && strip.Stage == 1 && crabRealCatch.By.Clock - crabRealCatch.LetAt < 1.85) return;
            crabRealDriver.Teleport(zoo.TransformPoint(crabRealHome), zoo.rotation * crabRealFacing);
            crabRealDriver.SetCommand(default);
            crabRealEye.Moved();
            crabRealCatch = null;
        }

        // the real pawn now, for the strip's lines: its hips in the crab's frame, its lean, and how far from where the claw
        // hangs them (while held)
        static string CrabRealNow(BeachCrab crab)
        {
            if (crabRealDriver == null || crabRealDriver.FollowTarget == null) return "";
            Transform hipsT = crabRealDriver.FollowTarget;
            var hipsBody = hipsT.GetComponent<Rigidbody>();
            Vector3 hipsAt = hipsBody != null ? hipsBody.position : hipsT.position;
            double stepped = Time.timeAsDouble - Time.fixedTimeAsDouble - Time.fixedDeltaTime;
            Vector3 hips = Quaternion.Inverse(crab.transform.rotation) * (hipsAt - crab.At(crab.Clock - stepped));
            string s = "its hips " + hips.ToString("0.00") + ", leaning " + F(Vector3.Angle(hipsT.up, Vector3.up)) + " deg";
            if (ReferenceEquals(crab.Held, crabRealOne)) s += ", " + F((hipsAt - crab.HangAt(crab.Clock - stepped)).magnitude) + " m from where the claw hangs them";
            return s;
        }

        // ------------------------------------------------------------------ real pawns running at the file

        // 12-22 3rd (the coordinator: most players run past): real pawns (the same prefab, put down and taken away here)
        // that run at the file straight across crab 3's reach from the giraffes' side (-x in the file's frame, a run: 2.5
        // m/s), on its right claw's lane (RunLane inward of its middle as the jaws should close): "jump" jumps 0.15 s into
        // crab 3's strike at it, "dodge" turns back 0.2 s into it (both misses), "run" runs on (the catch, followed until it
        // has stood on the sand a second); the strips' pictures of each. While they run on, their neck against their feet's
        // line (LaunchFrom: the line under their hips): how far ahead of it, how high.
        sealed class CrabRunner
        {
            public string Mode;
            public double Shut, Start, StruckAt = double.NaN, ShutAt = double.NaN, EndAt = double.NaN;
            public float Lane, Beach;
            public Vector3 Way;
            public GameObject Go;
            public ICharacterDriver Driver;
            public ILaunchable One;
            public Rigidbody Hips, Head;
            public GripStrip Strip;
            public PawnEye Eye;
            public CrabCatch Catch;
            public bool Jumped, Caught, Shifted, Done, Stood;
        }
        static readonly List<CrabRunner> crabRunners = new List<CrabRunner>();
        static readonly List<string> crabRunNotes = new List<string>();
        static int crabRunSamples;
        static float crabRunAheadSum, crabRunAheadMost, crabRunOutMost, crabRunFeetLow, crabRunFeetHigh, crabRunFeetSum, crabRunBeachLow, crabRunBeachHigh, crabRunBeachSum, crabRunLeanMost, crabRunSpeedSum;
        static string crabRunStanding = "";
        const float RunLane = -.55f, RunFrom = 3.2f, RunPast = -1.2f, RunLead = 1.15f;
        // 12-22 3rd (the coordinator): a run with RM_CRAB_HZ=120 steps the physics at the game's rate (PhysicsProfile in the
        // course scenes: 120 Hz, 24 solver iterations) instead of the scene's 50 Hz, for the crab's numbers; put back at the end.
        static float crabHzStep = -1f;
        static int crabHzIterations, crabHzVelocityIterations;

        static void CrabPhysicsRate()
        {
            CrabPhysicsBack();
            if (!int.TryParse(Environment.GetEnvironmentVariable("RM_CRAB_HZ"), out int hz) || hz <= 0) return;
            crabHzStep = Time.fixedDeltaTime;
            crabHzIterations = Physics.defaultSolverIterations;
            crabHzVelocityIterations = Physics.defaultSolverVelocityIterations;
            Time.fixedDeltaTime = 1f / hz;
            Physics.defaultSolverIterations = 24;
            Physics.defaultSolverVelocityIterations = 6;
            Log("      the physics at " + hz + " Hz for this run (RM_CRAB_HZ, 24 solver iterations; the scene's " + F(1f / crabHzStep) + " Hz put back at the end)");
        }

        static void CrabPhysicsBack()
        {
            if (crabHzStep <= 0f) return;
            Time.fixedDeltaTime = crabHzStep;
            Physics.defaultSolverIterations = crabHzIterations;
            Physics.defaultSolverVelocityIterations = crabHzVelocityIterations;
            crabHzStep = -1f;
        }

        static void CrabRunPlan()
        {
            CrabRunGone();
            var three = Array.Find(placed.GetComponentsInChildren<BeachCrab>(), x => x.Index == 3);
            if (three == null) { crabRunNotes.Add("no crab 3"); return; }
            double now = three.Clock;
            void Plan(string mode, double shut)
            {
                float middle = T.CrabMiddleR(3) + T.CrabShift(shut);
                var r = new CrabRunner { Mode = mode, Shut = shut, Start = shut - RunLead, Lane = middle + RunLane };
                r.Strip = new GripStrip { Prefix = "rm_play_crab_" + mode, Who = "the pawn running at the file (" + mode + ")", One = () => r.One, Extra = b => CrabRunNow(r, b), From = r.Start - .5 };
                crabRunners.Add(r);
                Log("      a real pawn to run at crab 3 (" + mode + "): its lane r " + F(r.Lane) + ", off at clock " + F(r.Start) + " s for the jaws to close about " + F(shut) + " s (crab 3's middle then at r " + F(middle) + ")");
            }
            // (12-22, 5th pass) each to itself whatever the clock at the start; 12-22 night: a catch keeps crab 3 for 5 s now.
            // The jaws close while its right claw's lane is clear of the outer rock pile (the run's as it sets out, to be shaken
            // as it walks), a miss over before the next, a catch's pawn set down, stood and gone; of all such orders the one
            // over first.
            const double AfterMiss = CrabGrip.StrikeT + CrabGrip.MissT + CrabGrip.RestT + .15, AfterCatch = 5.6, First = 2.0;
            const double RunTo = CrabGrip.LiftT + CrabGrip.ShakeT * (1f + CrabGrip.RateMost) + StoodT;
            double best = double.MaxValue, run = double.NaN, jump = double.NaN, dodge = double.NaN;
            bool Clear(double shut) { double p = T.Mod(shut, T.CrabCycle); return p <= 2.8 || p >= 7.2; }
            for (double r = now + First; r <= now + Watch - RunTo - .4; r += .1)
            {
                if (T.Mod(r, T.CrabCycle) > 2.8) continue;
                for (double j = now + First; j <= now + Watch - 2.8; j += .1)
                {
                    if (!Clear(j) || (j > r ? j < r + AfterCatch : j > r - AfterMiss)) continue;
                    for (double d = now + First; d <= now + Watch - 2.8; d += .1)
                    {
                        if (!Clear(d) || Math.Abs(d - j) < AfterMiss || (d > r ? d < r + AfterCatch : d > r - AfterMiss)) continue;
                        double end = Math.Max(r + RunTo, Math.Max(j, d) + 1.6);
                        if (end >= best) continue;
                        best = end;
                        run = r;
                        jump = j;
                        dodge = d;
                    }
                }
            }
            if (double.IsNaN(run)) { crabRunNotes.Add("no room for three runs from clock " + F(now) + " s"); return; }
            Plan("jump", jump);
            Plan("dodge", dodge);
            Plan("run", run);
        }

        static void CrabRunGone()
        {
            foreach (var r in crabRunners)
            {
                r.Strip?.Drop();
                if (r.Go != null) Object.Destroy(r.Go);
            }
            crabRunners.Clear();
            crabRunNotes.Clear();
            crabRunSamples = 0;
            crabRunAheadSum = crabRunAheadMost = crabRunOutMost = crabRunFeetSum = crabRunBeachSum = crabRunLeanMost = crabRunSpeedSum = 0f;
            crabRunFeetLow = crabRunBeachLow = float.MaxValue;
            crabRunFeetHigh = crabRunBeachHigh = float.MinValue;
            crabRunStanding = "";
        }

        // One of them out there now, or within `soon` s.
        static bool CrabRunSoon(double soon)
        {
            var three = Array.Find(placed.GetComponentsInChildren<BeachCrab>(), x => x.Index == 3);
            return three != null && crabRunners.Exists(r => !r.Done && (r.Go != null || r.Start - .8 - three.Clock < soon));
        }

        static void CrabRunPut(CrabRunner r, Quaternion fileTurn)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(CrabRealPath);
            if (prefab == null) { crabRunNotes.Add(r.Mode + ": no real pawn at " + CrabRealPath); return; }
            Vector3 feet = T.P(T.CrabB, r.Lane, T.L2) + fileTurn * V(RunFrom, 0f, 0f);
            r.Way = zoo.TransformDirection(fileTurn * Vector3.left);
            r.Way.y = 0f;
            r.Way.Normalize();
            r.Beach = zoo.TransformPoint(feet).y;
            r.Go = Object.Instantiate(prefab, zoo.TransformPoint(feet), Quaternion.LookRotation(r.Way));
            r.Go.name = "R1121 real pawn running at the crab file (" + r.Mode + ")";
            r.Driver = r.Go.GetComponentInChildren<ICharacterDriver>();
            r.One = r.Driver as ILaunchable;
            if (r.One == null) r.One = r.Go.GetComponentInChildren<ILaunchable>();
            if (r.Driver == null || r.One == null || r.Driver.FollowTarget == null)
            {
                crabRunNotes.Add(r.Mode + ": no driver on the real pawn");
                Object.Destroy(r.Go);
                r.Go = null;
                return;
            }
            if (r.Driver is ITeamAssignable member) member.AssignTeam(0);
            r.Driver.SetCommand(default);
            r.Eye = new PawnEye(r.Go);
            Transform hips = r.Driver.FollowTarget, head = hips.parent != null ? hips.parent.Find("Head") : null;
            r.Hips = hips.GetComponent<Rigidbody>();
            r.Head = head != null ? head.GetComponent<Rigidbody>() : null;
        }

        // Each frame: the running pawns put down, sent off, their neck while they run, the shut on them, their pictures.
        static void CrabRunSample(BeachCrab[] crabs, bool drawn, double stepped)
        {
            if (crabRunners.Count == 0 || zoo == null) return;
            double inPlay = Time.timeAsDouble - placedAt;
            var fileTurn = Quaternion.Euler(0f, T.CrabB, 0f);
            var three = Array.Find(crabs, x => x.Index == 3);
            double now = three != null ? three.Clock : ObstacleClock.Now;
            foreach (var r in crabRunners)
            {
                if (r.Done) continue;
                if (r.Go == null)
                {
                    if (!double.IsNaN(r.EndAt)) { r.Done = true; continue; }
                    if (now < r.Start - .8) continue;
                    if (inPlay > WatchFor - 1.5) { r.Done = true; crabRunNotes.Add(r.Mode + ": not run (too late)"); continue; }
                    CrabRunPut(r, fileTurn);
                    if (r.Go == null) { r.Done = true; continue; }
                }
                BeachCrab by = null;
                foreach (var bc in crabs) if (bc.Does != BeachCrab.Act.Walk && ReferenceEquals(bc.Aimed, r.One)) { by = bc; break; }
                if (by != null && by.Does == BeachCrab.Act.Strike && double.IsNaN(r.StruckAt)) r.StruckAt = by.DoesAt;
                bool held = by != null && ReferenceEquals(by.Held, r.One);
                if (by != null && double.IsNaN(r.ShutAt) && (by.Does == BeachCrab.Act.Lift || by.Does == BeachCrab.Act.Miss))
                {
                    r.ShutAt = by.DoesAt;
                    r.Caught = held;
                    CrabRunShut(r, by, stepped);
                    if (held) r.Catch = CrabCaught("the pawn running at the file (" + r.Mode + ")", by, r.One, r.Driver, r.Go, r.Beach, r.Eye);
                }
                if (r.Catch != null) r.Catch.Look(stepped);
                else r.Eye.Look(null, null, false);
                // its command: stands until it is off, runs on its lane, stops past the file; the dodge turns back; set down, it stands
                Vector3 feet = r.One.LaunchFrom;
                float x = (Quaternion.Inverse(fileTurn) * (zoo.InverseTransformPoint(feet) - T.P(T.CrabB, r.Lane, T.L2))).x;
                double since = now - r.StruckAt;
                Vector3 move = Vector3.zero;
                bool jump = false;
                if (r.Catch == null && now >= r.Start)
                {
                    move = r.Way;
                    if (r.Mode == "dodge" && since >= .2) move = x < 3f ? -r.Way : Vector3.zero;   // (12-25: out of reach, or the next strike has it)
                    if (r.Mode == "jump" && since >= .15 && !r.Jumped) { jump = true; r.Jumped = true; }
                    if (x < RunPast) move = Vector3.zero;
                    // (12-25 night: the jump too, once the jaws shut on nothing. It stood on within reach, crab 3 struck again a second
                    // later, and still held it when the next pawn came: 'run: no strike at it')
                    if (r.Mode == "jump" && !r.Caught && now >= r.ShutAt + .15) move = x < 3f ? -r.Way : Vector3.zero;
                }
                if (!held) r.Driver.SetCommand(new CharacterCommand { Move = move, Jump = jump });
                // its neck from its feet's line: standing just before it is off, and while it runs on before a strike at it
                Vector3 v = r.Hips != null ? r.Hips.linearVelocity : Vector3.zero;
                v.y = 0f;
                // (running on until the jaws close: the run's and the jump's before it jumps; the dodge's until it turns)
                if (!held && double.IsNaN(r.ShutAt) && !r.Jumped && !(r.Mode == "dodge" && since >= .2) && r.Hips != null)
                {
                    Vector3 neck = CrabGrip.Neck(r.One, out Vector3 up), d = neck - feet;
                    float ahead = Vector3.Dot(new Vector3(d.x, 0f, d.z), r.Way), off = new Vector2(d.x, d.z).magnitude, lean = Vector3.Angle(up, Vector3.up);
                    if (!r.Stood && now < r.Start && now >= r.Start - .15 && crabRunStanding.Length == 0)
                    {
                        r.Stood = true;
                        crabRunStanding = "standing: its neck " + F(d.y) + " m over its feet, " + F(neck.y - r.Beach) + " m over the beach, " + F(off) + " m off its feet's line, its body leaning " + F(lean) + " deg";
                    }
                    if (now >= r.Start && v.magnitude >= 2f)
                    {
                        crabRunSamples++;
                        crabRunSpeedSum += v.magnitude;
                        crabRunAheadSum += ahead;
                        crabRunAheadMost = Mathf.Max(crabRunAheadMost, ahead);
                        crabRunOutMost = Mathf.Max(crabRunOutMost, off);
                        crabRunFeetLow = Mathf.Min(crabRunFeetLow, d.y);
                        crabRunFeetHigh = Mathf.Max(crabRunFeetHigh, d.y);
                        crabRunFeetSum += d.y;
                        crabRunBeachLow = Mathf.Min(crabRunBeachLow, neck.y - r.Beach);
                        crabRunBeachHigh = Mathf.Max(crabRunBeachHigh, neck.y - r.Beach);
                        crabRunBeachSum += neck.y - r.Beach;
                        crabRunLeanMost = Mathf.Max(crabRunLeanMost, lean);
                    }
                }
                // its pictures (not while the crabs' gestures are held for the chorus / spar)
                if (drawn && r.Strip != null && !r.Strip.Done)
                {
                    GripStripStep(r.Strip, crabs);
                    if (r.Strip.Stage == 1 && !r.Shifted && r.Strip.Crab != null)
                    {
                        // the camera on where the jaws will close: on by its run's lead
                        r.Shifted = true;
                        float left = Mathf.Max(0f, (float)(r.Strip.At + CrabGrip.StrikeT - r.Strip.Crab.Clock));
                        Vector3 lead = zoo.InverseTransformVector(Vector3.ClampMagnitude(v * left, CrabGrip.LeadMost));
                        if (r.Mode == "dodge") lead *= .5f;
                        r.Strip.Eye += lead;
                        r.Strip.Look += lead;
                        r.Strip.Top += lead;
                    }
                }
                // taken away: once it has stood where it was set down, 1.6 s after a miss, 2.5 s after it should have been struck
                if (double.IsNaN(r.EndAt))
                {
                    if (r.Catch != null) { if (r.Catch.Over) r.EndAt = now; }
                    else if (!double.IsNaN(r.ShutAt)) r.EndAt = r.ShutAt + 1.6;
                    else if (double.IsNaN(r.StruckAt) && now > r.Shut + 2.5) { r.EndAt = now; crabRunNotes.Add(r.Mode + ": no strike at it (passed the file at x " + F(x) + ")"); }
                }
                if (!double.IsNaN(r.EndAt) && now >= r.EndAt && !held && (r.Strip == null || r.Strip.Stage == 0))
                {
                    Object.Destroy(r.Go);
                    r.Go = null;
                    r.Done = true;
                }
            }
        }

        // The shut on a running pawn: where its neck was (its bodies' last step, put back to the shut by their speed) against
        // the grip point; and what the old rule (the line up from its feet, the grip point 0.52 - 0.64 m over them) said.
        static void CrabRunShut(CrabRunner r, BeachCrab by, double stepped)
        {
            float back = (float)(by.Clock - stepped - by.DoesAt);
            Vector3 g = by.GripAt(by.DoesAt), neck = CrabGrip.Neck(r.One, out Vector3 up), feet = r.One.LaunchFrom;
            Vector3 hips = r.Hips != null ? r.Hips.position : r.Driver.FollowTarget.position;
            if (back > 0f && back < .1f)
            {
                Vector3 vNeck = r.Head != null ? r.Head.linearVelocity : Vector3.zero, vHips = r.Hips != null ? r.Hips.linearVelocity : Vector3.zero;
                neck -= vNeck * back;
                feet -= vHips * back;
                hips -= vHips * back;
            }
            Vector3 d = g - neck, lvl = neck - feet;
            float along = Vector3.Dot(d, up), across = (d - up * along).magnitude;
            if (r.Caught) { across = by.LastGripOff; along = by.LastGripAlong; }
            float oldOff = new Vector2(g.x - feet.x, g.z - feet.z).magnitude, oldUp = g.y - feet.y;
            bool oldCaught = oldOff <= CrabGrip.GripR && oldUp >= .52f && oldUp <= .64f;
            string s = r.Mode + ": crab " + by.Index + " " + by.Clip + " shut at clock " + F((float)by.DoesAt) + " s (seen " + F(back) + " s on, put back by their speed): " + (r.Caught ? "caught" : "missed")
                + "; the grip point " + F(across) + " m from its neck across its body, " + F(along) + " m along it, " + F(g.y - r.Beach) + " m over the beach (the arm raised " + F(by.RaiseAt(by.DoesAt)) + " deg); its neck " + F(neck.y - r.Beach) + " m over the beach, "
                + F(Vector3.Dot(new Vector3(lvl.x, 0f, lvl.z), r.Way)) + " m ahead of its feet's line (" + F(new Vector2(lvl.x, lvl.z).magnitude) + " m off it), its body leaning " + F(Vector3.Angle(up, Vector3.up)) + " deg"
                + "; its hips " + F(hips.y - r.Beach) + " m over the beach (standing 0.232), its feet (LaunchFrom) " + F(feet.y - r.Beach) + " m (standing -0.024)"
                + "; the old rule (its feet's line): " + F(oldOff) + " m off, " + F(oldUp) + " m up - " + (oldCaught ? "caught" : "missed") + (oldCaught != r.Caught ? " (differs)" : "")
                + (r.Mode == "jump" ? (r.Jumped ? "; it jumped " + F((float)(by.DoesAt - r.StruckAt - .15)) + " s before" : "; it had not jumped") : "")
                + "; its run " + F((r.Hips != null ? Vector3.ProjectOnPlane(r.Hips.linearVelocity, Vector3.up).magnitude : 0f)) + " m/s";
            crabRunNotes.Add(s);
            Log("      the running pawn " + s);
        }

        // a running pawn now, for its strip's lines: its neck against its feet's line and the grip point
        static string CrabRunNow(CrabRunner r, BeachCrab crab)
        {
            if (r.One == null || r.One is Object o && o == null) return "";
            Vector3 neck = CrabGrip.Neck(r.One, out Vector3 up), feet = r.One.LaunchFrom, lvl = neck - feet;
            string s = "its neck " + F(neck.y - r.Beach) + " m over the beach, " + F(Vector3.Dot(new Vector3(lvl.x, 0f, lvl.z), r.Way)) + " m ahead of its feet's line";
            if (crab.Does != BeachCrab.Act.Walk)
            {
                Vector3 d = crab.GripAt(crab.Clock) - neck;
                float along = Vector3.Dot(d, up);
                s += "; the grip point " + F((d - up * along).magnitude) + " m from it across, " + F(along) + " m along";
            }
            return s;
        }

        static string CrabRunSummary()
        {
            if (crabRunSamples == 0) return "no running samples" + (crabRunStanding.Length > 0 ? "; " + crabRunStanding : "");
            float n = crabRunSamples;
            return crabRunSamples + " frames running (" + F(crabRunSpeedSum / n) + " m/s on average): its neck ahead of its feet's line " + F(crabRunAheadSum / n) + " m on average, at most " + F(crabRunAheadMost)
                + " m (off it at most " + F(crabRunOutMost) + " m), " + F(crabRunFeetLow) + " .. " + F(crabRunFeetHigh) + " m over its feet (" + F(crabRunFeetSum / n) + " on average), " + F(crabRunBeachLow) + " .. " + F(crabRunBeachHigh)
                + " m over the beach (" + F(crabRunBeachSum / n) + " on average), its body leaning at most " + F(crabRunLeanMost) + " deg; " + crabRunStanding;
        }

        // ------------------------------------------------------------------ real pawns that cross the file (12-25)

        // The user: "게 판정이 너무 쉬워". How many are caught of those who come down the giraffes' necks and cross the file, each in
        // their own way: running or sprinting straight for a gap, hopping all the way, one leap past the crabs, stopping dead
        // or jumping 0.3 s after a claw starts for them. RM_CRAB_CROSS=<n>: n copies of the file 140 m under the beach, one real
        // pawn (RagdollPawn) at each, over and over as long as the check watches (RM_ORANG=<s>); the first copy with its crabs
        // drawn, filmed from before it (RM_CRAB_FILM). The same people outside Unity: animals/crab/bench.
        sealed class CrabStepped : MonoBehaviour
        {
            public Action Did;
            void FixedUpdate() => Did?.Invoke();
        }

        sealed class CrabCross
        {
            public static readonly string[] Modes = { "run", "sprint", "hop", "leap", "stop", "jump" };
            // RM_CRAB_ONLY=hop,leap: those alone, a dozen of them filmed (someone caught in the air), and every strike at them
            // written down by the physics' steps (crab_shuts.txt: seconds since it began, their neck, their feet, the file's frame)
            static string[] Going => Environment.GetEnvironmentVariable("RM_CRAB_ONLY") is string only && only != "" ? only.Split(',') : Modes;
            const float Past = -1.4f, RunUp = 3f;   // past the file; from how far up the giraffe they come (m)
            public readonly List<(string mode, int caught, int struck, double took)> Did = new List<(string, int, int, double)>();
            public readonly BeachCrab[] Crabs = new BeachCrab[4];
            public float GripMost, Nearest = float.MaxValue;
            readonly System.Random dice;
            readonly int number;
            readonly Vector3 off;
            readonly Quaternion fileTurn = Quaternion.Euler(0f, T.CrabB, 0f);
            readonly GripStrip strip;
            GameObject go;
            ICharacterDriver driver;
            ILaunchable one;
            string mode;
            int n, caught, struck, filmed = -1;
            bool held, leapt, dash;
            Vector3 tip, way;   // the nose they come down over and which way (the file's frame)
            readonly StringBuilder trail = new StringBuilder();   // where it was, twice a second
            double trailAt;
            double putAt, startAt, restAt, hopAt, brakeTill, jumpAt, met;
            float aim, leapX;

            public CrabCross(int k, Transform root, AnimationClip[] clips, BeachCrab[] of, GameObject prefab)
            {
                number = k;
                dice = new System.Random(100 + k);
                off = new Vector3(45f * k, -140f, 0f);
                for (int i = 0; i < 4; i++)
                {
                    var crab = Array.Find(of, x => x.Index == i);
                    Vector3 file = crab.FileAt(crab.Clock) - crab.transform.rotation * new Vector3(0f, 0f, T.CrabShift(crab.Clock));
                    Crabs[i] = CrabCopy(crab, file + off, root, clips, false, out var motion);
                    if (k > 0) Object.DestroyImmediate(motion.gameObject);   // (nobody looks: the device alone)
                }
                Box(root, new Vector3(1f, -.5f, 45f), new Vector3(9f, 1f, 24f));
                // the giraffes' walked tops, lowered: the end of the neck, the forehead and the face down to the nose (a flat step
                // 0.25 m up in its place had three in four sprinters missed: struck at while still up there)
                for (int g = 0; g < 2; g++)
                    for (float f = T.GirWalkEnd - RunUp - .6f; f < T.GirWalkEnd - .01f; f += .2f)
                    {
                        Vector3 a = OnFile(T.GirTopAt(g, f)), b = OnFile(T.GirTopAt(g, Mathf.Min(f + .2f, T.GirWalkEnd)));
                        Quaternion along = Quaternion.LookRotation(b - a);
                        Box(root, (a + b) * .5f + along * new Vector3(0f, -.1f, 0f), new Vector3(1.8f, .2f, (b - a).magnitude + .02f), along);
                    }
                go = Object.Instantiate(prefab, World(OnFile(T.GirTopAt(0, T.GirWalkEnd - RunUp))), Facing());
                go.name = "R1121 real pawn crossing the crab file (" + k + ")";
                driver = go.GetComponentInChildren<ICharacterDriver>();
                one = driver as ILaunchable ?? go.GetComponentInChildren<ILaunchable>();
                if (driver is ITeamAssignable member) member.AssignTeam(0);
                strip = new GripStrip { Who = "the pawn crossing the file", One = () => one };
                Put(ObstacleClock.Now + .3);
                if (Going != Modes) go.AddComponent<CrabStepped>().Did = Shuts;
            }

            readonly StringBuilder[] shuts = new StringBuilder[4];
            readonly double[] shutAt = new double[4];

            void Shuts()
            {
                string V(Vector3 v) => F(v.x) + " " + F(v.y) + " " + F(v.z);
                for (int i = 0; i < 4; i++)
                {
                    var c = Crabs[i];
                    bool strikes = c.Does == BeachCrab.Act.Strike && ReferenceEquals(c.Aimed, one);
                    string step = F((float)(c.Clock - shutAt[i])) + " " + V(Here(CrabGrip.Neck(one, out _))) + " " + V(Here(one.LaunchFrom));
                    if (strikes && shuts[i] == null)
                    {
                        shuts[i] = new StringBuilder(mode + " crab " + number + "." + i + " " + c.Clip + " |");
                        shutAt[i] = c.DoesAt;
                        step = F((float)(c.Clock - shutAt[i])) + " " + V(Here(CrabGrip.Neck(one, out _))) + " " + V(Here(one.LaunchFrom));
                    }
                    if (shuts[i] == null) continue;
                    shuts[i].Append(step).Append(';');
                    if (strikes) continue;
                    File.AppendAllText(RoyalMenagerieValidation.Folder + "/crab_shuts.txt", shuts[i] + "| " + c.Does + " " + V(Here(c.GripAt(c.DoesAt))) + "\n");
                    shuts[i] = null;
                }
            }

            // a place of the zoo's in the file's frame
            Vector3 OnFile(Vector3 p) => Quaternion.Inverse(fileTurn) * (p - T.P(T.CrabB, 0f, T.L2));

            void Box(Transform root, Vector3 at, Vector3 size, Quaternion? turn = null)
            {
                var b = GameObject.CreatePrimitive(PrimitiveType.Cube);
                b.transform.SetParent(root, false);
                b.transform.SetPositionAndRotation(World(at), zoo.rotation * fileTurn * (turn ?? Quaternion.identity));
                b.transform.localScale = size;
                b.GetComponent<Renderer>().material.color = new Color(.76f, .68f, .52f);
            }

            // the file's frame here (x before it, y over the sand, z from the cage's middle) and the world
            Vector3 World(Vector3 p) => zoo.TransformPoint(T.P(T.CrabB, 0f, T.L2) + fileTurn * p) + off;
            Vector3 Here(Vector3 w) => Quaternion.Inverse(fileTurn) * (zoo.InverseTransformPoint(w - off) - T.P(T.CrabB, 0f, T.L2));
            Quaternion Facing() => zoo.rotation * fileTurn * Quaternion.LookRotation(Vector3.left);
            double Bell() => Math.Sqrt(-2.0 * Math.Log(1.0 - dice.NextDouble())) * Math.Cos(2.0 * Math.PI * dice.NextDouble());

            void Put(double now)
            {
                mode = Going[(number + n) % Going.Length];
                int from = dice.NextDouble() < .5 ? 0 : 1;
                tip = OnFile(T.NeckTip(from));
                way = Vector3.ProjectOnPlane(tip - OnFile(T.GirTopAt(from, 0f)), Vector3.up).normalized;
                driver.SetCommand(default);
                driver.Teleport(World(OnFile(T.GirTopAt(from, T.GirWalkEnd - RunUp)) + Vector3.Cross(Vector3.up, way) * (.25f * Mathf.Clamp((float)Bell(), -2f, 2f))), Facing());
                putAt = now;
                startAt = now + .6 + 1.4 * dice.NextDouble();
                caught = struck = 0;
                held = leapt = dash = false;
                trailAt = startAt;
                trail.Clear();
                restAt = brakeTill = jumpAt = met = double.NegativeInfinity;
                hopAt = startAt + .7 + .7 * dice.NextDouble();
                aim = Mathf.Clamp(.3f * (float)Bell(), -.6f, .6f);
                leapX = 1f + 1.6f * (float)dice.NextDouble();
            }

            // the gap nearest to where it is, by when it gets there, a little off its middle
            float Gap(Vector3 p, float speed, double now)
            {
                float shift = T.CrabShift(now + Math.Max(0f, p.x) / speed), best = p.z, far = float.MaxValue;
                for (int k = -1; k < 4; k++)
                {
                    float z = T.CrabMiddleR(k) + 2.25f + shift, lo = Mathf.Max(z - 1.1f, T.RockIn + .1f), hi = Mathf.Min(z + 1.1f, T.RockOut - .1f);
                    if (hi - lo < .7f) continue;
                    z = Mathf.Clamp(z + aim, lo + .3f, hi - .3f);
                    if (Mathf.Abs(z - p.z) < far) { far = Mathf.Abs(z - p.z); best = z; }
                }
                return best;
            }

            // Once a frame.
            public void Look(bool drawn)
            {
                double now = ObstacleClock.Now;
                for (int i = 0; i < 3; i++) Nearest = Mathf.Min(Nearest, (Crabs[i + 1].transform.position - Crabs[i].transform.position).magnitude);
                Vector3 p = Here(one.LaunchFrom);
                BeachCrab by = null;
                bool has = false;
                foreach (var c in Crabs)
                {
                    if (ReferenceEquals(c.Held, one)) { has = true; by = c; }
                    if (c.Does != BeachCrab.Act.Strike || !ReferenceEquals(c.Aimed, one)) continue;
                    by ??= c;
                    if (Math.Abs(c.DoesAt - met) < 1e-6) continue;
                    met = c.DoesAt;
                    struck++;
                    double sees = c.DoesAt + Math.Max(.18, .3 + .06 * Bell());
                    var body = driver.FollowTarget.GetComponent<Rigidbody>();
                    dash = body != null && Vector3.ProjectOnPlane(body.linearVelocity, Vector3.up).magnitude < .8f;
                    if (mode == "jump") jumpAt = sees;
                    if (mode == "stop") { brakeTill = dash ? now : c.DoesAt + CrabGrip.StrikeT + .08; restAt = sees; }
                }
                if (has && !held) { caught++; GripMost = Mathf.Max(GripMost, by.LastGripOff); }
                if (!has && held) restAt = now + .15 + .3 * dice.NextDouble();
                held = has;
                Film(drawn, by, p, now);
                if (now >= trailAt)
                {
                    trailAt = now + .5;
                    trail.Append(' ').Append(F((float)(now - startAt))).Append(held ? "s held (" : "s (").Append(F(p.x)).Append(' ').Append(F(p.y)).Append(' ').Append(F(p.z)).Append(')');
                }
                if (held) return;
                var command = new CharacterCommand();
                bool fast = mode != "run" && mode != "stop";
                float speed = fast ? 3.6f : 2.5f;
                bool stands = mode == "stop" ? now >= restAt && now < brakeTill : now < restAt;
                if (now >= startAt && !stands)
                {
                    Vector3 to = p.x > tip.x ? way : p.x > -.5f ? new Vector3(p.x < .9f ? -3f : -.8f, 0f, Gap(p, speed, now)) - p : Vector3.left;
                    // a shell right before them: along its front to the gap, as anybody would (pushing at it they went along
                    // with the file, never past it, until the claws had them for the third time, 12-25)
                    foreach (var c in Crabs)
                    {
                        Vector3 q = Here(c.transform.position);
                        if (p.x > q.x + .5f && p.x < q.x + 1.6f && Mathf.Abs(p.z - q.z) < 1.35f) to = new Vector3(p.x < q.x + 1.1f ? .3f : 0f, 0f, Mathf.Sign(to.z));
                    }
                    to.y = 0f;
                    command.Move = zoo.TransformDirection(fileTurn * to.normalized);
                    command.Sprint = fast;
                }
                bool down = p.y < .06f;
                if (now >= startAt && down && p.x > -.5f)
                {
                    if (mode == "hop" && now >= hopAt) { command.Jump = true; hopAt = now + .69 + .5 * dice.NextDouble(); }
                    if (mode == "leap" && !leapt && p.x < leapX) command.Jump = leapt = true;
                    if (mode == "jump" && now >= jumpAt && now < jumpAt + .1) { command.Jump = true; jumpAt = double.NegativeInfinity; }
                }
                driver.SetCommand(command);
                if (p.x > Past && now < startAt + 25.0 && p.y > -1f) return;
                Did.Add((mode, caught, struck, now - startAt));
                if (now - startAt > 15.0) Log("      P16h: a " + mode + " of file " + number + " took " + F((float)(now - startAt)) + " s:" + trail);
                strip.Films.ForEach(f => f.Turn());
                n++;
                Put(now);
            }

            // Its film, the first six of the first copy: from when it comes off the neck until it is past.
            void Film(bool drawn, BeachCrab by, Vector3 p, double now)
            {
                if (number > 0 || CrabFps <= 0f || n >= (Going == Modes ? 6 : 12) || !drawn || now < startAt + .3) return;
                if (filmed != n)
                {
                    filmed = n;
                    strip.Drop();
                    strip.Films.Clear();
                    strip.Films.Add(new CrabFilm("cross" + n + "_" + mode, 3));
                    strip.Crab = null;
                    strip.At = now;
                }
                if (strip.Crab == null)
                {
                    float z = Gap(p, 3f, now);
                    foreach (var c in Crabs)
                        if (strip.Crab == null || Mathf.Abs(Here(c.FileAt(now + 1.0)).z - z) < Mathf.Abs(Here(strip.Crab.FileAt(now + 1.0)).z - z)) strip.Crab = c;
                }
                if (by != null) strip.Crab = by;   // (from its strike on: the one that goes for them)
                strip.Films[0].Look(strip, strip.Crab.Clock, Vector3.zero, one);
            }

            public void Drop()
            {
                strip.Drop();
                if (go != null) Object.Destroy(go);
            }
        }

        static readonly List<CrabCross> crabCrosses = new List<CrabCross>();

        static void CrabCrossPlace()
        {
            if (!int.TryParse(Environment.GetEnvironmentVariable("RM_CRAB_CROSS"), out int n) || n <= 0) return;
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(CrabRealPath);
            var root = new GameObject("R1121 crab files to cross").transform;
            var clips = Resources.LoadAll<AnimationClip>("RoyalMenagerie/Animals/RM_A_Crab");
            var crabs = zoo.GetComponentsInChildren<BeachCrab>();
            File.Delete(RoyalMenagerieValidation.Folder + "/crab_shuts.txt");
            for (int k = 0; k < Mathf.Min(n, 24); k++) crabCrosses.Add(new CrabCross(k, root, clips, crabs, prefab));
        }

        static void CrabCrossSample(BeachCrab[] crabs, bool drawn)
        {
            for (int i = 0; i + 1 < crabs.Length; i++)
                for (int j = i + 1; j < crabs.Length; j++)
                    if (Math.Abs(crabs[i].Index - crabs[j].Index) == 1) crabNearest = Mathf.Min(crabNearest, (crabs[i].transform.position - crabs[j].transform.position).magnitude);
            foreach (var c in crabCrosses) c.Look(drawn);
        }

        static float crabNearest = float.MaxValue;

        static void CrabCrossGone()
        {
            crabNearest = float.MaxValue;
            foreach (var c in crabCrosses) c.Drop();
            crabCrosses.Clear();
        }

        static void CrabCrossJudge()
        {
            const float ShellsApart = 2.6f;   // their middles: 0.3 m between two shells
            var all = new List<(string mode, int caught, int struck, double took)>();
            float grip = 0f, near = crabNearest;
            foreach (var c in crabCrosses)
            {
                all.AddRange(c.Did);
                grip = Mathf.Max(grip, c.GripMost);
                near = Mathf.Min(near, c.Nearest);
            }
            Check("P16i two crabs beside each other never come nearer than " + F(ShellsApart) + " m (their middles), stepping out toward people and setting them down", near >= ShellsApart, "the nearest " + F(near) + " m");
            if (crabCrosses.Count == 0) return;
            float Share(Predicate<(string mode, int caught, int struck, double took)> who, out int of)
            {
                var them = all.FindAll(who);
                of = them.Count;
                return of == 0 ? 0f : (float)them.FindAll(x => x.caught > 0).Count / of;
            }
            var lines = new List<string>();
            foreach (string m in CrabCross.Modes)
            {
                float share = Share(x => x.mode == m, out int of);
                var them = all.FindAll(x => x.mode == m);
                double took = 0.0;
                int struck = 0;
                them.ForEach(x => { took += x.took; if (x.struck > 0) struck++; });
                lines.Add(m + " " + F(share * 100f) + " % of " + of + " (struck at " + (of > 0 ? F(100.0 * struck / of) : "-") + " %, " + (of > 0 ? F(took / of) : "-") + " s)");
            }
            float runs = Share(x => x.mode == "run" || x.mode == "sprint", out int ran), dashes = Share(x => x.mode == "sprint", out int dashed), sees = Share(x => x.mode == "stop" || x.mode == "jump", out int saw);
            int most = 0;
            double longest = 0.0;
            all.ForEach(x => { most = Math.Max(most, x.caught); longest = Math.Max(longest, x.took); });
            // (too few of them say nothing about how many are caught)
            bool many = ran >= 20 && saw >= 20;
            if (!many) Log("      P16h: only " + ran + " ran and " + saw + " saw it (20 of each to judge how many are caught)");
            Check("P16h real pawns crossing the file by themselves (" + crabCrosses.Count + " files): more than one in three of those who just run for a gap are caught (of those who sprint, one in four), most who see the claw start and stop or jump get by; nobody goes from claw to claw (at most twice), every shut within "
                  + F(CrabGrip.GripR) + " m of the neck",
                  (!many || runs > 1f / 3f && (dashed < 20 || dashes > .25f) && sees < .5f) && most <= 2 && longest < 25.0 && grip <= CrabGrip.GripR,
                  "caught: " + string.Join("; ", lines) + "; one of them " + most + " times at most, the longest crossing " + F(longest) + " s; the farthest shut " + F(grip) + " m from a neck");
        }

        // ------------------------------------------------------------------ how the crabs move

        static readonly List<CrabGauge> crabGauges = new List<CrabGauge>();

        // Frame by frame: how fast each bone of a crab goes and turns and how much its speed changes from one frame to the next,
        // walking and in its acts; how far a foot goes along the sand while it is on it, and how many are.
        sealed class CrabGauge
        {
            public static readonly string[] Groups = { "the claw it grips with", "its other claw", "its shell", "its legs", "its eyes and mouth" };
            readonly CrabMotion motion;
            readonly BeachCrab crab;
            readonly List<Transform> bones = new List<Transform>();
            readonly Vector3[] was, went;
            readonly Quaternion[] turned;
            readonly Transform[] tips = new Transform[CrabGrip.Legs];
            readonly Vector3[] stood = new Vector3[CrabGrip.Legs];
            readonly bool[] down = new bool[CrabGrip.Legs];
            double at = double.NaN;
            int run;
            public int Frames, Acting;
            // [walking / in an act][group][m/s, deg/s, m/s from one frame to the next]
            public readonly float[,,] Most = new float[2, 5, 3];
            public readonly string[,,] When = new string[2, 5, 3];
            public readonly float[] Slid = new float[2];
            public readonly string[] SlidWhen = { "", "" };
            public readonly int[] Down = { int.MaxValue, int.MaxValue };
            public readonly string[] DownWhen = { "", "" };
            public int OwnSteps => motion.OwnSteps;

            public CrabGauge(CrabMotion m)
            {
                motion = m;
                crab = m.GetComponentInParent<BeachCrab>();
                foreach (var t in m.GetComponentsInChildren<Transform>(true))
                    if (Group(t.name) >= 0 && ReferenceEquals(m.Bone(t.name), t)) bones.Add(t);
                was = new Vector3[bones.Count];
                went = new Vector3[bones.Count];
                turned = new Quaternion[bones.Count];
                for (int i = 0; i < CrabGrip.Legs; i++) tips[i] = m.Bone(CrabGrip.LegBone(i, "tip"));
            }

            int Group(string bone) =>
                bone.StartsWith("claw_", StringComparison.Ordinal) ? crab != null && bone.EndsWith(crab.Side == 0 ? "_l" : "_r", StringComparison.Ordinal) ? 0 : 1
                : bone == "body" ? 2 : bone.StartsWith("leg", StringComparison.Ordinal) ? 3
                : bone.StartsWith("eyestalk", StringComparison.Ordinal) || bone.StartsWith("mouth", StringComparison.Ordinal) ? 4 : -1;

            public void Skip()
            {
                at = double.NaN;
                Array.Clear(down, 0, down.Length);
            }

            public void Look()
            {
                if (!motion.Live || crab == null) return;
                double t = motion.PosedAt, dt = t - at;
                if (dt == 0.0) return;
                bool follows = dt > .001 && dt < .045, acts = crab.Does != BeachCrab.Act.Walk || crab.Catch != null && t < crab.Catch.BackAt + .2;
                int a = acts ? 1 : 0;
                run = follows ? run + 1 : 0;
                if (follows) { Frames++; if (acts) Acting++; }
                string now = null;
                string Now() => now ??= "crab " + crab.Index + " " + (crab.Clip ?? motion.Now) + " " + F(t - crab.DoesAt) + " s in";
                for (int i = 0; i < bones.Count; i++)
                {
                    Vector3 p = bones[i].position;
                    Quaternion q = bones[i].rotation;
                    if (follows)
                    {
                        Vector3 v = (p - was[i]) / (float)dt;
                        int g = Group(bones[i].name);
                        void See(int what, float value)
                        {
                            if (value <= Most[a, g, what]) return;
                            Most[a, g, what] = value;
                            When[a, g, what] = bones[i].name + ", " + Now();
                        }
                        See(0, v.magnitude);
                        See(1, Quaternion.Angle(turned[i], q) / (float)dt);
                        if (run > 1) See(2, (v - went[i]).magnitude);
                        went[i] = v;
                    }
                    was[i] = p;
                    turned[i] = q;
                }
                if (!follows) Array.Clear(down, 0, down.Length);
                float beach = crab.FileAt(t).y;
                int stand = 0;
                for (int i = 0; i < tips.Length; i++)
                {
                    if (tips[i] == null) continue;
                    Vector3 p = tips[i].position;
                    bool was_ = down[i];
                    down[i] = p.y - beach <= OnSand;
                    if (!down[i]) continue;
                    stand++;
                    if (!was_) { stood[i] = p; continue; }
                    p.y = stood[i].y;
                    float slid = (p - stood[i]).magnitude;
                    if (slid > Slid[a]) { Slid[a] = slid; SlidWhen[a] = tips[i].name + ", " + Now(); }
                }
                if (stand < Down[a]) { Down[a] = stand; DownWhen[a] = Now() + ", " + F(crab.OffAt(t).magnitude) + " m out of its file"; }
                at = t;
            }
        }

        // ------------------------------------------------------------------ each frame

        static readonly List<(ILaunchable one, double at, bool down)> crabSets = new List<(ILaunchable, double, bool)>();
        static readonly Dictionary<BeachCrab, (ILaunchable one, int sets)> crabHeld = new Dictionary<BeachCrab, (ILaunchable, int)>();

        // The claws' bones against the grip table where a grip clip is drawn without a blend (dactyl head J, propodus head E,
        // in the crab's frame), every shut and every set-down, the crabs' motion, the pawns, and the grip's pictures.
        static void CrabGripSample()
        {
            if (zoo == null) return;
            // while the chorus / spar pictures hold the crabs' drawn gestures (CheckQuiet) no grip is drawn: the bones and the
            // strips wait, but the device still grips, so its shuts and the real pawn are followed all the same
            bool drawn = !CrabMotion.CheckQuiet;
            if (crabGauges.Count == 0)   // (the models are hung after the pawns are put down)
            {
                foreach (var m in zoo.GetComponentsInChildren<CrabMotion>()) if (m.Live) crabGauges.Add(new CrabGauge(m));
                if (crabGauges.Count > 0) { CrabLinksPlace(); CrabCrossPlace(); }
            }
            foreach (var g in crabGauges) if (drawn) g.Look(); else g.Skip();
            if (drawn) foreach (var cm in zoo.GetComponentsInChildren<CrabMotion>())
            {
                var beach = cm.GetComponentInParent<BeachCrab>();
                string clip = cm.PosedGrip;
                if (beach == null || clip == null || clip != beach.Clip) continue;
                string side = clip.Contains("_L_") ? "l" : "r";
                double u = cm.PosedAt - cm.PosedGripAt;
                bool holds = beach.Does == BeachCrab.Act.Lift || beach.Does == BeachCrab.Act.Shake;
                foreach (var (bone, part) in new[] { ("claw_dactyl_", CrabGrip.Part.J), ("claw_propodus_", CrabGrip.Part.E) })
                {
                    var b = cm.Bone(bone + side);
                    if (b == null) continue;
                    Vector3 want = holds
                        ? beach.Catch.Local(cm.PosedAt, part)
                        : CrabGrip.Turned(CrabGrip.Swayed(beach.Index, cm.PosedAt, CrabGrip.Raised(CrabGrip.Table(clip, u, part), side == "l" ? 0 : 1, beach.Reach, cm.PosedRaise)), cm.PosedYaw) + cm.PosedLunge;
                    float off = (cm.InCrab(b.position) - want).magnitude;
                    gripBoneSamples++;
                    if (Mathf.Abs(cm.PosedRaise) > gripBoneRaise) gripBoneRaise = Mathf.Abs(cm.PosedRaise);
                    if (off > gripBoneOff)
                    {
                        gripBoneOff = off;
                        gripBoneWorst = "crab " + beach.Index + " " + clip + " " + F(u) + " s, " + bone + side;
                    }
                }
            }
            var crabs = zoo.GetComponentsInChildren<BeachCrab>();
            double stepped = Time.timeAsDouble - Time.fixedTimeAsDouble - Time.fixedDeltaTime;
            foreach (var bc in crabs)
            {
                // the stand-in hangs where the claw puts it, by the same reading of the physics' last step as the real pawn's
                if (crabPawn != null && ReferenceEquals(bc.Held, crabPawn))
                {
                    gripStandFollow = Mathf.Max(gripStandFollow, (crabPawn.transform.position - bc.HangAt(bc.Clock - stepped)).magnitude);
                }
                gripCaught.TryGetValue(bc, out int had);
                if (bc.Catches > had && bc.Held != null) gripShuts.Add((bc.Index, bc.Held, bc.LastGripOff, bc.LastGripAbove, bc.Catch.CaughtAt));
                gripCaught[bc] = bc.Catches;
                crabHeld.TryGetValue(bc, out var held);
                if (held.one != null && !ReferenceEquals(bc.Held, held.one))
                {
                    bool down = bc.SetDowns > held.sets;
                    crabSets.Add((held.one, down ? bc.Catch.LetAt : bc.Clock, down));
                    if (ReferenceEquals(held.one, crabPawn))
                    {
                        // (by the steps it hung, not the frames: a slow run drew too few of them to count a stroke by, 12-25)
                        int from = crabPawn.Carries.Count - 1;
                        while (from > 0 && crabPawn.Carries[from].at - crabPawn.Carries[from - 1].at < .1) from--;
                        for (int i = Mathf.Max(0, from); i < crabPawn.Carries.Count; i++) gripStandWent.See(crabPawn.Carries[i].hips.y);
                        gripStandWent.End();
                        gripStandNotes.Add((gripStandWent.Falls.Count == bc.Catch.Strokes + 1 ? "" : "[another count] ") + bc.Catch.Clip + ", went down " + gripStandWent.Text() + ", let go " + F(bc.Catch.LetAt - bc.Catch.CaughtAt) + " s after the shut");
                        gripStandWent.Clear();
                    }
                }
                crabHeld[bc] = (bc.Held, bc.SetDowns);
            }
            foreach (var link in crabLinks) link.Look(drawn);
            CrabRealSample(crabs, stepped);
            CrabRunSample(crabs, drawn, stepped);
            CrabCrossSample(crabs, drawn);
            // No frame moves the scene on more than 1/60 s from GripArm to the end (a picture takes a few tenths of a second,
            // which would leave the strips' moments behind and the motion unread).
            double inPlay = Time.timeAsDouble - placedAt;
            if (inPlay < GripArm) return;
            if (inPlay > WatchFor - .3)
            {
                GripTimeBack();
                return;
            }
            if (!gripArmed)
            {
                gripArmed = true;
                if (gripMaxDelta < 0f) gripMaxDelta = Time.maximumDeltaTime;
                Time.maximumDeltaTime = 1f / 60f;
                gripArmedAt = ObstacleClock.Now;
            }
            if (drawn) foreach (var s in gripStrips) GripStripStep(s, crabs);
        }

        // ------------------------------------------------------------------ the pictures

        // One pawn's strip of pictures: the first strike at it, from a camera fixed beside it that goes along with the file, at
        // the GripMoments and then the catch's own (or the miss's); the shut also from above.
        sealed class GripStrip
        {
            public string Prefix, Who;
            public Func<ILaunchable> One;
            public Func<BeachCrab, string> Extra;
            public int Stage, Shot, Runs;
            public bool Judged, Caught;
            public BeachCrab Crab;
            public double At;
            public Vector3 Eye, Look, Top;
            public double From = double.NaN;   // strikes from this clock on (NaN: from when the frames are held at GripArm)
            public readonly List<(double at, string name)> Moments = new List<(double, string)>();
            public readonly List<CrabFilm> Films = new List<CrabFilm>();
            public bool Done => Runs >= 2;
            public void Drop() => Films.ForEach(f => f.Drop());
        }
        static readonly List<GripStrip> gripStrips = new List<GripStrip>();

        // A catch's moments (s after `from`): every top and bottom of the claw's way up and down, just before the jaws open and
        // just after, the claw clear of them, the crab on guard, them standing there.
        static IEnumerable<(double at, string name)> GripMomentsOf(CrabGrip.Hold c, double from)
        {
            int way = 0, top = 0, low = 0;
            double hiAt = c.ShakeAt, loAt = c.ShakeAt;
            float hi = c.Local(c.ShakeAt, CrabGrip.Part.G).y, lo = hi;
            for (double t = c.ShakeAt; t < c.LetAt; t += .005)
            {
                float y = c.Local(t, CrabGrip.Part.G).y;
                if (way >= 0)
                {
                    if (y > hi) { hi = y; hiAt = t; }
                    else if (y < hi - CrabStrokes.Least)
                    {
                        yield return (hiAt - from, "top" + ++top);
                        way = -1;
                        lo = y;
                        loAt = t;
                    }
                }
                if (way <= 0)
                {
                    if (y < lo) { lo = y; loAt = t; }
                    else if (y > lo + CrabStrokes.Least)
                    {
                        if (way < 0) yield return (loAt - from, "low" + ++low);
                        way = 1;
                        hi = y;
                        hiAt = t;
                    }
                }
            }
            yield return (c.LetAt - .05 - from, "set_down");
            yield return (c.LetAt + .08 - from, "let_go");
            yield return (c.LetAt + .3 - from, "claw_clear");
            yield return (c.EndAt - from, "on_guard");
            yield return (c.LetAt + 1.4 - from, "after");
        }

        static void GripStripStep(GripStrip s, BeachCrab[] crabs)
        {
            if (s.Done) return;
            var one = s.One();
            if (one == null || one is Object o && o == null)
            {
                s.Stage = 0;
                s.Runs = 2;
                s.Drop();
                return;
            }
            if (s.Stage == 0)
            {
                foreach (var beach in crabs)
                {
                    if (beach.Does != BeachCrab.Act.Strike || !ReferenceEquals(beach.Aimed, one) || beach.DoesAt < (double.IsNaN(s.From) ? gripArmedAt : s.From)) continue;
                    s.Crab = beach;
                    s.At = beach.DoesAt;
                    s.Stage = 1;
                    s.Shot = 0;
                    s.Judged = s.Caught = false;
                    s.Moments.Clear();
                    s.Moments.AddRange(GripMoments);
                    // a camera for the strip, low before the crab and to the pawn's side, from the first of a few
                    // places with a clear line (no other animal's bone within 0.45 m of it, no small thing's box on it); and
                    // one over the pawn, a little toward the crab, for the shut from above
                    Vector3 c = zoo.InverseTransformPoint(beach.transform.position), feet = zoo.InverseTransformPoint(one.LaunchFrom);
                    Vector3 claws = zoo.InverseTransformDirection(beach.transform.right);
                    Vector3 way = feet - c;
                    way.y = 0f;
                    way.Normalize();
                    Vector3 across = Vector3.Cross(Vector3.up, way);
                    if (Vector3.Dot(across, claws) < 0f) across = -across;
                    s.Look = feet + Vector3.up * .6f - way * .25f;
                    s.Top = feet + Vector3.up * 2.8f - way * .5f;
                    var blocked = new List<string>();
                    s.Eye = Vector3.zero;
                    var skip = (one as Component) != null ? ((Component)one).transform : null;
                    foreach (var t in GripEyes)
                    {
                        Vector3 eye = feet + across * t.x + way * t.y + Vector3.up * t.z;
                        string by = null;   // clear now and as it goes along with the file
                        for (int n = 0; by == null && n <= 3; n++)
                        {
                            Vector3 on = zoo.InverseTransformVector(beach.FileAt(s.At + CrabGrip.StrikeT + n) - beach.FileAt(s.At + CrabGrip.StrikeT));
                            by = GripBlocked(zoo.TransformPoint(eye + on), zoo.TransformPoint(s.Look + on), beach, skip);
                        }
                        if (by == null) { s.Eye = eye; break; }
                        blocked.Add(t.ToString("0.0") + " by " + by);
                    }
                    if (s.Eye == Vector3.zero) s.Eye = feet + across * GripEyes[0].x + way * GripEyes[0].y + Vector3.up * GripEyes[0].z;
                    Log("      crab " + beach.Index + " strikes at " + s.Who + " (clock " + F(s.At) + " s): " + beach.Clip + ", turned " + F(beach.YawAt(s.At + CrabGrip.StrikeT))
                        + " deg, stepping " + F(beach.LungeAt(s.At + CrabGrip.StrikeT).magnitude) + " m; the camera " + (blocked.Count > 0 ? "after " + string.Join(", ", blocked) : "at its first place"));
                    break;
                }
                if (s.Stage == 0) return;
            }
            double now = s.Crab.Clock;
            if (!s.Judged && s.Crab.Does != BeachCrab.Act.Strike)
            {
                s.Judged = true;
                s.Caught = ReferenceEquals(s.Crab.Held, one);
                if (s.Caught) s.Moments.AddRange(GripMomentsOf(s.Crab.Catch, s.At));
                else s.Moments.AddRange(MissMoments);
            }
            // the camera goes along with the file from the shut on
            Vector3 along = zoo.InverseTransformVector(s.Crab.FileAt(Math.Max(now, s.At + CrabGrip.StrikeT)) - s.Crab.FileAt(s.At + CrabGrip.StrikeT));
            if (CrabFps > 0f)
            {
                if (s.Films.Count == 0)
                    for (int v = 0; v < 3; v++) s.Films.Add(new CrabFilm(s.Prefix.Replace("rm_play_crab_", ""), v));
                foreach (var f in s.Films) f.Look(s, now, along, one);
            }
            if (s.Judged && s.Shot >= s.Moments.Count)
            {
                s.Stage = 0;
                s.Runs += s.Caught ? 2 : 1;   // a second strip only after a miss
                foreach (var f in s.Films) f.Turn();
                return;
            }
            if (s.Shot >= s.Moments.Count) return;
            var (at, name) = s.Moments[s.Shot];
            if (now < s.At + at) return;
            string shot = s.Prefix + (s.Runs > 0 ? "2" : "") + "_" + (s.Shot + 1).ToString("00") + "_" + name;
            if (CrabFps <= 0f)
            {
                var cam = new GameObject("Crab grip camera").AddComponent<Camera>();
                try
                {
                    PlayShot(cam, shot, s.Eye + along, s.Look + along, 50f);
                    if (name == "shut") PlayShot(cam, shot + "_top", s.Top + along, s.Look + along, 40f);
                }
                finally { Object.Destroy(cam.gameObject); }
            }
            Log("      " + shot + ": " + CrabNote(s, now, one));
            s.Shot++;
        }

        static string CrabNote(GripStrip s, double now, ILaunchable one)
        {
            Vector3 g = s.Crab.Does != BeachCrab.Act.Walk ? s.Crab.ClawLocal(now, CrabGrip.Part.G) : Vector3.zero;
            Vector3 mid = Quaternion.Inverse(s.Crab.transform.rotation) * (one.LaunchFrom - s.Crab.At(now));
            string extra = s.Extra != null ? s.Extra(s.Crab) : "";
            return F(now - s.At) + " s after the strike began, crab " + s.Crab.Index + " " + s.Crab.Does + " " + (s.Crab.Clip ?? "walk") + " " + F(now - s.Crab.DoesAt) + " s in, turned " + F(s.Crab.YawAt(now)) + " deg, stepped "
                + (s.Crab.LungeAt(now) + s.Crab.StepAt(now)).ToString("0.00") + "; grip point " + g.ToString("0.00") + ", " + s.Who + ": feet " + mid.ToString("0.00") + " (its frame), held " + (ReferenceEquals(s.Crab.Held, one) ? "yes" : "no")
                + (extra.Length > 0 ? "; " + extra : "");
        }

        // The film (RM_CRAB_FILM: pictures a second): small pictures on sheets, read left to right, row by row; three of them at
        // once, from beside the crab (all of it and whoever it holds), from before it (a player's side) and close by the claw.
        sealed class CrabFilm
        {
            const int W = 480, H = 400, Cols = 4, Rows = 3;
            static readonly string[] Views = { "side", "front", "claw", "wide" };
            readonly string name;
            readonly int view;
            readonly StringBuilder notes = new StringBuilder();
            int cell, sheet;
            double next = double.NegativeInfinity;
            Texture2D page;
            Camera cam;
            RenderTexture to;

            public CrabFilm(string name, int view)
            {
                this.name = name;
                this.view = view;
            }

            public void Look(GripStrip s, double now, Vector3 along, ILaunchable one)
            {
                if (now < next) return;
                next = Math.Max(next, now - 1.0 / CrabFps) + 1.0 / CrabFps;
                if (page == null) page = new Texture2D(W * Cols, H * Rows, TextureFormat.RGB24, false);
                if (to == null) { to = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32); to.Create(); }
                if (cam == null) { cam = new GameObject("Crab film camera").AddComponent<Camera>(); cam.enabled = false; }
                Vector3 eye, look;
                float fov = 50f;
                {
                    Vector3 claws = zoo.InverseTransformDirection(s.Crab.transform.right), left = zoo.InverseTransformDirection(s.Crab.transform.forward) * (s.Crab.Side == 0 ? 1f : -1f);
                    Vector3 c = zoo.InverseTransformPoint(s.Crab.FileAt(now));
                    Vector3 g = zoo.InverseTransformPoint(s.Crab.At(now)) + zoo.InverseTransformVector(s.Crab.transform.rotation * (s.Crab.Does != BeachCrab.Act.Walk ? s.Crab.ClawLocal(now, CrabGrip.Part.G) : new Vector3(1.3f, .6f, 0f)));
                    look = view == 0 ? c + claws * .3f + Vector3.up * .45f : view == 1 ? c + claws * .7f + Vector3.up * .6f : g;
                    eye = view == 0 ? c + left * 3.3f + claws * 1.9f + Vector3.up * 1.7f : view == 1 ? c + claws * 4.3f + left * 1.2f + Vector3.up * 1.9f : g + left * 1.5f + claws * .7f + Vector3.up * .5f;
                    if (view == 2) fov = 42f;
                    if (view == 3)   // the crab and those beside it, whoever comes past the camera
                    {
                        look = c + claws * .9f + Vector3.up * .45f;
                        eye = c + claws * 4.6f + zoo.InverseTransformDirection(s.Crab.transform.forward) * 2.4f + Vector3.up * 2.7f;
                        fov = 55f;
                    }
                }
                cam.transform.position = zoo.TransformPoint(eye);
                cam.transform.rotation = Quaternion.LookRotation(zoo.TransformPoint(look) - cam.transform.position, Vector3.up);
                cam.fieldOfView = fov;
                cam.nearClipPlane = .05f;
                cam.aspect = (float)W / H;
                var before = RenderTexture.active;
                var request = new RenderPipeline.StandardRequest { destination = to };
                if (GraphicsSettings.currentRenderPipeline != null && RenderPipeline.SupportsRenderRequest(cam, request)) RenderPipeline.SubmitRenderRequest(cam, request);
                else { cam.targetTexture = to; cam.Render(); cam.targetTexture = null; }
                RenderTexture.active = to;
                page.ReadPixels(new Rect(0f, 0f, W, H), cell % Cols * W, (Rows - 1 - cell / Cols) * H);
                RenderTexture.active = before;
                if (view == 0) notes.AppendLine(name + " sheet " + sheet + " row " + (cell / Cols + 1) + " col " + (cell % Cols + 1) + ": " + CrabNote(s, now, one));
                if (++cell == Cols * Rows) Turn();
            }

            public void Turn()
            {
                if (page == null || cell == 0) return;
                page.Apply();
                File.WriteAllBytes(Path.Combine(RoyalMenagerieValidation.Folder, "rm_crab_" + name + "_" + Views[view] + "_" + sheet.ToString("00") + ".jpg"), page.EncodeToJPG(90));
                File.AppendAllText(Path.Combine(RoyalMenagerieValidation.Folder, "crab_film.txt"), notes.ToString());
                notes.Clear();
                Object.DestroyImmediate(page);
                page = null;
                cell = 0;
                sheet++;
            }

            public void Drop()
            {
                Turn();
                if (cam != null) Object.DestroyImmediate(cam.gameObject);
                if (to != null) { to.Release(); Object.DestroyImmediate(to); to = null; }
            }
        }

        // the frames' longest step back as it was
        static void GripTimeBack()
        {
            if (gripMaxDelta < 0f) return;
            Time.maximumDeltaTime = gripMaxDelta;
            gripMaxDelta = -1f;
        }

        // what is on the line from the eye to 0.5 m short of the look point: anything solid, another animal's bone within
        // 0.45 m of it, or a small thing's (under 4 m) box; null if nothing
        static string GripBlocked(Vector3 eye, Vector3 look, BeachCrab beach, Transform skip)
        {
            Vector3 to = look - (look - eye).normalized * .5f;
            foreach (var hit in Physics.OverlapCapsule(eye, to, .15f, ~0, QueryTriggerInteraction.Ignore))
                if (hit.GetComponentInParent<BeachCrab>() == null && (skip == null || !hit.transform.IsChildOf(skip))) return hit.name;
            foreach (var r in placed.GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled || r.transform.IsChildOf(beach.transform) || skip != null && r.transform.IsChildOf(skip)) continue;
                if (r is SkinnedMeshRenderer skin)
                {
                    foreach (var bone in skin.bones)
                    {
                        if (bone == null) continue;
                        Vector3 ab = to - eye;
                        float s = Mathf.Clamp01(Vector3.Dot(bone.position - eye, ab) / Mathf.Max(ab.sqrMagnitude, 1e-6f));
                        if (Vector3.Distance(eye + ab * s, bone.position) < .45f) return r.name + " " + bone.name;
                    }
                    continue;
                }
                var box = r.bounds;
                if (box.size.x > 4f || box.size.y > 4f || box.size.z > 4f) continue;
                for (int i = 0; i <= 12; i++)
                    if (box.Contains(Vector3.Lerp(eye, to, i / 12f))) return r.name;
            }
            return null;
        }

        // ------------------------------------------------------------------ the chorus and the spar

        static void CrabShots()
        {
            CrabGripSample();
            double real = Time.timeAsDouble;
            if (real < crabNext || crabStage > 3) return;
            var crabs = new List<CrabMotion>(placed.GetComponentsInChildren<CrabMotion>());
            crabs.Sort((a, b) => a.Index.CompareTo(b.Index));
            if (crabs.Count != 4) { crabStage = 7; return; }
            double clock = ObstacleClock.Now;
            switch (crabStage)
            {
                case 0:
                case 2:
                    // (between the grips' pictures, which draw the crabs' acts, and with no runner out or about to be)
                    if (real - placedAt < 4.0 || gripStrips.Exists(s => s.Stage == 1) || CrabRunSoon(1.3)) return;
                    bool chorus = crabStage == 0;
                    CrabMotion.CheckShift = 0.0;
                    if (FindCrabMoment(chorus, clock, out double when, out string what))
                    {
                        CrabMotion.CheckShift = when - clock - CrabSettle;   // the picture is taken CrabSettle on
                        CrabMotion.CheckQuiet = true;
                        Log("      crabs: the next " + (chorus ? "chorus" : "spar") + " " + F((float)(when - clock)) + " s on (" + what + ")");
                        crabStage++;
                    }
                    else
                    {
                        Log("      crabs: no " + (chorus ? "chorus" : "spar") + " in the next 4000 cycles");
                        crabStage += 2;
                        if (crabStage > 3) CrabMotion.CheckQuiet = false;
                    }
                    crabNext = real + CrabSettle;
                    return;
                default:
                {
                    string name = crabStage == 1 ? "chorus" : "spar";
                    Vector3 mid = Vector3.zero;
                    foreach (var cm in crabs) mid += zoo.InverseTransformPoint(cm.transform.position);
                    mid /= crabs.Count;
                    Vector3 file = zoo.InverseTransformPoint(crabs[3].transform.position) - zoo.InverseTransformPoint(crabs[0].transform.position);
                    file.y = 0f;
                    // from before them (their claws' way), off crab 0's end, looking down the file
                    var body0 = crabs[0].GetComponentInParent<BeachCrab>();
                    Vector3 claws = body0 != null ? zoo.InverseTransformDirection(body0.transform.right) : Vector3.right;
                    claws.y = 0f;
                    claws.Normalize();
                    Vector3 end0 = zoo.InverseTransformPoint(crabs[0].transform.position);
                    var cam = new GameObject("Crab camera").AddComponent<Camera>();
                    if (name == "spar")
                    {
                        // the pair close, from before them
                        Vector3 a2 = zoo.InverseTransformPoint(crabs[sparA].transform.position), b2 = zoo.InverseTransformPoint(crabs[sparA + 1].transform.position);
                        Vector3 pair = (a2 + b2) * .5f;
                        try { PlayShot(cam, "rm_play_crab_spar", pair + claws * 4.2f + Vector3.up * 1.8f, pair + Vector3.up * .4f, 60f); }
                        finally { Object.Destroy(cam.gameObject); }
                    }
                    else
                    try { PlayShot(cam, "rm_play_crab_" + name, end0 - file.normalized * 3f + claws * 3.2f + Vector3.up * 2.6f, mid + Vector3.up * .3f, 60f); }
                    finally { Object.Destroy(cam.gameObject); }
                    var now = new List<string>();
                    foreach (var cm in crabs) now.Add("crab " + cm.Index + " " + cm.Now);
                    Log("      " + name + ": " + string.Join(", ", now));
                    crabStage++;
                    if (crabStage > 3)
                    {
                        CrabMotion.CheckShift = 0.0;
                        CrabMotion.CheckQuiet = false;
                    }
                    crabNext = real + .1;
                    return;
                }
            }
        }

        // the next chorus (all four in one slot, all still playing) or spar (two neighbours together): when (clock), what
        static bool FindCrabMoment(bool chorus, double clock, out double when, out string what)
        {
            when = 0.0;
            what = null;
            var probe = placed.GetComponentInChildren<CrabMotion>();
            int n0 = (int)Math.Floor(clock / T.CrabCycle);
            var names = new string[4];
            var starts = new double[4];
            for (int n = n0 + 1; n < n0 + 4000; n++)
                for (int slot = 0; slot < 2; slot++)
                {
                    int got = 0;
                    for (int k = 0; k < 4; k++)
                    {
                        names[k] = CrabMotion.GestureOf(k, n, slot, out starts[k]);
                        if (names[k] != null) got++;
                    }
                    if (chorus)
                    {
                        if (got < 4) continue;
                        double from = double.MinValue, to = double.MaxValue;
                        for (int k = 0; k < 4; k++)
                        {
                            from = Math.Max(from, starts[k]);
                            to = Math.Min(to, starts[k] + probe.ClipLength(names[k]));
                        }
                        if (to - from < .5) continue;
                        when = n * (double)T.CrabCycle + (from + to) * .5;
                        what = string.Join(", ", names);
                        return true;
                    }
                    for (int k = 0; k < 3; k++)
                        if (names[k] != null && names[k + 1] != null && names[k].StartsWith("AN_Crab_Spar") && names[k + 1].StartsWith("AN_Crab_Spar")
                            && Math.Abs(starts[k] - starts[k + 1]) < 1e-9)
                        {
                            when = n * (double)T.CrabCycle + starts[k] + probe.ClipLength(names[k]) * .45;
                            what = "crabs " + k + " and " + (k + 1) + ": " + names[k] + ", " + names[k + 1];
                            sparA = k;
                            return true;
                        }
                }
            return false;
        }

        // ------------------------------------------------------------------ the verdict

        static void CrabJudge()
        {
            foreach (var s in gripStrips) s.Drop();
            foreach (var r in crabRunners) r.Strip?.Drop();
            int strikes = 0, catches = 0, misses = 0, carried = 0, sets = 0, lost = 0;
            var gripNotes = new List<string>();
            var crabs = placed.GetComponentsInChildren<BeachCrab>();
            foreach (var bc in crabs)
            {
                strikes += bc.Strikes;
                catches += bc.Catches;
                misses += bc.Misses;
                carried += bc.Carried;
                sets += bc.SetDowns;
                lost += bc.Lost;
                if (bc.Catches > 0) gripNotes.Add("crab " + bc.Index + " last shut " + F(bc.LastGripOff) + " m from the middle, " + F(bc.LastGripAbove) + " m over the feet");
            }
            string Shuts(List<(int crab, ILaunchable one, float off, float above, double at)> list) =>
                string.Join(", ", list.ConvertAll(x => "crab " + x.crab + " clock " + F(x.at) + " s " + F(x.off) + " m off, " + F(x.above) + " m up"));
            // left alone for PinchAgain from when they were let go: the shortest from a set-down to the next shut on the same one
            double again = double.PositiveInfinity;
            foreach (var x in gripShuts)
                foreach (var d in crabSets)
                    if (ReferenceEquals(d.one, x.one) && d.at <= x.at) again = Math.Min(again, x.at - d.at);
            var standShuts = gripShuts.FindAll(x => crabPawn != null && ReferenceEquals(x.one, crabPawn));
            int standSets = crabSets.FindAll(x => crabPawn != null && ReferenceEquals(x.one, crabPawn) && x.down).Count, off = 0;
            float standLow = float.MaxValue, standHigh = float.MinValue;
            var downs = new List<string>();
            if (crabPawn != null)
                foreach (var d in crabPawn.Drops)
                {
                    Vector3 p = zoo.InverseTransformPoint(d.feet);
                    float r = T.Radius(p);
                    if (r < T.TierR0 + .2f || r > T.TierR1 - .2f) off++;
                    standLow = Mathf.Min(standLow, p.y - T.L2);
                    standHigh = Mathf.Max(standHigh, p.y - T.L2);
                    downs.Add("clock " + F(d.at) + " s at r " + F(r) + ", " + F(p.y - T.L2) + " m over the sand, " + F(d.velocity.magnitude) + " m/s");
                }
            Check("P16 a crab grips the stand-in before its file only with a claw: shut round its middle (caught within " + F(CrabGrip.GripR) + " m of the grip point; standing, every shut within " + F(GripStandR)
                  + " m), shaken up and down by it 3 to 5 times and set down on the sand, never thrown, then left alone for " + F(T.PinchAgain) + " s by every crab",
                  crabPawn != null && standShuts.Count >= 1 && standShuts.TrueForAll(x => x.off <= GripStandR) && standSets >= 1 && crabPawn.Drops.Count == standSets && crabPawn.Launches.Count == 0 && crabPawn.Carries.Count >= 10
                      && gripStandNotes.Count >= 1 && gripStandNotes.TrueForAll(x => !x.StartsWith("[", StringComparison.Ordinal)) && off == 0 && standLow >= -.02f && standHigh <= .06f && gripStandFollow <= .01f && again >= T.PinchAgain - .05,
                  (crabPawn == null ? "no stand-in" : crabPawn.Carries.Count + " steps hung, " + standSets + " set down (" + string.Join("; ", downs) + "), " + crabPawn.Launches.Count + " thrown") + "; shut on it: " + Shuts(standShuts) + "; " + string.Join("; ", gripStandNotes)
                      + "; it hung at most " + F(gripStandFollow) + " m from where the claw hangs it (read at the physics' last step); nobody caught again sooner than " + (double.IsInfinity(again) ? "- (nobody was)" : F(again) + " s after") + "; all crabs: " + strikes + " strikes, "
                      + catches + " caught, " + misses + " missed, " + carried + " steps carried, " + sets + " set down, " + lost + " lost; " + string.Join("; ", gripNotes));
            var realShuts = gripShuts.FindAll(x => crabRealOne != null && ReferenceEquals(x.one, crabRealOne));
            var over = crabCatches.FindAll(x => x.Over && x.Who == "the real pawn");
            Check("P16c the same with a real pawn (RagdollPawn, 4.5 m out, crab 2, physics " + F(1f / Time.fixedDeltaTime) + " Hz): every shut within " + F(GripStandR) + " m of its middle, its skin there at most " + F(RealGirthMost) + " m out; from " + F(CrabGrip.AlignT)
                  + " s after it until it is let go its hips within " + F(RealFollowMost) + " m of where the claw hangs them and its neck in the jaws (" + F(CrabGrip.GripR) + " m across, " + F(CrabGrip.NeckHalf) + " m along), leaning at most " + F(RealLeanMost) + " deg, at most " + F(RealDigMost)
                  + " m into the crab; it goes up and down as often as the claw, is set down on the sand clear of everything, and stands there a second later",
                  crabReal != null && realShuts.Count >= 1 && realShuts.TrueForAll(x => x.off <= GripStandR) && over.Count >= 1 && over.TrueForAll(x => x.Faults().Count == 0) && !float.IsNaN(crabRealShutGirth) && crabRealShutGirth <= RealGirthMost,
                  crabReal == null ? "no real pawn" : realShuts.Count + " shut: " + Shuts(realShuts) + "; its skin where the jaws shut at most " + (float.IsNaN(crabRealShutGirth) ? "(not seen)" : F(crabRealShutGirth) + " m") + " out; " + over.Count + " followed to the end: "
                      + string.Join(" | ", over.ConvertAll(x => x.Text())) + "; " + string.Join("; ", crabRealNotes));
            // 12-22 3rd: pawns running at the file (crab 3)
            var runOn = crabRunners.Find(x => x.Mode == "run");
            var runBack = crabRunners.Find(x => x.Mode == "dodge");
            Check("P16d real pawns running at the file (crab 3's right claw's lane, a run): judged at their neck (their chest and head bodies): the one running on caught, shaken and set down as P16c has it, the one turning back 0.2 s into the strike missed (physics "
                  + F(1f / Time.fixedDeltaTime) + " Hz)",
                  crabRunSamples >= 20 && runOn != null && runOn.Caught && runOn.Catch != null && runOn.Catch.Over && runOn.Catch.Faults().Count == 0 && runBack != null && !double.IsNaN(runBack.ShutAt) && !runBack.Caught,
                  CrabRunSummary() + "; " + string.Join("; ", crabRunNotes) + "; " + string.Join(" | ", crabCatches.FindAll(x => x.Who != "the real pawn").ConvertAll(x => x.Who + ": " + (x.Over ? x.Text() : "not followed to its end"))));
            var placedNotes = new List<string>();
            foreach (var cm in placed.GetComponentsInChildren<CrabMotion>()) placedNotes.Add("crab " + cm.Index + " set " + F(cm.SetTurn) + " deg, " + F(cm.SetOff) + " m");
            Check("P16b the claws' bones are where the grip table has them (dactyl and propodus heads, every grip clip drawn without a blend; the arm's raise and the shake's push and slant counted), within 5 cm",
                  gripBoneSamples >= 20 && gripBoneOff <= .05f,
                  gripBoneSamples + " samples, the most " + F(gripBoneOff) + " m (" + gripBoneWorst + "), the arm raised at most " + F(gripBoneRaise) + " deg; the models onto the table's frame: " + string.Join(", ", placedNotes));
            // how the crabs move: feet that stand, and nothing that jumps
            var most = new float[2, 5, 3];
            var when = new string[2, 5, 3];
            var slid = new float[2];
            var slidWhen = new[] { "", "" };
            var down = new[] { int.MaxValue, int.MaxValue };
            var downWhen = new[] { "", "" };
            int frames = 0, acting = 0, steps = 0;
            foreach (var g in crabGauges)
            {
                frames += g.Frames;
                acting += g.Acting;
                steps += g.OwnSteps;
                for (int a = 0; a < 2; a++)
                {
                    if (g.Down[a] < down[a]) { down[a] = g.Down[a]; downWhen[a] = g.DownWhen[a]; }
                    if (g.Slid[a] > slid[a]) { slid[a] = g.Slid[a]; slidWhen[a] = g.SlidWhen[a]; }
                    for (int i = 0; i < 5; i++)
                        for (int k = 0; k < 3; k++)
                            if (g.Most[a, i, k] > most[a, i, k]) { most[a, i, k] = g.Most[a, i, k]; when[a, i, k] = g.When[a, i, k]; }
                }
            }
            for (int i = 0; i < 5; i++)
                Log("      " + CrabGauge.Groups[i] + ": in its acts at most " + F(most[1, i, 0]) + " m/s (" + when[1, i, 0] + "), " + F(most[1, i, 1]) + " deg/s (" + when[1, i, 1] + "), " + F(most[1, i, 2]) + " m/s from one frame to the next (" + when[1, i, 2] + "); walking "
                    + F(most[0, i, 0]) + " m/s, " + F(most[0, i, 1]) + " deg/s, " + F(most[0, i, 2]) + " m/s (" + when[0, i, 2] + ")");
            Check("P16e a crab's feet stay where they stand while it strikes, lifts, shakes, sets down, backs away and walks: a foot on the sand goes at most " + F(FootMost) + " m along it before it is up again; at least " + StandLeast + " stand at any moment",
                  acting >= 100 && slid[1] <= FootMost && slid[0] <= FootMost && down[0] >= StandLeast && down[1] >= StandLeast,
                  acting + " of " + frames + " frames in its acts: at most " + F(slid[1]) + " m (" + slidWhen[1] + "), at least " + down[1] + " feet on the sand (" + downWhen[1] + "), " + steps + " steps by themselves; walking " + F(slid[0]) + " m (" + slidWhen[0] + "), at least " + down[0] + " (" + downWhen[0] + ")");
            bool jumps = false;
            for (int a = 0; a < 2; a++) for (int i = 0; i < 5; i++) jumps |= most[a, i, 2] > CrabJumpMost[i];
            var jumped = new List<string>();
            for (int i = 0; i < 5; i++)
            {
                int a = most[1, i, 2] >= most[0, i, 2] ? 1 : 0;
                jumped.Add(CrabGauge.Groups[i] + " " + F(most[a, i, 2]) + " of " + F(CrabJumpMost[i]) + " m/s (" + when[a, i, 2] + ")");
            }
            Check("P16f nothing of a crab jumps: no bone's speed changes from one frame to the next by more than its quickest motion asks for", acting >= 100 && !jumps, string.Join("; ", jumped));
            CrabLinksJudge();
            CrabCrossJudge();
            Check("P17 nobody is gripped where no claw shuts: 0.85 m behind the file's line (inside the old pinch box) and beside the file; and nobody slips from a claw",
                  !gripShuts.Exists(x => ReferenceEquals(x.one, onFile) || ReferenceEquals(x.one, offFile)) && lost == 0 && gripShuts.Count == catches && onFile.Launches.Count == 0 && offFile.Launches.Count == 0,
                  catches + " caught in all, " + gripShuts.Count + " seen, " + lost + " lost; thrown behind: " + Launches(onFile) + "; beside: " + Launches(offFile));
        }
    }
}
