using ChessFight.Gameplay;
using UnityEngine;
using CY = ChessFight.Network.CarriageYardEasyRules;

namespace ChessFight.PawnRush
{
    // R1057: a gate of a noria bucket (NoriaBucket) - the near one, let down into the water at the basin's edge so the
    // bucket is walked into over it, or the front one with the sides it carries, let down under the floor at the landing
    // so the bucket is walked out of, and left down on the way down (higher, it would catch the landing's edge). A gate
    // let down is only moved straight down its Wall, its top then level with the floor. Its own kinematic body, its pose
    // the bucket's plus how far down it is (CarriageYardEasyRules.NearGate, FrontGate): a pure function of the clock.
    public sealed class NoriaGate : Obstacle
    {
        VerticalWaterwheel wheel;
        int index;
        bool front;
        Renderer[] look = new Renderer[0];
        bool shown = true;

        public bool Front => front;

        // Built switched off: the caller switches it on (NoriaBucket.Make).
        public static NoriaGate Make(VerticalWaterwheel wheel, int index, bool front, Transform parent)
        {
            var go = new GameObject("Noria bucket " + (index + 1) + (front ? " front gate" : " near gate"));
            go.SetActive(false);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(wheel.Axle, wheel.Upright);
            var self = go.AddComponent<NoriaGate>();
            self.wheel = wheel;
            self.index = index;
            self.front = front;
            self.SetPhase(wheel.Phase);
            self.Build();
            return self;
        }

        void Build()
        {
            Material timber = YardRelief.Mat("RCY_Timber", YardKit.WoodDark), iron = YardRelief.Mat("RCY_Iron", YardKit.Iron),
                     brass = YardRelief.Mat("RCY_Brass", YardKit.Gold);
            float half = (float)CY.HalfWidth, board = (float)CY.Board, near = (float)CY.Near, far = (float)CY.Far;
            float bottom = (float)(-CY.Hang - CY.Floor), top = (float)(-CY.Hang + CY.Wall), high = top - bottom;
            if (!front)
            {
                // Across between the sides at the near end.
                float inner = half - board, z = -near + board * .5f;
                Part("Near gate", new Vector3(0f, (bottom + top) * .5f, z), new Vector3(2f * inner, high, board), timber);
                ReliefWay.Piece(transform, "Gate edge", new Vector3(0f, top - .015f, z), new Vector3(2f * inner, .03f, board + .008f), brass, 1f);
                foreach (float x in new[] { -.6f, .6f })
                    ReliefWay.Piece(transform, "Gate strap", new Vector3(x, (bottom + top) * .5f, z + board * .5f + .006f), new Vector3(.08f, high, .012f), iron, 1f);
            }
            else
            {
                // The front board across the whole width and the sides from SideTo to it: a U that drops as one.
                float z = far - board * .5f, sideTo = (float)CY.SideTo, sideZ = (sideTo + far - board) * .5f, sideLong = far - board - sideTo;
                Part("Front gate", new Vector3(0f, (bottom + top) * .5f, z), new Vector3(2f * half, high, board), timber);
                ReliefWay.Piece(transform, "Gate edge", new Vector3(0f, top - .015f, z), new Vector3(2f * half, .03f, board + .008f), brass, 1f);
                foreach (float x in new[] { -.6f, .6f })
                    ReliefWay.Piece(transform, "Gate strap", new Vector3(x, (bottom + top) * .5f, z - board * .5f - .006f), new Vector3(.08f, high, .012f), iron, 1f);
                foreach (float s in new[] { -1f, 1f })
                {
                    float x = s * (half - board * .5f);
                    Part("Front gate side", new Vector3(x, (bottom + top) * .5f, sideZ), new Vector3(board, high, sideLong), timber);
                    ReliefWay.Piece(transform, "Side band", new Vector3(x, top - .04f, sideZ), new Vector3(board + .012f, .08f, sideLong), iron, 1f);
                }
            }
            look = GetComponentsInChildren<Renderer>(true);
        }

        // A drawn board with its unseen collider (never climbed).
        void Part(string name, Vector3 at, Vector3 size, Material material)
        {
            ReliefWay.Piece(transform, name, at, size, material, 1f);
            var go = new GameObject(name + " (solid)");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = at;
            go.AddComponent<BoxCollider>().size = size;
            go.AddComponent<NoClimbSurface>();
        }

        protected override void Evaluate(double time, out Vector3 position, out Quaternion rotation)
        {
            rotation = StartRotation;
            if (wheel == null || !wheel.IsNoria) { position = StartPosition; return; }
            var n = wheel.NoriaSchedule;
            CY.Pivot(n, index, time, out double y, out double z);
            double down = (front ? CY.FrontGate(n, index, time) : CY.NearGate(n, index, time)) * CY.Wall;
            position = StartPosition + StartRotation * new Vector3(0f, (float)(y - down), (float)z);
        }

        void LateUpdate()
        {
            bool show = NoriaBucket.Up(wheel, index);
            if (show == shown) return;
            shown = show;
            foreach (var r in look) if (r != null) r.enabled = show;
        }
    }
}
