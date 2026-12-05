#if CF_URP
using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace ChessFight.Game
{
    /// <summary>
    /// JY-gfx (2026-11-24): light shafts, ported from the render lab (JY-look fcb0d582; JY: "저때까지의 작업이랑 그래픽
    /// 개선한 방법들은 마음에 들었어. 다른 맵들도 저런식으로 해도 될꺼같아"). Sunlight scattered by the air, so the sun's
    /// beams through windows, arches and lattices show as shafts and every place gets depth. URP 17 has no volumetric
    /// light; this is ours. A volume sets how much (0 = none); GameGrade's volume carries the round's.
    ///
    /// In a file of its own name since 2026-11-27: a volume component is a ScriptableObject, and Unity keeps the script
    /// of one only when its file has the class's name. Inside GameShafts.cs it had none, so the editor put it into the
    /// URP default volume profile (which holds every volume component) without a script, and a build said on start
    /// "The referenced script on this Behaviour (Game Object '<null>') is missing!" and "A scripted object (script
    /// unknown or not yet loaded) has a different serialization layout when loading (Read 48 bytes but expected 104
    /// bytes)".
    /// </summary>
    [Serializable, VolumeComponentMenu("ChessFight/Gfx Light Shafts")]
    public sealed class GfxLightShafts : VolumeComponent
    {
        [Tooltip("How bright the scattered sunlight is (0 = off).")]
        public ClampedFloatParameter intensity = new ClampedFloatParameter(0f, 0f, 6f);
        [Tooltip("How thick the air is: more density, stronger and shorter shafts.")]
        public ClampedFloatParameter density = new ClampedFloatParameter(.03f, 0f, .4f);
        [Tooltip("How much the light scatters forward, toward a camera looking at the sun (0 = evenly).")]
        public ClampedFloatParameter anisotropy = new ClampedFloatParameter(.55f, 0f, .95f);
        [Tooltip("The shafts' colour over the sun's.")]
        public ColorParameter tint = new ColorParameter(Color.white);
        [Tooltip("How far from the camera the air is marched (m).")]
        public ClampedFloatParameter maxDistance = new ClampedFloatParameter(80f, 5f, 300f);

        public bool IsActive() => intensity.value > 0f;
    }
}
#endif
