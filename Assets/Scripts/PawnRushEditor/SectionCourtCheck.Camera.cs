#if CF_URP
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using ChessFight.Game;
using ChessFight.Gameplay;
using UnityEngine;

namespace ChessFight.PawnRush.Editor
{
    // C9 (R1127 ⑦; the user, 12-26: "미니게임 구간에서 다음 장애물 코스로 넘어갈 때 카메라가 급격히 줌 인되는 버그가 있어. 프리팹과
    // 프리팹 사이의 경계에서 발생하는 것 같아"): the game's own follow camera behind the player pawn where one prefab ends and
    // the next begins - out of the obstacle section into the mini-game's court, out of either team's door into the next
    // section, and back in by the door, as in the user's film. With -courtCamera it is the only thing looked at, in twelve
    // rounds that hold every section with a court, every mini-game and every section after one.
    //   Each way on twice: as the game is, and with the camera's look ahead off (CameraForesight).
    //   Told: how near the camera came to its aim point (it stands 6 m off) and what it stopped at there, the most it was
    //   pulled in from one frame to the next and within a tenth of a second, the most it went up or down in a frame, how long
    //   it stood within 3.5 m, what its step costs. Where it is pulled in a metre in one frame, frame by frame what the pawn
    //   and the camera did and what stood between. Pictures: camera_<pair>_<way>.jpg, one every 0.35 s, as the player sees it.
    // A pass says that nothing jumps as it did (6.3 m to 0.7 m in a frame, at the gate's unseen team barrier). How it feels
    // is for a person.
    public static partial class SectionCourtCheck
    {
        static readonly FieldInfo YawField = Of("yaw"), DistanceField = Of("distance"), FocusField = Of("focus");
        static readonly MethodInfo CameraStep = typeof(OrbitCamera).GetMethod("LateUpdate", BindingFlags.Instance | BindingFlags.NonPublic);
        // What the trace of a pull tells of the camera (Frame, Met), by its fields' names.
        static readonly FieldInfo HeadField = Of("headShare"), TrailField = Of("trailShare"), SideField = Of("shoulderShare"), OverField = Of("shoulder"),
            ShownField = Of("shown"), HeldField = Of("held"), AllowedField = Of("lastAllowed"), HiddenField = Of("hideTime"), FallField = Of("fall");
        static readonly FieldInfo ShellScene = typeof(CameraSolids).GetField("physics", BindingFlags.Static | BindingFlags.NonPublic);
        // Pulled in this much (m), a ride tells how it came to it: the frames before and after, and what stood between.
        const float Told = 1f, ToldTenth = 1.5f;   // (from one frame to the next, within a tenth of a second)
        const int ToldBefore = 14, ToldAfter = 5;
        // The most it may be pulled in from one frame to the next and within a tenth of a second, and the least it may stand off
        // (m): out of a team's door, where only a wall's corner comes between, and over a section's exit, where 2-6 ends in a
        // maze of pictures and 1-3 in shut gates. Reckoned outside Unity the doors give 0.4, 1.1 and 2.2 (before R1127 ⑦: 5.8,
        // 5.8 and 0.6).
        const float DoorFrame = .8f, DoorTenth = 1.8f, DoorOff = 1.5f, ExitFrame = 1.6f, ExitTenth = 3.2f, ExitOff = .6f;
        // A frame longer than this is a hitch of the PC's: what the camera did in it is not told as one frame's doing (s).
        const float Hitch = .025f;
        // A ride ends where the pawn is this far under its way (m): it ran off what the next section begins with. What the camera does
        // then is C10's to tell (12-28: a pawn in the chapel's font was read as a jolt at the door before it).
        const float OffItsWay = 1.5f;

        static FieldInfo Of(string field) => typeof(OrbitCamera).GetField(field, BindingFlags.Instance | BindingFlags.NonPublic);

        // What one ride showed of the camera, frame by frame.
        sealed class Reel
        {
            readonly List<float> time = new List<float>(), off = new List<float>();
            float height;
            double cost, costMost;
            public float Least { get; private set; } = float.MaxValue;
            public float InFrame { get; private set; }
            public float InTenth { get; private set; }
            float near, hop, tenthAt;
            int hitches;
            public float Seconds => time.Count > 0 ? time[time.Count - 1] : 0f;
            public string where = "", end = "";
            public readonly List<string> told = new List<string>();

            // Whether this frame is the nearest one so far.
            public bool Add(float dt, float distance, float eyeHeight, double ms)
            {
                float now = Seconds + dt;
                if (dt > Hitch) hitches++;
                else if (off.Count > 0)
                {
                    InFrame = Mathf.Max(InFrame, off[off.Count - 1] - distance);
                    hop = Mathf.Max(hop, Mathf.Abs(eyeHeight - height));
                }
                height = eyeHeight;
                for (int i = off.Count - 1; i >= 0 && time[i] >= now - .1f; i--)
                    if (off[i] - distance > InTenth) { InTenth = off[i] - distance; tenthAt = now; }
                time.Add(now);
                off.Add(distance);
                if (distance < 3.5f) near += dt;
                cost += ms;
                costMost = Math.Max(costMost, ms);
                if (distance >= Least) return false;
                Least = distance;
                return true;
            }

            public bool Calm(bool door) => off.Count > 0 && InFrame <= (door ? DoorFrame : ExitFrame) && InTenth <= (door ? DoorTenth : ExitTenth) &&
                Least >= (door ? DoorOff : ExitOff);

            public override string ToString() => off.Count == 0 ? "no frame" + end : "nearest " + F(Least) + " m" + where + ", most in a frame " + F(InFrame) +
                " m, in 0.1 s " + F(InTenth) + " m" + (InTenth > .5f ? " at " + F(tenthAt) + " s" : "") + ", up or down in a frame " + F(hop) + " m, within 3.5 m " + F(near) + " s of " + F(Seconds) + " s; " + off.Count + " frames (" + hitches +
                " over 25 ms), the camera's step " +
                (cost / off.Count).ToString("0.000") + " ms, most " + F(costMost) + end;
        }

        sealed partial class Runner
        {
            // Every section with a court, every mini-game and every section after one, each as often as its row goes round.
            IEnumerator Seams(PawnRushSectionSet set, string[] sections, string[] games)
            {
                int done = 0;
                foreach (int slot in new[] { 0, 2 })
                {
                    GameObject[] before = set[slot].prefabs.Concat(set[slot].drafts).Where(p => p != null && p.GetComponent<SectionCourt>() != null).ToArray(),
                        kinds = set[slot + 1].prefabs.Where(p => p != null).ToArray(),
                        after = set[slot + 2].prefabs.Concat(set[slot + 2].drafts).Where(p => p != null).ToArray();
                    for (int i = 0; i < Mathf.Max(before.Length, kinds.Length, after.Length); i++)
                    {
                        GameObject section = before[i % before.Length], game = kinds[i % kinds.Length], next = after[i % after.Length];
                        if (sections.Length > 0 && !sections.Contains(Short(section)) || games.Length > 0 && !games.Contains(Short(game))) continue;
                        string pair = Short(section) + "_" + Short(game) + "_" + Short(next);
                        yield return Safely("C0 " + pair, Seam(pair, slot, section, game, next));
                        CameraForesight.Enabled = true;
                        done++;
                        yield return Clear();
                    }
                }
                Check("C0 rounds", done > 0, done + " looked at");
            }

            IEnumerator Seam(string pair, int slot, GameObject section, GameObject game, GameObject next)
            {
                red.Clear();
                yield return Build(slot, section, game, next);
                yield return Shells(pair);
                // the section's last 10 m, over its exit and 12 m of the mini-game's own way
                var into = Tail(10f);
                into.AddRange(First(Game, Teams.White, 12f));
                // (three times: how the pawn's feet meet the last steps differs from run to run, and what jumped there did on some only)
                for (int i = 0; i < 3; i++) yield return Look(pair, "into the court" + (i > 0 ? " " + (i + 1) : ""), Teams.White, into, false, i == 0);
                var stations = Game.GetComponent<MiniGameSection>().Stations.Where(s => s != null).ToArray();
                yield return OpenDoors(stations);
                foreach (var station in stations)
                {
                    // from before the team's door through it, the way on, and 12 m of the next section's own
                    var on = On(station);
                    if (round.Sections.Count > 2)
                    {
                        on.RemoveAt(on.Count - 1);
                        on.AddRange(First(round.Sections[2], station.Team, 12f));
                    }
                    string door = station.Team == Teams.White ? "the white door" : "the black door";
                    yield return Look(pair, "from " + door + " on", station.Team, on, true);
                    yield return Look(pair, "back in by " + door, station.Team, BackIn(station), true, false);
                }
                Check("C1 " + pair, red.Count == 0, red.Count == 0 ? "no error" : red.Count + " errors: " + string.Join(" | ", red.Take(4)));
            }

            // The models the camera stops at are ready a few seconds after a section stands (CameraShells), in a match long before
            // anyone gets here.
            IEnumerator Shells(string pair)
            {
                float since = Time.unscaledTime;
                var all = round.GetComponentsInChildren<CameraShells>(true);
                while (Time.unscaledTime - since < 40f && all.Any(s => s != null && s.isActiveAndEnabled && !s.Done)) yield return null;
                var stone = all.FirstOrDefault(s => s.name == SectionCourtKit.StoneName);
                Check("C9 " + pair + " stone", stone != null && stone.Done && stone.Made > 0, (stone == null ? "none" : stone.Made + " shells, " + stone.Triangles + " triangles, " +
                    stone.Flush + " models flat on their boxes") + ", ready after " + F(Time.unscaledTime - since) + " s");
            }

            // The first metres of a section's own way.
            static List<Vector3> First(PawnRushSection section, int team, float metres)
            {
                var path = section.GetComponentInChildren<ProgressPath>(true);
                var way = path != null ? path.World(team) : null;
                var first = new List<Vector3>();
                if (way == null || way.Count < 2)
                {
                    first.Add(section.EntryWorld.position + section.EntryWorld.rotation * new Vector3(0f, 0f, metres));
                    return first;
                }
                for (int i = 1; i < way.Count && metres > 0f; i++)
                {
                    float leg = Vector3.Distance(way[i - 1], way[i]);
                    if (leg < .05f) continue;
                    first.Add(Vector3.Lerp(way[i - 1], way[i], Mathf.Min(1f, metres / leg)));
                    metres -= leg;
                }
                return first;
            }

            // From 5 m into the passage back through a team's door, and on into the mini-game until the camera is through it too.
            List<Vector3> BackIn(MissionStation station)
            {
                const float Room = 7f;
                var back = On(station);
                back.Reverse();
                float door = L(station.Gate.transform.position).z;
                var route = Game.GetComponentInChildren<ProgressPath>(true);
                var inside = route != null ? route.World(station.Team).Where(p => L(p).z < door - 2f && L(p).z > door - Room).Reverse().ToList() : new List<Vector3>();
                if (inside.Count == 0) inside.Add(W(L(back[back.Count - 1]).x, 0f, door - Room + 1f));
                back.AddRange(inside);
                return back;
            }

            // One way as the game is, and (`twice`) once more without the look ahead.
            IEnumerator Look(string pair, string what, int team, List<Vector3> way, bool door, bool twice = true)
            {
                Reel with = new Reel(), without = new Reel();
                var seen = new List<Color32[]>();
                CameraForesight.Enabled = true;
                yield return Ride(with, team, way, seen);
                if (twice)
                {
                    CameraForesight.Enabled = false;
                    yield return Ride(without, team, way, null);
                    CameraForesight.Enabled = true;
                }
                Check("C9 " + pair + " " + what, with.Calm(door), with.ToString());
                foreach (string line in with.told) Log("         " + line);
                if (twice) Log("      without the look ahead: " + without);
                foreach (string line in without.told) Log("         " + line);
                Together("camera_" + pair + "_" + what.Replace(' ', '_'), seen, 6, small.width, small.height);
            }

            // A pawn runs `way` to its end with the follow camera behind it, turned as a player turns it: to the way a few
            // metres on, a little late, no quicker than a hand. The camera's step is called here, the frame's physics done, so
            // that it can be timed and read at once. With a `film` the game goes on by its fixed step (R1192).
            IEnumerator Ride(Reel reel, int team, List<Vector3> way, List<Color32[]> seen, Film film = null)
            {
                const float Ahead = 5f, Lag = .22f, TurnMost = 260f, Cut = 1f, Every = .35f;
                Time.timeScale = 1f;
                Application.targetFrameRate = 60;
                var pawn = Put(way[0], way[1] - way[0], team);
                yield return new WaitForSeconds(.6f);
                float lens = eye.nearClipPlane;
                eye.fieldOfView = 60f;
                var orbit = eye.gameObject.AddComponent<OrbitCamera>();
                orbit.enabled = false;
                orbit.UseRoundNumbers();
                orbit.Follow(pawn.driver.FollowTarget, pawn.go.transform, way[1] - way[0]);
                DistanceField.SetValue(orbit, 6f);   // (not the distance chosen in this PC's settings)
                var step = (Action)CameraStep.CreateDelegate(typeof(Action), orbit);
                var clock = new Stopwatch();
                var body = Ragdoll(pawn);
                var lately = new Queue<string>();
                float stood = 0f;   // how far off the camera was the frame before
                int after = 0;
                float length = ProgressPath.Length(way), along = 0f, yaw = orbit.Yaw, still = 0f, jump = 0f, picture = 0f;
                if (film != null)
                {
                    Time.captureDeltaTime = Film.Step;
                    for (int i = 0; i < 12; i++) { step(); film.Settle(); yield return null; }
                    ZoneLight.Instant = false;   // (from here on a place's light comes and goes as in the game)
                }
                while (reel.Seconds < 30f)
                {
                    yield return null;
                    float dt = film != null ? Film.Step : Time.unscaledDeltaTime;
                    var at = pawn.hips.position;
                    along = Nearest(way, along, at);
                    if (along > length - .4f) break;
                    if (at.y < PointAt(way, along).y - OffItsWay) { reel.end = "; fell at " + L(at).ToString("F1"); break; }
                    // on, and with a jump where something holds it up (Run)
                    var speed = pawn.hips.linearVelocity;
                    speed.y = 0f;
                    still = reel.Seconds > 1f && speed.magnitude < .7f ? still + dt : 0f;
                    if (still > .4f) { still = 0f; jump = .1f; }
                    jump -= dt;
                    var to = PointAt(way, Mathf.Min(length, along + Cut)) - at;
                    to.y = 0f;
                    pawn.driver.SetCommand(new CharacterCommand { Move = to.normalized, Sprint = true, Jump = jump > 0f });
                    var look = PointAt(way, Mathf.Min(length, along + Ahead)) - at;
                    look.y = 0f;
                    if (look.magnitude > .5f)
                        yaw += Mathf.Clamp(Mathf.DeltaAngle(yaw, Mathf.Atan2(look.x, look.z) * Mathf.Rad2Deg) * (1f - Mathf.Exp(-dt / Lag)), -TurnMost * dt, TurnMost * dt);
                    YawField.SetValue(orbit, yaw);
                    clock.Restart();
                    step();
                    clock.Stop();
                    var aim = (Vector3)FocusField.GetValue(orbit);
                    float off = Vector3.Distance(eye.transform.position, aim);
                    if (reel.Add(dt, off, eye.transform.position.y, clock.Elapsed.TotalMilliseconds))
                        reel.where = " at " + L(at).ToString("F1") + " before " + Stopper(aim, pawn.go.transform);
                    string now = Frame(reel.Seconds, orbit, pawn, body, aim, off);
                    if (after > 0) { reel.told.Add(now); after--; }
                    else lately.Enqueue(now);
                    if (reel.told.Count == 0 && (stood - off > Told || reel.InTenth > ToldTenth))
                    {
                        reel.told.AddRange(lately);
                        reel.told.Add("then met " + Met(orbit, pawn, aim, stood));
                        after = ToldAfter;
                    }
                    if (lately.Count > ToldBefore) lately.Dequeue();
                    stood = off;
                    film?.Add();
                    if (seen == null || reel.Seconds < picture) continue;
                    picture = reel.Seconds + Every;
                    Draw(small);
                    Read(small, smallRead);
                    seen.Add(smallRead.GetPixels32());
                }
                if (reel.Seconds >= 30f) reel.end = "; still at " + L(pawn.hips.position).ToString("F1") + " after 30 s";
                DestroyImmediate(orbit);
                eye.nearClipPlane = lens;
                Destroy(pawn.go);
                Application.targetFrameRate = -1;
                Time.captureDeltaTime = 0f;
            }

            // Metres along a way to where someone is, looked for from where they were and up to 3 m on.
            static float Nearest(List<Vector3> way, float from, Vector3 at)
            {
                float best = float.MaxValue, found = from;
                for (float d = from; d < from + 3f; d += .1f)
                {
                    var off = PointAt(way, d) - at;
                    off.y = 0f;
                    if (off.sqrMagnitude >= best) continue;
                    best = off.sqrMagnitude;
                    found = d;
                }
                return found;
            }

            // The first thing straight back from the aim point that the camera stops at.
            string Stopper(Vector3 aim, Transform own)
            {
                string first = Ball(aim, -eye.transform.forward, 6f, own);
                return first.Length > 0 ? first : "nothing on that line";
            }

            // The nearest thing a ball of the camera's size meets on its way, a collider of the game's or a model's camera shell.
            static string Ball(Vector3 from, Vector3 dir, float reach, Transform own)
            {
                float best = float.MaxValue;
                string name = "";
                if (reach < .001f) return name;
                foreach (var h in Physics.SphereCastAll(from, .2f, dir, reach, ~0, QueryTriggerInteraction.Ignore))
                    if (h.distance > 0f && h.distance < best && OrbitCamera.Stops(h.collider, own))
                    {
                        best = h.distance;
                        name = Called(h.collider.transform);
                    }
                int n = CameraSolids.Count > 0 ? ((PhysicsScene)ShellScene.GetValue(null)).SphereCast(from, .2f, dir, shellHits, reach, ~0, QueryTriggerInteraction.Ignore) : 0;
                for (int i = 0; i < n; i++)
                    if (shellHits[i].distance > 0f && shellHits[i].distance < best)
                    {
                        best = shellHits[i].distance;
                        var model = CameraSolids.SourceOf(shellHits[i].collider);
                        name = "shell of " + (model != null ? Called(model) : "a model that is gone");
                    }
                return name.Length > 0 ? name + " (" + F(best) + " m)" : name;
            }

            static readonly RaycastHit[] shellHits = new RaycastHit[16];

            static string Called(Transform t) => (t.parent != null ? t.parent.name + "/" : "") + t.name;

            // The ragdoll of a pawn (this assembly does not know its type, Put).
            static MonoBehaviour Ragdoll(Pawn pawn) =>
                pawn.go.GetComponentsInChildren<MonoBehaviour>(true).FirstOrDefault(c => c != null && c.GetType().GetProperty("PawnRushPhysics") != null);

            // One frame of a ride: the pawn, the point the camera follows and its aim point over it, and the camera's own numbers.
            string Frame(float time, OrbitCamera orbit, Pawn pawn, MonoBehaviour ragdoll, Vector3 aim, float off)
            {
                object Of(string property) => ragdoll != null ? ragdoll.GetType().GetProperty(property)?.GetValue(ragdoll) : null;
                string N(FieldInfo field) => F((float)field.GetValue(orbit));
                return F(time) + " s: pawn " + L(pawn.hips.position).ToString("F2") + " " + Of("State") + (Of("Grounded") is true ? " on the floor" : " in the air") + ", followed at " +
                    L(Steady(pawn)).ToString("F2") + ", aim " + L(aim).ToString("F2") + " (up to it " + N(HeadField) + ", back " + N(TrailField) + ", aside " + N(SideField) + "); may stand " + N(AllowedField) +
                    ", held " + N(HeldField) + ", stands " + N(ShownField) + ", hidden " + N(HiddenField) + " s; " + F(off) + " m off" +
                    (FallField.GetValue(orbit) is CameraFall fall && fall.Active ? (fall.Falling ? ", falling" : ", landed") + (fall.Held ? ", kept up" : "") + ", " + Seen(pawn) : "");
            }

            // How far the view looks down, and how far under its middle the pawn is (degrees; the picture ends at 30).
            string Seen(Pawn pawn)
            {
                var p = eye.transform.InverseTransformPoint(Steady(pawn));
                return "looks " + F(Mathf.DeltaAngle(0f, eye.transform.eulerAngles.x)) + " deg down, the pawn " + F(Mathf.Atan2(-p.y, p.z) * Mathf.Rad2Deg) + " under that";
            }

            static Vector3 Steady(Pawn pawn) => OrbitCamera.SteadyPoint?.Invoke(pawn.driver.FollowTarget) ?? pawn.driver.FollowTarget.position;

            // What stands in the way this frame: over the legs from the pawn to where the boom begins, on the boom, and on the six
            // lines to the pawn from where the camera stood the frame before (CameraSight).
            string Met(OrbitCamera orbit, Pawn pawn, Vector3 aim, float stood)
            {
                var own = pawn.go.transform;
                Vector3 body = Steady(pawn), right = eye.transform.right, way = aim - body, up = new Vector3(0f, way.y, 0f), pivot = orbit.PulledFrom, back = eye.transform.position - pivot;
                back = back.magnitude > .05f ? back.normalized : -eye.transform.forward;   // (the view may be turned down on its own: CameraFall)
                float over = (float)OverField.GetValue(orbit);
                var from = pivot + back * stood;
                string Or(string what) => what.Length > 0 ? what : "nothing";
                string text = "to the aim point: " + Or(Ball(body, way.normalized, way.magnitude, own)) + "; up: " + Or(Ball(body, up.normalized, up.magnitude, own)) +
                    "; aside: " + Or(Ball(pivot - right * (over * (float)SideField.GetValue(orbit)), right, over, own)) +
                    "; back: " + Or(Ball(pivot, back, 6f, own)) + "; from " + L(from).ToString("F2") + " where it stood: " +
                    Or(CameraSight.Fault(pivot, from, .2f, body, right, own, new Collider[8])) + "; before the pawn:";
                foreach (var mark in new[] { new Vector2(0f, .45f), new Vector2(0f, .25f), new Vector2(0f, .05f), new Vector2(0f, -.17f), new Vector2(-.2f, .25f), new Vector2(.2f, .25f) })
                {
                    var line = body + right * mark.x + Vector3.up * mark.y - from;
                    var names = Physics.RaycastAll(from, line.normalized, line.magnitude - .05f, ~0, QueryTriggerInteraction.Ignore)
                        .Where(h => OrbitCamera.Stops(h.collider, own)).Select(h => Called(h.collider.transform)).Distinct().ToList();
                    int n = CameraSolids.All(from, line.normalized, line.magnitude - .05f, shellHits);
                    for (int i = 0; i < n; i++) names.Add("shell of " + (CameraSolids.SourceOf(shellHits[i].collider) is Transform model ? Called(model) : "?"));
                    text += " [" + F(mark.x) + " " + F(mark.y) + "] " + (names.Count > 0 ? string.Join(" + ", names) : "clear") + ";";
                }
                return text;
            }
        }
    }
}
#endif
