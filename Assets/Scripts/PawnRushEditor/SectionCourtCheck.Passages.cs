#if CF_URP
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using ChessFight.Gameplay;
using UnityEngine;

namespace ChessFight.PawnRush.Editor
{
    // R1192, with -courtPassages: the passages behind the mini-games (SectionPassage) instead of the courts. Every course that
    // has one, each behind another section's court and another mini-game, built as a round builds them.
    //   P1  the passage stands, both its halves, and nothing red on the console
    //   P2  the floor goes on from either team's door through the passage and 3 m into the course
    //   P3  the player pawn runs that way
    //   P4  how bright the way is: the game camera's picture every 2 m, from the round carpet to 16 m into the course; it may
    //       not jump on the way there and in the course's first 4 m (further in is the course's own light, only written down)
    //   P5  what it costs: three views with the passage and with the corridor as before R1192, each also without its pictures
    //   P6  the course's words (TextMesh): which are drawn over everything, so also through the passage's walls
    // and eight pictures of each, one or two from further in the course, back at its entry (LookBack), looked over for what
    // flickers (C6), and one from the court up over its palace. Nobody plays it: how it looks is for a person.
    //   Tools/Run-SectionCourts.ps1 -Passages [-Sections 2-1,3-5]      (here -Sections are the courses gone into)
    // Results in Logs/SectionCourts: into_<course>.jpg (these, and the corridor as before, on one picture),
    // way_into_<course>.jpg (P4's pictures), sheet_passages.jpg (a row a course: where the carpets meet, the passage, the course
    // from its door, the way back), report.txt.
    public static partial class SectionCourtCheck
    {
        sealed partial class Runner
        {
            // The court's frame (W): the mini-game's exit at z 36, the course's entry at z 46.
            const float Exit = SectionCourt.Depth, Entry = Exit + SectionCorridor.Length;

            static readonly (string name, Vector3 eye, Vector3 target)[] Along =
            {
                ("1_the_door", new Vector3(12f, 2.9f, 27.5f), new Vector3(9f, 1.3f, 34f)),
                ("2_round_the_corner", new Vector3(8.6f, 3f, 31.2f), new Vector3(.5f, 1.6f, 37f)),
                ("3_the_carpets_meet", new Vector3(0f, 3.1f, 31.3f), new Vector3(0f, 1.7f, 40f)),
                ("4_the_passage", new Vector3(0f, 3.1f, 36.5f), new Vector3(0f, 1.7f, 46f)),
                ("5_a_niche", new Vector3(-3.5f, 2.4f, 38.5f), new Vector3(6f, 2.6f, 43f)),
                ("6_to_the_course", new Vector3(0f, 3.1f, 42.5f), new Vector3(0f, 1.7f, 52f)),
                ("7_in_the_course", new Vector3(0f, 3.1f, 47f), new Vector3(0f, 1.9f, 58f)),
                ("8_back", new Vector3(0f, 3.1f, 50f), new Vector3(0f, 1.7f, 40f)),
            };

            static readonly (string name, Vector3 eye, Vector3 target)[] Weighed =
            {
                ("the carpets meet", new Vector3(0f, 3.1f, 31.3f), new Vector3(0f, 1.7f, 40f)),
                ("to the course", new Vector3(0f, 3.1f, 42.5f), new Vector3(0f, 1.7f, 52f)),
                ("back", new Vector3(0f, 3.1f, 50f), new Vector3(0f, 1.7f, 40f)),
            };

            // Every course with a passage into it - those a round draws and those a room's manager may pick (the slot's drafts) -
            // each behind another section with a court and another mini-game.
            static IEnumerable<(string course, int slot, GameObject section, GameObject game, GameObject next)> Into(PawnRushSectionSet set)
            {
                foreach (int slot in new[] { 0, 2 })
                {
                    var sections = set[slot].prefabs.Concat(set[slot].drafts).Where(p => p != null && p.GetComponent<SectionCourt>() != null).ToArray();
                    var games = set[slot + 1].prefabs.Where(p => p != null).ToArray();
                    var courses = set[slot + 2].prefabs.Concat(set[slot + 2].drafts)
                        .Where(p => p != null && SectionPassage.Into(p.GetComponent<PawnRushSection>()) != null).ToArray();
                    for (int i = 0; i < courses.Length; i++)
                        yield return (Short(courses[i]), slot, sections[i % sections.Length], games[i % games.Length], courses[i]);
                }
            }

            IEnumerator Passages(PawnRushSectionSet set, string[] asked)
            {
                var rows = new List<string>();
                foreach (var way in Into(set))
                {
                    if (asked.Length > 0 && !asked.Contains(way.course)) continue;
                    yield return Safely("P0 into " + way.course, Passage(way.course, way.slot, way.section, way.game, way.next));
                    SectionPassage.Enabled = true;
                    yield return Clear();
                    rows.Add(way.course);
                }
                Check("P0 courses", rows.Count > 0, rows.Count + " looked at");
                var all = new List<Color32[]>();
                foreach (string course in rows)
                    foreach (char view in "3478")
                        all.Add(thumbs.TryGetValue("into_" + course + view, out var pixels) ? pixels : new Color32[ThumbWidth * ThumbHeight]);
                Together("sheet_passages", all, 4, ThumbWidth, ThumbHeight);
                Log("      sheet_passages.jpg: down " + string.Join(", ", rows) + "; across: where the carpets meet, the passage, the course from its door, the way back");
            }

            IEnumerator Passage(string course, int slot, GameObject section, GameObject game, GameObject next)
            {
                string name = "into_" + course;
                red.Clear();
                page = new List<Color32[]>();
                yield return Build(slot, section, game, next);
                var corridor = round.Corridors[1];
                var passage = corridor != null ? corridor.Find(SectionPassage.HolderName) : null;
                bool stands = passage != null && passage.childCount >= 3;   // the court's half, the course's half, the floor

                Time.timeScale = 0f;
                List<double> with = new List<double>(), bare = new List<double>(), before = new List<double>(), empty = new List<double>();
                yield return Clock(with, Weighed);
                yield return Bare(corridor, bare);
                foreach (var view in Along)
                    yield return Shot(name, view.name, W(view.eye.x, view.eye.y, view.eye.z), W(view.target.x, view.target.y, view.target.z), 66f, true);
                yield return LookBack(name);
                // Up from the court (every place is drawn here): nothing of the course may show over the palace, before the court's sky.
                yield return Shot(name, "c_over_the_palace", W(9f, 5f, 10f), W(-16f, 27f, 43f), 66f);
                yield return Brighten(name);
                yield return Words(name);

                // Both teams' mini-games done, their doors open (C's bridge takes its time).
                var stations = Game.GetComponent<MiniGameSection>().Stations.Where(s => s != null).ToArray();
                foreach (var station in stations)
                {
                    if (station.Game != null) station.Game.ForceComplete();
                    station.OpenGateNow();
                }
                Time.timeScale = 4f;
                yield return new WaitForSeconds(20f);
                Time.timeScale = 1f;
                foreach (var station in stations)
                {
                    string team = station.Team == Teams.White ? "white" : "black";
                    var on = On(station);
                    on.Add(W(0f, 0f, Entry + 3f));
                    var step = new Step();
                    string wrong = Floor(on, step);
                    Check("P2 " + name + " floor from the " + team + " door", wrong.Length == 0 && step.high <= MostStep, step + wrong);
                    var trip = new Trip();
                    yield return Run(trip, station.Team, on);
                    Check("P3 " + name + " from the " + team + " door", trip.there, F(trip.seconds) + " s" + trip.end);
                }
                Check("P1 " + name, stands && red.Count == 0, "from " + Short(section) + " and " + Short(game) + (stands ? "" : "; no passage") +
                    (red.Count == 0 ? "" : "; " + red.Count + " errors: " + string.Join(" | ", red.Take(4))));

                yield return Clear();
                SectionPassage.Enabled = false;
                yield return Build(slot, section, game, next);
                Time.timeScale = 0f;
                yield return Clock(before, Weighed);
                yield return Bare(round.Corridors[1], empty);
                var mouth = Along[2];
                yield return Shot(name, "9_as_before_R1192", W(mouth.eye.x, mouth.eye.y, mouth.eye.z), W(mouth.target.x, mouth.target.y, mouth.target.z), 66f);
                for (int i = 0; i < Weighed.Length; i++)
                    Log("      P5 " + name + " " + Weighed[i].name + ": the passage " + F(with[i] - bare[i]) + " ms of " + F(with[i]) + " ms a frame; the corridor as before " +
                        F(before[i] - empty[i]) + " of " + F(before[i]) + " (" + Width + "x" + Height + ")");
                Together(name, page, 3, PageWidth, PageHeight);
            }

            // What one sees who looks back from further in: the wall round the passage's mouth, and whatever stands behind it and
            // may not come through (the court's palace did, into the grand stair hall: R1203). From the nearest and the furthest
            // point of the course's own way, 10 to 50 m in, from which the mouth is in sight.
            IEnumerator LookBack(string name)
            {
                var way = OwnWay();
                var mouth = W(0f, 4f, Entry);
                var from = new List<Vector3>();
                for (float d = 10f; d <= Mathf.Min(50f, ProgressPath.Length(way)); d += 4f)
                {
                    var at = Ground(PointAt(way, d)) + Vector3.up * 3.1f;
                    if (!Physics.Linecast(at, mouth, ~0, QueryTriggerInteraction.Ignore)) from.Add(at);
                }
                if (from.Count > 0) yield return Shot(name, "a_back_from_further_in", from[0], mouth, 70f, true);
                if (from.Count > 1) yield return Shot(name, "b_back_from_far_in", from[from.Count - 1], mouth, 70f, true);
            }

            // The way into the course from its entry on: its own, or straight ahead where it has none.
            List<Vector3> OwnWay()
            {
                var way = new List<Vector3> { W(0f, 0f, Entry) };
                var path = round.Sections[2].GetComponentInChildren<ProgressPath>(true);
                if (path != null) way.AddRange(path.World(Teams.White).Where(p => L(p).z > Entry + .5f));
                else way.Add(W(0f, 0f, Entry + 20f));
                return way;
            }

            static Vector3 Ground(Vector3 at) =>
                Physics.Raycast(at + Vector3.up * 2.5f, Vector3.down, out var hit, 8f, ~0, QueryTriggerInteraction.Ignore) ? hit.point : at;

            // Clock with the corridor's pictures left out: what they weigh, whatever else the PC is at in those minutes.
            IEnumerator Bare(Transform corridor, List<double> into)
            {
                var drawn = corridor.GetComponentsInChildren<Renderer>(true).Where(r => !r.forceRenderingOff).ToList();
                foreach (var r in drawn) r.forceRenderingOff = true;
                yield return Clock(into, Weighed);
                foreach (var r in drawn) if (r != null) r.forceRenderingOff = false;
            }

            // The course's words, and a few of the library's from where they are read (its boards' captions, the typewriter's keys).
            IEnumerator Words(string name)
            {
                var words = round.Sections[2].GetComponentsInChildren<TextMesh>(true);
                var over = words.Where(t => t.TryGetComponent<MeshRenderer>(out var r) && r.sharedMaterial != null && r.sharedMaterial.shader.name == "GUI/Text Shader").ToArray();
                Log("      P6 " + name + " words: " + words.Length + ", drawn over everything " + over.Length +
                    (over.Length == 0 ? "" : ": " + string.Join(", ", over.Select(t => t.name + " \"" + t.text.Split('\n')[0] + "\"").Distinct().Take(8))));
                if (name != "into_3-1") yield break;
                int shot = 0;
                foreach (string kind in new[] { "Printed lettering", "Score caption", "Exit sign" })
                {
                    var some = words.Where(t => t.name == kind && t.gameObject.activeInHierarchy).ToArray();
                    foreach (var t in some.Length < 3 ? some : new[] { some[0], some[some.Length / 2], some[some.Length - 1] })
                    {
                        var at = t.GetComponent<Renderer>().bounds.center;
                        yield return Shot(name, "words_" + ++shot, at - t.transform.forward * 9f + Vector3.up * 1.5f, at, 60f);
                    }
                }
            }

            // The game camera behind a pawn that walks from the round carpet through the passage into the course, by its own way.
            IEnumerator Brighten(string name)
            {
                var way = OwnWay();
                way.Insert(0, W(0f, 0f, Exit - 2f));
                var list = new List<float>();
                var seen = new List<Color32[]>();
                float most = 0f, where = 0f, further = 0f, there = 0f;
                for (float d = 0f; d <= 28f; d += 2f)
                {
                    var at = Ground(PointAt(way, d));
                    var on = PointAt(way, d + 3f) - PointAt(way, Mathf.Max(0f, d - .5f));
                    on.y = 0f;
                    Behind(at, on.sqrMagnitude > 1e-4f ? on.normalized : Game.ExitWorld.rotation * Vector3.forward);
                    for (int i = 0; i < 4; i++) { Draw(small); yield return null; }
                    float luma = Luma(small, smallRead);
                    seen.Add(smallRead.GetPixels32());
                    float jump = list.Count > 0 ? Mathf.Abs(luma - list[list.Count - 1]) : 0f;
                    bool own = Exit - 2f + d > Entry + 4f;
                    if (!own && jump > most) { most = jump; where = d; }
                    if (own && jump > further) { further = jump; there = d; }
                    list.Add(luma);
                }
                Check("P4 " + name + " light", most <= MostJump, "most in 2 m " + F(most) + " at z " + F(Exit - 2f + where) + " (the course begins at 46; in it " + F(further) + " at z " + F(Exit - 2f + there) + "); every 2 m from 34: " +
                    string.Join(" ", list.Select(v => F(v))));
                Together("way_" + name, seen, 5, small.width, small.height);
            }
        }
    }
}
#endif
