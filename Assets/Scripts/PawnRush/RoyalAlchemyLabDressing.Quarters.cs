using System;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // The hall's three quarters (R1122, 2026-12-29; the user: "전체 컨셉 시트를 보면 3구간으로 색이 있는데 그것도 적용 시켜줘", then "왼쪽이 흰색 오른쪽이
    // 금색 북쪽이 초록색으로 해줘"): silver in the west, gold in the east, green in the north. The floor's stone and the still's plates have the
    // colours of their own (al_floor.py, al_crack.py); here the light that rises from the floor's melt falls on whatever of the lab stands
    // there. AlchemyZone.hlsl works it out from the place in the hall, so it needs no lamps and costs a few sums a pixel.
    public sealed partial class RoyalAlchemyLabDressing
    {
        static readonly Action<RoyalAlchemyLabDressing> QuarterLight = d => d.gameObject.AddComponent<AlchemyQuarters>().Set(d);
    }

    public sealed class AlchemyQuarters : MonoBehaviour
    {
        // How strong the light is (0: none; other maps never set it).
        public static float Strength = 1f;
        static readonly int Hall = Shader.PropertyToID("_AlchemyHall"), Amount = Shader.PropertyToID("_AlchemyQuarters");
        static AlchemyQuarters lit;
        Transform frame;

        public void Set(RoyalAlchemyLabDressing d) { frame = d.Frame; Light(); }

        void LateUpdate() => Light();

        // World to the hall's own axes, its middle at the origin (y still the section's height).
        void Light()
        {
            if (frame == null) return;
            lit = this;
            var c = RoyalAlchemyLabBuilder.HallC;
            Shader.SetGlobalMatrix(Hall, Matrix4x4.Translate(new Vector3(-c.x, 0f, -c.y)) * frame.worldToLocalMatrix);
            Shader.SetGlobalFloat(Amount, Strength);
        }

        void OnDisable()
        {
            if (lit == this) Shader.SetGlobalFloat(Amount, 0f);
        }
    }
}
