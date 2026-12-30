using System.Collections.Generic;
using System.Linq;
using ChessFight.Game;
using ChessFight.Network;
using UnityEngine;
using UnityEngine.Rendering;

namespace ChessFight.PawnRush
{
    /// <summary>
    /// R1217 (dy, 2026-12-28: "각 맵의 위치들이 많이 떨어져 있는데 마법 같은 거에 의해 하나로 바로 이어져 있는 구조 ... 1코스에서는 ...
    /// 다음 2코스, 3코스 맵들이 보여서는 안 되고 라이팅들도 다음 코스가 이전 코스에 영향을 줘서는 안 돼"): a round's places are laid
    /// end to end, but only the one the camera is in is drawn and lit. The next one (or the one before) comes in only while it
    /// can be seen through the corridor that joins them, so the way still runs on with no door or portal to be seen.
    /// </summary>
    /// <remarks>
    /// A place: an obstacle section and the mini-game in its court (no corridor between them). Pictures and lamps only, on this
    /// PC, by its own camera: colliders, devices, pawns' physics and everything sent online go on in every place, so whoever
    /// plays, is watched or is carried by an eagle elsewhere is not touched by it.
    ///   renderers   forceRenderingOff, only on those nobody else had switched off; whoever switches a section's renderer while
    ///               the match runs does it through SetOff, so the two never undo each other
    ///   lamps       Light.enabled, held off each frame before the frame is drawn; a neighbour in view keeps its lamps' reach on
    ///               its own side of the corridor until the camera goes over
    ///   the look    ZoneLight.Gate: a place's sun, ambient light, haze and grade are the camera's place's alone, going over
    ///               along the corridor (CourseViewRules.Share)
    ///   pawns       those in a place not drawn are ShadowsOnly (their skills use the other two switches)
    ///   over walls  while a neighbour is in view, and until it is switched off to the last picture, walls of the scene's own
    ///               sky round the corridor (SectionCourtSky) hide all of it but what the corridor's opening shows; of a
    ///               corridor open to the sky, its gate's
    /// Everything is drawn while the loading screen's tour or the fly-over runs (ZoneLight.Instant).
    /// </remarks>
    [DefaultExecutionOrder(10015)]   // after whatever moves the camera (PawnRushIntroFly 10000) and RookRampartLand
    [DisallowMultipleComponent]
    public sealed class CourseVeil : MonoBehaviour
    {
        /// <summary>False: every place is drawn and lit as before R1217.</summary>
        public static bool On = true;

        const float Near = 14f;             // metres from a corridor's box within which both its places are always drawn
        const float Far = 90f;              // farther off, nobody looks through a corridor
        const float Linger = 1.5f;          // seconds a place stays drawn after it was last seen
        const int LookEvery = 3;            // frames between looks through the corridors
        const int FirstNodes = 1500, LaterNodes = 60;   // objects gone through a frame as a place goes, and after
        const float PawnsEvery = .25f;
        const float CutMetres = 12f;        // the camera moved this far in a frame: a cut, the light goes with it at once
        // Half the hole the sky walls leave, inside the corridor's own walls: their faces stand up to |x| 6.25 in the code's
        // pictures (6.6 outside) and 6.74 in the models (6.86).
        const float CodeHole = 6.6f, KitHole = 6.75f;
        const float HoleBelow = -1.2f, WallWide = 160f, WallHigh = 110f, WallDeep = -60f;

        // ------------------------------------------------------------------ renderers

        // Every renderer the veil has switched off now, that nobody else wants off.
        static readonly HashSet<Renderer> veiled = new HashSet<Renderer>();
        static CourseVeil current;

        /// <summary>Switches a section's renderer (forceRenderingOff) while a match runs. Under the veil the wish is kept and
        /// takes effect as the place comes back.</summary>
        public static void SetOff(Renderer r, bool off)
        {
            if (r == null) return;
            if (off) veiled.Remove(r);
            else if (veiled.Contains(r)) return;
            r.forceRenderingOff = off;
        }

        /// <summary>Has the match itself switched this renderer off (not only the veil, which brings it back with its place)?</summary>
        public static bool IsOff(Renderer r) => r != null && r.forceRenderingOff && !veiled.Contains(r);

        /// <summary>Is the place this object stands in drawn now (for what draws without a renderer). True outside a round.</summary>
        public static bool Drawn(Transform part)
        {
            if (current == null || !current.running || part == null) return true;
            int i = current.PlaceOf(part);
            return i < 0 || !current.places[i].Hidden;
        }

        // ------------------------------------------------------------------ one place's (or corridor's) pictures and lamps

        sealed class Part
        {
            public readonly List<Transform> Roots = new List<Transform>();
            public bool Hidden { get; private set; }
            /// <summary>Hidden, and gone through to the end: the slices take a few frames.</summary>
            public bool Gone => Hidden && !first;
            public float SeenUntil;

            readonly List<Renderer> off = new List<Renderer>();
            readonly List<Light> lamps = new List<Light>();
            readonly HashSet<Light> known = new HashSet<Light>(), dark = new HashSet<Light>();
            readonly Stack<Transform> todo = new Stack<Transform>();
            bool first;

            // The lamps whose light would reach past a corridor's mouth, their own range, and how far off that mouth is.
            struct Held { public Light Lamp; public float Range, Clear; }
            readonly List<Held> held = new List<Held>();

            public void Hide()
            {
                if (Hidden) return;
                Free();
                Hidden = true;
                first = true;
                todo.Clear();
                Refill();
            }

            public void Show()
            {
                if (!Hidden) return;
                Hidden = false;
                todo.Clear();
                foreach (var r in off)
                    if (veiled.Remove(r) && r != null) r.forceRenderingOff = false;
                off.Clear();
                foreach (var l in dark)
                    if (l != null) l.enabled = true;
                dark.Clear();
            }

            void Refill()
            {
                foreach (var root in Roots) if (root != null) todo.Push(root);
            }

            // Hides what is there, a slice a frame; then goes round again and again for what has been made or shown since.
            public void Work()
            {
                if (!Hidden) return;
                for (int left = first ? FirstNodes : LaterNodes; left > 0 && todo.Count > 0; left--)
                {
                    var t = todo.Pop();
                    if (t == null) continue;
                    if (t.TryGetComponent(out Renderer r) && !r.forceRenderingOff)
                    {
                        r.forceRenderingOff = true;
                        if (veiled.Add(r)) off.Add(r);
                    }
                    if (t.TryGetComponent(out Light l) && known.Add(l)) lamps.Add(l);
                    for (int i = t.childCount - 1; i >= 0; i--) todo.Push(t.GetChild(i));
                }
                if (todo.Count == 0)
                {
                    first = false;
                    Refill();
                }
                foreach (var l in lamps)
                    if (l != null && l.enabled)
                    {
                        l.enabled = false;
                        dark.Add(l);
                    }
            }

            /// <summary>A neighbour in view: its lamps keep off the camera's place. `mouth` looks from the camera's place to this
            /// one; share is how much the camera is in this one.</summary>
            public void Hold(Vector3 mouth, Vector3 into, float share)
            {
                if (Hidden) return;
                if (held.Count == 0)
                {
                    foreach (var root in Roots)
                        if (root != null)
                            foreach (var l in root.GetComponentsInChildren<Light>(true))
                                if (known.Add(l)) lamps.Add(l);
                    foreach (var l in lamps)
                    {
                        if (l == null || l.type != LightType.Point && l.type != LightType.Spot) continue;
                        float clear = Vector3.Dot(l.transform.position - mouth, into);
                        if (clear >= l.range) continue;
                        // A spot that looks on into its own place lights nothing behind it.
                        if (l.type == LightType.Spot && Vector3.Angle(l.transform.forward, into) + l.spotAngle * .5f < 90f) continue;
                        held.Add(new Held { Lamp = l, Range = l.range, Clear = clear });
                    }
                    if (held.Count == 0) held.Add(default);     // looked, and none
                }
                foreach (var h in held)
                    if (h.Lamp != null) h.Lamp.range = CourseViewRules.Reach(h.Range, h.Clear, share);
            }

            /// <summary>The lamps' own ranges back.</summary>
            public void Free()
            {
                foreach (var h in held) if (h.Lamp != null) h.Lamp.range = h.Range;
                held.Clear();
            }

            public int Off => off.Count;
            public int Dark => dark.Count;
        }

        // ------------------------------------------------------------------ the round

        PawnRushRound round;
        Part[] places = new Part[0], ways = new Part[0];    // ways[i]: the corridor after section i (null: none)
        int[] placeOf = new int[0];
        GameObject[,] walls = new GameObject[0, 2];          // [corridor, 0: seen from the place before, 1: from the one after]
        float[][] roofs = new float[0][];                   // each corridor's roof, left to right (Roof)
        float[] holes = new float[0];                       // half the width of its hole
        float[,][] tops = new float[0, 2][];                // the hole's top as each wall has it, left to right
        readonly Dictionary<int, int> known = new Dictionary<int, int>();   // an object's place, by its instance
        bool running, prepared;
        int now, looked, laidAt;
        float nextPawns;

        /// <summary>From PawnRushRound.Build: a round (again) laid out.</summary>
        public static void Begin(PawnRushRound round)
        {
            if (!Application.isPlaying || round == null) return;
            if (!round.TryGetComponent(out CourseVeil veil)) veil = round.gameObject.AddComponent<CourseVeil>();
            veil.Lay(round);
        }

        void Lay(PawnRushRound of)
        {
            ShowAll();
            round = of;
            known.Clear();
            var sections = of.Sections;
            var corridors = of.Corridors;
            placeOf = CourseViewRules.Places(sections.Count, i => i < corridors.Count && corridors[i] != null);
            places = new Part[sections.Count == 0 ? 0 : placeOf[sections.Count - 1] + 1];
            for (int i = 0; i < places.Length; i++) places[i] = new Part();
            for (int i = 0; i < sections.Count; i++) if (sections[i] != null) places[placeOf[i]].Roots.Add(sections[i].transform);
            ways = new Part[corridors.Count];
            for (int i = 0; i < ways.Length; i++)
                if (corridors[i] != null) (ways[i] = new Part()).Roots.Add(corridors[i]);
            walls = new GameObject[corridors.Count, 2];
            roofs = new float[corridors.Count][];
            holes = new float[corridors.Count];
            tops = new float[corridors.Count, 2][];
            now = 0;
            prepared = false;
            laidAt = Time.frameCount;
            lastFrame = -1;
            haveEye = false;
        }

        // More than one place, and the round still the one that was laid out.
        bool Laid => round != null && places.Length > 1 && round.Corridors.Count == ways.Length && round.Sections.Count == placeOf.Length;

        void OnEnable()
        {
            current = this;
            ZoneLight.Gate = ShareOf;
        }

        void OnDisable()
        {
            ShowAll();
            if (current == this) { current = null; ZoneLight.Gate = null; }
        }

        void ShowAll()
        {
            running = false;
            foreach (var p in places) { p.Show(); p.Free(); }
            foreach (var w in ways) w?.Show();
            for (int i = 0; i < walls.GetLength(0); i++)
                for (int side = 0; side < 2; side++) if (walls[i, side] != null) walls[i, side].SetActive(false);
            foreach (var p in pawns.Values) p.Show();
            pawns.Clear();
        }

        int PlaceOf(Transform part)
        {
            int id = part.GetInstanceID();
            if (known.TryGetValue(id, out int place)) return place;
            place = -1;
            var section = part.GetComponentInParent<PawnRushSection>(true);
            if (section != null && round != null)
                for (int i = 0; i < round.Sections.Count; i++) if (round.Sections[i] == section) place = placeOf[i];
            known[id] = place;
            return place;
        }

        // ------------------------------------------------------------------ where the camera is

        // The camera's place, or the corridor it goes through and how far its light is the next place's.
        struct Spot { public int Place, Way; public float Share; }

        int lastFrame = -1;
        Vector3 eye;
        bool haveEye;
        Spot spot;

        Spot Look(Vector3 at)
        {
            if (haveEye && lastFrame == Time.frameCount && at == eye) return spot;
            if (haveEye && (at - eye).sqrMagnitude > CutMetres * CutMetres) ZoneLight.CutUntil = Time.frameCount + 1;
            spot = Locate(at, now);
            now = spot.Place;
            eye = at;
            haveEye = true;
            lastFrame = Time.frameCount;
            return spot;
        }

        Spot Locate(Vector3 at, int before)
        {
            for (int i = 0; i < ways.Length; i++)
            {
                if (ways[i] == null || round.Corridors[i] == null) continue;
                var p = round.Corridors[i].InverseTransformPoint(at);
                if (Mathf.Abs(p.x) > 8f || p.y < -3f || p.y > 12f || p.z <= CourseViewRules.From || p.z >= CourseViewRules.To) continue;
                float share = CourseViewRules.Share(p.z);
                return new Spot { Place = placeOf[i] + (share < .5f ? 0 : 1), Way = i, Share = share };
            }
            // The nearest place; the one it was in where two are as near.
            int best = before;
            float least = float.MaxValue;
            for (int i = 0; i < round.Sections.Count; i++)
            {
                var s = round.Sections[i];
                if (s == null) continue;
                float d = Mathf.Max(0f, SectionSoundGate.Outside(s, at, 1.5f, 12f)) - (placeOf[i] == before ? .5f : 0f);
                if (d < least) { least = d; best = placeOf[i]; }
            }
            return new Spot { Place = best, Way = -1 };
        }

        // ZoneLight.Gate: how much of its light the place this frame stands in may give now.
        float ShareOf(Transform frame)
        {
            if (!On || frame == null || !Laid) return 1f;
            var view = ZoneLight.View();
            if (view == null) return 1f;
            int place = PlaceOf(frame);
            return place < 0 ? 1f : ShareOf(place, Look(view.transform.position));
        }

        float ShareOf(int place, Spot s)
        {
            if (s.Way < 0) return place == s.Place ? 1f : 0f;
            int before = placeOf[s.Way];
            return place == before ? 1f - s.Share : place == before + 1 ? s.Share : 0f;
        }

        // ------------------------------------------------------------------ each frame

        void LateUpdate()
        {
            if (!Laid) return;
            // Behind the loading screen, once the sections have built and dressed themselves.
            if (!prepared && LoadingScreenView.Showing && Time.frameCount > laidAt + 20) Prepare();
            var view = ZoneLight.View();
            if (!On || view == null || ZoneLight.Instant || LoadingScreenView.Showing)
            {
                if (running) ShowAll();
                return;
            }
            if (!prepared) Prepare();
            running = true;
            Vector3 at = view.transform.position;
            var s = Look(at);
            float until = Time.unscaledTime + Linger;
            places[s.Place].SeenUntil = until;
            if (s.Way >= 0) places[placeOf[s.Way]].SeenUntil = places[placeOf[s.Way] + 1].SeenUntil = until;
            bool look = ++looked % LookEvery == 0 || ZoneLight.CutUntil >= Time.frameCount;
            for (int i = 0; i < ways.Length; i++)
            {
                if (ways[i] == null || round.Corridors[i] == null) continue;
                int before = placeOf[i];
                bool ahead = before == s.Place, behind = before + 1 == s.Place;
                if (!ahead && !behind) continue;
                // The place's own two corridors stay whatever is seen through them: what closes the wall over its way in or
                // out hangs in them (MiniGamePalaceArt.CorridorOverdoor).
                ways[i].SeenUntil = until;
                float off = Off(round.Corridors[i], at);
                if (off < Near || look && off < Far && Through(round.Corridors[i], at, ahead))
                    places[ahead ? before + 1 : before].SeenUntil = until;
            }
            for (int i = 0; i < places.Length; i++) Turn(places[i]);
            foreach (var w in ways) if (w != null) Turn(w);
            for (int i = 0; i < ways.Length; i++)
            {
                if (ways[i] == null || round.Corridors[i] == null) continue;
                int before = placeOf[i];
                bool both = !places[before].Gone && !places[before + 1].Gone;
                Wall(i, 0, both && s.Place == before);
                Wall(i, 1, both && s.Place == before + 1);
            }
            Reach(s);
            foreach (var p in places) p.Work();
            foreach (var w in ways) w?.Work();
            if (Time.unscaledTime >= nextPawns)
            {
                nextPawns = Time.unscaledTime + PawnsEvery;
                Pawns(s);
            }
        }

        static void Turn(Part p)
        {
            if (Time.unscaledTime <= p.SeenUntil) p.Show(); else p.Hide();
        }

        // The lamps of the neighbours in view stay on their own side of the corridor.
        void Reach(Spot s)
        {
            for (int i = 0; i < places.Length; i++)
            {
                float share = ShareOf(i, s);
                int way = -1;
                for (int k = 0; k < ways.Length; k++)
                    if (ways[k] != null && round.Corridors[k] != null && (placeOf[k] == s.Place && i == s.Place + 1 || placeOf[k] == i && i == s.Place - 1)) way = k;
                if (s.Way >= 0 && (i == placeOf[s.Way] || i == placeOf[s.Way] + 1)) way = s.Way;
                if (places[i].Hidden || way < 0 || share >= 1f) { places[i].Free(); continue; }
                var c = round.Corridors[way];
                bool next = i == placeOf[way] + 1;
                places[i].Hold(c.TransformPoint(new Vector3(0f, 0f, next ? 0f : SectionCorridor.Length)), next ? c.forward : -c.forward, share);
            }
        }

        // ------------------------------------------------------------------ seen through a corridor

        // Metres from a corridor's box.
        static float Off(Transform corridor, Vector3 at)
        {
            var p = corridor.InverseTransformPoint(at);
            const float half = SectionCorridor.Half + SectionCorridor.Wall;
            var near = new Vector3(Mathf.Clamp(p.x, -half, half), Mathf.Clamp(p.y, 0f, 8f), Mathf.Clamp(p.z, 0f, SectionCorridor.Length));
            return Vector3.Distance(p, near);
        }

        static readonly RaycastHit[] hits = new RaycastHit[32];

        // Can the corridor's far mouth be seen from `at`, looking on (ahead) or back? Straight lines in through its near mouth
        // that nothing standing stops; pawns, triggers and what the follow camera looks past do not count.
        static bool Through(Transform corridor, Vector3 at, bool ahead)
        {
            var e = corridor.InverseTransformPoint(at);
            float length = SectionCorridor.Length, eAlong = ahead ? e.z : length - e.z;
            for (int i = 0; i < 5; i++)
                for (int k = 0; k < 3; k++)
                {
                    var p = new Vector3((i - 2) * 2.7f, .4f + k * 2.6f, ahead ? length : 0f);
                    if (!CourseViewRules.ThroughMouth(e.x, e.y, eAlong, p.x, p.y, length, 0f, SectionCorridor.Half, 8f)) continue;
                    var to = corridor.TransformPoint(p) - at;
                    int n = Physics.RaycastNonAlloc(at, to.normalized, hits, to.magnitude, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                    bool open = n < hits.Length;
                    for (int h = 0; h < n && open; h++)
                    {
                        var body = hits[h].rigidbody;
                        if (body != null && !body.isKinematic) continue;
                        if (hits[h].collider.GetComponentInParent<CameraSeeThrough>() != null) continue;
                        open = false;
                    }
                    if (open) return true;
                }
            return false;
        }

        // ------------------------------------------------------------------ the sky over a corridor's walls

        void Prepare()
        {
            prepared = true;
            laid.Clear();
            for (int i = 0; i < ways.Length; i++)
            {
                if (ways[i] == null || round.Corridors[i] == null) continue;
                holes[i] = round.Corridors[i].GetComponentsInChildren<Transform>().Any(t => t.name.StartsWith("Bay ")) ? KitHole : CodeHole;
                roofs[i] = Roof(round.Corridors[i], holes[i]);
                // A mini-game's court has a sky wall of its own toward the next place, or a ceiling (SectionCourtKit skies).
                if (round.Sections[i].GetComponent<SectionCourtDock>() == null)
                    walls[i, 0] = Sky(i, true);
                walls[i, 1] = Sky(i, false);
            }
            Debug.Log("[ChessFight] 코스 가리기: 통로 둘레의 하늘 벽" + laid);
        }

        // Every court has the same gallery behind its way out, open above: a floor (one plane, seen from above) that runs on
        // beside the corridor and over it, in the corridor's frame.
        const float GalleryFloor = 7.7f, GalleryHalf = 22.2f, GalleryEnd = 9f;
        const float Least = .5f;            // a sky wall stands at least so far into the corridor
        const float Beam = 2f;              // what can be seen through and reaches farther in is light or cloud, no part of a building
        const float SideHole = 6.95f;       // half the hole of the walls beside an open corridor: its outer plinths' faces

        // Four sky walls round the corridor, seen from the place before it (ahead) or after it: as near to that place as its own
        // pictures allow. A place with pictures that reach over the corridor's far mouth gets them just before that mouth, and
        // only as big as hides the place behind, so that what stands beside or over it stays in sight.
        // An open corridor's stand in its gate, where that is at the far mouth: nothing behind rises over it. What the place
        // behind has beside such a corridor is hidden by walls at this end and along both its sides.
        GameObject Sky(int way, bool ahead)
        {
            var c = round.Corridors[way];
            int own = placeOf[way] + (ahead ? 0 : 1), next = placeOf[way] + (ahead ? 1 : 0);
            float length = SectionCorridor.Length, hole = holes[way], lintel = 0f, gate = 0f;
            bool gated = roofs[way] == null && Gate(c, out gate, out lintel);
            if (!ahead) gate = length - gate;
            bool through = gated && gate > length * .5f;
            float last = length - .2f, nearest = float.MaxValue;        // from the own mouth; how near the other place comes to it
            if (through)
            {
                float front = float.MaxValue;
                foreach (var (r, rough) in Pictures(next, c))
                {
                    if (From(rough) >= gate) continue;
                    var b = Measured(c, r, rough);
                    float at = From(b);
                    nearest = Mathf.Min(nearest, at);
                    if (b.min.x < hole && b.max.x > -hole && b.max.y > lintel) front = Mathf.Min(front, at);
                }
                last = Mathf.Clamp(front - .05f, gate - .3f, gate);     // in the lintel, before what stands over it
            }
            float most = float.MinValue;
            string deepest = "";
            Bounds mine = new Bounds(new Vector3(0f, 0f, ahead ? 0f : length), Vector3.zero);
            var beyond = new List<string>();
            foreach (var (r, rough) in Pictures(own, c))
            {
                var b = rough;
                if (To(b) > Least - .05f) b = Measured(c, r, b);
                float reach = To(b);
                if (reach > Beam && SeenThrough(r)) continue;
                mine.Encapsulate(b);
                if (reach + .05f > last) beyond.Add(r.name);
                else if (reach > most) (most, deepest) = (reach, r.name);
            }
            // The stair hall's room begins this far into the corridor, and its picture is put on only as the camera comes near: a match lays
            // these walls from the course before, where the older hall under it is all there is to measure. A wall right behind that one
            // stood before the room's south windows. The court ends where the room begins (SectionPassage), its gallery's floor too.
            bool room = !ahead && round.Sections[way + 1].Id == GrandStairHall.Id;
            if (room && most < GrandStairHallPicture.Before) (most, deepest) = (GrandStairHallPicture.Before, GrandStairHallPicture.ViewName);
            bool over = beyond.Count > 0;
            float from = over || through ? last : Mathf.Max(Least, most + .05f);
            if (gated && !through && !over) from = Mathf.Max(from, gate - .3f);         // never before its own gate's face
            float left = -WallWide, right = WallWide, low = WallDeep, high = WallHigh;
            if (over)
            {
                var other = new Bounds(new Vector3(0f, 0f, ahead ? length : 0f), Vector3.zero);
                foreach (var (_, b) in Pictures(next, c)) other.Encapsulate(b);
                left = Mathf.Max(left, Mathf.Min(mine.min.x, other.min.x, -hole) - 4f);
                right = Mathf.Min(right, Mathf.Max(mine.max.x, other.max.x, hole) + 4f);
                low = Mathf.Max(low, Mathf.Min(other.min.y, -4f) - 4f);
                high = Mathf.Min(high, Mathf.Max(other.max.y, 12f) + 3f);
            }
            var top = new float[RoofLines];
            for (int i = 0; i < RoofLines; i++)
                top[i] = through ? lintel
                    // Before the gate or in it: inside its lintel; farther on, as high as a look up under the lintel goes.
                    : gated ? Mathf.Min(OpenTop, lintel + 1.3f * Mathf.Max(0f, from - gate - .5f))
                    : roofs[way] == null ? OpenTop
                    // At the far mouth a look up passes under the ceiling's end: the header over it hides what is above.
                    : roofs[way][i] + (over ? .4f : 0f);
            tops[way, ahead ? 0 : 1] = top;
            var holder = new GameObject(ahead ? "Sky before the next place" : "Sky before the last place").transform;
            holder.SetParent(c, false);
            holder.localPosition = new Vector3(0f, 0f, ahead ? from : length - from);
            holder.localRotation = Facing(ahead);                       // each looks toward its -z
            var roof = (float[])top.Clone();
            if (!ahead)
            {
                (left, right) = (-right, -left);
                System.Array.Reverse(roof);
            }
            var across = new float[RoofLines];
            for (int i = 0; i < RoofLines; i++) across[i] = RoofLine(hole, i);
            SectionCourtSky.Make(holder, new Vector3(left, low, 0f), new Vector3(-hole, high, 0f));
            SectionCourtSky.Make(holder, new Vector3(hole, low, 0f), new Vector3(right, high, 0f));
            SectionCourtSky.Make(holder, across, roof, high);
            SectionCourtSky.Make(holder, new Vector3(-hole, low, 0f), new Vector3(hole, HoleBelow, 0f));
            laid.Append("\n  통로 ").Append(way + 1).Append(ahead ? " 앞쪽" : " 뒤쪽").Append(": 입구에서 ").Append(from.ToString("0.0")).Append(" m, 구멍 위 ")
                .Append(roof[RoofLines / 2].ToString("0.0")).Append(" (양 끝 ").Append(roof[0].ToString("0.0")).Append("), 좌우 ").Append(left.ToString("0")).Append(" ~ ").Append(right.ToString("0"))
                .Append(", 높이 ").Append(low.ToString("0")).Append(" ~ ").Append(high.ToString("0"));
            if (gated) laid.Append(through ? " (건너편 문틀 안)" : " (문틀이 이쪽)");
            float here = Mathf.Max(Least, most + .05f);
            if (through && !over && nearest < last - .05f && here < last - .05f)
            {
                float a = ahead ? here : length - last, b = ahead ? last : length - here;
                foreach (float side in new[] { -1f, 1f })
                {
                    bool leftHand = side < 0f == ahead;                 // as seen by who looks at it
                    Piece(new Vector3(side * SideHole, 0f, ahead ? here : length - here), Facing(ahead), leftHand ? -WallWide : 0f, leftHand ? 0f : WallWide, WallDeep, WallHigh);
                    // Along the corridor, seen from inside it: the right one's own x runs back along the way.
                    Piece(new Vector3(side * SideHole, 0f, 0f), Quaternion.Euler(0f, side * 90f, 0f), side > 0f ? -b : a, side > 0f ? -a : b, WallDeep, WallHigh);
                }
                laid.Append(" (옆 장소가 통로 옆으로 ").Append((length - nearest).ToString("0.0")).Append(" m 들어와, 입구에서 ").Append(here.ToString("0.0")).Append(" m부터 양옆도 막음)");
            }
            if (!ahead && !room && length - from < GalleryEnd && round.Sections[way].GetComponent<SectionCourtDock>() != null)
            {
                Piece(new Vector3(0f, GalleryFloor + .01f, 0f), Quaternion.Euler(90f, 0f, 0f), -GalleryHalf, GalleryHalf, length - from, GalleryEnd + .1f);
                laid.Append(" (벽 앞에 남은 앞마당 회랑 바닥 ").Append((GalleryEnd - length + from).ToString("0.0")).Append(" m도 덮음)");
            }
            if (over) laid.Append(" (자기 그림이 벽 너머까지: ").Append(string.Join(", ", beyond.Take(8))).Append(')');
            else if (!through && from > Least) laid.Append(" (가장 깊은 자기 그림: ").Append(deepest).Append(')');
            holder.gameObject.SetActive(false);
            return holder.gameObject;

            float From(Bounds b) => ahead ? b.min.z : length - b.max.z;         // where it begins, seen from the own mouth
            float To(Bounds b) => ahead ? b.max.z : length - b.min.z;           // and ends

            // A piece of sky in the corridor's frame, from x0, y0 to x1, y1 in its own.
            void Piece(Vector3 at, Quaternion turn, float x0, float x1, float y0, float y1)
            {
                var t = new GameObject("Sky side").transform;
                t.SetParent(holder, false);
                t.SetPositionAndRotation(c.TransformPoint(at), c.rotation * turn);
                SectionCourtSky.Make(t, new Vector3(x0, y0, 0f), new Vector3(x1, y1, 0f));
            }
        }

        static Quaternion Facing(bool ahead) => ahead ? Quaternion.identity : Quaternion.Euler(0f, 180f, 0f);

        // A place's pictures that are drawn, with their boxes in the corridor's frame. A trail or a line that is not out lies at
        // the world's origin.
        IEnumerable<(Renderer, Bounds)> Pictures(int place, Transform frame)
        {
            foreach (var root in places[place].Roots)
            {
                if (root == null) continue;
                foreach (var r in root.GetComponentsInChildren<Renderer>())
                    if (r.enabled && !(r is ParticleSystemRenderer) && !(r is TrailRenderer) && !(r is LineRenderer) && (!r.forceRenderingOff || veiled.Contains(r)))
                        yield return (r, In(frame, r.bounds));
            }
        }

        // The box of a picture's own corners, where its mesh can be read: what a script or a turned model gives as its bounds may
        // be far more (the banquet's table cloth, kept drawn while it is thrown: 120 m).
        static Bounds Measured(Transform frame, Renderer r, Bounds rough)
        {
            var mesh = r is MeshRenderer && !r.isPartOfStaticBatch && r.TryGetComponent(out MeshFilter filter) ? filter.sharedMesh : null;
            if (mesh == null || !mesh.isReadable || mesh.vertexCount == 0) return rough;
            var to = frame.worldToLocalMatrix * r.transform.localToWorldMatrix;
            mesh.GetVertices(points);
            var box = new Bounds(to.MultiplyPoint3x4(points[0]), Vector3.zero);
            foreach (var p in points) box.Encapsulate(to.MultiplyPoint3x4(p));
            return box;
        }

        // Drawn after what is solid: glass, light, cloud.
        static bool SeenThrough(Renderer r)
        {
            r.GetSharedMaterials(paints);
            bool all = paints.Count > 0;
            foreach (var m in paints) all &= m != null && m.renderQueue > (int)RenderQueue.GeometryLast;
            return all;
        }

        static readonly List<Material> paints = new List<Material>();
        readonly System.Text.StringBuilder laid = new System.Text.StringBuilder();

        /// <summary>Where the sky walls stand, for the checks.</summary>
        public string Walls => laid.ToString();

        /// <summary>For the checks: has the corridor a roof?</summary>
        public bool Roofed(int way) => roofs[way] != null;

        /// <summary>For the checks: does a line of sight from `at` along `to`, in the corridor's frame, go through the opening its
        /// sky wall leaves (its mouth, where the court has a sky of its own), looking on (ahead) or back?</summary>
        public bool Open(int way, bool ahead, Vector3 at, Vector3 to, float slack)
        {
            var wall = walls[way, ahead ? 0 : 1];
            var top = tops[way, ahead ? 0 : 1] ?? roofs[way];
            float t = ((wall != null ? wall.transform.localPosition.z : ahead ? 0f : SectionCorridor.Length) - at.z) / to.z, hole = holes[way];
            if (!(t > 0f)) return false;
            float x = at.x + to.x * t, y = at.y + to.y * t;
            if (Mathf.Abs(x) > hole + slack || y < HoleBelow - slack) return false;
            if (top == null) return y <= OpenTop + slack;
            float line = Mathf.Clamp01((x + hole) / (2f * hole)) * (RoofLines - 1);
            int i = Mathf.Min((int)line, RoofLines - 2);
            return y <= Mathf.Lerp(top[i], top[i + 1], line - i) + slack;
        }

        // A world box in a frame turned about the vertical.
        static Bounds In(Transform frame, Bounds b)
        {
            Vector3 x = frame.InverseTransformDirection(Vector3.right) * b.extents.x, y = frame.InverseTransformDirection(Vector3.up) * b.extents.y,
                    z = frame.InverseTransformDirection(Vector3.forward) * b.extents.z;
            return new Bounds(frame.InverseTransformPoint(b.center), 2f * new Vector3(
                Mathf.Abs(x.x) + Mathf.Abs(y.x) + Mathf.Abs(z.x), Mathf.Abs(x.y) + Mathf.Abs(y.y) + Mathf.Abs(z.y), Mathf.Abs(x.z) + Mathf.Abs(y.z) + Mathf.Abs(z.z)));
        }

        // The gate frame of a corridor open to the sky, at its obstacle's end (MiniGamePalaceArt.CorridorPortal): where along the
        // way the middle of its lintel is, and how high.
        static bool Gate(Transform corridor, out float along, out float high)
        {
            along = high = 0f;
            foreach (var r in corridor.GetComponentsInChildren<Renderer>())
            {
                if (r.name != "Portal lintel") continue;
                var b = In(corridor, r.bounds);
                (along, high) = (b.center.z, b.center.y);
                return true;
            }
            return false;
        }

        const int RoofLines = 33;           // lines across the hole on which a corridor's roof is measured
        const float OpenTop = 8.6f;         // an open corridor's hole, with no gate to go by
        static float RoofLine(float hole, int i) => Mathf.Lerp(-hole, hole, i / (RoofLines - 1f));
        static readonly List<Vector3> points = new List<Vector3>();
        static readonly List<int> corners = new List<int>();

        // The outline of a corridor's roof, left to right, so that nothing shows between it and the sky wall: how high its
        // ceiling stands on each line (a vault falls to its sides). Null: open to the sky.
        static float[] Roof(Transform corridor, float hole)
        {
            bool any = false;
            var top = new float[RoofLines];
            for (int i = 0; i < RoofLines; i++) top[i] = float.MinValue;
            foreach (var r in corridor.GetComponentsInChildren<Renderer>())
            {
                bool ceiling = false;
                for (var t = r.transform; t != null && t != corridor && !ceiling; t = t.parent)
                    ceiling = t.name.StartsWith("CeilingBay") || t.name.StartsWith("Ceiling slab") || t.name.Contains("_CeilingBay") || t.name.StartsWith("Ceiling bay")
                        || t.name == "Ceiling";                         // a passage's, with its roof (R1192, SectionPassage)
                if (!ceiling) continue;
                any = true;
                var mesh = r.TryGetComponent(out MeshFilter filter) ? filter.sharedMesh : null;
                if (mesh == null || !mesh.isReadable)
                {
                    var b = In(corridor, r.bounds);
                    for (int i = 0; i < RoofLines; i++) if (RoofLine(hole, i) >= b.min.x && RoofLine(hole, i) <= b.max.x) top[i] = Mathf.Max(top[i], b.max.y);
                    continue;
                }
                var to = corridor.worldToLocalMatrix * r.transform.localToWorldMatrix;
                mesh.GetVertices(points);
                for (int i = 0; i < points.Count; i++) points[i] = to.MultiplyPoint3x4(points[i]);
                for (int part = 0; part < mesh.subMeshCount; part++)
                {
                    mesh.GetTriangles(corners, part);
                    for (int i = 0; i + 2 < corners.Count; i += 3)
                    {
                        Vector3 a = points[corners[i]], b = points[corners[i + 1]], c = points[corners[i + 2]];
                        Raise(top, hole, a, b);
                        Raise(top, hole, b, c);
                        Raise(top, hole, c, a);
                    }
                }
            }
            if (!any) return null;
            // Where there is none, past its edges: as high as on the nearest line that has one.
            var roof = new float[RoofLines];
            for (int i = 0; i < RoofLines; i++)
            {
                roof[i] = OpenTop;
                for (int off = 0; off < RoofLines; off++)
                {
                    float y = Mathf.Max(i >= off ? top[i - off] : float.MinValue, i + off < RoofLines ? top[i + off] : float.MinValue);
                    if (y == float.MinValue) continue;
                    roof[i] = y - .03f;
                    break;
                }
            }
            return roof;
        }

        // An edge of the roof: raises the lines it crosses to it.
        static void Raise(float[] top, float hole, Vector3 a, Vector3 b)
        {
            if (a.x > b.x) (a, b) = (b, a);
            float step = 2f * hole / (RoofLines - 1f);
            for (int i = Mathf.Max(0, Mathf.CeilToInt((a.x + hole) / step)); i < RoofLines && RoofLine(hole, i) <= b.x; i++)
                top[i] = Mathf.Max(top[i], b.x - a.x < .0001f ? Mathf.Max(a.y, b.y) : Mathf.Lerp(a.y, b.y, (RoofLine(hole, i) - a.x) / (b.x - a.x)));
        }

        void Wall(int way, int side, bool on)
        {
            var wall = walls[way, side];
            if (wall != null && wall.activeSelf != on) wall.SetActive(on);
        }

        // ------------------------------------------------------------------ pawns in the other places

        sealed class Shade
        {
            public readonly List<Renderer> Views = new List<Renderer>();
            public readonly List<ShadowCastingMode> Modes = new List<ShadowCastingMode>();

            public void Hide(Component pawn)
            {
                pawn.GetComponentsInChildren(true, found);
                foreach (var r in found)
                {
                    if (r.shadowCastingMode == ShadowCastingMode.ShadowsOnly) continue;
                    Views.Add(r);
                    Modes.Add(r.shadowCastingMode);
                    r.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
                }
                found.Clear();
            }

            public void Show()
            {
                for (int i = 0; i < Views.Count; i++) if (Views[i] != null) Views[i].shadowCastingMode = Modes[i];
                Views.Clear();
                Modes.Clear();
            }
        }

        static readonly List<Renderer> found = new List<Renderer>();
        readonly Dictionary<Component, Shade> pawns = new Dictionary<Component, Shade>();

        void Pawns(Spot s)
        {
            foreach (var body in ChessFight.Gameplay.TeamBodies.All)
            {
                var cols = body.Colliders;
                if (cols == null || cols.Length == 0 || cols[0] == null) continue;
                if (!(cols[0].GetComponentInParent<ChessFight.Gameplay.ICarriable>() is Component pawn) || pawn == null) continue;
                var at = Locate(cols[0].transform.position, s.Place);
                bool seen = at.Way >= 0 ? !ways[at.Way].Hidden : !places[at.Place].Hidden;
                if (seen)
                {
                    if (pawns.TryGetValue(pawn, out var was)) { was.Show(); pawns.Remove(pawn); }
                    continue;
                }
                if (!pawns.TryGetValue(pawn, out var shade)) pawns[pawn] = shade = new Shade();
                shade.Hide(pawn);
            }
        }

        // ------------------------------------------------------------------ for the checks

        public int Places => places.Length;
        public int PlaceNow => spot.Place;
        public bool HiddenNow(int place) => places[place].Hidden;
        /// <summary>Renderers the veil holds switched off (0 once it is off).</summary>
        public int Leftover() => veiled.Count(r => r != null);
        public string Say()
        {
            var text = new System.Text.StringBuilder("[ChessFight] 코스 가리기: 지금 ").Append(spot.Place + 1).Append("번 장소");
            for (int i = 0; i < places.Length; i++)
                text.Append(" · ").Append(i + 1).Append(places[i].Hidden ? " 숨김(그림 " + places[i].Off + ", 등 " + places[i].Dark + ")" : " 보임");
            return text.ToString();
        }
    }
}
