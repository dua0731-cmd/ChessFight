using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// R1253, the sound of the knight's rage (221), the user 2026-12-30: "나이트는 이 키 쓸 때 히히힝 하는 소리랑 시전 중일 때 따그닥
    /// 따그닥 하는 말 발굽 소리가 들렸으면 좋겠어. 계속." A neigh as it rears up, and hoofbeats for as long as the reins are off:
    /// three quick ones and a rest, faster the faster it runs, in step with its drawn legs; standing it treads, up in the air it
    /// gallops on empty air (softer), and in its last seconds the beat stumbles. Everyone near hears it come. The takes are the
    /// carriage yard's own horses' (Resources/PawnRushCarriageYardSfx, R686).
    /// </summary>
    public partial class PawnRushSkillFx
    {
        const string KrHorseFolder = "PawnRushCarriageYardSfx/";
        /// <summary>따, 그, 닥: when in the stride, how loud, whether the heavy hoof.</summary>
        static readonly (float at, float level, bool heavy)[] KrBeats = { (0f, 0.8f, false), (0.2f, 0.62f, false), (0.38f, 1f, true) };

        AudioClip krNeigh;
        AudioClip[] krHoofLight, krHoofHeavy;
        int krHoofLast;

        void KrHorseLoad()
        {
            if (krHoofLight != null) return;
            krNeigh = Resources.Load<AudioClip>(KrHorseFolder + "HorseNeigh0");
            krHoofLight = new AudioClip[6];
            krHoofHeavy = new AudioClip[6];
            for (int i = 0; i < 6; i++)
            {
                krHoofLight[i] = Resources.Load<AudioClip>(KrHorseFolder + "HoofLight" + i);
                krHoofHeavy[i] = Resources.Load<AudioClip>(KrHorseFolder + "HoofHeavy" + i);
            }
        }

        void KrNeigh(float lvl)
        {
            KrHorseLoad();
            if (hush || lvl <= 0f) return;
            UltAudioBuild();
            UltPlay(krNeigh, lvl);
        }

        /// <param name="speed">m/s along the floor</param>
        /// <param name="failing">s into its last seconds' clock, or below 0: not there yet</param>
        void KrHoofbeats(RagdollPawn by, KrShow show, float d, float speed, float failing)
        {
            if (by.State != PawnState.Active) return;   // (thrown off its feet: not a hoof to be heard)
            KrHorseLoad();
            bool runs = by.Grounded && speed > 0.7f;
            float pace = !by.Grounded ? 2.6f : runs ? Mathf.Lerp(1.7f, 2.9f, Mathf.InverseLerp(0.7f, 5f, speed)) : 1.45f;
            if (failing >= 0f) pace *= 1f + 0.45f * Mathf.Sin(failing * 6.5f);
            float was = show.gait, now = was + pace * d;
            show.gait = now;
            float lvl = hush ? 0f : S3Heard(by.FeetPoint) * (!by.Grounded ? 0.45f : runs ? Mathf.Lerp(0.6f, 0.9f, Mathf.InverseLerp(0.7f, 4f, speed)) : 0.4f);
            if (lvl <= 0.01f) return;
            foreach (var beat in KrBeats)
            {
                // (did this beat of this stride, or of the one before, fall within the step?)
                float k = Mathf.Floor(now - beat.at) + beat.at;
                if (k <= was || k > now) continue;
                var set = beat.heavy && by.Grounded ? krHoofHeavy : krHoofLight;
                krHoofLast = (krHoofLast + 1 + Random.Range(0, 4)) % set.Length;
                UltAudioBuild();
                UltPlay(set[krHoofLast], beat.level * lvl);
            }
        }
    }
}
