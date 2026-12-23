using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using ChessFight.Gameplay;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;
using T = ChessFight.PawnRush.RoyalMenagerieTimes;

namespace ChessFight.PawnRush.Editor
{
    // RoyalMenageriePlayCheck: the crocodiles' film (2026-12-23, R1121: "여전히 부자연스러워 특히 물고 같이 내려갈 때 데스롤 할 때").
    // RM_CROC_FILM=<pictures a second> takes one catch and one miss from the first hunt on, frame after frame: small pictures on
    // sheets (rm_croc_film_<catch|miss>_<view>_NN.jpg, read left to right, row by row) with a line for each in croc_film.txt.
    // While one is on, no frame moves the scene on more than 1/60 s.
    public static partial class RoyalMenageriePlayCheck
    {
        static float CrocFps => float.TryParse(Environment.GetEnvironmentVariable("RM_CROC_FILM"), NumberStyles.Float, CultureInfo.InvariantCulture, out float v) ? v : 0f;
        const int CrocFilmW = 480, CrocFilmH = 300, CrocFilmCols = 5, CrocFilmRows = 4;
        const float CrocFilmAfter = 1.2f;      // it goes on this long (s) once the crocodile is off for home
        static readonly string[] CrocViews = { "side", "low" };

        sealed class CrocFilm
        {
            public BridgeCrocodile croc;
            public CrocodileMotion motion;
            public double next = double.NegativeInfinity, homeAt = double.NaN;
            public bool struck, missed;
            public RoyalMenagerieWater water;
            readonly List<byte[]>[] shots = { new List<byte[]>(), new List<byte[]>() };
            readonly List<string> notes = new List<string>();
            Vector3 stand;          // where the cameras stand from its rearing on: by its ring
            bool stood;
            Camera cam;
            RenderTexture to;
            Texture2D one;

            float from;

            public void Look(double now)
            {
                if (now < next) return;
                next = Math.Max(next, now - 1.0 / CrocFps) + 1.0 / CrocFps;
                if (to == null) { to = new RenderTexture(CrocFilmW, CrocFilmH, 24, RenderTextureFormat.ARGB32); to.Create(); }
                if (one == null) one = new Texture2D(CrocFilmW, CrocFilmH, TextureFormat.RGB24, false);
                if (cam == null) { cam = new GameObject("Croc film camera").AddComponent<Camera>(); cam.enabled = false; }
                Vector3 root = zoo.InverseTransformPoint(motion.Pivot.position);
                if (!stood) stand = root;
                if (croc.PathTime(now) >= 0f && !stood) { stood = true; stand = croc.RingAt; }
                float along = T.BridgeLocal(stand).x, side = T.CrocSide(croc.Index);
                Vector3 ahead = T.BridgeHeading(along), outward = T.BridgeSide(along) * side;
                Vector3 edge = stood ? T.BridgeAt(along, side * T.BridgeW * .5f) : stand;
                edge.y = T.PoolWater;
                // from the end of the bridge where no other real pawn floats before the lens
                if (from == 0f)
                {
                    from = 1f;
                    Vector3 mark = edge;
                    foreach (var r in crocReals)
                        if (ReferenceEquals(r.one, croc.Target) && r.driver != null && r.driver.FollowTarget != null) mark = zoo.InverseTransformPoint(r.driver.FollowTarget.position);
                    foreach (var r in crocReals)
                    {
                        if (ReferenceEquals(r.one, croc.Target) || r.driver == null || r.driver.FollowTarget == null) continue;
                        float on = Vector3.Dot(zoo.InverseTransformPoint(r.driver.FollowTarget.position) - mark, ahead);
                        if (on > .4f && on < 6f) from = -1f;
                    }
                }
                for (int v = 0; v < CrocViews.Length; v++)
                {
                    // along the deck's edge and out over the water; low by the water from outside
                    Vector3 eye = v == 0 ? edge + ahead * (from * 5.2f) + outward * 3.6f + Vector3.up * 2.4f : edge + outward * 6.2f - ahead * 1.4f + Vector3.up * .8f;
                    Vector3 look = v == 0 ? edge + outward * 1f + Vector3.up * .45f : edge + outward * 1.2f + Vector3.up * .45f;
                    cam.transform.position = zoo.TransformPoint(eye);
                    cam.transform.rotation = Quaternion.LookRotation(zoo.TransformPoint(look) - cam.transform.position, Vector3.up);
                    cam.fieldOfView = 50f;
                    cam.nearClipPlane = .05f;
                    cam.aspect = (float)CrocFilmW / CrocFilmH;
                    var before = RenderTexture.active;
                    var request = new RenderPipeline.StandardRequest { destination = to };
                    if (GraphicsSettings.currentRenderPipeline != null && RenderPipeline.SupportsRenderRequest(cam, request)) RenderPipeline.SubmitRenderRequest(cam, request);
                    else { cam.targetTexture = to; cam.Render(); cam.targetTexture = null; }
                    RenderTexture.active = to;
                    one.ReadPixels(new Rect(0f, 0f, CrocFilmW, CrocFilmH), 0, 0);
                    RenderTexture.active = before;
                    shots[v].Add(one.EncodeToJPG(88));
                }
                var bone = CrocRootBone(motion);
                string held = "";
                var driver = (croc.Held as Component)?.GetComponentInParent<ICharacterDriver>();
                if (driver != null && driver.FollowTarget != null)
                {
                    Vector3 hips = zoo.InverseTransformPoint(driver.FollowTarget.position);
                    held = ", holds one: hips " + F(hips.y - T.PoolWater) + " m over the water, " + F((hips - croc.GripAt(now)).magnitude) + " m from the grip point, leaning " + F(Vector3.Angle(driver.FollowTarget.up, zoo.up)) + " deg";
                }
                if (water == null) water = placed.GetComponentInChildren<RoyalMenagerieWater>();
                if (water != null && water.Ready)
                {
                    var pond = water.MeasurePond();
                    held += "; pond: mean " + (pond.mean * 1000f).ToString("0.00", CultureInfo.InvariantCulture) + " mm, rms " + F(pond.rms * 100f) + " cm, most " + F(pond.max * 100f)
                        + " cm, foam " + F(pond.foam) + ", white " + F(pond.white * 100f) + " %, " + pond.drops + " drops";
                }
                notes.Add(croc.Doing + ", clock " + F((float)now) + ", " + F(croc.PathTime(now)) + " s in: root " + F(root.y - T.PoolWater) + " m over the water, "
                    + F(Mathf.Abs(T.BridgeLocal(root).y) - T.BridgeW * .5f) + " m off the edge, swimming " + F(croc.Speed) + " m/s, back "
                    + (bone != null ? F(Vector3.Angle(bone.rotation * CrocBack(motion), zoo.up)) : "?") + " deg off up" + held);
            }

            public void Write(string name)
            {
                for (int v = 0; v < CrocViews.Length; v++)
                {
                    int per = CrocFilmCols * CrocFilmRows;
                    for (int sheet = 0; sheet * per < shots[v].Count; sheet++)
                    {
                        var page = new Texture2D(CrocFilmW * CrocFilmCols, CrocFilmH * CrocFilmRows, TextureFormat.RGB24, false);
                        for (int i = 0; i < per && sheet * per + i < shots[v].Count; i++)
                        {
                            one.LoadImage(shots[v][sheet * per + i]);
                            page.SetPixels32(i % CrocFilmCols * CrocFilmW, (CrocFilmRows - 1 - i / CrocFilmCols) * CrocFilmH, CrocFilmW, CrocFilmH, one.GetPixels32());
                        }
                        page.Apply();
                        File.WriteAllBytes(Path.Combine(RoyalMenagerieValidation.Folder, "rm_croc_film_" + name + "_" + CrocViews[v] + "_" + sheet.ToString("00") + ".jpg"), page.EncodeToJPG(88));
                        Object.DestroyImmediate(page);
                    }
                }
                var all = new StringBuilder();
                for (int i = 0; i < notes.Count; i++)
                    all.AppendLine(name + " sheet " + i / (CrocFilmCols * CrocFilmRows) + " row " + (i / CrocFilmCols % CrocFilmRows + 1) + " col " + (i % CrocFilmCols + 1) + ": " + notes[i]);
                File.AppendAllText(Path.Combine(RoyalMenagerieValidation.Folder, "croc_film.txt"), all.ToString());
                if (water != null && water.Ready)
                {
                    float plain = water.TimeFrames(60), full = water.TimeBusy(60);
                    Log("      the water's own cost: " + plain.ToString("0.00", CultureInfo.InvariantCulture) + " ms a frame, " + full.ToString("0.00", CultureInfo.InvariantCulture) + " ms with every push, stir and jet of the crocodiles' in use");
                }
                Log("      crocodile " + (croc.Index + 1) + "'s film: rm_croc_film_" + name + "_*.jpg, " + notes.Count + " pictures " + F(1f / CrocFps) + " s apart (croc_film.txt)");
            }

            public void Drop()
            {
                if (cam != null) Object.DestroyImmediate(cam.gameObject);
                if (one != null) Object.DestroyImmediate(one);
                if (to != null) { to.Release(); Object.DestroyImmediate(to); }
            }
        }

        static CrocFilm crocFilm;
        static bool crocFilmedCatch, crocFilmedMiss, crocFilmBegun;
        static float crocFilmMaxDelta = -1f;
        static readonly Dictionary<CrocodileMotion, (Transform bone, Vector3 back)> crocRoots = new Dictionary<CrocodileMotion, (Transform, Vector3)>();

        static Transform CrocRootBone(CrocodileMotion m)
        {
            CrocBack(m);
            return crocRoots[m].bone;
        }

        // The model's root bone and which of its own ways is up, taken as it swims level
        static Vector3 CrocBack(CrocodileMotion m)
        {
            if (crocRoots.TryGetValue(m, out var known)) return known.back;
            Transform bone = null;
            foreach (var t in m.Pivot.GetComponentsInChildren<Transform>())
                if (t.name == "spine_01" || bone == null && t.name == "root") bone = t;
            var got = (bone, bone != null ? Quaternion.Inverse(bone.rotation) * zoo.up : Vector3.up);
            crocRoots[m] = got;
            return got.Item2;
        }

        static void CrocFilms()
        {
            if (CrocFps <= 0f || crocFilmedCatch && crocFilmedMiss) return;
            if (!crocFilmBegun)
            {
                crocFilmBegun = true;
                foreach (var old in Directory.GetFiles(RoyalMenagerieValidation.Folder, "rm_croc_film_*.jpg")) File.Delete(old);
                File.Delete(Path.Combine(RoyalMenagerieValidation.Folder, "croc_film.txt"));
            }
            foreach (var m in placed.GetComponentsInChildren<CrocodileMotion>())
            {
                var c = m.Device;
                if (c == null || m.Pivot == null) continue;
                if (c.Doing == BridgeCrocodile.Does.Idle && c.OnItsLoop && !crocRoots.ContainsKey(m)) CrocBack(m);
                if (crocFilm != null || c.Doing != BridgeCrocodile.Does.Track) continue;
                // a catch wants someone standing on the deck; the miss whoever steps out of the ring
                bool dodger = crocDodger != null && ReferenceEquals(c.Target, crocDodger);
                if (dodger ? crocFilmedMiss : crocFilmedCatch) continue;
                // (with real pawns there, one of them: a stand-in is not drawn)
                if (!dodger && crocReals.Count > 0 && !crocReals.Exists(r => ReferenceEquals(r.one, c.Target))) continue;
                crocFilm = new CrocFilm { croc = c, motion = m };
                if (crocFilmMaxDelta < 0f) { crocFilmMaxDelta = Time.maximumDeltaTime; Time.maximumDeltaTime = 1f / 60f; }
            }
            if (crocFilm == null) return;
            var f = crocFilm;
            double now = f.croc.Clock;
            f.Look(now);
            if (f.croc.Judged && f.croc.PathTime(now) >= T.CrocBiteH) { f.struck = true; f.missed = !f.croc.Caught; }
            bool off = f.croc.Doing == BridgeCrocodile.Does.Return || f.croc.Doing == BridgeCrocodile.Does.Idle || f.struck && f.croc.Doing == BridgeCrocodile.Does.Track;
            if (!off) return;
            if (double.IsNaN(f.homeAt)) f.homeAt = now;
            if (f.struck && now - f.homeAt < CrocFilmAfter) return;
            CrocFilmDone();
        }

        static void CrocFilmDone()
        {
            if (crocFilm != null)
            {
                bool again = crocFilm.missed ? crocFilmedMiss : crocFilmedCatch;
                if (crocFilm.struck && !again)
                {
                    crocFilm.Write(crocFilm.missed ? "miss" : "catch");
                    if (crocFilm.missed) crocFilmedMiss = true;
                    else crocFilmedCatch = true;
                }
                crocFilm.Drop();
                crocFilm = null;
            }
            if (crocFilmMaxDelta >= 0f) { Time.maximumDeltaTime = crocFilmMaxDelta; crocFilmMaxDelta = -1f; }
        }
    }
}
