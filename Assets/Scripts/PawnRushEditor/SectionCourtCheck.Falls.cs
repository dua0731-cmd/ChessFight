#if CF_URP
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using ChessFight.Game;
using ChessFight.Gameplay;
using UnityEngine;

namespace ChessFight.PawnRush.Editor
{
    // C10 (R1127 ⑦, 12-27): the game's own follow camera behind the player pawn that runs or jumps off the edge of what it stands on, in
    // every obstacle section, the final room too (CameraFall). With -courtFalls it is the only thing looked at.
    //   Where: every 1.5 m of white's way, ahead and to either side, wherever a few steps end over something more than 1.6 m further
    //   down; of those a handful, spread over the section. Each one twice: as the game is, and with the camera as it was before
    //   (CameraFall.Enabled off: it goes down after the piece at once).
    //   Told: how deep the pawn fell, the most the camera was pulled in from one frame to the next and within a tenth of a second (12-28:
    //   half a metre a frame, six frames running, is 3 m), the most its eye went from one frame to the next, how near it came to its
    //   aim point (it stands 6 m off) and how long the pawn was out of the picture. Where the view goes over to a pawn that has landed
    //   under something in one frame - a cut, meant so - that frame is told as such and is no zoom. Pictures:
    //   falls_<section>.jpg, two rows a fall (as the game is, as before), one every 0.3 s from the edge on.
    // The game goes by a fixed step here, so that no frame is a hitch of the PC's. A fall into a kill volume is looked at until the pawn
    // would be put back; any other for 2 s after it has landed, the pawn standing there and running on by turns.
    // Reckoned outside Unity, 641 falls: pulled in over a metre in one frame 173 before, 6 now. How it feels is for a person.
    public static partial class SectionCourtCheck
    {
        static readonly MethodInfo PutBack = typeof(OrbitCamera).GetMethod("OnPutBack", BindingFlags.Instance | BindingFlags.NonPublic);
        // The most of the falls that may still be pulled in over Told in one frame: walls and shelves right beside the camera. The frames of
        // a fall are told where that happens first, or a leap of the eye over LeapTold (m), or the pawn is out of the picture for LostTold (s).
        // The view has gone over to the pawn where its aim point goes further than OverStep in a frame (m; a fall is under half of that).
        const float FallsLeft = .08f, LeapTold = 2f, LostTold = .5f, OverStep = 1f, FastTenth = 2f;

        // A place on the way, where the camera looks and which way the pawn goes over the edge.
        struct Edge
        {
            public Vector3 at, look, way;
            public bool jump;
        }

        // What one fall showed of the camera.
        sealed class Drop
        {
            public bool fell, over;
            public float depth, near = float.MaxValue, inFrame, inTenth, leap, lost, seconds;
            public string end = "";
            public readonly List<string> told = new List<string>();

            public override string ToString() => fell ? F(depth) + " m" + end + ": pulled in " + F(inFrame) + " m in a frame, " + F(inTenth) + " m in 0.1 s, the eye went " + F(leap) + " m, nearest " + F(near) +
                " m, out of the picture " + F(lost) + " s of " + F(seconds) + " s" + (over ? ", went over to it in one frame" : "") : "no fall" + end;
        }

        sealed partial class Runner
        {
            const int FallsEach = 6, FallPictures = 8;

            ICharacterDriver taken;    // who fell into a kill volume last, and what it says
            float takenFor;

            void Took(ICharacterDriver who, KillVolume where)
            {
                taken = who;
                takenFor = where.RespawnDelay;
            }

            IEnumerator Falls(PawnRushSectionSet set, string[] sections)
            {
                var now = new List<Drop>();
                var before = new List<Drop>();
                KillVolume.Entered += Took;
                for (int slot = 0; slot < set.SlotCount; slot++)
                    foreach (var section in set[slot].prefabs.Concat(set[slot].drafts).Where(p => p != null && p.GetComponent<MiniGameSection>() == null &&
                                                                                                 (sections.Length == 0 || sections.Contains(Short(p)))))
                    {
                        yield return Safely("C0 " + Short(section), FallsOf(slot, section, now, before));
                        CameraFall.Enabled = true;
                        Time.captureDeltaTime = 0f;
                        yield return Clear();
                    }
                KillVolume.Entered -= Took;
                int pulled = now.Count(d => d.inFrame > Told), was = before.Count(d => d.inFrame > Told);
                Check("C10 all", now.Count > 0 && pulled <= Mathf.Max(1, Mathf.CeilToInt(now.Count * FallsLeft)), now.Count + " falls; pulled in over " + F(Told) + " m in a frame: " + pulled +
                    " (before " + was + " of " + before.Count + "); over " + F(FastTenth) + " m in 0.1 s: " + now.Count(d => d.inTenth > FastTenth) + " (" + before.Count(d => d.inTenth > FastTenth) +
                    "); the eye went over 2 m in a frame: " + now.Count(d => d.leap > 2f) + " (" + before.Count(d => d.leap > 2f) +
                    "); came nearer than 2 m: " + now.Count(d => d.near < 2f) + " (" + before.Count(d => d.near < 2f) + "); went over to a pawn under something in one frame: " + now.Count(d => d.over) + "; the pawn out of the picture " +
                    F(now.Sum(d => d.lost)) + " s of " + F(now.Sum(d => d.seconds)) + " s (" + F(before.Sum(d => d.lost)) + " of " + F(before.Sum(d => d.seconds)) + ")");
            }

            IEnumerator FallsOf(int slot, GameObject section, List<Drop> now, List<Drop> before)
            {
                string name = Short(section);
                red.Clear();
                yield return Build(slot, section);
                float since = Time.unscaledTime;
                var shells = round.GetComponentsInChildren<CameraShells>(true);
                while (Time.unscaledTime - since < 40f && shells.Any(s => s != null && s.isActiveAndEnabled && !s.Done)) yield return null;
                var edges = Edges(round.Sections[0]);
                int found = edges.Count, pulled = 0, was = 0, fell = 0;
                var lines = new List<string>();
                var seen = new List<Color32[]>();
                for (int i = 0; i < Mathf.Min(FallsEach, found); i++)
                {
                    var edge = edges[found <= FallsEach ? i : (int)((i + .5f) * found / FallsEach)];
                    Drop drop = new Drop(), old = new Drop();
                    CameraFall.Enabled = true;
                    yield return Fall(drop, edge, i % 2 == 0, seen);
                    CameraFall.Enabled = false;
                    yield return Fall(old, edge, i % 2 == 0, seen);
                    CameraFall.Enabled = true;
                    lines.Add("      " + (i + 1) + " at " + L(edge.at).ToString("F1") + (edge.jump ? " with a jump" : "") + ", " + drop);
                    lines.AddRange(drop.told.Select(t => "         " + t));
                    lines.Add("        as before: " + old);
                    if (drop.fell) { fell++; now.Add(drop); if (drop.inFrame > Told) pulled++; }
                    if (old.fell) { before.Add(old); if (old.inFrame > Told) was++; }
                }
                Check("C10 " + name, red.Count == 0 && pulled <= Mathf.Max(1, was), fell + " falls (" + found + " places); pulled in over " + F(Told) + " m in a frame: " + pulled + " (before " + was + ")" +
                    (red.Count == 0 ? "" : "; " + red.Count + " errors: " + string.Join(" | ", red.Take(4))));
                foreach (string line in lines) Log(line);
                Together("falls_" + name, seen, FallPictures, small.width, small.height);
            }

            // Places along white's way from where a few steps end over something more than Deep down, the way there free.
            List<Edge> Edges(PawnRushSection section)
            {
                const float Every = 1.5f, Deep = 1.6f, Far = 4f, Each = .2f, On = .8f, Ball = .25f;
                var found = new List<Edge>();
                var path = section.GetComponentInChildren<ProgressPath>(true);
                var way = path != null ? path.World(Teams.White) : null;
                if (way == null || way.Count < 2) return found;
                float length = ProgressPath.Length(way);
                for (float d = 1f; d < length - 1f; d += Every)
                {
                    var at = PointAt(way, d);
                    float floor = Under(at, .6f, 1.4f);
                    if (floor == float.NegativeInfinity) continue;
                    at.y = floor;
                    if (Physics.CheckSphere(at + Vector3.up * .6f, .3f, ~0, QueryTriggerInteraction.Ignore)) continue;
                    var look = PointAt(way, d + 2.5f) - PointAt(way, Mathf.Max(0f, d - .5f));
                    look.y = 0f;
                    if (look.magnitude < .2f) continue;
                    look.Normalize();
                    foreach (float turn in new[] { 0f, -90f, 90f })
                    {
                        var to = Quaternion.Euler(0f, turn, 0f) * look;
                        float free = Far + On;
                        foreach (float height in new[] { .5f, .8f })
                            if (Physics.SphereCast(at + Vector3.up * height, Ball, to, out var wall, Far + On, ~0, QueryTriggerInteraction.Ignore)) free = Mathf.Min(free, wall.distance);
                        float last = floor;
                        for (float s = Each; s <= free - On; s += Each)
                        {
                            float here = Under(at + to * s, .6f, 40f), on = Under(at + to * (s + On), .6f, 40f);
                            if (last - here > Deep && last - on > Deep)
                            {
                                found.Add(new Edge { at = at, look = look, way = to, jump = found.Count % 3 == 2 });
                                break;
                            }
                            last = here;
                        }
                    }
                }
                return found;
            }

            // How high the floor is under a point, from `from` over it down to `reach` under that; -infinity: none.
            static float Under(Vector3 at, float from, float reach) =>
                Physics.Raycast(at + Vector3.up * from, Vector3.down, out var hit, from + reach, ~0, QueryTriggerInteraction.Ignore) ? hit.point.y : float.NegativeInfinity;

            // One fall. `on`: the pawn runs on once it has landed. Every fall adds FallPictures pictures.
            IEnumerator Fall(Drop drop, Edge edge, bool on, List<Color32[]> seen)
            {
                const float Step = 1f / 60f, After = 2f, Longest = 9f, Gone = .3f, Rests = .15f, Every = .3f;
                float half = Mathf.Tan(30f * Mathf.Deg2Rad), wide = half * small.width / small.height;
                Time.timeScale = 1f;
                Application.targetFrameRate = -1;
                Time.captureDeltaTime = Step;
                var pawn = Put(edge.at, edge.way, Teams.White);
                float lens = eye.nearClipPlane;
                eye.fieldOfView = 60f;
                yield return new WaitForSeconds(.6f);
                var orbit = eye.gameObject.AddComponent<OrbitCamera>();
                orbit.enabled = false;
                orbit.UseRoundNumbers();
                orbit.Follow(pawn.driver.FollowTarget, pawn.go.transform, edge.look);
                DistanceField.SetValue(orbit, 6f);   // (not the distance chosen in this PC's settings)
                var step = (Action)CameraStep.CreateDelegate(typeof(Action), orbit);
                var body = Ragdoll(pawn);
                var lately = new Queue<string>();
                var booms = new Queue<float>();   // of the last tenth of a second
                taken = null;
                float stood = pawn.hips.position.y, time = 0f, rest = 0f, landed = -1f, took = -1f, boom = 6f, picture = 0f;
                Vector3 was = Vector3.zero, aimed = Vector3.zero;
                int pictures = 0, after = 0;
                while (time < Longest)
                {
                    yield return null;
                    time += Step;
                    bool level = Mathf.Abs(pawn.hips.linearVelocity.y) < .5f;
                    if (level && !drop.fell) stood = pawn.hips.position.y;   // (it runs down a step or two first)
                    float fallen = stood - pawn.hips.position.y;
                    drop.fell |= fallen > 1.6f;
                    rest = level ? rest + Step : 0f;
                    if (landed < 0f && drop.fell && rest > Rests) landed = time;
                    if (took < 0f && ReferenceEquals(taken, pawn.driver))
                    {
                        took = time;
                        PutBack.Invoke(orbit, new object[] { pawn.driver.FollowTarget, takenFor });   // (a component that is off hears of no fall)
                    }
                    bool runs = took < 0f && (landed < 0f || on && time - landed > .4f);
                    pawn.driver.SetCommand(new CharacterCommand { Move = runs ? edge.way : Vector3.zero, Sprint = runs, Jump = edge.jump && time > .3f && time < .4f });
                    step();
                    var at = eye.transform.position;
                    float off = Vector3.Distance(at, orbit.PulledFrom);
                    string now = Frame(time, orbit, pawn, body, (Vector3)FocusField.GetValue(orbit), off);
                    if (after > 0) { drop.told.Add(now); after--; }
                    else lately.Enqueue(now);
                    if (lately.Count > ToldBefore) lately.Dequeue();
                    if (fallen > Gone || drop.fell)
                    {
                        var p = eye.transform.InverseTransformPoint(Steady(pawn));
                        drop.seconds += Step;
                        if (p.z <= 0f || Mathf.Abs(p.y) > p.z * half || Mathf.Abs(p.x) > p.z * wide) drop.lost += Step;
                        drop.depth = Mathf.Max(drop.depth, fallen);
                        drop.near = Mathf.Min(drop.near, off);
                        bool over = Vector3.Distance(orbit.PulledFrom, aimed) > OverStep;
                        drop.over |= over;
                        if (over) booms.Clear();
                        else
                        {
                            drop.inFrame = Mathf.Max(drop.inFrame, boom - off);
                            foreach (float stand in booms) drop.inTenth = Mathf.Max(drop.inTenth, stand - off);
                        }
                        drop.leap = Mathf.Max(drop.leap, Vector3.Distance(at, was));
                        string why = over ? "went over to it" : boom - off > Told ? "pulled in" : Vector3.Distance(at, was) > LeapTold ? "a leap of the eye" : drop.lost > LostTold ? "long out of the picture" : null;
                        if (CameraFall.Enabled && drop.told.Count == 0 && why != null)
                        {
                            drop.told.AddRange(lately);
                            drop.told.Add(why + "; then met " + Met(orbit, pawn, orbit.PulledFrom, boom));
                            after = ToldAfter;
                        }
                        if (pictures < FallPictures && drop.seconds > picture)
                        {
                            picture += Every;
                            pictures++;
                            Draw(small);
                            Read(small, smallRead);
                            seen.Add(smallRead.GetPixels32());
                        }
                    }
                    boom = off;
                    booms.Enqueue(off);
                    if (booms.Count > 6) booms.Dequeue();
                    was = at;
                    aimed = orbit.PulledFrom;
                    if (took >= 0f && time - took > Mathf.Min(takenFor, After)) { drop.end = ", taken"; break; }
                    if (landed >= 0f && took < 0f && time - landed > After) { drop.end = on ? ", landed and ran on" : ", landed and stood"; break; }
                    if (!drop.fell && time > 4f) { drop.end = "; still at " + L(pawn.hips.position).ToString("F1"); break; }
                }
                for (; pictures < FallPictures; pictures++) seen.Add(new Color32[small.width * small.height]);
                DestroyImmediate(orbit);
                eye.nearClipPlane = lens;
                Destroy(pawn.go);
                Time.captureDeltaTime = 0f;
                yield return null;
            }
        }
    }
}
#endif
