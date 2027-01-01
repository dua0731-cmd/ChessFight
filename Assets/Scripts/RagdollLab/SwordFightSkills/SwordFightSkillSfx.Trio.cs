using System.Collections.Generic;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// 2026-12-31 (개편판, SwordFeature.Third): the sounds of the seven new skills, each picked by the user by number on the
    /// listening page (ArtSource/SwordFight/ReworkSfx: recipe.py is what was picked, export.py makes these clips of it). 왕명 ·
    /// 달빛 행마 · 그림자 비숍 · 왕관 검진 · 장미 사슬검 are number 1, 성채검 is number 2, 암전 is number 1.
    /// Most play from their moment, named after it, as every other skill's. Here is what a moment cannot do:
    /// - a sound that leads up to its moment, and the parts of the rook's sword shutting one by one, start from the skill's own
    ///   clock (<see cref="Due"/>), so each lands on what is seen;
    /// - what lasts as long as a state does (under the board, inside the dark, the swords of the crown going round) is a loop
    ///   that fades in and out with it (<see cref="StepBed"/>);
    /// - a skill cut short takes its long sounds with it (<see cref="CutEdge"/>).
    /// All of it is read from states every PC has (SwordFightSkills.Net.cs), so nothing goes on the wire for it.
    /// </summary>
    public partial class SwordFightSkillSfx
    {
        const string DarkBed = "QueenDarkHold", CrownBed = "QueenCrownTurn", ShadeBed = "BishopShadeUnder";

        /// <summary>The clips that go round without a seam: used as they are (Prepare).</summary>
        static readonly HashSet<string> Loops = new HashSet<string> { DarkBed, CrownBed, ShadeBed };

        /// <summary>The new skills' clips are matched this much louder than the others (dB; 2027-01-01, the user: they are too quiet). Their
        /// peaks are held down for it as they are made (export.py), so none of it is lost to the peak limit.</summary>
        const float NewHot = 4f;
        static readonly string[] NewSkills = { "Third", "KingDecree", "RookKeep", "KnightMoon", "BishopShade", "QueenChain", "QueenCrown", "QueenDark" };
        static bool OfNewSkill(string clip)
        {
            foreach (var s in NewSkills) if (clip.StartsWith(s, System.StringComparison.Ordinal)) return true;
            return false;
        }

        static readonly string[] RookParts = { "RookKeepPart1", "RookKeepPart2", "RookKeepPart3", "RookKeepPart4", "RookKeepPart5", "RookKeepPart6", "RookKeepDone" };

        /// <summary>From a clip's first sound to its loudest point (s): it starts this long before what it belongs to.</summary>
        static readonly float[] RookLead = { 0.033f, 0.030f, 0.040f, 0.024f, 0.020f, 0.032f, 0.032f };
        const float StrikeLead = 0.034f, RiseLead = 0.11f, MoonCutLead = 0.044f, ShadeRiseLead = 0.040f, ChainHitLead = 0.054f;

        /// <summary>A sound more than this late (s) is left out: a screen that comes in half way does not hear it all at once.</summary>
        const float TooLate = 0.15f;

        /// <summary>One piece's skills as they were a frame ago, and what of theirs has started.</summary>
        sealed class Heed
        {
            public SfThird stage;
            public string detail = "";
            public int parts;
            public bool fell;
            public readonly Dictionary<string, float> started = new Dictionary<string, float>();
        }

        sealed class Bed
        {
            public AudioSource source;
            public Sound sound;
            public string name;
            public SwordFightSkills by;
            public float level;
            public bool on;
        }

        readonly Dictionary<SwordFightSkills, Heed> heeds = new Dictionary<SwordFightSkills, Heed>();
        readonly List<Bed> beds = new List<Bed>();
        readonly List<SwordFightSkills> gone = new List<SwordFightSkills>();
        Transform bedHolder;

        Heed HeedOf(SwordFightSkills s)
        {
            if (!heeds.TryGetValue(s, out var h)) heeds[s] = h = new Heed();
            return h;
        }

        /// <summary>A sound either its moment or the skill's clock starts, whichever comes first: true the first time.</summary>
        bool Once(SwordFightSkills by, string name)
        {
            if (by == null) return true;
            var h = HeedOf(by);
            float now = Time.unscaledTime;
            if (h.started.TryGetValue(name, out float at) && now - at < 1f) return false;
            h.started[name] = now;
            return true;
        }

        void Due(SwordFightSkills s, string name, Vector3 at, float time, float when)
        {
            if (time >= when && time - when < TooLate && Once(s, name)) Play(name, at, s);
        }

        /// <summary>The moments of the new skills whose sound is not simply their own clip; true when it is dealt with.</summary>
        bool OnTrioFx(SfFxEvent e)
        {
            switch (e.kind)
            {
                case SfFxKind.Interrupted:
                    if (e.by != null && SwordReworkNow.Has(SwordFeature.Third)) CutEdge(e.by);
                    return false;
                case SfFxKind.KnightMoonHop:
                    // The three moves climb.
                    Play("KnightMoonHop", e.at, e.by, 1f + 0.12f * Mathf.Clamp(e.order, 0, 4));
                    return true;
                case SfFxKind.RookKeepHit:
                    // (2027-01-01) Its own blow, stone on wood; the next ones of the same sweep a little lower and quieter, so three in a row are not one clip stuttering.
                    Play("RookKeepHit", e.at, e.by, 1f - 0.05f * Mathf.Clamp(e.order, 0, 3), e.order > 0 ? 0.85f : 1f);
                    return true;
                case SfFxKind.KingDecreeStrike: case SfFxKind.KnightMoonCut: case SfFxKind.BishopShadeRise: case SfFxKind.QueenChainHit:
                    if (Once(e.by, e.kind.ToString())) Play(e.kind.ToString(), e.at, e.by);
                    return true;
            }
            return false;
        }

        void StepTrio()
        {
            bool runs = sound && SwordReworkNow.Has(SwordFeature.Third);
            foreach (var b in beds) b.on = false;
            if (runs)
            {
                foreach (var s in SwordFightSkills.All)
                {
                    if (s == null || s.Pawn == null) continue;
                    HeedThird(s, HeedOf(s));
                    Vector3 at = s.Pawn.Hips.position;
                    if (s.DarkOn) StepBed(DarkBed, s, s.EdgeAt, Viewer(s.Pawn) || InDark(s));
                    if (s.CrownUp && s.StageTime > 0.3f) StepBed(CrownBed, s, at, Viewer(s.Pawn));
                    if (s.ShadeBelow) StepBed(ShadeBed, s, s.ThirdAt, Viewer(s.Pawn));
                }
                if (heeds.Count > SwordFightSkills.All.Count)
                {
                    gone.Clear();
                    foreach (var s in heeds.Keys) if (s == null || !SwordFightSkills.All.Contains(s)) gone.Add(s);
                    foreach (var s in gone) heeds.Remove(s);
                }
            }
            FadeBeds();
        }

        /// <summary>This screen's own player is shut in <paramref name="queen"/>'s dark.</summary>
        static bool InDark(SwordFightSkills queen)
        {
            var me = ViewerPawn;
            if (me == null) return false;
            foreach (var s in SwordFightSkills.All) if (s != null && s.Pawn == me) return queen.DarkTakes(s, true);
            return false;
        }

        void HeedThird(SwordFightSkills s, Heed h)
        {
            var T = SwordFightSkills.Third;
            var stage = s.ThirdStage;
            string detail = s.ThirdDetail ?? "";
            float t = s.ThirdTime;
            Vector3 at = s.Pawn.Hips.position;
            switch (s.Piece)
            {
                case PieceKind.King:
                    if (stage == SfThird.Windup) Due(s, "KingDecreeStrike", at, t, T.kingWindup - StrikeLead);
                    break;
                case PieceKind.Rook:
                    if (stage == SfThird.Windup)
                    {
                        if (h.stage != stage) { h.parts = 0; h.fell = false; }
                        float pace = T.rookWindup / 1.5f;
                        while (h.parts < RookParts.Length && t >= SwordFightSkills.RookBeats[h.parts].at * pace - RookLead[h.parts])
                        {
                            if (t - SwordFightSkills.RookBeats[h.parts].at * pace < TooLate) Play(RookParts[h.parts], at, s);
                            h.parts++;
                        }
                    }
                    else
                    {
                        // It comes apart once the sweep is through, or is blown apart if he is struck out of it before.
                        bool through = stage == SfThird.Recovery && t >= 0.2f;
                        bool struck = stage == SfThird.None;
                        if (!h.fell && h.parts > 0 && (through || struck)) { h.fell = true; h.parts = 0; Play("RookKeepFall", at, s); }
                    }
                    break;
                case PieceKind.Knight:
                    if (stage != SfThird.Active) break;
                    if (detail == SwordFightSkills.ThirdHopsText) Due(s, "KnightMoonRise", at, t, T.knightHops * T.knightHopTime - RiseLead);
                    else if (detail == SwordFightSkills.ThirdTrailText)
                    {
                        Due(s, "KnightMoonRise", at, t, 0f);
                        Due(s, "KnightMoonCut", at, t, T.knightLinger - MoonCutLead);
                    }
                    break;
                case PieceKind.Bishop:
                    if (stage == SfThird.Active && detail == SwordFightSkills.ThirdLockText) Due(s, "BishopShadeRise", s.ThirdAt, t, T.bishopLock - ShadeRiseLead);
                    if (stage == SfThird.Recovery && detail == SwordFightSkills.ThirdRecoverText && h.detail == SwordFightSkills.ThirdRiseText) Play("BishopShadeLand", at, s);
                    break;
                case PieceKind.Queen:
                    if (stage == SfThird.Active && detail == SwordFightSkills.ThirdPullText) Due(s, "QueenChainHit", at, t, T.queenBind + T.queenPull - ChainHitLead);
                    break;
            }
            h.stage = stage;
            h.detail = detail;
        }

        // ---------------------------------------------------------------- the loops

        const float BedIn = 0.15f, BedOut = 0.2f;

        void StepBed(string name, SwordFightSkills by, Vector3 at, bool mine)
        {
            if (!sounds.TryGetValue(name, out var s)) return;
            Bed bed = null;
            foreach (var b in beds) if (b.by == by && b.name == name) { bed = b; break; }
            if (bed == null)
            {
                foreach (var b in beds) if (!b.source.isPlaying && !b.on) { bed = b; break; }
                if (bed == null)
                {
                    if (bedHolder == null)
                    {
                        bedHolder = new GameObject("Sword Fight skill loops").transform;
                        bedHolder.SetParent(transform, false);
                    }
                    bed = new Bed { source = bedHolder.gameObject.AddComponent<AudioSource>() };
                    bed.source.playOnAwake = false;
                    bed.source.spatialBlend = 0f;
                    bed.source.loop = true;
                    beds.Add(bed);
                }
                bed.by = by;
                bed.name = name;
                bed.sound = s;
                bed.level = 0f;
                bed.source.clip = s.clip;
                bed.source.volume = 0f;
                bed.source.Play();
                Count[name] = Count.TryGetValue(name, out int n) ? n + 1 : 1;
                Played?.Invoke(s, BedGain(bed, at, mine), Pan(at));
            }
            bed.on = true;
            bed.level = Mathf.MoveTowards(bed.level, 1f, Time.unscaledDeltaTime / BedIn);
            bed.source.volume = BedGain(bed, at, mine) * bed.level;
            bed.source.panStereo = Pan(at);
        }

        float BedGain(Bed b, Vector3 at, bool mine) =>
            Mathf.Clamp01(volume * (Level.TryGetValue(b.name, out float l) ? l : 1f) * ChessFight.Game.GameSettings.Effects * Heard(at, mine));

        void FadeBeds()
        {
            foreach (var b in beds)
            {
                if (b.on || b.sound == null) continue;
                float was = b.level;
                b.level = Mathf.MoveTowards(b.level, 0f, Time.unscaledDeltaTime / BedOut);
                b.source.volume = was > 0f ? b.source.volume * (b.level / was) : 0f;
                if (b.level > 0f) continue;
                b.source.Stop();
                Cut?.Invoke(b.sound, CutFade);
                b.by = null;
                b.name = null;
                b.sound = null;
            }
        }
    }
}
