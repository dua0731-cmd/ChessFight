using ChessFight.Game;
using ChessFight.Network;
using ChessFight.VFX;
using UnityEngine;
using Kit = ChessFight.RagdollLab.SkillInkKit;
using Look = ChessFight.RagdollLab.SwordChargeLook;

namespace ChessFight.RagdollLab
{
    // JY-sword-rework (2026-12-05, Expansion's charged cut, SwordFightPawn.Rework.cs): its pictures and sounds on every screen,
    // from the moments the host raises (SfFxKind.ChargeStart, ChargeLevel, ChargeRelease, ChargedHit; a client gets them
    // through LabNetLink in step with the bodies) and from this fighter's own state.
    //
    // R1114 (user 12-18: "지금 있는 쉐이더는 장난감 만화 형식이야 소드 파이트 vfx 쉐이더에 맞춰줘", then, having seen the first
    // try in the skill test arena: "원형 하얀색을 지워주고 지금 보다 훨씬 멋있게 이펙트랑 vfx 만들어봐"): drawn with the Sword
    // Fight VFX shaders (SwordChargeLook), with no ring or disc of light on the floor and nothing white - the first try's
    // rings at the feet, its rings running out over the floor and its big white-gold stars are gone:
    //   charging   streaks of light are drawn in from all round into the blade, which lights up from the guard to the
    //              point as the levels come (the colour on the blade itself since 12-27, SwordChargeLook.BladeFill);
    //              from level 1 embers drift up off it, at level 2 sparks crackle off it and
    //              streaks of light rise round the fighter;
    //   a level    a glint at the blade's point and a spray of sparks off it (level 2: a rush of rising streaks too);
    //   the cut    the blade sweeps a wide band of light past its point, sparks flung off the point the way it goes, and
    //              the piece's own blow: the rook's chop cracks the floor where it lands, a line of light runs on along the
    //              floor to its reach and the floor bursts open behind it; the queen's crescent of light flies out level
    //              across her fan with a gust of wind; the knight's spin is chased round him by a short comet of light (never
    //              a closed ring) and throws up a whirlwind of streaks and dust; the king's planted sword cracks the floor
    //              and a ragged blast of light and dust runs out with light rising round him; the bishop's wave runs along
    //              the floor as a band of light lying on it, bending onto its diagonal, sparks flying off its head;
    //   a hit      a glint where the blow lands and sparks thrown on the way it goes (level 2: dust at the feet hit).
    // The colours are those the pieces' own F and E skills are drawn in (since 12-27: PieceLight), the other side's red online as R534 draws the F and E skills. The ink kit is only the runner
    // (its Run steps every part once a frame) and its root holds the parts; it draws nothing of its own here. Classic makes
    // none of it. Filmed with Tools/Run-SwordChargeFilm.ps1; not seen in Unity by the user yet.
    public sealed partial class SwordFightPawn
    {
        /// <summary>The charge glow drawn on this screen: -1 none, else the level reached (0 while it builds).</summary>
        int glowLevel = -1;
        float glowAt;
        bool chargeHooked;
        static Kit chargeKit;
        static int chargeKitFrame = -1;

        /// <summary>R1114: how many charge shows this fighter has started (the newest one draws).</summary>
        int chargeShows;
        /// <summary>Until when this fighter's charged cut is drawn by its own band of light (<see cref="SweepCut"/>): the
        /// plain cut's afterimage (SwordSlashTrail, in its side's colour) stays out of it meanwhile, so a white side's
        /// charged cut is not washed white under it. Set on every screen from the release moment.</summary>
        float chargeSweepUntil = -1f;
        internal bool ChargeSweeping => Time.time < chargeSweepUntil;

        /// <summary>R1114: this fighter is charging as this screen draws it (the HUD lights its control row).</summary>
        internal bool ChargeLit => glowLevel >= 0;

        /// <summary>R1114: where the charge's parts are while they show (SwordChargeFilmProbe lists them), or null.</summary>
        internal static Transform ChargeRoot => chargeKit != null ? chargeKit.root : null;

        static Kit ChargeKit()
        {
            if (chargeKit != null && chargeKit.root != null) return chargeKit;
            chargeKit?.Destroy();   // its parts went with a scene
            chargeKit = new Kit(null, () => SwordFightSkillSfx.ViewerPawn, EyeNow) { NoPuffs = true };
            return chargeKit;
        }

        /// <summary>R1052: the charge's kit, made now as the first charge of the match would make it, for SwordFightPrewarm to
        /// draw once under the loading screen - only when this match charges and a fighter stands (the kit goes with the
        /// last one, ChargeFxGone: one made before them could outlive its scene); null otherwise.</summary>
        internal static Kit PrewarmChargeKit() => everyone.Count > 0 && SwordReworkNow.Has(SwordFeature.Charge) ? ChargeKit() : null;

        /// <summary>R1114: the charge's VFX materials, for SwordFightPrewarm to draw once under the loading screen (as
        /// <see cref="PrewarmChargeKit"/>, only when this match charges).</summary>
        internal static void PrewarmChargeLook(System.Action<Material, Mesh> draw)
        {
            if (everyone.Count == 0 || !SwordReworkNow.Has(SwordFeature.Charge)) return;
            Look.Prewarm(draw);
        }

        static Vector3 EyeNow()
        {
            var cam = Camera.main;
            return cam != null ? cam.transform.position : Vector3.up * 5f;
        }

        /// <summary>LateUpdate, a new version playing: the moments heard, the shared kit stepped once a frame, a glow that
        /// lost its piece (down, gone) or its end (a moment lost) put out.</summary>
        void ChargeFxFrame()
        {
            if (!chargeHooked) { SwordFightSkills.Fx += OnChargeMoment; chargeHooked = true; }
            if (chargeKit != null && chargeKitFrame != Time.frameCount)
            {
                chargeKitFrame = Time.frameCount;
                if (chargeKit.root != null) chargeKit.Step(Time.deltaTime);
            }
            if (glowLevel >= 0 && (!Alive || Pawn.State != PawnState.Active || Time.time - glowAt > SwordReworkNow.Tune.ChargeHold + 1.5f))
                glowLevel = -1;
        }

        /// <summary>OnDestroy: the moments no longer heard; the kit and the materials go with the last fighter (statics
        /// outlive a scene).</summary>
        void ChargeFxGone()
        {
            if (chargeHooked) { SwordFightSkills.Fx -= OnChargeMoment; chargeHooked = false; }
            if (everyone.Count == 0 && chargeKit != null)
            {
                chargeKit.Destroy();
                chargeKit = null;
                chargeKitFrame = -1;
                Look.Drop();
            }
        }

        void OnChargeMoment(SfFxEvent e)
        {
            if (e.by == null || e.by.Fighter != this || Pawn == null) return;
            switch (e.kind)
            {
                case SfFxKind.ChargeStart:
                    glowLevel = 0; glowAt = Time.time;
                    ChargeShow();
                    break;
                case SfFxKind.ChargeLevel:
                    if (glowLevel < 0) { glowAt = Time.time; ChargeShow(); }
                    glowLevel = Mathf.Clamp(e.order, 1, 2);
                    LevelPicture(e.order);
                    break;
                case SfFxKind.ChargeRelease:
                    glowLevel = -1;
                    if (e.order > 0) ReleasePicture(e);
                    break;
                case SfFxKind.ChargedHit:
                    HitPicture(e);
                    break;
            }
        }

        // When the host's charge in its match text first differed from the glow the moments drew (-1: they agree).
        float glowOddSince = -1f;
        /// <summary>How long the text may differ before it wins: the moments are drawn a playback delay (70..160 ms) behind
        /// the text, which comes ten times a second.</summary>
        const float GlowOddGrace = .5f;

        /// <summary>A client, each match text of a new version (SwordFightMatch.ViewRework): the host's charge level (0 is
        /// both "none" and "still building"). The glow stays the moments' while they agree with it, or soon will; a
        /// difference that lasts past GlowOddGrace is a moment never heard (a late join, a lost packet) and the text's
        /// level is drawn instead (review #11).</summary>
        internal void ViewCharge(int charge)
        {
            if (Pawn == null || !Alive) { glowOddSince = -1f; return; }
            int want = charge >= 1 ? Mathf.Min(charge, 2) : -1;
            // A glow still building is left to its moments until the host's charge would have reached level 1.
            if (want < 0 && glowLevel == 0 && Time.time - glowAt < SwordReworkNow.Tune.Charge1 + GlowOddGrace) want = 0;
            if (want == glowLevel) { glowOddSince = -1f; return; }
            if (glowOddSince < 0f) { glowOddSince = Time.time; return; }
            if (Time.time - glowOddSince < GlowOddGrace) return;
            glowOddSince = -1f;
            bool show = glowLevel < 0 && want >= 0;
            glowLevel = want;
            glowAt = Time.time;
            if (show) ChargeShow();
        }

        /// <summary>The plain box sword's colour as it charges (LateUpdate, after the sword's colours are set), where a piece has no
        /// model. A model is not tinted: its blade fills with the colour (ChargeShow, 12-27), and a tint over the whole of it,
        /// hilt too, would hide how far it has.</summary>
        void ChargeGlow()
        {
            ChargeLight(out var glow, out var core);
            float pulse = .5f + .5f * Mathf.Sin(Time.time * (glowLevel >= 2 ? 30f : 16f));
            Color c = Color.Lerp(Look.Ldr(glow), Look.Ldr(core), glowLevel >= 2 ? pulse : .35f);
            float k = glowLevel >= 2 ? .45f : glowLevel == 1 ? .3f : .15f;
            bladeMaterial.color = Color.Lerp(bladeMaterial.color, c, k);
        }

        // ---------------------------------------------------------------- R1114: the colours

        /// <summary>A piece's charge light (the glow, and the hot core inside it) in the piece's own colour of its F and E skills
        /// (user 12-27: "각 기물 전용 색으로 해서", "스킬 고유색으로 해줘야지"): the table its skills and cards read
        /// (SwordFightSkillFx.CardColors: the king's antique gold, the queen's brighter gold, the rook's beige, the bishop's
        /// silver; the pawn, with no skill, the rook's), and for the knight, whose skills left that table's silver, the deep amber of
        /// his effects (R213, M_Knight_KickStar). The core is short of the table's light colour: that is near white, and a blade is a
        /// wide thing to light.</summary>
        static void PieceLight(PieceKind piece, out Color glow, out Color core)
        {
            if (piece == PieceKind.Knight)
            {
                // A material's HDR numbers are linear; a property block's SetColor and a particle's colour take sRGB.
                glow = new Color(.478f, .243f, .063f).gamma;
                core = new Color(1f, .62f, .3f).gamma;
                return;
            }
            var own = SwordFightSkillFx.CardColors(piece);
            glow = own.main;
            core = Color.Lerp(own.main, own.light, .55f);
        }

        /// <summary>The light of this fighter's charge as this screen draws it: R534's rule - the other side's red online
        /// (not offline, not in a film), its own side's and its own in the piece's colours.</summary>
        void ChargeLight(out Color glow, out Color core)
        {
            PieceLight(Pawn.Piece, out glow, out core);
            if (!ChargeFoe()) return;
            glow = SkillTeamTint.Red(glow);
            core = SkillTeamTint.Red(core);
        }

        bool ChargeFoe()
        {
            if (!SwordFightSkillFx.TeamTintOn) return false;
            var link = LabNetLink.Current;
            if (link == null || !link.MatchActive) return false;
            var me = SwordFightSkillSfx.ViewerPawn;
            return me != null && Pawn != null && me != Pawn && me.Team != ChessFight.Gameplay.Teams.None
                   && Pawn.Team != ChessFight.Gameplay.Teams.None && me.Team != Pawn.Team;
        }

        // ---------------------------------------------------------------- R1114: small helpers

        /// <summary><paramref name="go"/> goes when the effect <paramref name="fx"/> ends (its life out, its step said no,
        /// the kit gone).</summary>
        static void Ends(Kit.Fx fx, GameObject go)
        {
            var was = fx.end;
            fx.end = () => { was?.Invoke(); if (go != null) Destroy(go); };
        }

        /// <summary><paramref name="also"/> done when the effect <paramref name="fx"/> ends. Never a kit.Run in it: the kit
        /// may be ending every effect at once (Kit.Destroy goes through its list).</summary>
        static void Ends(Kit.Fx fx, System.Action also)
        {
            var was = fx.end;
            fx.end = () => { was?.Invoke(); also(); };
        }

        /// <summary><paramref name="act"/> <paramref name="delay"/> seconds from now (not once this fighter is gone).</summary>
        void After(float delay, System.Action act)
        {
            if (delay <= 0f) { act(); return; }
            ChargeKit().Run(delay + .5f, (x, d) =>
            {
                if (x.age < delay) return true;
                if (this != null && Pawn != null) act();
                return false;
            });
        }

        static Vector3 Ground(Vector3 p) => Kit.FloorUnder(p, 1.2f);

        static Look.Spray Sparks(Color glow, Color core, float light = 2.6f) => new Look.Spray
        {
            life = new Vector2(.16f, .34f), speed = new Vector2(2.6f, 5.2f), size = new Vector2(.025f, .042f),
            gravity = 1.1f, drag = 2f, stretch = .045f, light = light, a = glow, b = core, max = 40,
        };

        static Look.Spray Streaks(Color glow, Color core, float light = 2.2f) => new Look.Spray
        {
            life = new Vector2(.2f, .32f), speed = new Vector2(3.5f, 6f), size = new Vector2(.035f, .055f),
            stretch = .07f, light = light, a = glow, b = core, max = 60,
        };

        /// <summary>A star glint at <paramref name="at"/> (Glint Additive, turned to the camera by its shader):
        /// <paramref name="size"/> m from ray tip to ray tip as it flashes, shrinking and dying away over
        /// <paramref name="seconds"/>, in <paramref name="colour"/> (never white).</summary>
        void GlintAt(Vector3 at, float size, float light, float seconds, Color colour)
        {
            if (!Look.Ready()) return;
            var kit = ChargeKit();
            var p = Look.MakePart(kit.root, "glint", Look.Quad, Look.Glint);
            float turn = Random.Range(0f, 45f);
            void Draw(float age)
            {
                float t = Mathf.Clamp01(age / seconds), left = 1f - t;
                p.T.position = at;
                p.T.localScale = Vector3.one * Mathf.Lerp(size, size * .45f, 1f - left * left);
                p.block.SetColor(Look.ColorId, colour);
                p.block.SetFloat(Look.IntensityId, light);
                p.block.SetFloat(Look.FadeId, left * left);
                p.block.SetFloat(Look.TurnId, turn + 30f * t);
                p.Apply();
            }
            Draw(0f);
            var fx = kit.Run(seconds, (x, d) => { Draw(x.age); return true; });
            Ends(fx, p.go);
        }

        /// <summary>Cracks run out from <paramref name="at"/> (the floor) to <paramref name="reach"/>: molten in the piece's
        /// glow for a moment, then cooling fast to dark scorched lines that fade slowly away.</summary>
        void Crack(Vector3 at, float reach, Color glow)
        {
            if (!Look.Ready()) return;
            const float Grow = .1f, Cool = .4f, Life = 1.35f, FadeOut = .9f;
            var p = Look.MakeCrack(ChargeKit().root, at, reach, glow * 1.7f, glow * .8f);
            Look.DrawCrack(p, reach, 0f, Grow, Cool, Life, FadeOut);
            var fx = ChargeKit().Run(Life, (x, d) => { Look.DrawCrack(p, reach, x.age, Grow, Cool, Life, FadeOut); return true; });
            Ends(fx, p.go);
        }

        /// <summary>A blow running along the floor from <paramref name="from"/> to <paramref name="to"/> in
        /// <paramref name="seconds"/>: a thin line of light racing ahead (FloorBand) over the furrow it burns in (Furrow:
        /// char ringed by embers in the piece's colour, cooling, then eaten away).</summary>
        void BurnRun(Vector3 from, Vector3 to, float seconds, float width, float light, Color glow, Color core)
        {
            if (!Look.Ready()) return;
            var kit = ChargeKit();
            var furrow = new Look.Furrow(kit.root, width, .3f, .18f, .6f);
            var line = new Look.FloorBand(kit.root, .22f, width * .3f);
            furrow.Add(from, 0f);
            line.Add(from, 0f);
            Color hot = Color.Lerp(glow, core, .6f), char_ = Char(glow);
            float ran = 0f, ranAt = 0f;
            var fx = kit.Run(seconds + 1.2f, (x, d) =>
            {
                if (ran < 1f)
                {
                    // Every few centimetres, not once a frame: its ends come to points.
                    float now = Kit.EaseOut(x.age / seconds);
                    int steps = Mathf.Clamp(Mathf.CeilToInt((now - ran) * Vector3.Distance(from, to) / .1f), 1, 60);
                    for (int i = 1; i <= steps; i++)
                    {
                        Vector3 at = Vector3.Lerp(from, to, Mathf.Lerp(ran, now, i / (float)steps));
                        float when = Mathf.Lerp(ranAt, x.age, i / (float)steps);
                        furrow.Add(at, when);
                        line.Add(at, when);
                    }
                    ran = now;
                    ranAt = x.age;
                }
                bool lit = line.Draw(x.age, glow, hot, light);
                bool burnt = furrow.Draw(x.age, glow, char_, light * .5f);
                return lit || burnt || x.age <= seconds;
            });
            Ends(fx, () =>
            {
                furrow.Destroy();
                line.Destroy();
            });
        }

        /// <summary>The char of a furrow burnt in this colour: near black with a breath of its hue (alpha = how dark: a
        /// singe the wood shows through, not black paint).</summary>
        static Color Char(Color glow) => new Color(.03f + .03f * glow.r, .02f + .03f * glow.g, .02f + .04f * glow.b, .5f);

        // ---------------------------------------------------------------- R1114: charging

        /// <summary>The point of the sword as drawn: a model can reach well past the cut's own line (<see cref="BladeTip"/>; the king's
        /// by half a metre), where the charge's glint and sparks came out of the middle of its blade.</summary>
        internal Vector3 DrawnTip
        {
            get
            {
                var shape = swordModel != null ? swordModel.GetComponentInChildren<MeshFilter>() : null;
                if (shape == null || shape.sharedMesh == null) return sword.position + sword.forward * .88f;   // BladeTip, as drawn
                // The knight's blade curves off its straight line (KukriBend, whose side is +X on the imported mesh).
                float aside = Pawn.Piece == PieceKind.Knight ? -KukriBend[KukriBend.Length - 1] : 0f;
                return shape.transform.TransformPoint(new Vector3(aside, shape.sharedMesh.bounds.max.y, 0f));
            }
        }

        /// <summary>The charge shown while it lasts (from its first moment, or the match text's): streaks of light drawn in
        /// from all round into the blade, the blade itself filling with colour from the guard to the point (half at level 1,
        /// all of it at level 2), embers drifting up off it from level 1, sparks crackling off it and streaks of light rising round the
        /// fighter at level 2. Let go, the streaks stop and the blade carries its colour through the cut, then cools: its light
        /// first, the steel coming back under it, the last embers drifting off it (12-28: it went out in one frame as the cut
        /// began). A charge broken off only goes out quickly. The particles in the air die away.</summary>
        void ChargeShow()
        {
            var kit = ChargeKit();
            if (!Look.Ready()) return;
            int show = ++chargeShows;   // a newer show (a charge let go and started again within a frame) takes over
            ChargeLight(out var glow0, out var core0);
            var motes = Look.MakeSpray(kit.root, "motes", new Look.Spray
            {
                life = new Vector2(.3f, .4f), speed = new Vector2(-4.4f, -3.4f), size = new Vector2(.035f, .065f),
                stretch = .07f, light = 2.6f, local = true, a = glow0, b = core0, max = 90,
            });
            Look.BallShape(motes, 1.4f);
            var embers = Look.MakeSpray(kit.root, "embers", new Look.Spray
            {
                life = new Vector2(.5f, .9f), speed = new Vector2(.15f, .5f), size = new Vector2(.025f, .045f),
                gravity = -.3f, noise = .6f, light = 2.4f, a = glow0, b = core0, max = 60,
            });
            var crackle = Look.MakeSpray(kit.root, "crackle", new Look.Spray
            {
                life = new Vector2(.16f, .3f), speed = new Vector2(1.6f, 3.4f), size = new Vector2(.018f, .03f),
                gravity = 1.3f, drag = 1.5f, stretch = .045f, light = 2.8f, a = glow0, b = core0, max = 30,
            });
            var aura = Look.MakeSpray(kit.root, "aura", Streaks(glow0, core0, 2f));
            var auraMain = aura.main;
            auraMain.simulationSpace = ParticleSystemSimulationSpace.Local;
            auraMain.startLifetime = new ParticleSystem.MinMaxCurve(.16f, .28f);
            auraMain.startSpeed = new ParticleSystem.MinMaxCurve(3.2f, 5.2f);
            Look.ConeShape(aura, 0f, .5f, 0f);
            foreach (var ps in new[] { motes, embers, crackle, aura }) Look.Start(ps);

            var bladeFill = new Look.BladeFill();
            float fill = 0f, full = 0f, flash = 0f;
            int seen = 0;
            float letGoAt = -1f, carried = 0f, coolFor = .12f;
            var fx = kit.Run(SwordReworkNow.Tune.ChargeHold + 2f, (x, d) =>
            {
                if (this == null || Pawn == null || !Alive || show != chargeShows) return false;
                if (glowLevel < 0)
                {
                    if (letGoAt < 0f)
                    {
                        letGoAt = x.age;
                        if (ChargeSweeping) { carried = ChargedStyle(Pawn.Piece).Active; coolFor = .45f; flash = .7f; }
                        Look.Linger(motes);
                        Look.Linger(crackle);
                        Look.Linger(aura);
                        motes = crackle = aura = null;
                    }
                    float cooled = (x.age - letGoAt - carried) / coolFor;
                    if (cooled >= 1f) return false;
                    float warm = 1f - Mathf.Clamp01(cooled);
                    bool held = SwordBody != null && WeaponVisible && !SwordAway;
                    if (held)
                    {
                        Vector3 from = BladeRoot, to = DrawnTip - from;
                        embers.transform.SetPositionAndRotation(from + to * .5f, to.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(to) : Quaternion.identity);
                    }
                    Look.Rate(embers, held && carried > 0f ? 26f * warm : 0f);
                    flash = Mathf.MoveTowards(flash, 0f, d / .28f);
                    ChargeLight(out var dying, out var last);
                    bladeFill.Draw(sword, held ? swordModel : null, SwordSkins.BladeStart(Pawn.Piece, modelSkin), fill, 0f, full * warm,
                        flash * flash, warm * warm, Mathf.SmoothStep(0f, 1f, warm), dying, Color.Lerp(dying, last, warm));
                    return true;
                }
                int level = glowLevel;
                ChargeLight(out var glow, out var core);
                float pulse = .5f + .5f * Mathf.Sin(x.age * (level >= 2 ? 26f : 12f));
                float open = Mathf.Clamp01(x.age / .18f);
                bool blade = SwordBody != null && WeaponVisible && !SwordAway;
                Vector3 hand = Pawn.bodies[(int)BodyId.HandR].position;
                Vector3 guard = blade ? BladeRoot : hand, point = blade ? DrawnTip : hand + Vector3.up * .8f;
                Vector3 along = point - guard;
                Quaternion bladeTurn = along.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(along) : Quaternion.identity;

                // The streaks drawn in toward the blade's upper half, more of them with each level.
                motes.transform.position = Vector3.Lerp(guard, point, .6f);
                Look.Rate(motes, level >= 2 ? 56f : level == 1 ? 38f : 24f);
                // Embers off the blade from level 1; sparks crackling off it at level 2.
                embers.transform.SetPositionAndRotation((guard + point) * .5f, bladeTurn);
                Look.BladeShape(embers, along.magnitude);
                Look.Rate(embers, level >= 2 ? 24f : level == 1 ? 10f : 0f);
                crackle.transform.SetPositionAndRotation((guard + point) * .5f, bladeTurn);
                Look.BladeShape(crackle, along.magnitude);
                Look.Rate(crackle, level >= 2 ? 9f : 0f);
                // Streaks of light rising round the fighter: a few at level 1, a rush at level 2.
                aura.transform.SetPositionAndRotation(FeetOf(Pawn) + Vector3.up * .05f, Quaternion.Euler(-90f, 0f, 0f));
                Look.Rate(aura, level >= 2 ? 22f : level == 1 ? 5f : 0f);

                // The blade takes the colour from the guard up, in step with the charge: half of it at level 1, all of it at
                // level 2 (the levels are the host's moments: it never runs past the one reached).
                var tune = SwordReworkNow.Tune;
                float want = level >= 2 ? 1f
                    : level == 1 ? Mathf.Lerp(.5f, .97f, Mathf.InverseLerp(tune.Charge1, tune.Charge2, x.age))
                    : .5f * Mathf.Clamp01(x.age / Mathf.Max(.01f, tune.Charge1));
                fill = Mathf.MoveTowards(fill, want, d * 5f);
                // It flares as a level is reached, and once full the waves of light run up it.
                if (level > seen) { seen = level; flash = 1f; }
                flash = Mathf.MoveTowards(flash, 0f, d / .28f);
                full = Mathf.MoveTowards(full, level >= 2 ? 1f : 0f, d * 6f);
                bladeFill.Draw(sword, blade ? swordModel : null, SwordSkins.BladeStart(Pawn.Piece, modelSkin), fill,
                    fill < 1f ? 1f : 0f, full, flash * flash, level >= 2 ? 1f + .12f * pulse : 1f, open, glow, core);
                return true;
            });
            Ends(fx, () =>
            {
                bladeFill.Destroy();
                Look.Linger(motes);
                Look.Linger(embers);
                Look.Linger(crackle);
                Look.Linger(aura);
            });
        }

        /// <summary>A level reached: a glint at the blade's point and a spray of sparks off it, at level 2 a rush of rising
        /// streaks round the fighter too, and a ring of steel.</summary>
        void LevelPicture(int level)
        {
            Vector3 hand = Pawn.bodies[(int)BodyId.HandR].position;
            if (Look.Ready())
            {
                var kit = ChargeKit();
                ChargeLight(out var glow, out var core);
                Vector3 tip = SwordBody != null ? DrawnTip : hand;
                GlintAt(tip, level >= 2 ? .75f : .5f, level >= 2 ? 3.4f : 2.8f, level >= 2 ? .3f : .22f, Color.Lerp(glow, core, .5f));
                var sparks = Sparks(glow, core);
                if (level >= 2) sparks.speed = new Vector2(3.2f, 6.4f);
                Look.Puff(kit.root, "level sparks", sparks, tip, Quaternion.identity, ps => Look.BallShape(ps, .04f), level >= 2 ? 22 : 12);
                if (level >= 2)
                    Look.Puff(kit.root, "level rise", Streaks(glow, core, 2.3f), FeetOf(Pawn) + Vector3.up * .05f, Quaternion.Euler(-90f, 0f, 0f),
                        ps => Look.ConeShape(ps, 0f, .55f, 0f), 18);
            }
            SwordFightSkillSfx.Moment("SwordBlocked", hand, Skills, level >= 2 ? 1.45f : 1.22f,
                .7f * SwordFightSkillSfx.Heard(hand, SwordFightSkillSfx.Viewer(Pawn)));
        }

        // ---------------------------------------------------------------- R1114: the charged cut

        /// <summary>The charged cut let go (its blade starting): a glint at the blade's point, the band of light the blade
        /// sweeps, and the piece's own blow (ChargeRelease: at = the feet, dir = the way, size = the reach, order = the
        /// level).</summary>
        void ReleasePicture(SfFxEvent e)
        {
            int level = Mathf.Clamp(e.order, 1, 2);
            Vector3 feet = e.at, way = FlatWay(e.dir);
            if (Look.Ready())
            {
                // Its whole pass, and the time a seen fighter's blade takes to show it (snapshots run behind the moment).
                chargeSweepUntil = Time.time + ChargedStyle(Pawn.Piece).Active + .25f;
                ChargeLight(out var glow, out var core);
                if (SwordBody != null) GlintAt(DrawnTip, level >= 2 ? .7f : .5f, 3f, .18f, Color.Lerp(glow, core, .5f));
                SweepCut(level, Pawn.Piece);
                switch (Pawn.Piece)
                {
                    case PieceKind.Rook: RookQuake(feet, way, e.size, level); break;
                    case PieceKind.Queen: QueenGust(feet, way, e.size, level); break;
                    case PieceKind.Knight: KnightWhirl(feet, level); break;
                    case PieceKind.King: KingShout(feet, way, level); break;
                    case PieceKind.Bishop: BishopRun(feet, way, level); break;
                }
            }
            // A deep blow under the cut's own whoosh (SwingSound), at the level of a cut for this screen's own player.
            SwordFightSkillSfx.Moment("SwordHitBody", feet, e.by, level >= 2 ? .5f : .6f,
                SwordFightSkillSfx.Heard(feet, SwordFightSkillSfx.Viewer(Pawn)));
        }

        /// <summary>One charged cut's band of light and the sparks off its point, laid down from the sword as drawn
        /// (<see cref="ChargedSweepFrame"/>).</summary>
        sealed class CutSweep
        {
            public Look.Sweep band;
            public ParticleSystem edge;
            public Color glow, hot;
            public float light, began, record, perMetre, carry;
            public Vector3 lastTip;
            public bool primed, over;
        }
        CutSweep cutSweep;

        /// <summary>The band of light the charged blade sweeps through its pass (its charged style's active time), wider and
        /// brighter at level 2, sparks shed off the point on the way it goes. The knight's goes round him: kept short, a
        /// comet chasing his blade, never a ring closed round him.</summary>
        void SweepCut(int level, PieceKind piece)
        {
            var kit = ChargeKit();
            ChargeLight(out var glow, out var core);
            bool spin = piece == PieceKind.Knight;
            float life = spin ? (level >= 2 ? .16f : .13f) : level >= 2 ? .36f : .3f;
            var edgeLook = Sparks(glow, core);
            edgeLook.life = new Vector2(.18f, .5f);
            edgeLook.drag = 2.6f;
            edgeLook.max = 120;
            var cut = new CutSweep
            {
                // Most of it along the outer blade, a little past the point: a crisp crescent, not a sheet.
                band = new Look.Sweep(kit.root, life, level >= 2 ? .58f : .46f, level >= 2 ? .2f : .15f),
                edge = Look.MakeSpray(kit.root, "edge sparks", edgeLook),
                glow = glow, hot = Color.Lerp(glow, core, .6f), light = level >= 2 ? 1.6f : 1.3f,
                began = Time.time, record = ChargedStyle(piece).Active + .1f,
                perMetre = spin ? (level >= 2 ? 11f : 7f) : level >= 2 ? 14f : 9f,
            };
            Look.Start(cut.edge);
            cutSweep = cut;
            var fx = kit.Run(cut.record + life + .2f, (x, d) => !cut.over);
            Ends(fx, () =>
            {
                cut.over = true;
                cut.band.Destroy();
                Look.Linger(cut.edge);
                if (cutSweep == cut) cutSweep = null;
            });
        }

        /// <summary>SwordSlashTrail's LateUpdate, once the sword is drawn in the drawn hand (12-28: the band went by the sword's
        /// physics body before - fifty steps a second, beside the drawn blade, and half way up the king's).</summary>
        internal void ChargedSweepFrame()
        {
            var cut = cutSweep;
            if (cut == null || cut.over) return;
            float now = Time.time;
            if (now - cut.began <= cut.record && Alive && SwordBody != null && WeaponVisible && !SwordAway)
            {
                Vector3 grip = sword.position, tip = DrawnTip;
                cut.band.Add(grip, tip, now);
                if (cut.primed) Look.Shed(cut.edge, grip, cut.lastTip, tip, cut.perMetre, ref cut.carry);
                cut.lastTip = tip;
                cut.primed = true;
            }
            if (!cut.band.Draw(now, cut.glow, cut.hot, cut.light) && now - cut.began > cut.record) cut.over = true;
        }

        /// <summary>The rook's 파쇄검: where the chop meets the floor it cracks open (chips, embers, a glint); a line of light
        /// runs on along the floor to the slam's reach and the floor bursts open behind it twice.</summary>
        void RookQuake(Vector3 feet, Vector3 way, float reach, int level)
        {
            var kit = ChargeKit();
            ChargeLight(out var glow, out var core);
            After(RookCharged.Active * .75f, () =>
            {
                Vector3 first = Ground(feet + way * 1.15f), end = Ground(feet + way * (reach + .2f));
                Crack(first, level >= 2 ? 1.6f : 1.25f, glow);
                Look.Chips(kit.root, first, level >= 2 ? 22 : 15, level >= 2 ? 6.5f : 5f, 2.4f);
                Look.Embers(kit.root, first, level >= 2 ? 16 : 10, 5f, glow, core, 2.6f);
                GlintAt(first + Vector3.up * .25f, level >= 2 ? .8f : .6f, 3f, .2f, Color.Lerp(glow, core, .4f));
                BurnRun(first, end, .14f, level >= 2 ? .7f : .58f, level >= 2 ? 1.5f : 1.3f, glow, core);
                for (int i = 1; i <= 2; i++)
                {
                    Vector3 p = Ground(Vector3.Lerp(first, end, i / 2f));
                    After(.06f * i, () =>
                    {
                        Crack(p, level >= 2 ? 1f : .8f, glow);
                        Look.Chips(kit.root, p, level >= 2 ? 12 : 8, 4f, 1.8f);
                        Look.Embers(kit.root, p, 6, 3.5f, glow, core, 2.4f);
                    });
                }
            });
        }

        /// <summary>The queen's 왕관참: a crescent of light flies out level across her fan (QueenFanHalf either side of
        /// <paramref name="way"/>) to its reach (Crescent Additive, VfxCrescent, growing as it goes; kept level, not turned
        /// up toward the camera), with a gust of wind streaks thrown the same way.</summary>
        void QueenGust(Vector3 feet, Vector3 way, float reach, int level)
        {
            var kit = ChargeKit();
            ChargeLight(out var glow, out var core);
            var go = new GameObject("Charge crescent", typeof(MeshFilter), typeof(MeshRenderer));
            go.SetActive(false);
            go.transform.SetParent(kit.root, false);
            // Its local XY level at her waist: +Y along the way, +X to her sword side, +Z down.
            go.transform.SetPositionAndRotation(feet + Vector3.up * .95f, Quaternion.LookRotation(Vector3.down, way));
            go.transform.localScale = Vector3.one * .3f;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = Look.Crescent;
            Look.Quiet(r);
            var block = new MaterialPropertyBlock();
            block.SetColor(Look.ColorId, glow * 1.1f);
            block.SetColor(Look.EdgeColorId, Color.Lerp(glow, core, .5f) * 1.2f);
            block.SetFloat(Look.FaceId, 0f);
            r.SetPropertyBlock(block);
            var c = go.AddComponent<VfxCrescent>();
            c.radius = Mathf.Max(1f, reach);
            c.width = level >= 2 ? 1.3f : 1.05f;
            c.from = 90f - QueenFanHalf;
            c.arc = 2f * QueenFanHalf;
            c.widest = .5f;
            c.taper = 1.2f;
            c.halo = .18f;
            c.sweep = .05f;
            c.strikeAt = .5f;
            c.strikeShare = .5f;
            c.runOn = 0f;
            c.duration = .55f;
            c.fadeOut = .55f;
            c.flashIntensity = level >= 2 ? 2.3f : 1.9f;
            c.intensity = level >= 2 ? 1.7f : 1.4f;
            c.flashTime = .12f;
            go.SetActive(true);
            var fx = kit.Run(c.duration + .05f, (x, d) =>
            {
                if (go == null) return false;
                // Out to its reach, then still drifting on a touch as it fades: it stopped dead there.
                go.transform.localScale = Vector3.one * (Mathf.Lerp(.3f, 1f, Kit.EaseOut(x.age / .26f)) + .1f * Mathf.Clamp01((x.age - .12f) / .43f));
                return true;
            });
            Ends(fx, go);
            var wind = Streaks(glow, core, 2.2f);
            wind.speed = new Vector2(12f, 16f);
            wind.drag = 2.5f;
            wind.stretch = .03f;
            Look.Puff(kit.root, "gust", wind, feet + Vector3.up * 1f, Quaternion.LookRotation(way),
                ps => Look.ConeShape(ps, QueenFanHalf * .85f, .3f), level >= 2 ? 40 : 26);
        }

        /// <summary>The knight's 회오리 베기: a whirlwind of light streaks thrown up from round his feet, wheeling the way his
        /// blade went as they climb and spread (a funnel, not a ring on the floor), and the dust rolled out from his feet.</summary>
        void KnightWhirl(Vector3 feet, int level)
        {
            var kit = ChargeKit();
            ChargeLight(out var glow, out var core);
            var whirl = Look.MakeSpray(kit.root, "whirl", new Look.Spray
            {
                life = new Vector2(.28f, .42f), speed = new Vector2(.2f, .6f), size = new Vector2(.035f, .06f),
                drag = .4f, stretch = .06f, light = 2.2f, local = true, a = glow, b = core, max = 90,
            });
            whirl.transform.SetPositionAndRotation(feet + Vector3.up * .15f, Quaternion.identity);
            Look.FlatCircleShape(whirl, .35f, 1f);
            var vel = whirl.velocityOverLifetime;
            vel.space = ParticleSystemSimulationSpace.Local;
            // One mode for all three of each set (R498): rising, and wheeling against +Y as his blade went (his right, his
            // front, his left), spreading out as they go.
            vel.x = new ParticleSystem.MinMaxCurve(0f, 0f);
            vel.y = new ParticleSystem.MinMaxCurve(3.2f, 5.2f);
            vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
            vel.orbitalX = new ParticleSystem.MinMaxCurve(0f);
            vel.orbitalY = new ParticleSystem.MinMaxCurve(-12f);
            vel.orbitalZ = new ParticleSystem.MinMaxCurve(0f);
            vel.radial = new ParticleSystem.MinMaxCurve(.5f);
            vel.enabled = true;
            Look.Start(whirl);
            Look.Emit(whirl, level >= 2 ? 38 : 26);
            Look.Linger(whirl);
            Look.Dust(kit.root, Ground(feet), level >= 2 ? 18 : 12, .6f, 4f);
        }

        /// <summary>The king's 왕의 호령: where his sword is planted the floor cracks, a ragged blast of light streaks (each
        /// its own speed: a spray, not one ring running out) and dust runs out along the floor, embers fly up and light
        /// rises round him.</summary>
        void KingShout(Vector3 feet, Vector3 way, int level)
        {
            var kit = ChargeKit();
            ChargeLight(out var glow, out var core);
            After(KingCharged.Active * .8f, () =>
            {
                Vector3 at = Ground(feet + way * .55f);
                Crack(at, level >= 2 ? 1.8f : 1.4f, glow);
                var blast = Streaks(glow, core, 2.2f);
                blast.speed = new Vector2(5f, 13f);
                blast.drag = 2.6f;
                blast.stretch = .035f;
                blast.size = new Vector2(.035f, .06f);
                blast.life = new Vector2(.2f, .38f);
                Look.Puff(kit.root, "shout", blast, at + Vector3.up * .15f, Quaternion.identity, ps => Look.FlatCircleShape(ps, .3f, 1f),
                    level >= 2 ? 44 : 30);
                Look.Dust(kit.root, at, level >= 2 ? 24 : 16, .6f, 6f);
                Look.Embers(kit.root, at, level >= 2 ? 16 : 10, 5.5f, glow, core, 2.6f);
                Look.Puff(kit.root, "shout rise", Streaks(glow, core, 2.3f), feet + Vector3.up * .05f, Quaternion.Euler(-90f, 0f, 0f),
                    ps => Look.ConeShape(ps, 0f, .6f, 0f), level >= 2 ? 24 : 14);
                GlintAt(at + Vector3.up * .35f, level >= 2 ? .9f : .7f, 3f, .22f, Color.Lerp(glow, core, .4f));
            });
        }

        /// <summary>The bishop's 굴절 마탄: the wave runs along the floor, a line of light burning a furrow as it goes, by WavePoint's bend
        /// (straight on, then onto the board's diagonal) at the host's speed, sparks flying off its head, a glint where it
        /// bends and where it ends.</summary>
        void BishopRun(Vector3 feet, Vector3 way, int level)
        {
            var kit = ChargeKit();
            ChargeLight(out var glow, out var core);
            float light = level >= 2 ? 1.4f : 1.2f, width = level >= 2 ? .6f : .5f;
            var furrow = new Look.Furrow(kit.root, width, .3f, .16f, .6f);
            var line = new Look.FloorBand(kit.root, .25f, width * .32f);
            Color hot = Color.Lerp(glow, core, .6f), char_ = Char(glow);
            var headLook = Sparks(glow, core);
            headLook.speed = new Vector2(1.2f, 3.2f);
            headLook.life = new Vector2(.22f, .42f);
            headLook.gravity = 1f;
            headLook.drag = 1.2f;
            headLook.max = 90;
            var head = Look.MakeSpray(kit.root, "wave sparks", headLook);
            head.transform.SetPositionAndRotation(feet + Vector3.up * .12f, Quaternion.Euler(-90f, 0f, 0f));
            Look.ConeShape(head, 35f, .25f);
            Look.Start(head);
            float per = level >= 2 ? 12f : 8f, carry = 0f, run = 0f, ranAt = 0f;
            bool bent = false, done = false;
            Color shine = Color.Lerp(glow, core, .5f);
            var fx = kit.Run(WaveSeconds + 1.2f, (x, d) =>
            {
                float travel = Mathf.Min(BishopWaveLength, x.age * BishopWaveSpeed);
                Vector3 at = WaveMark(feet, way, travel);
                if (!done)
                {
                    // Laid down every few centimetres, not once a frame: its bend is a curve.
                    int steps = Mathf.Max(1, Mathf.CeilToInt((travel - run) / .08f));
                    for (int i = 1; i <= steps; i++)
                    {
                        Vector3 p = WaveMark(feet, way, Mathf.Lerp(run, travel, i / (float)steps));
                        float when = Mathf.Lerp(ranAt, x.age, i / (float)steps);
                        furrow.Add(p, when);
                        line.Add(p, when);
                    }
                    if (head != null)
                    {
                        head.transform.position = at + Vector3.up * .12f;
                        carry += (travel - run) * per;
                        int now = Mathf.FloorToInt(carry);
                        carry -= now;
                        if (now > 0) Look.Emit(head, now);
                    }
                    run = travel;
                    ranAt = x.age;
                }
                if (!bent && travel >= BishopBend) { bent = true; GlintAt(at + Vector3.up * .25f, .55f, 2.8f, .2f, shine); }
                if (!done && travel >= BishopWaveLength)
                {
                    done = true;
                    GlintAt(at + Vector3.up * .3f, level >= 2 ? .85f : .65f, 3f, .24f, shine);
                    Look.Linger(head);
                    head = null;
                }
                bool lit = line.Draw(x.age, glow, hot, light);
                bool burnt = furrow.Draw(x.age, glow, char_, light * .5f);
                return lit || burnt || !done;
            });
            Ends(fx, () =>
            {
                furrow.Destroy();
                line.Destroy();
                if (head != null) Look.Linger(head);
            });
        }

        /// <summary>Where the wave's mark lies on the floor: WavePoint with its corner rounded (a few centimetres inside it).</summary>
        static Vector3 WaveMark(Vector3 feet, Vector3 way, float travel)
        {
            const float Round = .4f;
            float t = (travel - (BishopBend - Round)) / (2f * Round);
            Vector3 at;
            if (t <= 0f || t >= 1f) at = WavePoint(feet, way, travel, out _);
            else
            {
                Vector3 a = WavePoint(feet, way, BishopBend - Round, out _), b = WavePoint(feet, way, BishopBend, out _),
                    c = WavePoint(feet, way, BishopBend + Round, out _);
                at = Vector3.Lerp(Vector3.Lerp(a, b, t), Vector3.Lerp(b, c, t), t);
            }
            return at + Vector3.up * feet.y;
        }

        /// <summary>A charged hit: a glint where the blow lands and sparks thrown on the way it goes, bigger at level 2,
        /// with dust at the feet of whoever it hit (the hit's sound is the cut flash's).</summary>
        void HitPicture(SfFxEvent e)
        {
            if (!Look.Ready()) return;
            int level = Mathf.Clamp(e.order, 1, 2);
            var kit = ChargeKit();
            ChargeLight(out var glow, out var core);
            Vector3 dir = e.dir.sqrMagnitude > 1e-4f ? e.dir.normalized : Vector3.up;
            GlintAt(e.at, .55f + .18f * level, 3f + .3f * level, .2f, Color.Lerp(glow, core, .5f));
            var hit = Sparks(glow, core, 2.8f);
            hit.speed = new Vector2(3.5f, 7.5f);
            hit.drag = 2.5f;
            Look.Puff(kit.root, "hit sparks", hit, e.at, Quaternion.LookRotation(dir), ps => Look.ConeShape(ps, 38f, .05f),
                level >= 2 ? 24 : 14);
            if (level >= 2 && e.target != null) Look.Dust(kit.root, Ground(FeetOf(e.target)), 10, .4f, 3.5f);
        }
    }
}
