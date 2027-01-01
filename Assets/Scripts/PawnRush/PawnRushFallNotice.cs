using System.Collections.Generic;
using ChessFight.Game;
using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // R679 (the user after the 6 vs 6 test, 11-16: "낙하 시 유저피드백 확실히"): what a player is shown when its own
    // pawn falls off the course, into the water or into the other team's zone. Until now a match showed nothing at
    // all - the pawn floated or fell for a second and a half and was somewhere else (only the offline playtest's
    // help box said "추락!").
    //
    //   the fall     the screen's edges darken a little, a notice says "떨어졌습니다!" (or the water's / the zone's line)
    //                and who did it, its ring running out as the rule's delay does, and a sound
    //   the return   a short ivory notice, "다시 출발!", a sound, and a brass ring on the floor where the pawn stands
    //                again - the ring for every pawn, so the others see who came back where
    //   (R1185, dy 12-28: the screen is not covered dark and does not flash white any more, and the words are the other
    //   notices' - HudGlass.Notice - in place of big letters over the middle.)
    //
    // Nothing is sent. Every PC hears the same course rules as the host (KillVolume, WaterZone, FallDistanceRespawn,
    // TeamZone: a client's puppets pass through the same triggers, R502) and sees the return as the pawn's jump - a
    // step of more than JumpMetres in one frame, which only a teleport makes. A return that is never seen (a
    // checkpoint next to the fall) ends the notice a moment after the rule's delay.
    //
    // Sounds: `sfx_fall` and `sfx_respawn` in Resources/PawnRushMiniGameSfx, and until those files exist the skill's
    // fail sound and the promotion pad's chime in their place (PAWN_RUSH_AUDIO.md has the prompts).
    public sealed class PawnRushFallNotice : MonoBehaviour
    {
        enum Cause { Fall, Water, Zone }

        sealed class Drop
        {
            public Cause Cause;
            public float At, Delay;
            public Vector3 Last;
        }

        const float JumpMetres = 4f;        // a step this long in one frame is the respawn's teleport, not a fall
        const float GiveUp = 1.2f;          // past the rule's delay: the notice ends without a seen return
        const float BackSeconds = 1.3f;     // how long the return's line stays
        static readonly Color Brass = new Color(.85f, .7f, .35f), Edges = new Color(.09f, .04f, .02f);

        readonly Dictionary<ICharacterDriver, Drop> drops = new Dictionary<ICharacterDriver, Drop>();
        readonly List<ICharacterDriver> done = new List<ICharacterDriver>();
        float backAt = -10f;
        Cause backCause;
        Texture2D vignette;

        static PawnRushFallNotice live;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => live = null;

        /// <summary>R1237: a fall of this pawn is under way (from the rule that caught it until it is back): the standings keep
        /// its place meanwhile. A push back out of the other team's zone is none.</summary>
        public static bool Falling(ICharacterDriver who) =>
            live != null && who != null && live.drops.TryGetValue(who, out var drop) && drop.Cause != Cause.Zone;

        void OnEnable()
        {
            live = this;
            KillVolume.Entered += OnKill;
            WaterZone.Entered += OnWater;
            FallDistanceRespawn.Fell += OnFell;
            TeamZone.Intruded += OnIntruded;
        }

        void OnDisable()
        {
            KillVolume.Entered -= OnKill;
            WaterZone.Entered -= OnWater;
            FallDistanceRespawn.Fell -= OnFell;
            TeamZone.Intruded -= OnIntruded;
            drops.Clear();
            if (live == this) live = null;
            MineShowing = false;
        }

        void OnDestroy()
        {
            if (vignette != null) Destroy(vignette);
        }

        void OnKill(ICharacterDriver who, KillVolume volume) => Begin(who, volume.RespawnDelay, Cause.Fall);
        void OnWater(ICharacterDriver who, WaterZone water) => Begin(who, water.RespawnDelay, Cause.Water);
        void OnFell(ICharacterDriver who, FallDistanceRespawn rule) => Begin(who, rule.RespawnDelay, Cause.Fall);
        void OnIntruded(ICharacterDriver who, TeamZone zone) => Begin(who, 0f, Cause.Zone);

        // Called from physics callbacks: only noted here, nothing is moved (HANDOFF rule 14).
        void Begin(ICharacterDriver who, float delay, Cause cause)
        {
            if (who == null || drops.ContainsKey(who)) return;
            var target = who.FollowTarget;
            if (target == null) return;
            Vector3 at = target.position;
            // the garden's water puts pawns back through a kill volume just under its surface
            if (cause == Cause.Fall && WaterZone.SurfaceAt(at, out _, 1.5f)) cause = Cause.Water;
            drops[who] = new Drop { Cause = cause, At = Time.time, Delay = Mathf.Max(0f, delay), Last = at };
            if (who == MiniGameBase.LocalDriver && cause != Cause.Zone)
                ArenaFx.Sfx("sfx_fall", at, twoD: true, volume: .8f, fallbackPath: "PawnRushSkillSfx/SkillFail");
        }

        /// <summary>This PC's own pawn's fall notice is up (the tease loop's HUD, PawnRushTeaseHud, then puts the blamer's
        /// tease in its middle).</summary>
        public static bool MineShowing { get; private set; }

        void Update()
        {
            var me = MiniGameBase.LocalDriver;
            MineShowing = me != null && drops.ContainsKey(me);
            if (drops.Count == 0) return;
            done.Clear();
            foreach (var pair in drops)
            {
                var who = pair.Key;
                var drop = pair.Value;
                var target = who is Object o && o == null ? null : who.FollowTarget;
                if (target == null) { done.Add(who); continue; }
                Vector3 at = target.position;
                bool jumped = (at - drop.Last).sqrMagnitude > JumpMetres * JumpMetres;
                drop.Last = at;
                if (jumped) Back(who, drop, at);
                if (jumped || Time.time - drop.At > drop.Delay + GiveUp) done.Add(who);
            }
            foreach (var who in done) drops.Remove(who);
        }

        void Back(ICharacterDriver who, Drop drop, Vector3 at)
        {
            // the follow target is the hips: the ring goes on the floor under them
            Vector3 floor = at + Vector3.down * .9f;
            if (Physics.Raycast(at, Vector3.down, out var hit, 3f, ~0, QueryTriggerInteraction.Ignore)) floor = hit.point;
            ArenaFx.Ring(floor, .3f, 1.9f, .6f, Brass);
            if (who != MiniGameBase.LocalDriver) return;
            backAt = Time.time;
            backCause = drop.Cause;
            ArenaFx.Sfx("sfx_respawn", at, twoD: true, volume: .7f, fallbackPath: "PawnRushMiniGameSfx/sfx_mg_quarter");
        }

        void OnGUI()
        {
            if (Event.current.type != EventType.Repaint || LoadingScreenView.Showing) return;
            var me = MiniGameBase.LocalDriver;
            Drop mine = null;
            if (me != null) drops.TryGetValue(me, out mine);
            float back = Time.time - backAt;
            if (mine == null && back > BackSeconds) return;
            float s = HudGlass.Scale;
            var old = GUI.color;
            if (mine != null)
            {
                float since = Time.time - mine.At, k = Mathf.Clamp01(since / .15f);
                GUI.color = new Color(Edges.r, Edges.g, Edges.b, .55f * k);
                GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Vignette());
                GUI.color = new Color(1f, 1f, 1f, k);
                Fallen(FallLine(mine.Cause), BlameLine(me, mine) ?? Loc.T("체크포인트로 돌아갑니다"), PieceOf(me), MissionStation.LocalTeam == Teams.Black ? 1 : 0,
                       mine.Delay > .3f ? Mathf.Clamp01(1f - since / mine.Delay) : 0f, s);
            }
            else
            {
                float fade = Mathf.Clamp01(back / .08f) * Mathf.Clamp01((BackSeconds - back) / .3f);
                GUI.color = new Color(1f, 1f, 1f, fade);
                Returned(backCause == Cause.Zone ? Loc.T("상대 진영입니다!") : null, s);
            }
            GUI.color = old;
        }

        /// <summary>The fall's notice (also for the pictures of it): what happened, who did it or where to, and the ring with this
        /// player's piece in it.</summary>
        public static void Fallen(string what, string line, PieceKind piece, int team, float left, float s)
        {
            var said = new HudGlass.Said { Face = piece, Team = team, Ring = left, Title = what, Line = line };
            float room = HudRows.TopRoom;
            var size = HudGlass.NoticeSize(said, s, room);
            HudGlass.Notice(said, new Rect((Screen.width - size.x) * .5f, HudRows.Down("fall", HudRows.Fall, 184f * s, size.y), size.x, size.y), s, room);
        }

        /// <summary>The way back's short notice.</summary>
        public static void Returned(string why, float s)
        {
            var said = new HudGlass.Said { Mark = HudGlass.Mark.Check, Title = Loc.T("다시 출발!"), Line = why, Bright = true };
            float room = HudRows.TopRoom;
            var size = HudGlass.NoticeSize(said, s, room);
            HudGlass.Notice(said, new Rect((Screen.width - size.x) * .5f, HudRows.Down("fall", HudRows.Fall, 189f * s, size.y), size.x, size.y), s, room);
        }

        static PieceKind PieceOf(ICharacterDriver me) => me is IPromotable promotable && !(me is Object o && o == null) ? promotable.Piece : PieceKind.Pawn;

        // 12-05, the tease loop (놀림 고리 1, PawnRushTease; spec 폰러쉬-스킬-재미_12-05/04_구현/요청_놀림고리.md 1절): "룩 철수에게
        // 밀렸습니다" when the host blamed an enemy for this fall (heard from a second before it began), else null.
        static string BlameLine(ICharacterDriver me, Drop drop)
        {
            if (!(me is Component c) || c == null) return null;
            if (!PawnRushTease.FallBlame(c.gameObject, drop.At - 1f, out var b)) return null;
            string who = Loc.T(ChessPieces.Name(b.ByPiece)) + " " + b.ByName;
            // 12-05 merge (종합안 2절): a fall a skill made names the skill too - "룩 철수의 핀!에 떨어졌어요!". The name comes
            // with the blame (PawnRushTease.BlameNote.SkillName, filled where the skill book is seen).
            // (12-05 review: the name's own "!" and "~" off and the name in quotes - "룩 철수의 '무엄하다'에 떨어졌어요!", not
            // "무엄하다!에".)
            // (R1174: the skill's name in the language shown; the table has the match's skills since the codex.)
            string skill = b.SkillName != null ? Loc.T(b.SkillName).TrimEnd('!', '~', ' ', '?', '\uff01') : "";
            // R1185: what happened stands over it, so this line only says who did it, and with what.
            return b.How == PawnRushTease.BlameHow.Skill && b.Skill != 0 && skill.Length > 0 ? Loc.F("{0}의 {1}에 당했습니다", who, "'" + skill + "'") : Loc.F("{0}에게 밀렸습니다", who);
        }

        static string FallLine(Cause cause)
        {
            switch (cause)
            {
                case Cause.Water: return Loc.T("물에 빠졌습니다!");
                case Cause.Zone: return Loc.T("상대 진영입니다!");
                default: return Loc.T("떨어졌습니다!");
            }
        }

        // Clear in the middle, full at the corners: stretched over the screen and tinted.
        Texture2D Vignette()
        {
            if (vignette != null) return vignette;
            const int size = 96;
            vignette = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + .5f) / size * 2f - 1f, dy = (y + .5f) / size * 2f - 1f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy) / 1.4142f;
                    float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.32f, 1f, d));
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            vignette.SetPixels32(pixels);
            vignette.Apply(false, true);
            return vignette;
        }
    }
}
