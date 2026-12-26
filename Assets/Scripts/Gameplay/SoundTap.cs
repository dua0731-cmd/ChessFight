using System;
using System.Diagnostics;
using UnityEngine;

namespace ChessFight.Gameplay
{
    // 12-26 (the user: "소리 사운드까지 다 체크한다"): a course sound told as it starts - its clip, where, how loud - to the Editor's
    // host / client check (SectionOnlineCheck.Sounds), which cannot ask an AudioSource what PlayOneShot gave it. One line beside
    // the PlayOneShot. Only the Editor has it: the calls are not compiled into a build, and nothing listens but that check.
    public static class SoundTap
    {
        public static Action<string, Vector3, float> Heard;

        [Conditional("UNITY_EDITOR")]
        public static void Say(AudioClip clip, Vector3 at, float volume)
        {
            if (Heard != null && clip != null) Heard(clip.name, at, volume);
        }
    }
}
