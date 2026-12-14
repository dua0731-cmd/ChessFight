using ChessFight.Game;
using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// The tease loop's tease, decided (놀림 고리 1, part B; PawnRushTease.Tease.cs; spec 폰러쉬-스킬-재미_12-05/04_구현/요청_놀림고리.md
    /// 2절, 3절): on the PC that simulates the piece (offline that PC, online the host - a client's own piece asks it with
    /// the emote ask, as an emote), in a Pawn Rush round only (CourseSkills.SkillTree).
    ///
    ///   the 메롱 key (C, PawnRushTease.Ask)   at any time - running, jumping, down, falling, in the water, under the
    ///                                         promotion cards; the mood follows the last TeaseContext (3 s): an enemy
    ///                                         this piece was just blamed for (taunt; joy "갚았다!" if it was a revenge,
    ///                                         PawnRushBlame), the enemy just blamed for this piece (rage, then dismay on
    ///                                         the next press, back and forth while the replies follow each other), else
    ///                                         the basic one
    ///   an emote key that cannot start       (RagdollPawn.PlayEmote: on the move, in the air, down) that key's mood
    ///   a revenge                            the avenger's own joy, by itself (PawnRushTeaseShow; no wait, no price)
    ///
    /// One a piece in TeaseEvery (3 s); the same piece teased again within RepeatSeconds (10 s) is a half-size picture. It
    /// goes out as a SkillFxKind.Tease moment (by: this piece; target: the one it is at, or none; at: its head) that every
    /// PC draws. The body is never stopped or moved, and nothing is given: only the price, 우쭐 - while its own picture is
    /// up the pushes it takes are PawnRushTease.TeaseKnockbackMul times as strong (1 = off, the default), here on the
    /// simulating PC only (PushScale).
    ///
    /// A fall is blamed only when a fall rule fires (about 1.3 s of free fall), so the key pressed as the enemy goes over
    /// the edge finds no blame yet: that plain press is pressed again by itself when a blame on this piece follows within
    /// PawnRushTease.TeaseLate (TeaseLate, called by PawnRushBlame), past the wait.
    /// </summary>
    public partial class RagdollPawn
    {
        // The simulating PC's own record of this piece's teases (never sent; a new host starts them afresh).
        float teaseAt = -100f, teaseUpUntil = -100f, teaseTargetAt = -100f, replyFor = -1f, plainAt = -100f;
        RagdollPawn teaseTarget;
        int replyMood = -1;

        static bool TeaseRound => PawnRushTease.Enabled && CourseSkills.SkillTree;

        /// <summary>우쭐 (PushScale): the pushes this piece takes while its own tease picture is up, else 1.</summary>
        float TeasePushScale => teaseUpUntil > Time.time && PawnRushTease.Enabled ? Mathf.Max(0f, PawnRushTease.TeaseKnockbackMul) : 1f;

        /// <summary>The tease key (C): a picture over the head whose mood the moment picks. False outside a round, with the
        /// loop or its key off, on a copy another PC simulates, or within TeaseEvery of the last one.</summary>
        bool PlayTease()
        {
            if (NetworkPuppet || !TeaseRound || !PawnRushTease.TeaseKey || !EmoteSlots.HasEmotes(piece)) return false;
            if (Time.time - teaseAt < PawnRushTease.TeaseEvery) return false;
            Tease(false);
            return true;
        }

        /// <summary>PawnRushBlame's, right after it raised a fall's blame naming this piece (either side): a plain press of
        /// the tease key within PawnRushTease.TeaseLate before it (nothing to tease about yet - the enemy still in the air)
        /// is pressed again now, past the wait, with the mood the blame gives.</summary>
        internal void TeaseLate()
        {
            if (NetworkPuppet || !TeaseRound || !PawnRushTease.TeaseKey || !EmoteSlots.HasEmotes(piece)) return;
            if (Time.time - plainAt > PawnRushTease.TeaseLate) return;
            plainAt = -100f;
            Tease(true);
        }

        void Tease(bool late)
        {
            float now = Time.time, window = PawnRushTease.TeaseContext;
            // A remote player's press reaches the host a round trip and its playback after that player's screen heard the
            // blame (its key hint counts from then): a little slack, so a press the hint asked for is not turned down.
            if (!IsSelf) window += Mathf.Max(0f, PawnRushTease.TeaseLagSlack);
            int moment = PawnRushTease.MomentSticker, mood = EmoteSlots.Basic;
            bool paid = false, reply = false;
            RagdollPawn on = null;
            bool asAttacker = PawnRushBlame.LastBlameAsAttacker(this, out var victim, out float ageA) && victim != null && ageA <= window;
            bool hasBlamer = PawnRushBlame.LastBlameAsVictim(this, out var blamer, out float ageV) && blamer != null;
            bool asVictim = hasBlamer && ageV <= window;
            float blameAt = now - ageV;
            bool sameBlame = hasBlamer && replyFor >= 0f && Mathf.Abs(replyFor - blameAt) < .02f;
            // (a reply chained on the last one, the cooldown between: still about that blame, the mood swapping - one press
            // past the window at most, so it ends: the blame no older than the window and one wait)
            bool chained = hasBlamer && !asVictim && sameBlame && ageV <= window + PawnRushTease.TeaseEvery;
            if (asAttacker && (!asVictim || ageA <= ageV))
            {
                moment = PawnRushTease.MomentTease;
                on = victim;
                mood = EmoteSlots.Taunt;
                // That blame was a revenge (raised with it): the joy, "갚았다!".
                if (PawnRushBlame.LastRevenge(this, out var paidOn, out float ageR) && paidOn == victim && ageR <= ageA + .05f)
                {
                    mood = EmoteSlots.Joy;
                    paid = true;
                }
            }
            else if (asVictim || chained)
            {
                // Only a reply within the window shows on the blamer's screen (and is logged as a reply); a chained one
                // is over the head alone.
                moment = asVictim ? PawnRushTease.MomentReply : PawnRushTease.MomentSticker;
                on = blamer;
                reply = asVictim;
                mood = sameBlame && replyMood == EmoteSlots.Rage ? EmoteSlots.Dismay : EmoteSlots.Rage;
                replyFor = blameAt;
                replyMood = mood;
            }
            bool plain = moment == PawnRushTease.MomentSticker && on == null;
            if (late && plain) return;   // (nothing new to say: the plain picture already went out)
            // A plain press may still become a tease when a blame follows soon (TeaseLate).
            plainAt = !late && plain ? now : -100f;
            bool small = on != null && on == teaseTarget && now - teaseTargetAt <= PawnRushTease.RepeatSeconds;
            if (on != null)
            {
                teaseTarget = on;
                teaseTargetAt = now;
            }
            RaiseTease(moment, mood, small, paid, on);
            teaseAt = now;
            teaseUpUntil = now + PawnRushTease.TeaseSeconds;
            PawnRushTease.Log(reply ? "reply" : "tease", gameObject, on != null ? on.gameObject : null,
                "mood=" + PawnRushTease.MoodWord(mood) + " key=c small=" + (small ? 1 : 0) + (late ? " late=1" : ""));
        }

        /// <summary>An emote key while the whole-body emote cannot start: that emote's picture over the head (same wait and
        /// price as the tease key). False when the tease loop would not show one (outside a round, ...), as before.</summary>
        bool PlaySticker(int emote)
        {
            if (NetworkPuppet || !TeaseRound || !PawnRushTease.MovingSticker || emote < 0) return false;
            float now = Time.time;
            if (now - teaseAt < PawnRushTease.TeaseEvery) return false;
            RaiseTease(PawnRushTease.MomentSticker, emote, false, false, null);
            teaseAt = now;
            teaseUpUntil = now + PawnRushTease.TeaseSeconds;
            plainAt = -100f;   // (the chosen emote is what the player meant: not turned into a tease later)
            PawnRushTease.Log("tease", gameObject, null, "mood=" + PawnRushTease.MoodWord(emote) + " key=ctrl small=0");
            return true;
        }

        /// <summary>The avenger's own joy right after its revenge (PawnRushTeaseShow, the PC that decided it): not a press, so
        /// no wait, no price and no log line. Not over a picture of its own still up (its "갚았다!" pressed, TeaseLate).</summary>
        internal void TeaseJoy()
        {
            if (NetworkPuppet || !TeaseRound || !PawnRushTease.RevengeJoy || !EmoteSlots.HasEmotes(piece)) return;
            if (teaseUpUntil > Time.time) return;
            RaiseTease(PawnRushTease.MomentSticker, EmoteSlots.Joy, false, true, null);
        }

        void RaiseTease(int moment, int mood, bool small, bool paid, RagdollPawn on)
        {
            var head = bodies[(int)BodyId.Head];
            RaiseSkillFx(new SkillFxEvent
            {
                kind = SkillFxKind.Tease, by = this, target = on, at = head != null ? head.position : Hips.position, dir = Vector3.up,
                count = PawnRushTease.Pack(moment, mood, small, paid),
            });
        }
    }
}
