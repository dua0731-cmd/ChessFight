using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using ChessFight.Gameplay;
using ChessFight.ProtectKing;
using UnityEngine;

namespace ChessFight.PawnRush.Editor
{
    // The king's library (R689): a pawn under a stamp, one on each closing book's page, one hopping on a right key of the
    // typewriter and one put on a wrong key, one going to and fro through the headquarters' doors (which starts the chess as it
    // reaches the chess room), and three on the middle of the giants' board.
    public static partial class SectionOnlineCheck
    {
        // The same round on both sides: a section left to itself starts its clock as it wakes, which the client does later.
        static void SameRound(GameObject s, int seed = 4711) => s.GetComponent<PawnRushSection>().Configure(4, seed, 6, Began - 20.0);

        // A field a device keeps to itself. One that is gone or of another type is an error, not a zero: two zeros are alike.
        static T Hidden<T>(object of, string field)
        {
            var f = of.GetType().GetField(field, Every);
            if (f == null || (!typeof(T).IsAssignableFrom(f.FieldType))) throw new InvalidOperationException(of.GetType().Name + "." + field + " is not a " + typeof(T).Name + " any more");
            return (T)f.GetValue(of);
        }

        // Counts of one side: what is counted from frame to frame starts again with the next side's section.
        sealed class Counts
        {
            GameObject side;
            readonly Dictionary<string, float> n = new Dictionary<string, float>();
            readonly Dictionary<string, object> was = new Dictionary<string, object>();
            public void Of(GameObject s) { if (s == side) return; side = s; n.Clear(); was.Clear(); }
            public float this[string key] => n.TryGetValue(key, out float v) ? v : 0f;
            public void Add(string key, float by = 1f) => n[key] = this[key] + by;
            // true as `value` is another than in the frame before (not the first time it is looked at)
            public bool Turned(string key, object value) { bool turned = was.TryGetValue(key, out var old) && !Equals(old, value); was[key] = value; return turned; }
        }

        // The floor under a point (from `over` above it), in the section's frame.
        static Vector3 Floor(Vector3 local, float over = 2f, float down = 8f) =>
            Physics.Raycast(frame.TransformPoint(local + Vector3.up * over), Vector3.down, out var hit, over + down, ~0, QueryTriggerInteraction.Ignore) ? frame.InverseTransformPoint(hit.point) + Vector3.up * .06f : local;

        // A pawn that fell in is given back 1.5 s later and falls on until then: 37 - 44 m/s in these halls, over the 30 m/s that the
        // check takes for a fling. For the check it is given back at once.
        static void GivenBackAtOnce() { foreach (var zone in placed.GetComponentsInChildren<KillVolume>(true)) zone.SetRespawnDelay(0f); }

        static Plan RoyalLibrary()
        {
            var counts = new Counts();
            RoyalLibrarySection library = null; RoyalLibraryMatch match = null; TypewriterStairs typewriter = null; HeadquartersPrivacyDoor door = null;
            ClosingBook[] books = null; CommandStampPress[] stamps = null; MonoBehaviour chess = null;

            Runner Put4(string who, float every, Func<Vector3> where) => new Runner
            {
                name = who,
                does = (r, t) => { if (r.step != 0 && t - r.at < every) return; r.step = 1; r.at = t; r.from = where(); Put(r, r.from, r.facing); },
            };
            Vector3 In(BoxCollider box) => frame.InverseTransformPoint(box.transform.TransformPoint(box.center));
            var stamped = Put4("under a stamp", 3.4f, () => Floor(In(Hidden<BoxCollider>(stamps[0], "impactArea"))));
            var read1 = Put4("on the first book", 7f, () => Floor(In(books[0].CrushVolume), 0f));
            var read2 = Put4("on the second book", 7f, () => Floor(In(books[1].CrushVolume), 0f));
            Vector3 Key(bool right)
            {
                var areas = Hidden<BoxCollider[]>(typewriter, "keyAreas");
                for (int i = 0; i < areas.Length; i++) if (typewriter.IsSafe(i) == right) return Floor(In(areas[i]), 1.5f);
                return Vector3.zero;
            }
            var types = Put4("on a right key", 60f, () => Key(true));
            types.command = (r, t) => Go(Vector3.zero, false, Mathf.Repeat(t, 1.7f) < .05f);
            var mistypes = Put4("on a wrong key", 3.1f, () => Key(false));
            var through = new Runner
            {
                name = "through the doors", from = V(0f, .1f, -26f),
                command = (r, t) => { float z = r.Feet.z; if (r.step == 0 && z > -3f) r.step = 1; else if (r.step == 1 && z < -27f) r.step = 0; return Go(r.step == 0 ? Vector3.forward : Vector3.back, true); },
            };
            Runner OnBoard(string who, float x, float z) => new Runner
            {
                name = who, from = V(x, .1f, z),
                does = (r, t) => { if (t - r.at < 4f || Vector3.Distance(r.Feet, r.from) < 3f) return; r.at = t; Put(r, r.from, r.facing); },
            };
            var a = OnBoard("on the board, a", -5f, 35f); var b = OnBoard("on the board, b", 5f, 45f); var c = OnBoard("on the board, c", 5f, 25f);

            return Jointed(new Plan
            {
                prefab = "Assets/Prefabs/PawnRushSections/Late_3-1_RoyalLibrary.prefab", seconds = 46f,
                runners = new List<Runner> { stamped, read1, read2, types, mistypes, through, a, b, c },
                ready = s =>
                {
                    // who is who, as the match link says it: the books' crushed are named by their seat
                    MiniGameBase.SeatOf = d => { int k = runners.FindIndex(r => ReferenceEquals(r.driver, d)); return k < 0 ? MiniGameBase.NoSeat : (byte)k; };
                    MiniGameBase.DriverOf = k => k < runners.Count ? runners[k].driver : null;
                    stamped.from = Floor(In(Hidden<BoxCollider>(stamps[0], "impactArea"))); read1.from = Floor(In(books[0].CrushVolume), 0f); read2.from = Floor(In(books[1].CrushVolume), 0f);
                    types.from = Key(true); mistypes.from = Key(false);
                    Log("      typed: " + typewriter.Sequence + "; pawns " + string.Join(", ", runners.Select(r => r.name + " " + F(r.from))));
                },
                watch = s =>
                {
                    SameRound(s); GivenBackAtOnce();
                    library = s.GetComponent<RoyalLibrarySection>(); match = s.GetComponent<RoyalLibraryMatch>();
                    typewriter = s.GetComponentInChildren<TypewriterStairs>(true); door = s.GetComponentInChildren<HeadquartersPrivacyDoor>(true);
                    books = s.GetComponentsInChildren<ClosingBook>(true).OrderBy(k => frame.InverseTransformPoint(k.transform.position).z).ToArray();
                    stamps = s.GetComponentsInChildren<CommandStampPress>(true).OrderBy(k => frame.InverseTransformPoint(k.transform.position).x).ToArray();
                    chess = s.GetComponentsInChildren<MonoBehaviour>(true).First(m => m != null && m.GetType().Name == "GiantChessCourse");
                    string Board()
                    {
                        var on = Hidden<GameObject[]>(chess, "pieces");
                        return on == null ? "?" : string.Concat(on.Select(p => p == null ? "." : p.name.Substring(0, 2) + (Mathf.Repeat(p.transform.localEulerAngles.y, 360f) > 180f ? "w" : "b"))).GetHashCode().ToString("x8");
                    }
                    var list = new List<Watch>
                    {
                        new Watch { name = "the typewriter's letters", state = () => typewriter.Sequence },
                        new Watch { name = "the red keys", state = () => typewriter.FlashMask.ToString("x6") },
                        new Watch { name = "the chess", state = () => "game " + Hidden<int>(chess, "gameIndex") + " move " + Hidden<int>(chess, "ply") + " phase " + Hidden<int>(chess, "phase") },
                        new Watch
                        {
                            name = "the pieces", state = Board,
                            // the piece in the air, a tenth of its way: no pawn can touch it (its collider is off until it lands) and each PC's own
                            // giant carries it, so 1.5 m of the 10 m squares is what it may be off
                            grip = () => { var m = Hidden<GameObject>(chess, "moving"); return m != null ? frame.InverseTransformPoint(m.transform.position) * .1f : Vector3.zero; },
                            holds = () => Hidden<int>(chess, "phase") == 1 && Hidden<GameObject>(chess, "moving") != null,
                        },
                        new Watch { name = "the squares that warn", state = () => Hidden<ulong>(chess, "shownWarnings").ToString("x16") },
                        new Watch { name = "the crushed", state = () => string.Join(" ", (Hidden<IList>(library, "crushes") ?? new object[0]).Cast<object>().Select(o => Hidden<byte>(o, "Seat") + " in book " + Hidden<int>(o, "Book"))) },
                    };
                    for (int i = 0; i < books.Length; i++)
                    {
                        var cover = Hidden<Transform>(books[i], "cover");
                        list.Add(new Watch { name = "book " + (i + 1), state = () => "", grip = () => cover.position + cover.right, holds = () => true });
                    }
                    foreach (var book in books) book.Crushed += (who, where, delay) => { counts.Of(s); counts.Add("crushed"); };
                    return list;
                },
                eachFrame = (s, t) =>
                {
                    counts.Of(s);
                    int phase = Hidden<int>(chess, "phase");
                    if (counts.Turned("phase", phase))
                    {
                        if (phase == 2) counts.Add("landed");
                        if (phase == 3) { counts.Add("struck"); counts.Add("thrown", Hidden<List<ImportedObstacleActor>>(chess, "boardActors")?.Count ?? 0); }
                    }
                    foreach (var stamp in stamps) { int n = Hidden<HashSet<ImportedObstacleActor>>(stamp, "struck").Count; if (counts.Turned("stamp " + stamp.GetInstanceID(), n) && n > 0) counts.Add("stamped"); }
                    var threw = Hidden<Dictionary<ImportedObstacleActor, float>>(typewriter, "lastHit");
                    if (counts.Turned("threw", threw.Values.Sum()) && threw.Count > 0) counts.Add("threw");
                    uint red = typewriter.FlashMask;
                    if (counts.Turned("red", red) && red != 0) counts.Add("red");
                    int flat = Hidden<IList>(library, "crushes").Count;
                    if (counts.Turned("flat", flat) && flat > 0) counts.Add("flat");
                },
                judged = s =>
                {
                    counts.Of(s);
                    return new Dictionary<string, int> { ["books crushed"] = (int)counts["crushed"], ["stamps pushed"] = (int)counts["stamped"],
                        ["keys threw"] = (int)counts["threw"], ["the chess looked for pawns"] = (int)counts["thrown"] };
                },
                pictures = s =>
                {
                    counts.Of(s);
                    return new Dictionary<string, float> { ["pieces landed"] = counts["landed"], ["shock waves"] = counts["struck"], ["keys gone red"] = counts["red"], ["pawns flat on a page"] = counts["flat"] };
                },
                alike = (key, host, client) => Mathf.Abs(client[key] - host[key]) <= 1f,
                // before the chess, a door on its way, a pawn flat on a page, a piece in the air, squares warning
                takeovers = new[] { 1.6f, 4.4f, 9.3f, 17.7f, 25.2f, 33.5f },
                stuck = s =>
                {
                    int flat = Hidden<IList>(library, "crushes").Count;
                    if (flat > 0 && runners.All(r => !double.IsNaN(r.backAt))) return flat + " pawns still flat";
                    var hidden = runners.Where(r => r.go.GetComponentsInChildren<Renderer>().Length > 0 && r.go.GetComponentsInChildren<Renderer>().All(k => !k.enabled)).Select(r => r.name).ToArray();
                    if (flat == 0 && hidden.Length > 0) return "not to be seen: " + string.Join(", ", hidden);
                    return match.ChessStarted || !runners.Any(r => Mathf.Abs(r.Feet.z + 4f) < 2f) ? null : "the chess did not start";
                },
            });
        }
    }
}
