using System.Collections.Generic;
using R = ChessFight.Network.RoyalVaultRules;

namespace ChessFight.PawnRush
{
    // V3 the coin bridge and the dial hammers (rv-middle, taken over from rv-front 11-30; ArtSource/PawnRush/RoyalVaultModels/
    // rv_v3_bridge_model.py, sheet RV_A04).
    //   Models/Bridge/rv_bridge_coin    one coin in its VaultMover root's frame (the top's middle), hung on each "RV bridge
    //                                   coin n" (it turns with it; its look repeats every 45 deg as the schedule's cut needs).
    //                                   The deck ("RV bridge coin deck", the floor: its collider stays) and the root's grey
    //                                   pictures (reeds, rims, beads, star, boss, rays, gear, spindle) are blanked - their
    //                                   mesh taken, as the mover may switch see-through parts on while it turns. The cue rim
    //                                   and the lamp on the boss ("Cue bridge coin n ...") stay on top.
    //   Models/Bridge/rv_hammer         the dial, the axle, the cranks and the head in "RV hammer n"'s frame (the Spinner
    //                                   turns it); the head ("RV hammer head", its box collider stays; see-through) and the
    //                                   grey dial, bands, cranks and axle blanked.
    //   Models/Bridge/rv_hammer_posts   the four posts with their gold heads and crowns (section frame) over "RV hammer post
    //                                   n W/E" (NoClimb colliders stay) and the trunnions; the red cue sleeves stay.
    //   Models/Bridge/rv_climb_landing  the landing's marble plate with its gold rim and crown, its balustrades and piers
    //                                   (section frame) over "RV climb landing", "RV rail landing *", the crown circle, the piers.
    //   Models/Bridge/rv_coin_pillars   the coin pillars and the chains between them (section frame).
    // Every list is built in a function, so no static field depends on another's order (11-30, rv-front's Coins.cs lesson).
    public sealed partial class RoyalVaultDressing
    {
        const string BridgeZone = "Bridge";

        static readonly Hang[] Bridge = BridgeHangs();

        static Hang[] BridgeHangs()
        {
            var list = new List<Hang>();
            for (int i = 0; i < R.BridgeCoinCount; i++)
            {
                string root = RoyalVaultBuilder.Names.BridgeCoin(i);
                list.Add(new Hang
                {
                    zone = BridgeZone, model = "rv_bridge_coin", on = root, under = root,
                    blank = new[] { RoyalVaultBuilder.Names.BridgeCoinDeck, root + " *" },
                });
            }
            for (int i = 0; i < R.HammerAxleZ.Length; i++)
            {
                string root = RoyalVaultBuilder.Names.Hammer(i);
                list.Add(new Hang
                {
                    zone = BridgeZone, model = "rv_hammer", on = root, under = root,
                    blank = new[] { RoyalVaultBuilder.Names.HammerHead, "RV hammer head band", "RV hammer crank", "RV hammer axle", "RV dial", "RV dial *" },
                });
            }
            list.Add(new Hang { zone = BridgeZone, model = "rv_hammer_posts", covers = new[] { "RV hammer post *", "RV hammer trunnion *" } });
            list.Add(new Hang
            {
                zone = BridgeZone, model = "rv_climb_landing",
                covers = new[] { RoyalVaultBuilder.Names.Landing, "RV rail landing *", "RV landing crown circle*", "RV pier landing" },
            });
            var pillars = new List<string> { "RV bridge chain *" };
            for (int i = 0; i < R.BridgeCoinCount; i++) pillars.Add(RoyalVaultBuilder.Names.BridgeCoin(i) + " pillar*");
            list.Add(new Hang { zone = BridgeZone, model = "rv_coin_pillars", covers = pillars.ToArray() });
            return list.ToArray();
        }
    }
}
