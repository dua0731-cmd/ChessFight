using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    // Tools/Run-SwordBalance.ps1 only (laid over the test copy, never in Assets): bot matches counted - who fell by what, each skill's uses, hits and push - and the
    // skills' numbers swapped from a file (-tune), so one build tries many numbers.
    [DefaultExecutionOrder(900)]
    public sealed class SwordShare : MonoBehaviour
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        static readonly Dictionary<string, float> X = new Dictionary<string, float>();
        public static float Num(string name, float normal) => X.TryGetValue(name, out float v) ? v : normal;
        public static readonly Dictionary<PieceKind, float> Cool = new Dictionary<PieceKind, float>();
        static string outFile, tuneFile; static bool mute;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot()
        {
            var a = Environment.GetCommandLineArgs();
            for (int i = 0; i + 1 < a.Length; i++) { if (a[i] == "-shareOut") outFile = a[i + 1]; if (a[i] == "-tune") tuneFile = a[i + 1]; }
            if (outFile == null) return;
            var go = new GameObject("Sword share"); DontDestroyOnLoad(go); go.AddComponent<SwordShare>(); go.AddComponent<AudioListener>();
        }

        sealed class Seat
        {
            public string Piece; public int Team, Falls, Self, Ults; public bool Ult;
            public readonly Dictionary<string, int> N = new Dictionary<string, int>();
            public void Add(string k) { N.TryGetValue(k, out int n); N[k] = n + 1; }
        }
        sealed class Push { public string K; public Vector3 At; public float T; public SwordFightPawn V; }

        SwordFightMatch match; SwordFightGame game; bool tuned, done; int feed; float began;
        readonly Dictionary<ulong, Seat> seats = new Dictionary<ulong, Seat>();
        readonly Dictionary<string, List<float>> pushes = new Dictionary<string, List<float>>();
        readonly List<Push> open = new List<Push>();

        void OnEnable() { SwordFightSkills.Fx += OnFx; SwordFightPawn.Struck += OnStruck; }
        void OnDisable() { SwordFightSkills.Fx -= OnFx; SwordFightPawn.Struck -= OnStruck; }

        Seat Of(SwordFightPawn f)
        {
            if (f == null || f.Pawn == null) return null;
            if (!seats.TryGetValue(f.Id, out var s)) seats[f.Id] = s = new Seat();
            s.Team = f.Pawn.Team; s.Piece = f.Pawn.Piece.ToString(); return s;
        }
        bool Live => match != null && (match.View.Phase == SwordPhase.Playing || match.View.Phase == SwordPhase.SuddenDeath);

        void Track(string k, SwordFightPawn v)
        {
            for (int i = open.Count - 1; i >= 0; i--) if (open[i].V == v) open.RemoveAt(i);   // hit again: that push is not its own any more
            open.Add(new Push { K = k, At = v.Pawn.Hips.position, T = Time.time, V = v });
        }
        void OnStruck(SwordFightPawn by, SwordFightPawn v)
        {
            if (!Live || by == null || v == null || by.Pawn.Team == v.Pawn.Team) return;
            Of(by)?.Add("hit:Sword"); Track(by.Pawn.Piece + ":Sword", v);
        }
        void OnFx(SfFxEvent e)
        {
            if (!Live || e.by == null || e.by.Fighter == null) return;
            var s = Of(e.by.Fighter); if (s == null) return;
            string k = e.kind.ToString();
            if (e.kind == SfFxKind.Cast || e.kind == SfFxKind.EdgeCast || e.kind == SfFxKind.ThirdCast || e.kind == SfFxKind.QueenCrownCast || e.kind == SfFxKind.BishopSlide || e.kind == SfFxKind.Interrupted || e.kind == SfFxKind.KingParry) { s.Add("use:" + k); return; }
            if (e.target == null) return;
            var v = e.target.GetComponent<SwordFightPawn>();
            if (v == null || v.Pawn.Team == e.by.Pawn.Team) return;
            s.Add("hit:" + k);
            if (k.EndsWith("Hit") || k == "KingRepel" || k == "QueenCut" || k == "KingDecreeDown") Track(s.Piece + ":" + k, v);
        }

        void FixedUpdate() { Watch(); }
        void Update() { Watch(); }
        void Watch()
        {
            if (match == null)
            {
                match = FindFirstObjectByType<SwordFightMatch>();
                if (match == null) return;
                game = match.GetComponent<SwordFightGame>(); tuned = done = false; feed = 0; seats.Clear(); pushes.Clear(); open.Clear(); began = Time.realtimeSinceStartup;
            }
            if (!tuned) { tuned = true; Tune(); }
            if (done) return;
            var view = match.View;
            if (view == null) return;
            for (int i = open.Count - 1; i >= 0; i--)
            {
                var p = open[i];
                if (p.V == null || p.V.Pawn == null) { open.RemoveAt(i); continue; }
                if (Time.time - p.T < 1.0f && p.V.Alive && p.V.Pawn.Hips.position.y > -1f) continue;
                if (p.V.Alive && p.V.Pawn.Hips.position.y > -1f)
                {
                    Vector3 d = p.V.Pawn.Hips.position - p.At; d.y = 0;
                    if (!pushes.TryGetValue(p.K, out var l)) pushes[p.K] = l = new List<float>();
                    l.Add(d.magnitude);
                }
                open.RemoveAt(i);
            }
            if (Live)
                foreach (var f in game.Fighters.Values)
                {
                    var s = Of(f); if (s == null || f.Skills == null) continue;
                    bool u = f.Skills.UltActive; if (u && !s.Ult) s.Ults++; s.Ult = u;
                }
            foreach (var e in view.Feed)
            {
                if (e.Seq <= feed) continue;
                feed = e.Seq;
                if (game.Fighters.TryGetValue(e.Victim, out var v)) { var s = Of(v); if (s != null) { s.Falls++; if (e.Credit == 0) s.Self++; } }
                if (e.Credit != 0 && game.Fighters.TryGetValue(e.Credit, out var b)) Of(b)?.Add("kill:" + e.Cause);
            }
            if (view.Phase == SwordPhase.Result) { done = true; Write(view); }
        }

        void Write(SwordMatchState v)
        {
            var t = new StringBuilder("{\"w\":").Append(v.White).Append(",\"b\":").Append(v.Black).Append(",\"clock\":").Append(v.Clock.ToString("0.#", Inv)).Append(",\"wall\":").Append((Time.realtimeSinceStartup - began).ToString("0", Inv)).Append(",\"seats\":[");
            bool first = true;
            foreach (var s in seats.Values)
            {
                t.Append(first ? "" : ",").Append("{\"p\":\"").Append(s.Piece).Append("\",\"t\":").Append(s.Team).Append(",\"falls\":").Append(s.Falls).Append(",\"self\":").Append(s.Self).Append(",\"ults\":").Append(s.Ults);
                foreach (var kv in s.N) t.Append(",\"").Append(kv.Key).Append("\":").Append(kv.Value);
                t.Append('}'); first = false;
            }
            t.Append("],\"push\":{"); first = true;
            foreach (var kv in pushes)
            {
                t.Append(first ? "" : ",").Append('"').Append(kv.Key).Append("\":["); first = false;
                for (int i = 0; i < kv.Value.Count; i++) t.Append(i == 0 ? "" : ",").Append(kv.Value[i].ToString("0.00", Inv));
                t.Append(']');
            }
            t.Append("}}\n");
            File.AppendAllText(outFile, t.ToString());
        }

        void Tune()
        {
            if (string.IsNullOrEmpty(tuneFile)) return;
            Cool.Clear();
            foreach (var raw in File.ReadAllLines(tuneFile))
            {
                var l = raw.Split('#')[0].Trim(); if (l.Length == 0) continue;
                var kv = l.Split('='); string key = kv[0].Trim(); string val = kv[1].Trim();
                int dot = key.IndexOf('.'); string set = key.Substring(0, dot), name = key.Substring(dot + 1);
                if (set == "x") { X[name] = float.Parse(val, Inv); continue; }
                if (set == "cool") { Cool[(PieceKind)Enum.Parse(typeof(PieceKind), name)] = float.Parse(val, Inv); continue; }
                object o = set == "skills" ? match.skills : set == "edge" ? (object)match.edge : set == "third" ? SwordFightSkills.Third : null;
                var f = o?.GetType().GetField(name);
                if (f == null) { File.AppendAllText(outFile, "{\"error\":\"" + key + "\"}\n"); Application.Quit(3); return; }
                if (f.FieldType == typeof(float)) f.SetValue(o, float.Parse(val, Inv));
                else if (f.FieldType == typeof(int)) f.SetValue(o, int.Parse(val, Inv));
            }
        }
    }
}
