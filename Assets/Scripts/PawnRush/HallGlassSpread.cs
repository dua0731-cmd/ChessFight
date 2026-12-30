using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;
using SH = ChessFight.Network.StairHallEasyRules;

namespace ChessFight.PawnRush
{
    // R1058 (the grand stair hall's easy way, beat 8 - HallRelief): a piece of gold glass a square of the glass stones
    // spreads over once the way opens (StairHallEasyRules.Spread: to the middle, half way to the next row, to the dais's
    // edge, to the balcony's). It grows out of the square's edge on the obstacle clock and is stood on once it is whole:
    // a box the size of its outline (a little over the dais's curve, at the dais's height), a floor, glass underfoot
    // (GlassFloor's footsteps), unclimbable. In the squares' own gold glass (GuessBridge.ReliefGlass).
    //
    // R1191: the glass writes no depth, so whatever of it is drawn later shows through what lies before it. Its sides toward
    // its neighbours are drawn only while it grows: left there, they stood in the gold as brighter wedges beside every
    // square. And it is drawn a hair under the floor it is, so it does not flicker with the balcony's moulding it runs over.
    public sealed class HallGlassSpread : MonoBehaviour
    {
        const float Under = .004f;

        double from;
        Vector3 axis;
        BoxCollider floor;
        Material glass;

        public static HallGlassSpread Make(Transform parent, string name, SH.Strip strip, float top, float thick, double from, Material glass)
        {
            var go = new GameObject(name);
            go.SetActive(false);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3((float)strip.AnchorX, top - Under, (float)strip.AnchorZ);
            var self = go.AddComponent<HallGlassSpread>();
            self.from = from;
            self.glass = glass;
            self.axis = new Vector3(Mathf.Abs((float)strip.DirX), 0f, Mathf.Abs((float)strip.DirZ));

            int n = strip.Corners;
            var outline = new Vector2[n];
            for (int i = 0; i < n; i++)
                outline[i] = new Vector2((float)(strip.Outline[2 * i] - strip.AnchorX), (float)(strip.Outline[2 * i + 1] - strip.AnchorZ));
            outline = HallSteppingStone.Anticlockwise(outline);
            strip.MinMax(out double x0, out double x1, out double z0, out double z1);
            // The bridge's own side, west or east, is the only one of its sides with nothing against it.
            float open = (float)((strip.Side < 0 ? x0 : x1) - strip.AnchorX);
            var mesh = HallSteppingStone.Prism(outline, Mathf.Max(.05f, thick), 1.8f,
                (a, b) => strip.Kind == "middle" || Mathf.Abs(a.x - open) > .001f || Mathf.Abs(b.x - open) > .001f);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterials = new[] { glass, glass, glass };
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            var box = go.AddComponent<BoxCollider>();
            box.center = new Vector3((float)((x0 + x1) * .5 - strip.AnchorX), Under - thick * .5f, (float)((z0 + z1) * .5 - strip.AnchorZ));
            box.size = new Vector3((float)(x1 - x0), thick, (float)(z1 - z0));
            box.enabled = false;
            self.floor = box;
            go.AddComponent<CourseFloor>();
            go.AddComponent<NoClimbSurface>();
            go.AddComponent<GlassFloor>();

            self.Pose(0f);
            go.SetActive(true);
            return self;
        }

        void Update()
        {
            float t = (float)(ObstacleClock.Now - from);
            Pose(t);
            if (t < SH.GlassSpreadAt + SH.GlassSpreadSeconds) return;
            floor.enabled = true;
            GetComponent<MeshRenderer>().sharedMaterials = new[] { glass, glass };   // without the third, its inner sides
            enabled = false;
        }

        // Grown `t` seconds after the way opened: out of the square's edge along its axis.
        void Pose(float t)
        {
            float u = Mathf.Max(.001f, (float)SH.Smooth((t - SH.GlassSpreadAt) / SH.GlassSpreadSeconds));
            transform.localScale = Vector3.one + axis * (u - 1f);
        }
    }
}
