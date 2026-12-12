using System;
using UnityEngine;
using B = ChessFight.PawnRush.FlagDrillYardBuilder;
using T = ChessFight.PawnRush.FlagDrillYardTimes;

namespace ChessFight.PawnRush
{
    // Zone 2 of the flag drill yard dressed (seoungtest, 12-12, the user: "여태 작업한거 유니티에 적용 시켜"): the net tower,
    // the west gallery with the colour march, the crossbar bridge and its safety nets. A port of the Blender rules script
    // ArtSource/PawnRush/FlagDrillYard/Rules/Z2Own/z2_rules.py - the same places from the builder's constants, the same fits from
    // each model's json (Models/Z2Own/<name>/<name>.json): its yaw + 180 here (the rules script turns a model's front to -z at
    // yaw 0, Place to +z), its fit as the scale below.
    //
    // Zone 2's own models: Resources/FlagDrillYard/Models/Z2Own/. The guard (Z3_A01), the stone balustrade (Z3_A06 bay, Z3_A07
    // post), the hoister (Z1_A14) and the drill instructor (Z1_A15) are read from their own zones' folders.
    // People ride the builder's pictures (a squad, a colour party and a row's middle guards move on the clock, the model with
    // them) and play a looping clip; a picture is covered only when its model loaded, so a missing FBX leaves the grey box.
    // The grey-box walls keep their grey: the sheet wall texture on them waits for the user's call on the game's wall look.
    public sealed partial class FlagDrillYardDressing
    {
        static readonly Action<FlagDrillYardDressing> Z2Dress = d => d.DressZ2();

        const string Z2FromZ1 = "Z1", Z2Own = "Z2", Z2FromZ3 = "Z3";
        const string Z2Rail = "Z2_A03_timber_rail", Z2Bay = "Z3_A06_balustrade_bay", Z2Post = "Z3_A07_balustrade_post";
        const float Z2RailLength = 2.02f, Z2BayLength = 2f, Z2BayEvery = 2f;   // the models' own lengths; a bay every ~2 m
        const int Z2PostEvery = 3;                                         // a post at a run's ends and every 3 bays

        void DressZ2()
        {
            Z2NetTower();
            Z2Gallery();
            Z2Bridge();
        }

        // ------------------------------------------------------------------ the tower yard and the net tower

        void Z2NetTower()
        {
            // The waiting recruits' bench (A11, fit axes to the 4 x 0.9 x 1 picture), the sergeant beside it facing it and the
            // net instructor at the tower's foot facing the nets (both the zone-1 instructor).
            if (Place(Z2Own, "Z2_A11_recruit_bench", null, new Vector3(-8f, 0f, 104.5f), 180f, new Vector3(4f / 4.042f, 1f, 1f / 1.011f)) != null)
                CoverPieces("FDY recruits waiting");
            foreach (var host in FindAll("FDY drill sergeant")) Z2Person(host, Z2FromZ1, "Z1_A15_drill_instructor", "drill_cycle", 90f, Vector3.zero);
            foreach (var host in FindAll("FDY net instructor")) Z2Person(host, Z2FromZ1, "Z1_A15_drill_instructor", "drill_cycle", 270f, Vector3.zero);

            // The landings' timber rails (A03 bays, 1.2 high on the 0.2 rail boxes).
            float half = B.Rail * .5f;
            Func<float, float, float> lo = (x, z) => B.NetY1, up = (x, z) => B.NetY2;
            int n = 0;
            n += Z2Run(Z2Own, Z2Rail, Z2RailLength, B.TowerMidX, B.TowerZ0 + half, B.TowerX1, B.TowerZ0 + half, lo, 180f);
            n += Z2Run(Z2Own, Z2Rail, Z2RailLength, B.TowerMidX, B.TowerZ1 - half, B.TowerX1, B.TowerZ1 - half, lo, 0f);
            n += Z2Run(Z2Own, Z2Rail, Z2RailLength, B.TowerX1 - half, B.TowerZ0, B.TowerX1 - half, B.NetZ0, lo, 90f);
            n += Z2Run(Z2Own, Z2Rail, Z2RailLength, B.TowerX1 - half, B.NetZ1, B.TowerX1 - half, B.TowerZ1, lo, 90f);
            n += Z2Run(Z2Own, Z2Rail, Z2RailLength, B.TowerX0 + half, B.TowerZ0, B.TowerX0 + half, B.TowerZ1, up, 270f);
            n += Z2Run(Z2Own, Z2Rail, Z2RailLength, B.TowerX0, B.TowerZ1 - half, B.TowerMidX, B.TowerZ1 - half, up, 0f);
            n += Z2Run(Z2Own, Z2Rail, Z2RailLength, B.TowerMidX - half, B.TowerZ0, B.TowerMidX - half, B.NetZ0, up, 90f);
            n += Z2Run(Z2Own, Z2Rail, Z2RailLength, B.TowerMidX - half, B.NetZ1, B.TowerMidX - half, B.TowerZ1, up, 90f);
            n += Z2Run(Z2Own, Z2Rail, Z2RailLength, B.TowerX0, B.TowerZ0 + half, B.WestX0, B.TowerZ0 + half, up, 180f);
            // The ramp's east rail, up its slope (8.4 at the ramp's foot z 96.5 -> 9 at z 94).
            Func<float, float, float> ramp = (x, z) => B.GalNY + (z - B.TowerZ0) / (B.TowerRampZ - B.TowerZ0) * (B.NetY2 - B.GalNY);
            n += Z2Run(Z2Own, Z2Rail, Z2RailLength, B.TowerRampX1 + .1f, B.TowerZ0, B.TowerRampX1 + .1f, B.TowerRampZ, ramp, 90f);
            if (n > 0)
            {
                CoverPieces("FDY lower landing rail*");
                CoverPieces("FDY upper landing rail*");
                CoverPieces("FDY ramp rail E");
            }

            // The colour room on the upper landing's back (A05, fit axes to the 3.3 x 3.2 x 4.3 room; door south). The
            // builder's room is x -26.8 .. -23.5, z 99.5 .. 103.8 (NetTower()).
            float rx0 = B.TowerX0 + B.Rail, rx1 = -23.5f, rz0 = 99.5f, rz1 = B.TowerZ1 - B.Rail;
            if (Place(Z2Own, "Z2_A05_colour_room", null, new Vector3((rx0 + rx1) * .5f, B.NetY2, (rz0 + rz1) * .5f), 180f,
                      new Vector3((rx1 - rx0) / 3.276f, 1f, (rz1 - rz0) / 4.358f)) != null)
                CoverPieces("FDY colour room*");

            // The squads on the nets (A09 climbing, facing the net: west). The builder shows them through the grip (0.8 s)
            // and the climb; only the climb loops here.
            foreach (var host in FindAll("FDY recruit on the net")) Z2Person(host, Z2Own, "Z2_A09_recruit_climbing", "climb", 270f, Vector3.zero);
        }

        // ------------------------------------------------------------------ the west gallery and the colour march

        void Z2Gallery()
        {
            // The parapets: zone 3's balustrade on the walk's slope (west the whole length, east open at the bridge's mouth,
            // north at the ramp's head), posts at the ends and every 3 bays.
            Func<float, float, float> walk = (x, z) => B.GalY(z);
            int n = 0;
            n += Z2Run(Z2FromZ3, Z2Bay, Z2BayLength, B.WestX0 + B.Rail * .5f, B.StoreZ1, B.WestX0 + B.Rail * .5f, T.GalleryIn, walk, 270f, true);
            n += Z2Run(Z2FromZ3, Z2Bay, Z2BayLength, B.WestX1 - B.Rail * .5f, B.BridgeZ1, B.WestX1 - B.Rail * .5f, T.GalleryIn, walk, 90f, true);
            n += Z2Run(Z2FromZ3, Z2Bay, Z2BayLength, B.TowerRampX1 + .2f, T.GalleryIn - B.Rail * .5f, B.WestX1, T.GalleryIn - B.Rail * .5f, walk, 0f, true);
            if (n > 0)
            {
                CoverPieces("FDY west gallery parapet*");
                CoverPieces("FDY west gallery rail N");
            }

            // The guard rows: zone 3's guard on every guard picture, facing north (the way the runner comes); the two middle
            // ones of a row ride their RowGuard roots as they step aside.
            foreach (var host in FindAll("FDY colour guard")) Z2Person(host, Z2FromZ3, "Z3_A01_royal_guard", "attention_idle", 0f, Vector3.zero);
            // The colour parties marching south: the bearer (A08) with its pole on the builder's (x +0.3 of the party, the
            // colours hang from there) - the model holds its pole 0.4 m in front of itself - and the two escorts.
            foreach (var host in FindAll("FDY colour bearer"))
                if (Z2Person(host, Z2Own, "Z2_A08_colour_bearer", "colour_march", 180f, new Vector3(.3f, 0f, .4f)) != null && host.parent != null)
                    CoverPieces("FDY colours' pole", host.parent);
            foreach (var host in FindAll("FDY colour escort")) Z2Person(host, Z2FromZ3, "Z3_A01_royal_guard", "attention_idle", 180f, Vector3.zero);

            // The colour store's house over the walk's south end (A06 at its real size, door north). The builder's store is
            // one block from the ground to 3 m over the walk; the house's walls and roof lie within centimetres of its sides and
            // top, so both drawn flickered (z-fighting, the user 12-12). The block stops drawing (its collider stays) and only
            // its part under the walk is drawn again, a picture box in the sheet wall; the crest goes too (the model has its
            // own plate). Its dark door picture shows in the model's doorway.
            if (Place(Z2Own, "Z2_A06_colour_store_house", null, new Vector3((B.WestX0 + B.WestX1) * .5f, B.GalSY, (B.WestZ0 + B.StoreZ1) * .5f),
                      0f, Vector3.one) != null)
            {
                CoverPieces("FDY colour store crest");
                if (CoverPieces("FDY colour store") > 0) Z2StoreBelowWalk();
            }
        }

        // The store block's part from the ground to the walk (GalSY), drawn only: no collider (the builder's block keeps it).
        void Z2StoreBelowWalk()
        {
            var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = "FDY colour store below the walk (picture)";
            var c = box.GetComponent<Collider>();
            if (Application.isPlaying) Destroy(c); else DestroyImmediate(c);
            box.transform.SetParent(transform, false);
            box.transform.localPosition = new Vector3((B.WestX0 + B.WestX1) * .5f, B.GalSY * .5f - .025f, (B.WestZ0 + B.StoreZ1) * .5f);
            box.transform.localScale = new Vector3(B.WestX1 - B.WestX0, B.GalSY - .05f, B.StoreZ1 - B.WestZ0);
            var stone = Resources.Load<Material>(WallMaterial);
            if (stone != null) box.GetComponent<MeshRenderer>().sharedMaterial = stone;
        }

        // ------------------------------------------------------------------ the crossbar bridge and the safety nets

        void Z2Bridge()
        {
            // The fixed decks' balustrades (zone 3's), both sides, open 1 m where each ladder tops out.
            Func<float, float, float> deck = (x, z) => B.BridgeY;
            int n = 0;
            for (int i = 0; i < B.FixedX0.Length; i++)
            {
                float x0 = B.FixedX0[i], x1 = B.FixedX1[i];
                foreach (var (z, yaw) in new[] { (B.BridgeZ0 + B.Rail * .5f, 180f), (B.BridgeZ1 - B.Rail * .5f, 0f) })
                {
                    float from = x0;
                    foreach (float lx in B.LadderX)
                        if (lx > x0 && lx < x1)
                        {
                            n += Z2Run(Z2FromZ3, Z2Bay, Z2BayLength, from, z, lx - .5f, z, deck, yaw, true);
                            from = lx + .5f;
                        }
                    n += Z2Run(Z2FromZ3, Z2Bay, Z2BayLength, from, z, x1, z, deck, yaw, true);
                }
            }
            if (n > 0) CoverPieces("FDY bridge rail");

            // The crossbars (A01, made at its real size, origin 0.4 under the deck line): ride each bar's pivot as it cants;
            // the deck strips and the iron band under it go, the red call edges stay.
            for (int i = 0; i < T.BarX0.Length; i++)
                foreach (var bar in FindAll("FDY crossbar " + (i + 1)))
                    if (Place(Z2Own, "Z2_A01_crossbar_deck", bar, new Vector3(0f, -.4f, 0f), 180f, Vector3.one) != null)
                    {
                        CoverPieces("FDY crossbar deck*", bar);
                        CoverPieces("FDY crossbar iron band", bar);
                    }
            // The hoisters at the masts' feet (zone 1's hoister), facing the bar over them.
            foreach (var host in FindAll("FDY crossbar hoister"))
                Z2Person(host, Z2FromZ1, "Z1_A14_hoister", "slack_idle", host.localPosition.z < B.BridgeMastZ ? 0f : 180f, Vector3.zero);

            // The safety nets' timber rims and split walls (A03 bays), and each bar's ladder up the fixed deck's side (A02, fit
            // axes to the 1 x 3.5 x 0.25 climbed span).
            Func<float, float, float> net = (x, z) => B.SafetyY;
            n = 0;
            int ladders = 0;
            foreach (float s in new[] { -1f, 1f })
            {
                float z0 = s < 0f ? B.BridgeZ0 - B.NetOut : B.BridgeZ1, z1 = s < 0f ? B.BridgeZ0 : B.BridgeZ1 + B.NetOut;
                float outer = s < 0f ? z0 + B.Rail * .5f : z1 - B.Rail * .5f;
                n += Z2Run(Z2Own, Z2Rail, Z2RailLength, -B.BridgeX - B.Rail, outer, B.BridgeX + B.Rail, outer, net, s < 0f ? 180f : 0f);
                n += Z2Run(Z2Own, Z2Rail, Z2RailLength, -B.BridgeX - B.Rail * .5f, z0, -B.BridgeX - B.Rail * .5f, z1, net, 270f);
                n += Z2Run(Z2Own, Z2Rail, Z2RailLength, B.BridgeX + B.Rail * .5f, z0, B.BridgeX + B.Rail * .5f, z1, net, 90f);
                foreach (float sx in B.NetSplitX) n += Z2Run(Z2Own, Z2Rail, Z2RailLength, sx, z0, sx, z1, net, 270f);
                foreach (float lx in B.LadderX)
                {
                    float f0 = s < 0f ? B.BridgeZ0 - .05f : B.BridgeZ1 - .2f, f1 = s < 0f ? B.BridgeZ0 + .2f : B.BridgeZ1 + .05f;
                    if (Place(Z2Own, "Z2_A02_bridge_ladder", null, new Vector3(lx, B.SafetyY, (f0 + f1) * .5f), s < 0f ? 180f : 0f,
                              new Vector3(1f / 1.05f, (B.BridgeY - B.SafetyY) / 3.5f, (f1 - f0) / .258f)) != null) ladders++;
                }
            }
            if (n > 0)
            {
                CoverPieces("FDY safety net rim*");
                CoverPieces("FDY safety net wall*");
            }
            if (ladders > 0) CoverPieces("FDY bridge ladder*");
        }

        // ------------------------------------------------------------------ helpers

        // A person on a builder picture: the rigged model playing `clip` looped, the picture covered once it is there. A
        // squad or a colour party is switched off between its turns; Place's Play does nothing on a switched-off model, so the
        // clip is also made the model's own clip, played when it is switched on.
        GameObject Z2Person(Transform host, string zone, string model, string clip, float yaw, Vector3 offset)
        {
            var go = Place(zone, model, host, offset, yaw, Vector3.one, clip);
            if (go == null) return null;
            var anim = go.GetComponentInChildren<Animation>(true);
            if (anim != null)
                foreach (AnimationState st in anim)
                {
                    int bar = st.name.LastIndexOf('|');
                    if (st.name != clip && (bar < 0 || st.name.Substring(bar + 1) != clip)) continue;
                    st.wrapMode = WrapMode.Loop;
                    anim.wrapMode = WrapMode.Loop;
                    anim.clip = st.clip;
                    anim.playAutomatically = true;
                    break;
                }
            CoverPieces(host.name + "*", host);
            return go;
        }

        // Bays of a rail or balustrade from (ax, az) to (bx, bz) - a straight run - each on baseY(x, z), the run split evenly
        // into ~2 m bays, each bay stretched along its length (the rest at the model's own size) and pitched up a slope.
        // `yaw` turns the bays' front outward. With posts: a balustrade post at both ends and every 3 bays. Returns the bays placed.
        int Z2Run(string zone, string model, float modelLength, float ax, float az, float bx, float bz,
                  Func<float, float, float> baseY, float yaw, bool posts = false)
        {
            float length = Mathf.Sqrt((bx - ax) * (bx - ax) + (bz - az) * (bz - az));
            if (length < .3f) return 0;
            int bays = Mathf.Max(1, Mathf.RoundToInt(length / Z2BayEvery));
            float ux = (bx - ax) / length, uz = (bz - az) / length, seg = length / bays;
            var turn = Quaternion.Euler(0f, 180f + yaw, 0f);
            var along = turn * Vector3.right;                                // the bay's own length, as turned
            int placed = 0;
            for (int i = 0; i < bays; i++)
            {
                float x0 = ax + ux * seg * i, z0 = az + uz * seg * i, x1 = ax + ux * seg * (i + 1), z1 = az + uz * seg * (i + 1);
                float mx = (x0 + x1) * .5f, mz = (z0 + z1) * .5f;
                var rise = new Vector3(x1 - x0, baseY(x1, z1) - baseY(x0, z0), z1 - z0);   // the bay's span, up its slope
                var go = Place(zone, model, null, new Vector3(mx, baseY(mx, mz), mz), yaw, new Vector3(rise.magnitude / modelLength, 1f, 1f));
                if (go == null) return placed;
                if (Vector3.Dot(rise, along) < 0f) rise = -rise;
                if (Mathf.Abs(rise.y) > 1e-4f) go.transform.parent.localRotation = Quaternion.FromToRotation(along, rise.normalized) * turn;
                placed++;
            }
            if (posts)
                for (int i = 0; i <= bays; i++)
                    if (i == 0 || i == bays || i % Z2PostEvery == 0)
                    {
                        float px = ax + ux * seg * i, pz = az + uz * seg * i;
                        Place(zone, Z2Post, null, new Vector3(px, baseY(px, pz), pz), yaw, Vector3.one);
                    }
            return placed;
        }
    }
}
