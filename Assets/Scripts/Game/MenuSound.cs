using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace ChessFight.Game
{
    // R738 (user 11-21: "설정창, 플레이, 기물도감, 전적 UI 사운드도 넣어야 해"): the menus' sounds - the lobby (its three tabs and
    // their pages, the party, friends and mode windows) and the settings window. Until now every menu was silent.
    // The clips are Resources/UiSound/Menu*.wav, ElevenLabs takes cut by ArtSource/Lobby/UiSound/bake.py (which take each
    // kind uses: its picks.json, then the numbers; every take is on the listening page). They follow the settings'
    // 소리 → 버튼 소리 volume (GameSettings.UiSound) under the master volume.
    //
    // Wire(root) hooks a whole panel at once, by bubbling events, so buttons made later (friend rows, the codex's list,
    // the settings' lines) sound too: the pointer coming onto an enabled button is Hover, a click is the button's kind -
    // a class on the button (SoundClass) or the chooser's answer, else Click. Opening and closing windows, switching
    // tabs and the like the views play themselves (Play).
    //
    // R1020 (user 12-05, "전부 적용시켜줘"): three notices that no button makes, played by whoever sees the moment - a match
    // found (MatchFound: NetworkRuntime, as the match starts loading from the lobby or the yard), a chat or friend line
    // while that chat is shut (Message: ChatBox, LobbyFriendChat) and a party invite card coming up (Invite:
    // NetworkHudView.SetInvite). The user's ElevenLabs takes, cut by ArtSource/Lobby/UiSound/bake_notify.py.
    // R1142: Goal, a challenge reached, as its medal comes up in the lobby (NetworkHudView.GoalShow.cs).
    //
    // R1184 (user 12-25: "매칭 시작 사운드 기물 도감에서 기물 고를 사운드는 유지 시켜주고 나머지 UI 사운드 다 정리 해주고"): all but
    // MatchStart, MatchFound, Piece and Goal are new ElevenLabs takes in the matchmaking screen's tone, each picked by the
    // user on a listening page (ArtSource/Lobby/UiSound/pick_r1184.py; the places: Docs/Architecture/UI.md 3-2).
    // Three kinds came out of shared ones: MatchStart (매칭 시작, was Confirm's), Item (the shop's things and the challenges,
    // were Piece's) and Land (the mode card's medal, was Piece's). StartNet and all after it are moments that had none:
    //   StartNet, StartSword       the show that 매칭 시작 sets off (PressPlay); Flight, the card's medal flying (Glide), then Land
    //   ModeStamp                  another mode's medal stamped on the card (LobbyArt.ModeEmblem)
    //   PartyJoin, PartyLeave      LobbyBootstrap.Notices
    //   Buy, Wear                  the shop's button by what it did (PressDress, PutOnKey)
    //   Error                      a red notice (ShowToast)
    //   GameStart                  the title's 클릭해서 시작 as it is clicked (IntroController)
    // The chessboard over the screen (SceneTransition) is silent: user 12-25, "씬 넘어 가는 장면은 아무 소리 없는게 좋아".
    public static class MenuSound
    {
        public enum Kind { Hover, Click, Tab, Open, Close, Toggle, Confirm, Piece, Page, MatchFound, Message, Invite, Goal, MatchStart, Item, Land,
                           StartNet, StartSword, Flight, ModeStamp, PartyJoin, PartyLeave, Buy, Wear, Error, GameStart, None }

        // A class on a button that says which sound its click makes ("snd-none": it plays its own, or none).
        public static string SoundClass(Kind kind) => "snd-" + kind.ToString().ToLowerInvariant();
        // A button that should not sound when the pointer comes onto it.
        public const string NoHover = "snd-nohover";

        // A start pressed is four within a second (MatchStart, StartNet, Flight, Land) and none may cut another off.
        const int Voices = 8;
        // The same kind again this soon is the same moment (a click that also opens a window, a drag over a slider).
        const float Repeat = .05f;
        // Kept small: the pitch moves a little so repeated clicks do not sound like a machine gun.
        const float Wobble = .025f;

        static GameObject host;
        static AudioSource[] voices;
        static int next;
        static ResourceRequest[] asked;
        static readonly float[] lastAt = new float[(int)Kind.None];

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            host = null;
            voices = null;
            asked = null;
            next = 0;
            for (int i = 0; i < lastAt.Length; i++) lastAt[i] = -1f;
        }

        // R1184: read in the background as the game starts. All of them at the first sound held the picture for .9 s.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Ask()
        {
            if (asked != null) return;
            asked = new ResourceRequest[(int)Kind.None];
            for (int i = 0; i < asked.Length; i++) asked[i] = Resources.LoadAsync<AudioClip>("UiSound/Menu" + (Kind)i);
        }

        // `after`: seconds until it is heard (what it goes with comes that much later).
        public static void Play(Kind kind, float after = 0f)
        {
            if (kind == Kind.None || !Application.isPlaying) return;
            int k = (int)kind;
            float now = Time.unscaledTime;
            if (lastAt[k] >= 0f && now - lastAt[k] < Repeat) return;
            lastAt[k] = now;
            float volume = GameSettings.UiSound;
            if (volume <= 0f) return;
            var clip = Clip(kind);
            if (clip == null || !Ready()) return;
            var voice = voices[next];
            next = (next + 1) % voices.Length;
            voice.Stop();
            voice.clip = clip;
            voice.volume = Mathf.Clamp01(volume);
            voice.pitch = 1f + Random.Range(-Wobble, Wobble);
            if (after > 0f) voice.PlayDelayed(after); else voice.Play();
        }

        /// <summary>R1185 (the user: "손맛이 없어졌다"): the knock of a thick plate landing on its side as the button goes down, under the
        /// click its release makes. The mode card's own landing, softly.</summary>
        public static void Press(float share)
        {
            float volume = GameSettings.UiSound * share;
            if (volume <= 0f || !Application.isPlaying) return;
            var clip = Clip(Kind.Land);
            if (clip == null || !Ready()) return;
            var voice = voices[next];
            next = (next + 1) % voices.Length;
            voice.Stop();
            voice.clip = clip;
            voice.volume = Mathf.Clamp01(volume);
            voice.pitch = 1f + Random.Range(-Wobble, Wobble);
            voice.Play();
        }

        static AudioClip Clip(Kind kind)
        {
            Ask();
            var request = asked[(int)kind];
            if (request == null) return null;   // told already
            var clip = request.asset as AudioClip;   // (not read yet: this one is waited for)
            if (clip != null) return clip;
            Debug.LogWarning("[ChessFight] 메뉴 소리 파일 없음: Resources/UiSound/Menu" + kind);
            asked[(int)kind] = null;
            return null;
        }

        static bool Ready()
        {
            if (voices != null && host != null) return true;
            host = new GameObject("Menu Sound");
            Object.DontDestroyOnLoad(host);
            voices = new AudioSource[Voices];
            for (int i = 0; i < Voices; i++)
            {
                var source = host.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.spatialBlend = 0f;
                source.ignoreListenerPause = true;
                source.priority = 32;
                voices[i] = source;
            }
            return true;
        }

        // The sound a click on this button makes: its class, else the chooser's, else a plain click.
        public static Kind KindOf(Button button, System.Func<Button, Kind?> choose = null)
        {
            if (button == null) return Kind.None;
            for (int i = 0; i < (int)Kind.None; i++)
                if (button.ClassListContains(SoundClass((Kind)i))) return (Kind)i;
            if (button.ClassListContains(SoundClass(Kind.None))) return Kind.None;
            var chosen = choose?.Invoke(button);
            return chosen ?? Kind.Click;
        }

        static Button ButtonOf(IEventHandler target)
        {
            for (var e = target as VisualElement; e != null; e = e.parent)
                if (e is Button b) return b;
            return null;
        }

        static readonly HashSet<VisualElement> wired = new HashSet<VisualElement>();

        // Hover and click sounds for every button under this root, now and later.
        public static void Wire(VisualElement root, System.Func<Button, Kind?> choose = null)
        {
            if (root == null) return;
            wired.RemoveWhere(e => e == null || e.panel == null);
            if (!wired.Add(root)) return;
            Button hovered = null;
            root.RegisterCallback<PointerOverEvent>(e =>
            {
                var button = ButtonOf(e.target);
                if (button == hovered) return;
                hovered = button;
                if (button != null && button.enabledInHierarchy && !button.ClassListContains(NoHover)) Play(Kind.Hover);
            });
            root.RegisterCallback<PointerLeaveEvent>(_ => hovered = null);
            root.RegisterCallback<ClickEvent>(e =>
            {
                var button = ButtonOf(e.target);
                if (button != null && button.enabledInHierarchy) Play(KindOf(button, choose));
            }, TrickleDown.TrickleDown);
        }
    }
}
