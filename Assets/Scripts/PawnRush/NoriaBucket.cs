using System.Collections.Generic;
using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;
using CY = ChessFight.Network.CarriageYardEasyRules;

namespace ChessFight.PawnRush
{
    // R1057: one bucket of the Royal Carriage Yard's lifting waterwheel as a noria (YardRelief, beat 8 of the easy way;
    // CarriageYardEasyRules has the numbers and why). It hangs level from two iron pins on the wheel's rims, between two
    // paddles, and is carried a quarter turn at a time: at the basin's edge its near gate is let down into the water and
    // it is walked into (its floor 3 cm over the quay), at the top its front gate is let down and it is walked out of onto
    // the landing (a 0.15 m step up); whoever is still in it as it leaves is pushed off onto the landing (on the PC that
    // moves characters). Until its bar comes round for it, it waits on the basin's bottom, out of sight.
    //
    // Its own kinematic body (an Obstacle: a pure function of the obstacle clock), so it carries whoever stands in it the
    // way every moving floor here does; its two gates are obstacles of their own (NoriaGate). Its frame: the pins'
    // middle, the wheel's orientation (x along the axle, y up, z towards the landing). Built on an inactive object by
    // Make, which switches it on.
    public sealed class NoriaBucket : Obstacle
    {
        const float PushForward = 3.5f, PushUp = 2.5f, PushAgain = 1.5f;

        VerticalWaterwheel wheel;
        int index;
        Renderer[] look = new Renderer[0];
        bool shown = true;
        readonly Dictionary<ICharacterDriver, float> pushed = new Dictionary<ICharacterDriver, float>();

        public int Index => index;
        public int Pushed { get; private set; }

        // Bucket `index` of `wheel` (whose Noria must already be on), under `parent`, with its two gates and its brackets
        // on the wheel.
        public static NoriaBucket Make(VerticalWaterwheel wheel, int index, Transform parent)
        {
            var go = new GameObject("Noria bucket " + (index + 1));
            go.SetActive(false);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(wheel.Axle, wheel.Upright);
            var self = go.AddComponent<NoriaBucket>();
            self.wheel = wheel;
            self.index = index;
            self.SetPhase(wheel.Phase);
            self.Build();
            Brackets(wheel, index);
            var gates = new[] { NoriaGate.Make(wheel, index, false, parent), NoriaGate.Make(wheel, index, true, parent) };
            go.SetActive(true);
            foreach (var gate in gates) gate.gameObject.SetActive(true);
            return self;
        }

        // ------------------------------------------------------------------ the bucket

        static float FloorTop => (float)-CY.Hang;
        static float Bottom => (float)(-CY.Hang - CY.Floor);
        static float WallTop => (float)(-CY.Hang + CY.Wall);

        void Build()
        {
            Material oak = YardRelief.Mat("RCY_Oak", YardKit.WoodLight), timber = YardRelief.Mat("RCY_Timber", YardKit.WoodDark),
                     iron = YardRelief.Mat("RCY_Iron", YardKit.Iron);
            float half = (float)CY.HalfWidth, board = (float)CY.Board, near = (float)CY.Near, far = (float)CY.Far;
            float z0 = -near + board, z1 = far - board, inner = half - board;
            // The floor between its gates: oak planks running along it on two timber bearers.
            Solid("Bucket floor", new Vector3(0f, FloorTop - (float)CY.Floor * .5f, (z0 + z1) * .5f), new Vector3(2f * inner, (float)CY.Floor, z1 - z0), true);
            ReliefWay.Piece(transform, "Floor", new Vector3(0f, FloorTop - (float)CY.Floor * .5f, (z0 + z1) * .5f), new Vector3(2f * inner, (float)CY.Floor, z1 - z0), oak, 1f);
            for (float x = -inner + .36f; x < inner - .1f; x += .36f)
                ReliefWay.Piece(transform, "Floor seam", new Vector3(x, FloorTop + .002f, (z0 + z1) * .5f), new Vector3(.018f, .004f, z1 - z0 - .04f), timber, 1f);
            foreach (float z in new[] { z0 + .2f, z1 - .2f })
                ReliefWay.Piece(transform, "Floor bearer", new Vector3(0f, Bottom - .04f, z), new Vector3(2f * half - .04f, .08f, .12f), timber, 1f);
            // Its sides: full height from the near end to NotchFrom, lower round the pins to SideTo (the front gate's sides
            // go on from there). Timber boards, an iron band round the top.
            float notchFrom = (float)CY.NotchFrom, sideTo = (float)CY.SideTo, low = FloorTop + (float)CY.NotchHigh;
            foreach (float s in new[] { -1f, 1f })
            {
                float x = s * (half - board * .5f);
                Side(s, "Side", x, Bottom, WallTop, -near, notchFrom, timber);
                Side(s, "Side by the pin", x, Bottom, low, notchFrom, sideTo, timber);
                ReliefWay.Piece(transform, "Side band", new Vector3(x, WallTop - .04f, (-near + notchFrom) * .5f), new Vector3(board + .012f, .08f, notchFrom + near), iron, 1f);
                ReliefWay.Piece(transform, "Side band", new Vector3(x, Bottom + .06f, (-near + sideTo) * .5f), new Vector3(board + .012f, .08f, sideTo + near), iron, 1f);
                // The pin it hangs from, through the side into the bracket on the rim, and the strap down the side to the floor.
                ReliefWay.Piece(transform, "Hanger strap", new Vector3(s * (half + .006f), (Bottom + .07f) * .5f, -.02f), new Vector3(.012f, .07f - Bottom, .12f), iron, 1f);
                YardKit.Cylinder(transform, "Pin", new Vector3(s * 1.19f, 0f, 0f), Vector3.right, .13f, .15f, iron, YardKit.Solid.None);
            }
            look = GetComponentsInChildren<Renderer>(true);
        }

        void Side(float s, string name, float x, float y0, float y1, float z0, float z1, Material material)
        {
            var size = new Vector3((float)CY.Board, y1 - y0, z1 - z0);
            var at = new Vector3(x, (y0 + y1) * .5f, (z0 + z1) * .5f);
            Solid(name, at, size, false);
            ReliefWay.Piece(transform, name, at, size, material, 1f);
        }

        // A collider of the bucket's own (unseen): its floor is walked on, its sides are never climbed.
        void Solid(string name, Vector3 at, Vector3 size, bool walked)
        {
            var go = new GameObject(name + " (solid)");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = at;
            go.AddComponent<BoxCollider>().size = size;
            if (walked) go.AddComponent<CourseFloor>();
            go.AddComponent<NoClimbSurface>();
        }

        // The iron brackets on the wheel's rims its pins turn in (drawn, on the wheel: they go round with it), against the
        // rims' inside faces and out past them to the bars' radius.
        static void Brackets(VerticalWaterwheel wheel, int index)
        {
            var iron = YardRelief.Mat("RCY_Iron", YardKit.Iron);
            float at = (float)CY.BarLocalOf(index), r = (float)CY.BarRadius;
            var turn = Quaternion.AngleAxis(at, Vector3.right);
            var holder = new GameObject("Noria bracket " + (index + 1)).transform;
            holder.SetParent(wheel.transform, false);
            holder.localRotation = turn;
            foreach (float s in new[] { -1f, 1f })
            {
                ReliefWay.Piece(holder, "Bracket plate", new Vector3(s * 1.19f, (4.75f + r + .14f) * .5f, 0f), new Vector3(.05f, r + .14f - 4.75f, .2f), iron, 1f);
                YardKit.Cylinder(holder, "Bracket boss", new Vector3(s * 1.2f, r, 0f), Vector3.right, .22f, .07f, iron, YardKit.Solid.None);
            }
        }

        // ------------------------------------------------------------------ its motion

        CY.Noria Schedule => wheel != null ? wheel.NoriaSchedule : default;

        protected override void Evaluate(double time, out Vector3 position, out Quaternion rotation)
        {
            rotation = StartRotation;
            if (wheel == null || !wheel.IsNoria) { position = StartPosition; return; }
            CY.Pivot(Schedule, index, time, out double y, out double z);
            position = StartPosition + StartRotation * new Vector3(0f, (float)y, (float)z);
        }

        // Whether it has left the bottom (drawn), at this PC's obstacle clock.
        public static bool Up(VerticalWaterwheel wheel, int index) =>
            wheel != null && wheel.IsNoria && CY.Picked(wheel.NoriaSchedule, index, ObstacleClock.Now + wheel.Phase) > 0.0;

        void LateUpdate()
        {
            bool show = Up(wheel, index);
            if (show == shown) return;
            shown = show;
            foreach (var r in look) if (r != null) r.enabled = show;
        }

        protected override void FixedUpdate()
        {
            base.FixedUpdate();
            if (!ObstacleClock.Authority || wheel == null || !wheel.IsNoria) return;
            if (!CY.PushOut(Schedule, index, ObstacleClock.Now + phase)) return;
            // Whoever is still in it at the exit: off onto the landing, the way the wheel lets its handle riders go.
            float now = Time.time;
            var forward = Vector3.ProjectOnPlane(StartRotation * Vector3.forward, Vector3.up).normalized;
            float half = (float)(CY.HalfWidth - CY.Board), near = (float)CY.Near, far = (float)CY.Far;
            foreach (var driver in YardKit.CharactersNear(transform.position, 2.5f))
            {
                var hips = driver.FollowTarget;
                if (hips == null) continue;
                var local = Quaternion.Inverse(transform.rotation) * (hips.position - transform.position);
                if (Mathf.Abs(local.x) > half || local.z < -near || local.z > far + .1f || local.y < FloorTop - .1f || local.y > FloorTop + 2.2f) continue;
                if (pushed.TryGetValue(driver, out float last) && now - last < PushAgain) continue;
                var owner = driver as Component;
                var hits = owner != null ? owner.GetComponentInParent<IHitReceiver>() : null;
                if (hits == null) continue;
                var body = hips.GetComponent<Rigidbody>();
                if (body != null && body.isKinematic) continue;   // a network puppet: its own PC moves it
                hits.ApplyHit(forward * PushForward + Vector3.up * PushUp, 0f, 0f, true);
                pushed[driver] = now;
                Pushed++;
            }
        }
    }
}
