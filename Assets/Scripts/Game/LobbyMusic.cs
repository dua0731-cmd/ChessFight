using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ChessFight.Game
{
    // R651 (11-14, 사용자 "이게 결과물인데 폰러시보단 로비 BGM으로 쓰면 딱일 것 같아. 대신 루프로 만들어야해"): the lobby's
    // music, an ElevenLabs Music v2.5 take first made for the Pawn Rush race (120 BPM, G minor, 164 s).
    // ArtSource/Lobby/Music/bake.py cuts it into Resources/Lobby/Music/LobbyMusic.wav, the take's first 28 s, and
    // LobbyMusicLoop.wav, the 96 s (48 bars) that follow, whose end runs into its own start. Both go on the audio clock,
    // the loop exactly where the opening ends (as the entrance screens' music does), so that join is sample exact; then
    // the loop repeats by itself.
    //
    // R1184 (user 12-25, "로비 main bgm이 테이크가 초반에 2번 겹쳐서 나오는 것 같아"): it did. The lobby starts the music in the
    // frame that builds it, seconds long. A sound begins only once the frame that asked for it is over, so the opening
    // began that much late, while the loop still came at the time first set - on top of the opening's last six seconds
    // (measured). Now both are put
    // on the clock only once the frames run evenly (Calm), and until the join the loop is held to where the opening
    // really is (KeepJoin): whatever makes the opening late moves the loop with it.
    //
    // R654 (11-15, 사용자 "로비 BGM은 인트로씬의 체스파이트 제목 연출 이후 … 화면이 나왔을 때부터 게임 매칭 전까지가 재생
    // 범위야"): one piece of music from the title screen to the matching. It starts when the opening logo has played
    // (IntroController, LogoIntro's done) and carries on, not restarted, through the scene change into the lobby
    // (it outlives scene loads). It fades out while this PC is matching - searching, following its party leader's
    // search, or in a match room (Hold, set by LobbyBootstrap) - and back in if that is cancelled; once an entrance
    // screen's own music starts (LoadingScreenView.MusicPlaying) it is quiet too. A scene other than the title or the
    // lobby (a match) ends it; the lobby starts it from the top again when it comes back. It follows the music volume,
    // at the race music's level (-28 dB RMS at the default).
    [DisallowMultipleComponent]
    public sealed class LobbyMusic : MonoBehaviour
    {
        const string Folder = "Lobby/Music/";
        // R654: -28 dB RMS at the default music volume, the race music's level (bake.py's LOBBY_GAIN .5014 was -26).
        const float Gain = .3983f;
        const float FadeIn = 1.5f, FadeOut = .8f;
        // How far ahead the first start is put on the audio clock.
        const double Lead = .1;
        // R1184: a frame longer than LongFrame is a load; CalmFrames short ones in a row and it is over; no longer than
        // LongestWait is waited for them (a PC that never runs evenly).
        const float LongFrame = .1f, LongestWait = 4f;
        const int CalmFrames = 3;
        // The opening's end, read from the clock and its place in the clip, is off by an audio buffer or two at most; more
        // than Slip is the opening late. This many readings, the middle one taken. Nothing is moved in the last NoMore.
        const double Slip = .04, NoMore = .25;
        const int Readings = 9;

        static LobbyMusic current;

        /// <summary>True while the music should be quiet in the lobby (this PC matching or in a match room); set by the
        /// lobby scene, null elsewhere.</summary>
        public static Func<bool> Hold;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            current = null;
            Hold = null;
        }

        /// <summary>Starts the music if it is not already playing (the title screen, or the lobby after a match).</summary>
        public static void Begin()
        {
            if (current != null) return;
            var go = new GameObject("Lobby music");
            DontDestroyOnLoad(go);
            current = go.AddComponent<LobbyMusic>();
        }

        AudioSource opening, loop;
        float fade, waited;
        int calm, read;
        bool started, joined;
        double loopAt;
        readonly double[] ends = new double[Readings];

        void Start()
        {
            var first = Resources.Load<AudioClip>(Folder + "LobbyMusic");
            var again = Resources.Load<AudioClip>(Folder + "LobbyMusicLoop");
            if (first == null || again == null)
            {
                Destroy(gameObject);
                return;
            }
            opening = Source(first, false);
            loop = Source(again, true);
        }

        static double Length(AudioClip clip) => (double)clip.samples / clip.frequency;

        // True from the frame the music is on the audio clock.
        bool Calm()
        {
            if (started) return true;
            float frame = Time.unscaledDeltaTime;
            waited += Mathf.Min(frame, LongFrame);
            calm = frame < LongFrame ? calm + 1 : 0;
            if (calm < CalmFrames && waited < LongestWait) return false;
            started = true;
            double at = AudioSettings.dspTime + Lead;
            loopAt = at + Length(opening.clip);
            opening.PlayScheduled(at);
            loop.PlayScheduled(loopAt);
            return true;
        }

        // The loop starts where the opening really ends, even if the opening did not start, or run, when it was told to.
        void KeepJoin()
        {
            if (joined || opening.timeSamples <= 0) return;
            if (!opening.isPlaying) { joined = true; return; }
            double now = AudioSettings.dspTime, end = now + Length(opening.clip) - (double)opening.timeSamples / opening.clip.frequency;
            if (end - now < NoMore) { joined = true; return; }
            if (Math.Abs(end - loopAt) <= Slip) { read = 0; return; }
            ends[read++] = end;
            if (read < Readings) return;
            read = 0;
            Array.Sort(ends);
            loopAt = ends[Readings / 2];
            loop.Stop();
            loop.timeSamples = 0;
            loop.PlayScheduled(loopAt);
        }

        AudioSource Source(AudioClip clip, bool repeat)
        {
            var a = gameObject.AddComponent<AudioSource>();
            a.clip = clip;
            a.playOnAwake = false;
            a.loop = repeat;
            a.spatialBlend = 0f;
            a.bypassReverbZones = true;
            a.priority = 0;
            a.dopplerLevel = 0f;
            a.volume = 0f;
            return a;
        }

        void Update()
        {
            if (opening == null || !Calm()) return;
            KeepJoin();
            string scene = SceneManager.GetActiveScene().name;
            bool menu = scene == SceneNames.Intro || scene == SceneNames.Lobby;
            bool held = Hold != null && Hold();
            bool wanted = menu && !held && !LoadingScreenView.MusicPlaying;
            fade = Mathf.MoveTowards(fade, wanted ? 1f : 0f, Time.unscaledDeltaTime / (wanted ? FadeIn : FadeOut));
            opening.volume = loop.volume = GameSettings.Music * Gain * fade * MusicDuck.Emote;
            if (!menu && fade <= 0f) Destroy(gameObject);
        }

        void OnDestroy()
        {
            if (current == this) current = null;
        }
    }
}
