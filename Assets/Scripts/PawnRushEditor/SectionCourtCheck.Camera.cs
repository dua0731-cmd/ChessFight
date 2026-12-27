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
    //   pulled in from one frame to the next and within a tenth of a second, how long it stood within 3.5 m, what its step
    //   costs. Pictures: camera_<pair>_<way>.jpg, one every 0.35 s, as the player sees it.
    // A pass says that nothing jumps as it did (6.3 m to 0.7 m in a frame, at the gate's unseen team barrier). How it feels
    // is for a person.
    public static partial class SectionCourtCheck
    {
        static readonly FieldInfo YawField = Of("yaw"), DistanceField = Of("distance"), FocusField = Of("focus");
        static readonly MethodInfo CameraStep = typeof(OrbitCamera).GetMethod("LateUpdate", BindingFlags.Instance | BindingFlags.NonPublic);
        // The most it may be pulled in from one frame to the next and within a tenth of a second, and the least it may stand off
        // (m): out of a team's door, where only a wall's corner comes between, and over a section's exit, where 2-6 ends in a
        // maze of pictures and 1-3 in shut gates. Reckoned outside Unity the doors give 0.4, 1.1 and 2.2 (before R1127 ⑦: 5.8,
        // 5.8 and 0.6).
        const float DoorFrame = .8f, DoorTenth = 1.8f, DoorOff = 1.5f, ExitFrame = 1.6f, ExitTenth = 3.2f, ExitOff = .6f;
        // A frame longer than this is a hitch of the PC's: what the camera did in it is not told as one frame's doing (s).
        const float Hitch = .025f;

        static FieldInfo Of(string field) => typeof(OrbitCamera).GetField(field, BindingFlags.Instance | BindingFlags.NonPublic);

        // What one ride showed of the camera, frame by frame.
        sealed class Reel
        {
            readonly List<float> time = new List<float>(), off = new List<float>();
            double cost, costMost;
            public float Least { get; private set; } = float.MaxValue;
            public float InFrame { get; private set; }
            public float InTenth { get; private set; }
            float near;
            int hitches;
            public float Seconds => time.Count > 0 ? time[time.Count - 1] : 0f;
            public string where = "", end = "";

            // Whether this frame is the nearest one so far.
            public bool Add(float dt, float distance, double ms)
            {
                float now = Seconds + dt;
                if (dt > Hitch) hitches++;
                else if (off.Count > 0) InFrame = Mathf.Max(InFrame, off[off.Count - 1] - distance);
                for (int i = off.Count - 1; i >= 0 && time[i] >= now - .1f; i--) InTenth = Mathf.Max(InTenth, off[i] - distance);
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
                " m, in 0.1 s " + F(InTenth) + " m, within 3.5 m " + F(near) + " s of " + F(Seconds) + " s; " + off.Count + " frames (" + hitches + " over 25 ms), the camera's step " +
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
                Steps(pair, into);
                yield return Look(pair, "into the court", Teams.White, into, false);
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

            // R1200: the aim point behind and above a piece that runs down steps (it comes after the piece), every 5 cm of the way
            // and in a dozen lags: where it stands in the clear, nothing may cut the leg to it (OrbitCamera.HeadShare). By the
            // rides alone it was seen in two of eleven, as the frames fell.
            void Steps(string pair, List<Vector3> way)
            {
                const float Radius = .2f, Head = .6f;
                var hits = new RaycastHit[32];
                var found = new Collider[8];
                int looked = 0, straight = 0, cut = 0;
                string where = "";
                float length = ProgressPath.Length(way);
                for (float d = 1f; d < length; d += .05f)
                {
                    var at = PointAt(way, d);
                    var on = at - PointAt(way, d - .3f);
                    on.y = 0f;
                    if (on.sqrMagnitude < 1e-4f || !Physics.Raycast(at + Vector3.up * 1.2f, Vector3.down, out var floor, 3f, ~0, QueryTriggerInteraction.Ignore)) continue;
                    var body = floor.point + Vector3.up * CameraSight.FeetBelow;
                    foreach (float behind in new[] { .15f, .3f, .45f, .6f })
                        foreach (float above in new[] { 0f, .25f, .5f })
                        {
                            var aim = body + Vector3.up * (Head + above) - on.normalized * behind;
                            if (Physics.OverlapSphereNonAlloc(aim, Radius, found, ~0, QueryTriggerInteraction.Ignore) > 0 || CameraSolids.Touches(aim, Radius)) continue;
                            looked++;
                            if (OrbitCamera.Free(body, (aim - body).normalized, (aim - body).magnitude, Radius, null, hits) < (aim - body).magnitude) straight++;
                            if (OrbitCamera.HeadShare(body, aim, Radius, null, hits, found) >= 1f) continue;
                            cut++;
                            if (where == "") where = ", first at " + L(floor.point).ToString("F2");
                        }
                }
                Check("C9 " + pair + " aim point over the steps", looked > 0 && cut == 0, cut + " of " + looked + " cut" + where + " (" + straight + " by the straight line alone)");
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
                if (twice) Log("      without the look ahead: " + without);
                Together("camera_" + pair + "_" + what.Replace(' ', '_'), seen, 6, small.width, small.height);
            }

            // A pawn runs `way` to its end with the follow camera behind it, turned as a player turns it: to the way a few
            // metres on, a little late, no quicker than a hand. The camera's step is called here, the frame's physics done, so
            // that it can be timed and read at once.
            IEnumerator Ride(Reel reel, int team, List<Vector3> way, List<Color32[]> seen)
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
                float length = ProgressPath.Length(way), along = 0f, yaw = orbit.Yaw, still = 0f, jump = 0f, picture = 0f;
                while (reel.Seconds < 30f)
                {
                    yield return null;
                    float dt = Time.unscaledDeltaTime;
                    var at = pawn.hips.position;
                    along = Nearest(way, along, at);
                    if (along > length - .4f) break;
                    if (at.y < PointAt(way, along).y - 2.5f) { reel.end = "; fell at " + L(at).ToString("F1"); break; }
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
                    if (reel.Add(dt, Vector3.Distance(eye.transform.position, aim), clock.Elapsed.TotalMilliseconds))
                        reel.where = " at " + L(at).ToString("F1") + " before " + Stopper(aim, pawn.go.transform);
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
                var hit = Physics.SphereCastAll(aim, .2f, -eye.transform.forward, 6f, ~0, QueryTriggerInteraction.Ignore)
                    .Where(h => h.distance > 0f && OrbitCamera.Stops(h.collider, own)).OrderBy(h => h.distance).FirstOrDefault();
                if (hit.collider == null) return "a model's shape or nothing";
                var parent = hit.collider.transform.parent;
                return (parent != null ? parent.name + "/" : "") + hit.collider.name + " (" + F(hit.distance) + " m)";
            }
        }
    }
}
#endif
