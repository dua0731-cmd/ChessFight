using UnityEngine;
using R = ChessFight.Network.RoyalVaultRules;
using Solid = ChessFight.PawnRush.YardKit.Solid;

namespace ChessFight.PawnRush
{
    // Every gameplay cue of the royal vault, and nothing else: separate "Cue ..." pictures (no colliders) in the cue materials
    // only - static CueGold on the edges to jump or climb from or to (the bars' lines and the climb face's handholds ride
    // their movers); VaultCue for the moving machines (Off hidden, Go green, Warn red blinking, Stop red), each reading its own
    // RoyalVaultRules query and nothing of the machine itself; the belts' ink slats (VaultSlats from BeltTravel), each slat
    // carrying an emerald (a grey picture beside it on the slat's holder); the round door's countdown words (VaultCue text
    // from DoorSign, R725's). Built last: the piston rows, the bars, the climb drawers, the roof drawers, the leaves, the
    // chandeliers, the carts' docks, the pans and the board's tiles they ride or mark exist by now. Every index a lambda reads
    // is copied inside its loop first (PITFALLS #91). The gallery's and the ramp's hole glows are their RollingSpawners' own
    // "Cue ..." pictures (the rolls are the round's seed's, not a Rules function of the clock).
    public static partial class RoyalVaultBuilder
    {
        static void Cues(CourseBuilder b)
        {
            GoldEdges(b);
            TowerLamps(b);
            KeyLamps(b);
            BarCues(b);
            DoorStrips(b);
            HammerPatches(b);
            ClimbCues(b);
            RoofDrawerFaces(b);
            PressBand(b);
            Belts(b);
            LeafRims(b);
            ForkThreeCues(b);
            StampBands(b);
            PanCues(b);
            DoorCues(b);
            BoardRims(b);
        }

        static GameObject CuePicture(CourseBuilder b, string name, Vector3 a, Vector3 c, Material material) =>
            b.Box(name, a, c, material, false, false);

        static void Watch(GameObject cue, System.Func<double, R.Cue> state) => cue.AddComponent<VaultCue>().Configure(state);

        // A lip's width into its floor and its thickness over it; a lamp strip's depth behind a lip.
        const float Lip = .15f, LipThick = .02f, LampDeep = .2f;

        // ------------------------------------------------------------------ static gold: where to jump or climb from and to

        static void GoldEdges(CourseBuilder b)
        {
            var gold = RoyalVaultLook.CueGold;
            float ground = F(R.Ground), gallery = F(R.Gallery), roof = F(R.Roof), high = F(R.RoofHigh);
            // The coin take-offs on the forecourt's north edge and the landings on J1's south edge.
            float inner = TakeoffInner, outer = TakeoffOuter, fz = F(R.ForecourtZ1);
            CuePicture(b, "Cue forecourt lip W", V(-outer, ground, fz - Lip), V(-inner, ground + LipThick, fz), gold);
            CuePicture(b, "Cue forecourt lip E", V(inner, ground, fz - Lip), V(outer, ground + LipThick, fz), gold);
            float landIn = LandingInner, landOut = LandingOuter, jz = F(R.J1Z0);
            CuePicture(b, "Cue J1 lip W", V(-landOut, gallery, jz), V(-landIn, gallery + LipThick, jz + Lip), gold);
            CuePicture(b, "Cue J1 lip E", V(landIn, gallery, jz), V(landOut, gallery + LipThick, jz + Lip), gold);
            // A rim round every fixed stack's top (the piston rows wear their hop lamps instead: TowerLamps).
            float lane = F(R.TowerLaneX);
            for (int k = 1; k <= R.TowerCount; k++)
            {
                if (R.TowerMoves(k)) continue;
                float top = F(R.TowerTop(k)) + .005f, z = F(R.TowerZ(k)), half = F(R.TowerDiameter(k)) * .5f;
                for (int s = -1; s <= 1; s += 2)
                    YardKit.Ring(b.parent, "Cue coin rim " + (s < 0 ? "W" : "E") + k, V(s * lane, top, z), Vector3.up, half - .08f, .15f, LipThick, 24, gold, Solid.None);
            }
            // J1's two mouths: the walkway's on its north edge, the bridge's on its east edge.
            float w0 = F(R.WalkX0), w1 = F(R.WalkX1), j1 = F(R.J1Z1), jx = F(R.J1X1);
            CuePicture(b, "Cue J1 lip walkway", V(w0, gallery, j1 - Lip), V(w1, gallery + LipThick, j1), gold);
            CuePicture(b, "Cue J1 lip bridge", V(jx - Lip, gallery, F(R.BridgeZ0)), V(jx, gallery + LipThick, F(R.BridgeZ1)), gold);
            // The hop: the ledge's north edge and V2's south edge; the drop opening's edge.
            float hop0 = F(R.HopZ0), hop1 = F(R.HopZ1), v2 = F(R.V2Z1);
            CuePicture(b, "Cue hop lip S", V(F(R.ShelfX0), roof, hop0 - Lip), V(F(R.ShelfX1), roof + LipThick, hop0), gold);
            CuePicture(b, "Cue hop lip N", V(F(R.V2X0), high, hop1), V(F(R.V2X1), high + LipThick, hop1 + Lip), gold);
            CuePicture(b, "Cue drop lip", V(F(R.DropX0), high, v2 - Lip), V(F(R.DropX1), high + LipThick, v2), gold);
        }

        // ------------------------------------------------------------------ the coins' pistons and the gold key

        // R927 (v5 3.1): the piston rows' hop lamps - a ring round each moving top, riding its piston (TowerCue of the hop onto
        // that row: Go while a run hop off the row before, pressed now, lands and still will TowerHopWarnSeconds on; Warn in
        // that last part of the window; Stop otherwise) - and J1's edge lamps, a strip behind each landing lip (TowerCue of
        // the hop off the last row onto J1). A player reads the lamp of the top ahead.
        static void TowerLamps(CourseBuilder b)
        {
            float gallery = F(R.Gallery), jz = F(R.J1Z0);
            for (int k = R.TowerPistonFirst; k <= R.TowerCount; k++)
                for (int s = -1; s <= 1; s += 2)
                {
                    int kk = k, ss = s;
                    var piston = Built(b, Names.CoinPiston(kk, ss));
                    if (piston == null) continue;
                    float half = F(R.TowerDiameter(kk)) * .5f;
                    var ring = new GameObject("Cue coin ring " + (ss < 0 ? "W" : "E") + kk).transform;
                    ring.SetParent(piston, false);
                    ring.localPosition = V(0f, .005f, 0f);
                    YardKit.Ring(ring, ring.name + " band", Vector3.zero, Vector3.up, half - .08f, .15f, LipThick, 24, RoyalVaultLook.CueRed, Solid.None);
                    Watch(ring.gameObject, t => R.TowerCue(kk, ss, t));
                }
            for (int s = -1; s <= 1; s += 2)
            {
                int ss = s;
                float x0 = ss < 0 ? -LandingOuter : LandingInner, x1 = ss < 0 ? -LandingInner : LandingOuter;
                Watch(CuePicture(b, "Cue J1 lamp " + (ss < 0 ? "W" : "E"), V(x0, gallery, jz + Lip), V(x1, gallery + LipThick, jz + Lip + LampDeep), RoyalVaultLook.CueRed),
                      t => R.TowerCue(R.TowerCount + 1, ss, t));
            }
        }

        // R927 (v5 3.2): the gold key's lane lamps, a strip on each lane's row-KeyRow top near its far edge, inside the row's ring
        // and riding its piston where it has one (KeyCue: Stop while the bit is within reach of the lane's line, Go while its
        // next pass is KeyGoSeconds and more away, Warn between). Both lamps on the top ahead green: hop.
        static void KeyLamps(CourseBuilder b)
        {
            float far = F(R.TowerDiameter(R.KeyRow)) * .5f - .45f, top = F(R.TowerTop(R.KeyRow)), z = F(R.TowerZ(R.KeyRow)), lane = F(R.TowerLaneX);
            var size = V(.9f, LipThick, .3f);
            for (int s = -1; s <= 1; s += 2)
            {
                int ss = s;
                string name = "Cue key lamp " + (ss < 0 ? "W" : "E");
                GameObject lamp;
                if (R.TowerMoves(R.KeyRow))
                {
                    var piston = Built(b, Names.CoinPiston(R.KeyRow, ss));
                    if (piston == null) continue;
                    lamp = YardKit.Box(piston, name, V(0f, .005f + LipThick * .5f, far), size, RoyalVaultLook.CueRed, Solid.None);
                }
                else lamp = YardKit.Box(b.parent, name, V(ss * lane, top + .005f + LipThick * .5f, z + far), size, RoyalVaultLook.CueRed, Solid.None);
                Watch(lamp, t => R.KeyCue(ss, t));
            }
        }

        // ------------------------------------------------------------------ the low path

        // A gold line along each bar's top, riding it; a lamp on each bearing post (BarCue: Stop while the bar moves, Warn in a
        // hold's last BarWarnSeconds, Go otherwise; Off when BarLift makes it static).
        static void BarCues(CourseBuilder b)
        {
            float d = F(R.BarDiameter), length = F(R.BarLength), top = BarPostTop, x0 = F(R.LowPathX0), x1 = F(R.LowPathX1), rail = F(R.RailThick);
            for (int k = 0; k < R.BarZ.Length; k++)
            {
                int kk = k;
                var bar = Built(b, Names.Bar(kk));
                if (bar != null) YardKit.Box(bar, "Cue bar " + (kk + 1), V(0f, d * .5f + .005f, 0f), V(length - .6f, LipThick, d * .45f), RoyalVaultLook.CueGold, Solid.None);
                float z = F(R.BarZ[kk]);
                Watch(CuePicture(b, "Cue bar lamp " + (kk + 1) + " W", V(x0 - .15f, top, z - .15f), V(x0 + .05f, top + .25f, z + .15f), RoyalVaultLook.CueRed),
                      t => R.BarCue(kk, t));
                Watch(CuePicture(b, "Cue bar lamp " + (kk + 1) + " E", V(x1 - .05f, top, z - .15f), V(x1 + rail, top + .25f, z + .15f), RoyalVaultLook.CueRed),
                      t => R.BarCue(kk, t));
            }
        }

        // A floor strip before each half of each door, its half's width (BulkheadCue: Go while the half's middle stays clear
        // BulkheadWarnSeconds and more, Warn in its last second, Stop while blocked).
        static void DoorStrips(CourseBuilder b)
        {
            float x = F(R.LowPathX), w = F(R.BulkheadHalfWidth), y = F(R.Ground);
            for (int d = 0; d < R.BulkheadZ.Length; d++)
                for (int s = -1; s <= 1; s += 2)
                {
                    int dd = d, side = s;
                    float z = F(R.BulkheadZ[dd]), x0 = side < 0 ? x - w + .1f : x + .1f, x1 = side < 0 ? x - .1f : x + w - .1f;
                    Watch(CuePicture(b, "Cue door " + (dd + 1) + (side < 0 ? " W" : " E"), V(x0, y + .005f, z - 1.6f), V(x1, y + .025f, z - .6f),
                                     RoyalVaultLook.CueRed), t => R.BulkheadCue(dd, side, t));
                }
        }

        // ------------------------------------------------------------------ the risky way

        // R725's hammer lamps laid on the walkway as the art's strike patches (HammerCue: Stop at body height, Warn in the second
        // before it, Go for a second after). R927 (v5 B-G1): each patch covers its zone - a box x WalkX0 + 0.3..WalkX1 - 0.3, z
        // axle -+ HammerZoneHalf - where spec v3's 5.4 m disc left the zone's ends and sides dark (a pawn waiting just off the
        // disc in the rest cell was still hit).
        static void HammerPatches(CourseBuilder b)
        {
            float x0 = F(R.WalkX0) + .3f, x1 = F(R.WalkX1) - .3f, y = F(R.Gallery), zone = F(R.HammerZoneHalf);
            for (int i = 0; i < R.HammerAxleZ.Length; i++)
            {
                int h = i;
                float z = F(R.HammerAxleZ[h]);
                Watch(CuePicture(b, "Cue hammer patch " + (h + 1), V(x0, y + .005f, z - zone), V(x1, y + .025f, z + zone), RoyalVaultLook.CueRed),
                      t => R.HammerCue(h, t));
            }
        }

        // The climb face: three gold handholds a file - on the low plate, riding the drawer's front, on the high plate - and a
        // lamp a file at the face's top (ClimbLampY), facing -z (ClimbFileCue: Stop while its drawer is out or moving, Warn in
        // the rest's last ClimbWarnSeconds, Go while the next punch is ClimbGoSeconds and more away, Off between).
        static void ClimbCues(CourseBuilder b)
        {
            var gold = RoyalVaultLook.CueGold;
            float front = F(R.ClimbFaceFrontZ), foot = F(R.FaceFoot), low = F(R.ClimbBandLow), high = F(R.ClimbBandHigh), top = F(R.FaceTop);
            float plate = F(R.ClimbPlate), wide = F(R.ClimbFileWide), handle = wide * .4f;
            for (int k = 0; k < R.ClimbFiles; k++)
            {
                int kk = k;
                float x = F(R.ClimbFileX(kk));
                CuePicture(b, "Cue handle " + kk + " low", V(x - handle * .5f, (foot + low) * .5f - .06f, front - .06f), V(x + handle * .5f, (foot + low) * .5f + .06f, front), gold);
                CuePicture(b, "Cue handle " + kk + " high", V(x - handle * .5f, (high + top) * .5f - .06f, front - .06f), V(x + handle * .5f, (high + top) * .5f + .06f, front), gold);
                var drawer = Built(b, Names.ClimbDrawer(kk));
                if (drawer != null) YardKit.Box(drawer, "Cue handle " + kk + " drawer", V(0f, 0f, -plate * .5f - .03f), V(handle, .12f, .06f), gold, Solid.None);
                Watch(CuePicture(b, "Cue file lamp " + kk, V(x - wide * .5f + .25f, F(R.ClimbLampY) - .1f, front - .08f), V(x + wide * .5f - .25f, F(R.ClimbLampY) + .1f, front - .02f),
                                 RoyalVaultLook.CueRed), t => R.ClimbFileCue(kk, t));
            }
        }

        // R725's drawer face lamps, riding each roof drawer's root just off its front (DrawerCue: Warn in the rest's last
        // second, Stop while out or moving, Off in the cabinet).
        static void RoofDrawerFaces(CourseBuilder b)
        {
            float face = F(R.DrawerTravel / 2) + .01f, length = F(R.DrawerLong) - .2f;
            for (int k = 0; k < R.DrawerZ.Length; k++)
            {
                int d = k;
                var root = Built(b, Names.RoofDrawer(d));
                if (root == null) continue;
                Watch(YardKit.Box(root, "Cue roof drawer face " + (d + 1), V(-face, 0f, 0f), V(LipThick, RoofDrawerTall - .2f, length), RoyalVaultLook.CueRed, Solid.None),
                      t => R.DrawerCue(d, t));
            }
        }

        // ------------------------------------------------------------------ the safe way

        // The press band on the court's floor, under the medallion's rings (PressCue: Stop in the landing's wave, Go while a
        // runner may step in, Warn from too late through the fall).
        static void PressBand(CourseBuilder b)
        {
            float y = F(R.Gallery);
            Watch(CuePicture(b, "Cue press band", V(F(R.CourtX0), y + .005f, F(R.PressBandZ0)), V(F(R.CourtX1), y + .025f, F(R.PressBandZ1)), RoyalVaultLook.CueRed),
                  t => R.PressCue(t));
        }

        // Each belt: a strip across its mouth (BeltCue: always Stop, all run back) and ink slats that ride its travel (VaultSlats
        // along its own axis: the bridge's +x, the strip's and the low path's +z), each slat with an emerald on it. A slat is an
        // empty "RV ..." holder (VaultSlats moves it) carrying the ink bar and the emerald, so no grey picture sits under a Cue
        // object. R927 (v5 3.3): the low path's belt (BeltLow) too, its slats pitched to fit its length a whole number of
        // times and its emeralds smaller and lower (the lifting bars' low pose passes 0.05 m over the belt).
        const float BridgeSlatPitch = 1.5f, StripSlatPitch = 2f, LowSlatPitch = 2f, SlatWide = .2f;

        static void Belts(CourseBuilder b)
        {
            float y = F(R.Gallery);
            float bx0 = F(R.BridgeX0), bx1 = F(R.BridgeX1), bz0 = F(R.BridgeZ0), bz1 = F(R.BridgeZ1);
            Watch(CuePicture(b, "Cue bridge belt", V(bx0 + .1f, y + .005f, bz0), V(bx0 + .5f, y + .025f, bz1), RoyalVaultLook.CueRed), t => R.BeltCue(R.BeltBridge, t));
            Slats(b, "bridge", R.BeltBridge, V(0f, y, (bz0 + bz1) * .5f), Vector3.right, bx0, bx1 - bx0, BridgeSlatPitch, V(SlatWide, LipThick, bz1 - bz0 - .4f));

            float sx0 = F(R.StripBeltX0), sx1 = F(R.StripBeltX1), sz0 = F(R.StripZ0), sz1 = F(R.StripZ1);
            Watch(CuePicture(b, "Cue strip belt", V(sx0, y + .005f, sz0 + .1f), V(sx1, y + .025f, sz0 + .5f), RoyalVaultLook.CueRed), t => R.BeltCue(R.BeltStrip, t));
            Slats(b, "strip", R.BeltStrip, V((sx0 + sx1) * .5f, y, 0f), Vector3.forward, sz0, sz1 - sz0, StripSlatPitch, V(sx1 - sx0 - .2f, LipThick, SlatWide));

            float ground = F(R.Ground), lx0 = F(R.LowPathX0), lx1 = F(R.LowPathX1), lz0 = F(R.LowBeltZ0), lz1 = F(R.LowBeltZ1);
            Watch(CuePicture(b, "Cue low belt", V(lx0, ground + .005f, lz0 + .1f), V(lx1, ground + .025f, lz0 + .5f), RoyalVaultLook.CueRed), t => R.BeltCue(R.BeltLow, t));
            float lowPitch = (lz1 - lz0) / Mathf.Max(1, Mathf.RoundToInt((lz1 - lz0) / LowSlatPitch));
            Slats(b, "low", R.BeltLow, V((lx0 + lx1) * .5f, ground, 0f), Vector3.forward, lz0, lz1 - lz0, lowPitch, V(lx1 - lx0 - .2f, LipThick, SlatWide), .12f, .1f);
        }

        // Holders "RV <belt> slat k" every `pitch` along `axis` over start..start + length (their other coordinates `at`'s), each
        // with "Cue <belt> slat k" (ink, `size`) and "RV <belt> emerald k" (`gem` across, its middle `gemY` over the belt) on it,
        // and the VaultSlats that moves them.
        static void Slats(CourseBuilder b, string belt, int which, Vector3 at, Vector3 axis, float start, float length, float pitch, Vector3 size,
                          float gem = .22f, float gemY = .2f)
        {
            int count = Mathf.RoundToInt(length / pitch);
            var slats = new Transform[count];
            for (int k = 0; k < count; k++)
            {
                var holder = new GameObject("RV " + belt + " slat " + k).transform;
                holder.SetParent(b.parent, false);
                holder.localPosition = at + axis * (start + k * pitch);
                YardKit.Box(holder, "Cue " + belt + " slat " + k, V(0f, .005f + LipThick * .5f, 0f), size, RoyalVaultLook.Ink, Solid.None);
                YardKit.Box(holder, "RV " + belt + " emerald " + k, V(0f, gemY, 0f), V(gem, gem, gem), RoyalVaultLook.Greybox, Solid.None, Quaternion.Euler(45f, 0f, 45f));
                slats[k] = holder;
            }
            var mover = new GameObject("RV " + belt + " slats");
            mover.transform.SetParent(b.parent, false);
            mover.AddComponent<VaultSlats>().Configure(which, slats, start, length, pitch, axis);
        }

        // A strip along each leaf's lifting (rail-side) edge, riding the leaf (PlateCue: Warn during the warning, Stop while
        // tilted, Off otherwise).
        static void LeafRims(CourseBuilder b)
        {
            float wide = F(R.PlateWide), length = F(R.PlateLong);
            for (int row = 0; row < 2; row++)
                for (int i = 0; i < R.PlateCount; i++)
                {
                    int r = row;
                    var root = Built(b, Names.Leaf(r, i));
                    if (root == null) continue;
                    Watch(YardKit.Box(root, "Cue leaf rim " + (r == 0 ? "W" : "E") + (i + 1), V(wide - .075f, .012f, length * .5f), V(.15f, LipThick, length - .1f),
                                      RoyalVaultLook.CueRed, Solid.None), t => R.PlateCue(r, t));
                }
        }

        // ------------------------------------------------------------------ Act 3 (spec v5 4)

        // Fork 3 (v5 4.1-4.3): a gold lip on the terrace's edge at the chandeliers' launch and one on the mint landing's edge
        // opposite it; a ring riding each chandelier's deck (ChandelierCue: Go while it stays level ChandelierGoSeconds and more,
        // Warn in its level's last ChandelierWarnSeconds, Stop while tipped, Off between); at each cart dock a gold lip on the
        // floor's edge and a lamp behind it (CartCue of that end: Go while the cart stands docked there with more than
        // CartWarnSeconds left, Warn in them, Stop while it is away) - the terrace's for boarding, the mint landing's for alighting.
        static void ForkThreeCues(CourseBuilder b)
        {
            var gold = RoyalVaultLook.CueGold;
            float y = F(R.Terrace), south = F(R.TerraceZ1), north = F(R.MintLandingZ0), l0 = F(R.ChandelierLipX0), l1 = F(R.ChandelierLipX1);
            CuePicture(b, "Cue chandelier lip", V(l0, y, south - Lip), V(l1, y + LipThick, south), gold);
            CuePicture(b, "Cue chandelier landing lip", V(l0, y, north), V(l1, y + LipThick, north + Lip), gold);
            float half = F(R.ChandelierDiameter) * .5f;
            for (int k = 0; k < R.ChandelierZ.Length; k++)
            {
                int kk = k;
                var deck = Built(b, Names.Chandelier(kk));
                if (deck == null) continue;
                var ring = new GameObject("Cue chandelier rim " + (kk + 1)).transform;
                ring.SetParent(deck, false);
                ring.localPosition = V(0f, .005f, 0f);
                YardKit.Ring(ring, ring.name + " band", Vector3.zero, Vector3.up, half - .08f, .15f, LipThick, 32, RoyalVaultLook.CueRed, Solid.None);
                Watch(ring.gameObject, t => R.ChandelierCue(kk, t));
            }
            for (int track = 0; track < R.CartX0.Length; track++)
            {
                int tr = track;
                float x0 = F(R.CartX0[tr]), x1 = F(R.CartX1[tr]);
                string cart = "Cue cart " + (tr == 0 ? "A" : "B");
                CuePicture(b, cart + " lip S", V(x0, y, south - Lip), V(x1, y + LipThick, south), gold);
                CuePicture(b, cart + " lip N", V(x0, y, north), V(x1, y + LipThick, north + Lip), gold);
                Watch(CuePicture(b, cart + " lamp S", V(x0, y, south - Lip - LampDeep), V(x1, y + LipThick, south - Lip), RoyalVaultLook.CueRed),
                      t => R.CartCue(tr, R.CartSouth, t));
                Watch(CuePicture(b, cart + " lamp N", V(x0, y, north + Lip), V(x1, y + LipThick, north + Lip + LampDeep), RoyalVaultLook.CueRed),
                      t => R.CartCue(tr, R.CartNorth, t));
            }
        }

        // The minting line (v5 4.6): a band on the floor under each die - its footprint and its crush's reach along z, the
        // line's width (StampCue: Stop while the die falls, sits or rises, Warn in its up hold's last StampWarnSeconds, Go
        // otherwise). Standing off the red, a body is clear of the crush.
        static void StampBands(CourseBuilder b)
        {
            float y = F(R.Mint), x0 = F(R.MintLineX0), x1 = F(R.MintLineX1), reach = F(R.StampAlong / 2 + R.StampCrushBeyond);
            for (int k = 0; k < R.StampZ.Length; k++)
            {
                int kk = k;
                float z = F(R.StampZ[kk]);
                Watch(CuePicture(b, "Cue stamp band " + (kk + 1), V(x0, y + .005f, z - reach), V(x1, y + .025f, z + reach), RoyalVaultLook.CueRed),
                      t => R.StampCue(kk, t));
            }
        }

        // The scale room (v5 4.7): a ring riding each pan's deck (PanCue: Stop while it moves, Warn in a hold's last
        // PanWarnSeconds, Go otherwise - board on Go down, step off on Go up) and a gold lip on the balcony's edge at each pan's
        // landing.
        static void PanCues(CourseBuilder b)
        {
            float half = F(R.PanDiameter) * .5f, y = F(R.Finale), z = F(R.BalconyZ0), landing = F(R.PanLandingHalf);
            for (int p = 0; p < R.PanX.Length; p++)
            {
                int pp = p;
                string side = pp == 0 ? "A" : "B";
                var pan = Built(b, Names.Pan(pp));
                if (pan != null)
                {
                    var ring = new GameObject("Cue pan rim " + side).transform;
                    ring.SetParent(pan, false);
                    ring.localPosition = V(0f, .005f, 0f);
                    YardKit.Ring(ring, ring.name + " band", Vector3.zero, Vector3.up, half - .08f, .15f, LipThick, 32, RoyalVaultLook.CueRed, Solid.None);
                    Watch(ring.gameObject, t => R.PanCue(pp, t));
                }
                float x = F(R.PanX[pp]);
                CuePicture(b, "Cue balcony lip " + side, V(x - landing, y, z), V(x + landing, y + LipThick, z + Lip), RoyalVaultLook.CueGold);
            }
        }

        // The round door (v5 4.8): three lamps in a row over the opening on the wall's south face, "3 · 2 · 1" from the west
        // (DoorLampCue n: red while the countdown stands at n or above, so they go out three, two, one; all green while the
        // door is passable, all warning through its closing warning; dark otherwise), and R725's countdown words twice at eye
        // level either side of the opening (DoorSign: the digits in ink, "열림" green while passable, "닫힘" red blinking while it
        // is about to close, nothing otherwise), where the follow camera sees them from the balcony.
        const float DoorLampEvery = .9f, DoorLampOver = .75f, DoorLampDiameter = .6f, DoorCountdownX = 4.8f, DoorCountdownY = 2.4f;

        static void DoorCues(CourseBuilder b)
        {
            float z = F(R.DoorWallZ0), y = F(R.Finale), top = F(R.Finale + R.DoorCentreAbove + R.DoorOpeningRadius);
            for (int n = 1; n <= 3; n++)
            {
                int nn = n;
                Watch(YardKit.Cylinder(b.parent, "Cue door lamp " + nn, V((2 - nn) * DoorLampEvery, top + DoorLampOver, z - .03f), Vector3.forward, DoorLampDiameter, .04f,
                                       RoyalVaultLook.CueRed, Solid.None), t => R.DoorLampCue(nn, t));
            }
            for (int s = -1; s <= 1; s += 2) Countdown(b, "Cue door countdown " + (s < 0 ? "W" : "E"), V(s * DoorCountdownX, y + DoorCountdownY, z - .05f), 2f);
        }

        static void Countdown(CourseBuilder b, string name, Vector3 at, float size)
        {
            var text = RoyalVaultLook.Sign(b.parent, "", at, size);
            text.gameObject.name = name;
            text.gameObject.AddComponent<VaultCue>().ConfigureText(t => R.DoorSign(t, out _), t =>
            {
                R.DoorSign(t, out var look);
                return look;
            });
        }

        // The board (v5 4.9): a rim riding each tile along its top's four edges (BoardCue: Warn while the tile is warned, Stop
        // while it opens, hangs open or closes, Off otherwise) - a warned square blinks red, an open one stays red.
        const float BoardRimBand = .1f;

        static void BoardRims(CourseBuilder b)
        {
            float tile = F(R.BoardTile), y = F(R.BoardTileThick) + .005f + LipThick * .5f, band = BoardRimBand;
            for (int file = 1; file <= R.BoardFiles; file++)
                for (int rank = 1; rank <= R.BoardRanks; rank++)
                {
                    if (!R.BoardTileRank(rank)) continue;
                    int ff = file, rr = rank;
                    string name = Names.BoardTile(ff, rr);
                    var tileRoot = Built(b, name);
                    if (tileRoot == null) continue;
                    var rim = new GameObject("Cue board rim " + name.Substring(name.Length - 2)).transform;
                    rim.SetParent(tileRoot, false);
                    var red = RoyalVaultLook.CueRed;
                    YardKit.Box(rim, rim.name + " S", V(tile * .5f, y, -(tile - band) * .5f), V(tile, LipThick, band), red, Solid.None);
                    YardKit.Box(rim, rim.name + " N", V(tile * .5f, y, (tile - band) * .5f), V(tile, LipThick, band), red, Solid.None);
                    YardKit.Box(rim, rim.name + " W", V(band * .5f, y, 0f), V(band, LipThick, tile - 2f * band), red, Solid.None);
                    YardKit.Box(rim, rim.name + " E", V(tile - band * .5f, y, 0f), V(band, LipThick, tile - 2f * band), red, Solid.None);
                    Watch(rim.gameObject, t => R.BoardCue(ff, rr, t));
                }
        }
    }
}
