using UnityEngine;
using R = ChessFight.Network.RoyalVaultRules;
using Solid = ChessFight.PawnRush.YardKit.Solid;

namespace ChessFight.PawnRush
{
    // R928 (spec v6 5): the terrace (y Terrace, CP5) - the regroup slab the roof walk's open north edge drops onto - and the
    // great scales (V22) over the chasm north of it: four round pans in a 2 x 2 hung from one yoke on a post, lifted and
    // lowered by the weight standing on them (VaultScales, the vault's one state-driven part), the only way on to the mint
    // landing. The terrace's north edge and the mint landing's south edge (the Mint partial) are railed but for the two launch
    // lips, one before each column of pans. The lips' and the pans' gold rims are the Cues partial's; CP5, the chasm's meant
    // gap and the signs are Course's; the vault block under the walk's end, the hall's walls and the deep vault's dressing
    // under all of this are the south half's (Shell, DeepVault, Roof). Every number a machine, a validator or a bot also reads
    // is RoyalVaultRules'.
    //
    //   Content
    //     RV terrace, RV rail terrace ...       the slab and its rails (each with its ridge cap)
    //     RV scales                             VaultScales (an ISectionNetPart), on the post's line at the pans' level
    //       RV scale pan SW, SE, NW, NE         VaultScalePan roots at their level poses, each with its kinematic body:
    //                                           "RV scale pan deck" (the one solid) and the hanger's pictures
    //       RV scales yoke                      pictures only; VaultScales tilts it with the pans
    //     RV scales post                        the fixed column
    public static partial class RoyalVaultBuilder
    {
        public static partial class Names
        {
            // R928 (v6 5): the terrace (CP5); the great scales' VaultScales root (at the post's line, on the pans' level), pan
            // (column, row)'s VaultScalePan root under it ("RV scale pan SW" .. "NE": at its level pose, the deck's top middle,
            // with its kinematic body) and its deck, the pan's one solid; the fixed post; the yoke, a picture under the scales'
            // root that VaultScales tilts.
            public const string Terrace = "RV terrace", Scales = "RV scales", ScalePanDeck = "RV scale pan deck", ScalePost = "RV scales post",
                                ScaleYoke = "RV scales yoke";
            public static string ScalePan(int column, int row) => "RV scale pan " + (row < 0 ? "S" : "N") + Side(column);
        }

        // ------------------------------------------------------------------ the terrace (v6 5, CP5)

        // R928 (v6 5): at Terrace, x TerraceX0..TerraceX1, z TerraceZ0..TerraceZ1: the roof walk's north edge (RoofZ1 =
        // TerraceZ0) is a Roof - Terrace drop onto it. Rails just outside its edges, over the pit: west and east, south either
        // side of the vault block (whose north face, x RoofWalkX0..RoofWalkX1, is the wall under the walk's end), and north along
        // the chasm but for the two launch lips (LipRails). A crown circle on it; CP5 covers it (Course).
        static void Terrace(CourseBuilder b, Transform section)
        {
            float y = F(R.Terrace), rail = F(R.RailThick), x0 = F(R.TerraceX0), x1 = F(R.TerraceX1), z0 = F(R.TerraceZ0), z1 = F(R.TerraceZ1);
            Slab(b, Names.Terrace, x0, x1, z0, z1, y);
            Rail(b, "RV rail terrace W", x0 - rail, x0, z0, z1, y);
            Rail(b, "RV rail terrace E", x1, x1 + rail, z0, z1, y);
            Rail(b, "RV rail terrace S-W", x0 - rail, F(R.RoofWalkX0), z0 - rail, z0, y);
            Rail(b, "RV rail terrace S-E", F(R.RoofWalkX1), x1 + rail, z0 - rail, z0, y);
            LipRails(b, "RV rail terrace N", x0 - rail, x1 + rail, z1, z1 + rail, y);
            CrownCircle(b, "RV terrace crown circle", V((x0 + x1) * .5f, y, (z0 + z1) * .5f), 4f);
            Scales(b);
        }

        // R928 (v6 5): the rails along a ledge of the chasm (z za..zb, just outside the ledge) from x `from` to `to`, open only
        // at the two launch lips, |x -+ ScalePanX| <= ScaleLipHalf: "<name>-W", "<name>-mid" between the lips and "<name>-E".
        // The terrace's north edge and the mint landing's south edge.
        static void LipRails(CourseBuilder b, string name, float from, float to, float za, float zb, float floor)
        {
            float west = R.ScalePanCentreX(R.ScaleWest), east = R.ScalePanCentreX(R.ScaleEast), half = F(R.ScaleLipHalf);
            Rail(b, name + "-W", from, west - half, za, zb, floor);
            Rail(b, name + "-mid", west + half, east - half, za, zb, floor);
            Rail(b, name + "-E", east + half, to, za, zb, floor);
        }

        // ------------------------------------------------------------------ V22 the great scales (v6 5)

        // R928 (v6 5): the scales' root (Names.Scales, VaultScales) stands on the post's line at the pans' level; under it the
        // four pans (ScalePan) and the yoke (Yoke), handed to VaultScales.Configure while Content is still inactive. The post
        // (ScalePost) is static, straight under Content. No rails, no hit, no clock: the pans only carry, VaultScales' state is
        // the weight on them (roll and pitch, stepped by the authority and sent as an ISectionNetPart), and a fall is the pit's
        // (CP5). What only the builder knows: the yoke's height over the level pans (YokeOver: the chains from a pan's rim to
        // its hook then pass over every head but within a metre of the rim), the beams', chains' and hooks' sizes and how far
        // the post stands on over the yoke.
        const float YokeOver = 8f, YokeBeam = .4f, PanChain = .07f, PanChainIn = .12f, PanHook = .18f, PostOver = .9f;

        static void Scales(CourseBuilder b)
        {
            var centre = V(F(R.ScalePostX), F(R.Terrace), F(R.ScalePostZ));
            var root = Root(b, Names.Scales, centre);
            var scales = root.gameObject.AddComponent<VaultScales>();
            var pans = new VaultScalePan[VaultScales.Pans];
            foreach (int row in new[] { R.ScaleSouth, R.ScaleNorth })
                foreach (int column in new[] { R.ScaleWest, R.ScaleEast })
                    pans[VaultScales.Index(column, row)] = ScalePan(root, centre, column, row);
            scales.Configure(pans[VaultScales.SouthWest], pans[VaultScales.SouthEast], pans[VaultScales.NorthWest], pans[VaultScales.NorthEast],
                             Yoke(root, centre));
            ScalePost(b, centre);
        }

        // R928 (v6 5): pan (column, row) - a VaultScalePan root under the scales' root at its level pose, the deck's top middle
        // at (ScalePanCentreX, ScalePanTop at rest, ScalePanCentreZ), with the kinematic body the component brings, and its deck
        // (Names.ScalePanDeck: ScalePanDiameter round, ScalePanThick deep, its top at the root's height, CourseFloor, NoClimb),
        // the pan's one solid. The deck's collider is the picture's 96-sided round (CourseBuilder.Cylinder's, not the
        // primitive's 20 sides): the Rules' gaps between the round rims hold to a few millimetres all the way round. Riders
        // ride it (IMovingSurface). Pictures riding it: a band round its side, a boss under it, and its hanger - four chains
        // from the rim at the diagonals (45 degrees off the hop lines along x and z, so nobody hopping from pan to pan or to a
        // ledge runs through one) up to a hook under the yoke's end over its middle. The gold rim on its top is the Cues
        // partial's.
        static VaultScalePan ScalePan(Transform scales, Vector3 centre, int column, int row)
        {
            string name = Names.ScalePan(column, row);
            float d = R.ScalePanDiameter, thick = R.ScalePanThick;
            var root = new GameObject(name).transform;
            root.SetParent(scales, false);
            root.localPosition = V(R.ScalePanCentreX(column), R.ScalePanTop(column, row, 0f, 0f), R.ScalePanCentreZ(row)) - centre;
            var pan = root.gameObject.AddComponent<VaultScalePan>();
            var body = root.GetComponent<Rigidbody>();   // VaultScalePan's own (RequireComponent); its Awake sets the rest
            body.isKinematic = true;
            body.useGravity = false;
            var deck = YardKit.Cylinder(root, Names.ScalePanDeck, V(0f, -thick * .5f, 0f), Vector3.up, d, thick, RoyalVaultLook.Greybox, Solid.NoClimb);
            deck.GetComponent<MeshCollider>().sharedMesh = deck.GetComponent<MeshFilter>().sharedMesh;
            deck.AddComponent<CourseFloor>();
            PanLook(root, name, d * .5f, thick);
            return pan;
        }

        static void PanLook(Transform pan, string name, float r, float thick)
        {
            var grey = RoyalVaultLook.Greybox;
            YardKit.Cylinder(pan, name + " band", V(0f, -thick * .5f, 0f), Vector3.up, 2f * r + .06f, thick * .5f, grey, Solid.None);
            YardKit.Cylinder(pan, name + " boss", V(0f, -thick - .15f, 0f), Vector3.up, r * 1.3f, .3f, grey, Solid.None);
            // The chains meet under the hook's ring, which hangs under the yoke's end (the yoke's beam is YokeBeam deep).
            float ring = YokeOver - YokeBeam * .5f - PanHook - .05f;
            Vector3 meet = V(0f, ring - PanHook - .05f, 0f);
            for (int a = 0; a < 4; a++)
            {
                Vector3 foot = Quaternion.Euler(0f, 45f + a * 90f, 0f) * V(0f, 0f, r - PanChainIn), run = meet - foot;
                YardKit.Box(pan, name + " chain", (foot + meet) * .5f, V(PanChain, PanChain, run.magnitude), grey, Solid.None,
                            Quaternion.LookRotation(run.normalized, Vector3.up));
                YardKit.Box(pan, name + " shackle", foot + V(0f, .09f, 0f), V(.2f, .18f, .2f), grey, Solid.None, Quaternion.Euler(0f, 45f + a * 90f, 0f));
            }
            YardKit.Ring(pan, name + " hook", V(0f, ring, 0f), Vector3.forward, PanHook, .06f, .06f, 12, grey, Solid.None);
        }

        // R928 (v6 5): the yoke (Names.ScaleYoke) - pictures only, under the scales' root at YokeOver over the pans' level on
        // the post's line: an arm from its hub out to over each pan's middle (an X: the pans stand at the corners), a block at
        // each end over that pan's hook, and the hub round the post. VaultScales turns it about its own point to the plane
        // through the four pans' hangers, in its parent's frame (the scales' root: the section's axes), so each end follows its
        // pan's hook; the arms' ends lie at the pivot's height, so they hardly move sideways (2 cm at the steepest tilt).
        static Transform Yoke(Transform scales, Vector3 centre)
        {
            var grey = RoyalVaultLook.Greybox;
            var yoke = new GameObject(Names.ScaleYoke).transform;
            yoke.SetParent(scales, false);
            yoke.localPosition = V(0f, YokeOver, 0f);
            foreach (int row in new[] { R.ScaleSouth, R.ScaleNorth })
                foreach (int column in new[] { R.ScaleWest, R.ScaleEast })
                {
                    var end = V(R.ScalePanCentreX(column) - centre.x, 0f, R.ScalePanCentreZ(row) - centre.z);
                    var along = Quaternion.LookRotation(end.normalized, Vector3.up);
                    YardKit.Box(yoke, "RV scales yoke arm", end * .5f, V(YokeBeam, YokeBeam, end.magnitude), grey, Solid.None, along);
                    YardKit.Box(yoke, "RV scales yoke end", end, V(.7f, .55f, .7f), grey, Solid.None, along);
                }
            YardKit.Cylinder(yoke, "RV scales yoke hub", Vector3.zero, Vector3.up, 1.7f, .7f, grey, Solid.None);
            return yoke;
        }

        // R928 (v6 5): the post (Names.ScalePost) - a fixed NoClimb column ScalePostDiameter round at (ScalePostX, ScalePostZ),
        // in the middle of the cross-shaped gap between the four pans (1.5 m clear of every rim), from the deep vault's floor
        // up through the yoke's hub to PostOver over it - well over every head, with nothing on it to stand on or hold. A
        // collar under the hub and a crown on its top are pictures.
        static void ScalePost(CourseBuilder b, Vector3 centre)
        {
            float bottom = F(R.DeepFloorY), yoke = centre.y + YokeOver, top = yoke + PostOver, d = F(R.ScalePostDiameter);
            YardKit.Cylinder(b.parent, Names.ScalePost, V(centre.x, (bottom + top) * .5f, centre.z), Vector3.up, d, top - bottom, RoyalVaultLook.Greybox, Solid.NoClimb);
            YardKit.Cylinder(b.parent, "RV scales post collar", V(centre.x, yoke - .6f, centre.z), Vector3.up, d + .5f, .3f, RoyalVaultLook.Greybox, Solid.None);
            Crown(b.parent, "RV scales post crown", V(centre.x, top, centre.z), d * 1.4f, true);
        }
    }
}
