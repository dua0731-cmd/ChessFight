using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // R1072 12-17 (the user: "모든 맵에서 물에 떨어 졌을 때 물이 튀기는 방법을 지금 구현된 방식 말고 입자로 하여 최적의 수치값을
    // 찾아서 적용 시켜"): every map's water splashes. A piece going into any WaterZone splashes (GardenSplashFx: the
    // particles, the sound, the rings) where it goes in, unless that water already has its own: a GardenSplashPool slab
    // over it (the garden, the carriage yard, the tutorial moat, the stables ditch, the mini-game moats), or the
    // laundry's soapy splash (MgWaterReturn), or the alchemy lab's gold (FlaskSplash), or the jewel workshop's (its solved water
    // and RoyalJewelWorkshopSound.Fell). Once per dip, not again for 2 s while it bobs. Every PC its own, nothing sent.
    public static class WaterSplashAuto
    {
        const float DefaultSpeed = 7f;      // a remote piece moves kinematically: a fall of about 2.5 m (as GardenSplashPool)
        static readonly Dictionary<ICharacterDriver, float> splashedAt = new Dictionary<ICharacterDriver, float>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Hook()
        {
            splashedAt.Clear();
            WaterZone.Touched -= OnTouched;
            WaterZone.Touched += OnTouched;
        }

        static void OnTouched(ICharacterDriver driver, WaterZone zone, Collider first)
        {
            if (zone == null || first == null || zone.GetComponent<MgWaterReturn>() != null || zone.GetComponentInParent<FlaskSplash>() != null
                || zone.GetComponentInParent<RoyalJewelWorkshopSection>(true) != null) return;
            var c = first.bounds.center;
            var at = new Vector3(c.x, zone.SurfaceHeight, c.z);
            if (GardenSplashPool.Covers(at)) return;
            float now = Time.time;
            if (splashedAt.TryGetValue(driver, out float last) && now - last < 2f) return;
            if (splashedAt.Count > 64) splashedAt.Clear();
            splashedAt[driver] = now;
            var body = first.attachedRigidbody;
            var velocity = body != null && !body.isKinematic ? body.linearVelocity : Vector3.zero;
            if (-velocity.y < 1f) velocity = new Vector3(velocity.x, -DefaultSpeed * Random.Range(.85f, 1.15f), velocity.z);
            GardenSplashFx.Play(at, velocity);
        }
    }
}
