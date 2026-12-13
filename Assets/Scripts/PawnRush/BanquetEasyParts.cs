using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;
using BE = ChessFight.Network.BanquetEasyRules;

namespace ChessFight.PawnRush
{
    // R1059 (the grand banquet hall's easy way, GrandBanquetHallBuilder.Relief.cs): the things the relief adds to the hall's
    // own carriers and floors. Every pose is a function of the obstacle clock (from the moment the relief came, or the
    // carrier's own eased schedule), so every PC shows the same and nothing is sent.

    // Beat 1: a waiter lifting his tray to the long table's height. His whole root rises (BanquetWaiter: the tray, the
    // plate stack and whoever stands on them go up with it, carried); this keeps his body, head and arm on the floor - in
    // the physics step where the step has his root, in the picture where the frame draws it - and shows what lifts the
    // tray: a brass pole from his hand up under it, as long as the lift.
    [DefaultExecutionOrder(200)]
    public sealed class BanquetWaiterBody : MonoBehaviour
    {
        public const string PoleName = "BH waiter lift pole";
        // Where his hand holds the tray (the builder's arm ends there) and the pole's top, inside the tray.
        const float PoleX = .3f, Hand = GrandBanquetHallBuilder.TrayY - .05f, PoleTop = GrandBanquetHallBuilder.TrayY - .1f, PoleWide = .1f;

        BanquetWaiter waiter;
        Transform[] parts = new Transform[0];
        Vector3[] at = new Vector3[0];
        Transform pole;

        public float Drawn { get; private set; }

        public static BanquetWaiterBody Make(BanquetWaiter waiter, Material brass)
        {
            var self = waiter.gameObject.AddComponent<BanquetWaiterBody>();
            self.waiter = waiter;
            var found = new List<Transform>();
            foreach (var name in new[] { "BH waiter body", "BH waiter head", "BH waiter arm" })
            {
                var t = waiter.transform.Find(name);
                if (t != null) found.Add(t);
            }
            self.parts = found.ToArray();
            self.at = new Vector3[self.parts.Length];
            for (int i = 0; i < self.parts.Length; i++) self.at[i] = self.parts[i].localPosition;
            self.pole = YardKit.Cylinder(waiter.transform, PoleName, new Vector3(PoleX, Hand, 0f), Vector3.up, PoleWide, 1f, brass,
                                         YardKit.Solid.None).transform;
            self.Place(waiter.Lift(ObstacleClock.Now));
            return self;
        }

        void FixedUpdate()
        {
            if (waiter != null) Place(waiter.Lift(ObstacleClock.Now));
        }

        void LateUpdate()
        {
            if (waiter != null) Place(waiter.Raised);
        }

        // His root `lift` over where it was built: the body that much lower in its frame, the pole from his hand up.
        void Place(float lift)
        {
            Drawn = lift;
            for (int i = 0; i < parts.Length; i++)
                if (parts[i] != null) parts[i].localPosition = at[i] - new Vector3(0f, lift, 0f);
            if (pole == null) return;
            float bottom = Hand - lift, length = PoleTop - bottom;
            bool shown = length > .02f;
            if (pole.gameObject.activeSelf != shown) pole.gameObject.SetActive(shown);
            if (!shown) return;
            pole.localPosition = new Vector3(PoleX, (bottom + PoleTop) * .5f, 0f);
            pole.localScale = new Vector3(PoleWide, length * .5f, PoleWide);
        }
    }

    // Beat 4: a queen's gold rail and gate. The rail stands round the edge of her shoulders - the floor her riders stand
    // on, round her collar - and comes up out of them when the relief comes; it is open on her outward side (local +x of
    // the couple: toward the dais at the boarding place, toward the rostrum at the alighting place). The opening is shut
    // by the gate, a plank hinged on her shoulders' edge standing up in it; while she stands at one of the two stops
    // (BanquetEasyRules.WaltzGate - and only she, of the seven: BanquetWaltz.CoupleAt) it is let down outward over the gap
    // (0.75 m to the dais's floor, 0.8 m to the rostrum's) onto the floor beyond, level, a red carpet on it. Both are
    // part of the couple's body (its kinematic Obstacle), so they carry whoever stands in or on them.
    [DefaultExecutionOrder(200)]
    public sealed class BanquetQueenGate : MonoBehaviour
    {
        public const string RailName = "BH queen rail", GateName = "BH queen gate";
        // The rail: its middle round her axis (its outer face on her shoulders' edge), height, thickness; the opening's half
        // angle about her outward side; how long it takes to come up.
        public const float RailR = BanquetWaltz.ShoulderR - .05f, RailH = 1.1f, RailThick = .1f, Opening = 27f, RailRise = 1.2f;
        public const int RailPieces = 20;
        // The gate: its hinge on her shoulders' edge (its plank stands just outside the rail's opening when up), how wide,
        // how far out it lies (0.47 m onto the dais), how thick, and how far it reaches back over her shoulders.
        public const float HingeR = BanquetWaltz.ShoulderR + .05f, GateWide = 1.56f, GateLong = 1.25f, GateThick = .08f, GateTuck = .1f;

        WaltzCouple couple;
        Transform rail, hinge;
        double from;

        public WaltzCouple Couple => couple;
        public Transform Plank { get; private set; }

        public static BanquetQueenGate Make(WaltzCouple couple, double relief, Material gold, Material carpet)
        {
            var root = couple.transform;
            var self = root.gameObject.AddComponent<BanquetQueenGate>();
            self.couple = couple;
            self.from = relief;
            float p = BanquetWaltz.Pair, top = BanquetWaltz.Shoulder;

            self.rail = new GameObject(RailName).transform;
            self.rail.SetParent(root, false);
            float span = 360f - 2f * Opening, step = span / RailPieces;
            float chord = 2f * RailR * Mathf.Sin(.5f * step * Mathf.Deg2Rad) + .04f;
            for (int k = 0; k < RailPieces; k++)
            {
                float a = (Opening + (k + .5f) * step) * Mathf.Deg2Rad;
                var radial = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                var along = new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a));
                YardKit.Box(self.rail, "BH queen rail piece", new Vector3(p, top + RailH * .5f, 0f) + radial * RailR,
                            new Vector3(RailThick, RailH, chord), gold, YardKit.Solid.NoClimb, Quaternion.LookRotation(along, Vector3.up));
            }

            // The gate's hinge on her outward side; its plank lies along the hinge's +x (outward) when down, and the hinge
            // turns it up about its z (along her shoulders' edge).
            self.hinge = new GameObject(GateName).transform;
            self.hinge.SetParent(self.rail, false);
            self.hinge.localPosition = new Vector3(p + HingeR, top, 0f);
            var plank = YardKit.Box(self.hinge, "BH queen gate plank", new Vector3((GateLong - GateTuck) * .5f, GateThick * .5f, 0f),
                                    new Vector3(GateLong + GateTuck, GateThick, GateWide), gold, YardKit.Solid.NoClimb);
            plank.AddComponent<CourseFloor>();
            self.Plank = plank.transform;
            YardKit.Box(self.hinge, "BH queen gate carpet", new Vector3((GateLong - GateTuck) * .5f + .05f, GateThick + .005f, 0f),
                        new Vector3(GateLong + GateTuck - .3f, .01f, GateWide - .5f), carpet, YardKit.Solid.None);
            self.Pose(ObstacleClock.Now);
            return self;
        }

        void FixedUpdate() => Pose(ObstacleClock.Now);
        void LateUpdate() => Pose(ObstacleClock.Now);

        void Pose(double time)
        {
            float risen = (float)BE.Ease((time - from) / RailRise);
            rail.localPosition = new Vector3(0f, -RailH * (1f - risen), 0f);
            hinge.localRotation = Quaternion.Euler(0f, 0f, 90f * (1f - Down(time)));
        }

        // How far her gate is let down at `time` (0 up in the rail's opening .. 1 over the gap): only while she is the one
        // standing at a stop.
        public float Down(double time)
        {
            if (couple == null || !couple.Eased || time < couple.EasedFrom) return 0f;
            double down = BE.WaltzGate(time, couple.EasedFrom, BanquetWaltz.Period, BanquetWaltz.AlightAt, out int stop);
            if (stop < 0 || down <= 0.0) return 0f;
            return BanquetWaltz.CoupleAt(couple.Dance(time), stop) == couple.Couple ? (float)down : 0f;
        }
    }

    // Beat 6: a piece of the way up the chocolate fountain (BanquetEasyRules.FountainWay) - a wafer of the ramp or of the
    // three spirals round its tiers, a piece of the spun sugar spiral from its top to the loft, or the sugar landing.
    // Each comes once the relief has come, one after another from the buffet's floor up: a spiral's wafer slides out of
    // the chocolate of the tier it winds round, the ramp's comes up out of the buffet, the sugar grows where it is. It is
    // stood on only once it is there (its collider, CourseFloor, unclimbable edges). The sugar has a rail on its outer
    // edge (the landing on both), where the fall is to the buffet; the wafers have none - a fall from them is onto the
    // tier under them.
    public sealed class BanquetFountainPiece : MonoBehaviour
    {
        // How long a piece takes to come, and how long after the one before it it starts (141 pieces: 4.2 s in all).
        public const float Comes = .5f, Every = .03f;
        // A spiral's wafer starts that far past its width inside the tier; the ramp's that far under its place.
        public const float SlideBy = .1f, RampDepth = .55f;
        // The ramp's level part is drawn this much over the bowl's top (a face in the bowl's own plane would flicker).
        public const float OverBowl = .015f;
        public const float RailThick = .08f;

        double from;
        Vector3 rest, offset;
        bool grows, placed;
        readonly List<Collider> solids = new List<Collider>();

        public int Leg { get; private set; }
        public bool Placed => placed;

        // Lays the whole way under `content` (the hall's frame); returns how many pieces.
        public static int Lay(Transform content, string name, double relief, Material wafer, Material sugar, Material rail)
        {
            var root = new GameObject(name).transform;
            root.SetParent(content, false);
            var way = BE.FountainWay();
            // The landing (the way's last piece): only to the loft's face, the loft's floor is the rest of it (one height).
            var land = way[way.Count - 1];
            float landX0 = (float)(land.X0 - .5 * land.Wide), landX1 = (float)(land.X0 + .5 * land.Wide);
            float landZ0 = (float)BE.LoftFaceZ1, landZ1 = (float)land.Z0;
            for (int i = 0; i < way.Count; i++)
                Make(root, way[i], relief + Every * i, wafer, sugar, rail, landX0, landX1, landZ0, landZ1);
            return way.Count;
        }

        static void Make(Transform root, BE.Piece p, double from, Material wafer, Material sugar, Material railLook,
                         float landX0, float landX1, float landZ0, float landZ1)
        {
            var a = new Vector3((float)p.X0, (float)p.Y0, (float)p.Z0);
            var b = new Vector3((float)p.X1, (float)p.Y1, (float)p.Z1);
            if (p.Leg == -1 && Mathf.Abs(a.y - b.y) < 1e-4f)
            {
                a.y += OverBowl;
                b.y += OverBowl;
            }
            if (p.Leg == 4) b.z = Mathf.Max(b.z, landZ0);
            var d = b - a;
            float length = d.magnitude, wide = (float)p.Wide, thick = (float)BE.PieceThick;
            var turn = Quaternion.LookRotation(d / length, Vector3.up);
            var middle = (a + b) * .5f;

            var go = new GameObject((p.Kind == 0 ? "Wafer " : "Sugar ") + (p.Index + 1));
            go.SetActive(false);
            go.transform.SetParent(root, false);
            go.transform.localPosition = middle;
            go.transform.localRotation = turn;
            var self = go.AddComponent<BanquetFountainPiece>();
            self.from = from;
            self.rest = middle;
            self.Leg = p.Leg;

            var slab = YardKit.Box(go.transform, "Slab", new Vector3(0f, -thick * .5f, 0f), new Vector3(wide, thick, length),
                                   p.Kind == 0 ? wafer : sugar, YardKit.Solid.NoClimb);
            slab.AddComponent<CourseFloor>();
            self.solids.Add(slab.GetComponent<Collider>());

            var radial = new Vector3(middle.x - (float)BE.FountainX, 0f, middle.z - (float)BE.FountainZ);
            if (p.Kind == 1)
            {
                // Its rails: the spiral's on its outer edge (cut where it meets the landing, onto which it opens), the
                // landing's on both.
                var right = turn * Vector3.right;
                foreach (float side in new[] { -1f, 1f })
                {
                    if (p.Leg != 4 && Vector3.Dot(right * side, radial) <= 0f) continue;
                    float x = side * (wide * .5f - RailThick * .5f);
                    float t0 = 0f, t1 = 1f;
                    if (p.Leg != 4)
                    {
                        // the rail's line, from a's end to b's, in the hall's frame
                        Vector3 ra = a + right * x, rb = b + right * x;
                        bool In(Vector3 q) => q.x > landX0 && q.x < landX1 && q.z > landZ0 && q.z < landZ1;
                        if (In(ra)) continue;
                        if (In(rb))
                        {
                            float lo = 0f, hi = 1f;
                            for (int i = 0; i < 24; i++)
                            {
                                float m = .5f * (lo + hi);
                                if (In(Vector3.Lerp(ra, rb, m))) hi = m; else lo = m;
                            }
                            t1 = lo;
                        }
                    }
                    float l = length * (t1 - t0);
                    if (l < .05f) continue;
                    float z = -.5f * length + length * (t0 + t1) * .5f;
                    var rail = YardKit.Box(go.transform, "Rail", new Vector3(x, (float)BE.SugarRailH * .5f, z),
                                           new Vector3(RailThick, (float)BE.SugarRailH, l + .02f), railLook, YardKit.Solid.NoClimb);
                    self.solids.Add(rail.GetComponent<Collider>());
                }
                self.grows = true;
            }
            else if (p.Leg >= 0) self.offset = -radial.normalized * (wide + SlideBy);
            else self.offset = Vector3.down * RampDepth;

            foreach (var c in self.solids) if (c != null) c.enabled = false;
            self.Pose((float)(ObstacleClock.Now - from));
            go.SetActive(true);
        }

        void Update()
        {
            float t = (float)(ObstacleClock.Now - from);
            Pose(t);
            if (t < Comes) return;
            placed = true;
            foreach (var c in solids) if (c != null) c.enabled = true;
            enabled = false;
        }

        // Where it is `t` seconds after it started to come.
        void Pose(float t)
        {
            float e = (float)BE.Ease(t / Comes);
            if (grows) transform.localScale = Vector3.one * Mathf.Max(.001f, e);
            else transform.localPosition = rest + offset * (1f - e);
        }
    }
}
