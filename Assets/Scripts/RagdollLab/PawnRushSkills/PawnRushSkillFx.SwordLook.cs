using ChessFight.Gameplay;
using ChessFight.Network;
using ChessFight.VFX;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// R1028 (사용자 12-08: "소드파이트에서 베기랑 궁극기를 기존 f랑 e 쉐이더랑 그래픽에 맞게 고치고 … 킹부터", "기존 연출은 유지
    /// … 궁극기 UI가 복잡하니까 일단 아무것도 넣지 마"): Sword Fight's ultimates are Pawn Rush's driven ones (R1027), drawn by
    /// this class. With <see cref="SwordLook"/> on (only Sword Fight's own copy: SwordFightMatch.Rush.cs and the skill test
    /// bed set it) a piece done so far keeps every beat of its ultimate but is drawn as its Sword Fight F and E skills are:
    /// the piece's own VFX prefabs (Resources/VfxSets/&lt;Piece&gt;, the VFX_* shaders), its colour instead of Pawn Rush's
    /// teal, and the other side's drawn red on this screen as R534 does for the F and E skills. Pawn Rush itself never
    /// sets it, so nothing there changes. Done: the king's 킹 워크 (PawnRushSkillFx.KingWalk.cs), the rook's 룩앤롤 (R1029, PawnRushSkillFx.RookRoll.cs), the queen's 여왕 강림 (R1030, PawnRushSkillFx.QueenDescent.cs), the knight's 나이트메어 (R1038, PawnRushSkillFx.NightmareLook.cs). The HUD is untouched, and of the sounds the common cue (the night and the aura's, below) is new and Pawn Rush's code-made ones are off; the pieces' own are
    /// untouched. Nobody has seen it in Unity yet.
    /// R1036 (사용자 12-09: "궁극기도 소드파이트 f e 온라인 화면 구분 처럼 구별을 해야 해"): online, every piece's whole ultimate
    /// - the knight's and the common parts too, not only what each rework repainted - is red on the other side's screens
    /// and in its own colours on its caster's, its side's and a spectator's (SwordOwn, SwordNow, SwordFoe below;
    /// Docs/Skills/SWORD_FIGHT_ULT_SCREENS_v0.1.md). Offline nothing is red any more, as with the F and E skills.
    /// </summary>
    public partial class PawnRushSkillFx
    {
        /// <summary>Sword Fight's look for the pieces done so far (see the class). Off in Pawn Rush.</summary>
        public bool SwordLook
        {
            get => swordLook;
            set
            {
                swordLook = value;
                // R1036: the design A kit's parts (a hit body's flash, an ink mark) know their caster too.
                if (kit != null)
                {
                    kit.Claimed = value ? SwordClaim : (System.Action<RagdollPawn, Transform>)null;
                    kit.Foe = value ? SwordFoe : (System.Func<RagdollPawn, bool>)null;
                }
            }
        }
        bool swordLook;

        /// <summary>The king's gold as his Sword Fight skills light things (SwordFightSkillFx.KingGold), and its pale
        /// form (the prefabs' slivers: the gold halfway to warm white).</summary>
        static readonly Color SwordKingGold = new Color(1f, 0.76f, 0.38f);
        static readonly Color SwordKingPale = new Color(1f, 0.88f, 0.66f);

        SkillTeamTint swordTint;

        // ---------------------------------------------------------------- R1036: whose ultimate, on whose screen

        // R1036 (사용자 12-09: "궁극기도 소드파이트 f e 온라인 화면 구분 처럼 구별을 해야 해"): the ultimates follow the F and E
        // skills' two online rules, whole - every piece, every part.
        //   R534: each screen draws the OTHER side's ultimate red (brightness and alpha kept, only the hue), its own side's
        //         and its own in their colours. A spectator's screen: nothing red. Solid lit things (a stone tower, a holy
        //         sword, a chain) and the dust keep their colours; a danger warning meant red for everyone stays so.
        //   R535: the other side's aim previews are not drawn; the ultimate itself everyone sees. Nothing to change for
        //         it: every ultimate's aim (the knight's squares, arc and marks, the queen's aim light, squares and rings,
        //         the rings before the key, the red outlines) is drawn on its caster's screen only (Viewer == u.by), since
        //         the aim comes from that screen's camera. What the other side does see before a blow - the king's fan,
        //         the rook's open file, the queen's shadow and downdraft, the knight's landing circle, the bishop's four
        //         squares - is the warning to get out of the way, as the edge-collapse warning is in R535: it stays.
        // Online only, as R534 is (a Steam match or the loopback test; SwordSidesOffline turns it on in a test bed), never
        // while a film's camera is on (ViewOverride), and off with the F and E skills' switch
        // (SwordFightSkillFx.TeamTintOn). No packet: each PC paints its own screen.
        //
        // How: the effects are made in hundreds of places, so they are not repainted where they are made. Whatever an
        // ultimate's moment (OnSkillFx), its show's frame (UltStep) or one of its running effects (the anims' loop) makes is
        // made inside SwordOwn(caster) .. SwordOwnEnd: the new effects remember the caster (Anim.owner) and step inside
        // their own SwordOwn later, the new objects under the root (and the kit's) are handed to SkillTeamTint, which turns
        // a foe's red at the end of the frame, and the sparks and motes emitted meanwhile (shared particle systems) are
        // emitted red. What that cannot reach is painted where it is made, with SwordSide: batch meshes with their
        // colours in the vertices, words, the pooled stage lights, a hit body's flash, this screen's edge.

        /// <summary>The online rule in a test bed too (offline): the other side as this screen's player sees it.</summary>
        public static bool SwordSidesOffline;

        static bool SwordOnline => LabNetLink.Current != null && LabNetLink.Current.MatchActive;

        /// <summary><paramref name="pawn"/> is on the other side from this screen's player, where the two rules hold
        /// (Sword Fight, online, no film). Pawn Rush's own copy (SwordLook off) keeps the plain test it had.</summary>
        bool SwordOtherSide(RagdollPawn pawn)
        {
            var me = Viewer;
            if (me == null || pawn == null || pawn == me) return false;
            if (!SwordLook) return Teams.AreEnemies(me.Team, pawn.Team);
            if (!SwordSidesOffline && FilmViewer == null && (!SwordOnline || ViewOverride != null)) return false;
            return me.Team != Teams.None && pawn.Team != Teams.None && me.Team != pawn.Team;
        }

        /// <summary><paramref name="owner"/> is on the other side from this screen's player (their effects go red).</summary>
        bool SwordFoe(RagdollPawn owner) => (!SwordLook || SwordFightSkillFx.TeamTintOn) && SwordOtherSide(owner);

        /// <summary>What <see cref="SwordOwn"/> changed, to put back.</summary>
        struct SwordOwned
        {
            public bool on, red;
            public RagdollPawn was, kitWas;
            public int anims, kids, kitKids;
        }

        /// <summary>The piece whose ultimate is being drawn right now (null: nobody's).</summary>
        RagdollPawn swordOwner;
        /// <summary>...and it is the other side's on this screen: what paints itself where it is made (the board's
        /// patches with their colours in the vertices, the pooled stage lights, the sparks and motes) paints red.</summary>
        static bool swordRedNow;

        /// <summary>A colour as the ultimate being drawn right now paints it on this screen.</summary>
        static Color SwordNow(Color c) => swordRedNow ? SkillTeamTint.Red(c) : c;

        /// <summary>Objects that paint their own side (SwordNow) and are shared or batch their colours: never handed to
        /// the tint.</summary>
        static readonly System.Collections.Generic.HashSet<Transform> swordSelfSided = new System.Collections.Generic.HashSet<Transform>();

        static void SwordSelfSided(Transform t)
        {
            if (swordSelfSided.Count > 512) swordSelfSided.RemoveWhere(x => x == null);
            swordSelfSided.Add(t);
        }

        /// <summary>From here to <see cref="SwordOwnEnd"/> everything made is <paramref name="owner"/>'s ultimate. Nests
        /// (the inner one's things are the inner owner's). Nothing in Pawn Rush.</summary>
        SwordOwned SwordOwn(RagdollPawn owner)
        {
            var s = new SwordOwned { on = SwordLook && owner != null };
            if (!s.on) return s;
            s.was = swordOwner;
            s.anims = anims.Count;
            s.kids = root.childCount;
            s.red = swordRedNow;
            swordOwner = owner;
            swordRedNow = sparks.foeRed = motes.foeRed = SwordFoe(owner);
            if (kit != null)
            {
                s.kitWas = kit.Owner;
                s.kitKids = kit.root.childCount;
                kit.Owner = owner;
            }
            return s;
        }

        void SwordOwnEnd(SwordOwned s)
        {
            if (!s.on) return;
            var owner = swordOwner;
            for (int i = Mathf.Min(s.anims, anims.Count); i < anims.Count; i++)
                if (anims[i].owner == null) anims[i].owner = owner;
            for (int i = Mathf.Min(s.kids, root.childCount); i < root.childCount; i++) SwordClaim(owner, root.GetChild(i));
            if (kit != null)
            {
                kit.ClaimFrom(Mathf.Min(s.kitKids, kit.root.childCount));
                kit.Owner = s.kitWas;
            }
            swordOwner = s.was;
            swordRedNow = sparks.foeRed = motes.foeRed = s.red;
        }

        /// <summary>One of the caster's running effects, stepped as its caster's (the anims' loop).</summary>
        bool SwordOwnedStep(Anim a, Camera cam)
        {
            var own = SwordOwn(a.owner);
            try { return a.Step(DtOf(a.tick), cam); }
            finally { SwordOwnEnd(own); }
        }

        /// <summary><paramref name="t"/> (a new object under the root, or one hung elsewhere) is
        /// <paramref name="owner"/>'s: red on the other side's screens from this frame on.</summary>
        void SwordClaim(RagdollPawn owner, Transform t)
        {
            if (owner == null || t == null || SwordShared(t) || swordSelfSided.Contains(t)) return;
            if (swordTint == null) swordTint = new SkillTeamTint { KeepRewrittenBlocks = true };
            swordTint.Add(owner, t);
        }

        void SwordClaim(RagdollPawn owner, GameObject go) { if (go != null) SwordClaim(owner, go.transform); }

        /// <summary>Never one piece's: the holders every show shares, made the first time one needs them (the sky's dome
        /// and stars, the screen's volumes, the face camera, the air and the arcs, the kit's root), the bishop's clouds
        /// (weather, as dust is dust) and the words (a TextMesh's colour is in its vertices and the font's material is
        /// everyone's - a word says its side where it is made).</summary>
        static bool SwordShared(Transform t)
        {
            string n = t.name;
            return n.StartsWith("Text ") || n.StartsWith("Ult sky") || n.StartsWith("Ult stars") || n == "Hd clouds" ||
                   n == "Design A parts" || n.StartsWith("Skill ") || n.StartsWith("Ult impact") || n.StartsWith("Ult look") ||
                   n.StartsWith("Ult grade") || n.StartsWith("Ult neon") || n == "Ult face camera";
        }

        /// <summary>A colour <paramref name="owner"/>'s ultimate paints with, red if it is the other side's.</summary>
        Color SwordSide(RagdollPawn owner, Color c) => SwordFoe(owner) ? SkillTeamTint.Red(c) : c;

        /// <summary>Plays <paramref name="piece"/>'s Sword Fight effect <paramref name="key"/> (its +Z along
        /// <paramref name="forward"/>) as <paramref name="owner"/>'s: red on this screen if it is the other side's. Null if
        /// the set has no such effect.</summary>
        GameObject SwordVfx(RagdollPawn owner, string piece, string key, Vector3 at, Vector3 forward)
        {
            var set = VfxSet.Load(piece);
            if (set == null) return null;
            var facing = Flat(forward).sqrMagnitude > 1e-6f ? Quaternion.LookRotation(Flat(forward).normalized, Vector3.up) : Quaternion.identity;
            var go = set.Play(key, at, facing, root);
            if (go != null && owner != null) SwordClaim(owner, go.transform);
            return go;
        }

        // ---------------------------------------------------------------- R1028: the common night and aura, for real

        // (사용자 12-08, over a screenshot of the king's walk: "빨간색 카펫 지워주고 공통으로 그려지는 밤화면과 오라를 실사적으로
        // 표현해서 궁극기 다운 압도하는 모습을 보여줘".) Every piece's ultimate in Sword Fight shares these: the teal take-off
        // square, aurora, curtain, cage, comet trail and giant teal piece are not drawn (PawnRushSkillFx.Ult.cs, UltFlow.cs);
        // the world goes darker and colder than Pawn Rush's night with no neon curve (SwordNight, UltWorldDim), the key light
        // over the caster is a round warm shaft and its rim a flickering firelight (PawnRushSkillFx.Stage.cs), and the caster
        // gives off a real aura while it plays (SwordAura): embers rising off the body, dust lifted off the floor round it and
        // a pressure wave rolling out from its feet every second or so. The key itself is a blast at its feet
        // (SwordCastBlast). Embers and sparks in the caster's warm gold, the other side's red on this screen.

        /// <summary>The key light over the caster (a warm shaft from above) and its rim (firelight).</summary>
        static readonly Color SwordKeyLight = new Color(1f, 0.86f, 0.64f);
        static readonly Color SwordRimLight = new Color(1f, 0.58f, 0.2f);
        /// <summary>An ember cooled to a deep orange, and the floor's dust.</summary>
        static readonly Color SwordEmber = new Color(1f, 0.45f, 0.1f);
        static readonly Color SwordDust = new Color(0.36f, 0.33f, 0.3f);

        /// <summary>The key: dust thrown out along the floor in two rings, sparks and embers up, a flash of warm light and a
        /// thud through the camera.</summary>
        void SwordCastBlast(UltShow u, Vector3 feet)
        {
            Vector3 floor = Ground(feet);
            Color hot = SwordSide(u.by, SwordKingPale), deep = SwordSide(u.by, SwordEmber);
            DustRing(floor, 26, 0.6f, 11f, SwordDust, 0.9f, 1.3f);
            DustRing(floor, 14, 0.3f, 4.5f, SwordDust * 0.8f, 1.3f, 1.9f);
            SparkBurst(floor + Vector3.up * 0.2f, 36, hot, Vector3.up, 70f, 4f, 13f, 0.9f, 0.05f);
            MoteBurst(floor + Vector3.up * 0.6f, 26, deep, 1.2f, 1.8f, 1.4f, 1.6f, 0.07f);
            Flare(floor + Vector3.up * 1.4f, SwordKeyLight, 7f, 14f, 0.55f);
            var me = Viewer;
            float d = me != null ? Vector3.Distance(me.Hips.position, floor) : 20f;
            Shake(me != null && me == u.by ? 0.2f : 0.16f * Mathf.Clamp01(1f - d / 30f), 0.45f);
        }

        /// <summary>The aura while the show plays (show time), fading in 0.8 s after: embers rising off the body, dust
        /// lifted off the floor round the feet, a pressure wave from the feet every 1.1 s (a light shake for those close).
        /// All of it grows with a giant (the king's walk).</summary>
        void SwordAura(UltShow u)
        {
            var by = u.by;
            if (by == null) return;
            float embers = 0f, dust = 0f, pulse = 0.5f, fadeAt = -1f;
            anims.Add(new Ongoing((age, dt) =>
            {
                if (u.gone || by == null || !ults.Contains(u)) return false;
                float k = 1f;
                if (!u.Playing)
                {
                    if (fadeAt < 0f) fadeAt = age;
                    k = 1f - (age - fadeAt) / 0.8f;
                    if (k <= 0f) return false;
                }
                if (CkStill(u) || CkAway(u)) return true;   // (the queen's held breath, and while she is not there: R1030)
                float g = Mathf.Max(1f, GiantScaleOf(by));
                // (2027-01-01: each piece's own light, once its board breaks - PawnRushSkillFx.UltBreak.cs.)
                Color hot = Breaks(u) ? BreakSpark(u) : SwordSide(by, SwordKingPale), deep = Breaks(u) ? BreakSpark(u, true) : SwordSide(by, SwordEmber);
                Vector3 feet = FloorUnder(by);
                // Embers: 38 a second off the body, rising 1-2.6 m/s and wandering, white-hot to a deep orange.
                embers += dt * 38f * k;
                while (embers >= 1f)
                {
                    embers -= 1f;
                    Vector3 at = by.bodies[(int)AuraParts[Random.Range(0, AuraParts.Length)]].position + Random.insideUnitSphere * 0.25f * g;
                    var vel = new Vector3(Random.Range(-0.3f, 0.3f), Random.Range(1f, 2.6f), Random.Range(-0.3f, 0.3f)) * g;
                    motes.Emit(at, vel, Random.Range(0.035f, 0.075f) * g, Random.Range(0.8f, 1.6f), Tint(Random.value < 0.35f ? hot : deep, Random.value * 0.3f));
                }
                // Dust: 9 a second lifted off the floor 0.5-1.6 m round the feet, drifting out and up.
                dust += dt * 9f * k;
                while (dust >= 1f)
                {
                    dust -= 1f;
                    float a = Random.value * Mathf.PI * 2f, r = Random.Range(0.5f, 1.6f) * g;
                    var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    smoke.Emit(feet + dir * r + Vector3.up * 0.1f, dir * Random.Range(0.3f, 0.9f) + Vector3.up * Random.Range(0.3f, 0.8f),
                        Random.Range(0.45f, 0.8f) * g, Random.Range(1f, 1.8f), (Color32)SwordDust, Random.Range(-40f, 40f));
                }
                // The pressure wave.
                pulse -= dt;
                if (pulse <= 0f && u.Playing && !Breaks(u))   // (R1028 2027-01-01: no rings under the king - dust only where he steps)
                {
                    pulse = 1.1f;
                    DustRing(feet, 16, 0.5f * g, 5f * g, SwordDust, 0.7f * g, 0.9f);
                    MoteBurst(feet + Vector3.up * 0.3f, 8, deep, 0.8f * g, 1.2f, 1.6f, 0.9f, 0.06f);
                    var me = Viewer;
                    if (me != null && me != by)
                    {
                        float d = Vector3.Distance(me.Hips.position, feet);
                        if (d < 10f * g) Shake(0.05f * (1f - d / (10f * g)), 0.25f);
                    }
                }
                return true;
            }) { tick = UltTick.Show });
        }

        // ---------------------------------------------------------------- R1028: the common sound of the night and the aura

        // (사용자 12-08: "밤 화면 오라 사운드 분위기는 공통으로 가져가고", after four rounds of separate sounds "그냥 ost로
        // 뽑아줘", then "지금 있는 소리를 일레븐 랩스에 넣어서 연결해봐 … 좀 멋있게", picking "1".) Every piece's ultimate in
        // Sword Fight plays one cue on every screen, stitched in ElevenLabs from its takes on the show's timeline
        // (ArtSource/SwordFight/UltCommonSfx, prompts.md round 5; process_ost.py cuts it in two): its rise at the key - the
        // cast blast, the night's four drops each a step higher on NightDropAt, the aura bed swelling with a pressure pulse
        // every 1.1 s as SwordAura's - and its lift (the final hit and the night lifting) when the night starts to go. The
        // rise fades out then, or ends by itself at 5.9 s under a longer ultimate. One rise at a time: a newer ultimate's
        // fades the older one's. Full on the caster's screen, lower for its allies' and lower still for the other side's,
        // quieter further off (UltHeard). The pieces' own ultimate sounds play over it.
        //
        // (사용자 12-08, hearing the arena: "지금 ai 처럼 들리는 사운드는 뭐야? 코드로 된건가" → "응, 전부 꺼줘".) Pawn Rush's
        // ultimate sounds made in code are not played in Sword Fight: every UltPlay but the recorded clips (SwordKeepsSound),
        // the board, clock and verdict clips and the beds (UltClip, UltBed: PawnRushSkillFx.Sounds.cs), the crackle under a
        // show (UltScreenStart) and the rook's rumble (RookRoll.cs). The king's fanfare, the chimes, the grades' chords, the
        // queen's whistle and the rook's clacks go with them until each piece has its own ElevenLabs sounds.

        /// <summary>Whether Sword Fight plays <paramref name="clip"/> through UltPlay: the common cue and the recorded
        /// clips only (the knight's leap, stomp and landing, the rook's wall), none made in code.</summary>
        bool SwordKeepsSound(AudioClip clip) =>
            clip == swordCueRise || clip == swordCueLift || clip == swordBoardUnfold || clip == swordBoardMark || clip == swordBoardLift || clip == swordBoardSettle ||
            clip == swordCapture || clip == swordCheck || clip == swordStamp || (clip != null && System.Array.IndexOf(swordJudge, clip) >= 0) ||
            clip == clipLeap || clip == clipStomp || clip == clipLand || clip == clipWall || KwSndKeeps(clip) || QdSndKeeps(clip) || HdSndKeeps(clip) || AuroraKeepsSound(clip) || RrSndKeeps(clip) || NkSndKeeps(clip) || CkSndKeeps(clip);   // (R1030 ③ the queen's, R1033 ③ the bishop's, R1029 ③ the rook's, R1038 ③ the knight's)

        /// <summary>For PawnRushSkillSfx: a hand-feel hit or miss (SkillFeel) that comes from one of Sword Fight's piece
        /// ultimates - its own ElevenLabs sound plays at that moment, so Pawn Rush's knock (FeelHit, standing in as QueenHit)
        /// and its miss swish do not. R1033 ③ did it for the bishop's blow; (사용자 12-09 "소리 교체 해주고") the king's
        /// wave (KingUltWave), the queen's landing (QueenUltImpact), the rook's hits (RookUltHit) and the knight's stomps,
        /// landings and empty landings (KnightUltStomp, Land, Fork, Miss) as well. The key's press sound stays.</summary>
        public bool SwordUltFeelOf(SkillFxEvent e)
        {
            if (!SwordLook || e.by == null) return false;
            var u = ShowOf(e.by);
            return KwSword(u) || QdSword(u) || RrSword(u) || NmSword(u) || HdSword(u) || CkSword(u);
        }

        const string SwordCueFolder = "SwordFightUltSfx/";
        /// <summary>How long the rise takes to fade when the night lifts or a newer ultimate starts (s, real time).</summary>
        const float SwordCueFade = 0.3f;
        /// <summary>The share of the cue heard on an ally's screen and on the other side's (times UltHeard).</summary>
        const float SwordCueAlly = 0.85f, SwordCueFoe = 0.7f;
        AudioClip swordCueRise, swordCueLift, swordBoardUnfold, swordBoardMark, swordBoardLift, swordBoardSettle;
        AudioClip swordCapture, swordCheck, swordStamp;
        /// <summary>The judgement's sounds by grade: !!, !, the plain one, and ?! / ?? (?? a step lower).</summary>
        readonly AudioClip[] swordJudge = new AudioClip[4];
        bool swordCueLoaded;
        AudioSource swordCueSrc;

        void SwordCueLoad()
        {
            if (swordCueLoaded) return;
            swordCueLoaded = true;
            swordCueRise = Resources.Load<AudioClip>(SwordCueFolder + "UltCommonRise");
            swordCueLift = Resources.Load<AudioClip>(SwordCueFolder + "UltCommonLift");
            swordBoardUnfold = Resources.Load<AudioClip>(SwordCueFolder + "UltBoardUnfold");
            swordBoardMark = Resources.Load<AudioClip>(SwordCueFolder + "UltBoardMark");
            swordBoardLift = Resources.Load<AudioClip>(SwordCueFolder + "UltBoardLift");
            swordBoardSettle = Resources.Load<AudioClip>(SwordCueFolder + "UltBoardSettle");
            swordJudge[0] = Resources.Load<AudioClip>(SwordCueFolder + "UltJudgeBrilliant");
            swordJudge[1] = Resources.Load<AudioClip>(SwordCueFolder + "UltJudgeGreat");
            swordJudge[2] = Resources.Load<AudioClip>(SwordCueFolder + "UltJudgePlain");
            swordJudge[3] = Resources.Load<AudioClip>(SwordCueFolder + "UltJudgeBad");
            swordCapture = Resources.Load<AudioClip>(SwordCueFolder + "UltCapture");
            swordCheck = Resources.Load<AudioClip>(SwordCueFolder + "UltCheck");
            swordStamp = Resources.Load<AudioClip>(SwordCueFolder + "UltKeyStamp");
        }

        float SwordCueLevel(UltShow u)
        {
            var me = Viewer;
            if (me == null || me == u.by) return 1f;
            return (Teams.AreEnemies(me.Team, u.by.Team) ? SwordCueFoe : SwordCueAlly) * UltHeard(u.castAt);
        }

        /// <summary>The cue for <paramref name="u"/>: the rise now, the lift when its night starts to go.</summary>
        void SwordUltCue(UltShow u)
        {
            if (u.by == null) return;
            SwordCueLoad();
            if (swordCueRise == null) return;
            UltAudioBuild();
            float level = SwordCueLevel(u);
            SwordCueFadeOut(swordCueSrc);
            var src = root.gameObject.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.spatialBlend = 0f;
            src.clip = swordCueRise;
            src.volume = Mathf.Clamp01(level * ChessFight.Game.GameSettings.Effects);
            src.Play();
            UltSoundPlayed?.Invoke(swordCueRise, src.volume, 1f, 0f);
            swordCueSrc = src;
            float settled = NightDropAt[NightDropAt.Length - 1] + NightDropSnap;
            anims.Add(new Ongoing((age, dt) =>
            {
                // The night has started to go (UltEnvelope past its last drop and falling) or the show is over.
                bool going = u.gone || !ults.Contains(u) || (RealClock - u.t0Real > settled && UltEnvelope(u) < 0.97f);
                if (!going) return true;
                SwordCueFadeOut(src);
                if (swordCueSrc == src) swordCueSrc = null;
                UltPlay(swordCueLift, level);
                return false;
            }) { tick = UltTick.Real });
        }

        /// <summary>Fades <paramref name="src"/> (a rise) out over <see cref="SwordCueFade"/> and removes it.</summary>
        void SwordCueFadeOut(AudioSource src)
        {
            if (src == null) return;
            if (!src.isPlaying) { Destroy(src); return; }
            float from = src.volume;
            anims.Add(new Ongoing((age, dt) =>
            {
                if (src == null) return false;
                src.volume = from * (1f - age / SwordCueFade);
                if (age < SwordCueFade) return true;
                Destroy(src);
                return false;
            }) { tick = UltTick.Real });
        }

        // (사용자 12-08: "공통으로 칸이 칠해지는 사운드도 만들어줘 일레븐 랩스에서" → "둘다 시안 2".) The board opening round the
        // caster's square (BoardUnfold, Brilliant.cs) has its own ElevenLabs sounds in Sword Fight (prompts.md round 6,
        // process_board.py): the unfold once at the key, at the cue's level, and a mark each time an enemy's square turns red,
        // at the code-made tick's level and its rising pitch (that tick is off there since ⑦).

        /// <summary>The board's unfold sound for <paramref name="u"/> (Sword Fight only).</summary>
        void SwordBoardUnfold(UltShow u)
        {
            if (!SwordLook || u.by == null) return;
            SwordCueLoad();
            UltAudioBuild();
            if (swordBoardUnfold != null) UltPlay(swordBoardUnfold, SwordCueLevel(u));
        }

        /// <summary>The mark of an enemy's square turning red (Sword Fight only).</summary>
        void SwordBoardMark(float level, float pitch)
        {
            if (!SwordLook) return;
            SwordCueLoad();
            UltAudioBuild();
            if (swordBoardMark != null) UltPlay(swordBoardMark, level, 0f, pitch);
        }

        // (사용자 12-08: "궁극기가 끝 날 때 판이 떠서 제자리로 오는 사운드도 공용으로 해서 시안 만들어줘" → "판이 떠오르는 건 2차
        // 자석처럼 착 붙은의 시안 1 사운드로 판이 제자리로 돌아옴은 2차 판 전체가 한 번에 쿵 내려 않음의 시안 2".) The floor's
        // tiles that rise at a !! or ! (UltShatter, PrevizLook.cs) have their own ElevenLabs sounds in Sword Fight (prompts.md
        // round 7b, process_board.py): the lift as they break loose, and the settle once, its thud (at SwordSettleHit into the
        // clip) where the tiles, on average, are most of the way home - on the show clock as the tiles are, so a slowed
        // judgement keeps them together. Quieter further off (UltHeard).

        /// <summary>How far into the tiles' 0.9 s way home the settle's thud lands (s, show clock).</summary>
        const float SwordSettleLand = 0.6f;
        /// <summary>Where the thud is in UltBoardSettle.wav (s; process_board.py prints it).</summary>
        const float SwordSettleHit = 0.2f;

        /// <summary>The floating tiles' sounds round <paramref name="at"/>: the lift now, the settle when they come back
        /// (<paramref name="backAt"/>: when they start down, on average; s on the show clock). Sword Fight only.</summary>
        void SwordBoardShatterSound(Vector3 at, float backAt)
        {
            if (!SwordLook) return;
            SwordCueLoad();
            UltAudioBuild();
            float level = UltHeard(at);
            if (swordBoardLift != null) UltPlay(swordBoardLift, level);
            if (swordBoardSettle == null) return;
            float playAt = Mathf.Max(0f, backAt + SwordSettleLand - SwordSettleHit);
            anims.Add(new Ongoing((age, dt) =>
            {
                if (age < playAt) return true;
                UltPlay(swordBoardSettle, level);
                return false;
            }) { tick = UltTick.Show });
        }

        // (사용자 12-08: "공통 사운드 더 필요한 곳 있어?" → the three gaps ⑦ left → "1 2 3 넣어줘".) The moments every
        // piece's ultimate shares that went quiet with Pawn Rush's code-made sounds get ElevenLabs ones in Sword Fight
        // (prompts.md round 8, process_board.py), at the levels those had: the judgement's grade (UltBrilliantJudge), each
        // enemy captured, a step higher each time, and the check when it is a king (UltBrilliantStrike), and the !! stamped
        // 0.7 s after the key (UltKeyStamp: full on the caster's screen, half on an ally's, none on the other side's).

        /// <summary>The judgement's sound for <paramref name="grade"/> (RagdollPawn.Grade*), times <paramref name="level"/>.
        /// Sword Fight only.</summary>
        void SwordJudgeSound(int grade, float level)
        {
            if (!SwordLook) return;
            SwordCueLoad();
            UltAudioBuild();
            int g = Mathf.Clamp(grade, 0, 4);
            var clip = swordJudge[Mathf.Min(g, 3)];
            float share = g == 0 ? 0.9f : g == 1 ? 0.85f : g == 2 ? 0.8f : g == 3 ? 0.6f : 0.8f;
            if (clip != null) UltPlay(clip, share * level, 0f, g == 4 ? 0.85f : 1f);
        }

        /// <summary>An enemy captured, the <paramref name="struck"/>-th of the show (each a step higher), with the check
        /// when <paramref name="king"/>. Sword Fight only.</summary>
        void SwordCaptureSound(int struck, bool king, float level)
        {
            if (!SwordLook) return;
            SwordCueLoad();
            UltAudioBuild();
            if (swordCapture != null) UltPlay(swordCapture, 0.75f * level, 0f, 1f + 0.08f * Mathf.Clamp(struck - 1, 0, 6));
            if (king && swordCheck != null) UltPlay(swordCheck, 0.8f * level, 0.05f);
        }

        /// <summary>The !! stamped on the move: full on the caster's screen, half on an ally's. Sword Fight only.</summary>
        void SwordStampSound(UltShow u)
        {
            if (!SwordLook || u.by == null) return;
            var me = Viewer;
            float level = me != null && me == u.by ? 0.85f : me != null && !Teams.AreEnemies(me.Team, u.by.Team) ? 0.5f : 0f;
            if (level <= 0f) return;
            SwordCueLoad();
            UltAudioBuild();
            if (swordStamp != null) UltPlay(swordStamp, level);
        }

        /// <summary>R1028 (사용자 12-08: "궁극기를 쓸 때 공통으로 단계적으로 어두워지게 파파파팍 해줘 지금은 뭔가 한번에 팍
        /// 느낌이야"): the night's drops, as banks of lights going out one after another - when (s, real time, from the key)
        /// and how dark after each (of the full night). The last drop is the biggest, the 팍.</summary>
        // (사용자 "좀 더 늦게": 0 / 0.15 / 0.3 / 0.5 s at first, now 0.27 s apart with a longer wait before the last.)
        static readonly float[] NightDropAt = { 0f, 0.27f, 0.54f, 0.9f };
        static readonly float[] NightDropTo = { 0.25f, 0.45f, 0.65f, 1f };
        /// <summary>How long one drop takes (s): a snap, not a fade.</summary>
        const float NightDropSnap = 0.04f;

        /// <summary>How far the night has fallen <paramref name="since"/> s after the key (0..1, UltEnvelope's on): flat
        /// between the drops, each one snapped in <see cref="NightDropSnap"/> s. The same on every screen.</summary>
        static float SwordNightSteps(float since)
        {
            float k = 0f;
            for (int i = 0; i < NightDropAt.Length; i++)
            {
                if (since < NightDropAt[i]) break;
                float from = i > 0 ? NightDropTo[i - 1] : 0f;
                k = Mathf.Lerp(from, NightDropTo[i], Mathf.Clamp01((since - NightDropAt[i]) / NightDropSnap));
            }
            return k;
        }

#if CF_URP
        /// <summary>The grade of Sword Fight's night (UltScreenStep): darker and harder than Pawn Rush's, a cold cast, colour
        /// drained by a third (no neon curve: the warm lights keep their warmth by being bright), a deep vignette.</summary>
        void SwordNight(float kv, bool caster)
        {
            neonVolume.weight = 0f;
            ultAdjust.postExposure.value = baseExposure - 0.3f * kv;
            ultAdjust.contrast.value = Mathf.Clamp(baseContrast + 24f * kv, -100f, 100f);
            ultAdjust.colorFilter.value = baseColorFilter * Color.Lerp(Color.white, new Color(0.88f, 0.93f, 1f), kv);
            ultAdjust.saturation.value = Mathf.Clamp(baseSaturation - 35f * kv, -100f, 100f);
            ultVignette.intensity.value = Mathf.Clamp01(Mathf.Max(baseVignette, (caster ? 0.42f : 0.32f) * kv) + 0.30f * redKick);
            ultVignette.smoothness.value = Mathf.Lerp(baseVignetteSmooth, 0.45f, kv);
            ultVignette.color.value = Color.Lerp(baseVignetteColor, new Color(0.7f, 0f, 0.03f), Mathf.Clamp01(redKick * 1.5f));
            ultAberration.intensity.value = baseAberration;
        }
#endif

        // ---------------------------------------------------------------- the key light as a shaft from the sky

        // R1028 ② 다듬기 4 (사용자 12-08: "지금은 원형 빛 처럼 보이는데 이거 훨씬 멋있게 표현해줘"): the key spot (L1, Stage.cs) in
        // Sword Fight is no longer a plain round pool. Its cookie breaks it into god rays, as sunlight through torn cloud: an
        // even core where the piece stands, rays of uneven strength towards a ragged rim, turning slowly. A shaft of light
        // stands in the air along it, 16 m tall and fading into the dark above, its edges soft (a volume, not a tube), with
        // slow streaks, a thin bright core, a slow cloud breath and dust motes hanging in it.

        /// <summary>The shaft's height and its two cones' radii at the floor (×giant scale), the top's share of the bottom.</summary>
        const float ShaftHeight = 16f, ShaftOuter = 1.85f, ShaftCore = 0.8f, ShaftTop = 0.55f;
        Texture2D swordShaftCookie, swordShaftTex;
        Mesh swordShaftMesh;
        Material swordShaftMat, swordShaftCoreMat;

        sealed class SwordShaft
        {
            public Transform outer, core;
            public MeshRenderer outerMr, coreMr;
            public readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
            public Vector3 at;
            public bool placed;
            public float motes;
        }

        /// <summary>The key spot's turn about its own axis (°) now: the rays wheel slowly, 5° a second.</summary>
        float SwordShaftSpin => RealClock * 5f;

        /// <summary>The god-ray cookie (128², the same in every channel like StgSquareCookie): full in the middle (r &lt; 0.25),
        /// broken into rays of uneven strength towards a rim that is itself ragged (0.72-0.9), dark beyond.</summary>
        Texture2D SwordShaftCookie()
        {
            if (swordShaftCookie != null) return swordShaftCookie;
            const int n = 128;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, true, true)
            {
                name = "Sword key cookie", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave,
            };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy), a = (Mathf.Atan2(dy, dx) / (Mathf.PI * 2f) + 1f) % 1f;
                    // Rays: angular noise (tileable round the circle), drifting a little with the radius so they break up.
                    float rays = Fbm(a, r * 0.35f, 12, 3);
                    rays = Mathf.Pow(Mathf.Clamp01((rays - 0.25f) / 0.6f), 1.6f);
                    float edge = 0.81f + 0.09f * (Fbm(a, 0.5f, 6, 2) * 2f - 1f);
                    float fall = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(edge - 0.3f, edge, r));
                    float core = 0.6f + 0.4f * Mathf.Exp(-r * r * 7f);
                    float broken = Mathf.Lerp(1f, Mathf.Lerp(0.18f, 1f, rays), Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.15f, 0.6f, r)));
                    byte b = (byte)(255f * Mathf.Clamp01(fall * core * broken));
                    px[y * n + x] = new Color32(b, b, b, b);
                }
            t.SetPixels32(px);
            t.Apply(true, true);
            return swordShaftCookie = t;
        }

        void SwordShaftBuild()
        {
            if (swordShaftMesh != null) return;
            // Round (u) slow streaks, tileable; up (v) gone by the top, a soft foot where it meets the floor.
            swordShaftTex = Tex(64, 64, TextureWrapMode.Clamp, (u, v) =>
            {
                float streak = Mathf.Pow(Fbm(u, v * 0.15f, 10, 3), 1.4f);
                float along = Mathf.Pow(1f - v, 1.5f) * Mathf.SmoothStep(0f, 1f, v / 0.05f);
                return White(along * Mathf.Lerp(0.3f, 1.25f, streak));
            });
            swordShaftMesh = SwordCone(40, ShaftTop);
            // Soft edges (-rim): bright where it faces the eye, nothing where it grazes; dust flowing slowly down it.
            swordShaftMat = Glow(swordShaftTex, noise: 0.4f, noiseST: new Vector4(3f, 0.6f, 0.01f, 0.05f), rim: -1f, rimPower: 1.5f, soft: 0.8f);
            swordShaftCoreMat = Glow(swordShaftTex, noise: 0.25f, noiseST: new Vector4(2f, 0.4f, -0.02f, 0.08f), rim: -1f, rimPower: 3f, soft: 0.4f);
        }

        /// <summary>An open cone round the y axis: radius 1 at y 0, <paramref name="top"/> at y 1 (uv: round, up).</summary>
        static Mesh SwordCone(int segments, float top)
        {
            var v = new Vector3[(segments + 1) * 2];
            var nrm = new Vector3[v.Length];
            var uv = new Vector2[v.Length];
            var tri = new int[segments * 6];
            float slope = 1f - top;
            for (int i = 0; i <= segments; i++)
            {
                float a = i * Mathf.PI * 2f / segments;
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                v[i * 2] = dir;
                v[i * 2 + 1] = dir * top + Vector3.up;
                nrm[i * 2] = nrm[i * 2 + 1] = (dir + Vector3.up * slope).normalized;
                uv[i * 2] = new Vector2((float)i / segments, 0f);
                uv[i * 2 + 1] = new Vector2((float)i / segments, 1f);
                if (i < segments)
                {
                    int b = i * 2, k = i * 6;
                    tri[k] = b; tri[k + 1] = b + 1; tri[k + 2] = b + 2;
                    tri[k + 3] = b + 1; tri[k + 4] = b + 3; tri[k + 5] = b + 2;
                }
            }
            var m = new Mesh { hideFlags = HideFlags.HideAndDontSave, vertices = v, normals = nrm, uv = uv, triangles = tri };
            var c = new Color[v.Length];
            for (int i = 0; i < c.Length; i++) c[i] = Color.white;
            m.colors = c;
            m.RecalculateBounds();
            return m;
        }

        Transform SwordShaftPart(string name, Material material, out MeshRenderer mr)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = swordShaftMesh;
            mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = material;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return go.transform;
        }

        /// <summary>The shaft each frame from the key spot (StgKeyAnim): standing on <paramref name="floor"/> under the piece,
        /// following it softly, as bright as the key (<paramref name="level"/> 1 = the key's settled 40), breathing as cloud
        /// passes; dust motes hanging in its lower 4 m.</summary>
        void SwordShaftStep(ref SwordShaft s, RagdollPawn by, Vector3 floor, float level, float giant, float dt)
        {
            SwordShaftBuild();
            if (s == null)
            {
                s = new SwordShaft();
                s.outer = SwordShaftPart("Sword key shaft", swordShaftMat, out s.outerMr);
                s.core = SwordShaftPart("Sword key shaft core", swordShaftCoreMat, out s.coreMr);
            }
            float g = Mathf.Max(1f, giant);
            s.at = s.placed ? Vector3.Lerp(s.at, floor, 1f - Mathf.Exp(-10f * Mathf.Max(0f, dt))) : floor;
            s.placed = true;
            float t = RealClock;
            float breath = 1f + 0.12f * Mathf.Sin(t * 1.3f) + 0.07f * Mathf.Sin(t * 2.9f + 1f);
            float k = Mathf.Max(0f, level) * breath;
            var turn = Quaternion.Euler(0f, t * 7f, 0f);
            s.outer.SetPositionAndRotation(s.at, turn);
            s.outer.localScale = new Vector3(ShaftOuter * g, ShaftHeight * g, ShaftOuter * g);
            s.core.SetPositionAndRotation(s.at, Quaternion.Inverse(turn));
            s.core.localScale = new Vector3(ShaftCore * g, ShaftHeight * g, ShaftCore * g);
            bool on = k > 0.002f;
            s.outerMr.enabled = s.coreMr.enabled = on;
            if (!on) return;
            s.block.SetColor("_Color", SwordKeyLight * (0.2f * k));
            s.outerMr.SetPropertyBlock(s.block);
            s.block.SetColor("_Color", SwordKingPale * (0.32f * k));
            s.coreMr.SetPropertyBlock(s.block);
            // Dust in the light: 26 a second, slow, catching the light (white-gold), within the shaft's lower 4 m.
            s.motes += dt * 26f * Mathf.Clamp01(level) * g;
            while (s.motes >= 1f)
            {
                s.motes -= 1f;
                float a = Random.value * Mathf.PI * 2f, r = Mathf.Sqrt(Random.value) * ShaftOuter * 0.85f * g;
                var at = s.at + new Vector3(Mathf.Cos(a) * r, Random.Range(0.2f, 4f) * g, Mathf.Sin(a) * r);
                var vel = new Vector3(Random.Range(-0.06f, 0.06f), Random.Range(-0.12f, 0.08f), Random.Range(-0.06f, 0.06f));
                motes.Emit(at, vel, Random.Range(0.018f, 0.04f) * g, Random.Range(1.6f, 2.8f), Tint(SwordKingPale, 0.3f + Random.value * 0.4f));
            }
        }

        void SwordShaftFree(ref SwordShaft s)
        {
            if (s == null) return;
            if (s.outer != null) Destroy(s.outer.gameObject);
            if (s.core != null) Destroy(s.core.gameObject);
            s = null;
        }

        /// <summary>The shaft's textures and mesh (its materials go with the others, DestroyParts).</summary>
        void DestroySwordLook()
        {
            if (swordShaftCookie != null) Destroy(swordShaftCookie);
            if (swordShaftTex != null) Destroy(swordShaftTex);
            if (swordShaftMesh != null) Destroy(swordShaftMesh);
            swordShaftCookie = swordShaftTex = null;
            swordShaftMesh = null;
            DestroySwordAurora();   // (PawnRushSkillFx.SwordAurora.cs)
            DestroySwordPillars();   // R1028 ⑮ (PawnRushSkillFx.SwordPillars.cs)
            DestroyUltBreak();       // R1028: the broken board (PawnRushSkillFx.UltBreak.cs)
            DestroyNightmareLook();   // R1038: the knight's hoof brand and cracks (PawnRushSkillFx.NightmareLook.cs)
        }

        // ---------------------------------------------------------------- the protected under the night

        // R1028 ② 다듬기 8 (사용자 12-08: "공통 작업 밤화면 오로라 될 때 상대가 무적 상태 이면 궁극기 쓸 때도 보여야 해
        // 헷갈려"): every ultimate's night drowned the pale blue bubble of a piece under its respawn protection, and the
        // caster's red outlines put it among the ones to hit. Sword Fight tells which pieces are protected
        // (ShieldedOverride); they get no red outline (UltOutlines), and the board lights their bubble up with the night
        // (UltNight, SwordFightMatch.Board's Bubble).

        /// <summary>Sword Fight: whether a piece is under its respawn protection now (null elsewhere).</summary>
        public System.Func<RagdollPawn, bool> ShieldedOverride { get; set; }

        /// <summary>How far an ultimate's night has fallen on this screen now (0..1, the world's darkening).</summary>
        public float UltNight { get; private set; }

        bool SwordShielded(RagdollPawn p) => ShieldedOverride != null && p != null && ShieldedOverride(p);

        /// <summary>After everything has stepped this frame: the other side's prefabs turned red.</summary>
        void SwordLookStep()
        {
            if (swordTint != null && swordTint.Count > 0) swordTint.Apply(SwordFoe);
            SwordAuroraStep();   // R1028: the northern lights over the night, and their sound (PawnRushSkillFx.SwordAurora.cs)
        }

        // ---------------------------------------------------------------- R1039: the match draws the HUD

        /// <summary>R1039 (사용자 12-09: "소드파이트 궁극기 UI 배치랑 디자인을 소드 파이트에서 쓰는 UI로 교체" → the canvas's
        /// A안): on, none of Pawn Rush's ultimate HUD is drawn here - the banner and its face window, the neon call and the
        /// top band, the eval bar and the move card, the chess clock and its line, the hint strip, the riding and the
        /// impact "!!" (PawnRushSkillFx.UltScreen.cs OnGUI) - and Sword Fight's match draws its own glass from
        /// <see cref="SwordUltReadout"/> (SwordFightMatch.ReworkHud.cs). The match sets it (SwordFightMatch.Rush.cs), and
        /// the skill test bed while it shows the match's HUD (SwordFightSkillBed.matchHud). One part stays, redrawn:
        /// the caster's neon call (<see cref="SwordCallGui"/>), in English, and the !! / grade badges in the HUD's gold
        /// (<see cref="SwordBadgesGui"/>), so the symbols' sounds have their symbols.</summary>
        public bool SwordHud { get; set; }

        // R1039 이어서 (사용자 12-09: "궁극기를 쓸 때 전에 있던 nightmare 처럼 멋있게 표시 되던거 있던데 그렇게 해줘 룩앤룩이면
        // 영어로 킹워크 영어로 이런식으로 멋있게"): Pawn Rush's call - typed glyph by glyph in 80 px neon with its swell, heart
        // and taps (HudCallSounds, unchanged) - comes back on the caster's screen with the ultimate's English name, in the
        // Sword Fight HUD's gold, where the match's band stamp stands (its place on the other screens, the English name its
        // title there), the Korean name under it; no move card to shrink into, it swells a little and fades.

        /// <summary>The ultimate's English name: the caster's neon call and the band stamp's title in Sword Fight.</summary>
        public static string SwordCallName(int skill) => skill switch
        {
            PawnRushSkillIds.Nightmare => "KNIGHTMARE",
            PawnRushSkillIds.RookRoll => "ROOK'N'ROLL",
            PawnRushSkillIds.KingWalk => "KING WALK",
            PawnRushSkillIds.QueenDescent => "QUEEN'S DESCENT",
            PawnRushSkillIds.HolyDescent => "HOLY SWORD",
            PawnRushSkillIds.CheckmateCut => "CHECKMATE CUT",
            _ => null,
        };

        static readonly Color SwordCallGold = new Color(233 / 255f, 196 / 255f, 106 / 255f);   // the HUD's gold (#e9c46a)
        const float SwordCallY = 0.41f * 720f;   // the band stamp's middle (SwordFightMatch.BandStamp: 0.41 of the height)

        // R1039 이어서 (사용자 12-09: "기호랑 기호 사운드는 어디 갔어" → "응, 다시 넣어줘"): the symbols come back with the
        // sounds R1028 gave them (SwordStampSound, SwordJudgeSound) - the !! stamped at 0.70 s (the impact frame's big one,
        // and the caster's beside the English call), the hollow !! riding over the caster's head on the other screens, and
        // the judgement's grade (!! ! ★ ?! ??) at the to-square's corner - Pawn Rush's own badges and motion, the !! and the
        // hollow ring in the HUD's gold (DrawBadge), the other grades their chess colours. The caster's !! has no move card
        // to go into: it fades with the call, and the grade appears where it lands without the flight.

        /// <summary>Whether the badge is drawn in the Sword Fight HUD's gold: the !! and every hollow ring.</summary>
        bool SwordBadgeGold(string glyph, bool hollow) => SwordHud && (hollow || glyph == "!!");

        static readonly Color SwordBadgeInk = new Color(26 / 255f, 18 / 255f, 12 / 255f);   // the HUD's dark (#1a120c)

        /// <summary>The badges (OnGUI, pixels): the caster's !! beside its call, the riding !!, the judgement's grade.</summary>
        void SwordBadgesGui(float vw)
        {
            var me = Viewer;
            var cam = ViewCamera;
            float now = RealClock;
            for (int i = 0; i < ults.Count; i++)
            {
                var u = ults[i];
                if (u.gone || !(u.hud is HudShow h)) continue;
                bool caster = me != null && me == u.by;
                if (h.judgeAt >= 0f)
                {
                    HudJudgeBadge(u, h, caster, vw, now, cam);
                    continue;
                }
                float t = now - u.t0Real;
                h.lastOn = false;
                if (h.cut || t < 0.70f) continue;
                if (caster)
                {
                    // Stamped at the call's right end, settling from 150 px to 0.13·H as Pawn Rush's, gone with the call.
                    if (t >= 1.8f || h.call.Length == 0) continue;
                    if (h.callW < 0f) h.callW = HudWidth(hudCall, h.call);
                    float settle = Smooth01((t - 0.733f) / 0.25f);
                    float size = Mathf.Lerp(150f, 0.13f * 720f, settle);
                    var c = new Vector2(vw * 0.5f + h.callW * 0.5f + 6f + 0.5f * size, SwordCallY);
                    c.x = Mathf.Min(c.x, vw - 0.5f * size);
                    HudBadgeAt(c, size, GradeColors[0], "!!", false, 1f - Smooth01((t - 1.5f) / 0.3f));
                    continue;
                }
                if (!h.rideOn || cam == null || !HudProject(cam, h.ride, out var p, out float ppm)) continue;
                float sz = Mathf.Clamp(2.2f * ppm, 22f, 64f), pop = Pop(t - 0.70f, 0.12f);
                p += new Vector2(0.5f * sz + 0.15f * ppm, -(0.5f * sz + 0.1f * ppm));
                HudKeepOut(ref p, sz, false, vw);
                HudBadgeAt(p, Mathf.Max(22f, sz * (0.6f + 0.4f * pop)), Teal, "!!", true, pop * u.Life(Clock));
                h.last = p;
                h.lastSize = sz;
                h.lastOn = true;
            }
        }

        /// <summary>R1236: no call (the match is over: its winner's stamp stands there).</summary>
        public bool SwordCallOff { get; set; }

        /// <summary>R1236: the caster's call is on this screen now, so the match's own stamps keep out of its place.</summary>
        public bool SwordCallUp
        {
            get
            {
                var me = Viewer;
                if (me == null || !SwordHud || SwordCallOff) return false;
                float now = RealClock;
                foreach (var u in ults)
                    if (!u.gone && u.by == me && u.Driven && u.hud is HudShow h && h.call.Length > 0 && SwordCallAt(h, now - u.t0Real, now)) return true;
                return false;
            }
        }

        static bool SwordCallAt(HudShow h, float t, float now) => t >= 0.12f && t < 1.8f && !(h.cut && now - h.cutAt >= 0.3f);

        /// <summary>The caster's own call (OnGUI, under the 720-high matrix): typed from 0.12 s, the Korean name under it from
        /// 0.30 s, a small swell and a fade over 1.5-1.8 s; none for a viewer standing in a warning (as Pawn Rush's).</summary>
        void SwordCallGui(float vw)
        {
            var me = Viewer;
            if (me == null || SwordCallOff) return;
            HudStyles();
            float now = RealClock;
            bool warnKnown = false, warned = false;
            foreach (var u in ults)
            {
                if (u.gone || u.by != me || !u.Driven || !(u.hud is HudShow h) || h.call.Length == 0) continue;
                float t = now - u.t0Real;
                if (!SwordCallAt(h, t, now)) continue;
                if (!warnKnown) { warned = ViewerUnderWarning(); warnKnown = true; }
                if (warned) return;
                float alpha = h.cut ? 1f - Smooth01((now - h.cutAt) / 0.3f) : 1f;
                alpha *= 1f - Smooth01((t - 1.5f) / 0.3f);
                if (alpha <= 0.004f) continue;
                if (h.callW < 0f) h.callW = HudWidth(hudCall, h.call);
                float swell = 1f + 0.08f * Smooth01((t - 1.5f) / 0.3f);
                var pivot = new Vector2(vw * 0.5f, SwordCallY);
                var keep = GUI.matrix;
                if (swell > 1.0005f) GUIUtility.ScaleAroundPivot(new Vector2(swell, swell), pivot * HudUi);
                HudNeon(new Rect(pivot.x - h.callW * 0.5f, pivot.y - 60f, h.callW + 40f, 120f), h.typed[HudTypedCount(h)], hudCall,
                        Color.white, SwordCallGold, alpha, 80f);
                GUI.matrix = keep;
                float na = alpha * Smooth01((t - 0.30f) / 0.15f);
                if (na > 0.004f && h.name.Length > 0)
                {
                    GUI.color = new Color(1f, 1f, 1f, na);
                    Outlined(new Rect(pivot.x - 300f, pivot.y + 40f, 600f, 44f), h.name, hudName, Color.white, 1.5f);
                    GUI.color = Color.white;
                }
            }
        }

        /// <summary>One driven ultimate on this screen, for the match's HUD.</summary>
        public struct SwordUlt
        {
            /// <summary>The show: the same object for as long as it lasts (a new one is a new cast).</summary>
            public object key;
            public RagdollPawn by;
            /// <summary>Seconds left of its whole time (the caster's replicated plan time; 0 once it has ended).</summary>
            public float left, total;
            public bool playing;
            /// <summary>1 while it plays, falling to 0 as it fades out after.</summary>
            public float alpha;
            /// <summary>The caster's progress ("행렬 3명  ·  충격파 2번  ·  날린 적 1"), or "".</summary>
            public string line;
            /// <summary>For the piece played here, when this enemy ultimate aims at it now; else null.</summary>
            public string warning;
            /// <summary>Its English name (<see cref="SwordCallName"/>): the band stamp's title on the other screens.</summary>
            public string call;
        }

        /// <summary>R1039: every driven ultimate under way or fading on this screen, oldest first.</summary>
        public void SwordUltReadout(System.Collections.Generic.List<SwordUlt> into)
        {
            into.Clear();
            var me = Viewer;
            foreach (var u in ults)
            {
                if (u.gone || u.by == null || !u.Driven) continue;
                float alpha = u.Life(Clock);
                if (alpha <= 0.001f) continue;
                float total = Mathf.Max(0.5f, u.air), left = 0f;
                if (u.Playing)
                {
                    // The HUD's own reading when it has one (it holds through the host's reset at the very end).
                    left = u.hud is HudShow h && h.shown >= 0f ? h.shown : Mathf.Clamp(u.air - u.by.PlanTime, 0f, total);
                }
                bool foe = me != null && me != u.by && Teams.AreEnemies(me.Team, u.by.Team);
                into.Add(new SwordUlt
                {
                    key = u, by = u.by, left = left, total = total, playing = u.Playing, alpha = alpha,
                    line = u.Playing ? DriveLine(u) ?? "" : "",
                    warning = foe && u.Playing ? DriveWarning(u, me) : null,
                    call = SwordCallName(u.skill),
                });
            }
        }

        // ---------------------------------------------------------------- R1052: warmed up behind the loading screen

        /// <summary>R1052 (the 12-09 Steam test: the first ultimates of a Sword Fight match stalled every PC 0.12-0.31 s): what
        /// a cast would make the first time - the frame, the sky and the dome, the stage's and the board's glows, the bishop's
        /// descent, the knight's horseshoe, the king's and the queen's holograms, the aurora (its renderer left off), the
        /// pillars, the key light's shaft and its cookie - made now into their own fields (the shows find them made; OnDestroy
        /// gives them back as before) and handed to <paramref name="draw"/>, each with a mesh, for SwordFightPrewarm to draw
        /// once under the match's loading screen. Only the builders that make things: no show, light, volume, sound or HUD
        /// starts. Returns the key light's cookie, for the warm-up's own spot light.</summary>
        internal Texture2D PrewarmSwordUlts(System.Action<Material, Mesh> draw)
        {
            BuildUltParts();
            StgBuild();
            BrdBuild();
            HdBuild();
            NmLookBuild();
            SwordShaftBuild();
            SwordAuroraBuild();
            SwordPillarBuild();
            BreakBuild();
            QdHoloMat(false, 0);
            var cookie = SwordShaftCookie();
            if (draw == null) return cookie;
            foreach (var m in materials)
            {
                if (m == null) continue;
                if (meshQuad != null) draw(m, meshQuad);
                if (meshCube != null) draw(m, meshCube);
            }
            if (swordShaftMesh != null)
            {
                if (swordShaftMat != null) draw(swordShaftMat, swordShaftMesh);
                if (swordShaftCoreMat != null) draw(swordShaftCoreMat, swordShaftMesh);
            }
            BreakPrewarm(draw);
            if (auroraMat != null && auroraMesh != null) draw(auroraMat, auroraMesh);
            if (swordPillarMat != null && swordPillarBeam != null) draw(swordPillarMat, swordPillarBeam);
            return cookie;
        }
    }
}
