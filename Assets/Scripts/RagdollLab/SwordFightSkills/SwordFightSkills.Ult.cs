using System.Collections.Generic;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>JY-sword-rework: the ultimate's own stages, 준비 -> 나감 -> 맞음 -> 뒷맛. Never SfStage/SfEdge values (the wire
    /// refuses Stage > 4), and never on the state packet: clients follow an ultimate from its moments (UltCast, UltBeat,
    /// UltHit, UltEnd) and the match text's gauge and "running" bit (<see cref="SwordFightSkills.ViewUlt"/>).</summary>
    public enum SfUlt : byte { None, Windup, Go, Hit, After }

    /// <summary>
    /// JY-sword-rework (2026-12-05, JY: "궁극기는 리워크 1안과 2안 둘다 추가해야해. 가벼운 쪽은 거기에 맞게, 깊은 쪽은
    /// 거기에 맞게"): the third skill, Q. A pawn has none. With the UltGauge switch (Retouch) a gauge fills
    /// <see cref="SwordTune.UltPerSecond"/> a second in play plus what fighting gives (<see cref="AddUlt"/>: the knockdown
    /// door and the match's ring-outs); without it (Expansion) the clock opens it (<see cref="SwordRework.UltOpen"/>) and every
    /// use has <see cref="SwordTune.UltCooldown"/> s of cooldown, which <see cref="UltGauge"/> shows as 0..100. With DeepUlt
    /// the deep one starts (<see cref="StartDeepUlt"/>, round 2), and while it says no nothing starts and nothing is spent
    /// (round5 intent-3: never the light one in its place).
    /// Host only, in the skills' step after the edge skill's (F and E wait while it runs); everything is off in Classic
    /// (no key, no gauge, no stage: <see cref="PressUlt"/> is ignored without the Ultimate switch).
    /// Nobody has seen it in Unity yet.
    /// </summary>
    public partial class SwordFightSkills
    {
        /// <summary>The ultimate's gauge, 0..100 (100 = ready). With UltGauge it fills by fighting; without it, it shows the
        /// cooldown (100 when the clock has opened it and no cooldown is left). A client's comes from the match text.</summary>
        public float UltGauge { get; private set; }
        /// <summary>This piece has an ultimate in this match (not a pawn; the Ultimate switch).</summary>
        public bool HasUlt => HasSkill && SwordReworkNow.Has(SwordFeature.Ultimate);
        /// <summary>Q would start it now.</summary>
        public bool UltReady => HasUlt && !UltActive && UltGauge >= UltFull && SwordRework.UltOpen(SwordReworkNow.Settings, SwordReworkNow.Clock);
        /// <summary>The ultimate is running (from its first frame to its last; F and E wait meanwhile). A client's: the match
        /// text's bit.</summary>
        public bool UltActive => UltStage != SfUlt.None || (NetPuppet && (SwordReworkNow.Has(SwordFeature.RushUlt) ? RushUltOn : ultViewRunning));
        /// <summary>The host's stage of the running ultimate (None on a client).</summary>
        public SfUlt UltStage { get; private set; }
        public float UltTime { get; private set; }
        /// <summary>The running one is the deep one (Expansion's, StartDeepUlt said yes).</summary>
        public bool UltDeep { get; private set; }
        /// <summary>2026-12-06 (RushUlt): the running one is the piece's Pawn Rush ultimate (SwordFightSkills.UltRush.cs).</summary>
        public bool UltRush { get; private set; }
        /// <summary>2026-12-06 (UltBox): this piece holds a box's item - one ultimate (the host's; a client reads it as the
        /// gauge's 100 in the match text). Kept through a fall; a new round empties it.</summary>
        public bool HoldsUlt { get; private set; }
        /// <summary>Where the running ultimate is aimed (the king's feet, the queen's spot, the rook's wall, the bishop's
        /// feet, the knight's landing) and its way.</summary>
        public Vector3 UltAt { get; private set; }
        public Vector3 UltDir { get; private set; } = Vector3.forward;
        public float UltSize { get; private set; }

        /// <summary>E's why while the clock has not opened it (WhyTexts, appended).</summary>
        public const string EdgeLockedWhy = "아직 잠김 (시간이 되면 열림)";

        /// <summary>The gauge at which Q works: UltReady, TryStartUlt and the HUD's ready look all use this one number, so
        /// the slot never glows before Q works (review #9).</summary>
        public const float UltFull = 99.99f;

        bool ultKey, ultViewRunning;
        // A takeover found an ultimate running that this PC only drew: its call-off is raised on the first host step.
        bool ultEndOwed;
        float ultCooldownLeft, ultCooldownTotal;
        /// <summary>How many times as fast the cooldowns run this step (the awakening; exactly 1 in Classic).</summary>
        float coolRate = 1f;
        readonly HashSet<RagdollPawn> ultHit = new HashSet<RagdollPawn>();

        // The pose's clock, on every PC: the host sets it as it starts one, a client from the UltCast moment (RaiseNet);
        // a deep one's keeps to the deep windups (review2 #12).
        bool ultPoseOn, ultPoseDeep;
        float ultPoseAt;
        Vector3 ultPoseDir = Vector3.forward;
        // How long the raised sword takes to come down and be handed back after the windup (UltBlade).
        const float UltPoseLower = 0.45f;

        // ---------------------------------------------------------------- the contract

        /// <summary>Q pressed (the host's or a client's press, as PressKey/PressEdge). Kept until the next step.</summary>
        public void PressUlt()
        {
            if (SwordReworkNow.Has(SwordFeature.Ultimate)) ultKey = true;
            RaiseKey(KeyUlt);
        }

        /// <summary>The gauge gains this much (UltGauge versions only; ignored otherwise and while running).</summary>
        public void AddUlt(float amount)
        {
            if (amount <= 0f || NetPuppet || !HasUlt || !SwordReworkNow.Has(SwordFeature.UltGauge) || UltStage != SfUlt.None) return;
            UltGauge = Mathf.Min(100f, UltGauge + amount);
        }

        /// <summary>A new round: the gauge empty, nothing running.</summary>
        public void ClearUlt()
        {
            if (UltStage != SfUlt.None) StopUlt(false);
            UltGauge = 0f;
            HoldsUlt = false;
            ultCooldownLeft = ultCooldownTotal = 0f;
            ultKey = ultViewRunning = false;
            ultEndOwed = false;
            ultPoseOn = false;
        }

        /// <summary>A client's copy from the match text: the gauge and whether one runs (for the HUD and the pose).</summary>
        public void ViewUlt(float gauge, bool running)
        {
            if (!NetPuppet) return;   // the host's own numbers are the truth
            UltGauge = Mathf.Clamp(gauge, 0f, 100f);
            ultViewRunning = running;
            if (!running) rushWasSeen = false;
            // A lost end moment must not hold the sword up for ever (the longest ultimate is under 3 s).
            if (!running && ultPoseOn && Time.time - ultPoseAt > 3f) ultPoseOn = false;
        }

        /// <summary>Raises a moment as the skills' own effects do (host; clients get it through LabNetLink).</summary>
        public void RaiseRework(SfFxKind kind, RagdollPawn target, Vector3 at, Vector3 dir, float size, int order = 0)
        {
            Raise(kind, target, at, dir, size, order);
        }

        // ---------------------------------------------------------------- the step (host)

        /// <summary>The gauge or the cooldown, every step of a host-run piece (alive or out of the match).</summary>
        void TickUlt(float dt)
        {
            if (!SwordReworkNow.Has(SwordFeature.Ultimate)) return;
            if (ultEndOwed)
            {
                // The takeover's call-off (AdoptUlt), now that this PC is the host for sure: every screen's lasting pictures
                // of the old host's ultimate go (review2 #10).
                ultEndOwed = false;
                if (Pawn != null) Raise(SfFxKind.UltEnd, null, Pawn.Hips.position, Vector3.forward, 0f, 1);
            }
            if (!HasSkill) { UltGauge = 0f; return; }
            var s = SwordReworkNow.Settings;
            // 2026-12-06 (UltBox): no clock, no gauge, no cooldown - the item held is the whole of it.
            if (s.Has(SwordFeature.UltBox)) { UltGauge = HoldsUlt ? 100f : 0f; return; }
            if (s.Has(SwordFeature.UltGauge))
            {
                if (UltStage == SfUlt.None && SwordReworkNow.Live) UltGauge = Mathf.Min(100f, UltGauge + s.Tune.UltPerSecond * dt);
                return;
            }
            // Without the gauge (Expansion): the clock opens it, then each use has its cooldown (the awakening's rate too:
            // "every cooldown runs faster").
            if (UltStage == SfUlt.None) ultCooldownLeft -= dt * coolRate;
            if (!SwordRework.UltOpen(s, SwordReworkNow.Clock)) UltGauge = 0f;
            else if (ultCooldownLeft <= 0f || ultCooldownTotal <= 0f) UltGauge = 100f;
            else UltGauge = 100f * Mathf.Clamp01(1f - ultCooldownLeft / ultCooldownTotal);
        }

        /// <summary>The ultimate's part of the step; true while one runs (the F skill waits).</summary>
        bool StepUlt(bool press, float dt)
        {
            if (UltStage == SfUlt.None)
            {
                if (SwordReworkNow.Has(SwordFeature.RushUlt)) DropStrayRush();
                if (press) TryStartUlt();
                return UltStage != SfUlt.None;
            }
            UltTime += dt;
            // 2026-12-06 (RushUlt): Pawn Rush's runs on its pawn; Q again is its right click (the queen's sacrifice).
            if (UltRush)
            {
                if (!StepRushUlt(press, dt)) EndUlt();
            }
            else if (UltDeep)
            {
                // Q again while a deep one runs is its second press (the queen's next sword, the rook's pushing wall, the
                // knight's next leap); every press reaches here (the host's, offline, a client's through PressUlt). The
                // light ones have none: there it is dropped.
                if (press) DeepUltAgain();
                if (!StepDeepUlt(dt)) EndUlt();
            }
            else StepLightUlt(dt);
            return UltStage != SfUlt.None;
        }

        void TryStartUlt()
        {
            if (!HasUlt)
            {
                if (!HasSkill && SwordReworkNow.Has(SwordFeature.Ultimate)) Say($"{Pawn.DisplayName}: 폰은 궁극기가 없어요");
                return;
            }
            var s = SwordReworkNow.Settings;
            bool box = s.Has(SwordFeature.UltBox);
            if (!SwordRework.UltOpen(s, SwordReworkNow.Clock)) { Say($"{Pawn.DisplayName}: 궁극기는 {ClockText(s.Tune.UltOpensAt)}에 열려요"); return; }
            if (box ? !HoldsUlt : UltGauge < UltFull)
            {
                if (box) Say($"{Pawn.DisplayName}: 궁극기 아이템이 없어요 (상자를 부숴서 주워요)");
                else if (s.Has(SwordFeature.UltGauge)) Say($"{Pawn.DisplayName}: 궁극기 게이지 {UltGauge:0}%");
                else Say($"{Pawn.DisplayName}: 궁극기 쿨타임 {Mathf.Max(0f, ultCooldownLeft):0.0}초");
                return;
            }
            if (Pawn.State != PawnState.Active) return;
            if (EdgeStage != SfEdge.None || (Stage != SfStage.None && Stage != SfStage.Aim) || ThirdStage != SfThird.None) { Say($"{Pawn.DisplayName}: 다른 스킬을 쓰는 중"); return; }
            if (Stage == SfStage.Aim) Clear();
            ultHit.Clear();
            UltDeep = false;
            UltRush = false;
            if (s.Has(SwordFeature.RushUlt))
            {
                // 2026-12-06: the piece's Pawn Rush ultimate. Spent only once it has really started (StepRushUlt): a press
                // its pawn refuses costs nothing.
                if (!StartRushUlt()) return;
                UltRush = true;
                return;
            }
            if (s.Has(SwordFeature.DeepUlt))
            {
                // JY-sword-rework (round5 intent-3): Expansion plays its deep ones only. One with nowhere to go (the
                // bishop's far mouth, the knight's landing) starts nothing and spends nothing - never Retouch's light one
                // in its place, which would spend the cooldown under the deep one's name on the Q slot.
                if (!StartDeepUlt()) return;
                UltDeep = true;
            }
            else if (!StartLightUlt()) return;
            if (UltStage == SfUlt.None) return;
            SpendUlt();
        }

        /// <summary>Spent as it goes: the item (UltBox), the gauge to nothing, or the cooldown from now.</summary>
        void SpendUlt()
        {
            var s = SwordReworkNow.Settings;
            UltGauge = 0f;
            if (s.Has(SwordFeature.UltBox)) { HoldsUlt = false; return; }
            if (!s.Has(SwordFeature.UltGauge))
            {
                ultCooldownTotal = Mathf.Max(0.1f, s.Tune.UltCooldown);
                ultCooldownLeft = ultCooldownTotal;
            }
        }

        /// <summary>2026-12-06 (UltBox): the match hands this piece a box's item (it walked onto it; F5's panel; F10). False
        /// when it cannot hold one (a pawn, the switch off, already holding, a machine that only sees the fight).</summary>
        public bool GiveUlt()
        {
            if (NetPuppet || !HasUlt || HoldsUlt || !SwordReworkNow.Has(SwordFeature.UltBox)) return false;
            HoldsUlt = true;
            UltGauge = 100f;
            return true;
        }

        /// <summary>Starts the stages and tells everyone (UltCast: at = where it is aimed, dir = its way, size = its size,
        /// order = 0 light, 1 deep). The deep lane's StartDeepUlt calls it too.</summary>
        void BeginUlt(Vector3 at, Vector3 dir, float size, bool deep)
        {
            dir = Flat(dir);
            UltDir = dir.sqrMagnitude > 1e-4f ? dir.normalized : Flat(Pawn.Facing).normalized;
            UltAt = at;
            UltSize = size;
            UltStage = SfUlt.Windup;
            UltTime = 0f;
            // A click cut still going stops (review #4): its blade would sweep on under the ultimate's windup (as BeginKing's).
            if (Fighter != null) Fighter.CancelSwing();
            Pawn.Face(UltDir);
            if (!deep)
            {
                ultPoseOn = true;
                ultPoseDeep = false;
                ultPoseAt = Time.time;
                ultPoseDir = UltDir;
            }
            Raise(SfFxKind.UltCast, null, at, UltDir, size, deep ? 1 : 0);
            Say($"{Pawn.DisplayName}: 궁극기 {(deep ? DeepUltName(Piece) : UltName(Piece))}");
        }

        void UltNext(SfUlt stage)
        {
            UltStage = stage;
            UltTime = 0f;
        }

        /// <summary>The ultimate's own end (UltEnd order 0).</summary>
        void EndUlt()
        {
            Raise(SfFxKind.UltEnd, null, UltAt, UltDir, UltSize, 0);
            DropUlt();
        }

        /// <summary>Called off (knocked down in its windup, out of the match, a host change): what it holds lets go; with
        /// <paramref name="tell"/> everyone's pictures of it go (UltEnd order 1).</summary>
        void StopUlt(bool tell)
        {
            if (UltStage == SfUlt.None) return;
            if (tell) Raise(SfFxKind.UltEnd, null, UltAt, UltDir, UltSize, 1);
            DropUlt();
        }

        void DropUlt()
        {
            if (UltRush) StopRushUlt();
            else if (UltDeep) StopDeepUlt();
            else DropLightUlt();
            UltStage = SfUlt.None;
            UltTime = 0f;
            UltDeep = false;
            UltRush = false;
            ultPoseOn = false;
            ultHit.Clear();
        }

        /// <summary>Called off in its windup: the gauge (or the cooldown) given back - nothing came of it.</summary>
        void RefundUlt()
        {
            if (SwordReworkNow.Has(SwordFeature.UltBox)) { HoldsUlt = HasUlt; UltGauge = HoldsUlt ? 100f : 0f; }
            else if (SwordReworkNow.Has(SwordFeature.UltGauge)) UltGauge = 100f;
            else ultCooldownLeft = 0f;
        }

        /// <summary>Development (F10, ClearCooldowns): ready now.</summary>
        void FillUlt()
        {
            if (!HasUlt) return;
            ultCooldownLeft = 0f;
            if (SwordReworkNow.Has(SwordFeature.UltGauge)) UltGauge = 100f;
            if (SwordReworkNow.Has(SwordFeature.UltBox)) { HoldsUlt = true; UltGauge = 100f; }   // F10: an item each
        }

        /// <summary>This PC becomes the host: nothing of an ultimate was running here (a client runs none); Expansion's
        /// cooldown comes back from the gauge the old host sent. One the old host was running is called off on every
        /// screen: its walls, portals and aura had bodies only there (review2 #10; raised on the first host step, TickUlt,
        /// not in the middle of the takeover).</summary>
        void AdoptUlt()
        {
            ultEndOwed = ultViewRunning || rushWasSeen || UltStage != SfUlt.None;
            rushWasSeen = false;
            UltStage = SfUlt.None;
            UltTime = 0f;
            UltDeep = false;
            UltRush = false;
            ultViewRunning = false;
            ultPoseOn = false;
            ultHit.Clear();
            var s = SwordReworkNow.Settings;
            // 2026-12-06 (UltBox): an item the old host said this piece held (the text's 100) is held here now.
            if (s.Has(SwordFeature.UltBox)) { HoldsUlt = HasUlt && UltGauge >= UltFull; return; }
            if (!HasUlt || s.Has(SwordFeature.UltGauge)) return;
            ultCooldownTotal = Mathf.Max(0.1f, s.Tune.UltCooldown);
            ultCooldownLeft = SwordRework.UltOpen(s, SwordReworkNow.Clock) ? ultCooldownTotal * (1f - Mathf.Clamp01(UltGauge / 100f)) : 0f;
        }

        /// <summary>What the match hands the sword while the ultimate runs: no cut, no sprint, rooted in its windup (and the
        /// knight through its leap: the flight carries it). The deep ones last 6-8 s and say their own (DeepUltFilter).</summary>
        PawnInput UltFilter(PawnInput raw)
        {
            if (UltRush) return RushUltFilter(raw);
            if (UltDeep) return DeepUltFilter(raw);
            raw.shove = raw.shoveHeld = false;
            raw.sprint = false;
            if (UltStage == SfUlt.Windup || (UltStage == SfUlt.Go && Piece == PieceKind.Knight))
            {
                raw.move = Vector3.zero;
                raw.jump = false;
            }
            return raw;
        }

        // ---------------------------------------------------------------- the pose (every PC)

        /// <summary>A client: the ultimate's moments start and end its pose (the host's clock stays the host's).</summary>
        internal void NoteUltMoment(SfFxEvent e)
        {
            if (!NetPuppet) return;
            if (e.kind == SfFxKind.UltCast)
            {
                ultViewRunning = true;
                ultEndOwed = false;
                // The deep ones too, here and not in the effects (a PC may run without them: review2 #12), timed with
                // their own windups (order 1 = deep).
                ultPoseOn = true;
                ultPoseDeep = e.order == 1;
                ultPoseAt = Time.time;
                Vector3 d = Flat(e.dir);
                ultPoseDir = d.sqrMagnitude > 1e-4f ? d.normalized : Vector3.forward;
            }
            else if (e.kind == SfFxKind.UltEnd)
            {
                ultViewRunning = false;
                ultPoseOn = false;
            }
        }

        /// <summary>The windup the pose keys on: the light one's, or the deep one's (SwordFightSkills.UltDeep.cs).</summary>
        float UltPoseWind() => ultPoseDeep ? DeepUltWindup(Piece) : UltWindup(Piece);

        /// <summary>The cast's raised-sword pose still holds the blade (exactly while UltBlade gives one).</summary>
        bool UltPoseHolds => ultPoseOn && Time.time - ultPoseAt <= UltPoseWind() + UltPoseLower;

        /// <summary>The sword raised high through the windup, then brought down ahead as it goes; the match's own after.</summary>
        Vector3? UltBlade()
        {
            float t = Time.time - ultPoseAt, wind = UltPoseWind();
            if (t > wind + UltPoseLower) return null;
            Vector3 f = ultPoseDir, side = Vector3.Cross(Vector3.up, f);
            Vector3 high = (Vector3.up * 0.95f - f * 0.18f + side * 0.12f).normalized;
            if (t < wind)
            {
                Vector3 from = Fighter != null ? Fighter.HomeBlade : f;
                return Vector3.Slerp(from, high, Smooth(t / 0.15f));
            }
            Vector3 low = (f * 0.9f - Vector3.up * 0.4f).normalized;
            return Vector3.Slerp(high, low, Smooth((t - wind) / 0.12f));
        }

        // ---------------------------------------------------------------- small things

        static string ClockText(double seconds)
        {
            int s = Mathf.Max(0, Mathf.RoundToInt((float)seconds));
            return $"{s / 60}:{s % 60:00}";
        }
    }
}
