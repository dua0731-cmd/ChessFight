using System.Collections.Generic;
using ChessFight.Game;
using ChessFight.Network;
using UnityEngine;
using Kit = ChessFight.RagdollLab.SkillInkKit;
using Random = UnityEngine.Random;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// Pawn Rush's first fun test (12-05): 175 핀!'s rubber pin on every screen, from the host's moments (SkillFxKind.JyBeam
    /// with the counts PawnRushFunNumbers.PinStuck / PinSnap / PinPop - RagdollPawn.FunNumbers.cs raises them), and a light
    /// line on the floor along the shot while the bishop winds up (the beam's own count 0, this PC's switch and knob on).
    ///
    ///   핀!     "핀!", the safety pin stuck upright in the floor where the one caught stood, a pink band from its clasp to
    ///           the hips, stretching thin as it runs; gone with the pin (this PC sees the hindrance end) or a moment below
    ///   띠용!   the band whips back into the pin, "띠용!" and a wobbly "wah"
    ///   뽁      the pin pops up out of the floor, spinning, in a puff of steel; "뽁!"
    /// Off (or an older host), nothing here draws: the beam's moments go on to JyBeamFx as before.
    /// </summary>
    public partial class PawnRushSkillFx
    {
        sealed class FunPinLook
        {
            public int end;   // 0 still on; PinSnap or PinPop: how it went
            public float endAt, off;   // (off: how long this PC has seen it not pinned)
        }

        readonly Dictionary<RagdollPawn, FunPinLook> funPins = new Dictionary<RagdollPawn, FunPinLook>();
        static readonly RaycastHit[] funBeamHits = new RaycastHit[24];

        /// <summary>The fun test's part of 핀!'s moments (JyBeamFx asks first): true when it drew the moment (the rubber
        /// pin's own counts); false: JyBeamFx draws it as before (count 0 gets the floor line here as well).</summary>
        bool FunBeamFx(SkillFxEvent e, float lvl)
        {
            switch (e.count)
            {
                case 0:
                    if (PawnRushFunNumbers.PinOn) FunBeamLine(e);
                    return false;   // (the white point on the staff and the "삐—" as before)
                case PawnRushFunNumbers.PinStuck:
                    FunPinStuck(e, lvl);
                    return true;
                case PawnRushFunNumbers.PinSnap:
                {
                    var who = e.target;
                    if (who != null && funPins.TryGetValue(who, out var look) && look.end == 0)
                    {
                        look.end = PawnRushFunNumbers.PinSnap;
                        look.endAt = Clock;
                    }
                    JyWord("띠용!", e.at + Vector3.up * 0.2f, JyWordGold, who);
                    UltClip(UltClipId.Wah, 0.8f * lvl, 1.5f);
                    UltClip(UltClipId.Tap, 0.6f * lvl, 0.9f, 0.12f);
                    return true;
                }
                case PawnRushFunNumbers.PinPop:
                {
                    var who = e.target;
                    if (who != null && funPins.TryGetValue(who, out var look) && look.end == 0)
                    {
                        look.end = PawnRushFunNumbers.PinPop;
                        look.endAt = Clock;
                    }
                    Vector3 spot = Ground(e.at);
                    CmPoof(spot + Vector3.up * 0.2f, CmSteel, 3, 0.3f, 0.14f, 0.3f, 0.3f);
                    JyWord("뽁!", spot + Vector3.up * 0.5f, JyWordWhite);
                    UltClip(UltClipId.Tap, 0.6f * lvl, 1.8f);
                    return true;
                }
            }
            return false;
        }

        /// <summary>The wind-up: a faint gold line on the floor where the beam will go, growing out from the bishop and
        /// turning as it turns (the host aims it until the shot), stopped by a wall as the beam is.</summary>
        void FunBeamLine(SkillFxEvent e)
        {
            var by = e.by;
            if (by == null || kit == null) return;
            var s = Params;
            float prep = Mathf.Max(0.05f, e.size);
            float range = s != null ? s.jyBeamRange : 12f;
            float wide = Mathf.Max(0.2f, s != null ? s.jyBeamWide : PawnRushFunNumbers.BeamWide);
            Vector3 aim0 = FlatDirOr(new Vector3(e.dir.x, 0f, e.dir.z));
            Vector3 face0 = FlatDir(by.Facing);
            var line = new Kit.Strip(kit, CmGold) { core = TeamCore(by, Color.white), coreShare = 0.25f, inkShare = 0.08f };
            var pts = new List<Vector3>(48);
            var f = kit.Run(prep + 0.05f, (fx, d) =>
            {
                if (by == null) return false;
                float turn = Vector3.SignedAngle(face0, FlatDir(by.Facing), Vector3.up);
                Vector3 dir = Quaternion.AngleAxis(turn, Vector3.up) * aim0;
                Vector3 from = ChestOf(by) + Vector3.up * 0.25f + dir * 0.35f;
                float len = FunBeamReach(from, dir, range) * Kit.EaseOut(Mathf.Clamp01(fx.age / (prep * 0.5f)));
                int n = Mathf.Clamp(Mathf.CeilToInt(len / 0.5f), 1, 40);
                pts.Clear();
                for (int i = 0; i <= n; i++) pts.Add(Ground(from + dir * (len * i / n)) + Vector3.up * 0.04f);
                line.Build(pts, i => wide, kit.Eye, true);
                line.fade = 0.35f + 0.3f * Mathf.Clamp01(fx.age / prep) + 0.1f * Mathf.Sin(fx.age * 40f);
                line.Apply();
                return true;
            });
            f.strips.Add(line);
        }

        /// <summary>How far the beam would go before a wall (pieces and moving bodies do not stop it), as the host's
        /// JyBeamLength reckons it.</summary>
        static float FunBeamReach(Vector3 from, Vector3 dir, float range)
        {
            int n = Physics.RaycastNonAlloc(from, dir, funBeamHits, range, ~0, QueryTriggerInteraction.Ignore);
            float best = range;
            for (int i = 0; i < n; i++)
            {
                var h = funBeamHits[i];
                if (h.collider == null || h.collider.GetComponentInParent<RagdollPawn>() != null) continue;
                var rb = h.collider.attachedRigidbody;
                if (rb != null && !rb.isKinematic) continue;
                if (h.distance < best) best = h.distance;
            }
            return Mathf.Max(0.5f, best);
        }

        /// <summary>Caught: "핀!", the pin stuck in the floor where it stood and the band to its hips while this PC sees it
        /// pinned (a grace at the start, the moment may come before the state), until it snaps or pops.</summary>
        void FunPinStuck(SkillFxEvent e, float lvl)
        {
            var who = e.target;
            if (who == null || kit == null) return;
            if (funPins.TryGetValue(who, out var old) && old.end == 0)
            {
                old.end = PawnRushFunNumbers.PinPop;
                old.endAt = Clock;
            }
            var look = new FunPinLook();
            funPins[who] = look;
            float seconds = Mathf.Max(0.3f, e.size);
            Vector3 dir = FlatDirOr(new Vector3(e.dir.x, 0f, e.dir.z)), spot = Ground(e.at);
            var stuck = CmProp(S4cPinMesh(), CmSteel, "Rubber pin", 0.016f);
            var clasp = CmProp(S4cClaspMesh(), CmGold, "Rubber pin clasp", 0.014f);
            var band = new Kit.Strip(kit, CmBump) { core = CmBump.light, coreShare = 0.3f, inkShare = 0.3f };
            var pts = new List<Vector3>(9);
            JyWord("핀!", ChestOf(who), JyWordWhite, who);
            CmFlash(spot + Vector3.up * 0.2f, 0.35f, 7);
            UltClip(UltClipId.Tap, 0.9f * lvl, 1.2f);
            UltClip(UltClipId.Tock, 0.5f * lvl, 1.6f);
            float spin = Random.Range(0f, 360f);
            var f = kit.Run(seconds + 1.5f, (fx, d) =>
            {
                // Over: the pin's own moment, this PC no longer seeing it pinned (for 0.2 s after a grace: the state and the
                // moment may come in either order), or long past its time.
                look.off = who != null && who.CurrentCc != Cc4.Pinned ? look.off + d : 0f;
                if (look.end == 0 && (who == null || fx.age > seconds + 0.4f || fx.age > 0.3f && look.off > 0.2f))
                {
                    look.end = PawnRushFunNumbers.PinPop;
                    look.endAt = Clock;
                }
                float gone = look.end == 0 ? 0f : Clock - look.endAt;
                float outk = Mathf.Clamp01(gone / 0.35f);
                if (look.end != 0 && outk >= 1f)
                {
                    if (who != null && funPins.TryGetValue(who, out var now) && now == look) funPins.Remove(who);
                    return false;
                }
                // Upright in the floor, its clasp up, wobbling as the band pulls; popping out it flies up spinning.
                float k = PinSize * Kit.EaseOutBack(Mathf.Clamp01(fx.age / 0.15f)) * (look.end == PawnRushFunNumbers.PinPop ? 1f - 0.6f * outk : 1f - outk);
                Quaternion stab = Quaternion.LookRotation(Vector3.up * 0.9f - dir * 0.3f, dir) * Quaternion.Euler(6f * Mathf.Sin(fx.age * 14f), 0f, 0f);
                Vector3 at = spot + Vector3.up * 0.05f;
                if (look.end == PawnRushFunNumbers.PinPop)
                {
                    stab = Quaternion.AngleAxis(spin + gone * 1080f, Vector3.up) * stab;
                    at += Vector3.up * (1.2f * Kit.EaseOut(outk));
                }
                Vector3 top = at + stab * new Vector3(0f, 0f, 0.24f * k);
                CmPlace(stuck, at, stab, Vector3.one * Mathf.Max(0.02f, k));
                CmPlace(clasp, top, stab, Vector3.one * Mathf.Max(0.02f, k));
                if (who == null || look.end == PawnRushFunNumbers.PinPop)
                {
                    band.Hide();
                    return true;
                }
                // The band: from the clasp to the hips; snapping, it whips back into the clasp in 0.15 s.
                Vector3 a = top, b = who.Hips.position;
                if (look.end == PawnRushFunNumbers.PinSnap) b = Vector3.Lerp(b, a, Kit.EaseOut(Mathf.Clamp01(gone / 0.15f)));
                float stretch = (b - a).magnitude;
                pts.Clear();
                for (int i = 0; i <= 8; i++)
                {
                    float t = i / 8f;
                    pts.Add(Vector3.Lerp(a, b, t) + Vector3.down * (0.2f * Mathf.Sin(t * Mathf.PI) * Mathf.Clamp01(1.5f - stretch * 0.5f)));
                }
                band.Build(pts, i => Mathf.Lerp(0.09f, 0.035f, Mathf.Clamp01(stretch / 3f)), kit.Eye);
                band.fade = 1f - outk;
                band.Apply();
                return true;
            });
            f.props.Add(stuck);
            f.props.Add(clasp);
            f.strips.Add(band);
        }
    }
}
