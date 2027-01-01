using System;
using System.Collections.Generic;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// The Sword Fight F skills' sounds in the test bed (R106). 승규 asked for them "in the feel of the Pawn Rush and Queen of
    /// the Hill sounds", so each piece keeps the direction it got in Queen of the Hill (R104): king D 묵직한 타격, queen C
    /// 만화 효과음, rook C 만화 효과음, bishop D 묵직한 타격, knight A 아케이드 팡. Where the moment is the same kind of thing
    /// the Queen of the Hill clip is used as it is (queen's hit, bishop's rising hum, knight's leap and landing);
    /// the others were made in the same direction (ElevenLabs Sound Effects v2).
    /// R108: the rook's four are stone now, not cartoon (승규 님: "룩 sfx 다 바꿔줘, 띠요오옹 최악이야") — the floor cracking
    /// open, the slam with the towers thrusting up, a stone thud on a body, a crunch on a wall; no boing, whistle or ring.
    /// R116: the edge skills (E, R103) have one sound each, at their one dramatic moment, as 승규 picked on the R115 page:
    /// king D 애니 액션 (the sword into the stone), queen B 시네마틱 (from the gold line: the sucked-in whoosh peaks on the
    /// cut), rook B 시네마틱 (the chunk falling away), bishop E 원소 에너지 (the hands reaching, lifting the ally), knight D
    /// 애니 액션 (started <see cref="Delay"/> into the somersault so its hit is the kick). A sound that leads up to something
    /// that then does not happen (the skill called off or cut, the bishop letting go) fades out at once.
    /// R120: the bishop's F sounds are in the family of its edge sound (승규 님: "비숍도 잘 어울리는 소리로") — no more heavy
    /// hum and metal latch: a swirling energy gathering on the cast, a rushing wind streak as the hands shoot out, a gust
    /// bursting up from the floor ending in a soft deep thump as they grab the ankles; and the ally set down on the edge
    /// (<see cref="SfFxKind.BishopSet"/>) settles with a soft airy thump. 2026-11-26: that edge skill (the rescue hand) was
    /// replaced by the diagonal slide; its BishopReach, BishopCatch and BishopSet clips are gone, and so is QueenMiss (never
    /// raised).
    ///
    /// One clip per moment in Resources/SwordFightSkillSfx, named after the <see cref="SfFxKind"/>; the cast is per piece
    /// ("Cast" + piece, the knight has none: its leap is its cast). Prepared once when loaded with the shared normalization:
    /// the quiet lead-in and the silent tail are cut and the loudest 0.3 s is brought to −21 dB (R119, was −15; at most ×8, peaks under
    /// 0.98). Played flat (2D), panned a little by where the moment is on screen. The same moment twice in one frame (two
    /// pieces hit) sounds once.
    /// </summary>
    [DefaultExecutionOrder(211)]
    public partial class SwordFightSkillSfx : MonoBehaviour
    {
        public bool sound = true;
        [Range(0f, 1f)] public float volume = 1f;

        /// <summary>A prepared clip: what plays, and the samples the film mixes into its sound track.</summary>
        public sealed class Sound
        {
            public string name;
            public AudioClip clip;
            public float[] data;
            public int channels, rate;
            public float Length => data.Length / (float)(channels * rate);
        }

        /// <summary>Every sound started: the sound, its volume and its pan (−1 left .. 1 right). The film listens.</summary>
        public static event Action<Sound, float, float> Played;
        /// <summary>A sound faded out early (an edge skill called off): the sound and the fade's seconds. The film listens.</summary>
        public static event Action<Sound, float> Cut;

        const float CutFade = 0.06f;

        /// <summary>How loud each moment is next to the others (1 = the matched level). Times the settings' effects volume.</summary>
        static readonly Dictionary<string, float> Level = new Dictionary<string, float>
        {
            { "CastKing", 0.65f }, { "CastQueen", 0.7f }, { "CastRook", 0.65f }, { "CastBishop", 0.7f },
            { "KingParry", 0.95f }, { "KingCounterHit", 0.8f }, { "KingWhiff", 0.55f },
            { "QueenThrust", 0.8f }, { "QueenHit", 0.85f }, { "QueenStop", 0.55f },
            { "RookSlam", 0.9f }, { "RookHit", 0.8f }, { "RookBlocked", 0.7f },
            // 10-28 (사용자 "비숍 f 기존에 있던 사운드는 지우고 아예 새롭게"): the old F's BishopFire and BishopPin clips are
            // gone and CastBishop is a new take - the X cut's moments below are one family of airy steel swishes.
            { "KnightLeap", 1f }, { "KnightLand", 0.85f }, { "KnightHit", 0.8f },
            { "Interrupted", 0.55f },
            { "KingStab", 0.9f }, { "QueenMark", 0.9f }, { "RookCollapse", 0.95f }, { "KnightFlip", 1f },
            // 10-25 (승규 님: "칼집에서 뽑는 소리, 베인 뒤 한 박자 늦게 반응"): the queen's draw as she goes through, and the cut a beat later.
            { "QueenBlink", 0.9f }, { "QueenCut", 0.9f },
            // 10-26 later (승규 님): KnightFlip, QueenThrust, KingVault (stronger, cinematic), BishopReach and BishopSet are
            // new realistic takes in place of the old ones.
            // 10-26, the realistic effects' own sounds (ElevenLabs): the knight's kick landing,
            // the queen's sparks on the thrust and on the hit, the king's vault off the sword and its landing, the bishop's catch.
            { "KnightKickHit", 0.85f }, { "QueenThrustSparks", 0.55f }, { "QueenHitSparks", 0.6f },
            { "KingVault", 0.75f }, { "KingLand", 0.85f }, { "RookTremble", 0.85f },
            // 10-28 (the king's edge effects E2, E5, E6): the crown drawn on his landing spot, the enemies his landing hits
            // (under KingLand), the fall when his sword is cut out.
            { "KingMark", 0.55f }, { "KingLandHit", 0.6f }, { "KingDrop", 0.6f },
            // 10-28, the moments the new effects (R172 - R203) drew without a sound: the bishop's X cut (the second sword
            // forming, the throw, the cross, a piece it took), the king's counter cut, the knight's crouch and kick on the
            // edge, the queen's edge cut missing.
            { "BishopDraw", 0.6f }, { "BishopLeap", 0.75f }, { "BishopCross", 0.85f }, { "BishopHit", 0.8f },
            { "KingCounterSpin", 0.8f }, { "KnightCrouch", 0.6f }, { "KnightKick", 0.75f },
            // 10-29: each piece's sword whoosh on a click cut (SwordFightPawn.SwingSound), under the skills' moments.
            // The rook's heavy blade (rook_c in code) a little under its old level (승규 님: "룩 휘두르는 소리 아주 살짝만 낮추고"), then it and the queen's a little
            // lower again ("퀸이랑 룩 칼 휘두르는 소리 조금만 낮춰").
            // The rook's louder (승규 님: "룩 사운드를 키워주고"): its low rumble reads quiet at the same level. So does the bishop's
            // thin flick (the A made in code: "B로해서 소리 키워줘", then "A로 해줘").
            // 10-29 later ("비숍 칼 휘두르는 사운드 다시"): the bishop's is a fuller blade now (pawn_swing.py bishop_d), so
            // less of a lift than the thin flick had. (The shipped SwingBishop.mp3 was the ElevenLabs take "SwingBishop G" of
            // the R236 flow, not pawn_swing.py output; 2026-11-26 R845 it is a new take made on the paid plan.)
            // 2026-11-26 R845: every ElevenLabs clip in this folder except SwordHit/SwingPawn/SwingRook (made in code) is a
            // new take made on the paid plan, same names (Tools/Sfx/Regen2026, Docs/Skills/SOUND.md 'R845').
            { "SwingKing", 0.5f }, { "SwingQueen", 0.42f }, { "SwingRook", 0.7f }, { "SwingBishop", 0.75f },
            { "SwingKnight", 0.5f }, { "SwingPawn", 0.5f },
            // 10-29 (승규 님: "상대맞출 때 sfx … 모든 기물 동일하게"): one sword hit for every piece (SwordFightPawn.FlashHit).
            // A touch louder (승규 님: "상대 맞을 때 소리 아주아주 살짝만 키워줘").
            // 10-29 later (승규 님: the old one sounded like blade on blade): now a blade striking a wooden figure, ElevenLabs
            // take B (a whoosh into a dull wooden thunk). 10-30 (승규 님: "0.9까지 키워"), then
            // "좀 더 굵직하게": SwordHit.wav is B with more low body (Tools/Sfx/SwordFightSwing/sword_hit_thick.py).
            { "SwordHit", 0.9f },
            // R871 (user 11-27: "장외! 문구가 나오는 사운드" → take A2, "bgm이랑 이질감 없이"): the 장외! stamp's wooden stamp
            // thump, under the music's point duck (SwordFightMatch.Music DuckPoint)
            // (ArtSource/SwordFight/RingOutSfx/bake.py; played by SwordFightMatch.Hud with the stamp, centred).
            { "RingOut", 1.25f },   // 11-27 "장외! 소리만 좀 키우자": was 0.8; at the default effects volume (0.8) this is full level
            // R808 (승규 님 11-23: "피격에 따른 사용자에 피드백이 있어야함"): under this screen's own hits (cut or cut by), the same
            // clip a fourth lower for more body (SwordFightPawn.PlayCut); a cut stopped on a protected piece's shell rings
            // as the king's guard does, a little higher (SfFxKind.SwordBlocked).
            { "SwordHitBody", 0.55f }, { "SwordBlocked", 0.7f },
            // R236 10-29 (승규 님: "알맞는 sfx 넣어줘 일레븐렙스에서"): the bishop's diagonal slide in his edge family (wind
            // energy, R116 E): the aim opening and called off (his own screen, from SwordFightSkillFx.BishopSlide), the
            // glide, an enemy shoved off his way, the stop.
            { "BishopSlideAim", 0.5f }, { "BishopSlideCancel", 0.45f }, { "BishopSlide", 0.85f }, { "BishopSlideHit", 0.75f },
            { "BishopSlideStop", 0.55f },
            // 12-06 (사용자 "판이 떨어지는 효과 … 사운드를 넣어줘" → 예고 · 떨어지는 순간): the board's ghost passes
            // (SwordFightMatch.Board HearBoard), once per pass on every screen, centred on its squares
            // (ArtSource/SwordFight/BoardDropSfx: ElevenLabs takes, the user picks by ear).
            // 12-06 "wc3 dc2 해서 사운드를 좀 크게": the effects volume tops a Level out at 1.25 (the default 0.8 × 1.25 = 1),
            // so past that they are louder clips (Hotter).
            { "BoardWarn", 1.25f }, { "BoardDrop", 1.25f },
            // JY-sword-rework (UltClip): the deep ultimates' quiet beats - a mark (the queen's next sword hanging, a piece
            // through the bishop's door) and the rook's walls sinking - are their piece's clip well under its own level.
            { "UltQueenMark", 0.3f }, { "UltBishopPass", 0.35f }, { "UltRookSink", 0.4f },
            // 2026-12-31 (개편판): the seven new skills' (SwordFightSkillSfx.Trio.cs), at the levels of the page the user
            // picked them on (ArtSource/SwordFight/ReworkSfx/recipe.py) and a quarter more.
            // 2027-01-01 (the user: "새로 들어간 스킬 사운드가 전체적으로 좀 소리가 작아"): +6 dB in all, 2 here and 4 in the clips (NewHot).
            { "ThirdKing", 0.82f }, { "KingDecreeStrike", 1.13f }, { "KingDecreePlant", 1.07f }, { "KingDecreeHit", 0.76f },
            { "ThirdRook", 0.53f }, { "RookKeepPart1", 0.73f }, { "RookKeepPart2", 0.78f }, { "RookKeepPart3", 0.84f }, { "RookKeepPart4", 0.89f },
            { "RookKeepPart5", 0.96f }, { "RookKeepPart6", 1.01f }, { "RookKeepDone", 1.13f }, { "RookKeepSweep", 1.13f }, { "RookKeepHit", 1.2f }, { "RookKeepFall", 0.76f },
            { "KnightMoonHop", 0.88f }, { "KnightMoonRise", 0.63f }, { "KnightMoonCut", 1.13f }, { "KnightMoonHit", 0.76f },
            { "BishopShadeDive", 1.01f }, { "BishopShadeUnder", 0.44f }, { "BishopShadeLock", 0.82f }, { "BishopShadeRise", 1.13f }, { "BishopShadeHit", 0.76f },
            { "BishopShadeLand", 0.63f },
            { "QueenChainThrow", 0.88f }, { "QueenChainCatch", 0.95f }, { "QueenChainHit", 1.07f }, { "QueenChainMiss", 0.76f },
            { "QueenCrownCast", 0.88f }, { "QueenCrownTurn", 0.38f }, { "QueenCrownParry", 1.01f }, { "QueenCrownBurst", 1.13f }, { "QueenCrownHit", 0.76f },
            { "QueenDarkCast", 1.01f }, { "QueenDarkHold", 0.4f }, { "QueenDarkCut", 1.13f }, { "QueenDarkHit", 0.76f },
        };

        /// <summary>12-06: clips matched louder than the others' −21 dB, in dB (Prepare; the peak limit still holds). The
        /// board's warning and drop (user: "사운드를 좀 크게"): both takes are dense (peaks 6.5 and 9.4 dB over their
        /// loudest 0.3 s), so +6 dB leaves them headroom. Then "판 금이 가는 사운드 더 크게": the drop's crack +10 dB
        /// (its peak then at about −1.6 dB, just under the limit: the most it can go).</summary>
        static readonly Dictionary<string, float> Hotter = new Dictionary<string, float> { { "BoardWarn", 6f }, { "BoardDrop", 10f } };

        /// <summary>Moments that play another moment's clip (10-28): the king's landing hit is his counter's hit, his fall
        /// when the sword is cut out is his whiff (the gold falling from the blade) - one family of sounds for the king.</summary>
        static readonly Dictionary<string, string> Alias = new Dictionary<string, string>
        {
            { "KingLandHit", "KingCounterHit" }, { "KingDrop", "KingWhiff" },
            { "SwordHitBody", "SwordHit" }, { "SwordBlocked", "KingParry" },   // R808
            // (10-29: the queen's edge cut finding no one has its own QueenMiss now, not her thrust's stop - 승규 님 "퀸 E
            // 스킬 sfx 하나하나 다시".)
            // JY-sword-rework: the deep ultimates' quiet beats (UltClip; their levels in Level).
            { "UltQueenMark", "CastQueen" }, { "UltBishopPass", "BishopSlide" }, { "UltRookSink", "RookTremble" },
            // 2026-12-31 (개편판): a new skill's blow on a body is its piece's hit, and the bishop lands as from his slide.
            { "KingDecreeHit", "KingCounterHit" }, { "KnightMoonHit", "KnightHit" }, { "BishopShadeHit", "BishopHit" },
            { "QueenCrownHit", "QueenHit" }, { "QueenDarkHit", "QueenHit" }, { "BishopShadeLand", "BishopSlideStop" },
        };

        /// <summary>Sounds laid over a moment's own, started with it and never delayed (10-26): the queen's sparks.</summary>
        static readonly Dictionary<string, string[]> Layers = new Dictionary<string, string[]>
        {
            { "QueenThrust", new[] { "QueenThrustSparks" } },
            { "QueenHit", new[] { "QueenHitSparks" } },
            // 10-28: the king's sword going in starts the swell of the crown drawn where he will land (E2).
            { "KingStab", new[] { "KingMark" } },
        };

        /// <summary>The edge skills' sounds (R116): each belongs to its skill while it runs and stops if that is called off.
        /// The rook's plays when its chunk falls (the floor's news, not a skill moment).</summary>
        static readonly HashSet<string> Edge = new HashSet<string> { "KingStab", "KingMark", "QueenMark", "RookCollapse", "KnightCrouch", "KnightFlip", "KnightKick", "BishopSlide",
            "ThirdKing", "ThirdRook", "KingDecreePlant", "KnightMoonRise", "BishopShadeDive", "QueenChainCatch", "QueenCrownCast" };

        /// <summary>Seconds (game time, the skill's own clock) after its moment a sound starts. 10-26: none now - the knight's
        /// somersault sound is its spin from the start (승규 님: "기존 소리 말고 다른 소리"), and its kick has its own
        /// KnightKickHit; it was 0.45 s for the old clip whose hit was the kick.</summary>
        static readonly Dictionary<string, float> Delay = new Dictionary<string, float>();

        public const string Folder = "SwordFightSkillSfx";
        const int Voices = 16;   // (12 until the rook's sword, built of seven sounds in a second: 2026-12-31)

        readonly Dictionary<string, Sound> sounds = new Dictionary<string, Sound>();
        readonly Dictionary<string, int> lastFrame = new Dictionary<string, int>();
        AudioSource[] voices;
        float[] fading;
        int next;

        struct Waiting { public string name; public Vector3 at; public SwordFightSkills by; public float left; }
        readonly List<Waiting> waiting = new List<Waiting>();
        // The edge skill sounds each piece has going (the moment's own and its layers): their voices and sounds.
        readonly Dictionary<SwordFightSkills, List<(int voice, Sound sound)>> edgeVoice = new Dictionary<SwordFightSkills, List<(int, Sound)>>();
        SwordFightSkillFx fx;

        /// <summary>The bed's sounds, for the probe's report.</summary>
        public static SwordFightSkillSfx Current { get; private set; }
        public IReadOnlyDictionary<string, Sound> Sounds => sounds;
        /// <summary>How many sounds each clip started since the scene began (the probe checks the skills reach them).</summary>
        public readonly Dictionary<string, int> Count = new Dictionary<string, int>();

        /// <summary>The clip a moment plays: the cast is the piece's own, the rest are the moment's name.</summary>
        public static string ClipName(SfFxEvent e) =>
            e.kind == SfFxKind.Cast ? (e.by != null && e.by.Pawn != null ? "Cast" + e.by.Piece : null)
            : e.kind == SfFxKind.ThirdCast ? (e.by != null && e.by.Pawn != null ? "Third" + e.by.Piece : null)
            : e.kind >= SfFxKind.UltCast && e.kind <= SfFxKind.UltEnd ? UltClip(e)
            : e.kind.ToString();

        /// <summary>JY-sword-rework: the ultimates have no clips of their own yet, so each moment borrows its piece's
        /// nearest one (the cast, the blow, the hit; the rook's wall crumbles as his chunk falls). Null: silent.
        /// TODO(rework): their own clips (ElevenLabs, as R116) once JY has played them.</summary>
        static string UltClip(SfFxEvent e)
        {
            if (e.by == null || e.by.Pawn == null) return null;
            var piece = e.by.Piece;
            switch (e.kind)
            {
                case SfFxKind.UltCast:
                    return piece == ChessFight.Network.PieceKind.Knight ? "KnightCrouch" : piece == ChessFight.Network.PieceKind.Pawn ? null : "Cast" + piece;
                case SfFxKind.UltBeat:
                    // A mark (order >= 10, the deep ones': the queen's next sword hanging, a piece through the bishop's
                    // door) is no blow, and the deep rook's walls sinking (beat 3) no slam: a quiet clip, not the blow's.
                    if (e.order >= 10)
                        return piece == ChessFight.Network.PieceKind.Queen ? "UltQueenMark" : piece == ChessFight.Network.PieceKind.Bishop ? "UltBishopPass" : null;
                    if (piece == ChessFight.Network.PieceKind.Rook && e.order == 3) return "UltRookSink";
                    switch (piece)
                    {
                        case ChessFight.Network.PieceKind.King: return "KingCounterSpin";
                        case ChessFight.Network.PieceKind.Queen: return "RookSlam";
                        case ChessFight.Network.PieceKind.Rook: return "RookSlam";
                        case ChessFight.Network.PieceKind.Bishop: return "BishopCross";
                        case ChessFight.Network.PieceKind.Knight: return e.order >= 2 ? "KnightLand" : "KnightLeap";
                    }
                    return null;
                case SfFxKind.UltHit:
                    switch (piece)
                    {
                        case ChessFight.Network.PieceKind.King: return "KingCounterHit";
                        case ChessFight.Network.PieceKind.Queen: return "QueenHit";
                        case ChessFight.Network.PieceKind.Rook: return "RookHit";
                        case ChessFight.Network.PieceKind.Bishop: return "BishopHit";
                        case ChessFight.Network.PieceKind.Knight: return "KnightHit";
                    }
                    return null;
                case SfFxKind.UltEnd:
                    // The light rook's wall crumbles at its end; the deep rook's walls have already sunk with their quiet
                    // beat 3 (the rook never falls back to the light one), so nothing loud follows them.
                    return piece == ChessFight.Network.PieceKind.Rook && e.order == 0 && !SwordReworkNow.Has(ChessFight.Network.SwordFeature.DeepUlt) ? "RookCollapse" : null;
            }
            return null;
        }

        /// <summary>R1135 ⑤: the effects it goes with, where they are made anew for each skill and the sounds stay (CodexSkillShow).</summary>
        internal void Follow(SwordFightSkillFx effects) => fx = effects;

        void Awake()
        {
            Current = this;
            fx = GetComponent<SwordFightSkillFx>();
            foreach (var clip in Resources.LoadAll<AudioClip>(Folder))
            {
                var s = Prepare(clip);
                if (s != null) sounds[clip.name] = s;
            }
            var holder = new GameObject("Sword Fight skill sounds").transform;
            holder.SetParent(transform, false);
            voices = new AudioSource[Voices];
            fading = new float[Voices];
            for (int i = 0; i < Voices; i++)
            {
                var a = holder.gameObject.AddComponent<AudioSource>();
                a.playOnAwake = false;
                a.spatialBlend = 0f;
                voices[i] = a;
            }
            SwordFightSkills.Fx += OnFx;
            SwordFightEdgeFloor.Changed += OnFloor;
        }

        void OnDestroy()
        {
            SwordFightSkills.Fx -= OnFx;
            SwordFightEdgeFloor.Changed -= OnFloor;
            if (Current == this) Current = null;
            foreach (var s in sounds.Values) Destroy(s.clip);
        }

        void OnFx(SfFxEvent e)
        {
            if (e.kind == SfFxKind.EdgeCancel || e.kind == SfFxKind.BishopDrop) { CutEdge(e.by); return; }
            if (OnTrioFx(e)) return;
            // R808: a click cut stopped on a protected piece's shell - the swords' sound, at this screen's own level when it
            // is this player's cut or shell, quieter further off for the others'.
            if (e.kind == SfFxKind.SwordBlocked)
            {
                bool mine = Viewer(e.by != null ? e.by.Pawn : null) || Viewer(e.target);
                Play("SwordBlocked", e.at, e.by, UnityEngine.Random.Range(1.06f, 1.16f), Heard(e.at, mine));
                return;
            }
            // 10-28: the king's sword cut out - the crown's swell stops, then his fall plays.
            if (e.kind == SfFxKind.KingDrop) CutEdge(e.by);
            string name = ClipName(e);
            if (name != null && Layers.TryGetValue(name, out var layers))
                foreach (var layer in layers) Play(layer, e.at, e.by);
            if (name != null && Delay.TryGetValue(name, out float wait) && wait > 0f)
            {
                if (sound && sounds.ContainsKey(name)) waiting.Add(new Waiting { name = name, at = e.at, by = e.by, left = wait });
                return;
            }
            Play(name, e.at, e.by);
        }

        void OnFloor(SwordFightEdgeFloor.Collapse c)
        {
            // 10-26 (승규 님: "그 특정 땅이 흔들리는데 그 소리가 없어"): the chunk's tremble before it falls has its rumble.
            if (c.phase == SwordFightEdgeFloor.Phase.Crack) Play("RookTremble", c.lip, c.by);
            if (c.phase == SwordFightEdgeFloor.Phase.Open) Play("RookCollapse", c.lip, c.by);
        }

        void Update()
        {
            StepTrio();
            for (int i = waiting.Count - 1; i >= 0; i--)
            {
                var w = waiting[i];
                // The skill's clock: held in a hit stop, slowed in a slow motion.
                w.left -= Time.deltaTime;
                if (w.left > 0f) { waiting[i] = w; continue; }
                waiting.RemoveAt(i);
                if (w.by != null && w.by.EdgeStage != SfEdge.None) Play(w.name, w.at, w.by);
            }
            for (int v = 0; v < voices.Length; v++)
            {
                if (fading[v] <= 0f) continue;
                var a = voices[v];
                a.volume = Mathf.Max(0f, a.volume - fading[v] * Time.unscaledDeltaTime);
                if (a.volume <= 0f) { a.Stop(); fading[v] = 0f; }
            }
        }

        /// <summary>An edge skill called off or let go: its sound (waiting or playing) fades out.</summary>
        void CutEdge(SwordFightSkills by)
        {
            if (by == null) return;
            waiting.RemoveAll(w => w.by == by);
            if (!edgeVoice.TryGetValue(by, out var held)) return;
            edgeVoice.Remove(by);
            foreach (var (voice, s) in held)
            {
                var a = voices[voice];
                if (!a.isPlaying || a.clip != s.clip) continue;
                fading[voice] = a.volume / CutFade;
                Cut?.Invoke(s, CutFade);
            }
        }

        /// <summary>A moment that is no <see cref="SfFxKind"/> (the effects see it themselves, like the bishop's second
        /// sword forming): its sound, if a bed's sounds are up.</summary>
        public static void Moment(string name, Vector3 at, SwordFightSkills by, float pitch = 1f, float share = 1f)
        {
            if (Current != null) Current.Play(name, at, by, pitch, share);
        }

        /// <summary>R808: whether <paramref name="pawn"/> is this screen's own player (the match camera's): its cuts and the
        /// cuts on it are heard at their own level (Heard). True with no player to tell (the film, a test bed without one),
        /// so everything is heard as it was.</summary>
        public static bool Viewer(RagdollPawn pawn)
        {
            var fx = Current != null ? Current.fx : null;
            return fx == null || fx.HearsAsOwn(pawn);
        }

        /// <summary>R813: this screen's own player's piece, null with none (SwordFightFeelLog's counts).</summary>
        public static RagdollPawn ViewerPawn => Current != null && Current.fx != null ? Current.fx.ViewerPawn : null;

        /// <summary>R808 (승규 님 11-23, the online play: "피격을 해도 허공을 가로지르는 것 같음, 피격에 따른 사용자에 피드백이
        /// 있어야함"): how much of a sword sound's level this screen hears. The sounds are flat (2D) and were as loud on every
        /// screen for every piece, so with 9 players one's own cuts and hits were lost among everyone else's. This
        /// screen's own (<paramref name="mine"/>) stay at their level; the others' are at OthersNear of it up to
        /// OthersNearTo metres from this player's piece, falling to OthersFar by OthersFarFrom.</summary>
        public static float Heard(Vector3 at, bool mine)
        {
            if (mine || Current == null || Current.fx == null) return 1f;
            var me = Current.fx.ViewerPawn;
            var cam = Current.fx.ViewCamera;
            Vector3 ear = me != null ? me.Hips.position : cam != null ? cam.transform.position : at;
            float d = Vector3.Distance(ear, at);
            return Mathf.Lerp(OthersNear, OthersFar, Mathf.InverseLerp(OthersNearTo, OthersFarFrom, d));
        }

        public const float OthersNear = 0.7f, OthersFar = 0.3f, OthersNearTo = 3f, OthersFarFrom = 12f;

        // R808: the voice each name started this frame and at what share, so a louder one the same frame (this screen's own
        // hit after someone else's) takes the voice over instead of being dropped.
        readonly Dictionary<string, (int voice, float gain)> frameVoice = new Dictionary<string, (int, float)>();

        void Play(string name, Vector3 at, SwordFightSkills by, float pitch = 1f, float share = 1f)
        {
            if (!sound || name == null) return;
            if (!sounds.TryGetValue(Alias.TryGetValue(name, out string other) ? other : name, out var s)) return;
            float gain = Mathf.Clamp01(volume * (Level.TryGetValue(name, out float l) ? l : 1f) * ChessFight.Game.GameSettings.Effects * Mathf.Max(0f, share));
            float pan = Pan(at);
            if (lastFrame.TryGetValue(name, out int f) && f == Time.frameCount)
            {
                // The same moment twice in one frame sounds once - at the louder of the two.
                if (frameVoice.TryGetValue(name, out var was) && gain > was.gain && voices[was.voice].clip == s.clip)
                {
                    voices[was.voice].volume = gain;
                    voices[was.voice].panStereo = pan;
                    frameVoice[name] = (was.voice, gain);
                }
                return;
            }
            lastFrame[name] = Time.frameCount;
            Count[name] = Count.TryGetValue(name, out int n) ? n + 1 : 1;
            int voice = next;
            frameVoice[name] = (voice, gain);
            var a = voices[voice];
            next = (next + 1) % voices.Length;
            fading[voice] = 0f;
            a.Stop();
            a.clip = s.clip;
            a.volume = gain;
            a.panStereo = pan;
            a.pitch = pitch;
            a.Play();
            if (by != null && Edge.Contains(name))
            {
                if (!edgeVoice.TryGetValue(by, out var held)) edgeVoice[by] = held = new List<(int, Sound)>();
                held.RemoveAll(h => !voices[h.voice].isPlaying || voices[h.voice].clip != h.sound.clip || h.voice == voice);
                held.Add((voice, s));
            }
            Played?.Invoke(s, gain, pan);
        }

        float Pan(Vector3 at)
        {
            var cam = fx != null ? fx.ViewCamera : Camera.main;
            if (cam == null) return 0f;
            var v = cam.WorldToViewportPoint(at);
            return v.z <= 0f ? 0f : Mathf.Clamp(v.x * 2f - 1f, -1f, 1f) * 0.4f;
        }

        /// <summary>Cut the quiet lead-in and the silent tail, match the loudness (see the class notes).</summary>
        static Sound Prepare(AudioClip clip)
        {
            if (clip.loadState != AudioDataLoadState.Loaded && !clip.LoadAudioData()) return null;
            int ch = Mathf.Max(1, clip.channels), rate = clip.frequency, frames = clip.samples;
            var raw = new float[frames * ch];
            if (frames == 0 || !clip.GetData(raw, 0)) return null;

            float Peak(int frame)
            {
                float m = 0f;
                for (int c = 0; c < ch; c++) m = Mathf.Max(m, Mathf.Abs(raw[frame * ch + c]));
                return m;
            }
            float top = 0f;
            for (int i = 0; i < frames; i++) top = Mathf.Max(top, Peak(i));
            if (top <= 1e-5f) return null;
            // Lead-in: up to 5 ms before the first sample over 1/16 of the peak. Tail: 30 ms after the last over 1/300.
            int first = 0, last = frames - 1;
            while (first < frames && Peak(first) < top / 16f) first++;
            while (last > first && Peak(last) < top / 300f) last--;
            first = Mathf.Max(0, first - rate / 200);
            last = Mathf.Min(frames - 1, last + rate * 3 / 100);
            bool loop = Loops.Contains(clip.name);   // (as it is: its end runs on into its start)
            if (loop) { first = 0; last = frames - 1; }
            int count = last - first + 1;
            var data = new float[count * ch];
            Array.Copy(raw, first * ch, data, 0, data.Length);

            // Loudest 0.3 s (RMS over the channels) → −21 dB, at most ×8, peaks under 0.98. R119: it was −15 dB; the online
            // test found the sounds loud ("기본 사운드가 크다"), so everything sits 6 dB (half as loud) lower.
            int win = Mathf.Min(count, Mathf.RoundToInt(rate * 0.3f));
            double sum = 0, best = 0;
            for (int i = 0; i < count; i++)
            {
                for (int c = 0; c < ch; c++) sum += data[i * ch + c] * (double)data[i * ch + c];
                if (i >= win)
                    for (int c = 0; c < ch; c++) sum -= data[(i - win) * ch + c] * (double)data[(i - win) * ch + c];
                if (i >= win - 1) best = Math.Max(best, sum);
            }
            float rms = (float)Math.Sqrt(best / Math.Max(1, win * ch));
            float target = -21f + (Hotter.TryGetValue(clip.name, out float hot) ? hot : OfNewSkill(clip.name) ? NewHot : 0f);
            float gain = Mathf.Min(8f, Mathf.Pow(10f, target / 20f) / Mathf.Max(1e-5f, rms), 0.98f / top);
            int fade = loop ? 0 : Mathf.Min(count, rate * 3 / 100);
            for (int i = 0; i < count; i++)
            {
                float g = gain * (i >= count - fade ? (count - 1 - i) / (float)fade : 1f);
                for (int c = 0; c < ch; c++) data[i * ch + c] *= g;
            }

            var made = AudioClip.Create(clip.name, count, ch, rate, false);
            made.SetData(data, 0);
            return new Sound { name = clip.name, clip = made, data = data, channels = ch, rate = rate };
        }
    }
}
