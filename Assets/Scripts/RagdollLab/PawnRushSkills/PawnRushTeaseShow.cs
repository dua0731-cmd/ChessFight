using System;
using System.Collections.Generic;
using ChessFight.Game;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// The tease loop's tease on every PC (놀림 고리 1, part B; PawnRushTease.Tease.cs, RagdollPawn.Tease.cs; spec
    /// 요청_놀림고리.md 2절, 3절): each Tease moment 2-4 the host raised (here at once offline and on the host, a client as its
    /// playback reaches it) is written into PawnRushTease for the screen's own HUD (PawnRushTeaseHud: the victim's screen,
    /// the reply on the blamer's screen edge, the key hints), then drawn over the teaser's head (PawnRushSkillFx.TeaseBubble,
    /// the round's skill effects) with a short sound of its piece's emote set for that mood - 3D at the head, as the
    /// emotes' own sounds (3 m full, gone at 28 m, the effects volume). This screen leaves out the teases its player chose
    /// not to see (settings → 다른 사람의 놀림: everyone's, my team's, none; PawnRushTease.Shows); its own always show.
    ///
    /// On the PC that decides the revenges (offline that PC, online the host) it also gives the avenger its own joy
    /// right after a revenge (RagdollPawn.TeaseJoy), one frame later so that moment follows the revenge's.
    ///
    /// Made by PawnRushBlame beside it (not with -noTease). Not seen in Unity yet.
    /// </summary>
    public sealed class PawnRushTeaseShow : MonoBehaviour
    {
        const int Voices = 6;

        AudioSource[] voices;
        int nextVoice, warnings;
        readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        readonly List<RagdollPawn> joys = new List<RagdollPawn>(4);
        PawnRushSkillFx fx;

        void OnEnable() => RagdollPawn.SkillFx += OnFx;

        void OnDisable()
        {
            RagdollPawn.SkillFx -= OnFx;
            joys.Clear();
        }

        void OnFx(SkillFxEvent e)
        {
            if (e.kind != SkillFxKind.Tease || e.by == null || !PawnRushTease.Enabled) return;
            int moment = e.count & 7;
            try
            {
                // A revenge on the PC that decided it (its pieces are not puppets there): the avenger's joy follows.
                if (moment == PawnRushBlame.MomentRevenge)
                {
                    if (!e.by.NetworkPuppet && PawnRushTease.RevengeJoy && !joys.Contains(e.by)) joys.Add(e.by);
                    return;
                }
                if (moment >= PawnRushTease.MomentTease && moment <= PawnRushTease.MomentSticker) Heard(e, moment);
            }
            catch (Exception ex)
            {
                if (warnings++ < 3) Debug.LogWarning("[ChessFight] 놀림 고리: a tease could not be shown (the game is not affected): " + ex);
            }
        }

        void Update()
        {
            // (for the HUD, which cannot see the pieces: whose screen this is)
            var me = PawnRushTease.Enabled && ChessFight.Gameplay.CourseSkills.SkillTree ? PawnRushBlame.Self : null;
            PawnRushTease.SelfPawn = me != null ? me.gameObject : null;
            PawnRushTease.SelfTeam = me != null ? me.Team : -1;
            if (joys.Count == 0) return;
            for (int i = 0; i < joys.Count; i++)
                if (joys[i] != null) joys[i].TeaseJoy();
            joys.Clear();
        }

        void Heard(SkillFxEvent e, int moment)
        {
            PawnRushTease.Unpack(e.count, out _, out int mood, out bool small, out bool paid);
            var by = e.by;
            var note = new PawnRushTease.TeaseNote
            {
                By = by.gameObject, On = e.target != null ? e.target.gameObject : null,
                ByName = by.DisplayName, ByPiece = by.Piece, ByTeam = by.Team,
                Moment = moment, Mood = mood, Small = small, Paid = paid, At = Time.time,
            };
            PawnRushTease.HeardTease(note);
            var me = PawnRushBlame.Self;
            if (!PawnRushTease.Shows(note.By, note.ByTeam, me != null ? me.gameObject : null, me != null ? me.Team : -1)) return;
            var effects = Fx();
            if (effects != null)
                effects.TeaseBubble(by, Loc.T(note.Word), PawnRushTease.Ink(mood), PawnRushTease.TeaseSeconds, small ? PawnRushTease.RepeatScale : 1f);
            var head = by.bodies[(int)BodyId.Head];
            Sound(PawnRushTease.Sound(by.Piece, mood), head != null ? head.position : e.at);
        }

        // The round's skill effects (PawnRushCourseSkills), whose speech bubble the picture borrows.
        PawnRushSkillFx Fx()
        {
            if (fx != null) return fx;
            var course = PawnRushCourseSkills.Current;
            fx = course != null ? course.GetComponent<PawnRushSkillFx>() : null;
            return fx;
        }

        void Sound(string name, Vector3 at)
        {
            if (string.IsNullOrEmpty(name)) return;
            if (!clips.TryGetValue(name, out var clip))
                clips[name] = clip = Resources.Load<AudioClip>("Emotes/Sfx/" + name);
            if (clip == null) return;
            if (voices == null)
            {
                voices = new AudioSource[Voices];
                for (int i = 0; i < Voices; i++)
                {
                    var holder = new GameObject("Tease voice " + i);
                    holder.transform.SetParent(transform, false);
                    var a = voices[i] = holder.AddComponent<AudioSource>();
                    a.playOnAwake = false;
                    a.spatialBlend = 1f;
                    a.dopplerLevel = 0f;
                    a.rolloffMode = AudioRolloffMode.Linear;
                    a.minDistance = 3f;
                    a.maxDistance = 28f;
                }
            }
            var voice = voices[nextVoice++ % Voices];
            voice.transform.position = at;
            voice.volume = Mathf.Clamp01(0.7f * GameSettings.Effects);
            voice.clip = clip;
            voice.Play();
        }
    }
}
