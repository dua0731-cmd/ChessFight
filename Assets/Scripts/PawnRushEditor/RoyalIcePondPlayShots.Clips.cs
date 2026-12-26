using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using ChessFight.Gameplay;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;
using T = ChessFight.PawnRush.RoyalIcePondTimes;

namespace ChessFight.PawnRush.Editor
{
    // Z1's short clips of the pond's water in Play (R1120 2026-12-21, RoyalIcePondWater): the user "지금 기포가 엄청
    // 떨리는데 이유 찾고 수정 후 파도가 칠 때 같이 상호작용 하게 해" and "여기 빙판 발판 물과 상호작용만 좀 더" - a still cannot show
    // a shake or a ride. After the pictures, each clip runs the clock from its time at 30 frames a second of game time
    // (Time.captureFramerate) and keeps every frame, 960 x 540, as Logs/RoyalIcePondShots/<clip>/f_00000.jpg (Krita's ffmpeg
    // makes the video). Only when asked: -Pick clip, or the start of a clip's name (ip_c).
    public static partial class RoyalIcePondPlayShots
    {
        struct Clip
        {
            public string name;
            public double at;              // the clock at its first frame
            public float seconds;
            public Vector3 eye, target;    // in the builder's frame
            public float fov;
            public Vector3 drop;           // a test ball (in place of a pawn falling in) let go from here (the builder's frame)
            public float dropAt;           // s into the clip; < 0: no ball
            public int floe;               // (12-22) >= 0: the ball lands on this outer floe instead (`drop` unused)
            public float keep;             // how long the ball stays (s)
        }

        static Clip C(string name, double at, float seconds, Vector3 eye, Vector3 target, float fov, Vector3 drop = default, float dropAt = -1f) =>
            new Clip { name = name, at = at, seconds = seconds, eye = eye, target = target, fov = fov, drop = drop, dropAt = dropAt, floe = -1, keep = 1.2f };

        // (12-22, the user: "여기 빙판 발판에 착지 하면 약간 들어가고 물이랑 상호작용 할 수 있게 만들어") a ball let go 1.3 m over
        // outer floe `k` so that it lands on its middle 0.29 s later (as a pawn jumping on), kept there `keep` seconds
        static Clip OnFloe(string name, double at, float seconds, Vector3 eye, Vector3 target, float fov, int k, float dropAt, float keep) =>
            new Clip { name = name, at = at, seconds = seconds, eye = eye, target = target, fov = fov, dropAt = dropAt, floe = k, keep = keep };

        const float BallFall = .29f;   // 1.0 m from 2 m/s down

        static Vector3 FloeLanding(Clip c)
        {
            double t = c.at + c.dropAt + BallFall;
            return T.P(T.RingR[0], T.FloeAngle(t, 0, c.floe), .05f + 1f + .3f);
        }

        static readonly Clip[] Clips =
        {
            // the slush along the band's edge (ip_w05's water), still for 1.5 s, then a ball falls in: the rings run out
            // through the grains and back off the ice
            C("ip_c01_splash_in_the_slush", 40.0, 5f, V(-12.2f, 1.9f, 60.6f), V(-17.6f, -.3f, 65.4f), 50f, V(-17.6f, 1.4f, 65.4f), 1.5f),
            // the inner ring's floe 0 going through the moat's slush (at 200° at 2.5 s), the outer ring's going the other way
            C("ip_c02_floes_through_the_slush", 28.0, 5f, V(-12.22f, 9f, 59.55f), V(-6.58f, -.3f, 61.61f), 45f),
            // (12-22) outer floe 0 comes round to 230° at 28.3 s: a ball (a pawn's jump) lands on it at 28.29 s and stays 2 s -
            // it should dip and bob, the water ring out from it
            OnFloe("ip_c03_landing_on_a_floe", 27.0, 4.5f, T.P(8.5f, 252f, 1.9f), T.P(10f, 229f, -.1f), 52f, 0, 1.0f, 2.0f),
            // the paddle wheel at 200° under the pavilion, face on from between the rings (the inner ring's floes pass under)
            C("ip_c04_paddle_wheel", 30.0, 5f, T.P(8.4f, 203f, 1.25f), T.P(5.5f, 200f, -.25f), 45f),
            // the outer floes going by low and near (how much white they make as they go)
            C("ip_c05_floes_going_by", 40.0, 5f, T.P(8.4f, 335f, 1.4f), T.P(10f, 305f, -.3f), 55f),
        };

        static readonly List<Clip> clipsTodo = new List<Clip>();
        static RoyalIcePondClipFilm film;
        static int clipIndex;

        static bool ClipWanted(Clip c, string[] tokens)
        {
            foreach (var t in tokens)
                if (string.Equals(t, "clip", System.StringComparison.OrdinalIgnoreCase) ||
                    t.Length >= 4 && c.name.StartsWith(t, System.StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        static void PickClips(string[] tokens)
        {
            clipsTodo.Clear();
            clipIndex = 0;
            film = null;
            foreach (var c in Clips) if (ClipWanted(c, tokens)) clipsTodo.Add(c);
        }

        // true while a clip is being filmed (the pictures wait); each one's frames count as pictures made
        static bool FilmClips()
        {
            if (film != null)
            {
                if (!film.Done) return true;
                Log(film.Report);
                made += film.Frames;
                Object.Destroy(film.gameObject);
                film = null;
                clipIndex++;
            }
            if (clipIndex >= clipsTodo.Count) return false;
            film = new GameObject("Shots clip").AddComponent<RoyalIcePondClipFilm>();
            var c = clipsTodo[clipIndex];
            var drop = c.dropAt < 0f ? (Vector3?)null : frame.TransformPoint(c.floe >= 0 ? FloeLanding(c) : c.drop);
            film.Begin(c.name, c.at, c.seconds, frame.TransformPoint(c.eye), frame.TransformPoint(c.target), c.fov,
                       drop, c.dropAt, c.keep, camera, Path.Combine(Folder, c.name));
            return true;
        }
    }

    // One clip's frames (RoyalIcePondPlayShots.Clips): a frame of game time a frame, rendered at the frame's end.
    public sealed class RoyalIcePondClipFilm : MonoBehaviour
    {
        const int Fps = 30, Width = 960, Height = 540, Settle = 8;

        public bool Done { get; private set; }
        public int Frames { get; private set; }
        public string Report { get; private set; } = "";

        public void Begin(string clipName, double at, float seconds, Vector3 eye, Vector3 target, float fov, Vector3? drop, float dropAt,
                          float keep, Camera cam, string folder) =>
            StartCoroutine(Film(clipName, at, seconds, eye, target, fov, drop, dropAt, keep, cam, folder));

        // 12-22: each frame is rendered in the coroutine's step after Update (yield null). It waited for the frame's end, which
        // never comes in batch mode: the clips of 12-21 had no frames.
        IEnumerator Film(string clipName, double at, float seconds, Vector3 eye, Vector3 target, float fov, Vector3? drop, float dropAt,
                         float keep, Camera cam, string folder)
        {
            Directory.CreateDirectory(folder);
            foreach (var old in Directory.GetFiles(folder, "f_*.jpg")) File.Delete(old);
            cam.transform.position = eye;
            cam.transform.rotation = Quaternion.LookRotation(target - eye, Vector3.up);
            cam.fieldOfView = fov;
            cam.aspect = (float)Width / Height;
            var rt = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32);
            rt.Create();
            var picture = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            Time.captureFramerate = Fps;
            double t0 = Time.timeAsDouble;
            ObstacleClock.Use(() => at + (Time.timeAsDouble - t0 - Settle / (double)Fps));
            int count = Mathf.RoundToInt(seconds * Fps);
            GameObject ball = null;
            float droppedAt = -1f;
            try
            {
                // a few frames first: the water seen again (it re-seats what jumped) before the first kept frame
                for (int k = -Settle; k < count; k++)
                {
                    yield return null;
                    float t = k / (float)Fps;
                    if (drop.HasValue && droppedAt < 0f && k >= 0 && t >= dropAt)
                    {
                        ball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                        ball.name = "Shots clip ball";
                        ball.transform.position = drop.Value;
                        ball.transform.localScale = Vector3.one * .6f;
                        var body = ball.AddComponent<Rigidbody>();
                        body.mass = 60f;
                        body.linearVelocity = Vector3.down * 2f;
                        droppedAt = t;
                    }
                    if (ball != null && t >= droppedAt + keep) { Object.Destroy(ball); ball = null; }   // gone as the kill volume takes a pawn
                    Render(cam, rt, picture);
                    if (k < 0) continue;
                    File.WriteAllBytes(Path.Combine(folder, "f_" + k.ToString("00000", CultureInfo.InvariantCulture) + ".jpg"), picture.EncodeToJPG(90));
                    Frames++;
                }
                Report = "      clip " + clipName + ": " + Frames + " frames (" + Fps + " a second, " + Width + " x " + Height + ") from clock " +
                         at.ToString("0.##", CultureInfo.InvariantCulture) + " s" +
                         (drop.HasValue ? ", a test ball dropped at " + dropAt.ToString("0.0", CultureInfo.InvariantCulture) + " s" : "") + " - " + folder;
            }
            finally
            {
                Time.captureFramerate = 0;
                if (ball != null) Object.Destroy(ball);
                rt.Release();
                Object.Destroy(rt);
                Object.Destroy(picture);
                Done = true;
            }
        }

        static void Render(Camera cam, RenderTexture rt, Texture2D picture)
        {
            var before = RenderTexture.active;
            var request = new RenderPipeline.StandardRequest { destination = rt };
            if (GraphicsSettings.currentRenderPipeline != null && RenderPipeline.SupportsRenderRequest(cam, request))
                RenderPipeline.SubmitRenderRequest(cam, request);
            else { cam.targetTexture = rt; cam.Render(); cam.targetTexture = null; }
            RenderTexture.active = rt;
            picture.ReadPixels(new Rect(0f, 0f, Width, Height), 0, 0);
            picture.Apply(false);
            RenderTexture.active = before;
        }
    }
}
