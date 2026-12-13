using System;
using System.Collections.Generic;
using ChessFight.Gameplay;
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
        // R1080 12-13 (measured in Unity, Logs/Z2Probe): a still model made in Blender with its front toward -y comes in
        // with that front on its own +z, like the rigged ones, so Place's yaw (180 + yaw about y) turns it to face: yaw 0
        // south, 90 west, 180 north, 270 east. The bench, the colour room, the store house, the nets and the ladders had
        // been placed for the opposite rule and faced away (the nets' hemp inside the tower, only their boards seen).
        // R1080 12-13: zone 2's floors (ArtSource/PawnRush/FlagDrillYard/Models/Z2/z2_floor.py): their sizes as made
        const string Z2Paving = "Z2_A16_gallery_paving", Z2Deck = "Z2_A14_bridge_deck";
        const float Z2PavingLength = 2f, Z2PavingWidth = 7.612f, Z2DeckLength = 2f, Z2FloorSquare = 2f;
        const float Z2ArcadeBay = 4.6f, Z2ArcadeDepth = .52f, Z2ArcadeGap = .085f;    // A19's own bay and depth; off the gallery's face

        void DressZ2()
        {
            Z2NetTower();
            Z2Gallery();
            Z2Bridge();
            Z2People();
        }

        // R1080 12-13 (the user: "애니메이션을 극 사실 주의로"): the people whose motion must follow the clock - the net squads
        // (grip through the whistle, then the climb timed to the squad's height so the hands close on the net's rows) and the
        // colour guards (the step aside as their RowGuard moves, the salute while the colours pass) - are posed by
        // FlagDrillYardZ2People from the shared clock, in Play and in the validation's dressed pictures (IDrillYardPicture).
        void Z2People()
        {
            var people = gameObject.GetComponent<FlagDrillYardZ2People>() ?? gameObject.AddComponent<FlagDrillYardZ2People>();
            people.Collect(FindAll("FDY recruit on the net"), FindAll("FDY colour guard"));
        }

        // ------------------------------------------------------------------ the tower yard and the net tower

        void Z2NetTower()
        {
            // The waiting recruits' bench (A11, fit axes to the 4 x 0.9 x 1 picture), the sergeant beside it facing it and the
            // net instructor at the tower's foot facing the nets (both the zone-1 instructor).
            if (Place(Z2Own, "Z2_A11_recruit_bench", null, new Vector3(-8f, 0f, 104.5f), 0f, new Vector3(4f / 4.042f, 1f, 1f / 1.011f)) != null)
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
            if (Place(Z2Own, "Z2_A05_colour_room", null, new Vector3((rx0 + rx1) * .5f, B.NetY2, (rz0 + rz1) * .5f), 0f,
                      new Vector3((rx1 - rx0) / 3.276f, 1f, (rz1 - rz0) / 4.358f)) != null)
                CoverPieces("FDY colour room*");

            // R1080 12-13 (the user: "구조적 모델링"): the landings' grey tops as plank floor (A15, 2 x 2 m squares fitted to
            // each landing: lower 4 x 10, upper 8 x 10), and the ramp up to the west gallery as the gallery's paving (A16,
            // squeezed to the ramp's 4.4 m and tilted up its slope). Only the grey tops stop drawing: the landings' blocks
            // (their stone sides, their colliders) and the ramp's collider stay; the floors' tops lie 1 cm over the builder's.
            foreach (var (piece, x0, x1, y) in new[] { ("FDY net tower lower landing top", B.TowerMidX, B.TowerX1, B.NetY1),
                                                       ("FDY net tower upper landing top", B.TowerX0, B.TowerMidX, B.NetY2) })
            {
                int nx = Mathf.Max(1, Mathf.RoundToInt((x1 - x0) / Z2FloorSquare)), nz = Mathf.Max(1, Mathf.RoundToInt((B.TowerZ1 - B.TowerZ0) / Z2FloorSquare));
                float dx = (x1 - x0) / nx, dz = (B.TowerZ1 - B.TowerZ0) / nz;
                int laid = 0;
                for (int i = 0; i < nx; i++)
                    for (int j = 0; j < nz; j++)
                        if (Place(Z2Own, "Z2_A15_landing_floor", null, new Vector3(x0 + (i + .5f) * dx, y, B.TowerZ0 + (j + .5f) * dz), 0f,
                                  new Vector3(dx / Z2FloorSquare, 1f, dz / Z2FloorSquare)) != null) laid++;
                if (laid > 0) CoverPieces(piece);
            }
            float rampX = (B.WalkX0 + B.TowerRampX1) * .5f;
            Func<float, float, float> rampUp = (x, z) => B.NetY2 + (B.TowerRampZ - z) / (B.TowerRampZ - B.TowerZ0) * (B.GalNY - B.NetY2);
            if (Z2Run(Z2Own, Z2Paving, Z2PavingLength, rampX, B.TowerRampZ, rampX, B.TowerZ0, rampUp, 90f, false,
                      (B.TowerRampX1 - B.WalkX0 + .012f) / Z2PavingWidth) > 0)
                CoverPieces("FDY ramp up to the west gallery");

            // R1080 12-13 (the user: "시트 요청해", then "직접 블렌더에서 만들어"): the tower in timber framing as concept FD_C1
            // draws it - planks between rails, iron-banded posts, X braces (A17 round the lower landing, A18 round the upper,
            // two storeys, with the gantry over net 2: posts 4.2 .. 11, a beam, a pulley block, no collider). The frames stand
            // 6 mm off the landings' sides; the blocks stay as they are (their colliders, CourseFloors, so the D1 check skips
            // them) and only show through the planks' joints.
            Place(Z2Own, "Z2_A17_tower_frame_lower", null, new Vector3((B.TowerMidX + B.TowerX1) * .5f, 0f, (B.TowerZ0 + B.TowerZ1) * .5f), 0f, Vector3.one);
            Place(Z2Own, "Z2_A18_tower_frame_upper", null, new Vector3((B.TowerX0 + B.TowerMidX) * .5f, 0f, (B.TowerZ0 + B.TowerZ1) * .5f), 0f, Vector3.one);

            // R1080 12-13 (the user: "남은 모델링 작업 이어가"): the two nets as hemp on a board wall (A12, made at the builder's
            // size: 8 x 4.2, rows where the climbers' fists close, the column ropes between the squads, the top beam), front
            // east. The climbed box stops drawing - its collider stays - and so do its painted lines, column ropes and beam.
            foreach (var (net, x, foot) in new[] { ("FDY net 1", B.TowerX1, 0f), ("FDY net 2", B.TowerMidX, B.NetY1) })
                if (Place(Z2Own, "Z2_A12_climbing_net", null, new Vector3(x, foot, (B.NetZ0 + B.NetZ1) * .5f), 270f, Vector3.one) != null)
                {
                    CoverPieces(net);
                    CoverPieces(net + " mesh");
                    CoverPieces(net + " column rope");
                    CoverPieces(net + " top beam");
                }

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

            // R1080 12-13 ("구조적 모델링"): the walk and its south end as big cream flags (A16, a 2 m bay of the walk's 7.6 m,
            // its skirts over the walk's 1 m deep sides), bay by bay up the slope. The grey slopes stop drawing; their
            // colliders (CourseFloor) stay.
            float walkX = (B.WalkX0 + B.WalkX1) * .5f;
            int paved = Z2Run(Z2Own, Z2Paving, Z2PavingLength, walkX, B.StoreZ1, walkX, 50f, walk, 90f)
                      + Z2Run(Z2Own, Z2Paving, Z2PavingLength, walkX, 50f, walkX, T.GalleryIn, walk, 90f);
            if (paved > 0)
            {
                CoverPieces("FDY west gallery walk");
                CoverPieces("FDY west gallery walk south end");
            }

            // R1080 12-13 (the user: "시트 요청해", then "직접 블렌더에서 만들어"): the gallery's east face (the one the mast
            // forest looks at) as concept FD_C1's arcade - ten 4.6 m bays (A19: a dark arch recess between half piers, a string
            // course, a corbelled cornice to 9.05; remade as sheet Z2_S2's big soft sandstone after the user's "여기 벽을 실제
            // 시트처럼 퀄리티를 훨씬 높여줘" and "지금 너무 잘게 나눠져 있어") and a stepped corner pier at each end (A20). They stand 8.5 cm off the grey
            // block, which stays (its collider; the D1 check's 8 cm); the two bays by the bridge are half as deep, so the
            // runners caught by the north safety net (z 52 .. 56, against the gallery at 7 m) do not stand in stone. The banners
            // (pictures, no collider) move onto the piers in front of the cornice's lip, the nearest pier to each.
            float face = B.WestX1 + Z2ArcadeGap;
            int bays = Mathf.RoundToInt((T.GalleryIn - B.StoreZ1) / Z2ArcadeBay);
            float bay = (T.GalleryIn - B.StoreZ1) / bays;
            int arcade = 0;
            for (int i = 0; i < bays; i++)
            {
                float z0 = B.StoreZ1 + i * bay;
                float deep = z0 < B.BridgeZ1 + 4f ? .5f : 1f;
                if (Place(Z2Own, "Z2_A19_arcade_bay", null, new Vector3(face, 0f, z0 + bay * .5f), 270f, new Vector3(bay / Z2ArcadeBay, 1f, deep)) != null) arcade++;
            }
            if (arcade > 0)
            {
                Place(Z2Own, "Z2_A20_arcade_pier", null, new Vector3(face, 0f, B.StoreZ1 + .57f), 270f, Vector3.one);
                Place(Z2Own, "Z2_A20_arcade_pier", null, new Vector3(face, 0f, T.GalleryIn - .57f), 270f, Vector3.one);
                foreach (var banner in FindAll("FDY gallery banner"))
                {
                    var at = banner.localPosition;
                    float z = B.StoreZ1 + Mathf.Clamp(Mathf.Round((at.z - B.StoreZ1) / bay), 1f, bays - 1) * bay;
                    banner.localPosition = new Vector3(face + Z2ArcadeDepth + .12f, B.GalY(z) - 3f, z);
                }
            }

            // R1080 12-13 (the parent session's go-ahead "네, 진행해" for the Z2 NOTES' leftovers): the west face the same way
            // (yaw 90, front west) at full depth - west of the gallery is the map's open edge (no floor, nobody runs there; it
            // shows from the tower's upper landing and the parade ground) - and the gallery's grey north end over the lower
            // landing (x -19 .. -18, 4.2 .. 9) in the same sandstone (A21), its string course and cornice turning the corner.
            float west = B.WestX0 - Z2ArcadeGap;
            for (int i = 0; i < bays; i++)
                Place(Z2Own, "Z2_A19_arcade_bay", null, new Vector3(west, 0f, B.StoreZ1 + (i + .5f) * bay), 90f, new Vector3(bay / Z2ArcadeBay, 1f, 1f));
            Place(Z2Own, "Z2_A20_arcade_pier", null, new Vector3(west, 0f, B.StoreZ1 + .57f), 90f, Vector3.one);
            Place(Z2Own, "Z2_A20_arcade_pier", null, new Vector3(west, 0f, T.GalleryIn - .57f), 90f, Vector3.one);
            Place(Z2Own, "Z2_A21_gallery_north_end", null, new Vector3(B.TowerMidX + .625f, B.NetY1, T.GalleryIn + Z2ArcadeGap), 180f, Vector3.one);

            // The guard rows: zone 3's guard on every guard picture, facing north (the way the runner comes); the two middle
            // ones of a row ride their RowGuard roots as they step aside.
            foreach (var host in FindAll("FDY colour guard")) Z2Person(host, Z2FromZ3, "Z3_A01_royal_guard", "attention_idle", 0f, Vector3.zero);
            // The colour parties marching south: the bearer (A08) with its pole on the builder's (x +0.3 of the party, the
            // colours hang from there) - the model holds its pole 0.4 m in front of itself - and the two escorts.
            // R1080 12-13: the model's pole is measured 0.395 m in front of it and 0.015 m to its left (east, as it faces
            // south), so this offset lands it on the builder's pole (x +0.3, the colours hang from there). The colours and
            // their crest ride the bearer's chest bone (the pole's) from then on, so they bob and nod with its march.
            foreach (var host in FindAll("FDY colour bearer"))
            {
                var bearer = Z2Person(host, Z2Own, "Z2_A08_colour_bearer", "colour_march", 180f, new Vector3(.285f, 0f, .395f));
                if (bearer == null || host.parent == null) continue;
                CoverPieces("FDY colours' pole", host.parent);
                var chest = Z2Bone(bearer.transform, "chest");
                if (chest != null)
                    for (int i = host.parent.childCount - 1; i >= 0; i--)
                    {
                        var piece = host.parent.GetChild(i);
                        if (piece.name == "FDY the colours" || piece.name == "FDY the colours' crest") piece.SetParent(chest, true);
                    }
            }
            // The escorts march beside the colours at 1.8 m/s: zone 3's guard 'march' clip when it has one (asked of the zone-3
            // session 12-13), else its stand at attention as before.
            foreach (var host in FindAll("FDY colour escort"))
            {
                var escort = Z2Person(host, Z2FromZ3, "Z3_A01_royal_guard", "attention_idle", 180f, Vector3.zero);
                if (escort != null && Z2HasClip(escort, "march")) Z2Loop(escort, "march");
            }

            // The colour store's house over the walk's south end (A06 at its real size, door north). The builder's store is
            // one block from the ground to 3 m over the walk; the house's walls and roof lie within centimetres of its sides and
            // top, so both drawn flickered (z-fighting, the user 12-12). The block stops drawing (its collider stays) and only
            // its part under the walk is drawn again, a picture box in the sheet wall; the crest goes too (the model has its
            // own plate). Its dark door picture shows in the model's doorway.
            if (Place(Z2Own, "Z2_A06_colour_store_house", null, new Vector3((B.WestX0 + B.WestX1) * .5f, B.GalSY, (B.WestZ0 + B.StoreZ1) * .5f),
                      180f, Vector3.one) != null)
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

            // R1080 12-13 ("구조적 모델링"): the fixed decks as FD_C2's timber bridge (A14, a 2 m bay: planks across, dark side
            // beams with iron plates, a boarded soffit seen from the safety nets), and the ramp from the gallery's walk up to
            // the deck as one bay stretched to 3 m and tilted. The grey slabs stop drawing; their colliders stay.
            Func<float, float, float> rampW = (x, z) => B.GalSY + (x - B.GalRampX) / (-B.BridgeX - B.GalRampX) * (B.BridgeY - B.GalSY);
            int decks = 0;
            for (int i = 0; i < B.FixedX0.Length; i++)
                decks += Z2Run(Z2Own, Z2Deck, Z2DeckLength, B.FixedX0[i], B.BridgeMastZ, B.FixedX1[i], B.BridgeMastZ, deck, 0f);
            if (decks > 0) CoverPieces("FDY bridge fixed deck");
            if (Z2Run(Z2Own, Z2Deck, Z2DeckLength, B.GalRampX, B.BridgeMastZ, -B.BridgeX, B.BridgeMastZ, rampW, 0f) > 0)
                CoverPieces("FDY bridge ramp W");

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
                    if (Place(Z2Own, "Z2_A02_bridge_ladder", null, new Vector3(lx, B.SafetyY, (f0 + f1) * .5f), s < 0f ? 0f : 180f,
                              new Vector3(1f / 1.05f, (B.BridgeY - B.SafetyY) / 3.5f, (f1 - f0) / .258f)) != null) ladders++;
                }
            }
            if (n > 0)
            {
                CoverPieces("FDY safety net rim*");
                CoverPieces("FDY safety net wall*");
            }
            if (ladders > 0) CoverPieces("FDY bridge ladder*");

            // R1080 12-13: the safety nets as hemp in 0.3 m squares with a border rope (A13, 36 x 4, the rope's top at the
            // deck's top). The grey deck stops drawing - its collider stays, a runner lands on the rope - and the yard shows
            // 7 m below through the squares; the net runs on under the split walls' rails.
            foreach (float s in new[] { -1f, 1f })
            {
                float zc = s < 0f ? B.BridgeZ0 - B.NetOut * .5f : B.BridgeZ1 + B.NetOut * .5f;
                if (Place(Z2Own, "Z2_A13_safety_net", null, new Vector3(0f, B.SafetyY, zc), 0f, Vector3.one) != null)
                {
                    CoverPieces("FDY safety net" + (s < 0f ? " S" : " N"));
                    CoverPieces("FDY safety net mesh");
                }
            }
        }

        // ------------------------------------------------------------------ helpers

        // A person on a builder picture: the rigged model playing `clip` looped, the picture covered once it is there. A
        // squad or a colour party is switched off between its turns; Place's Play does nothing on a switched-off model, so the
        // clip is also made the model's own clip, played when it is switched on.
        // `yaw`: the way the person faces, degrees from the host's +z (0 north, 90 east). R1080 12-13: a kit person comes into
        // Unity facing its own +z, so Place's half turn leaves it facing the host's -z at Place yaw 0 (measured by the zone-1
        // session in the test copy); before this every zone-2 person faced the opposite way - the colour bearers marched
        // south looking north (walking backwards), the net recruits had their backs to the net. Hence the + 180 here.
        GameObject Z2Person(Transform host, string zone, string model, string clip, float yaw, Vector3 offset)
        {
            var go = Place(zone, model, host, offset, yaw + 180f, Vector3.one, clip);
            if (go == null) return null;
            Z2Loop(go, clip, false);
            CoverPieces(host.name + "*", host);
            return go;
        }

        // Makes `clip` the placed model's own looping clip (played when it is switched on); `play` starts it now too.
        static void Z2Loop(GameObject go, string clip, bool play = true)
        {
            var anim = go.GetComponentInChildren<Animation>(true);
            if (anim == null) return;
            foreach (AnimationState st in anim)
            {
                int bar = st.name.LastIndexOf('|');
                if (st.name != clip && (bar < 0 || st.name.Substring(bar + 1) != clip)) continue;
                st.wrapMode = WrapMode.Loop;
                anim.wrapMode = WrapMode.Loop;
                anim.clip = st.clip;
                anim.playAutomatically = true;
                if (play)
                {
                    anim.Play(st.name);
                    st.time = UnityEngine.Random.value * st.length;
                    if (!Application.isPlaying) anim.Sample();
                }
                break;
            }
        }

        // A bone of a placed rigged model by name (Blender's bone names come through the FBX as they are).
        static Transform Z2Bone(Transform model, string bone)
        {
            foreach (var t in model.GetComponentsInChildren<Transform>(true))
                if (t.name == bone) return t;
            return null;
        }

        // Whether a placed rigged model carries a clip of that name ("rig|rig|<clip>" or "<clip>").
        static bool Z2HasClip(GameObject model, string clip)
        {
            var anim = model != null ? model.GetComponentInChildren<Animation>(true) : null;
            if (anim == null) return false;
            foreach (AnimationState st in anim)
            {
                int bar = st.name.LastIndexOf('|');
                if (st.name == clip || (bar >= 0 && st.name.Substring(bar + 1) == clip)) return true;
            }
            return false;
        }

        // Bays of a rail or balustrade from (ax, az) to (bx, bz) - a straight run - each on baseY(x, z), the run split evenly
        // into ~2 m bays, each bay stretched along its length (the rest at the model's own size) and pitched up a slope.
        // `yaw` turns the bays' front outward. With posts: a balustrade post at both ends and every 3 bays. Returns the bays placed.
        int Z2Run(string zone, string model, float modelLength, float ax, float az, float bx, float bz,
                  Func<float, float, float> baseY, float yaw, bool posts = false, float across = 1f)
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
                var go = Place(zone, model, null, new Vector3(mx, baseY(mx, mz), mz), yaw, new Vector3(rise.magnitude / modelLength, 1f, across));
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
    // R1080 12-13: zone 2's people whose clip follows the shared clock (FlagDrillYardDressing.Z2People adds it to the
    // dressing). Each pose is sampled at a time worked out from the clock, the way the builder's pictures are posed, so the
    // validation's dressed pictures (IDrillYardPicture) show the same as Play.
    //   Net squads (RecruitNets, T.Squad): 'grip' (0.8 s, once) through the whistle; then 'climb' at (h - ClimbH0) / SquadUp
    //   in its 1.2 s loop, h the squad's height: the left fist closes on a net row (0.6 m apart, the first 0.5 m over the
    //   foot) every 1.2 m and the right one a row later - ClimbH0 is fdy_clips_z2.CLIMB_H0.
    //   Colour guards (RowGuard, T.GuardOpen): a row's middle two play zone 3's 'step_aside_*' (0.4 s, as GuardStep) while
    //   they move out or back; the whole row salutes ('present_hold') while its gap is open for the colours, else stands
    //   at attention (each guard breathing at its own point of the loop).
    public sealed class FlagDrillYardZ2People : MonoBehaviour, IDrillYardPicture
    {
        public const float ClimbCycle = 1.2f, ClimbH0 = .2f;

        sealed class Climber { public Animation anim; public int net, col; }
        sealed class Guard { public Animation anim; public int row, side; public float breath; }

        readonly List<Climber> climbers = new List<Climber>();
        readonly List<Guard> guards = new List<Guard>();

        public void Collect(List<Transform> netRecruits, List<Transform> colourGuards)
        {
            climbers.Clear();
            guards.Clear();
            foreach (var host in netRecruits)
            {
                var anim = host.GetComponentInChildren<Animation>(true);
                // the squad picture is "FDY squad <net>.<col>" (1-based, FlagDrillYardBuilder.NetSquads)
                var squad = host.parent != null ? host.parent.name : "";
                int dot = squad.LastIndexOf('.'), space = squad.LastIndexOf(' ');
                if (anim == null || dot < 0 || space < 0) continue;
                if (!int.TryParse(squad.Substring(space + 1, dot - space - 1), out int net) ||
                    !int.TryParse(squad.Substring(dot + 1), out int col)) continue;
                climbers.Add(new Climber { anim = anim, net = net - 1, col = col - 1 });
            }
            int k = 0;
            foreach (var host in colourGuards)
            {
                var anim = host.GetComponentInChildren<Animation>(true);
                if (anim == null) continue;
                var mover = host.GetComponentInParent<RowGuard>();
                int row = mover != null ? mover.Row : NearestRow(host.localPosition.z), side = mover != null ? mover.Side : 0;
                guards.Add(new Guard { anim = anim, row = row, side = side, breath = Mathf.Repeat(k++ * .618f, 1f) });
            }
        }

        static int NearestRow(float z)
        {
            int best = 0;
            for (int r = 1; r < T.GuardRowsZ.Length; r++)
                if (Mathf.Abs(T.GuardRowsZ[r] - z) < Mathf.Abs(T.GuardRowsZ[best] - z)) best = r;
            return best;
        }

        void LateUpdate() => PosePicture(ObstacleClock.Now);

        public void PosePicture(double time)
        {
            foreach (var c in climbers)
            {
                if (c.anim == null || !c.anim.gameObject.activeInHierarchy) continue;
                int s = T.Squad(c.net, c.col, time, out float h, out long squad);
                if (s == 1)
                {
                    float u = (float)(time - (T.NetAt[c.net] + squad * T.SquadEvery));
                    Show(c.anim, "grip", Mathf.Clamp(u, 0f, T.Whistle));
                }
                else if (s == 2)
                    Show(c.anim, "climb", Mathf.Repeat((h - ClimbH0) / T.SquadUp, ClimbCycle));
            }
            foreach (var g in guards)
            {
                if (g.anim == null || !g.anim.gameObject.activeInHierarchy) continue;
                float open = T.GuardOpen(g.row, time, out _);
                if (g.side != 0 && open > .001f && open < .999f)
                {
                    float step = T.GuardClosing(g.row, time) ? 1f - open : open;
                    Show(g.anim, g.side > 0 ? "step_aside_right" : "step_aside_left", step * T.GuardStep);
                }
                else if (open >= .999f && Show(g.anim, "present_hold", Mathf.Repeat((float)time + g.breath * 3f, 3f))) { }
                else Show(g.anim, "attention_idle", Mathf.Repeat((float)time + g.breath * 4f, 4f));
            }
        }

        // Holds the model at `seconds` into `clip` (the clip found by the part after the last '|'): that state alone,
        // stopped there (speed 0), and sampled now. False when the model has no such clip.
        static bool Show(Animation anim, string clip, float seconds)
        {
            AnimationState found = null;
            foreach (AnimationState st in anim)
            {
                int bar = st.name.LastIndexOf('|');
                if (st.name == clip || (bar >= 0 && st.name.Substring(bar + 1) == clip)) { found = st; break; }
            }
            if (found == null) return false;
            foreach (AnimationState st in anim)
                if (st != found && st.enabled) { st.enabled = false; st.weight = 0f; }
            found.enabled = true;
            found.weight = 1f;
            found.speed = 0f;
            found.time = Mathf.Min(seconds, found.length);
            anim.Sample();
            return true;
        }
    }
}
