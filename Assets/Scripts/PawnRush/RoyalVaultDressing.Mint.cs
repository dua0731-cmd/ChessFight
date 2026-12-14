using System;
using System.Collections.Generic;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // V7 the mint and the coin chute ramp (rv-back, seoungtest, ArtSource/PawnRush/RoyalVaultModels/rv_v7_mint_model.py):
    //   RvMint       (section frame) the mint landing's slab, king carpet and parapets, the ramp's slab, runner, parapets
    //                and hole frames, the grate at its foot, and the ledges over the pits beside the ramp with chests and
    //                bar piles. It covers those grey-box pieces; the landing's lip cues and the ramp's hole glows stay.
    //   RvRollCoin   the ramp's big roll, round its axle (the spawner's picture frame); RvRollBar the small one.
    // The rolls are made by RollingSpawner as they first come (its pool grows in Play), so MintRolls watches the
    // spawner and dresses each new one: the model on its picture (which rolls), the primitive parts there switched off.
    public sealed partial class RoyalVaultDressing
    {
        const string MintZone = "Mint";

        static readonly Hang[] Mint =
        {
            new Hang
            {
                zone = MintZone, model = "RvMint",
                covers = new[]
                {
                    "RV mint landing*", "RV rail mint landing*", "RV coin ramp", "RV rail ramp*", "RV ramp roll hole frame",
                    "RV ramp grate",
                },
            },
        };

        static readonly Action<RoyalVaultDressing> MintRolls = d =>
        {
            var spawners = d.FindAll(RoyalVaultBuilder.Names.RampRolls);
            if (spawners.Count == 0) return;
            var coin = Resources.Load<GameObject>(ModelFolder + MintZone + "/RvRollCoin");
            var bar = Resources.Load<GameObject>(ModelFolder + MintZone + "/RvRollBar");
            if (coin == null && bar == null) return;
            var w = d.gameObject.AddComponent<MintRollDresser>();
            w.dressing = d;
            w.rolls = spawners[0];
            w.coin = coin;
            w.bar = bar;
        };

        // Dresses the ramp's rolls as the spawner makes them (each once; they are pooled and reused).
        sealed class MintRollDresser : MonoBehaviour
        {
            public RoyalVaultDressing dressing;
            public Transform rolls;
            public GameObject coin, bar;
            readonly HashSet<Transform> done = new HashSet<Transform>();

            void LateUpdate()
            {
                if (rolls == null || dressing == null) { enabled = false; return; }
                string coinName = RoyalVaultBuilder.Names.RampRoll + " coin", barName = RoyalVaultBuilder.Names.RampRoll + " bar";
                for (int i = 0; i < rolls.childCount; i++)
                {
                    var roll = rolls.GetChild(i);
                    if (done.Contains(roll)) continue;
                    var fbx = roll.name == coinName ? coin : roll.name == barName ? bar : null;
                    if (fbx == null) continue;
                    var picture = roll.Find(RoyalVaultBuilder.Names.RampRoll + " picture");
                    if (picture == null) continue;
                    done.Add(roll);
                    for (int c = 0; c < picture.childCount; c++)
                        if (picture.GetChild(c).TryGetComponent<Renderer>(out var r)) r.enabled = false;
                    dressing.HangOn(picture, fbx);
                }
            }
        }
    }
}
