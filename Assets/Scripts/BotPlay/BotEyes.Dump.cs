using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using ChessFight.Gameplay;
using ChessFight.PawnRush;
using UnityEngine;

namespace ChessFight.BotPlay
{
    // -botEyesDump <folder> (with -botEyes and a pilot): what the eyes know of the pilot's section, written once when the race
    // starts - the routes, the checkpoints, the course's own floor in a strip along the route, every mover's shapes and its
    // poses for the next minute - so a map can be drawn and a plan tried outside the game (Tools/BotPlay/map_view.py).
    public sealed partial class BotEyes
    {
        const float StripHalf = 11f, StripStep = .25f;

        public void Dump(string folder, int section, List<Vector3> white, List<Vector3> black, string tag)
        {
            try
            {
                Directory.CreateDirectory(folder);
                double now = ObstacleClock.Now;
                var sb = new StringBuilder(1 << 20);
                var s0 = section >= 0 && section < round.Sections.Count ? round.Sections[section] : null;
                sb.Append("{\"section\":\"").Append(s0 != null ? s0.Id : "").Append("\",\"idx\":").Append(section).Append(",\"now\":").Append(N(now));
                sb.Append(",\"routes\":[");
                Points(sb, white);
                sb.Append(',');
                Points(sb, black);
                sb.Append("],\"checkpoints\":[");
                bool first = true;
                if (s0 != null)
                    foreach (var cp in s0.GetComponentsInChildren<CourseCheckpoint>(true))
                    {
                        if (cp == null) continue;
                        if (!first) sb.Append(',');
                        first = false;
                        sb.Append("{\"n\":").Append(cp.Number).Append(",\"shared\":").Append(cp.Shared ? "true" : "false").Append(",\"team\":").Append(cp.Team)
                          .Append(",\"pos\":");
                        V3(sb, cp.SpotCount > 0 ? cp.SpotWorld(0) : cp.transform.position);
                        sb.Append('}');
                    }
                sb.Append("],\"floor\":[");
                Strip(sb, white);
                sb.Append("],\"movers\":[");
                first = true;
                foreach (var m in Movers)
                {
                    if (m.Section != section || m.Shapes.Length == 0) continue;
                    if (!first) sb.Append(',');
                    first = false;
                    MoverJson(sb, m, now);
                }
                foreach (var m in waiting)
                {
                    if (m.Section != section || m.Shapes.Length == 0) continue;
                    if (!first) sb.Append(',');
                    first = false;
                    MoverJson(sb, m, now);
                }
                sb.Append("],\"statics\":[");
                first = true;
                var seen = new HashSet<int>();
                foreach (var w in statics)
                {
                    if (w.C == null || SectionOf(w.C.transform) != section || !seen.Add(w.C.GetInstanceID())) continue;
                    if (!first) sb.Append(',');
                    first = false;
                    var b = w.C.bounds;
                    sb.Append("{\"name\":\"").Append(Clean(w.C.name)).Append("\",\"kind\":\"").Append(w.C.GetType().Name).Append("\",\"min\":");
                    V3(sb, b.min);
                    sb.Append(",\"max\":");
                    V3(sb, b.max);
                    sb.Append('}');
                }
                sb.Append("]}");
                string path = Path.Combine(folder, (s0 != null ? s0.Id : "section") + "_" + tag + ".json");
                File.WriteAllText(path, sb.ToString());
                world.Line("eyes_dump")?.S("file", path).I("chars", sb.Length).End();
            }
            catch (Exception e)
            {
                world.Line("eyes_error")?.S("what", "dump").S("msg", e.GetType().Name + ": " + e.Message).End();
            }
        }

        // At the end of a match: the record of every watched mover of the section (its last 45 s).
        public void DumpWatched(string folder, int section, string tag)
        {
            try
            {
                var sb = new StringBuilder(1 << 18);
                sb.Append("{\"watched\":[");
                bool first = true;
                foreach (var m in Movers)
                {
                    if (m.Section != section || m.Exact || m.RN == 0) continue;
                    if (!first) sb.Append(',');
                    first = false;
                    sb.Append("{\"id\":").Append(m.Id).Append(",\"type\":\"").Append(m.Type).Append("\",\"name\":\"").Append(Clean(m.Name))
                      .Append("\",\"period\":").Append(N(m.Period)).Append(",\"poses\":[");
                    for (int i = 0; i < m.RN; i += 2)
                    {
                        int k = Phys(m, i);
                        if (i > 0) sb.Append(',');
                        PoseRow(sb, m.RT[k], new Pose(m.RP[k], m.RR[k]));
                    }
                    sb.Append("]}");
                }
                sb.Append("]}");
                File.WriteAllText(Path.Combine(folder, "watched_" + section + "_" + tag + ".json"), sb.ToString());
            }
            catch (Exception e)
            {
                world.Line("eyes_error")?.S("what", "dump_watched").S("msg", e.GetType().Name + ": " + e.Message).End();
            }
        }

        void MoverJson(StringBuilder sb, Mover m, double now)
        {
            sb.Append("{\"id\":").Append(m.Id).Append(",\"type\":\"").Append(m.Type).Append("\",\"name\":\"").Append(Clean(m.Name)).Append("\",\"kind\":\"")
              .Append(KindName(m.K)).Append("\",\"speed\":").Append(N(m.MaxSpeed)).Append(",\"swept\":[");
            V3(sb, m.Swept.min);
            sb.Append(',');
            V3(sb, m.Swept.max);
            sb.Append("],\"shapes\":[");
            for (int i = 0; i < m.Shapes.Length; i++)
            {
                var s = m.Shapes[i];
                if (i > 0) sb.Append(',');
                sb.Append("{\"t\":").Append(s.Type).Append(",\"c\":");
                V3(sb, s.C);
                sb.Append(",\"r\":[").Append(N(s.R.x)).Append(',').Append(N(s.R.y)).Append(',').Append(N(s.R.z)).Append(',').Append(N(s.R.w)).Append("],\"h\":");
                V3(sb, s.H);
                sb.Append('}');
            }
            sb.Append("],\"colliders\":[");
            bool first = true;
            if (m.Root != null)
                foreach (var c in m.Root.GetComponentsInChildren<Collider>(true))
                {
                    if (c == null || (m.Single != null && c != m.Single)) continue;
                    if (!first) sb.Append(',');
                    first = false;
                    sb.Append("\"").Append(Clean(c.name)).Append('|').Append(c.GetType().Name);
                    if (c is MeshCollider mc && mc.sharedMesh != null) sb.Append('|').Append(Clean(mc.sharedMesh.name)).Append(mc.convex ? "|convex" : "");
                    if (c.isTrigger) sb.Append("|trigger");
                    if (!c.enabled || !c.gameObject.activeInHierarchy) sb.Append("|off");
                    sb.Append("\"");
                }
            sb.Append("],\"poses\":[");
            if (m.Exact && m.Present)
                for (int i = 0; i <= 300; i++)
                {
                    if (i > 0) sb.Append(',');
                    PoseRow(sb, now + i * .2, Exact(m, now + i * .2));
                }
            else PoseRow(sb, now, new Pose(m.BaseP, m.BaseR));
            sb.Append("]}");
        }

        // Rows of [x, z, y, route metre, side metre, kind]: kind 0 floor, 1 none, 2 floor but no room to stand (a wall, a prop).
        void Strip(StringBuilder sb, List<Vector3> route)
        {
            if (route == null || route.Count < 2) return;
            float length = ProgressPath.Length(route);
            var done = new HashSet<long>();
            bool first = true;
            float y = route[0].y;
            for (float a = 0f; a <= length; a += StripStep * 2f)
            {
                Vector3 p = On(route, a), q = On(route, Mathf.Min(length, a + .5f)), o = On(route, Mathf.Max(0f, a - .5f));
                Vector3 dir = q - o;
                dir.y = 0f;
                if (dir.sqrMagnitude < 1e-6f) continue;
                dir.Normalize();
                var side = Vector3.Cross(Vector3.up, dir);
                if (StaticFloor(new Vector3(p.x, p.y + .2f, p.z), out float on)) y = on;
                else y = p.y;
                for (float l = -StripHalf; l <= StripHalf + 1e-3f; l += StripStep)
                {
                    var at = p + side * l;
                    long key = ((long)Mathf.RoundToInt(at.x * 5f) << 40) ^ ((long)(Mathf.RoundToInt(at.z * 5f) & 0xFFFFF) << 16) ^ (Mathf.RoundToInt(y) & 0xFFFF);
                    if (!done.Add(key)) continue;
                    at.y = y + .2f;
                    bool floor = StaticFloor(at, out float fy);
                    int kind = !floor ? 1 : Roomless(new Vector3(at.x, fy, at.z)) ? 2 : 0;
                    if (!first) sb.Append(',');
                    first = false;
                    sb.Append('[').Append(N(at.x)).Append(',').Append(N(at.z)).Append(',').Append(floor ? N(fy) : "null").Append(',').Append(N(a)).Append(',')
                      .Append(N(l)).Append(',').Append(kind).Append(']');
                }
            }
        }

        static Vector3 On(List<Vector3> route, float metres)
        {
            float walked = 0f;
            for (int i = 1; i < route.Count; i++)
            {
                float len = Vector3.Distance(route[i - 1], route[i]);
                if (walked + len >= metres && len > 1e-4f) return Vector3.Lerp(route[i - 1], route[i], (metres - walked) / len);
                walked += len;
            }
            return route[route.Count - 1];
        }

        static void Points(StringBuilder sb, List<Vector3> pts)
        {
            sb.Append('[');
            if (pts != null)
                for (int i = 0; i < pts.Count; i++)
                {
                    if (i > 0) sb.Append(',');
                    V3(sb, pts[i]);
                }
            sb.Append(']');
        }

        static void PoseRow(StringBuilder sb, double t, Pose p) =>
            sb.Append('[').Append(N(t)).Append(',').Append(N(p.position.x)).Append(',').Append(N(p.position.y)).Append(',').Append(N(p.position.z)).Append(',')
              .Append(N(p.rotation.x)).Append(',').Append(N(p.rotation.y)).Append(',').Append(N(p.rotation.z)).Append(',').Append(N(p.rotation.w)).Append(']');

        static void V3(StringBuilder sb, Vector3 v) => sb.Append('[').Append(N(v.x)).Append(',').Append(N(v.y)).Append(',').Append(N(v.z)).Append(']');

        static string N(double v) => double.IsNaN(v) || double.IsInfinity(v) ? "null" : v.ToString("0.####", CultureInfo.InvariantCulture);

        static string Clean(string s) => s == null ? "" : s.Replace("\\", "/").Replace("\"", "'");
    }
}
