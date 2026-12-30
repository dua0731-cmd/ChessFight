using System;
using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // The still in the hall's middle (R1122, 2026-12-29; al_still.py): the cauldron whose plates turned silver in the west, gold in the east and green in the north, the neck, the swan-necked
    // helmet with its safety valve, the plate, ring and deck it carries. The valve's lid rattles where HelmetLid shook the grey one; the melt in the
    // cracks and what of it shines on the metal breathe together. The grey dome stays the collider: up to 1.8 m outside the model,
    // where only whoever has fallen comes, 1.5 s before the kill volume takes them.
    public sealed partial class RoyalAlchemyLabDressing
    {
        // Their light rises and falls with the device clock (AlchemyBreath).
        static readonly string[] Breathing = { "AL_Melt", "AL_LeadSheet", "AL_GoldSheet", "AL_SilverSheet", "AL_Verdigris", "AL_FloorSilver", "AL_FloorGold", "AL_FloorGreen", "AL_Flow" };

        static readonly Hang[] Still = { new Hang { zone = "Still", model = "AL_Still", covers = new[] { "AL still" } } };

        static readonly Action<RoyalAlchemyLabDressing> StillMoves = d =>
        {
            if (!d.Models.Exists(m => m.name == "AL_Still (model)")) return;
            foreach (var pivot in d.All("AL lid pivot"))
            {
                pivot.localPosition = new Vector3(RoyalAlchemyLabBuilder.StillC.x, 29.05f, RoyalAlchemyLabBuilder.StillC.y - 4.1f);   // the valve's rim
                var rattle = pivot.Find("AL lid rattle");
                d.Hide(rattle, false);
                d.HangOn(rattle, "Still", "AL_StillLid");
            }
            // The walk ends in a cut of the front plate: the shining gold below showed through the seam.
            d.Sheet("AL plate seam", new Vector3(0f, RoyalAlchemyLabBuilder.L1 - .06f, 31.55f), 3.2f, 1.2f, true, "AL_IronSheet");
            d.gameObject.AddComponent<AlchemyBreath>().Set(d);
        };

        List<Transform> All(string name)
        {
            var into = new List<Transform>();
            Find(transform, name, into);
            return into;
        }
    }

    public sealed class AlchemyBreath : MonoBehaviour, IAlchemyPicture
    {
        const double Long = 6.4, Short = 2.7;                            // s
        Material melt, flow, pour;
        Material[] shone;
        Color[] colour;
        float glow;

        public void Set(RoyalAlchemyLabDressing d)
        {
            melt = d.Named("AL_Melt");
            glow = melt != null ? melt.GetFloat("_Glow") : 1f;
            flow = d.Named("AL_Flow");
            pour = d.Named("AL_FlaskPour");
            shone = Array.ConvertAll(new[] { "AL_LeadSheet", "AL_GoldSheet", "AL_SilverSheet", "AL_Verdigris", "AL_FloorSilver", "AL_FloorGold", "AL_FloorGreen" }, d.Named);
            colour = Array.ConvertAll(shone, m => m != null ? m.GetColor("_EmissionColor") : Color.black);
        }

        void Update() => PosePicture(ObstacleClock.Now);

        public void PosePicture(double time)
        {
            if (shone == null) return;
            float Wave(double period) => Mathf.Sin((float)(RoyalAlchemyLabTimes.Mod(time, period) / period) * 2f * Mathf.PI);
            float k = .88f + .10f * Wave(Long) + .02f * Wave(Short);
            if (melt != null) melt.SetFloat("_Glow", glow * k);
            if (flow != null) flow.SetFloat("_Run", (float)(RoyalAlchemyLabTimes.Mod(time, 160.0) * .4));   // metres run, 64 round: the shader's noise repeats there
            if (pour != null) pour.SetFloat("_Run", (float)(RoyalAlchemyLabTimes.Mod(time, 16.0) * 4.0));   // the gold that falls into the flask
            for (int i = 0; i < shone.Length; i++) if (shone[i] != null) shone[i].SetColor("_EmissionColor", colour[i] * k);
        }
    }
}
