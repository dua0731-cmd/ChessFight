using UnityEngine;

namespace ChessFight.Game
{
    /// <summary>
    /// How loud the race music may be now, 0..1 (JY-skill-lab, 2026-11-21): an ultimate's cast takes it down while it gathers,
    /// to nothing in its beat of silence, and lets it come back from the call (RagdollLab's PawnRushSkillFx.UltScreen.cs sets
    /// it; the race music multiplies its volume by it). 1 when nothing holds it.
    /// </summary>
    public static class MusicDuck
    {
        public static float Level = 1f;

        // R1164 (user 12-24: "감정표현을 하면 메인 bgm을 off시키고 감정표현 소리가 나오게 해줘"): while an emote is on - the player's
        // own in a match (the five *EmoteShow), the one on the shop's stand (LobbyStage.Goods.cs) - every music is off, and
        // rises again after it. It runs on underneath, so it comes back where the song is by then. Not Level: an ultimate's
        // show writes that every frame.
        const float EmoteOut = .25f, EmoteBack = 1.2f;
        static float emote = 1f;
        static int emoteFrame = -2, steppedFrame = -1;

        /// <summary>Called every frame an emote is to be heard without the music.</summary>
        public static void HoldForEmote() => emoteFrame = Time.frameCount;

        /// <summary>What every music multiplies its volume by: 0 while an emote is on.</summary>
        public static float Emote
        {
            get
            {
                int frame = Time.frameCount;
                if (steppedFrame != frame)   // several may ask in one frame
                {
                    steppedFrame = frame;
                    bool held = frame - emoteFrame <= 1;   // the shows call after the musics' Update
                    emote = Mathf.MoveTowards(emote, held ? 0f : 1f, Time.unscaledDeltaTime / (held ? EmoteOut : EmoteBack));
                }
                return emote * emote;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            Level = emote = 1f;
            emoteFrame = -2;
            steppedFrame = -1;
        }
    }
}
