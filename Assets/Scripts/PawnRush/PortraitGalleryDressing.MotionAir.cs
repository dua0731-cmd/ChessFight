using System;
using System.Collections;
using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;
using T = ChessFight.PawnRush.PortraitGalleryTimes;

namespace ChessFight.PawnRush
{
    // G3 / G4 / G5 people with bones (pg-air, 2026-12-13; the user "기물에 리깅을 넣어서 자연스럽게 애니메이션을 넣어"), on
    // pg-floor's rig (PortraitGalleryDressing.Motion: Person, Drive). Each rigged person stands where the still one of the
    // zone's model stood, under it (so whatever moves the model - the device, PortraitGalleryAirFx's sways - carries it),
    // and shows what the obstacle clock says, the same on every PC; the still one stops drawing (its far half too).
    // The zone's own clips are pg_air_clips.py's (pg_rig.py ZONE_CLIPS); 12-13 "더 사실적이게": weight, bracing, recoil.
    //   G3  the restorer walks the plank with a full bucket in each hand (bucket_walk: shoulders down, a heavy step, its
    //       steps matched to the metres), turns at each end and paints the portrait below with the whole arm (brush:
    //       ready, stroke, lift off, dab). PortraitGalleryAirBalance lays on top: the body kept near upright as the
    //       plank tilts, the arms going out as it swings, and the long brush following the hand.
    //   G4  the store keeper turns to the rack that moves, hooks it and draws it out leaning back on braced legs (pull),
    //       jolted forward as it stops; pushes it home with his weight forward (push), rebounding as it stops.
    //   G5  each crew's two workers shake their hands out and reach up as the board is gripped (raise), give at the
    //       knees as its weight comes on (take), hold it while it swings over (hold_up) and set it down (set_down); the
    //       second a beat behind the first.
    // R1083 12-16 (the user, with pictures: "모든 기물 애니메이션을 자기가 무슨 역할을 하는 지 알 수 있게 다듬어" · the
    // restorer "다시 돌아갈 때 뒤로 워킹을 해서 부자연스럽고 붓을 칠 할 때 또 붓이 너무 커서 ... 붓을 칠하는 동작 실제 손
    // 위치" · a G5 worker "그냥 만세 하는 느낌이야 ... 목적과 역할을 부여해"): the rig's front is its pivot's +z (Person),
    // and these three were turned as if it were -z - the restorer walked backward both ways and painted facing away from
    // the brush, the keeper and the workers faced away from the rack and the board. Turned round. And:
    //   G3  the buckets stand one at each end of the plank, where she stops; she walks with the brush (pg_g3_hand_brush,
    //       1.6 m, a 7.5 cm head, in the 3.2 m one's stead) on her shoulder, and at each end bends to dip it in the
    //       bucket and leans out over the edge for two strokes down (paint_stop), both hands on it (PortraitGalleryReach).
    //   G5  each worker works a hook pole (pg_g5_hook_pole): hooks the board's near edge as it is gripped, heaves it off
    //       the beam, guides it over while it is in reach and lets go as it goes down, his hands on the pole.
    public sealed partial class PortraitGalleryDressing
    {
        static readonly Action<PortraitGalleryDressing> MotionAir = d =>
        {
            if (!RiggedPeople || !Application.isPlaying) return;
            d.StartCoroutine(d.RigAir());
        };

        // A frame later: PortraitGalleryDressing.Lod has hung the still people's far halves under them by then.
        IEnumerator RigAir()
        {
            yield return null;
            int made = 0;

            // G3: the restorer
            foreach (var host in FindAll("PG restorer"))
            {
                var model = ModelOn(host, "pg_g3_restorer");
                if (model == null) continue;
                var p = Stand(this, model, "PG person bishop restorer", "bishop_restorer", out var pivot);
                if (p == null) continue;
                made++;
                bool stops = p.Has("paint_stop");   // the rig made before R1083 12-16 has the old clips only
                if (stops) p.Hold("paint_stop");
                p.Drive = t =>
                {
                    pivot.rotation = host.rotation * Quaternion.Euler(0f, RestorerYaw(t), 0f);
                    float stop = RestorerStop(t, out _);
                    if (stop >= 0f)
                    {
                        float u = RestorerClip(stop);
                        return stops ? PortraitGalleryPerson.Once("paint_stop", u) : PortraitGalleryPerson.Loop("brush", u);
                    }
                    return PortraitGalleryPerson.Walk(RestorerWalked(t));
                };
                var dips = BucketsToEnds(model, host);
                var work = WorkCanvases(this, host);
                // the brush is hers now (shown all the time - on her shoulder, in her hands), not the device's
                var brushHost = FindChild(host, "PG restorer's brush");
                var brush = brushHost != null ? ModelOn(brushHost, "pg_g3_hand_brush") : null;
                if (brush != null) brush.SetParent(host, true);
                // R1083 12-16 (the user: "응, 옮겨줘" - her collider where she is drawn): the still model stood her feet
                // 0.22 m east of her body's box (host -0.06, -0.22); stood on the box's middle instead, so the box is
                // round her and she is RestorerInset from either end alike
                var feet = host.InverseTransformPoint(pivot.position);
                pivot.position = host.TransformPoint(new Vector3(0f, feet.y, 0f));
                var bal = p.gameObject.AddComponent<PortraitGalleryAirBalance>();
                bal.Configure(GetComponentInChildren<SeesawPlank>(true), host, pivot, brush, dips.east, dips.west, work.east, work.west);
            }

            // G4: the store keeper (in the store's model, in the section's frame)
            var store = ModelOn(transform, "pg_g4_store");
            if (store != null)
            {
                var p = Stand(this, store, "pg_g4_store_keeper", "rook_storekeeper", out var pivot);
                if (p != null)
                {
                    made++;
                    // R1083 12-16 (the user: "자기가 무슨 역할을 하는 지 알 수 있게"): his hook pole - the still keeper's, hidden
                    // with him - in his right hand again: it goes with the hand (the rig stands in the still one's pose
                    // when it is made, so the pole keeps its grip)
                    var still = FindChild(store, "pg_g4_store_keeper");
                    var hookPole = still != null ? FindChild(still, "pg_g4_hook_pole") : null;
                    var handR = FindChild(p.transform, "hand.R");
                    if (hookPole != null && handR != null)
                    {
                        hookPole.SetParent(handR, true);
                        foreach (var r in hookPole.GetComponentsInChildren<Renderer>(true))
                        {
                            r.forceRenderingOff = false;
                            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                        }
                    }
                    p.Hold("pull");
                    p.Hold("push");
                    var frame = transform;
                    var at = frame.InverseTransformPoint(pivot.position);
                    float face = 0f;
                    p.Drive = t =>
                    {
                        // the gate that moves next (or now): toward it, along the way
                        int g = Busy(t, out float since, out bool home);
                        // the rig's front is the pivot's +z (R1083 12-16: these were the -z ones, he faced away)
                        float want = g < 0 ? 90f : (T.GateZ[g] > at.z ? 0f : 180f);
                        face = Mathf.MoveTowardsAngle(face, want, 240f * Time.deltaTime);
                        pivot.rotation = frame.rotation * Quaternion.Euler(0f, face, 0f);
                        if (g < 0) return PortraitGalleryPerson.Loop("look", t, 1.1);
                        // pull from 0.3 s before it starts out (the reach), then held; push as it goes home, then held
                        return home ? PortraitGalleryPerson.Once("push", since) : PortraitGalleryPerson.Once("pull", since);
                    };
                }
            }

            // G5: the crews' workers
            var beam = GetComponentInChildren<BeamBoards>(true);
            for (int c = 0; c < T.Crews; c++)
            {
                int crew = c;
                foreach (var host in FindAll("PG hanging crew " + (c + 1)))
                {
                    var model = ModelOn(host, "pg_g5_crew");
                    if (model == null) continue;
                    int who = 0;
                    foreach (var (still, body) in new[] { ("PG person knight worker", "knight_worker"), ("PG person rook worker", "rook_worker") })
                    {
                        var p = Stand(this, model, still, body, out var pivot);
                        if (p == null) continue;
                        made++;
                        p.Hold("raise");
                        p.Hold("take");
                        p.Hold("set_down");
                        // the second worker a beat behind the first, each crew a little apart: not in step
                        float lag = who++ * .07f + crew * .02f;
                        var work = p.gameObject.AddComponent<PortraitGalleryPoleWork>();
                        work.Configure(this, crew, pivot, model, beam);
                        p.Drive = t =>
                        {
                            // facing the beam (the crew's -x), as the cradle leans: the model's own half turn + 90 turns
                            // the rig's front (+z) to the model's +x, the crew's -x
                            pivot.rotation = model.rotation * Quaternion.Euler(0f, 90f, 0f);
                            T.Crew(crew, t, out _, out float r);
                            float u = r - lag, w = T.BoardWarn, l = w + T.BoardLift, s = l + T.BoardSwing;
                            if (u < 0f) return PortraitGalleryPerson.Once("set_down", 9f);   // still letting go of the last
                            if (u < w) return PortraitGalleryPerson.Once("raise", u);          // shake out, reach up
                            if (u < l) return PortraitGalleryPerson.Once("take", u - w);       // its weight comes on
                            if (u < s) return PortraitGalleryPerson.Loop("hold_up", u - l);    // it swings over
                            return PortraitGalleryPerson.Once("set_down", u - s);
                        };
                    }
                }
            }
            Debug.Log("[초상화 회랑 입히기] 움직이는 사람 " + made + "명 (G3 복원가 · G4 창고지기 · G5 일꾼)");
        }

        // R1083 12-16 (the user, a picture of her at the plank's end: "여기 기물이 판자에 통과 되고"; then "응, 옮겨줘" - her
        // collider too): she stands RestorerInset short of each end (T.RestorerStands moves the host, her body's collider
        // and her picture; her weight on the plank still goes to the end), where at the stop her end of the plank is down
        // by up to 1.1 m and the fixed plank's end went through her. So her stop starts RestorerInset / RestorerV before
        // the clock's and ends as long after it (she waits there; paint_stop is slowed to fit), and her walk is that much
        // shorter at each side.
        public const float RestorerInset = T.RestorerInset;
        static float InsetTime => RestorerInset / T.RestorerV;
        public static float RestorerStopLength => T.RestorerPaint + 2f * InsetTime;

        // Her drawn cycle from the start of the east stop: east stop, walk west, west stop, walk east.
        static float RestorerPhase(double t) => (float)T.Mod(t + InsetTime, T.SeeCycle);

        // Seconds into her drawn stop (-1: walking), and whether it is the west end's.
        public static float RestorerStop(double t, out bool west)
        {
            float s = RestorerPhase(t), w = T.RestorerPaint + T.SeeL / T.RestorerV;
            west = s >= w;
            if (s < RestorerStopLength) return s;
            if (s >= w && s < w + RestorerStopLength) return s - w;
            return -1f;
        }

        // A time in her drawn stop as a time of paint_stop (2.5 s, the clock's stop).
        public static float RestorerClip(float stop) => stop * T.RestorerPaint / RestorerStopLength;

        // The metres she has walked (the walk clip's steps go with them).
        static float RestorerWalked(double t)
        {
            float s = RestorerPhase(t), S = RestorerStopLength, w = T.RestorerPaint + T.SeeL / T.RestorerV, leg = T.SeeL - 2f * RestorerInset;
            // R1083 (12-18 Steam test): the laps counted modulo 1000, in double: online the clock is Steam's Unix seconds,
            // and her metres since its zero (about 1.3e9) only had 128 m steps as a float - her walk clip stood still online.
            // Offline (the clock from 0) nothing changes for 1000 laps (7 h); online her step jumps once every 7 h, on every
            // PC alike.
            double laps = Math.Floor((t + InsetTime) / T.SeeCycle) % 1000.0 * 2.0 * leg;
            if (s < w) return (float)(laps + Mathf.Clamp((s - S) * T.RestorerV, 0f, leg));
            return (float)(laps + leg + Mathf.Clamp((s - w - S) * T.RestorerV, 0f, leg));
        }

        // The restorer's heading on the plank (degrees about its up, the person's front = +z at 0 ... see Person): painting
        // over the +x edge (where the bucket and the brush are), walking toward the end she goes to (+z west, -z east);
        // half a second to turn. R1083 12-16: was 270 / 180 / 270 / 360, every one half a turn off (she walked backward).
        static float RestorerYaw(double t)
        {
            float k = RestorerPhase(t), S = RestorerStopLength, w = T.RestorerPaint + T.SeeL / T.RestorerV;
            // the four drawn legs: paint (east end), walk west, paint (west end), walk east
            float[] at = { 0f, S, w, w + S, T.SeeCycle };
            float[] yaw = { 90f, 0f, 90f, 180f };
            for (int i = 0; i < 4; i++)
                if (k < at[i + 1])
                {
                    float before = yaw[(i + 3) % 4];
                    return Mathf.LerpAngle(before, yaw[i], T.Ease((k - at[i]) / .5f));
                }
            return 90f;
        }

        // Which gate's rack the keeper works at t (sliding out, standing across, sliding home), how long since its pull -
        // or, going home, its push - began (0.3 s before the slide), and whether it is going home; -1 when both rest in
        // the bay. Of two, the one whose move began last (he turns to it as it starts).
        static int Busy(double t, out float since, out bool home)
        {
            since = 0f;
            home = false;
            int busy = -1;
            float best = float.MaxValue;
            for (int g = 0; g < T.GateZ.Length; g++)
            {
                float k = (float)T.Mod(t - T.GateAt[g], T.GateCycle), tin = T.GateCycle - T.GateShut - 2f * T.GateMove;
                if (k < tin - .3f) continue;
                float back = tin + T.GateMove + T.GateShut;
                float s = k >= back - .3f ? k - (back - .3f) : k - (tin - .3f);
                if (s >= best) continue;
                best = s;
                busy = g;
                since = s;
                home = k >= back - .3f;
            }
            return busy;
        }

        // R1083 12-16: the restorer's two buckets no longer slide along the plank before and behind her: one stands at each
        // end by the edge, in front of where she stops (yellow east, blue west), and she dips the brush in it there. Each
        // bucket's parts (its pail and its paint, "... #RRGGBB") go under a holder made where they were (so the paint's
        // own local place, which PortraitGalleryAirFx sloshes, stays as it was), and the holder onto the plank. Returns
        // the paint's middle at its top in the plank's frame (the restorer's parent), where the brush dips.
        const float BucketBy = .28f;   // the bucket off her middle toward her right (-z)
        static (Vector3 east, Vector3 west) BucketsToEnds(Transform model, Transform host)
        {
            var plank = host.parent;
            // in front of her right foot where she stops (RestorerInset in from the end; she faces +x, her right is -z)
            float stand = T.SeeHalf - RestorerInset;
            var east = new Vector3(host.localPosition.x + .3f, .26f, -stand - BucketBy);
            var west = new Vector3(east.x, east.y, stand - BucketBy);
            if (plank == null) return (east, west);
            foreach (var (colour, end) in new[] { ("yellow", -1f), ("blue", 1f) })
            {
                var parts = new List<Transform>();
                foreach (var r in model.GetComponentsInChildren<Renderer>(true))
                    if (r.name.StartsWith("pg_g3_paint_bucket_" + colour, StringComparison.Ordinal)) parts.Add(r.transform);
                if (parts.Count == 0) continue;
                var holder = new GameObject("PG restorer's bucket (" + colour + ")").transform;
                holder.SetParent(parts[0].parent, false);
                foreach (var x in parts) x.SetParent(holder, false);
                holder.SetParent(plank, true);
                var pail = PlankBounds(parts, plank, false);
                var want = new Vector3(east.x, 0f, end * stand - BucketBy);
                holder.localPosition += want - new Vector3(pail.center.x, pail.min.y, pail.center.z);
                var paint = PlankBounds(parts, plank, true);
                var dip = paint.size.sqrMagnitude > 0f ? new Vector3(paint.center.x, paint.max.y - .03f, paint.center.z)
                                                       : want + Vector3.up * .26f;
                if (end < 0f) east = dip; else west = dip;
            }
            return (east, west);
        }

        // R1083 12-16 (the user: "붓을 칠하는 동작 실제 손 위치"; the portrait under the bridge hangs 1.9 m below her plank,
        // past a hand brush's reach, and her strokes went into the air): at each end, where she stops, a small canvas on
        // the plank's north (+x) edge (pg_g3_work_canvas, half painted - the queen east, the crown still life west); her
        // strokes land on it. Visible only, outside the plank. Returns the middle of each canvas's face in the plank's
        // frame. Then (the user: "붓을 칠하는 과정이 자연스럽지 않아 붓이 좀 긴 것도 있고 페인트를 바르는게 좀 어색해") it
        // hung under the edge and she bent out over it with a 1.6 m brush; now it stands on a small easel clamped to the
        // edge, its face toward her at chest height WorkCanvasOut beyond the edge, right in front of her, and she paints
        // it standing with a 0.8 m brush.
        public const float WorkCanvasOut = .3f, WorkCanvasMid = .55f + .23f, WorkCanvasBy = .1f;
        static (Vector3 east, Vector3 west) WorkCanvases(PortraitGalleryDressing d, Transform host)
        {
            var plank = host.parent;
            float edge = 1.1f, top = 0f;
            var board = plank != null ? FindChild(plank, "PG seesaw plank board") : null;
            if (board != null && board.parent == plank)
            {
                edge = board.localPosition.x + board.localScale.x * .5f;
                top = board.localPosition.y + board.localScale.y * .5f;
            }
            float stand = T.SeeHalf - RestorerInset;
            var east = new Vector3(edge + WorkCanvasOut, top + WorkCanvasMid, -stand - WorkCanvasBy);
            var west = new Vector3(east.x, east.y, stand - WorkCanvasBy);
            if (plank == null) return (east, west);
            foreach (var (v, z) in new[] { ("a", east.z), ("b", west.z) })   // (the model's origin: the plank's top outer edge)
            {
                var fbx = Resources.Load<GameObject>("PortraitGallery/Models/G3/pg_g3_work_canvas_" + v);
                if (fbx == null) continue;
                var go = Instantiate(fbx, plank, false);
                go.name = "PG restorer's work canvas (" + v + ")";
                // the model's +z (Blender -y) turned out over the plank's +x edge, its origin on the edge at the plank's
                // top; its face looks back in at her
                go.transform.localPosition = new Vector3(edge, top, z);
                go.transform.localRotation = Quaternion.LookRotation(Vector3.right, Vector3.up);
                foreach (var c in go.GetComponentsInChildren<Collider>(true)) Destroy(c);
                d.PaintModel(go);
                foreach (var r in go.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            return (east, west);
        }

        // The box round the parts' meshes in the plank's frame: the paint ("#") or the rest.
        static Bounds PlankBounds(List<Transform> parts, Transform frame, bool paint)
        {
            bool any = false;
            var b = new Bounds();
            foreach (var x in parts)
            {
                if (x.name.Contains("#") != paint || !x.TryGetComponent<MeshFilter>(out var mf) || mf.sharedMesh == null) continue;
                var mb = mf.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var c = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f));
                    var at = frame.InverseTransformPoint(x.TransformPoint(c));
                    if (!any) { b = new Bounds(at, Vector3.zero); any = true; }
                    else b.Encapsulate(at);
                }
            }
            return b;
        }

        // The rigged `body` in the still `name`'s stead (feet at its bounds' foot, under it): the still one - and anything
        // hung under it, its far half - stops drawing.
        static PortraitGalleryPerson Stand(PortraitGalleryDressing d, Transform model, string name, string body, out Transform pivot)
        {
            pivot = null;
            var still = FindChild(model, name);
            if (still == null || !still.TryGetComponent<Renderer>(out var r)) return null;
            var b = r.bounds;
            foreach (var x in still.GetComponentsInChildren<Renderer>(true)) x.forceRenderingOff = true;
            var p = d.Person(still, body);
            if (p == null) { foreach (var x in still.GetComponentsInChildren<Renderer>(true)) x.forceRenderingOff = false; return null; }
            pivot = p.transform.parent;
            pivot.position = new Vector3(b.center.x, b.min.y, b.center.z);
            // what stays of the model (the restorer's two buckets, the crews' cradles) casts no shadow: the lighting kept
            // these models' own shadow for the still people they held (G9: models cast none; main 12-13, perf.txt 12:31 -
            // pg_g3_restorer's 4.3만 shadow triangles were its buckets)
            foreach (var x in model.GetComponentsInChildren<Renderer>(true))
                if (!x.forceRenderingOff) x.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return p;
        }
    }

    // Laid over the restorer's clip each frame, after the Animation has posed her (LateUpdate): the seesaw's tilt taken out
    // of her upper body (feet on the plank, the body near upright) and, while she walks, her free (left) arm going out
    // from her side as the plank swings. R1083 12-16: and her brush (pg_g3_hand_brush) - on her right shoulder while she
    // walks, the handle in her right hand; at each end (the clock's stop, paint_stop) off the shoulder as she turns to
    // the edge, its head dipped in the bucket at her feet, then out over the edge for two strokes down and back onto the
    // shoulder - and where her hand holds it (PortraitGalleryReach, after this). R1083 12-16 (the user: "페인트 칠하는
    // 기물도 조금 이상해"): the model has a paint pot in each hand (they cannot come off it). Her left hand keeps its pot
    // and stays off the brush (on it, that pot went through the shaft); the right holds the brush with its pot - the hand
    // placed so the pot's mouth (pg_rig.py's mark pot_mouth.R) is on the shaft, the brush going in at it (it ran across
    // the pot). Visible only: the plank, its timing and its colliders are SeesawPlank's.
    public sealed class PortraitGalleryAirBalance : MonoBehaviour
    {
        const float Upright = .75f, ArmsPerRate = 2f, ArmsMax = 16f;
        // pg_g3_hand_brush.py: its bristles' tip at its origin, the handle up its +y to here
        public const float BrushLength = .8f;   // R1083 12-16: was 1.63 (the user: "붓이 좀 긴 것도 있고")
        const float HandsApart = .34f;

        SeesawPlank plank;
        Transform host, pivot, brush, spine, armL, mouth;
        Vector3 mouthOff;   // where the right hand is aimed off its grip, so the pot's mouth comes onto the shaft
        Vector3 dipEast, dipWest;                 // the buckets' paint, in the plank's frame (the host's parent)
        Vector3 workEast, workWest;               // the work canvases' faces' middles, the same
        Vector3 gripR, gripL;
        float weightL;

        public void Configure(SeesawPlank seesaw, Transform restorer, Transform personPivot, Transform handBrush, Vector3 east, Vector3 west,
                              Vector3 canvasEast, Vector3 canvasWest)
        {
            workEast = canvasEast;
            workWest = canvasWest;
            plank = seesaw;
            host = restorer;
            pivot = personPivot;
            brush = handBrush;
            dipEast = east;
            dipWest = west;
            spine = Bone("spine");
            armL = Bone("upper_arm.L");
            mouth = Bone("pot_mouth.R");
            if (plank != null) lastAngle = plank.Angle;
            if (brush != null)
            {
                var reach = PortraitGalleryReach.On(this);
                reach.Add("R", () => (gripR - mouthOff, 1f), () => Elbow(1f));
                if (mouth != null) gameObject.AddComponent<PortraitGalleryAirBalanceAfter>().balance = this;
                reach.Add("L", () => (gripL, weightL), () => Elbow(-1f));
            }
        }

        float lastAngle, rate;

        Transform Bone(string name)
        {
            foreach (var t in GetComponentsInChildren<Transform>(true))
                if (t.name == name) return t;
            return null;
        }

        // the elbows down by her sides and a little out
        Vector3 Elbow(float side) => pivot.position + pivot.up * .62f + pivot.right * (side * .45f) - pivot.forward * .05f;

        void LateUpdate()
        {
            if (plank == null || pivot == null) return;
            float dt = Mathf.Max(Time.deltaTime, 1e-4f);
            rate = Mathf.Lerp(rate, (plank.Angle - lastAngle) / dt, 1f - Mathf.Exp(-dt / .25f));
            lastAngle = plank.Angle;

            // the plank's tilt taken out of the upper body (the legs stay with the plank)
            if (spine != null)
            {
                var tilt = Quaternion.FromToRotation(host.up, Vector3.up);
                spine.rotation = Quaternion.Slerp(Quaternion.identity, tilt, Upright) * spine.rotation;
            }

            // her drawn stop (short of the plank's end - PortraitGalleryDressing.RestorerStop), as paint_stop's time
            float stop = PortraitGalleryDressing.RestorerStop(ObstacleClock.Now, out bool west);
            if (stop >= 0f) stop = PortraitGalleryDressing.RestorerClip(stop);
            Vector3 dip = west ? dipWest : dipEast, work = west ? workWest : workEast;

            // her free arm out from her side as it swings (and a little with the slope itself); the front is the pivot's +z
            if (stop < 0f && armL != null)
            {
                float out_ = Mathf.Min(ArmsMax, Mathf.Abs(rate) * ArmsPerRate + Mathf.Abs(plank.Angle) * .4f);
                if (out_ > .01f)
                {
                    float a = out_ * Mathf.Deg2Rad;
                    Vector3 down = -pivot.up, side = -pivot.right;
                    armL.rotation = Quaternion.FromToRotation(down, down * Mathf.Cos(a) + side * Mathf.Sin(a)) * armL.rotation;
                }
            }
            Brush(stop, dip, work);
        }

        // The brush's tip and where her upper hand holds it, and how much the lower hand is on it, at this point of a stop
        // (-1: walking): keys of the stop, eased from one to the next. Points in the host's frame: x out over the edge, z
        // along the plank (the brush's dip point and the work canvas given in the plank's).
        void Brush(float stop, Vector3 dipPlank, Vector3 workPlank)
        {
            if (brush == null) return;
            CarryPose(out var tip, out var hold);
            weightL = 0f;
            if (stop >= 0f)
            {
                var plankT = host.parent;
                Vector3 dip = plankT != null ? plankT.TransformPoint(dipPlank) : host.position;
                Vector3 dipL = host.InverseTransformPoint(dip);
                // the canvas stands at the plank's edge in front of her, its face toward her (R1083 12-16, again): the tip
                // just off its face, two strokes down it where the painting meets the bare primed linen (on her left of
                // its middle, +z); her hand at arm's length in front of her right shoulder, going down with each stroke
                Vector3 cv = plankT != null ? host.InverseTransformPoint(plankT.TransformPoint(workPlank)) : new Vector3(.85f, .78f, 0f);
                float fx = cv.x - .012f, sz = cv.z + .07f, hx = cv.x - .48f;
                float me = host.InverseTransformPoint(pivot.position).z;   // where she stands along the plank
                float hi = cv.y + .15f, lo = cv.y - .13f;
                Vector3 H(float x, float y, float z) => host.TransformPoint(new Vector3(x, y, z));
                Vector3 up = host.up;
                // (time, tip, the upper hand); the times are paint_stop's: turn_to .45, dip .75, stir .9, rise 1.05,
                // lean 1.35, down 1.62, lean 1.82, down2 2.02, lean 2.2, upright 2.5
                var keys = new (float t, Vector3 tip, Vector3 hold)[]
                {
                    (0f, tip, hold),
                    (.5f, dip + up * .22f, H(dipL.x - .05f, .92f, dipL.z + .02f)),
                    (.72f, dip, H(dipL.x - .04f, .8f, dipL.z + .02f)),
                    (.86f, dip + host.TransformVector(new Vector3(.03f, 0f, .03f)), H(dipL.x - .02f, .8f, dipL.z + .05f)),
                    (1.02f, dip + up * .3f, H(dipL.x - .02f, 1f, dipL.z + .04f)),
                    (1.35f, H(fx, hi, sz - .02f), H(hx, 1.1f, me - .17f)),
                    (1.62f, H(fx, lo, sz), H(hx + .03f, .95f, me - .15f)),
                    (1.82f, H(fx, hi, sz + .02f), H(hx, 1.08f, me - .15f)),
                    (2.02f, H(fx, lo, sz + .03f), H(hx + .03f, .94f, me - .13f)),
                    (2.2f, H(fx - .1f, cv.y + .02f, sz + .03f), H(hx - .05f, 1f, me - .16f)),
                    (2.5f, tip, hold),
                };
                for (int i = 0; i + 1 < keys.Length; i++)
                {
                    if (stop > keys[i + 1].t) continue;
                    float u = Smooth((stop - keys[i].t) / (keys[i + 1].t - keys[i].t));
                    tip = Vector3.Lerp(keys[i].tip, keys[i + 1].tip, u);
                    hold = Vector3.Lerp(keys[i].hold, keys[i + 1].hold, u);
                    break;
                }
                // (the left hand stays off the brush: it holds her pot - R1083 12-16)
            }

            // along the shaft: the upper hand no further than the handle's end allows, the lower one below it
            Vector3 shaft = hold - tip;
            float reach = shaft.magnitude;
            Vector3 axis = reach > 1e-4f ? shaft / reach : pivot.up;
            float upper = Mathf.Min(reach, BrushLength - .06f), lower = Mathf.Max(.15f, upper - HandsApart);
            Vector3 top = tip + axis * upper, low = tip + axis * lower;
            // walking: the right hand holds it in front of the shoulder (the one grip); stopping: the left takes the top of
            // the handle and the right goes down it
            gripR = Vector3.Lerp(top, low, weightL);
            gripL = top;

            var x = Vector3.ProjectOnPlane(pivot.right, axis);
            if (x.sqrMagnitude < 1e-6f) x = Vector3.ProjectOnPlane(pivot.forward, axis);
            x.Normalize();
            brush.SetPositionAndRotation(tip, Quaternion.LookRotation(Vector3.Cross(x, axis), axis));
        }

        // Walking: in her right hand at her side, the head down and forward (wet - it would drip on her), the handle's
        // end up behind the hand (R1083 12-16, again: the 1.6 m one rode on her shoulder; held up, the 0.8 m one went
        // through her big head and hat brim).
        void CarryPose(out Vector3 tip, out Vector3 hold)
        {
            Vector3 o = pivot.position, up = pivot.up, f = pivot.forward, r = pivot.right;
            hold = o + r * .3f + up * .85f + f * .1f;
            tip = hold + (-up * .8f + f * .5f + r * .1f).normalized * (BrushLength - .22f);
        }

        static float Smooth(float x)
        {
            x = Mathf.Clamp01(x);
            return x * x * (3f - 2f * x);
        }

        // After PortraitGalleryReach has put the hand: how far the pot's mouth is from the grip on the shaft, taken off
        // the hand's aim from the next frame (half of it a frame: the hand's turn changes a little with where it is aimed)
        internal void AfterReach()
        {
            if (mouth == null || brush == null) return;
            mouthOff = Vector3.ClampMagnitude(mouthOff + (mouth.position - gripR) * .5f, .35f);
        }
    }

    [DefaultExecutionOrder(2100)]
    public sealed class PortraitGalleryAirBalanceAfter : MonoBehaviour
    {
        internal PortraitGalleryAirBalance balance;
        void LateUpdate()
        {
            if (balance != null && balance.isActiveAndEnabled) balance.AfterReach();
        }
    }

    // R1083 12-16 (the user, of a G5 worker: "그냥 만세 하는 느낌이야 판을 뒤지는데 목적과 역할을 부여해 더 실사 적인
    // 애니메이션을 만들어"): a crew's worker and his hook pole (pg_g5_hook_pole, 1.9 m to the hook). The boards he moves lie
    // 2 m over his cradle, out of a hand's reach: as a board is gripped he lifts the pole and hooks its near edge from
    // below (the warning), and the hook stays on that edge - wherever BeamBoards.PosePicture's lift, swing and tilt take
    // it, at his own place along it - while it is in reach (the one further from where it goes lets go as it swings
    // away); as it goes down he unhooks and holds the pole up again, ready for the next. His hands on the pole
    // (PortraitGalleryReach: the right high, the left low). The edge is worked out from the same clock as the board's
    // picture, so it matches on every PC. Visible only.
    public sealed class PortraitGalleryPoleWork : MonoBehaviour
    {
        // pg_g5_hook_pole.py: the foot at its origin, the shaft up its +y to the hook's root at PoleLength, the hook's prong
        // out along its +x; where it holds the board's edge, from the foot
        public const float PoleLength = 1.9f, Hook = 1.96f;
        const float HandsApart = .42f, Reach = 1.48f;

        int crew;
        Transform pivot, model, beam, pole;
        Vector3 gripR, gripL;

        public void Configure(PortraitGalleryDressing d, int crewIndex, Transform personPivot, Transform crewModel, BeamBoards beamBoards)
        {
            crew = crewIndex;
            pivot = personPivot;
            model = crewModel;
            beam = beamBoards != null ? beamBoards.transform : null;
            var fbx = Resources.Load<GameObject>("PortraitGallery/Models/G5/pg_g5_hook_pole");
            if (fbx == null || beam == null) return;
            pole = new GameObject("PG crew worker's hook pole").transform;
            pole.SetParent(crewModel, false);
            // pg_kit.export writes -Z forward, Y up: a half turn about y lands Blender x, y, z on x, z, y (HangOn's)
            var turn = new GameObject("pg_g5_hook_pole (model)").transform;
            turn.SetParent(pole, false);
            turn.localRotation = Quaternion.Euler(0f, 180f, 0f);
            var go = Instantiate(fbx, turn, false);
            go.name = fbx.name;
            foreach (var c in go.GetComponentsInChildren<Collider>(true)) Destroy(c);
            d.PaintModel(go);
            foreach (var r in go.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var reach = PortraitGalleryReach.On(this);
            reach.Add("R", () => (gripR, 1f), () => Elbow(1f));
            reach.Add("L", () => (gripL, 1f), () => Elbow(-1f));
        }

        Vector3 Elbow(float side) => pivot.position + pivot.up * .6f + pivot.right * (side * .45f) - pivot.forward * .05f;

        void LateUpdate()
        {
            if (pole == null || pivot == null) return;
            double t = ObstacleClock.Now;
            T.Crew(crew, t, out int s, out float r);
            int to = T.Target(s);
            Vector3 up = pivot.up, f = pivot.forward;
            // the pole's lower part sits at his belly; held up in front of him while it hooks nothing
            Vector3 belly = pivot.position + up * .95f + f * .2f + pivot.right * .04f;
            Vector3 ready = pivot.position + up * 2.15f + f * .32f;
            Vector3 edge = Edge(t, s, r, belly);
            float layAt = T.BoardWarn + T.BoardLift + T.BoardSwing;
            float w = Smooth(r / .45f);
            w = Mathf.Min(w, 1f - Smooth((r - layAt - .08f) / .3f));
            if (to < 0) w = Mathf.Min(w, 1f - Smooth((r - T.BoardWarn - T.BoardLift + .1f) / .25f));   // the last board goes off the end
            w *= 1f - Smooth((Vector3.Distance(edge, belly) - (Reach - .12f)) / .15f);           // out of reach: let go
            Vector3 tip = Vector3.Lerp(ready, edge, w);

            Vector3 axis = (tip - belly).normalized;   // foot to hook
            float d = Vector3.Distance(tip, belly);
            Vector3 foot = tip - axis * Hook;
            gripR = foot + axis * Mathf.Clamp(Hook - d + .12f, .5f, PoleLength - .1f);
            gripL = gripR - axis * HandsApart;
            var x = Vector3.ProjectOnPlane(f, axis);
            if (x.sqrMagnitude < 1e-6f) x = Vector3.ProjectOnPlane(up, axis);
            x.Normalize();
            pole.SetPositionAndRotation(foot, Quaternion.LookRotation(Vector3.Cross(x, axis), axis));
        }

        // The board's near edge (the crews' side, +x on the beam) on its underside, at the worker's place along it, at this
        // point of the crew's step: in its slot during the warning, then as BeamBoards.PosePicture lifts, swings and lays it.
        Vector3 Edge(double t, int s, float r, Vector3 at)
        {
            int from = T.Source(s), to = T.Target(s);
            float zFrom = BeamBoards.SlotZ(from), zTo = to >= 0 ? BeamBoards.SlotZ(to) : zFrom + 1.6f;
            float u = r - T.BoardWarn, lift = 0f, z = zFrom, tilt = 0f, y = -.065f;
            if (u >= 0f)
            {
                if (u < T.BoardLift) { float k = u / T.BoardLift; lift = .7f * k; tilt = 35f * k; }
                else if (u < T.BoardLift + T.BoardSwing) { lift = .7f; z = Mathf.Lerp(zFrom, zTo, T.Ease((u - T.BoardLift) / T.BoardSwing)); tilt = 35f; }
                else { float k = Mathf.Clamp01((u - T.BoardLift - T.BoardSwing) / T.BoardLay); lift = .7f * (1f - k); z = zTo; tilt = 35f * (1f - k); }
                y = lift;
            }
            float half = T.BridgeL / T.Slots * .5f - .12f;
            float along = Mathf.Clamp(beam.InverseTransformPoint(at).z - z, -half, half);
            var local = new Vector3(0f, y, z) + Quaternion.Euler(0f, 0f, -tilt) * new Vector3(PortraitGalleryBuilder.BoardWide * .5f, -.06f, along);
            return beam.TransformPoint(local);
        }

        static float Smooth(float x)
        {
            x = Mathf.Clamp01(x);
            return x * x * (3f - 2f * x);
        }
    }
}
