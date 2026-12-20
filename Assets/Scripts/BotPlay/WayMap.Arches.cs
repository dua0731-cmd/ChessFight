using System.Collections.Generic;
using System.Reflection;
using ChessFight.PawnRush;
using UnityEngine;

namespace ChessFight.BotPlay
{
    // The sabre arches (깃발 연무뜰 ⑥, SabreArches): rows of guards across the stand, two arches a row, each closed behind by a
    // crossed pair until somebody stands wholly in it; then the honour arch opens for the round, and the inspection holds him
    // 3.5 s, pushes him back and stays closed. Nobody knows which is which till the row has been tried; then everybody who
    // looks does (gold blades, a red cord). On the map: an arch's back pair is no wall (one walks in and waits in it: the
    // pilot's ArchWait), a row's known inspection is shut, and no jump or dive goes over a row (its pairs stand 1.6 m: s2
    // 12-19 had every bot dive from one row's arch over the next and land in its inspection, or hit its back pair, and all
    // 12 rescued on the stand).
    public sealed partial class WayMap
    {
        sealed class Arch
        {
            public SabreArches Of;
            public int Row, Lane;
            public Collider Front, Back;
            public Transform Frame;
            public float X0, X1, Z0, Z1, Deck;                     // the cell, in the arches' frame
            public readonly List<int> Nodes = new List<int>();     // the cell's and its pairs' nodes
            public readonly List<bool> Base = new List<bool>();    // shut by something else than its own pairs
            public bool Closed;                                    // a known inspection
        }

        readonly List<Arch> arches = new List<Arch>();
        double nextArches;
        const BindingFlags Own = BindingFlags.NonPublic | BindingFlags.Instance;

        // Before the measures: the arches' nodes, open, and walked through.
        void FindArches()
        {
            var fFront = typeof(SabreArches).GetField("frontGates", Own);
            var fBack = typeof(SabreArches).GetField("backGates", Own);
            var fDeck = typeof(SabreArches).GetField("deckY", Own);
            int nodes = 0, opened = 0;
            foreach (var sa in Object.FindObjectsByType<SabreArches>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                var fronts = fFront?.GetValue(sa) as Collider[];
                var backs = fBack?.GetValue(sa) as Collider[];
                float deck = fDeck != null && fDeck.GetValue(sa) is float f ? f : 12f;
                var tr = sa.transform;
                for (int row = 0; row < sa.Rows; row++)
                    for (int lane = 0; lane < 2; lane++)
                    {
                        int k = row * 2 + lane;
                        SabreArches.Cell(row, lane, out float x0, out float x1, out float z0, out float z1);
                        var a = new Arch
                        {
                            Of = sa, Row = row, Lane = lane, Frame = tr, X0 = x0, X1 = x1, Z0 = z0, Z1 = z1, Deck = deck,
                            Front = fronts != null && k < fronts.Length ? fronts[k] : null,
                            Back = backs != null && k < backs.Length ? backs[k] : null,
                        };
                        Vector3 lo = new Vector3(float.MaxValue, 0f, float.MaxValue), hi = -lo;
                        foreach (var c in new[] { new Vector3(x0, deck, z0 - .5f), new Vector3(x1, deck, z0 - .5f), new Vector3(x0, deck, z1 + .5f), new Vector3(x1, deck, z1 + .5f) })
                        {
                            var p = tr.TransformPoint(c);
                            lo = Vector3.Min(lo, p);
                            hi = Vector3.Max(hi, p);
                        }
                        int ix0 = Mathf.Max(0, Ix(lo.x)), ix1 = Mathf.Min(w - 1, Ix(hi.x)), iz0 = Mathf.Max(0, Iz(lo.z)), iz1 = Mathf.Min(h - 1, Iz(hi.z));
                        for (int iz = iz0; iz <= iz1; iz++)
                            for (int ix = ix0; ix <= ix1; ix++)
                                for (int n = head[iz * w + ix]; n >= 0; n = next[n])
                                {
                                    var q = tr.InverseTransformPoint(P[n]);
                                    if (q.x < x0 || q.x > x1 || q.z < z0 - .45f || q.z > z1 + .45f || Mathf.Abs(q.y - deck) > .5f) continue;
                                    a.Nodes.Add(n);
                                    a.Base.Add(eyes.RoomlessBut(P[n], a.Front, a.Back));
                                }
                        if (a.Nodes.Count == 0) continue;
                        arches.Add(a);
                        nodes += a.Nodes.Count;
                    }
            }
            if (arches.Count == 0) return;
            foreach (var a in arches)
                for (int i = 0; i < a.Nodes.Count; i++)
                {
                    if (a.Base[i]) continue;
                    int n = a.Nodes[i];
                    if (Shut[n]) { Shut[n] = false; opened++; }
                    Knit(n);
                }
            BuildText += $" arches={arches.Count}/{nodes}/{opened}";
        }

        // A node's walks to the floor round it, both ways (a node the flood found shut has none).
        void Knit(int n)
        {
            int ix = Ix(P[n].x), iz = Iz(P[n].z);
            float y = P[n].y;
            for (int d = 0; d < 8; d++)
            {
                int jx = ix + DX[d], jz = iz + DZ[d];
                if (jx < 0 || jz < 0 || jx >= w || jz >= h) continue;
                float k = d % 2 == 0 ? 1f : 1.3f;
                int j = Find(jx, jz, y, StepUp * k);
                if (j < 0 || j == n) continue;
                float dy = P[j].y - y;
                if (dy > StepUp * k || dy < -StepDown * k) continue;
                Nb[n * 8 + d] = j;
                Nb[j * 8 + ((d + 4) & 7)] = n;
            }
        }

        // After the links are made: none over or into a row (each row once: its lane 0).
        void ArchLinks()
        {
            if (arches.Count == 0) return;
            int cut = 0;
            for (int l = 0; l < L; l++)
                foreach (var r in arches)
                {
                    if (r.Lane != 0) continue;
                    Vector3 qa = r.Frame.InverseTransformPoint(P[LA[l]]), qb = r.Frame.InverseTransformPoint(P[LB[l]]);
                    if (Mathf.Abs(qa.y - r.Deck) > 1.6f && Mathf.Abs(qb.y - r.Deck) > 1.6f) continue;
                    if (Mathf.Max(Mathf.Abs(qa.x), Mathf.Abs(qb.x)) > FlagDrillYardBuilder.AisleX + 1f) continue;
                    float lo = Mathf.Min(qa.z, qb.z), hi = Mathf.Max(qa.z, qb.z);
                    if (hi < r.Z0 - .15f || lo > r.Z1 + .15f) continue;
                    LCost[l] = Reached;
                    cut++;
                    break;
                }
            BuildText += $" arch_hops_cut={cut}";
        }

        // A row tried (its honour shown, or its inspection): which is which is plain to see.
        static bool Inspection(Arch a)
        {
            var s = a.Of;
            if (s == null) return false;
            return (s.HonourShown(a.Row) || s.TrapShown(a.Row)) && s.HonourLane(a.Row) != a.Lane;
        }

        void WatchArches(double now)
        {
            if (arches.Count == 0 || now < nextArches) return;
            nextArches = now + .2;
            foreach (var a in arches)
            {
                bool closed = Inspection(a);
                if (closed == a.Closed) continue;
                a.Closed = closed;
                for (int i = 0; i < a.Nodes.Count; i++) Shut[a.Nodes[i]] = closed || a.Base[i];
                refield = true;
                refieldAt = 0;
                world.Line("way_arch")?.I("sec", Section).I("row", a.Row).I("lane", a.Lane).S("is", closed ? "inspection" : "open").End();
            }
        }

        // Feet in an arch whose back pair is still crossed (not yet tried, or holding whoever is in the inspection): wait
        // there, in its middle (`stand`), till it opens or lets out. `which`: the arch.
        public bool ArchWait(Vector3 feet, out Vector3 stand, out int which)
        {
            stand = feet;
            which = -1;
            for (int i = 0; i < arches.Count; i++)
            {
                var a = arches[i];
                if (a.Back == null || !a.Back.enabled || a.Frame == null) continue;
                var q = a.Frame.InverseTransformPoint(feet);
                if (Mathf.Abs(q.y - a.Deck) > .6f || q.x < a.X0 || q.x > a.X1 || q.z < a.Z0 + .05f || q.z > a.Z1) continue;
                if (a.Closed && (a.Front == null || !a.Front.enabled)) continue;   // (a known inspection letting out: out of it)
                stand = a.Frame.TransformPoint(new Vector3((a.X0 + a.X1) * .5f, a.Deck, (a.Z0 + a.Z1) * .5f));
                which = i;
                return true;
            }
            return false;
        }
    }
}
