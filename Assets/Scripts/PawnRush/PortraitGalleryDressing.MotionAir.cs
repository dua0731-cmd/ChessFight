using System;
using System.Collections;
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
                p.Drive = t =>
                {
                    pivot.rotation = host.rotation * Quaternion.Euler(0f, RestorerYaw(t), 0f);
                    float k = (float)T.Mod(t, T.SeeCycle), walk = T.SeeL / T.RestorerV;
                    double laps = Math.Floor(t / T.SeeCycle) * 2.0 * T.SeeL;
                    if (k < T.RestorerPaint) return PortraitGalleryPerson.Loop("brush", k);
                    k -= T.RestorerPaint;
                    if (k < walk) return PortraitGalleryPerson.Walk((float)(laps + k * T.RestorerV), "bucket_walk");
                    k -= walk;
                    if (k < T.RestorerPaint) return PortraitGalleryPerson.Loop("brush", k);
                    k -= T.RestorerPaint;
                    return PortraitGalleryPerson.Walk((float)(laps + T.SeeL + k * T.RestorerV), "bucket_walk");
                };
                var bal = p.gameObject.AddComponent<PortraitGalleryAirBalance>();
                bal.Configure(GetComponentInChildren<SeesawPlank>(true), host, pivot, FindChild(host, "PG restorer's brush"));
            }

            // G4: the store keeper (in the store's model, in the section's frame)
            var store = ModelOn(transform, "pg_g4_store");
            if (store != null)
            {
                var p = Stand(this, store, "pg_g4_store_keeper", "rook_storekeeper", out var pivot);
                if (p != null)
                {
                    made++;
                    p.Hold("pull");
                    p.Hold("push");
                    var frame = transform;
                    var at = frame.InverseTransformPoint(pivot.position);
                    float face = 0f;
                    p.Drive = t =>
                    {
                        // the gate that moves next (or now): toward it, along the way
                        int g = Busy(t, out float since, out bool home);
                        float want = g < 0 ? 270f : (T.GateZ[g] > at.z ? 180f : 0f);   // + z: facing it means front +z
                        face = Mathf.MoveTowardsAngle(face, want, 240f * Time.deltaTime);
                        pivot.rotation = frame.rotation * Quaternion.Euler(0f, face, 0f);
                        if (g < 0) return PortraitGalleryPerson.Loop("look", t, 1.1);
                        // pull from 0.3 s before it starts out (the reach), then held; push as it goes home, then held
                        return home ? PortraitGalleryPerson.Once("push", since) : PortraitGalleryPerson.Once("pull", since);
                    };
                }
            }

            // G5: the crews' workers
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
                        p.Drive = t =>
                        {
                            // facing the beam (the crew's -x), as the cradle leans
                            pivot.rotation = model.rotation * Quaternion.Euler(0f, 270f, 0f);   // the model's own half turn + 90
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

        // The restorer's heading on the plank (degrees about its up, the person's front = +z at 0 ... see Person): painting
        // toward the brush's side, walking toward the end he goes to; half a second to turn.
        static float RestorerYaw(double t)
        {
            float k = (float)T.Mod(t, T.SeeCycle), walk = T.SeeL / T.RestorerV, p = T.RestorerPaint;
            // the four legs: paint (east end), walk west, paint (west end), walk east
            float[] at = { 0f, p, p + walk, 2f * p + walk, T.SeeCycle };
            float[] yaw = { 270f, 180f, 270f, 360f };
            for (int i = 0; i < 4; i++)
                if (k < at[i + 1])
                {
                    float before = yaw[(i + 3) % 4] - (i == 0 ? 360f : 0f);
                    return Mathf.LerpAngle(before, yaw[i], T.Ease((k - at[i]) / .5f));
                }
            return 270f;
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

    // Laid over the restorer's clip each frame, after the Animation has posed him (LateUpdate; every bone is keyed on
    // every frame, so nothing adds up): the seesaw's tilt taken out of his upper body (feet on the plank, the body near
    // upright), his arms going out from his sides as the plank swings, and the long brush, while shown, hanging from
    // his hand and sweeping the portrait with its strokes. Visible only: the plank, its timing and its colliders are
    // SeesawPlank's; the brush picture is only shown and hidden there.
    public sealed class PortraitGalleryAirBalance : MonoBehaviour
    {
        const float Upright = .75f, ArmsPerRate = 2f, ArmsMax = 16f, BrushLever = 2.2f, BrushMeanSeconds = 1.2f;

        SeesawPlank plank;
        Transform host, pivot, brush, spine, armL, armR, hand;
        Vector3 brushPos0, brushTop0, brushTip0, handMean;
        Quaternion brushRot0;
        float lastAngle, rate;
        bool hadBrush;

        public void Configure(SeesawPlank seesaw, Transform restorer, Transform personPivot, Transform longBrush)
        {
            plank = seesaw;
            host = restorer;
            pivot = personPivot;
            brush = longBrush;
            spine = Bone("spine");
            armL = Bone("upper_arm.L");
            armR = Bone("upper_arm.R");
            hand = Bone("hand.R");
            if (brush != null)
            {
                // where the brush hangs from the restorer (PortraitGalleryBuilder.Devices: its slab, top to tip)
                brushPos0 = brush.localPosition;
                brushRot0 = brush.localRotation;
                brushTop0 = new Vector3(.4f, 1.2f, 0f);
                brushTip0 = new Vector3(.9f, -3.2f, .3f);
            }
            if (plank != null) lastAngle = plank.Angle;
        }

        Transform Bone(string name)
        {
            foreach (var t in GetComponentsInChildren<Transform>(true))
                if (t.name == name) return t;
            return null;
        }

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

            // the arms out from the sides as it swings (and a little with the slope itself)
            float out_ = Mathf.Min(ArmsMax, Mathf.Abs(rate) * ArmsPerRate + Mathf.Abs(plank.Angle) * .4f);
            var up = pivot.up;
            var left = Vector3.Cross(pivot.rotation * Vector3.back, up).normalized;   // the figure's front is the pivot's -z
            Out(armL, -up, left, out_);
            Out(armR, -up, -left, out_);

            BrushFollows();
        }

        static void Out(Transform arm, Vector3 down, Vector3 side, float degrees)
        {
            if (arm == null || degrees <= .01f) return;
            float a = degrees * Mathf.Deg2Rad;
            arm.rotation = Quaternion.FromToRotation(down, down * Mathf.Cos(a) + side * Mathf.Sin(a)) * arm.rotation;
        }

        // The brush's top goes with the hand's stroke (about its mean over a second) and its tip, on the portrait, sweeps
        // BrushLever times as far: a long brush worked from the hand.
        void BrushFollows()
        {
            if (brush == null || hand == null) return;
            bool shown = brush.gameObject.activeInHierarchy;
            if (!shown) { hadBrush = false; return; }
            var h = hand.position;
            if (!hadBrush) { handMean = h; hadBrush = true; }
            handMean = Vector3.Lerp(handMean, h, 1f - Mathf.Exp(-Time.deltaTime / BrushMeanSeconds));
            var stroke = Vector3.ClampMagnitude(h - handMean, .35f);
            var top = host.TransformPoint(brushTop0);
            var tip = host.TransformPoint(brushTip0);
            var turn = Quaternion.FromToRotation(tip - top, tip + stroke * BrushLever - (top + stroke));
            var restPos = brush.parent.TransformPoint(brushPos0);
            brush.rotation = turn * (brush.parent.rotation * brushRot0);
            brush.position = top + stroke + turn * (restPos - top);
        }
    }
}
