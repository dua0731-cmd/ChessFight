using System.Collections.Generic;
using ChessFight.Game;
using ChessFight.Network;
using UnityEngine;
using UnityEngine.Rendering;
using L = ChessFight.RagdollLab.PracticeYardLayout;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// This PC's own player and its two mouse buttons in the snow (R1159 ②; user 12-25: "눈싸움은 지금 그거 던질 때 일반적인 3인칭
    /// 게임에서 투사체를 던질 때처럼 해야 돼. 지금은 시점이 불편해 ... 눈을 보면서 우클릭을 하면은 던질 눈을 뭉치는 걸로").
    ///   The left button aims and throws like the matches' own aimed skills (the bishop's rope, the holy sword): with a ball in the
    ///   hand the camera stays where it was; held, it comes in over the shoulder, the way the ball will go is drawn from the hand
    ///   to where it will land, warm when that is somebody, and let go of it flies that very way - both are reckoned by Throw.
    ///   A short click throws at the middle of the screen without the camera moving at all. The right button calls it off.
    ///   The right button is also the pawn's grab, so what a press is for is settled as it goes down and holds until it is let go
    ///   of (TakesRight): for the snow when the player stands in it, or a step from it, with nobody and nothing within arm's reach
    ///   to lay hands on - or looks down at the snow, whoever stands there. Nowhere else does the snow take it.
    /// </summary>
    public sealed partial class YardSnow
    {
        /// <summary>How long the left button is held before the camera comes in (a shorter one is a quick throw), and how long
        /// it stays on the throw after (s).</summary>
        const float ViewAfter = 0.16f, ViewStays = 0.45f;
        /// <summary>Somebody this near in front (m) is for the hands, not the snow; how far off snow looked at is still at one's
        /// feet (m).</summary>
        const float HandsReach = 1.6f, LookReach = 2.2f;
        const float TraceStep = 0.04f, DotsApart = 0.34f, DotsRun = 2.2f, DotsFrom = 0.55f;
        const int MostDots = 130;
        static readonly Color32 AimLight = new Color32(255, 255, 255, 255), AimWarm = new Color32(255, 176, 56, 255);

        bool rightDown, rightSnow, calledOff, leftWas, aimArmed, aimsAtPawn;
        float aimFor, viewUntil = -1f;
        readonly Collider[] around = new Collider[24];

        // What is drawn of the aim.
        Transform sight, landing;
        Mesh dots;
        Material dotLook, ringLook;
        MeshRenderer sightDraw, landingDraw;
        readonly List<Vector3> way = new List<Vector3>(), corners = new List<Vector3>();
        readonly List<Vector2> cornerSpots = new List<Vector2>();
        readonly List<Color32> cornerColors = new List<Color32>();
        readonly List<int> cornerTris = new List<int>();

        /// <summary>This PC's player aims a ball: its pawn's arm is back, or the button is down and whoever simulates its pawn has
        /// not said so yet (its own screen does not wait for that).</summary>
        public bool Aims => aimFor > 0f;
        /// <summary>For the check: whether the way drawn now ends on somebody, and its last point.</summary>
        public bool AimsAtPawn => Aims && aimsAtPawn;
        public Vector3 AimEnds => way.Count > 0 ? way[way.Count - 1] : Vector3.zero;

        void ReadAim()
        {
            var me = course.Local;
            var play = PlayOf(me.Pawn);
            var phase = play != null && !me.Mounted ? play.Hands.Phase : SnowPhase.Empty;
            bool ball = play != null && phase != SnowPhase.Empty && play.Hands.HasBall, left = me.Talons, press = left && !leftWas;
            leftWas = left;
            if (press && (ball || phase == SnowPhase.Packing)) aimArmed = true;
            if (!left || calledOff || !(ball || phase == SnowPhase.Packing) || phase == SnowPhase.Throwing) aimArmed = false;
            calledOff = false;
            bool aims = phase == SnowPhase.Aiming || (aimArmed && phase != SnowPhase.Packing);
            aimFor = aims ? aimFor + Mathf.Max(Time.deltaTime, 1e-4f) : 0f;
            if (aimFor > ViewAfter) viewUntil = Time.time + ViewStays;
            else if (!aims && phase != SnowPhase.Throwing && phase != SnowPhase.Empty) viewUntil = -1f;   // called off: back at once
        }

        // The camera over the shoulder while the ball is aimed, and a moment on it after it was let go of.
        float ViewShare(Transform followed)
        {
            float other = viewBefore != null ? viewBefore(followed) : 0f;
            bool close = this != null && course != null && course.Pawn != null && course.Pawn.Snow != null && !course.Local.Mounted && Time.time < viewUntil;
            return Mathf.Max(other, close ? 1f : 0f);
        }

        // ------------------------------------------------------------------ the right button

        /// <summary>Whether this PC's right button, held or not, is the snow's just now (PracticeYardCourse, every frame).</summary>
        public bool TakesRight(bool down)
        {
            if (!down) return rightDown = rightSnow = false;
            if (rightDown) return rightSnow;
            rightDown = true;
            calledOff = Aims;
            return rightSnow = MeantForSnow();
        }

        bool MeantForSnow()
        {
            var me = course.Local;
            var pawn = me.Pawn;
            if (pawn == null || pawn.Snow == null || pawn.Hips == null || me.Mounted || me.Safe) return false;
            var hands = pawn.Snow.Hands;
            if (Aims || hands.Phase == SnowPhase.Aiming) return true;   // it calls the throw off
            if (hands.Phase != SnowPhase.Empty && hands.Phase != SnowPhase.Throwing) return !ToGrab(pawn);
            return InReach(pawn) != null || CanTake(pawn);   // a big ball to roll, or snow to pack
        }

        // Whether a press now takes up snow.
        bool CanTake(RagdollPawn pawn)
        {
            if (Mathf.Abs(Feet(pawn).y) > 0.2f || !OnSnow(pawn)) return false;   // in the air it reaches for a hold
            return !ToGrab(pawn) || LooksAtSnow(pawn);
        }

        // Somebody, or something at the height of the hands, right in front of it.
        bool ToGrab(RagdollPawn pawn)
        {
            Vector3 hips = pawn.Hips.position, front = Front(pawn), view = course.Orbit != null ? course.Orbit.FlatForward : front;
            foreach (var t in throwers)
            {
                if (t.pawn == null || t.pawn == pawn || t.pawn.Hips == null || !t.pawn.isActiveAndEnabled) continue;
                Vector3 to = t.pawn.Hips.position - hips;
                if (Mathf.Abs(to.y) > 1f) continue;
                to = Flat(to);
                float far = to.magnitude;
                if (far < HandsReach && (Vector3.Dot(to, front) > far * 0.5f || Vector3.Dot(to, view) > far * 0.5f)) return true;
            }
            int n = Physics.OverlapSphereNonAlloc(hips + Vector3.up * 0.22f + front * 0.48f, 0.38f, around, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
                if (around[i] != null && !pawn.Owns(around[i]) && !RagdollPawn.ColliderOwner.ContainsKey(around[i]) && OfBody(around[i].attachedRigidbody) == null) return true;
            return false;   // (what is made of snow is no hold)
        }

        // The middle of the screen lies on snow at its feet.
        bool LooksAtSnow(RagdollPawn pawn)
        {
            Vector3 at = AimAt(pawn, out var who);
            return who == null && Mathf.Abs(at.y) < 0.4f && YardSnowField.Enough(at) && Flat(at - pawn.Hips.position).magnitude < LookReach;
        }

        // ------------------------------------------------------------------ what is aimed at

        // The point in the world under the middle of this PC's screen: the first thing the view meets past its own pawn, or,
        // looking at the sky, some way along it. Somebody the view passes close by is met where it passes, and the point drawn in
        // onto its body: that is the help there is with aiming, a good palm's width of it.
        Vector3 AimAt(RagdollPawn mine, out RagdollPawn who)
        {
            who = null;
            var orbit = course.Orbit;
            Vector3 body = mine.Hips.position + Vector3.up * 0.3f;
            if (orbit == null) return body + mine.Facing * L.SnowAimSky;
            Vector3 eye = orbit.transform.position, look = orbit.transform.forward;
            float past = Mathf.Max(0f, Vector3.Dot(body - eye, look)) + 0.3f;
            float best = L.SnowAimFar + past;
            bool met = false;
            int n = Physics.RaycastNonAlloc(eye + look * past, look, hits, L.SnowAimFar, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                if (hits[i].collider == null || mine.Owns(hits[i].collider) || hits[i].distance + past >= best) continue;
                best = hits[i].distance + past;
                met = true;
            }
            Vector3 at = eye + look * (met ? best : past + L.SnowAimSky);
            foreach (var t in throwers)
            {
                if (t.pawn == null || t.pawn == mine || t.pawn.Hips == null || !t.pawn.isActiveAndEnabled) continue;
                // Its middle line, from over the feet to in the head.
                Vector3 up = t.pawn.Hips.transform.up, foot = t.pawn.Hips.position - up * (t.pawn.standHeight - 0.18f);
                float tall = RagdollPawn.PieceHeightOverPawn(t.pawn.Piece) - 0.36f;
                Vector3 off = eye - foot;
                float b = Vector3.Dot(look, up), d = Vector3.Dot(look, off), e = Vector3.Dot(up, off);
                float high = Mathf.Clamp(Mathf.Abs(1f - b * b) > 1e-4f ? (e - b * d) / (1f - b * b) : 0f, 0f, tall);
                Vector3 axis = foot + up * high;
                float along = Vector3.Dot(axis - eye, look);
                if (along < past || along > best + 0.4f) continue;
                Vector3 beside = eye + look * along - axis;
                if (beside.magnitude > 0.3f + along * 0.014f) continue;
                best = along;
                who = t.pawn;
                at = axis + Vector3.ClampMagnitude(beside, 0.13f);
            }
            return at;
        }

        // ------------------------------------------------------------------ the way it will go

        // Along the throw until it meets something, in short steps: the points passed, and what is met (false: the moat, the sky).
        bool Trace(RagdollPawn by, Vector3 from, Vector3 speed, List<Vector3> into, out Touched end)
        {
            into.Clear();
            into.Add(from);
            Vector3 at = from;
            for (float age = TraceStep; age < L.SnowFlies; age += TraceStep)
            {
                Vector3 next = At(from, speed, age);
                if (Touches(by, age - TraceStep, at, next, out end)) { into.Add(end.at); return true; }
                into.Add(next);
                at = next;
                if (next.y < L.WaterTopY) break;
            }
            end = default;
            return false;
        }

        void BuildSight()
        {
            dotLook = Own(LastSceneArt.Blended("yard aim dot", Own(Disc(false)), Color.white, false));
            ringLook = Own(LastSceneArt.Blended("yard aim ring", Own(Ring()), Color.white, false));
            dots = Own(new Mesh { name = "Yard aim way" });
            dots.MarkDynamic();
            sight = LastSceneArt.Part(transform, "Aim way", dots, dotLook, Vector3.zero, null, null, false).transform;
            landing = LastSceneArt.Part(transform, "Aim end", Own(Square()), ringLook, Vector3.zero, null, null, false).transform;
            sightDraw = sight.GetComponent<MeshRenderer>();
            landingDraw = landing.GetComponent<MeshRenderer>();
            sightDraw.receiveShadows = landingDraw.receiveShadows = false;
            sight.gameObject.SetActive(false);
            landing.gameObject.SetActive(false);
            var last = new GameObject("Aim (after the camera)").AddComponent<YardSnowSight>();
            last.transform.SetParent(transform, false);
            last.Drawn = DrawSight;
        }

        /// <summary>For the film, which turns the view when the frame's way has been drawn already.</summary>
        public void SightForFilm() => DrawSight();

        // Once the camera stands where this frame shows it from: the way ends under the middle of the screen, not a frame behind.
        void DrawSight()
        {
            if (sight == null || course == null) return;
            var pawn = course.Pawn;
            var orbit = course.Orbit;
            bool on = Aims && pawn != null && pawn.Hips != null && pawn.isActiveAndEnabled && orbit != null && pawn.Snow != null && pawn.Snow.Hands.HasBall;
            if (sight.gameObject.activeSelf != on) sight.gameObject.SetActive(on);
            if (!on)
            {
                way.Clear();
                aimsAtPawn = false;
                if (landing.gameObject.activeSelf) landing.gameObject.SetActive(false);
                return;
            }
            Vector3 aim = AimAt(pawn, out _), hips = pawn.Hips.transform.position;   // where the body is drawn, between two physics steps
            Throw(pawn, hips, aim, out Vector3 from, out Vector3 speed);
            bool met = Trace(pawn, from, speed, way, out var end);
            aimsAtPawn = met && end.who != null;
            Vector3 eye = orbit.transform.position, right = orbit.transform.right, up = orbit.transform.up;
            float come = Mathf.Clamp01(aimFor / 0.12f);
            Color32 colour = aimsAtPawn ? AimWarm : AimLight;
            Dot(eye, right, up, colour, come);
            if (landing.gameObject.activeSelf != met) landing.gameObject.SetActive(met);
            if (!met) return;
            float off = Vector3.Distance(eye, end.at), size;
            Quaternion turn;
            Vector3 at;
            if (aimsAtPawn)
            {
                // Round the place it will hit, in front of the body, whichever way that faces.
                Vector3 back = (eye - end.at).normalized;
                at = end.at + back * Mathf.Min(0.35f, off * 0.4f);
                turn = Quaternion.LookRotation(back, up);
                size = Mathf.Max(0.42f, off * 0.05f);
            }
            else
            {
                // Lying on what it meets, on top of the snow where there is some.
                at = end.at;
                if (end.normal.y > 0.6f && Mathf.Abs(at.y) < 0.3f) at.y = Mathf.Max(at.y, YardSnowField.Height(at.x, at.z));
                at += end.normal * 0.02f;
                turn = Quaternion.LookRotation(end.normal, Mathf.Abs(end.normal.y) > 0.9f ? Flat(speed) : Vector3.up);
                size = Mathf.Max(0.5f, off * 0.055f);
            }
            landing.SetPositionAndRotation(at, turn * Quaternion.Euler(0f, 0f, Time.time * 70f % 360f));
            landing.localScale = Vector3.one * (size * Mathf.Lerp(1.5f, 1f, come));
            ringLook.color = new Color32(colour.r, colour.g, colour.b, (byte)(235f * come));
        }

        // Dots along the way, running on towards its end; smaller far off, but never too small to see.
        void Dot(Vector3 eye, Vector3 right, Vector3 up, Color32 colour, float come)
        {
            corners.Clear();
            cornerSpots.Clear();
            cornerColors.Clear();
            cornerTris.Clear();
            float next = DotsFrom + Mathf.Repeat(Time.time * DotsRun, DotsApart), gone = 0f;
            for (int i = 1; i < way.Count && corners.Count < MostDots * 4; i++)
            {
                Vector3 a = way[i - 1], b = way[i];
                float piece = Vector3.Distance(a, b);
                while (next <= gone + piece && piece > 1e-5f && corners.Count < MostDots * 4)
                {
                    Vector3 at = Vector3.Lerp(a, b, (next - gone) / piece);
                    float size = Mathf.Clamp(Vector3.Distance(eye, at) * 0.0052f, 0.012f, 0.075f);
                    var c = colour;
                    c.a = (byte)(235f * come * Mathf.Clamp01((next - DotsFrom) / 0.8f));
                    int first = corners.Count;
                    corners.Add(at - right * size - up * size);
                    corners.Add(at - right * size + up * size);
                    corners.Add(at + right * size + up * size);
                    corners.Add(at + right * size - up * size);
                    cornerSpots.Add(new Vector2(0f, 0f)); cornerSpots.Add(new Vector2(0f, 1f)); cornerSpots.Add(new Vector2(1f, 1f)); cornerSpots.Add(new Vector2(1f, 0f));
                    for (int k = 0; k < 4; k++) cornerColors.Add(c);
                    cornerTris.Add(first); cornerTris.Add(first + 1); cornerTris.Add(first + 2);
                    cornerTris.Add(first); cornerTris.Add(first + 2); cornerTris.Add(first + 3);
                    next += DotsApart;
                }
                gone += piece;
            }
            dots.Clear();
            dots.SetVertices(corners);
            dots.SetUVs(0, cornerSpots);
            dots.SetColors(cornerColors);
            dots.SetTriangles(cornerTris, 0);
            dots.RecalculateBounds();
        }

        // One square, a metre wide, that looks along its own forward.
        static Mesh Square()
        {
            var mesh = new Mesh
            {
                name = "Yard aim end",
                vertices = new[] { new Vector3(-.5f, -.5f, 0f), new Vector3(-.5f, .5f, 0f), new Vector3(.5f, .5f, 0f), new Vector3(.5f, -.5f, 0f) },
                uv = new[] { new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f) },
                colors32 = new[] { AimLight, AimLight, AimLight, AimLight },
                triangles = new[] { 0, 1, 2, 0, 2, 3 },
            };
            mesh.RecalculateBounds();
            return mesh;
        }

        // A ring in four pieces round a dot, each with a dark rim: seen on snow as on a dark wall.
        static Texture2D Ring()
        {
            const int n = 128;
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float u = (x + .5f) / n * 2f - 1f, v = (y + .5f) / n * 2f - 1f, r = Mathf.Sqrt(u * u + v * v);
                    float gap = Mathf.Min(Mathf.Abs(u), Mathf.Abs(v));   // how near one of the two axes: open there
                    float band = Mathf.Min(0.09f - Mathf.Abs(r - 0.8f), gap - 0.13f), spot = 0.1f - r;
                    float inside = Mathf.Max(band, spot);
                    float white = Mathf.Clamp01(inside * n * 0.4f), all = Mathf.Clamp01((inside + 0.05f) * n * 0.4f) * 0.75f;
                    byte light = (byte)(white * 255f);
                    px[y * n + x] = new Color32(light, light, light, (byte)(Mathf.Max(all, white) * 255f));
                }
            var t = new Texture2D(n, n, TextureFormat.RGBA32, true) { name = "Yard aim end", wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            t.SetPixels32(px);
            t.Apply(true);
            return t;
        }
    }
}
