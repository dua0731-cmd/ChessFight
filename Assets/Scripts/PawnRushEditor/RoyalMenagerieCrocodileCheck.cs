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
    // RM_CROC_FILM=<pictures a second> takes its swim round the loop, one catch and one miss from the first hunt on and one lying in
    // wait, frame after frame (12-25, second time: "여전히 부자연스러움" - each picture its own file now and larger):
    // rm_croc_film_<swim|catch|miss|wait>_<view>_NNNN.jpg with a line for each in croc_film.txt, and every bone where it was in
    // croc_bones_<name>.txt. Views: deck, the player's way of seeing it (behind whoever is at its post, on the deck); side, along
    // the deck's edge; near, the camera going along with it. While one is on, no frame moves the scene on more than 1/60 s.
    public static partial class RoyalMenageriePlayCheck
    {
        // (12-25) Who is on the bridge, from CrocDeckAfter s on: the crocodiles go to lie in wait the moment they see anyone there,
        // so until then P2 sees all four of them on their loops. The first in the middle of crocodile 1's stretch, 0.8 m in from its
        // edge, out of crocodile 3's reach across (12-22, 5th pass: at 0.3 crocodile 3 kept it to itself in 2 runs of 8 on the
        // online clock; 12-25 on the plain clock too - nobody is bitten more than CrocSpareAfter times on end now, and
        // crocodile 3 could have both). The second (12-22, the crocodiles' review) between the beach end and it, 0.8 m in from
        // the left edge: it steps 3 m along the deck out of the red ring whenever a crocodile rears at it (the miss).
        // (while they are filmed, later: their swim round the loop first)
        static double CrocDeckAfter => CrocFps > 0f ? 6.0 : 1.5;

        static void CrocDeck()
        {
            if (onBridge != null || Time.timeAsDouble - placedAt < CrocDeckAfter) return;
            T.CrocStretch(0, out float a0, out float a1);
            onBridge = Place("on the bridge's deck by crocodile 1's stretch", zoo, T.BridgeAt((a0 + a1) * .5f, .6f));
            crocDodger = Dodger("on the deck's outer half, stepping out of the red ring", zoo, 5f, 2f, -.6f);
            if (Environment.GetEnvironmentVariable("RM_CROC_REALPAWN") is "1" or "run" or "runup" or "jump") CrocRealPlace(zoo);
        }

        static float CrocFps => float.TryParse(Environment.GetEnvironmentVariable("RM_CROC_FILM"), NumberStyles.Float, CultureInfo.InvariantCulture, out float v) ? v : 0f;
        const int CrocFilmW = 640, CrocFilmH = 400;
        const float CrocFilmAfter = 1.6f;      // it goes on this long (s) once the crocodile is off for home
        static readonly string[] CrocViews = { "deck", "side", "near" };

        sealed class CrocFilm
        {
            public BridgeCrocodile croc;
            public CrocodileMotion motion;
            public double next = double.NegativeInfinity, homeAt = double.NaN, until = double.NaN;
            public bool struck, missed, again;
            public int keep = Mathf.RoundToInt(3f * CrocFps);   // (12-25) pictures kept of its swim and its lying in wait: the last ones
            public int first;                       // the first view taken (the swim round the loop: near only)
            public bool still;                      // (12-25) the cameras stay where it was as the film began
            public RoyalMenagerieWater water;
            readonly List<byte[]>[] shots = { new List<byte[]>(), new List<byte[]>(), new List<byte[]>() };
            readonly List<string> notes = new List<string>(), skeleton = new List<string>();
            Vector3 stand, goesWith;          // where the cameras stand: by its ring once it rears; the near one's, going along
            bool stood;
            double lookedAt = double.NaN;
            Camera cam;
            RenderTexture to;
            Texture2D one;
            Transform[] bones;

            public void Look(double now)
            {
                if (now < next) return;
                next = Math.Max(next, now - 1.0 / CrocFps) + 1.0 / CrocFps;
                if (to == null) { to = new RenderTexture(CrocFilmW, CrocFilmH, 24, RenderTextureFormat.ARGB32); to.Create(); }
                if (one == null) one = new Texture2D(CrocFilmW, CrocFilmH, TextureFormat.RGB24, false);
                if (cam == null) { cam = new GameObject("Croc film camera").AddComponent<Camera>(); cam.enabled = false; }
                Vector3 root = zoo.InverseTransformPoint(motion.Pivot.position);
                float soft = double.IsNaN(lookedAt) ? 1f : 1f - Mathf.Exp(-(float)(now - lookedAt) / .25f);
                lookedAt = now;
                if (!still || !stood) stand = Vector3.Lerp(stand, croc.PathTime(now) >= 0f ? croc.RingAt : root, stood ? soft : 1f);
                stood = true;
                goesWith = Vector3.Lerp(goesWith, new Vector3(root.x, T.PoolWater, root.z), soft);
                float along = T.BridgeLocal(stand).x, side = T.CrocSide(croc.Index), pivotAlong = T.BridgeLocal(goesWith).x;
                Vector3 ahead = T.BridgeHeading(along), outward = T.BridgeSide(along) * side, edge = T.BridgeAt(along, side * T.BridgeW * .5f);
                for (int v = first; v < CrocViews.Length; v++)
                {
                    // behind whoever crosses, on the deck, as the game's camera goes with them; along the deck's edge, out over
                    // the water; beside it, going along
                    Vector3 eye, look;
                    if (v == 0) { eye = T.BridgeAt(along - 3.4f, -side * .35f) + Vector3.up * 2.1f; look = T.BridgeAt(along + .3f, side * 1.4f) + Vector3.up * .1f; }
                    else if (v == 1)
                    {
                        edge.y = T.PoolWater;
                        // (from the bridge's middle: past its near end the banks stand in the way)
                        eye = edge + ahead * ((along < T.BridgeLen * .5f ? 1f : -1f) * 3.9f) + outward * 2.6f + Vector3.up * 1.45f;
                        look = edge + outward * .8f + Vector3.up * .5f;
                    }
                    else
                    {
                        eye = goesWith + T.BridgeSide(pivotAlong) * (side * 3.1f) - T.BridgeHeading(pivotAlong) * 1.3f + Vector3.up * 2f;
                        look = goesWith + Vector3.up * .3f;
                    }
                    cam.transform.position = zoo.TransformPoint(eye);
                    cam.transform.rotation = Quaternion.LookRotation(zoo.TransformPoint(look) - cam.transform.position, Vector3.up);
                    cam.fieldOfView = v == 0 ? 60f : 48f;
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
                if (!struck && croc.PathTime(now) < 0f && notes.Count >= keep)
                {
                    notes.RemoveAt(0);
                    skeleton.RemoveAt(0);
                    foreach (var view in shots) if (view.Count > 0) view.RemoveAt(0);
                }
                notes.Add(croc.Doing + (croc.Backing ? " (backing out)" : "") + ", clock " + F((float)T.Mod(now, 1000.0)) + ", " + F(croc.PathTime(now)) + " s in: root " + F(root.y - T.PoolWater) + " m over the water, "
                    + F(Mathf.Abs(T.BridgeLocal(root).y) - T.BridgeW * .5f) + " m off the edge, swimming " + F(croc.Speed) + " m/s, turning " + F(croc.TurnRate) + " deg/s, back "
                    + (bone != null ? F(Vector3.Angle(bone.rotation * CrocBack(motion), zoo.up)) : "?") + " deg off up, plays " + motion.Now + held);
                // (the section's frame: x, y, z of each bone's own point)
                if (bones == null) bones = motion.Pivot.GetComponentsInChildren<Transform>();
                var line = new StringBuilder(T.Mod(now, 1000.0).ToString("0.0000", CultureInfo.InvariantCulture) + " " + croc.Doing + " " + F(croc.PathTime(now)));
                foreach (var b in bones)
                {
                    Vector3 p = zoo.InverseTransformPoint(b.position);
                    line.Append(' ').Append(b.name.Replace(' ', '_')).Append(' ').Append(p.x.ToString("0.0000", CultureInfo.InvariantCulture)).Append(' ')
                        .Append((p.y - T.PoolWater).ToString("0.0000", CultureInfo.InvariantCulture)).Append(' ').Append(p.z.ToString("0.0000", CultureInfo.InvariantCulture));
                }
                skeleton.Add(line.ToString());
            }

            public void Write(string name)
            {
                for (int v = 0; v < CrocViews.Length; v++)
                    for (int i = 0; i < shots[v].Count; i++)
                        File.WriteAllBytes(Path.Combine(RoyalMenagerieValidation.Folder, "rm_croc_film_" + name + "_" + CrocViews[v] + "_" + i.ToString("0000") + ".jpg"), shots[v][i]);
                var all = new StringBuilder();
                for (int i = 0; i < notes.Count; i++) all.AppendLine(name + " " + i.ToString("0000") + ": " + notes[i]);
                File.AppendAllText(Path.Combine(RoyalMenagerieValidation.Folder, "croc_film.txt"), all.ToString());
                File.WriteAllLines(Path.Combine(RoyalMenagerieValidation.Folder, "croc_bones_" + name + ".txt"), skeleton);
                if (water != null && water.Ready && name != "swim")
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

        static CrocFilm crocFilm, crocWaitFilm, crocSwimFilm;
        static bool crocFilmedCatch, crocFilmedMiss, crocFilmedWait, crocFilmedSwim, crocFilmBegun;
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
            if (CrocFps <= 0f) return;
            if (!crocFilmBegun)
            {
                crocFilmBegun = true;
                foreach (var old in Directory.GetFiles(RoyalMenagerieValidation.Folder, "rm_croc_film_*.jpg")) File.Delete(old);
                File.Delete(Path.Combine(RoyalMenagerieValidation.Folder, "croc_film.txt"));
            }
            CrocSwimFilm();
            CrocWaitFilm();
            if (crocFilmedCatch && crocFilmedMiss) return;
            foreach (var m in placed.GetComponentsInChildren<CrocodileMotion>())
            {
                var c = m.Device;
                if (c == null || m.Pivot == null) continue;
                if (c.Doing == BridgeCrocodile.Does.Idle && c.OnItsLoop && !crocRoots.ContainsKey(m)) CrocBack(m);
                // (12-25: they may lie in wait for long, or for nobody: from its swim in - or, the one filmed only waiting, whoever rears)
                bool rears = c.Doing == BridgeCrocodile.Does.Lock, waits = crocFilm != null && !crocFilm.struck && (crocFilm.croc.Doing is BridgeCrocodile.Does.Track or BridgeCrocodile.Does.Wait);
                if (onBridge == null || (crocFilm == null ? c.Doing != BridgeCrocodile.Does.Track && !rears : !(waits && rears) || ReferenceEquals(crocFilm.croc, c))) continue;
                // a catch wants someone standing on the deck; the miss whoever steps out of the ring
                bool dodger = crocDodger != null && ReferenceEquals(c.Target, crocDodger);
                if (dodger ? crocFilmedMiss : crocFilmedCatch) continue;
                // (12-25) a real pawn running there: its catch first, the miss after it if there is still time
                if (dodger && !crocFilmedCatch && crocReals.Exists(r => r.run)) continue;
                // (with real pawns there, one of them: a stand-in is not drawn)
                if (!dodger && crocReals.Count > 0 && !crocReals.Exists(r => ReferenceEquals(r.one, c.Target))) continue;
                crocFilm?.Drop();
                crocFilm = new CrocFilm { croc = c, motion = m };
                CrocFilmPace();
            }
            if (crocFilm == null) return;
            var f = crocFilm;
            double now = f.croc.Clock;
            f.Look(now);
            if (!f.struck && f.croc.Judged && f.croc.PathTime(now) >= T.CrocBiteH) { f.struck = true; f.missed = !f.croc.Caught; }
            // (12-25: a miss may go on into another strike, or its lying in wait: from there on, CrocFilmAfter more)
            if (f.struck && !f.croc.Judged) f.again = true;
            bool off = f.croc.Doing == BridgeCrocodile.Does.Return || f.croc.Doing == BridgeCrocodile.Does.Idle || f.again;
            if (!off) return;
            if (double.IsNaN(f.homeAt)) f.homeAt = now;
            if (f.struck && now - f.homeAt < CrocFilmAfter) return;
            CrocFilmDone();
        }

        // (12-25) Crocodile 1's swim round its loop until anyone is on the deck.
        static void CrocSwimFilm()
        {
            if (crocFilmedSwim || Time.timeAsDouble - placedAt < .5) return;
            if (crocSwimFilm == null)
            {
                foreach (var m in placed.GetComponentsInChildren<CrocodileMotion>())
                    if (m.Device != null && m.Pivot != null && m.Index == 0) crocSwimFilm = new CrocFilm { croc = m.Device, motion = m, keep = 9999, first = 2 };
                if (crocSwimFilm == null) return;
                CrocFilmPace();
            }
            if (crocSwimFilm.croc.Doing == BridgeCrocodile.Does.Idle && onBridge == null) { crocSwimFilm.Look(crocSwimFilm.croc.Clock); return; }
            crocSwimFilm.Write("swim");
            crocFilmedSwim = true;
            crocSwimFilm.Drop();
            crocSwimFilm = null;
            CrocFilmPace();
        }

        // (12-25) The first to give up its lying in wait: its last seconds there, backing out, and CrocFilmAfter of its swim on
        static void CrocWaitFilm()
        {
            if (crocFilmedWait) return;
            if (crocWaitFilm == null)
                foreach (var m in placed.GetComponentsInChildren<CrocodileMotion>())
                    if (m.Device != null && m.Pivot != null && m.Device.Doing == BridgeCrocodile.Does.Wait && crocRoots.ContainsKey(m))
                    {
                        crocWaitFilm = new CrocFilm { croc = m.Device, motion = m, keep = Mathf.RoundToInt(4f * CrocFps), still = true };
                        CrocFilmPace();
                        break;
                    }
            if (crocWaitFilm == null) return;
            var f = crocWaitFilm;
            double now = f.croc.Clock;
            if (f.croc.Doing == BridgeCrocodile.Does.Wait && !f.croc.Backing) f.homeAt = double.NaN;
            else if (f.croc.Doing != BridgeCrocodile.Does.Wait && double.IsNaN(f.homeAt)) { CrocWaitFilmDone(); return; }   // (it rose from there: another)
            else if (double.IsNaN(f.homeAt)) f.homeAt = now;
            f.Look(now);
            if (double.IsNaN(f.homeAt) || now - f.homeAt < T.CrocBackT + CrocFilmAfter) return;
            f.Write("wait");
            crocFilmedWait = true;
            CrocWaitFilmDone();
        }

        static void CrocWaitFilmDone()
        {
            crocWaitFilm?.Drop();
            crocWaitFilm = null;
            CrocFilmPace();
        }

        // While a film is taken the game goes by at most a sixtieth of a second a frame
        static void CrocFilmPace()
        {
            bool on = crocFilm != null || crocWaitFilm != null || crocSwimFilm != null;
            if (on && crocFilmMaxDelta < 0f) { crocFilmMaxDelta = Time.maximumDeltaTime; Time.maximumDeltaTime = 1f / 60f; }
            else if (!on && crocFilmMaxDelta >= 0f) { Time.maximumDeltaTime = crocFilmMaxDelta; crocFilmMaxDelta = -1f; }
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
            CrocFilmPace();
        }
    }
}
