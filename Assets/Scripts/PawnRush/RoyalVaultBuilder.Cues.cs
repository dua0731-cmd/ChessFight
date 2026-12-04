using UnityEngine;
using R = ChessFight.Network.RoyalVaultRules;
using Solid = ChessFight.PawnRush.YardKit.Solid;

namespace ChessFight.PawnRush
{
    // Every gameplay cue of the royal vault, and nothing else: separate "Cue ..." pictures (no colliders) in the cue materials
    // only - static CueGold on the edges to jump or climb from or to and round the tops to land on; VaultCue for the moving
    // machines (Off hidden, Go green, Warn red blinking, Stop red), each reading its own RoyalVaultRules query and nothing of
    // the machine itself (R958: but the guards' lamps and "!"s, which read their guard's state through VaultGuards - the
    // authority's, not the clock's - the Guards partial's GuardCues); the round door's countdown words (VaultCue text from
    // DoorSign, R725's). Built last: the parts the cues ride or mark exist by now. Every index a lambda reads is copied
    // inside its loop first (PITFALLS #91). The ramp's
    // hole glows are its RollingSpawner's own "Cue ..." pictures (the rolls are the round's seed's, not a Rules function of the
    // clock).
    // R928 (v6): this file holds Cues (the order), the helpers every cue function shares (CuePicture, Watch, Countdown, the
    // lip sizes) and the north half's cues - the scales' lips and rims, the door's lamps and countdowns, the board's rims.
    // The south half's (CoinCues, GemCues, GuardCues, BridgeCues, ClimbCues, RoofCues) stand in its own partials, beside their
    // machines.
    public static partial class RoyalVaultBuilder
    {
        static void Cues(CourseBuilder b)
        {
            CoinCues(b);
            GemCues(b);
            GuardCues(b);
            BridgeCues(b);
            ClimbCues(b);
            RoofCues(b);
            ScaleCues(b);
            DoorCues(b);
            BoardRims(b);
        }

        static GameObject CuePicture(CourseBuilder b, string name, Vector3 a, Vector3 c, Material material) =>
            b.Box(name, a, c, material, false, false);

        static void Watch(GameObject cue, System.Func<double, R.Cue> state) => cue.AddComponent<VaultCue>().Configure(state);

        // A lip's width into its floor and its thickness over it; a lamp strip's depth behind a lip.
        const float Lip = .15f, LipThick = .02f, LampDeep = .2f;

        // ------------------------------------------------------------------ the great scales (v6 5)

        // R928 (v6 5): the scales' static gold - a lip on the terrace's north edge and one on the mint landing's south edge at
        // each launch lip (|x -+ ScalePanX| <= ScaleLipHalf: where the rails open), and a rim round each pan's top, riding the
        // pan. No lamp: the pans answer to the weight on them, not to the clock, so there is no moment to wait for - the pans'
        // own heights are the cue.
        const int PanRimSegments = 40;

        static void ScaleCues(CourseBuilder b)
        {
            var gold = RoyalVaultLook.CueGold;
            float y = F(R.Terrace), south = F(R.TerraceZ1), north = F(R.MintLandingZ0), half = F(R.ScaleLipHalf), rim = R.ScalePanDiameter * .5f - .08f;
            var scales = Built(b, Names.Scales);
            foreach (int column in new[] { R.ScaleWest, R.ScaleEast })
            {
                float x = R.ScalePanCentreX(column);
                string side = column < 0 ? "W" : "E";
                CuePicture(b, "Cue terrace lip " + side, V(x - half, y, south - Lip), V(x + half, y + LipThick, south), gold);
                CuePicture(b, "Cue mint landing lip " + side, V(x - half, y, north), V(x + half, y + LipThick, north + Lip), gold);
                foreach (int row in new[] { R.ScaleSouth, R.ScaleNorth })
                {
                    var pan = scales != null ? scales.Find(Names.ScalePan(column, row)) : null;
                    if (pan == null) continue;
                    YardKit.Ring(pan, "Cue scale pan rim " + (row < 0 ? "S" : "N") + side, V(0f, .005f, 0f), Vector3.up, rim, .15f, LipThick, PanRimSegments, gold,
                                 Solid.None);
                }
            }
        }

        // ------------------------------------------------------------------ the round door and the board (v6 6)

        // The round door: three lamps in a row over the opening on the wall's south face, "3 · 2 · 1" from the west
        // (DoorLampCue n: red while the countdown stands at n or above, so they go out three, two, one; all green while the
        // door is passable, all warning through its closing warning; dark otherwise), and R725's countdown words twice at eye
        // level either side of the opening (DoorSign: the digits in ink, "열림" green while passable, "닫힘" red blinking while it
        // is about to close, nothing otherwise), where the follow camera sees them from the balcony.
        // R1003: the bigger door's lamps 1 m over the opening (over its frame ring) and its countdowns past the square frame and the
        // hinge, 5.9 m out.
        const float DoorLampEvery = .9f, DoorLampOver = 1f, DoorLampDiameter = .6f, DoorCountdownX = 5.9f, DoorCountdownY = 2.4f;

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

        // The board: a rim riding each tile along its top's four edges (BoardCue: Warn while the tile is warned, Stop while it
        // opens, hangs open or closes, Off otherwise) - a warned square blinks red, an open one stays red.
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
