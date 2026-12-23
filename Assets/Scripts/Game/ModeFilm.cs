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
    // 소드 파이트's (R1146, ModeSword.mp4): sword fights drawn in Blender with the game's pieces (ArtSource/Lobby/SwordFilm). One mode's plays at
    // a time: asked for the other's, the first is let go. Its file is two fights one after the other, dissolved into each other at both
    // joins (band.py): they take turns, and which comes first is a toss each time the film is opened (the user 2026-12-23: "번갈아 넣게 해 무작위로").
    // Until its first frame, when it cannot play, and with 화면 흔들림 줄이기, its first frame as a picture (ModeRush.jpg) stands there.
    // The card is smaller than the film, so each picture is kept with its smaller copies (mips): without them thin lines crawl.
    [DisallowMultipleComponent]
    public sealed class ModeFilm : MonoBehaviour
    {
        public const string Video = "ModeRush.mp4", Still = "ModeRush.jpg", SwordVideo = "ModeSword.mp4";
        const string SwordStill = "ModeSword.jpg", SwordStill2 = "ModeSword2.jpg";
        const int SecondFight = 725;   // its first frame in the file (band.py prints it)
        const float PauseAfter = .4f, LetGoAfter = 6f;
        const int PauseAfterFrames = 3;   // one long frame is not a card put away
        public const float Sharpen = -.5f;   // the mips alone are a little soft

        // The picture that stands there until the film runs: the first frame of the fight that will come first.
        public static string SwordPicture => second ? SwordStill2 : SwordStill;

        static readonly System.Random toss = new System.Random();   // its own: a match's draws are not touched
        static bool second = toss.Next(2) == 1;   // the second fight comes first; tossed again when the film is let go

        static ModeFilm current;
        static readonly HashSet<string> broken = new HashSet<string>();   // once this run: not tried again every frame

        VideoPlayer player;
        RenderTexture frame;
        float asked;
        int askedFrame;
        bool running;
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
            from = file == SwordVideo && second ? SecondFight : 0;
            if (from == 0) { player.Play(); return; }
            player.seekCompleted += Begin;
            player.prepareCompleted += p => p.frame = from;
            player.Prepare();
        }

        void Begin(VideoPlayer p)
        {
            p.seekCompleted -= Begin;
            p.Play();
        }

        // The player's picture into ours, with its mips.
        void LateUpdate()
        {
            var now = player.texture;
            if (now == null || player.frame < 0 || (running && !player.isPlaying)) return;
            if (!running && player.frame < from) return;   // not there yet: the other fight's first picture would flash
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
            if (!running) return;
            if (quiet > PauseAfter && Time.frameCount - askedFrame > PauseAfterFrames) { if (player.isPlaying) player.Pause(); }
            else if (!player.isPlaying) player.Play();
        }

        void OnDestroy()
        {
            if (current == this) current = null;
            if (file == SwordVideo) second = toss.Next(2) == 1;
            if (frame == null) return;
            frame.Release();
            Destroy(frame);
        }
    }
}
