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
    // <folder>/f_00001.jpg ... at 30 a second (the scene without the screen's panels) and shots.txt, who was shown from when.
    // FilmFromPictures (editor) makes the video of them.
    [DefaultExecutionOrder(31000)]
    public sealed class BotFilm : MonoBehaviour
    {
        const int Fps = 30, Width = 1280, Height = 720;
        const float Longest = 11f, Shortest = 3f;      // s one bot is shown
        const float Distance = 6.2f, Up = .75f, Pitch = 16f;

        public struct Actor { public string Name; public RagdollPawn Pawn; public Func<float> Far; public Func<bool> Through; }   // (Far: how far on it is, any number that grows)

        static string Folder
        {
            get
            {
                int i = Array.IndexOf(BotPlayConfig.Args, "-botFilm");
                return i >= 0 && i + 1 < BotPlayConfig.Args.Length ? BotPlayConfig.Args[i + 1] : null;
            }
        }

        public static void Begin(GameObject on, List<Actor> actors)
        {
            if (Folder == null || actors.Count == 0) return;
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
            {
                Debug.LogWarning("[BotPlay] -botFilm needs a window (no -nographics)");
                return;
            }
            var film = on.AddComponent<BotFilm>();
            film.actors = actors;
            film.folder = Folder;
            Directory.CreateDirectory(film.folder);
            Application.runInBackground = true;
            film.StartCoroutine(film.Shoot());
        }

        List<Actor> actors;
        string folder;
        Camera cam;
        RenderTexture target;
        Texture2D picture;
        readonly StringBuilder shots = new StringBuilder();
        readonly RaycastHit[] hits = new RaycastHit[16];
        readonly Dictionary<int, float> seen = new Dictionary<int, float>();   // (when each was shown last)
        int on = -1, frames, turn;
        float since, due, yaw, yawSpeed, shown = Distance, shownSpeed;
        Vector3 heading = Vector3.forward, focus, focusSpeed;
        bool cut;

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        // The camera of the match, taken from whoever moves it.
        bool Take()
        {
            var main = Camera.main;
            if (main == null) return false;
            if (main == cam) return true;
            foreach (var orbit in main.GetComponents<OrbitCamera>()) orbit.enabled = false;
            cam = main;
            if (target == null)
            {
                target = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
                target.Create();
                picture = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            }
            cam.targetTexture = target;
            return true;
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
            if (!Take()) return;
            float dt = Time.deltaTime;
            bool gone = on >= 0 && (actors[on].Pawn == null || actors[on].Pawn.Hips == null || actors[on].Through());
            if (on < 0 || Time.time >= due || gone && Time.time - since > Shortest) Next();
            if (on < 0) return;
            var pawn = actors[on].Pawn;
            if (pawn == null || pawn.Hips == null) return;
            seen[on] = Time.time;
            var at = pawn.Hips.position + Vector3.up * Up;
            var v = Flat(pawn.Hips.linearVelocity);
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
            float free = OrbitCamera.Free(focus, back, Distance, .25f, pawn.transform, hits);
            shown = free < shown ? Mathf.Lerp(shown, free, 1f - Mathf.Exp(-14f * dt)) : Mathf.SmoothDamp(shown, free, ref shownSpeed, .5f, 6f, dt);
            cam.transform.SetPositionAndRotation(focus + back * Mathf.Max(.8f, shown), turned);
            cam.fieldOfView = 62f;
            cam.nearClipPlane = .12f;
        }

        IEnumerator Shoot()
        {
            var end = new WaitForEndOfFrame();
            float next = Time.time;
            while (true)
            {
                yield return end;
                if (cam == null || on < 0 || Time.time < next - .001f) continue;
                next += 1f / Fps;
                if (next < Time.time) next = Time.time + 1f / Fps;
                var before = RenderTexture.active;
                RenderTexture.active = target;
                picture.ReadPixels(new Rect(0f, 0f, Width, Height), 0, 0, false);
                RenderTexture.active = before;
                frames++;
                File.WriteAllBytes(Path.Combine(folder, "f_" + frames.ToString("00000", CultureInfo.InvariantCulture) + ".jpg"), picture.EncodeToJPG(86));
            }
        }

        void OnDestroy()
        {
            if (folder != null) File.WriteAllText(Path.Combine(folder, "shots.txt"), shots + "" + frames + " frames, " + Fps + " a second\n");
            if (cam != null) cam.targetTexture = null;
            if (target != null) target.Release();
        }

        void OnApplicationQuit() => OnDestroy();
    }
}
