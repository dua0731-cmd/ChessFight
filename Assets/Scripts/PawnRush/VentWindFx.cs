using ChessFight.Game;
using ChessFight.ProtectKing;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // The wind of a royal fan on the grand stair hall's windy way, on its vent's own state (AirVent.State, from the shared
    // obstacle clock: every PC draws the same three states without a packet).
    // R1207 (the user 12-27: "대계단 현관홀 환풍구 vfx가 바람이 잘 안보이는 것 같아 전에 만들어 놓은 게 있는 데 그걸로 교체 해줘"): the royal
    // vault's vent smoke (R990, RoyalVaultShow.Vents.cs - the same puffs, RoyalVaultShow.VentSmoke) out of the fan's face, in
    // place of the pale streaks, swirl and motes (R351) and the bent air (R554), which hardly showed on the cream hall.
    // At rest a thin wisp, through the warning a sputter of puffs, while it blows a jet across the way and out over its edge.
    // The numbers are the hall's own: a 3 m way without railings, so smaller and shorter-lived puffs than the
    // vault's - the way's edge and whoever is in the wind stay readable, and the way is clear soon after the wind stops.
    // A picture only: the wind's push is AirVent's.
    [DisallowMultipleComponent]
    public sealed class VentWindFx : MonoBehaviour
    {
        // Puffs a second, their speed (m/s), size at the end of their life (m), life (s) and thickness.
        const float IdleRate = 5f, IdleSpeed = .7f, IdleSize = .9f, IdleLife = 1.4f, IdleAlpha = .3f;
        const float WarnRate = 30f, WarnSpeed = 3.2f, WarnSize = 1.4f, WarnLife = .8f, WarnAlpha = .7f;
        const float BlowRate = 130f, BlowSpeed = 10f, BlowSize = 2.2f, BlowLife = .95f, BlowAlpha = .85f;
        const float FaceRadius = .8f;     // the fan's face the puffs come out of (its ring is about 1 m)
        const int MaxPuffs = 220;
        const float DrawnWithin = 70f;    // no puffs for a camera farther off than this

        AirVent vent;
        Transform anchor;
        ParticleSystem smoke;
        Material material;
        float debt;

        void Start()
        {
            vent = GetComponent<AirVent>();
            if (vent == null)
            {
                enabled = false;
                return;
            }
            anchor = vent.VFXPoint != null ? vent.VFXPoint : transform;
            // The kit's own wind picture (its gold rods and arrow tips) draws nothing; the vent still switches it.
            if (vent.WindVisual != null)
                foreach (var r in vent.WindVisual.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
            material = LitMaterials.NewAdditiveParticles(RoyalVaultShow.PuffTexture, RoyalVaultShow.SmokeTint);
            if (material == null)
            {
                Debug.LogWarning("[대계단 홀] 환풍기 연기 재질을 만들지 못했습니다");
                enabled = false;
                return;
            }
            LitMaterials.MakeTransparent(material, false);
            smoke = RoyalVaultShow.VentSmoke(anchor, "Fan smoke", material, MaxPuffs);
            // Big from the fan on (the vault's start at .22 of their size): the way is right in front of it, not metres off.
            var size = smoke.sizeOverLifetime;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, .45f), new Keyframe(.35f, .8f), new Keyframe(1f, 1f)));
        }

        void OnDestroy()
        {
            if (material != null) Destroy(material);
        }

        void LateUpdate()
        {
            var eye = Camera.main;
            if (eye != null && (eye.transform.position - anchor.position).sqrMagnitude > DrawnWithin * DrawnWithin)
            {
                debt = 0f;
                return;
            }
            var state = vent.State;
            bool blowing = state == AirVentState.Blowing, warning = state == AirVentState.Warning;
            debt += (blowing ? BlowRate : warning ? WarnRate : IdleRate) * Mathf.Min(Time.deltaTime, .1f);
            while (debt >= 1f)
            {
                debt -= 1f;
                if (blowing) Puff(BlowSpeed, BlowSize, BlowLife, BlowAlpha);
                else if (warning) Puff(WarnSpeed, WarnSize, WarnLife, WarnAlpha);
                else Puff(IdleSpeed, IdleSize, IdleLife, IdleAlpha);
            }
        }

        void Puff(float speed, float size, float life, float alpha)
        {
            var way = anchor.forward;
            var off = Random.insideUnitCircle * FaceRadius;
            RoyalVaultShow.EmitPuff(smoke, anchor.position + anchor.right * off.x + anchor.up * off.y, way, speed, size, life, alpha);
        }
    }
}
