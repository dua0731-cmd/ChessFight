using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using ChessFight.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;
using B = ChessFight.PawnRush.RoyalMenagerieBuilder;
using T = ChessFight.PawnRush.RoyalMenagerieTimes;

namespace ChessFight.PawnRush.Editor
{
    // RoyalMenageriePlayCheck: the tigers' pictures and P36.
    // Moved out of RoyalMenagerieValidation.cs unchanged (2026-12-23) so each animal can be worked on in its own file.
    public static partial class RoyalMenageriePlayCheck
    {
        // Each stage pictured at its moments (once each, the first tiger that reaches it), from its left and a little ahead, and
        // from above where the name says so (12-22; the stages as of 12-25): off the top, braking onto the meat at the rail,
        // the bite, hauling back, round and off with it; up; the bite on the top, round, the meat laid down (a time below 0:
        // that long before the stage's end)
        static readonly (T.TigerDoes does, float at, string name)[] TigerMoments =
        {
            (T.TigerDoes.Spring, .12f, "spring_1"), (T.TigerDoes.Spring, .3f, "spring_2"), (T.TigerDoes.Down, 1.1f, "down"),
            (T.TigerDoes.EatRail, .12f, "rail_1_braking"), (T.TigerDoes.EatRail, .3f, "rail_2_bite"), (T.TigerDoes.EatRail, .3f, "rail_2_bite_above"),
            (T.TigerDoes.EatRail, .72f, "rail_3_haul"), (T.TigerDoes.EatRail, 1.6f, "rail_4_round"), (T.TigerDoes.EatRail, 1.6f, "rail_4_round_above"),
            (T.TigerDoes.EatRail, 2f, "rail_5_round"), (T.TigerDoes.EatRail, 2f, "rail_5_round_above"), (T.TigerDoes.EatRail, -.3f, "rail_6_off"),
            (T.TigerDoes.Up, .1f, "up_1_pulled"), (T.TigerDoes.Up, .5f, "up_2_lane"), (T.TigerDoes.Up, 1.2f, "up_3_bank"),
            (T.TigerDoes.EatTop, .3f, "top_1_bite"), (T.TigerDoes.EatTop, .3f, "top_1_bite_above"), (T.TigerDoes.EatTop, .7f, "top_2_haul"),
            (T.TigerDoes.EatTop, 1.3f, "top_3_round"), (T.TigerDoes.EatTop, 1.3f, "top_3_round_above"), (T.TigerDoes.EatTop, 2.1f, "top_4_laid"),
            (T.TigerDoes.Wiggle, .5f, "wiggle"),
        };
        static readonly HashSet<string> tigerShots = new HashSet<string>();

        static void TigerShots()
        {
            TigerWatch();
            foreach (var tm in placed.GetComponentsInChildren<TigerMotion>())
            {
                if (!tm.Live) continue;
                foreach (var (does, at, name) in TigerMoments)
                {
                    if (tm.Does != does || tigerShots.Contains(name)) continue;
                    if (at >= 0f ? tm.StageAge < at || tm.StageAge > at + .07f : tm.StageLeft > -at) continue;
                    tigerShots.Add(name);
                    var mover = tm.GetComponentInParent<MeatLineTiger>();
                    var tt = mover != null ? mover.transform : tm.transform;
                    Vector3 tAt = tm.transform.position + Vector3.up * .6f;
                    Vector3 left = Vector3.ProjectOnPlane(-tt.right, Vector3.up).normalized, ahead = Vector3.ProjectOnPlane(tt.forward, Vector3.up).normalized;
                    var cam = new GameObject("Tiger moment camera").AddComponent<Camera>();
                    try
                    {
                        // from above, its line along the picture: the meat ahead of it, against the winch stand on the top
                        bool above = name.EndsWith("_above", StringComparison.Ordinal);
                        Vector3 eye = above ? tAt + Vector3.up * 6.5f - ahead * .4f : tAt + left * 5.6f + ahead * 2.2f + Vector3.up * 1.8f;
                        PlayShot(cam, "rm_play_tiger_" + tigerShots.Count.ToString("00") + "_" + name,
                                 zoo.InverseTransformPoint(eye), zoo.InverseTransformPoint(tAt + ahead * (above ? 1.8f : .6f)), 48f);
                    }
                    finally { Object.Destroy(cam.gameObject); }
                    Log("      tiger " + (mover != null ? mover.Index : -1) + " " + does + " at " + F(tm.StageAge) + " s (" + name + "): " + tm.Now);
                }
            }
        }

        static void TigerVerdict()
        {
            TigerFilmDone();
            TigerBite();
            int tigMotions = 0, tigLive = 0, tigClips = 0, tigWanted = 0, tigMeat = 0, tigCatch = 0;
            float tigBone = 0f, tigBody = 0f;      // 12-22, the user's "튀는 곳": the fastest bone and body from frame to frame
            string tigBoneWhere = "-", tigBodyWhere = "-";
            float tigMeatFast = 0f, tigMeatTurn = 0f, tigWinch = float.PositiveInfinity;      // 12-22: the meat handed over, clear of the winch
            string tigMeatWhere = "-", tigWinchWhat = "-", tigMeatTurnWhere = "-";
            float tigSwing = float.MaxValue, tigFace = 0f, tigLod = 0f, tigGround = 0f;
            var tigNow = new List<string>();
            var tigPlayed = new SortedSet<string>(StringComparer.Ordinal);
            var tigLow = new SortedDictionary<string, float>(StringComparer.Ordinal);      // 12-22: each stage's lowest point
            var tigLowWhere = new SortedDictionary<string, string>(StringComparer.Ordinal);
            if (zoo != null)
                foreach (var tm in zoo.GetComponentsInChildren<TigerMotion>(true))
                {
                    tigMotions++;
                    if (tm.Live) tigLive++;
                    tigSwing = Mathf.Min(tigSwing, tm.Swing);
                    tigClips = tm.Clips;
                    tigWanted = tm.ClipsWanted;
                    tigMeat += tm.MeatFrames;
                    tigCatch += tm.Catches;
                    if (tm.BoneFastest > tigBone) { tigBone = tm.BoneFastest; tigBoneWhere = "tiger " + tm.GetComponentInParent<MeatLineTiger>().Index + " " + tm.BoneFastestWhere; }
                    if (tm.BodyFastest > tigBody) { tigBody = tm.BodyFastest; tigBodyWhere = tm.BodyFastestWhere; }
                    if (tm.MeatFastest > tigMeatFast) { tigMeatFast = tm.MeatFastest; tigMeatWhere = tm.MeatFastestWhere; }
                    if (tm.MeatTurnFastest > tigMeatTurn) { tigMeatTurn = tm.MeatTurnFastest; tigMeatTurnWhere = tm.MeatTurnFastestWhere; }
                    if (tm.WinchClear < tigWinch) { tigWinch = tm.WinchClear; tigWinchWhat = tm.WinchClearWhat; }
                    if (!float.IsNaN(tm.ClipGround)) tigGround = Mathf.Max(tigGround, Mathf.Abs(tm.ClipGround));
                    foreach (var low in tm.Lowest)
                        if (!tigLow.TryGetValue(low.Key, out float was) || low.Value < was)
                        {
                            tigLow[low.Key] = low.Value;
                            tigLowWhere[low.Key] = tm.LowestWhere.TryGetValue(low.Key, out var where) ? where : "?";
                        }
                    if (!float.IsNaN(tm.Refaced)) tigFace = Mathf.Max(tigFace, tm.Refaced);
                    float lodOff = LodGap(tm);
                    tigLod = float.IsNaN(lodOff) ? float.PositiveInfinity : Mathf.Max(tigLod, lodOff);
                    tigNow.Add(tm.Now + " (most turned " + tm.SwingBone + " " + F(tm.Swing) + " deg)");
                    tigPlayed.UnionWith(tm.Played);
                }
            // a clip in every stage (12-25: the wiggle, the spring, each gallop, the two meals, either hand first), nothing under the
            // ground by more than 5 cm
            int tigBank = 0;
            foreach (var n in new[] { "AN_Tiger_Wiggle", "AN_Tiger_Spring", "AN_Tiger_Run", "AN_Tiger_RunUp", "AN_Tiger_Rail", "AN_Tiger_Top" })
                if (tigPlayed.Contains(n) || tigPlayed.Contains(n + "_M") || n == "AN_Tiger_Rail" && (tigPlayed.Contains(n + "2") || tigPlayed.Contains(n + "2_M"))) tigBank++;
            float tigSunk = 0f;
            float tigHigh = float.MinValue;      // and resting on it: the lowest point in no stage over 0.3 m (a baked mesh measured)
            foreach (var low in tigLow.Values) { tigSunk = Mathf.Min(tigSunk, low); tigHigh = Mathf.Max(tigHigh, low); }
            var tigLowSaid = new List<string>();
            foreach (var low in tigLow) tigLowSaid.Add(low.Key + " " + F(low.Value) + " m (" + tigLowWhere[low.Key] + ")");
            Check("P36 every tiger moves by its clips (15: the gallop 4, the gallop up 2, the wiggle, the spring 2, the meal at the rail 2 + 2, on the top 2) on its own clock, its bones turning, no bone jumping, nothing under the ground",
                  tigMotions == T.LineB.Length && tigLive == tigMotions && tigClips == tigWanted && tigWanted == 15 && tigSwing > 10f && tigLod < .15f
                      && tigBank == 6 && tigLow.Count == 6 && tigSunk > -.05f && tigHigh < .3f && tigGround < .05f
                      && tigMeatFast < 40f && tigMeatTurn < 5000f && tigBone < 40f && tigBody < 13f && (float.IsInfinity(tigWinch) || tigWinch > 0f),
                  tigMotions + " tigers, " + tigLive + " posed, " + tigClips + " / " + tigWanted + " clips, turned by its spine up to " + F(tigFace)
                      + " deg, LOD1 off the full mesh at most " + F(tigLod) + " m, the clips' ground off the box's bottom at most " + F(tigGround)
                      + " m; " + tigBank + " / 6 kinds of clip played, the lowest point over the ground: " + string.Join("; ", tigLowSaid)
                      + "; the meat in its teeth " + tigMeat + " frames, caught " + tigCatch + " times, the fastest bone " + F(tigBone) + " m/s (" + tigBoneWhere + "), the body " + F(tigBody) + " m/s (" + tigBodyWhere + "), the meat seen moving at most "
                      + F(tigMeatFast) + " m/s (" + tigMeatWhere + ") and turning at most " + F(tigMeatTurn) + " deg/s (" + tigMeatTurnWhere + "), laid on the top "
                      + (float.IsInfinity(tigWinch) ? "not seen" : F(tigWinch) + " m clear of the winch's stand (its " + tigWinchWhat + ")")
                      + "; now " + string.Join("; ", tigNow) + "; played " + string.Join(", ", tigPlayed));
        }

        // 12-23 (the user: "입도 덜덜 떨리고 고기를 무는 것 같이 않음"): the jaw and the head never go back and forth quickly (the clips'
        // chewing did 18 times a second; it works at the bone twice), the head never snaps round (1743 deg/s before), and
        // from the bite until it lets go the bone's lashing is where it bit, between its fangs: none in it (the lashing is
        // about 0.12 m thick), none off it. In the run up no paw under the ground (0.17 m before).
        static void TigerBite()
        {
            int tigers = 0, bitten = 0, jaw = 0, head = 0, least = int.MaxValue;
            float fast = 0f, grip = 0f, near = float.PositiveInfinity, far = 0f, low = float.PositiveInfinity, slide = 0f;
            float bars = float.PositiveInfinity;
            string fastWhere = "-", turnsWhere = "-", slideWhere = "-", barsWhere = "-";
            int stood = 0;
            if (zoo != null)
                foreach (var tm in zoo.GetComponentsInChildren<TigerMotion>(true))
                {
                    tigers++;
                    bitten += tm.BiteFrames;
                    least = Mathf.Min(least, tm.BiteFrames);
                    if (Mathf.Max(tm.JawTurnsMost, tm.HeadTurnsMost) > Mathf.Max(jaw, head)) turnsWhere = tm.TurnsWhere;
                    jaw = Mathf.Max(jaw, tm.JawTurnsMost);
                    head = Mathf.Max(head, tm.HeadTurnsMost);
                    if (tm.HeadFastest > fast) { fast = tm.HeadFastest; fastWhere = tm.HeadFastestWhere; }
                    grip = Mathf.Max(grip, tm.GripOffMost);
                    near = Mathf.Min(near, tm.FangLeast);
                    far = Mathf.Max(far, tm.FangMost);
                    low = Mathf.Min(low, tm.PawLowest);
                    stood += tm.PawStands;
                    if (tm.PawSlide > slide) { slide = tm.PawSlide; slideWhere = tm.PawSlideWhere; }
                    if (tm.BarsLeast < bars) { bars = tm.BarsLeast; barsWhere = tm.BarsLeastWhere; }
                }
            Check("P36 the tigers hold the meat in their teeth without a tremble: the jaw and the head back and forth at most 6 times a second, the head turning under 700 deg/s, the bite on the lashing within 3 cm, the fangs 0.05 .. 0.2 m from the bone's middle line; no paw over 5 cm under the ground",
                  tigers == T.LineB.Length && least > 0 && jaw <= 6 && head <= 6 && fast < 700f && grip < .03f && near > .05f && far < .2f && low > -.05f,
                  "the jaw " + jaw + " and the head " + head + " times a second at most (" + turnsWhere + "), the head turning at most " + F(fast) + " deg/s (" + fastWhere + "); over "
                  + bitten + " frames bitten the bite at most " + F(grip) + " m off the lashing, the fangs " + F(near) + " .. " + F(far) + " m from the bone's middle; a paw's lowest " + F(low) + " m");
            Check("P36 a tiger's paw stays where it stands, in the runs, the meals and the turns alike: at most 3 cm off (12-25)", stood > 50 && slide < .03f,
                  stood + " stands, at most " + F(slide) + " m off where it came down (" + slideWhere + ")");
            Check("P36 nothing of a tiger nor the meat in its teeth goes through the bars beside it (the pit's rail, the komodo's pen; 12-25)", tigers == T.LineB.Length && bars > .1f,
                  "at least " + F(bars) + " m off them (" + barsWhere + ")");

        }

        // ------------------------------------------------------------------ 12-23: the film and the record
        // (the user: "올라갈 때 아직도 부자연 스러운 부분이 좀 있음 … 입도 덜덜 떨리고 고기를 무는 것 같이 않음")
        //   RM_TIGER_FILM=<n>  n small pictures a second of the tigers RM_TIGER_WHO names (0; 0,4,5: three of them) out of
        //                      their run down (RM_TIGER_ALL=1: in it too), from the side, before it, close to its mouth and
        //                      from above (RM_TIGER_VIEWS=side,top: these only), on sheets
        //                      (rm_tiger<k>_<view>_<sheet>.jpg; which is which: tiger_film.txt); frames of 1/60 s
        //   RM_TIGER_DUMP=1    every frame's bones and meat of every tiger into tiger_dump.bin
        static double tigerFilmFrom = double.NaN;
        static float tigerCapture = -1f;
        static BinaryWriter tigerDump;
        static readonly List<TigerFilm> tigerFilms = new List<TigerFilm>();
        static double tigerFilmNext;

        static float TigerSwitch(string name) =>
            float.TryParse(Environment.GetEnvironmentVariable(name), NumberStyles.Float, CultureInfo.InvariantCulture, out float v) ? v : 0f;

        static void TigerWatch()
        {
            float fps = TigerSwitch("RM_TIGER_FILM");
            bool dump = TigerSwitch("RM_TIGER_DUMP") > 0f;
            if (fps <= 0f && !dump) return;
            if (tigerFilmFrom != placedAt)
            {
                tigerFilmFrom = placedAt;
                tigerFilmNext = double.NegativeInfinity;
                tigerCapture = Time.captureDeltaTime;
                Time.captureDeltaTime = 1f / 60f;
                if (fps > 0f)
                {
                    OrangLight();
                    File.WriteAllText(Path.Combine(RoyalMenagerieValidation.Folder, "tiger_film.txt"), "");
                    string views = Environment.GetEnvironmentVariable("RM_TIGER_VIEWS");
                    foreach (int k in TigerFilmed())
                        foreach (var view in (string.IsNullOrEmpty(views) ? "side,front,mouth,top" : views).Split(','))
                            tigerFilms.Add(new TigerFilm { View = view.Trim(), Who = k });
                }
                if (dump) tigerDump = new BinaryWriter(File.Create(Path.Combine(RoyalMenagerieValidation.Folder, "tiger_dump.bin")));
            }
            double now = ObstacleClock.Now;
            bool all = TigerSwitch("RM_TIGER_ALL") > 0f;
            bool shot = fps > 0f && now >= tigerFilmNext;
            if (shot) tigerFilmNext = double.IsInfinity(tigerFilmNext) ? now + 1.0 / fps : tigerFilmNext + 1.0 / fps;
            foreach (var tm in placed.GetComponentsInChildren<TigerMotion>())
            {
                var mover = tm.GetComponentInParent<MeatLineTiger>();
                if (!tm.Live || mover == null) continue;
                if (tigerDump != null) TigerRecord(tm, mover);
                if (shot && (all || tm.Does != T.TigerDoes.Down && tm.Does != T.TigerDoes.Wiggle))
                    foreach (var film in tigerFilms) if (film.Who == mover.Index) film.Take(tm, mover);
            }
        }

        // the tigers filmed: RM_TIGER_WHO, their numbers with commas between them (the first alone without it)
        static List<int> TigerFilmed()
        {
            var who = new List<int>();
            foreach (var part in (Environment.GetEnvironmentVariable("RM_TIGER_WHO") ?? "").Split(','))
                if (int.TryParse(part.Trim(), out int k) && k >= 0 && k < T.LineB.Length) who.Add(k);
            if (who.Count == 0) who.Add(0);
            return who;
        }

        // One frame of one tiger: a header the first time (the bones' names and rests), then clock, tiger, stage, age, the
        // body, the meat (held by it, where) and every bone, all in the map's frame.
        static bool tigerHeaded;
        static void TigerRecord(TigerMotion tm, MeatLineTiger mover)
        {
            var w = tigerDump;
            void Put(Vector3 p, Quaternion q) { w.Write(p.x); w.Write(p.y); w.Write(p.z); w.Write(q.x); w.Write(q.y); w.Write(q.z); w.Write(q.w); }
            void Of(Transform t) => Put(zoo.InverseTransformPoint(t.position), Quaternion.Inverse(zoo.rotation) * t.rotation);
            if (!tigerHeaded)
            {
                w.Write(tm.Bones.Count);
                for (int i = 0; i < tm.Bones.Count; i++)
                {
                    w.Write(tm.Bones[i].name);
                    Matrix4x4 m = tm.RestOf(i);
                    Put(m.GetColumn(3), m.rotation);
                }
                tigerHeaded = true;
            }
            w.Write(mover.Clock);
            w.Write(mover.Index);
            w.Write((int)tm.Does);
            w.Write(tm.StageAge);
            Of(mover.transform);
            Of(tm.Pivot);
            var meat = tm.MeatSeen;
            w.Write(meat == null ? 0 : tm.MeatHeld ? 2 : 1);
            if (meat != null) Of(meat); else Put(Vector3.zero, Quaternion.identity);
            foreach (var b in tm.Bones) Of(b);
        }

        static void TigerFilmDone()
        {
            foreach (var f in tigerFilms) f.Drop();
            tigerFilms.Clear();
            tigerDump?.Dispose();
            tigerDump = null;
            tigerHeaded = false;
            if (tigerCapture >= 0f) Time.captureDeltaTime = tigerCapture;
            tigerCapture = -1f;
        }

        sealed class TigerFilm
        {
            const int W = 400, H = 300, Cols = 6, Rows = 6;
            public string View;
            public int Who;
            int cell, sheet;
            Texture2D page;
            Camera cam;
            RenderTexture to;
            readonly StringBuilder notes = new StringBuilder();

            public void Take(TigerMotion tm, MeatLineTiger mover)
            {
                if (page == null) page = new Texture2D(W * Cols, H * Rows, TextureFormat.RGB24, false);
                if (to == null) { to = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32); to.Create(); }
                if (cam == null) { cam = new GameObject("Tiger film camera").AddComponent<Camera>(); cam.enabled = false; }
                // the side: across the line, not turning with the body; the others about the body
                float r = T.Radius(zoo.InverseTransformPoint(mover.transform.position));
                Vector3 up = zoo.TransformDirection(T.Ahead(T.LineYaw(mover.Index, r, false))), across = Vector3.Cross(Vector3.up, up);
                Transform head = null;
                foreach (var bone in tm.Bones) if (bone.name == "head") head = bone;
                Vector3 body = tm.Pivot.position + Vector3.up * .8f;
                Vector3 fwd = Vector3.ProjectOnPlane(mover.transform.forward, Vector3.up).normalized, left = Vector3.Cross(fwd, Vector3.up);
                Vector3 eye, look;
                if (View == "side") { look = body; eye = body - across * 6f + Vector3.up * .9f; }
                else if (View == "stand")
                {
                    // where a player stands (12-25, second): on the ground 6.5 m to the line's side, still while it eats and turns, so
                    // its paws and its pace are seen against the ground; turning after it as it runs
                    bool above = tm.Does == T.TigerDoes.EatTop || tm.Does == T.TigerDoes.Wiggle || tm.Does == T.TigerDoes.Spring, runs = tm.Does == T.TigerDoes.Down || tm.Does == T.TigerDoes.Up;
                    int k = mover.Index;
                    float m = above ? T.LineOut(k, T.TigTop) : 2.6f, side = k == 0 && !above ? 6.5f : -6.5f;
                    look = runs ? body : zoo.TransformPoint(T.LineSpot(k, m, 0f, .7f));
                    eye = zoo.TransformPoint(T.LineSpot(k, m + (above ? -2.5f : 2.5f), side, 2f));
                }
                else if (View == "top") { look = body + up * .6f; eye = look + Vector3.up * 8.5f - up * .02f; }
                else if (View == "front") { look = body + fwd * .5f; eye = body + fwd * 5.4f + left * 2.2f + Vector3.up * .9f; }
                else { look = head.position + fwd * .4f - Vector3.up * .1f; eye = look + fwd * 2.1f + left * 1.7f + Vector3.up * .25f; }
                cam.transform.position = eye;
                cam.transform.rotation = Quaternion.LookRotation(look - eye, View == "top" ? up : Vector3.up);      // from above: up the line is up the picture
                cam.fieldOfView = View == "stand" ? 46f : View == "side" || View == "top" ? 42f : 40f;
                cam.nearClipPlane = View == "stand" ? .3f : Mathf.Max(.05f, (look - eye).magnitude - (View == "side" || View == "top" ? 2.5f : View == "front" ? 2.4f : 1.1f));      // the rails and bars before it cut away
                cam.aspect = (float)W / H;
                var before = RenderTexture.active;
                var request = new RenderPipeline.StandardRequest { destination = to };
                if (GraphicsSettings.currentRenderPipeline != null && RenderPipeline.SupportsRenderRequest(cam, request)) RenderPipeline.SubmitRenderRequest(cam, request);
                else { cam.targetTexture = to; cam.Render(); cam.targetTexture = null; }
                RenderTexture.active = to;
                page.ReadPixels(new Rect(0f, 0f, W, H), cell % Cols * W, (Rows - 1 - cell / Cols) * H);
                RenderTexture.active = before;
                notes.AppendLine("tiger " + Who + " " + View + " sheet " + sheet + " row " + (cell / Cols + 1) + " col " + (cell % Cols + 1) + ": " + tm.Does + " " + F(tm.StageAge) + " s, " + tm.Now);
                if (++cell == Cols * Rows) Turn();
            }

            void Turn()
            {
                if (page == null || cell == 0) return;
                page.Apply();
                File.WriteAllBytes(Path.Combine(RoyalMenagerieValidation.Folder, "rm_tiger" + Who + "_" + View + "_" + sheet.ToString("00") + ".jpg"), page.EncodeToJPG(88));
                File.AppendAllText(Path.Combine(RoyalMenagerieValidation.Folder, "tiger_film.txt"), notes.ToString());
                notes.Clear();
                Object.DestroyImmediate(page);
                page = null;
                cell = 0;
                sheet++;
            }

            public void Drop()
            {
                Turn();
                if (cam != null) Object.DestroyImmediate(cam.gameObject);
                if (to != null) { to.Release(); Object.DestroyImmediate(to); }
            }
        }
    }
}
