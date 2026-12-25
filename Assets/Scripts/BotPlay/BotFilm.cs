using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using ChessFight.Game;
using ChessFight.RagdollLab;
using UnityEngine;

namespace ChessFight.BotPlay
{
    // R1152: a bench filmed, to show what the bots do on a course without anyone sitting there:
    //
    //   run_bench.py ... --film      (-botFilm <folder> with -botHostBench: a window, no -batchmode, no -nographics;
    //                                simulated time, so a slow PC films it at full speed too)
    //
    // A camera behind one bot after another, looking the way it goes, stopped by walls as the game's own. Writes
    // <folder>/f_00001.jpg ... at 30 a second (the scene without the screen's panels), shots.txt, who was shown from when, and
    // frames.txt, for every picture the race's second, whom it follows, and what he is at with whom (to write under it).
    // FilmFromPictures (editor) makes the video of them.
    //
    //   -botFilmFights               goes to whoever is after somebody just then, and keeps both of them in the picture
    //   -botFilmList <file>          only what the file asks for, a line each: from, to (s of the race), whom, and towards whom
    //                                ("41.2 47.5 W3 B5"); the frames of the n-th line are s<n>_00001.jpg. Nothing else is drawn, so
    //                                the match runs on fast in between: made of a first run's log.
    //   -botFilmCams <n>             n cameras at once, each behind one bot from the start till it is through, then behind another
    //                                nobody films: c1/, c2/ ... with their own shots.txt and frames.txt. A match never runs twice
    //                                the same, and what is worth seeing is known only when it has happened: so it is cut afterwards.
    [DefaultExecutionOrder(31000)]
    public sealed class BotFilm : MonoBehaviour
    {
        const int Fps = 30, Width = 1280, Height = 720;
        const float Longest = 11f, Shortest = 3f;      // s one bot is shown
        const float Distance = 6.2f, Up = .75f, Pitch = 16f;

        public struct Actor { public string Name; public RagdollPawn Pawn; public Func<float> Far; public Func<bool> Through; public Func<Deed> Does; }   // (Far: how far on it is, any number that grows)
        // What a bot is at with somebody: how much there is to see in it (0: nothing), and who the other one is.
        public struct Deed { public float Weight; public RagdollPawn Other; public string What; }

        struct Shot { public float From, To; public string Who, With; }

        static string After(string name)
        {
            int i = Array.IndexOf(BotPlayConfig.Args, name);
            return i >= 0 && i + 1 < BotPlayConfig.Args.Length ? BotPlayConfig.Args[i + 1] : null;
        }

        static readonly bool Fights = Array.IndexOf(BotPlayConfig.Args, "-botFilmFights") >= 0;
        public static Func<float> Clock;                // the race's, for a list

        static string Folder => After("-botFilm");

        public static void Begin(GameObject on, List<Actor> actors)
        {
            if (Folder == null || actors.Count == 0) return;
            bool blind = SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null;
            if (blind) Debug.LogWarning("[BotPlay] -botFilm without a window (-nographics): shots.txt and frames.txt, no pictures");
            Application.runInBackground = true;
            BotFilm first = null;
            for (int i = 1, n = Cams; i <= n; i++)
            {
                var film = on.AddComponent<BotFilm>();
                if (first == null) first = film;
                film.first = first;
                film.number = n > 1 ? i : 0;
                film.blind = blind;
                film.actors = actors;
                film.folder = n > 1 ? Path.Combine(Folder, "c" + i) : Folder;
                Directory.CreateDirectory(film.folder);
                if (n == 1) film.ReadList(After("-botFilmList"));
                film.StartCoroutine(film.Shoot());
            }
        }

        // One of several: behind its bot till that one is through, then behind the next that nobody films.
        void Follow()
        {
            if (on >= 0)
            {
                if (actors[on].Pawn != null && !actors[on].Through()) return;
                first.taken.Remove(on);
                on = -1;
            }
            // (one of either side in turn: the seats are the one side's, then the other's)
            for (int k = 0; k < actors.Count && on < 0; k++)
            {
                int i = k % 2 * (actors.Count / 2) + k / 2;
                if (i < actors.Count && !first.taken.Contains(i) && actors[i].Pawn != null && actors[i].Pawn.Hips != null && !actors[i].Through()) on = i;
            }
            if (on < 0) return;
            first.taken.Add(on);
            cut = true;
            with = null;
            withFor = 0f;
            shots.Append((frames / (float)Fps).ToString("0.0", CultureInfo.InvariantCulture)).Append(" s  ").Append(actors[on].Name).Append("  ").Append((Clock != null ? Clock() : 0f).ToString("0.0", CultureInfo.InvariantCulture)).Append(" s of the race\n");
        }

        // Whom it goes at comes into the picture as well.
        void Beside(float dt)
        {
            var d = on >= 0 && actors[on].Does != null ? actors[on].Does() : default;
            if (d.Weight > 0f && d.Other != null) { dull = 0f; with = d.Other; }
            else if ((dull += dt) > 1.2f) with = null;
            withFor = Mathf.MoveTowards(withFor, with != null && with.Hips != null && d.Weight > 0f ? 1f : 0f, dt * 2f);
        }

        static int Cams => int.TryParse(After("-botFilmCams"), out int n) ? Mathf.Clamp(n, 1, 12) : 1;

        List<Actor> actors;
        string folder;
        int number;                                    // (of several cameras: which one this is, from 1; 0: the only one)
        BotFilm first;                                 // (the first of them, which has the match's own camera)
        readonly HashSet<int> taken = new HashSet<int>();   // (whom one of them is behind: the first one's)
        Camera cam;
        RenderTexture target;
        Texture2D picture;
        readonly StringBuilder shots = new StringBuilder(), told = new StringBuilder();
        readonly RaycastHit[] hits = new RaycastHit[16];
        readonly Dictionary<int, float> seen = new Dictionary<int, float>();   // (when each was shown last)
        int on = -1, frames, turn;
        float next, since, due, yaw, yawSpeed, shown = Distance, shownSpeed;
        Vector3 heading = Vector3.forward, focus, focusSpeed;
        bool cut, blind;                               // (blind: no pictures, only whom they would show and at what)
        List<Shot> list;                               // (null: none, it finds its own)
        int shot = -1, shotFrames;
        RagdollPawn with;
        float dull, withFor;                           // s since the one shown was last at something; how much of the other is in the picture

        void ReadList(string file)
        {
            if (file == null) return;
            list = new List<Shot>();
            foreach (var l in File.ReadAllLines(file))
            {
                var w = l.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                if (w.Length < 3 || w[0].StartsWith("#")) continue;
                list.Add(new Shot { From = float.Parse(w[0], CultureInfo.InvariantCulture), To = float.Parse(w[1], CultureInfo.InvariantCulture), Who = w[2], With = w.Length > 3 ? w[3] : null });
            }
            list.Sort((a, b) => a.From.CompareTo(b.From));
        }

        int Named(string name)
        {
            if (name != null) for (int i = 0; i < actors.Count; i++) if (actors[i].Name == name) return i;
            return -1;
        }

        // By the list: which shot is on (none: nothing is drawn).
        void Listed()
        {
            float t = Clock != null ? Clock() : 0f;
            int now = -1;
            for (int i = 0; i < list.Count; i++) if (t >= list[i].From && t < list[i].To) now = i;
            if (now != shot)
            {
                shot = now;
                shotFrames = 0;
                on = now >= 0 ? Named(list[now].Who) : -1;
                int other = now >= 0 ? Named(list[now].With) : -1;
                with = other >= 0 ? actors[other].Pawn : null;
                withFor = with != null ? 1f : 0f;
                cut = true;
                if (now >= 0) shots.Append("s").Append(now + 1).Append("  ").Append(t.ToString("0.0", CultureInfo.InvariantCulture)).Append(" s  ").Append(list[now].Who).Append(' ').Append(list[now].With).Append('\n');
            }
            if (cam != null) cam.enabled = on >= 0;
        }

        // To whoever is after somebody, for as long as there is something to see in it.
        void Fought(float dt)
        {
            int best = -1;
            float most = 0f;
            for (int i = 0; i < actors.Count; i++)
            {
                if (actors[i].Pawn == null || actors[i].Pawn.Hips == null || actors[i].Does == null) continue;
                var d = actors[i].Does();
                if (i == on)
                {
                    if (d.Weight > 0f) { dull = 0f; if (d.Other != null) with = d.Other; }
                    else dull += dt;
                    if (dull > 1.5f) with = null;
                    continue;
                }
                float w = d.Weight * (seen.TryGetValue(i, out float s) && Time.time - s < 6f ? .6f : 1f);
                if (w > most) { most = w; best = i; }
            }
            withFor = Mathf.MoveTowards(withFor, with != null && with.Hips != null ? 1f : 0f, dt * 2.5f);
            float age = Time.time - since;
            if (best < 0 || !(age > 2.2f && dull > 1.1f || age > 8f && dull > .4f || on < 0)) return;
            on = best;
            with = actors[best].Does().Other;
            withFor = with != null ? 1f : 0f;
            since = Time.time;
            due = since + Longest;
            dull = 0f;
            cut = true;
            shots.Append((frames / (float)Fps).ToString("0.0", CultureInfo.InvariantCulture)).Append(" s  ").Append(actors[on].Name).Append("  ").Append(actors[on].Does().What).Append('\n');
        }

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        // The camera of the match, taken from whoever moves it.
        bool Take()
        {
            if (first != this)
            {
                if (cam != null) return true;
                if (first.cam == null) return false;
                // (a copy of the match's own: its lens and picture settings, none of what moves it or listens there)
                var copy = Instantiate(first.cam.gameObject);
                copy.name = "Film camera " + number;
                copy.tag = "Untagged";
                foreach (var b in copy.GetComponentsInChildren<Behaviour>(true)) if (!(b is Camera) && b.GetType().Name != "UniversalAdditionalCameraData") DestroyImmediate(b);
                cam = copy.GetComponent<Camera>();
                Texture();
                return true;
            }
            var main = Camera.main;
            if (main == null) return false;
            if (main == cam) return true;
            foreach (var orbit in main.GetComponents<OrbitCamera>()) orbit.enabled = false;
            cam = main;
            Texture();
            return true;
        }

        void Texture()
        {
            if (target == null)
            {
                target = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
                target.Create();
                picture = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            }
            cam.targetTexture = target;
        }

        // Next: the first of those still on the way, one from the middle, the last, and round again; not one just shown.
        void Next()
        {
            var going = new List<(float far, int i)>();
            for (int i = 0; i < actors.Count; i++)
            {
                var a = actors[i];
                if (a.Pawn != null && a.Pawn.Hips != null && !a.Through()) going.Add((a.Far(), i));
            }
            if (going.Count == 0) { due = float.MaxValue; return; }
            going.Sort((a, b) => b.far.CompareTo(a.far));
            int at = turn % 3 == 0 ? 0 : turn % 3 == 1 ? going.Count / 2 : going.Count - 1, pick = -1;
            turn++;
            for (int k = 0; k < going.Count && pick < 0; k++)
                foreach (int j in new[] { at + k, at - k })
                    if (j >= 0 && j < going.Count && going[j].i != on && (!seen.TryGetValue(going[j].i, out float s) || Time.time - s > 25f)) { pick = going[j].i; break; }
            if (pick < 0) pick = going[at].i;
            if (pick != on) cut = true;
            on = pick;
            since = Time.time;
            due = since + Longest;
            shots.Append((frames / (float)Fps).ToString("0.0", CultureInfo.InvariantCulture)).Append(" s  ").Append(actors[on].Name).Append("  ")
                 .Append(going.FindIndex(g => g.i == on) + 1).Append(" of ").Append(going.Count).Append(" still on the way\n");
        }

        void LateUpdate()
        {
            if (!blind && !Take()) return;
            float dt = Time.deltaTime;
            bool gone = on >= 0 && (actors[on].Pawn == null || actors[on].Pawn.Hips == null || actors[on].Through());
            if (list != null) Listed();
            else if (number > 0)
            {
                Follow();
                Beside(dt);
                // (drawn only for the pictures that are kept; the match's own camera stays on, others look for it)
                if (first != this && !blind) cam.enabled = on >= 0 && Time.time >= next - .001f;
            }
            else
            {
                if (Fights) Fought(dt);
                if (on < 0 || Time.time >= due || gone && Time.time - since > Shortest) { Next(); with = null; withFor = 0f; }
            }
            if (on < 0) return;
            var pawn = actors[on].Pawn;
            if (pawn == null || pawn.Hips == null) return;
            seen[on] = Time.time;
            if (blind) return;
            var at = pawn.Hips.position + Vector3.up * Up;
            var v = Flat(pawn.Hips.linearVelocity);
            float away = Distance;
            if (with != null && with.Hips != null && withFor > 0f)
            {
                // (the two of them: looked at a third of the way over, from behind the one who is after the other)
                var to = with.Hips.position - pawn.Hips.position;
                float far = Flat(to).magnitude;
                if (far < 9f)
                {
                    at += Vector3.ClampMagnitude(to, 5f) * (.35f * withFor);
                    away += Mathf.Clamp(far - 2f, 0f, 3f) * .5f * withFor;
                    if (far > 1.2f) v = Vector3.Lerp(v, Flat(to).normalized * 3f, withFor);
                }
            }
            if (cut || (at - focus).sqrMagnitude > 64f)
            {
                var way = v.magnitude > 1f ? v.normalized : Flat(pawn.Facing).normalized;
                heading = way.sqrMagnitude > .5f ? way : heading;
                yaw = Mathf.Atan2(heading.x, heading.z) * Mathf.Rad2Deg;
                yawSpeed = shownSpeed = 0f;
                focus = at;
                focusSpeed = Vector3.zero;
                shown = Distance;
                cut = false;
            }
            if (v.magnitude > 1f) heading = Vector3.Slerp(heading, v.normalized, 1f - Mathf.Exp(-1.8f * dt));
            yaw = Mathf.SmoothDampAngle(yaw, Mathf.Atan2(heading.x, heading.z) * Mathf.Rad2Deg, ref yawSpeed, .6f, 110f, dt);
            focus = Vector3.SmoothDamp(focus, at, ref focusSpeed, .12f, Mathf.Infinity, dt);
            var turned = Quaternion.Euler(Pitch, yaw, 0f);
            var back = turned * Vector3.back;
            float free = OrbitCamera.Free(focus, back, away, .25f, pawn.transform, hits);
            shown = free < shown ? Mathf.Lerp(shown, free, 1f - Mathf.Exp(-14f * dt)) : Mathf.SmoothDamp(shown, free, ref shownSpeed, .5f, 6f, dt);
            cam.transform.SetPositionAndRotation(focus + back * Mathf.Max(.8f, shown), turned);
            cam.fieldOfView = 62f;
            cam.nearClipPlane = .12f;
        }

        IEnumerator Shoot()
        {
            // (without a screen a frame has no end)
            var end = blind ? null : new WaitForEndOfFrame();
            next = Time.time;
            while (true)
            {
                yield return end;
                if (cam == null && !blind || on < 0 || Time.time < next - .001f || first != this && !blind && !cam.enabled) continue;
                next += 1f / Fps;
                if (next < Time.time) next = Time.time + 1f / Fps;
                if (!blind)
                {
                    var before = RenderTexture.active;
                    RenderTexture.active = target;
                    picture.ReadPixels(new Rect(0f, 0f, Width, Height), 0, 0, false);
                    RenderTexture.active = before;
                }
                frames++;
                shotFrames++;
                string name = list != null ? "s" + (shot + 1) + "_" + shotFrames.ToString("00000", CultureInfo.InvariantCulture) : "f_" + frames.ToString("00000", CultureInfo.InvariantCulture);
                if (!blind) Keep(Path.Combine(folder, name + ".jpg"), picture.GetRawTextureData());
                Tell(name);
            }
        }

        // Made a JPG of and written beside the match (off the main thread: with several cameras that is what takes longest).
        static readonly System.Threading.SemaphoreSlim room = new System.Threading.SemaphoreSlim(24);

        static void Keep(string file, byte[] raw)
        {
            room.Wait();
            System.Threading.ThreadPool.QueueUserWorkItem(_ =>
            {
                try { File.WriteAllBytes(file, ImageConversion.EncodeArrayToJPG(raw, UnityEngine.Experimental.Rendering.GraphicsFormat.R8G8B8_SRGB, Width, Height, 0, 86)); }
                catch (Exception e) { Debug.LogWarning("[BotPlay] film: " + e.Message); }
                finally { room.Release(); }
            });
        }

        void Tell(string picture)
        {
            var deed = actors[on].Does != null ? actors[on].Does() : default;
            int other = -1;
            for (int i = 0; i < actors.Count && deed.Other != null; i++) if (actors[i].Pawn == deed.Other) other = i;
            told.Append(picture).Append('\t').Append((Clock != null ? Clock() : Time.time).ToString("0.00", CultureInfo.InvariantCulture)).Append('\t').Append(actors[on].Name).Append('\t')
                .Append(other >= 0 ? actors[other].Name : "-").Append('\t').Append(deed.Weight.ToString("0.#", CultureInfo.InvariantCulture)).Append('\t').Append(deed.What).Append('\n');
        }

        void OnDestroy()
        {
            if (folder != null) File.WriteAllText(Path.Combine(folder, "shots.txt"), shots + "" + frames + " frames, " + Fps + " a second\n");
            if (folder != null) File.WriteAllText(Path.Combine(folder, "frames.txt"), told.ToString());
            if (first == this) for (int i = 0; i < 200 && room.CurrentCount < 24; i++) System.Threading.Thread.Sleep(20);   // (the last pictures)
            if (cam != null) cam.targetTexture = null;
            if (target != null) target.Release();
        }

        void OnApplicationQuit() => OnDestroy();
    }
}
