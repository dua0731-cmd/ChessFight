using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Video;

namespace ChessFight.Game
{
    // The film behind 폰 러쉬 on the lobby's mode card (R1139, the user 2026-12-23: "실제 인 게임을 동영상을 찍어서 뒤에 배경을"): the camera alone going
    // through the grand stair hall, the royal water garden, the grand banquet hall and the royal observatory, joined end to end so that it goes round without
    // a seam (StreamingAssets/ModeRush.mp4, 60 frames a second, no sound; only the band the card shows). Whoever shows it says so every frame (Show): unasked for a moment it
    // stands still, unasked for longer it is let go - nothing is decoded in a match.
    // 소드 파이트's (R1146, ModeSwordFights.mp4): sword fights drawn in Blender with the game's pieces (ArtSource/Lobby/SwordFilm). One mode's plays at
    // a time: asked for the other's, the first is let go. Its file is four fights one after the other (R1170: the third and the fourth), each
    // dissolved into the next and the last into the first (band.py): they take turns, and which comes first is a toss each time the film is opened (the user 2026-12-23: "번갈아 넣게 해 무작위로").
    // Until its first frame, when it cannot play, and with 화면 흔들림 줄이기, its first frame as a picture (ModeRush.jpg) stands there.
    // The card is smaller than the film, so each picture is kept with its smaller copies (mips): without them thin lines crawl.
    [DisallowMultipleComponent]
    public sealed class ModeFilm : MonoBehaviour
    {
        public const string Video = "ModeRush.mp4", Still = "ModeRush.jpg", SwordVideo = "ModeSwordFights.mp4";
        static readonly int[] Fights = { 0, 725, 1439, 2147 };   // each fight's first frame in the file (band.py prints them)
        const float PauseAfter = .4f, LetGoAfter = 6f, StuckAfter = 1f;
        const int StuckTimes = 4;
        const int PauseAfterFrames = 3;   // one long frame is not a card put away
        public const float Sharpen = -.5f;   // the mips alone are a little soft

        // The picture that stands there until the film runs: the first frame of the fight that will come first.
        public static string SwordPicture => fight == 0 ? "ModeSword.jpg" : "ModeSword" + (fight + 1) + ".jpg";

        static readonly System.Random toss = new System.Random();   // its own: a match's draws are not touched
        static int fight = toss.Next(Fights.Length);   // the one that comes first; tossed again when the film is let go

        static ModeFilm current;
        static readonly HashSet<string> broken = new HashSet<string>();   // once this run: not tried again every frame

        VideoPlayer player;
        RenderTexture frame;
        float asked;
        int askedFrame;
        bool running, again;   // again: opened anew because it stuck, with the same fight
        static int stuck;   // times this run
        long stoodAt = -1;
        float stood;
        int from;   // the frame it begins with
        string file;

        // Asked every frame it is seen: the moving picture, or null while only the still one can be shown.
        public static Texture Show(string video = Video)
        {
            if (broken.Contains(video) || GameSettings.ReduceShake || !Application.isPlaying) return null;
            if (current != null && current.file != video) { Destroy(current.gameObject); current = null; }
            if (current == null)
            {
                string path = StreamingArt.PathOf(video);
                if (!File.Exists(path))
                {
                    broken.Add(video);
                    Debug.LogWarning("[ChessFight] 모드 카드 영상(StreamingAssets/" + video + ")이 없어 정지 그림을 씁니다.");
                    return null;
                }
                var go = new GameObject("Mode Film") { hideFlags = HideFlags.DontSave };
                DontDestroyOnLoad(go);
                current = go.AddComponent<ModeFilm>();
                current.file = video;
                current.Open(path);
            }
            current.asked = Time.unscaledTime;
            current.askedFrame = Time.frameCount;
            return current.running ? current.frame : null;
        }

        void Open(string path)
        {
            player = gameObject.AddComponent<VideoPlayer>();
            player.playOnAwake = false;
            player.isLooping = true;
            player.skipOnDrop = true;
            player.waitForFirstFrame = true;
            player.source = VideoSource.Url;
            player.url = path;
            player.audioOutputMode = VideoAudioOutputMode.None;
            player.renderMode = VideoRenderMode.APIOnly;
            // The default, the sound's clock, goes in steps: a picture stood for 16 to 66 ms instead of an even 33 (measured 2026-12-23).
            player.timeUpdateMode = VideoTimeUpdateMode.UnscaledGameTime;
            player.errorReceived += (p, message) =>
            {
                broken.Add(file);
                Debug.LogWarning("[ChessFight] 모드 카드 영상을 재생하지 못해 정지 그림을 씁니다: " + message);
                Destroy(gameObject);
            };
            from = file == SwordVideo ? Fights[fight] : 0;
            // It plays first and then goes there: sent there before it played, it now and then stood still for good, "playing" (12-24).
            if (from > 0) player.started += Go;
            player.Play();
        }

        void Go(VideoPlayer p)
        {
            p.started -= Go;   // once: it starts again after every pause
            p.frame = from;
        }

        // The player says it plays, but its picture stands: opened again, and after a few times the still one is kept.
        bool Stuck()
        {
            if (!player.isPrepared || !player.isPlaying || player.frame != stoodAt) { stoodAt = player.frame; stood = 0f; return false; }
            stood += Mathf.Min(Time.unscaledDeltaTime, .1f);   // one long frame is not it
            if (stood < StuckAfter) return false;
            if (++stuck >= StuckTimes) broken.Add(file);
            Debug.LogWarning("[ChessFight] 모드 카드 영상이 " + stoodAt + "번 장에서 멈춰 " + (stuck >= StuckTimes ? "정지 그림을 씁니다." : "다시 엽니다."));
            again = true;
            Destroy(gameObject);
            return true;
        }

        // The player's picture into ours, with its mips.
        void LateUpdate()
        {
            var now = player.texture;
            if (now == null || player.frame < 0 || (running && !player.isPlaying)) return;
            if (!running && player.frame < from) return;   // not there yet: another fight's picture would flash
            if (frame == null)
            {
                frame = new RenderTexture(now.width, now.height, 0, RenderTextureFormat.ARGB32)
                {
                    name = "Mode Film", hideFlags = HideFlags.DontSave, useMipMap = true, autoGenerateMips = false,
                    filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp, mipMapBias = Sharpen
                };
                frame.Create();
            }
            var active = RenderTexture.active;
            Graphics.Blit(now, frame);
            RenderTexture.active = active;
            frame.GenerateMips();
            running = true;
        }

        void Update()
        {
            float quiet = Time.unscaledTime - asked;
            if (quiet > LetGoAfter) { Destroy(gameObject); return; }
            if (Stuck()) return;
            if (!running) return;
            if (quiet > PauseAfter && Time.frameCount - askedFrame > PauseAfterFrames) { if (player.isPlaying) player.Pause(); }
            else if (!player.isPlaying) player.Play();
        }

        void OnDestroy()
        {
            if (current == this) current = null;
            if (file == SwordVideo && !again) fight = toss.Next(Fights.Length);
            if (frame == null) return;
            frame.Release();
            Destroy(frame);
        }
    }
}
