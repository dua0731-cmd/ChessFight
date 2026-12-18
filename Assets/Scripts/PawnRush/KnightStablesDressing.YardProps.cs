using System.Collections.Generic;
using UnityEngine;
using T = ChessFight.PawnRush.KnightStablesTimes;

namespace ChessFight.PawnRush
{
    // R1072 12-18 (the user, photos of a flat yellow box on the yard's paving and of plain barrels and a crate in the yard's
    // north corner: "3번 째 4번 째 사진 아직 블록 아웃 형태 모데링 할 것"): the props the builder lays by the yard's walls -
    // the sheet's barrels and crates (KnightStablesBuilder.Sheet.cs), the yard's two hay stacks and its wash trough - were
    // never in the zones' placements (ks_dressing.json has only the forecourt's barrel, crate and trough), so they stayed
    // grey-box pictures. Each now gets the zone 1 model made for it (Z1_A08 barrel, Z1_A09 crate, Z1_A06 trough, a stack of
    // Z1_A01 bales), placed on the piece's own foot, and covers it like any other model (Cover). Pictures only: none of them
    // had a collider. A piece a placement already dresses (within half a metre of one of the same model) is left alone.
    public sealed partial class KnightStablesDressing
    {
        const string Barrel = "Z1/Z1_A08_barrel", Crate = "Z1/Z1_A09_crate", Trough = "Z1/Z1_A06_water_trough";
        const float BaleL = 1.5f;   // a bale model's length (z1_rules D.BALE_L); its height T.BaleH, depth T.BaleD

        public int YardPropPieces { get; private set; }

        // The placements for the yard's props, in this frame (as ks_dressing.json's), from the grey pieces themselves.
        List<PlaceData> YardProps(List<Host> hosts, PlaceData[] filed)
        {
            var list = new List<PlaceData>();
            bool Filed(string m, Vector3 foot)
            {
                foreach (var p in filed)
                    if (p != null && p.m == m && p.x != null && p.x.Length >= 12
                        && new Vector2(p.x[3] - foot.x, p.x[11] - foot.z).sqrMagnitude < .25f) return true;
                return false;
            }
            void Add(string m, Vector3 foot, float yaw, Vector3 scale)
            {
                if (Filed(m, foot)) return;
                float c = Mathf.Cos(yaw * Mathf.Deg2Rad), s = Mathf.Sin(yaw * Mathf.Deg2Rad);
                // rows of the 3 x 4 matrix; its columns are the model's axes (x turned by yaw about up, scaled)
                list.Add(new PlaceData { m = m, x = new[]
                {
                    c * scale.x, 0f, s * scale.z, foot.x,
                    0f, scale.y, 0f, foot.y,
                    -s * scale.x, 0f, c * scale.z, foot.z,
                } });
            }
            int n = 0;
            foreach (var h in hosts)
            {
                string name = h.renderer.name;
                if (name != "KS sheet barrel" && name != "KS sheet crate" && name != "KS yard trough" && name != "KS yard hay") continue;
                var lo = transform.InverseTransformPoint(h.box.min);
                var hi = transform.InverseTransformPoint(h.box.max);
                var foot = new Vector3((lo.x + hi.x) * .5f, Mathf.Min(lo.y, hi.y), (lo.z + hi.z) * .5f);
                var size = new Vector3(Mathf.Abs(hi.x - lo.x), Mathf.Abs(hi.y - lo.y), Mathf.Abs(hi.z - lo.z));
                // each a little turned, so a row of them is not stamped out (fixed by where it stands: the same every run)
                float turn = Mathf.Repeat(foot.x * 37.1f + foot.z * 53.7f, 1f);
                if (name == "KS sheet barrel") Add(Barrel, foot, turn * 360f, Vector3.one);
                else if (name == "KS sheet crate") Add(Crate, foot, (turn - .5f) * 24f, Vector3.one);
                else if (name == "KS yard trough") Add(Trough, foot, size.x >= size.z ? 0f : 90f, Vector3.one);
                else
                {
                    // a stack of bales in the piece's place: two end to end along its long side, one across their join on top
                    bool alongX = size.x >= size.z;
                    float yaw = alongX ? 0f : 90f, length = Mathf.Max(size.x, size.z), half = length * .25f;
                    var along = alongX ? Vector3.right : Vector3.forward;
                    var scale = new Vector3(length * .5f / BaleL, 1f, 1f);
                    Add(Bale, foot - along * half, yaw + (turn - .5f) * 4f, scale);
                    Add(Bale, foot + along * half, yaw + 180f + (turn - .5f) * 6f, scale);
                    Add(Bale, foot + Vector3.up * T.BaleH + along * ((turn - .5f) * .3f), yaw + 90f + (turn - .5f) * 30f, Vector3.one);
                }
                n++;
            }
            YardPropPieces = n;
            return list;
        }
    }
}
