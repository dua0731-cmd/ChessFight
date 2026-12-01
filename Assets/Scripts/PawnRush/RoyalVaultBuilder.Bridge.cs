using ChessFight.Gameplay;
using UnityEngine;
using R = ChessFight.Network.RoyalVaultRules;
using Solid = ChessFight.PawnRush.YardKit.Solid;

namespace ChessFight.PawnRush
{
    // Beats bridge and climb's floor of the royal vault (spec v6 3-4): the coin bridge from J1's north edge to the climb
    // landing - three turning coins (VaultMover, BridgeCoinAngle; R929: each at its own speed, all three stopping together at
    // random moments and setting off again each its own way, the schedule hashed from the clock; no rails) - under the two
    // dial hammers over its seams (Spinner, HammerAngle, in the same phase, D4: nobody chains the pair and everyone stops once
    // in the rest cell on coin 2), then the climb landing (CP3) at the foot of the vault
    // block's climb face (the Climb partial). R928 (v6 3): a hammer's hit throws the pawn sideways off the bridge into the pit
    // (CP2). This beat's cues (BridgeCues: the coins' riding markings and gold rims, the hammers' lamps, the crossing's gold
    // lips) stand at the end of this file; the Cues partial calls them, last.
    public static partial class RoyalVaultBuilder
    {
        static void Bridge(CourseBuilder b, Transform section)
        {
            for (int i = 0; i < R.BridgeCoinCount; i++) TurningCoin(b, i);
            for (int i = 0; i + 1 < R.BridgeCoinCount; i++) CoinChains(b, i);
            for (int i = 0; i < R.HammerAxleZ.Length; i++) Hammer(b, section, i);
            ClimbLanding(b);
        }

        // ------------------------------------------------------------------ beat bridge: the turning coins (v6 3)

        // R928 (v6 3): coin i - a VaultMover root (Names.BridgeCoin) on its top's middle (BridgeCoinX, Gallery, BridgeCoinZ)
        // turning about +y by BridgeCoinAngle, carrying its deck (Names.BridgeCoinDeck: BridgeCoinDiameter round, BridgeCoinThick
        // deep, CourseFloor, NoClimb; its collider the picture's round, TrueRound, as the Rules measure the seams between true
        // circles), the coin's one solid. Riders ride it (IMovingSurface). No rails: a fall is the pit's (CP2). R929: a slot of
        // its schedule starts its turn again from 0 while it stands on a multiple of 45 deg (BridgeCoinCut: the mover's cut, no
        // motion told to riders), so its look repeats every 45 deg (CoinModel). Pictures riding it: the coin's look and under it a
        // gear (its teeth CoinGearReach from the axis at most, well inside the rim, so the coin hides it from above) on a spindle;
        // a static pillar stands from the deep vault to just under the spindle (CoinPillarTop), and chains hang between
        // neighbouring pillars (CoinChains). Its gold rim and its lamp are BridgeCues'.
        const float CoinGearUnder = .2f, CoinGearThick = .3f, CoinGearReach = 3.4f, CoinTooth = .3f, CoinToothWide = .4f, CoinSpindle = 1.2f,
                    CoinSpindleLong = 2f, CoinPillar = 2.4f, CoinPillarClear = .05f;
        const int CoinTeeth = 24;

        // The top of a coin's pillar: CoinPillarClear under its spindle's lowest end.
        static float CoinPillarTop => F(R.Gallery - R.BridgeCoinThick) - CoinGearUnder - CoinGearThick - CoinSpindleLong - CoinPillarClear;

        static void TurningCoin(CourseBuilder b, int i)
        {
            int coin = i;   // copied: the lambda keeps its own
            var grey = RoyalVaultLook.Greybox;
            float d = F(R.BridgeCoinDiameter), thick = F(R.BridgeCoinThick), deep = F(R.DeepFloorY);
            var at = V(F(R.BridgeCoinX), F(R.Gallery), F(R.BridgeCoinZ(coin)));
            string name = Names.BridgeCoin(coin);
            var root = Root(b, name, at);
            root.gameObject.AddComponent<VaultMover>().Configure(Vector3.zero, null, Vector3.up, t => R.BridgeCoinAngle(coin, t),
                                                                 cuts: (from, to) => R.BridgeCoinCut(coin, from, to));
            TrueRound(YardKit.Cylinder(root, Names.BridgeCoinDeck, V(0f, -thick * .5f, 0f), Vector3.up, d, thick, grey, Solid.NoClimb))
                .AddComponent<CourseFloor>();
            CoinModel(root, name, d, thick, grey);

            float gearY = -thick - CoinGearUnder - CoinGearThick * .5f, gear = CoinGearReach - CoinTooth;
            YardKit.Cylinder(root, name + " gear", V(0f, gearY, 0f), Vector3.up, 2f * gear, CoinGearThick, grey, Solid.None);
            for (int n = 0; n < CoinTeeth; n++)
            {
                var turn = Quaternion.Euler(0f, n * 360f / CoinTeeth, 0f);
                YardKit.Box(root, name + " gear tooth", turn * V(0f, gearY, gear + CoinTooth * .5f), V(CoinToothWide, CoinGearThick, CoinTooth), grey, Solid.None, turn);
            }
            YardKit.Cylinder(root, name + " spindle", V(0f, gearY - CoinGearThick * .5f - CoinSpindleLong * .5f, 0f), Vector3.up, CoinSpindle, CoinSpindleLong,
                             grey, Solid.None);

            float top = CoinPillarTop;
            b.Cylinder(name + " pillar", V(at.x, deep, at.z), CoinPillar, top - deep, grey, false);
            b.Cylinder(name + " pillar collar", V(at.x, top - .45f, at.z), CoinPillar + .5f, .45f, grey, false);
        }

        // R929 (the user: "발판을 '금화' 모형으로"): a gold coin's look on a bridge coin, all pictures riding its root (no colliders:
        // the top stays the flat floor the Rules measure) - a reeded edge (CoinReeds notches round its side, CoinReedProud out),
        // a raised rim inside the gold cue rim, a ring of CoinBeads beads inside that, and in the middle a boss on an eight-pointed
        // star with CoinRays rays out toward the beads, CoinRelief proud of the top. Every count is a multiple of 8, so the look
        // repeats every 45 deg: the schedule's cut (BridgeCoinCut) turns the coin back by a multiple of 45 deg unseen.
        const int CoinReeds = 72, CoinBeads = 48, CoinRays = 8;
        const float CoinRelief = .04f, CoinReedWide = .07f, CoinReedProud = .05f, CoinRimAt = .4f, CoinRimBand = .3f, CoinBeadAt = .85f,
                    CoinBead = .16f, CoinStarSide = 1.6f, CoinBoss = .9f, CoinRayFrom = 1.3f, CoinRayWide = .12f;

        static void CoinModel(Transform root, string name, float d, float thick, Material grey)
        {
            float r = d * .5f, relief = CoinRelief * .5f;
            for (int n = 0; n < CoinReeds; n++)
            {
                var turn = Quaternion.Euler(0f, n * 360f / CoinReeds, 0f);
                YardKit.Box(root, name + " reed", turn * V(0f, -thick * .5f, r + CoinReedProud * .5f - .01f), V(CoinReedWide, thick - .06f, CoinReedProud),
                            grey, Solid.None, turn);
            }
            YardKit.Ring(root, name + " raised rim", V(0f, relief, 0f), Vector3.up, r - CoinRimAt, CoinRimBand, CoinRelief, BridgeRimSegments, grey, Solid.None);
            for (int n = 0; n < CoinBeads; n++)
            {
                float a = n * 2f * Mathf.PI / CoinBeads;
                YardKit.Cylinder(root, name + " bead", V((r - CoinBeadAt) * Mathf.Sin(a), relief, (r - CoinBeadAt) * Mathf.Cos(a)), Vector3.up, CoinBead,
                                 CoinRelief, grey, Solid.None);
            }
            // The star: two squares a quarter turn apart (eight points), the boss on it.
            for (int n = 0; n < 2; n++)
                YardKit.Box(root, name + " star", V(0f, relief, 0f), V(CoinStarSide, CoinRelief, CoinStarSide), grey, Solid.None, Quaternion.Euler(0f, n * 45f, 0f));
            YardKit.Cylinder(root, name + " boss", V(0f, CoinRelief, 0f), Vector3.up, CoinBoss, CoinRelief * 2f, grey, Solid.None);
            float to = r - CoinBeadAt - CoinBead, along = to - CoinRayFrom;
            for (int n = 0; n < CoinRays; n++)
            {
                var turn = Quaternion.Euler(0f, (n + .5f) * 360f / CoinRays, 0f);
                YardKit.Box(root, name + " ray", turn * V(0f, relief * .5f, CoinRayFrom + along * .5f), V(CoinRayWide, CoinRelief * .5f, along), grey, Solid.None, turn);
            }
        }

        // Two chains slung between coin i's pillar and coin i + 1's, BridgeChainSide either side of the middle line, from
        // BridgeChainBelow under the pillars' tops and sagging BridgeChainSag in the middle, under the seam: a link every
        // BridgeChainLink, turned a quarter each time. Pictures.
        const float BridgeChainLink = .42f, BridgeChainSag = .9f, BridgeChainBelow = .5f, BridgeChainSide = .85f;

        static void CoinChains(CourseBuilder b, int i)
        {
            float r = CoinPillar * .5f, attach = Mathf.Sqrt(r * r - BridgeChainSide * BridgeChainSide), x = F(R.BridgeCoinX), y = CoinPillarTop - BridgeChainBelow;
            float za = F(R.BridgeCoinZ(i)) + attach, zb = F(R.BridgeCoinZ(i + 1)) - attach, run = zb - za;
            int links = Mathf.Max(2, Mathf.RoundToInt(run / BridgeChainLink));
            for (int s = -1; s <= 1; s += 2)
                for (int n = 0; n < links; n++)
                {
                    float u = (n + .5f) / links, slope = -BridgeChainSag * 4f * (1f - 2f * u) / run;
                    var at = V(x + s * BridgeChainSide, y - BridgeChainSag * 4f * u * (1f - u), za + u * run);
                    var size = n % 2 == 0 ? V(.08f, .22f, BridgeChainLink * 1.15f) : V(.22f, .08f, BridgeChainLink * 1.15f);
                    YardKit.Box(b.parent, "RV bridge chain " + (i + 1), at, size, RoyalVaultLook.Greybox, Solid.None, Quaternion.LookRotation(V(0f, slope, 1f).normalized, Vector3.up));
                }
        }

        // ------------------------------------------------------------------ beat bridge: the dial hammers (V04)

        // V04 (R725's mechanics): the axle HammerAxleAbove over the bridge at HammerAxleX; the head reaches radially
        // HammerInner..HammerOuter, so it passes 0.1 m over the coins, HammerAlong along the way and HammerAcross across it;
        // angle 0 hangs down and a positive turn sweeps -z at the bottom (back the way the pawns come). The head's collider is
        // R725's box (NoClimb, always seen through by the follow camera: it sweeps through its view), between two cranks from
        // the axle. R927 (v5 B-G5): the head is drawn as the box it is, with two bands round it standing 0.06 m proud, inside the
        // shell's 0.15 m. The dial (pictures) rides the root.
        // The hit (R927, v5 3.4, the v4 "hammer knock-off"): one shell a hammer, every hit a knockdown of HammerKnockdown, the
        // push HammerSidePush (its cap too) mostly sideways - HammerAlongShare along the sweep (-z at the bottom), the rest
        // straight out from the head's middle line (x HammerAxleX) to the side the hips are on - and HammerLift up, so a hit
        // throws the pawn off the rail-less bridge into the pit (CP2); one hit a pass.
        // R928 (v6 3): the axle stands over a seam (HammerAxleZ = BridgeSeamZ) and the head hangs down across the seam's
        // crossing. The frame stands outside the coins, on the seam's line (where no coin reaches): two NoClimb posts
        // (HammerPostX, HammerPostSide square, from the deep vault to HammerPostOver over the axle; solid, as a struck pawn
        // flies at them) carry the axle on trunnions, and the dial at DialX hangs between the west post and the coins' rims,
        // clear of every body on them. The floor under the head turns, so the warning is on lamps on the posts (BridgeCues).
        const float HammerPostSide = .6f, HammerPostGap = .25f, HammerPostOver = .45f;

        // The x of hammer posts' middles: on the west (side -1) HammerPostGap west of the dial's west face, on the east as far
        // from the axle.
        static float HammerPostX(int side) =>
            F(R.HammerAxleX) + side * (F(R.HammerAxleX - R.DialX + R.DialThick / 2) + HammerPostGap + HammerPostSide * .5f);

        static void Hammer(CourseBuilder b, Transform section, int i)
        {
            var grey = RoyalVaultLook.Greybox;
            float z = F(R.HammerAxleZ[i]), axle = F(R.Gallery + R.HammerAxleAbove), mid = F(R.HammerAxleX);
            var root = Root(b, Names.Hammer(i), V(mid, axle, z));
            var spinner = root.gameObject.AddComponent<Spinner>();
            spinner.Configure(Vector3.right, F(R.HammerDegreesPerSecond));
            spinner.SetPhase(F(R.HammerPhase(i)));   // its angle is then HammerDegreesPerSecond x (Now + phase): HammerAngle

            float headY = -F((R.HammerInner + R.HammerOuter) / 2), headTall = F(R.HammerOuter - R.HammerInner);
            float across = F(R.HammerAcross), along = F(R.HammerAlong), inner = F(R.HammerInner), crankX = across * .5f + .15f;
            var head = Part(root, Names.HammerHead, V(0f, headY, 0f), V(across, headTall, along), Solid.NoClimb);
            SeeThrough(head, true);
            for (int s = -1; s <= 1; s += 2)
            {
                Part(root, "RV hammer head band", V(s * (across * .5f - .25f), headY, 0f), V(.2f, headTall + .12f, along + .12f), Solid.None);
                Part(root, "RV hammer crank", V(s * crankX, -inner * .5f, 0f), V(.2f, inner, .5f), Solid.None);
            }

            // The dial at DialX, the axle from post to post through it, the posts and their trunnions.
            float west = HammerPostX(-1) - mid, east = HammerPostX(1) - mid, half = HammerPostSide * .5f, deep = F(R.DeepFloorY);
            Dial(root, F(R.DialX) - mid);
            YardKit.Cylinder(root, "RV hammer axle", V((west + east) * .5f, 0f, 0f), Vector3.right, .5f, east - west, grey, Solid.None);
            for (int s = -1; s <= 1; s += 2)
            {
                float x = HammerPostX(s);
                Block(b, "RV hammer post " + (i + 1) + (s < 0 ? " W" : " E"), x - half, x + half, deep, axle + HammerPostOver, z - half, z + half);
                YardKit.Cylinder(b.parent, "RV hammer trunnion " + (i + 1), V(x, axle, z), Vector3.right, .9f, .55f, grey, Solid.None);
            }

            var impact = YardKit.Shell(root, Names.Hit(Names.Hammer(i)), V(0f, headY, 0f), V(across + .3f, headTall + .3f, along + .3f), F(R.HammerSidePush));
            impact.solid = head.GetComponent<BoxCollider>();
            impact.knockdownSpeed = impact.minSpeed;   // every hit knocks down (R929: the head moves ~5.2 m/s at hip radius)
            impact.knockdownSeconds = F(R.HammerKnockdown);
            impact.speedScale = 0f;
            impact.maxPush = F(R.HammerSidePush);
            impact.lift = F(R.HammerLift);
            impact.alongShare = F(R.HammerAlongShare);   // the rest of the push straight out from the head's middle line
            impact.replaceSpeed = true;
            impact.cooldown = 3f;   // under a turn (R929: 360 / HammerDegreesPerSecond, 4.7 s)
            // R725 bot probe: a knocked-down pawn is let through the head for as long as the head can be at body height in
            // one pass (2 x HammerBodyHalfAngle at HammerDegreesPerSecond, R929: 1.53 s), not 1 s: the floored pawn slides back the
            // way the head sweeps, so the head stays over it for up to 1.5 s, and when the 1 s ran out inside the head the box
            // took it back and threw it out at 12-17 m/s. YardImpact still takes it back as soon as it is clear.
            impact.ghostSeconds = F(2 * R.HammerBodyHalfAngle / R.HammerDegreesPerSecond) + .1f;
            impact.course = section;
            impact.forwardShare = .6f;
        }

        // The chess-clock dial riding a hammer's root, `x` from the axle: a disc DialDiameter x DialThick on the axle, and on
        // its face toward the bridge a bezel, twelve ticks (the quarters longer) and a crown hub.
        static void Dial(Transform root, float x)
        {
            float d = F(R.DialDiameter), face = x + F(R.DialThick) * .5f;
            YardKit.Cylinder(root, "RV dial", V(x, 0f, 0f), Vector3.right, d, F(R.DialThick), RoyalVaultLook.Greybox, Solid.None);
            YardKit.Ring(root, "RV dial bezel", V(face + .04f, 0f, 0f), Vector3.right, d * .5f - .2f, .3f, .08f, 32, RoyalVaultLook.Greybox, Solid.None);
            for (int t = 0; t < 12; t++)
            {
                var turn = Quaternion.AngleAxis(t * 30f, Vector3.right);
                float tick = t % 3 == 0 ? .6f : .35f;
                YardKit.Box(root, "RV dial tick", V(face + .04f, 0f, 0f) + turn * V(0f, d * .5f - .55f - tick * .5f, 0f), V(.08f, tick, .14f),
                            RoyalVaultLook.Greybox, Solid.None, turn);
            }
            YardKit.Cylinder(root, "RV dial hub", V(face + .1f, 0f, 0f), Vector3.right, 1.2f, .2f, RoyalVaultLook.Greybox, Solid.None);
            for (int p = 0; p < 5; p++)
            {
                var turn = Quaternion.AngleAxis(p * 72f, Vector3.right);
                YardKit.Box(root, "RV dial crown point", V(face + .22f, 0f, 0f) + turn * V(0f, .45f, 0f), V(.08f, .3f, .14f), RoyalVaultLook.Greybox, Solid.None, turn);
            }
        }

        // ------------------------------------------------------------------ beat climb: the landing (CP3)

        // R928 (v6 4): the climb landing x LandingX0..LandingX1 at Gallery, z LandingZ0..LandingZ1, the climb face standing on
        // its north edge. Rails just outside its edges, over the pit: west and east their whole length (corners too), south but
        // for the bridge's crossing (|x - BridgeCoinX| <= BridgeCrossHalf, as J1's north edge), north beside the face (|x| >
        // FaceX1, where the vault block ends) - the face closes the rest, and the NoClimb cheeks on its ends (Climb) keep its
        // plates' sides from being climbed. The crown circle is a picture; the crossing's lip is BridgeCues'.
        const float LandingCircle = 4f;

        static void ClimbLanding(CourseBuilder b)
        {
            float x0 = F(R.LandingX0), x1 = F(R.LandingX1), z0 = F(R.LandingZ0), z1 = F(R.LandingZ1), y = F(R.Gallery), rail = F(R.RailThick);
            float mid = F(R.BridgeCoinX), cross = F(R.BridgeCrossHalf), f0 = F(R.FaceX0), f1 = F(R.FaceX1);
            Slab(b, Names.Landing, x0, x1, z0, z1, y);
            Rail(b, "RV rail landing W", x0 - rail, x0, z0 - rail, z1 + rail, y);
            Rail(b, "RV rail landing E", x1, x1 + rail, z0 - rail, z1 + rail, y);
            Rail(b, "RV rail landing S-W", x0, mid - cross, z0 - rail, z0, y);
            Rail(b, "RV rail landing S-E", mid + cross, x1, z0 - rail, z0, y);
            Rail(b, "RV rail landing N-W", x0, f0, z1, z1 + rail, y);
            Rail(b, "RV rail landing N-E", f1, x1, z1, z1 + rail, y);
            CrownCircle(b, "RV landing crown circle", V((x0 + x1) * .5f, y, (z0 + z1) * .5f), LandingCircle);
        }

        // ------------------------------------------------------------------ the cues of these beats

        // R928 (v6 3): the bridge's cues. Static gold: a lip on J1's north edge and one on the landing's south edge across the
        // crossing (|x - BridgeCoinX| <= BridgeCrossHalf: where the rails open). Riding each coin: its gold rim and lamp (CoinMarks). On
        // each hammer's two posts a lamp - a sleeve HammerLampProud round the post from HammerLampFrom to HammerLampTo over the
        // bridge (HammerCue: Stop while the head is at body height, Warn in the second before, Go for a second after, Off
        // otherwise): the floor under the head turns, so the warning stands by the axle, either side of the way.
        const float HammerLampProud = .03f, HammerLampFrom = .3f, HammerLampTo = 2.3f;

        static void BridgeCues(CourseBuilder b)
        {
            var gold = RoyalVaultLook.CueGold;
            float gallery = F(R.Gallery), mid = F(R.BridgeCoinX), cross = F(R.BridgeCrossHalf), j1 = F(R.J1Z1), landing = F(R.LandingZ0);
            CuePicture(b, "Cue J1 lip bridge", V(mid - cross, gallery, j1 - Lip), V(mid + cross, gallery + LipThick, j1), gold);
            CuePicture(b, "Cue landing lip bridge", V(mid - cross, gallery, landing), V(mid + cross, gallery + LipThick, landing + Lip), gold);
            for (int i = 0; i < R.BridgeCoinCount; i++) CoinMarks(b, i);
            float half = HammerPostSide * .5f + HammerLampProud;
            for (int i = 0; i < R.HammerAxleZ.Length; i++)
            {
                int h = i;
                float z = F(R.HammerAxleZ[h]);
                for (int s = -1; s <= 1; s += 2)
                {
                    float x = HammerPostX(s);
                    Watch(CuePicture(b, "Cue hammer lamp " + (h + 1) + (s < 0 ? " W" : " E"), V(x - half, gallery + HammerLampFrom, z - half),
                                     V(x + half, gallery + HammerLampTo, z + half), RoyalVaultLook.CueRed), t => R.HammerCue(h, t));
                }
            }
        }

        // R928 (v6 3) / R929: coin i's cues, riding it (under its root, so they turn with it; no colliders): a gold rim round the
        // top (a top to land on, as every fixed stack's and every scale pan's; BridgeRimSegments, a multiple of 8, so it repeats
        // every 45 deg as the coin's look does) and a lamp on its boss, round (CoinLamp): Go while the coin stands still, Warn
        // in the moment before it sets off again, Stop while it turns (BridgeCoinCue). The coin's own turning shows its way.
        const int BridgeRimSegments = 40;
        const float CoinLamp = .7f;

        static void CoinMarks(CourseBuilder b, int i)
        {
            var root = Built(b, Names.BridgeCoin(i));
            if (root == null) return;
            int coin = i;   // copied: the lambda keeps its own
            var marks = new GameObject("Cue bridge coin " + (i + 1)).transform;
            marks.SetParent(root, false);
            float r = F(R.BridgeCoinDiameter) * .5f;
            YardKit.Ring(marks, marks.name + " rim", V(0f, .005f, 0f), Vector3.up, r - .08f, .15f, LipThick, BridgeRimSegments, RoyalVaultLook.CueGold, Solid.None);
            var lamp = new GameObject("Cue bridge coin " + (i + 1) + " lamp").transform;
            lamp.SetParent(root, false);
            YardKit.Cylinder(lamp, lamp.name + " disc", V(0f, CoinRelief * 2f + LipThick * .5f, 0f), Vector3.up, CoinLamp, LipThick, RoyalVaultLook.CueGreen, Solid.None);
            Watch(lamp.gameObject, t => R.BridgeCoinCue(coin, t));
        }
    }
}
