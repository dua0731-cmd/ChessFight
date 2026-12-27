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
    ///   over walls  while a neighbour is in view, walls of the scene's own sky round the corridor (SectionCourtSky) hide all of
    ///               it but what the corridor's opening shows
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
        const float CorridorNear = 30f;     // the corridor behind the camera is drawn this near
        const float Linger = 1.5f;          // seconds a place stays drawn after it was last seen
        const int LookEvery = 3;            // frames between looks through the corridors
        const int FirstNodes = 1500, LaterNodes = 60;   // objects gone through a frame as a place goes, and after
        const float PawnsEvery = .25f;
        const float CutMetres = 12f;        // the camera moved this far in a frame: a cut, the light goes with it at once
        const float Hole = 6.45f, HoleBelow = -1.2f, WallWide = 160f, WallHigh = 110f, WallDeep = -60f;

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
                if (ahead) ways[i].SeenUntil = until;
                if (!ahead && !behind) continue;
                float off = Off(round.Corridors[i], at);
                if (behind && off < CorridorNear) ways[i].SeenUntil = until;
                if (off < Near || look && off < Far && Through(round.Corridors[i], at, ahead))
                {
                    ways[i].SeenUntil = until;
                    places[ahead ? before + 1 : before].SeenUntil = until;
                }
            }
            for (int i = 0; i < places.Length; i++) Turn(places[i]);
            foreach (var w in ways) if (w != null) Turn(w);
            for (int i = 0; i < ways.Length; i++)
            {
                if (ways[i] == null || round.Corridors[i] == null) continue;
                int before = placeOf[i];
                bool both = !places[before].Hidden && !places[before + 1].Hidden;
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
                // A mini-game's court has a sky wall of its own toward the next place, or a ceiling (SectionCourtKit skies).
                if (round.Sections[i].GetComponent<SectionCourtDock>() == null)
                    walls[i, 0] = Sky(i, true);
                walls[i, 1] = Sky(i, false);
            }
            Debug.Log("[ChessFight] 코스 가리기: 통로 둘레의 하늘 벽" + laid);
        }

        // Four sky walls round the corridor, seen from the place before it (ahead) or after it: as near to that place as its own
        // pictures allow. A place with pictures that reach over the corridor's far mouth (the observatory's moon) gets them just
        // before that mouth, and only as big as hides the place behind, so that what stands beside or over it stays in sight.
        GameObject Sky(int way, bool ahead)
        {
            var c = round.Corridors[way];
            float last = SectionCorridor.Length - .2f, most = float.MinValue;
            var own = Box(placeOf[way] + (ahead ? 0 : 1), c, r =>
            {
                float reach = ahead ? r.max.z : SectionCorridor.Length - r.min.z;   // toward the other place, from its own mouth
                if (reach + .05f <= last) most = Mathf.Max(most, reach);
            });
            bool over = (ahead ? own.max.z : SectionCorridor.Length - own.min.z) + .05f > last;
            float from = over ? last : Mathf.Max(.5f, most + .05f);
            float left = -WallWide, right = WallWide, low = WallDeep, high = WallHigh;
            if (over)
            {
                var other = Box(placeOf[way] + (ahead ? 1 : 0), c, null);
                left = Mathf.Max(left, Mathf.Min(own.min.x, other.min.x, -Hole) - 4f);
                right = Mathf.Min(right, Mathf.Max(own.max.x, other.max.x, Hole) + 4f);
                low = Mathf.Max(low, Mathf.Min(other.min.y, -4f) - 4f);
                high = Mathf.Min(high, Mathf.Max(other.max.y, 12f) + 3f);
            }
            float top = Roof(c);
            var holder = new GameObject(ahead ? "Sky before the next place" : "Sky before the last place").transform;
            holder.SetParent(c, false);
            holder.localPosition = new Vector3(0f, 0f, ahead ? from : SectionCorridor.Length - from);
            holder.localRotation = ahead ? Quaternion.identity : Quaternion.Euler(0f, 180f, 0f);     // each looks toward its -z
            if (!ahead) (left, right) = (-right, -left);
            SectionCourtSky.Make(holder, new Vector3(left, low, 0f), new Vector3(-Hole, high, 0f));
            SectionCourtSky.Make(holder, new Vector3(Hole, low, 0f), new Vector3(right, high, 0f));
            SectionCourtSky.Make(holder, new Vector3(-Hole, top, 0f), new Vector3(Hole, high, 0f));
            SectionCourtSky.Make(holder, new Vector3(-Hole, low, 0f), new Vector3(Hole, HoleBelow, 0f));
            holder.gameObject.SetActive(false);
            laid.Append("\n  통로 ").Append(way + 1).Append(ahead ? " 앞쪽" : " 뒤쪽").Append(": 입구에서 ").Append(from.ToString("0.0")).Append(" m, 구멍 위 ")
                .Append(top.ToString("0.0")).Append(", 좌우 ").Append(left.ToString("0")).Append(" ~ ").Append(right.ToString("0"))
                .Append(", 높이 ").Append(low.ToString("0")).Append(" ~ ").Append(high.ToString("0"));
            if (over) laid.Append(" (자기 그림이 벽 너머까지: ").Append(string.Join(", ", beyond.Take(8))).Append(')');
            return holder.gameObject;

            // The box of a place's pictures in the corridor's frame.
            Bounds Box(int place, Transform frame, System.Action<Bounds> each)
            {
                if (each != null) beyond.Clear();
                var all = new Bounds();
                bool any = false;
                foreach (var root in places[place].Roots)
                {
                    if (root == null) continue;
                    foreach (var r in root.GetComponentsInChildren<Renderer>())
                    {
                        if (!r.enabled || r is ParticleSystemRenderer || r.forceRenderingOff && !veiled.Contains(r)) continue;
                        var b = In(frame, r.bounds);
                        if (any) all.Encapsulate(b); else { all = b; any = true; }
                        each?.Invoke(b);
                        if (each != null && (ahead ? b.max.z : SectionCorridor.Length - b.min.z) + .05f > last) beyond.Add(r.name);
                    }
                }
                return all;
            }
        }

        readonly List<string> beyond = new List<string>();
        readonly System.Text.StringBuilder laid = new System.Text.StringBuilder();

        /// <summary>Where the sky walls stand, for the checks.</summary>
        public string Walls => laid.ToString();

        // A world box in a frame turned about the vertical.
        static Bounds In(Transform frame, Bounds b)
        {
            Vector3 x = frame.InverseTransformDirection(Vector3.right) * b.extents.x, y = frame.InverseTransformDirection(Vector3.up) * b.extents.y,
                    z = frame.InverseTransformDirection(Vector3.forward) * b.extents.z;
            return new Bounds(frame.InverseTransformPoint(b.center), 2f * new Vector3(
                Mathf.Abs(x.x) + Mathf.Abs(y.x) + Mathf.Abs(z.x), Mathf.Abs(x.y) + Mathf.Abs(y.y) + Mathf.Abs(z.y), Mathf.Abs(x.z) + Mathf.Abs(y.z) + Mathf.Abs(z.z)));
        }

        // The top of a corridor's ceiling, so that nothing shows between it and the sky wall; an open one: over its gate.
        static float Roof(Transform corridor)
        {
            float top = 0f;
            foreach (var r in corridor.GetComponentsInChildren<Renderer>())
            {
                bool ceiling = false;
                for (var t = r.transform; t != null && t != corridor && !ceiling; t = t.parent)
                    ceiling = t.name.StartsWith("CeilingBay") || t.name.StartsWith("Ceiling slab") || t.name.Contains("_CeilingBay") || t.name.StartsWith("Ceiling bay");
                if (ceiling) top = Mathf.Max(top, In(corridor, r.bounds).max.y);
            }
            return top > 0f ? top - .03f : 8.6f;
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
