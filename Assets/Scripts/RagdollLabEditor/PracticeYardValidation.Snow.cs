using System;
using System.Collections.Generic;
using System.Linq;
using ChessFight.Game;
using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;
using L = ChessFight.RagdollLab.PracticeYardLayout;

namespace ChessFight.RagdollLab.Editor
{
    /// <summary>
    /// The practice yard's automatic check, the other pieces and the two sides to try (YardPieces) and the snowball fight
    /// (YardSnow; R1159). Offline: each pad turns the pawn into its piece and the last one changes its side, looks and all, and
    /// each piece's own skill starts in the yard; in the snow a ball is packed, aimed with the camera, thrown and thrown again
    /// with a stone in it, and the bot it hits throws back. Online (the made-up second player of PracticeYardValidation.Net.cs):
    /// what it asks to be and its throw happen here and are told to it; and with the other PC simulating, this one shows a throw
    /// from the packets alone. No key is pressed: the snow key is YardSnow.KeyForTest, a click the pawn's own command.
    /// With -yardOnlySnow (Run-PracticeYard.ps1 -OnlySnow) only the offline ones run.
    /// It proves the rules, not that a throw feels good or how it looks: that is the pictures' and the user's own play.
    /// </summary>
    public static partial class PracticeYardValidation
    {
        static bool OnlySnow => Array.IndexOf(Environment.GetCommandLineArgs(), "-yardOnlySnow") >= 0;

        // A piece put on this PC's pawn as its player's wish: YardPieces puts a pawn back to what its seat says it is.
        static void Wear(PieceKind piece)
        {
            Yard.Local.Piece = piece;
            Pawn.SetPiece(piece);
        }

        // The left click, as the spawner hands it on.
        static void Click() => Spawner.Driver.SetCommand(new CharacterCommand { Shove = true, Aim = Pawn.Facing });

        static Vector3 MiddleOf(RagdollPawn pawn) => pawn.Hips.position + Vector3.up * 0.25f;

        // The game's camera turned until that point stands under the middle of the screen (it goes round the pawn as it turns, so
        // this is asked again every tick).
        static void LookAt(Vector3 point)
        {
            var orbit = Yard.Orbit;
            if (orbit == null) return;
            Vector3 way = (point - orbit.transform.position).normalized;
            Look(Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg, -Mathf.Asin(way.y) * Mathf.Rad2Deg);
        }

        // A picture through the game's own camera: what the player sees, without the screen's texts.
        static void PlayerPicture(string name)
        {
            var orbit = Yard.Orbit;
            var main = Camera.main;
            if (orbit == null || main == null) return;
            Picture(name, orbit.transform.position, orbit.transform.position + orbit.transform.forward * 6f, main.fieldOfView);
        }

        static Material BlackOf(PieceKind kind) => Resources.Load<Material>("PieceModels/Black/" + kind);

        static Material OwnPawnLook()
        {
            var own = Spawner != null && Spawner.CharacterPrefab != null ? Spawner.CharacterPrefab.GetComponentInChildren<RagdollPawn>(true) : null;
            return own != null && own.skin != null ? own.skin.sharedMaterial : null;
        }

        // ------------------------------------------------------------------ the row of pieces and the sides

        static void AddPieceSteps()
        {
            int shown = 0;
            Mesh pawnMesh = null;
            Material pawnLook = null;
            Add("pieces: the row", 0.3f, () =>
            {
                var row = Yard.Pieces;
                var kinds = new HashSet<PieceKind>();
                int sides = 0, solid = 0, barred = 0;
                for (int i = 0; row != null && i < row.Pads; i++)
                {
                    if (row.PadSides(i)) sides++; else kinds.Add(row.PadPiece(i));
                    var spot = row.PadAt(i) + Vector3.forward * L.PieceBehind;
                    if (Physics.CheckSphere(spot + Vector3.up * 0.6f, 0.08f, ~0, QueryTriggerInteraction.Ignore)) solid++;
                    if (Yard.Bots.Barred(row.PadAt(i)) && Yard.Bots.Barred(spot)) barred++;
                }
                Check("PC1 the row: a pad for each of the six pieces and one that changes sides, every figure in the way like a post, the bots kept off it",
                      kinds.Count == 6 && sides == 1 && solid == 7 && barred == 7, kinds.Count + " pieces, " + sides + " side pads, " + solid + " solid, " + barred + " barred to the bots");
                Pawn.SetPiece(PieceKind.Pawn);   // in the mesh every pawn of Pawn Rush wears once its piece has been set (R251)
                GameCharacters.Again(Pawn.skin);
                pawnMesh = Pawn.skin != null ? Pawn.skin.sharedMesh : null;
                pawnLook = Pawn.skin != null ? Pawn.skin.sharedMaterial : null;
                Yard.Bots.PinForTest(0, new Vector3(9f, 0.3f, 3f), 200f, 60f);
                Yard.Bots.PinForTest(1, new Vector3(11f, 0.3f, 3f), 200f, 60f);
                Yard.Bots.PinForTest(2, new Vector3(13f, 0.3f, 3f), 200f, 60f);
                Vector3 middle = L.PieceRow + Vector3.right * (L.PieceApart * 3f) + Vector3.forward * (L.PieceBehind * 0.5f);
                Picture("90_pieces_row", middle + new Vector3(0f, 2.6f, -7.6f), middle + Vector3.up * 0.55f, 46f);
                Picture("90_pieces_row_side", middle + new Vector3(-6.6f, 1.7f, -4.4f), middle + Vector3.up * 0.55f, 46f);
            });
            // Knight, bishop, rook, queen, king; then the other side, and home by the pawn's pad.
            for (int n = 1; n <= 5; n++)
            {
                int i = n;
                Add("pieces: onto pad " + i, 0.6f, () => { shown = Yard.Pieces.ChangesShown; Put(Yard.Pieces.PadAt(i), 180f); });
                Add("pieces: pressed on pad " + i, 0.5f, () => Yard.Pieces.Press(i));
                Add("pieces: worn from pad " + i, 0.9f, () =>
                {
                    var kind = Yard.Pieces.PadPiece(i);
                    Check("PC2 the key on the " + kind + "'s pad makes the pawn a " + kind + ", its model on, with a cloud",
                          Pawn.Piece == kind && Yard.Local.Piece == kind && Pawn.skin != null && Pawn.skin.enabled && Pawn.skin.sharedMesh != pawnMesh
                          && Pawn.State == PawnState.Active && Yard.Pieces.ChangesShown == shown + 1,
                          Pawn.Piece + ", model " + (Pawn.skin != null && Pawn.skin.sharedMesh != null ? Pawn.skin.sharedMesh.name : "none") + ", changes shown " + shown + " -> " + Yard.Pieces.ChangesShown);
                    Check("PC2b standing there and pressing again changes nothing", !Yard.Pieces.Press(i), "");
                    Check("PC2c the " + kind + " is as smooth as the others in the yard", !GameGfx.Upgrade || Pawn.skin.sharedMesh.name.EndsWith("(smooth)"), Pawn.skin.sharedMesh.name);
                    Vector3 at = Pawn.Hips.position;
                    Picture("91_worn_" + kind.ToString().ToLowerInvariant(), at + new Vector3(1.5f, 0.7f, -2.6f), at + new Vector3(0f, 0.15f, 0.5f), 46f);
                });
            }
            Add("pieces: onto the sides' pad", 0.6f, () => { shown = Yard.Pieces.ChangesShown; Put(Yard.Pieces.PadAt(6), 180f); });
            Add("pieces: the sides' pad pressed", 0.5f, () => Yard.Pieces.Press(6));
            Add("pieces: a black king", 0.9f, () =>
            {
                var bot = Yard.Bots[0];
                Check("PC3 the key on the sides' pad makes it black: the black set's look and the black side", Pawn.Team == Teams.Black && Pawn.Piece == PieceKind.King
                      && Pawn.skin.sharedMaterial == BlackOf(PieceKind.King) && Yard.Pieces.ChangesShown == shown + 1,
                      "team " + Pawn.Team + ", look " + Pawn.skin.sharedMaterial.name);
                Check("PC4 black and white are each other's enemies, and the bots everybody's", Teams.AreEnemies(Teams.White, Teams.Black) && Teams.AreEnemies(bot.Team, Teams.White)
                      && Teams.AreEnemies(bot.Team, Teams.Black), "bot's team " + bot.Team);
                Vector3 at = Pawn.Hips.position;
                Picture("92_black_king", at + new Vector3(1.5f, 0.7f, -2.6f), at + new Vector3(0f, 0.15f, 0.5f), 46f);
                shown = Yard.Pieces.ChangesShown;
                Put(Yard.Pieces.PadAt(0), 180f);
            });
            Add("pieces: the pawn's pad pressed", 0.5f, () => Yard.Pieces.Press(0));
            Add("pieces: a black pawn", 0.9f, () =>
            {
                Check("PC5 a black pawn wears the black pawn's look", Pawn.Piece == PieceKind.Pawn && Pawn.Team == Teams.Black && Pawn.skin.sharedMaterial == BlackOf(PieceKind.Pawn),
                      Pawn.Piece + ", look " + Pawn.skin.sharedMaterial.name);
                Vector3 at = Pawn.Hips.position;
                Picture("92_black_pawn", at + new Vector3(1.5f, 0.7f, -2.6f), at + new Vector3(0f, 0.15f, 0.5f), 46f);
                Yard.Pieces.Press(6);
            });
            Add("pieces: white again", 0.9f, () =>
            {
                Check("PC6 back to white: its own look again, its own model", Pawn.Team == Teams.White && Pawn.Piece == PieceKind.Pawn && Pawn.skin.sharedMaterial == OwnPawnLook()
                      && Pawn.skin.sharedMaterial == pawnLook && Pawn.skin.sharedMesh == pawnMesh,
                      "look " + Pawn.skin.sharedMaterial.name + " (was " + (pawnLook != null ? pawnLook.name : "none") + "), model " + Pawn.skin.sharedMesh.name + " (was " + (pawnMesh != null ? pawnMesh.name : "none") + ")");
            });
            // Each piece's own skill, facing south over open floor, each at a place of its own (a rook's wall may still stand).
            float x = -9f;
            foreach (var one in new[] { PieceKind.Knight, PieceKind.Bishop, PieceKind.Rook, PieceKind.Queen })
            {
                var kind = one;
                bool began = false;
                var spot = new Vector3(x += 5f, 0f, 6f);
                Add("pieces: a " + kind + "'s skill", 0.8f, () => { began = false; Put(spot, 180f); Look(180f, 12f); Wear(kind); });
                Add("pieces: a " + kind + "'s skill pressed", 0.8f, () => Spawner.Driver.SetCommand(new CharacterCommand { Skill = true, Aim = Vector3.back }));
                Add("pieces: a " + kind + "'s skill runs", 0f, () =>
                {
                    Check("PC7 the " + kind + "'s own skill starts in the yard", began, "skill " + Pawn.ActiveSkill + ", " + Pawn.State);
                    Pawn.ResetSkill();
                }, () => began |= Pawn.SkillRunning, 2.5f);
            }
            // The biggest of them on an eagle.
            Add("pieces: a queen on an eagle", 1f, () =>
            {
                Wear(PieceKind.Queen);
                YardEagle.AutoBoardForTest = true;
                Put(Eagle(0).RingCentre, Eagle(0).Perch.yaw + 180f);
            });
            Add("pieces: a queen on an eagle, flying", 1.2f, () =>
            {
                Look(Eagle(0).Perch.yaw, L.LevelPitch);
                Eagle(0).DriveForTest(new Vector2(0f, 1f));
            }, () => Eagle(0).Rider == Pawn, 8f);
            Add("pieces: a queen on an eagle, seen", 0.2f, () =>
            {
                var e = Eagle(0);
                Check("PC8 a queen rides an eagle", e.Rider == Pawn && Pawn.Piece == PieceKind.Queen && (Pawn.Hips.position - e.Position).magnitude < 1.4f,
                      e.Now + ", " + M((Pawn.Hips.position - e.Position).magnitude) + " m from its middle");
                Picture("93_queen_rides", e.Position + Quaternion.Euler(0f, e.Heading, 0f) * new Vector3(3.2f, 1.1f, 3.4f), e.Position + Vector3.up * 0.4f, 50f);
                Yard.Local.Piece = PieceKind.King;   // asked for in the saddle: not before it is on its feet
            }, () => Eagle(0).Now == YardEagle.Mode.Flying && Eagle(0).Speed > 5f, 8f);
            Add("pieces: down again", 0.3f, () =>
            {
                Check("PC9 in the saddle nothing changes", Pawn.Piece == PieceKind.Queen, Pawn.Piece.ToString());
                Eagle(0).PlaceForTest(new Vector3(4f, 2.2f, 1f), 180f);
                Look(180f, L.LevelPitch);
                Eagle(0).DriveForTest(Vector2.zero, use: true);
            });
            Add("pieces: on its feet", 1f, () =>
            {
                Eagle(0).StopDrivingForTest();
                YardEagle.AutoBoardForTest = false;
            }, () => Yard.Ridden == null, 8f);
            Add("pieces: a king now", 0.4f, () =>
            {
                Check("PC10 on its feet it becomes what was asked for", Pawn.Piece == PieceKind.King, Pawn.Piece.ToString());
                Wear(PieceKind.Pawn);
            }, () => Pawn.Piece == PieceKind.King, 5f);
        }

        // ------------------------------------------------------------------ the snowball fight

        static void AddSnowSteps()
        {
            // In the east drift, the bot six metres west of it.
            Vector3 stand = new Vector3(8.6f, 0f, 7.6f), foe = new Vector3(2.6f, 0f, 7.4f);
            int thrown = 0, hits = 0, stones = 0, landed = 0, settled = 0, back = 0;
            Vector3 pawnWas = Vector3.zero, botWas = Vector3.zero;
            RagdollPawn Bot() => Yard.Bots[0];
            void Aim(string name, Func<Vector3> at, Action act) =>
                Add(name, 0.15f, act, () => { LookAt(at()); settled = (Yard.Local.AimPoint - at()).magnitude < 0.45f ? settled + 1 : 0; return settled > 6; }, 5f);

            Add("snow: on the ground", 0.4f, () =>
            {
                var drifts = L.SnowDrifts;
                int covered = drifts.Count(d => YardSnow.Cover(new Vector3(d.x, 0f, d.y)) > 0.9f);
                var bare = new List<Vector3> { L.ChessCentre, Yard.Piano.KeyCentre(12), YardPiano.PadCentre(0), Eagle(0).RingCentre, Eagle(1).RingCentre, YardPiano.ToWorld(L.LoopRecordPad) };
                for (int i = 0; i < Yard.Pieces.Pads; i++) { bare.Add(Yard.Pieces.PadAt(i)); bare.Add(Yard.Pieces.PadAt(i) + Vector3.forward * L.PieceBehind); }
                int snowed = bare.Count(p => YardSnow.Cover(p) > 0f);
                Check("SN1 the winter's snow lies in its drifts, and not on the chess board, the keyboard, the pads or the rings", Yard.Snow != null && covered == drifts.Length && snowed == 0,
                      covered + " of " + drifts.Length + " drifts, " + snowed + " of " + bare.Count + " other places");
                Wear(PieceKind.Pawn);
                Put(stand, 270f);
                Look(270f, 14f);
                for (int i = 1; i < 3; i++) Yard.Bots.PinForTest(i, new Vector3(9f + 2f * i, 0.3f, 2f), 200f, 120f);
                Yard.Bots.PinForTest(0, foe, 90f, 120f);
                Picture("94_snow_wide", new Vector3(0f, 7.5f, -6.5f), new Vector3(0f, 0f, 7f), 62f);
                Picture("94_snow_west", new Vector3(-22f, 4.5f, 0f), new Vector3(-22.4f, 0f, 8.6f), 60f);
                Picture("94_snow_close", new Vector3(11.5f, 0.9f, 4.2f), new Vector3(6f, 0.1f, 8f), 55f);
            });
            Add("snow: the player's own view", 0.8f, () => { PlayerPicture("95_snow_player_view"); YardSnow.KeyForTest = true; });
            Add("snow: packing", 0f, () =>
            {
                Check("SN2 the snow key held in the snow: the pawn packs", Pawn.Snow.Hands.Phase == SnowPhase.Packing && YardSnow.OnSnow(Pawn), Pawn.Snow.Hands.Phase + ", " + M(Pawn.Snow.Hands.Since) + " s");
                Vector3 at = Pawn.Hips.position;
                Picture("96_snow_packing", at + new Vector3(-1.5f, 0.45f, -1.7f), at + Vector3.up * 0.15f, 42f);
            }, () => Pawn.Snow.Hands.Phase == SnowPhase.Packing && Pawn.Snow.Hands.Since > 0.1f, 2f);
            Add("snow: packed", 0.7f, () =>
            {
                Check("SN3 half a second later it has a ball, and the same press puts no stone in it", Pawn.Snow.Hands.Phase == SnowPhase.Ball && !Pawn.Snow.Hands.Stone, Pawn.Snow.Hands.Phase.ToString());
                Vector3 at = Pawn.Hips.position;
                Picture("96_snow_ball", at + new Vector3(-1.5f, 0.45f, -1.7f), at + Vector3.up * 0.15f, 42f);
                YardSnow.KeyForTest = false;
                settled = 0;
            }, () => Pawn.Snow.Hands.Phase == SnowPhase.Ball, 3f);
            Aim("snow: aimed at the bot", () => MiddleOf(Bot()), () =>
            {
                Check("SN4 the point aimed at is what the middle of the screen is on", (Yard.Local.AimPoint - MiddleOf(Bot())).magnitude < 0.45f, "off " + M((Yard.Local.AimPoint - MiddleOf(Bot())).magnitude) + " m");
                PlayerPicture("97_snow_aiming");
                thrown = Yard.Snow.Thrown; hits = Yard.Snow.HitsShown; stones = Yard.Snow.StonesShown;
                pawnWas = Pawn.Hips.position;
                botWas = Bot().Hips.position;
                Click();
            });
            Add("snow: hit", 0f, () =>
            {
                Check("SN5 the click throws it, and it hits the one aimed at, who sways", Yard.Snow.Thrown == thrown + 1 && Yard.Snow.HitsShown == hits + 1 && Yard.Snow.LastHit == Bot() && Bot().Staggered
                      && Yard.Snow.StonesShown == stones, (Yard.Snow.Thrown - thrown) + " thrown, " + (Yard.Snow.HitsShown - hits) + " hit, swaying " + Bot().Staggered);
                Check("SN6 the click was the throw, no dive", !Pawn.Diving && Pawn.State == PawnState.Active && Flat(Pawn.Hips.position - pawnWas).magnitude < 0.4f, "moved " + M(Flat(Pawn.Hips.position - pawnWas).magnitude) + " m");
                Vector3 at = Bot().Hips.position;
                Picture("98_snow_hit", at + new Vector3(1.9f, 0.6f, -1.6f), at + Vector3.up * 0.25f, 44f);
            }, () => Yard.Snow.HitsShown > hits, 3f);
            Add("snow: after the hit", 0.6f, () =>
            {
                float went = Flat(Bot().Hips.position - botWas).magnitude;
                Check("SN7 a plain snowball shoves, it does not knock down", Bot().State == PawnState.Active && went > 0.03f && went < 1.5f, "went " + M(went) + " m, " + Bot().State);
                Vector3 at = Bot().Hips.position;
                Picture("98_snow_on_it", at + new Vector3(1.9f, 0.6f, -1.6f), at + Vector3.up * 0.25f, 44f);
                YardSnow.KeyForTest = true;
            });
            Add("snow: a second ball", 0f, () => { YardSnow.KeyForTest = false; }, () => Pawn.Snow.Hands.Phase == SnowPhase.Ball, 3f);
            Add("snow: the key again", 0.2f, () => { YardSnow.KeyForTest = true; });
            Add("snow: hiding a stone", 0f, () =>
            {
                Check("SN8 the key held once more works on the ball", Pawn.Snow.Hands.Phase == SnowPhase.Hiding && !Pawn.Snow.Hands.Stone, Pawn.Snow.Hands.Phase.ToString());
                Vector3 at = Pawn.Hips.position;
                Picture("99_snow_hiding", at + new Vector3(-1.5f, 0.45f, -1.7f), at + Vector3.up * 0.15f, 42f);
            }, () => Pawn.Snow.Hands.Phase == SnowPhase.Hiding && Pawn.Snow.Hands.Since > 0.2f, 2f);
            Add("snow: hidden", 0f, () =>
            {
                Check("SN9 there is a stone in it now", Pawn.Snow.Hands.Phase == SnowPhase.Ball && Pawn.Snow.Hands.Stone, Pawn.Snow.Hands.Phase + ", stone " + Pawn.Snow.Hands.Stone);
                YardSnow.KeyForTest = false;
                settled = 0;
            }, () => Pawn.Snow.Hands.Phase == SnowPhase.Ball, 3f);
            Aim("snow: aimed again", () => MiddleOf(Bot()), () =>
            {
                hits = Yard.Snow.HitsShown; stones = Yard.Snow.StonesShown;
                Click();
            });
            Add("snow: the stone hits", 0f, () =>
            {
                Check("SN10 the stone knocks it down, and only now is it seen", Yard.Snow.LastHit == Bot() && Bot().State != PawnState.Active && Yard.Snow.StonesShown == stones + 1,
                      Bot().State + ", stones seen " + (Yard.Snow.StonesShown - stones));
            }, () => Yard.Snow.HitsShown > hits, 3f);
            Add("snow: the stone lies there", 0.5f, () =>
            {
                Vector3 at = Bot().Hips.position;
                Picture("99_snow_stone_hit", at + new Vector3(2f, 1.1f, -1.8f), at + Vector3.up * 0.1f, 46f);
                // Now it may do as it likes: it throws back.
                back = Yard.Bots.ThrownBack;
                hits = Yard.Snow.HitsShown;
                Yard.Bots.PinForTest(0, Bot().Hips.position + Vector3.up * 0.1f, 90f, 0f);
            });
            Add("snow: the bot throws back", 0f, () =>
            {
                Check("SN11 whoever a bot is hit by it throws back at: a ball of its own packing", Yard.Bots.ThrownBack > back, "balls thrown back " + (Yard.Bots.ThrownBack - back) + ", bot " + V(Bot().Hips.position));
                PlayerPicture("99_snow_thrown_back");
            }, () => { LookAt(MiddleOf(Bot())); return Yard.Bots.ThrownBack > back; }, 25f);
            Add("snow: hands needed", 1.5f, () =>
            {
                Put(stand, 270f);
                YardSnow.KeyForTest = true;
            });
            Add("snow: knocked down with a ball in the hands", 0f, () =>
            {
                YardSnow.KeyForTest = false;
                Pawn.TakeHit(Vector3.right * 3f + Vector3.up * 0.6f, 0.6f, 0f, true);
            }, () => Pawn.Snow.Hands.Phase == SnowPhase.Ball, 4f);
            Add("snow: fallen apart", 0.25f, () =>
            {
                Check("SN12 knocked down, the ball in its hands falls apart", Pawn.Snow.Hands.Phase == SnowPhase.Empty, Pawn.Snow.Hands.Phase + ", " + Pawn.State);
                Put(Spawner.StartPosition, Spawner.StartRotation.eulerAngles.y);   // no snow there
            });
            Add("snow: off the snow", 1.5f, () => { YardSnow.KeyForTest = true; });
            Add("snow: none packed there", 0.9f, () =>
            {
                Check("SN13 where no snow lies the key packs nothing", Pawn.Snow.Hands.Phase == SnowPhase.Empty && !YardSnow.OnSnow(Pawn), Pawn.Snow.Hands.Phase.ToString());
                YardSnow.KeyForTest = false;
                // As a queen: larger, her own arms and mittens.
                Wear(PieceKind.Queen);
                Put(stand, 270f);
                Yard.Bots.PinForTest(0, foe, 90f, 60f);
            });
            Add("snow: a queen packs", 1f, () => { YardSnow.KeyForTest = true; });
            Add("snow: a queen's ball", 0.3f, () =>
            {
                Vector3 at = Pawn.Hips.position;
                Picture("99_snow_queen", at + new Vector3(-1.7f, 0.6f, -1.9f), at + Vector3.up * 0.3f, 44f);
                Check("SN14 another piece packs a ball too", Pawn.Snow.Hands.Phase == SnowPhase.Ball, Pawn.Snow.Hands.Phase.ToString());
                YardSnow.KeyForTest = false;
                settled = 0;
            }, () => Pawn.Snow.Hands.Phase == SnowPhase.Ball, 3f);
            // At the wall of the row's rook: a ball that ends on the map leaves its mark there.
            Aim("snow: at a figure", () => Yard.Pieces.PadAt(3) + new Vector3(0f, 0.6f, L.PieceBehind), () => { landed = Yard.Snow.Landed; hits = Yard.Snow.HitsShown; Click(); });
            Add("snow: on a figure", 0f, () =>
            {
                Check("SN15 the figures of the row stop a ball, which leaves its snow there", Yard.Snow.Landed == landed + 1 && Yard.Snow.HitsShown == hits, "landed " + (Yard.Snow.Landed - landed) + ", hits " + (Yard.Snow.HitsShown - hits));
            }, () => Yard.Snow.Landed > landed, 4f);
            Add("snow: over", 0.6f, () =>
            {
                Wear(PieceKind.Pawn);
                for (int i = 0; i < 3; i++) Yard.Bots.PinForTest(i, L.BotHomes[i] + Vector3.up * 0.1f, 0f, 0f);
                Put(new Vector3(10f, 0.5f, 9.5f), 180f);
            });
        }

        // ------------------------------------------------------------------ online

        static void AddSnowPacketSteps()
        {
            Add("the online yard: the packets of the sides and the snow", 0f, () =>
            {
                var sent = new YardInput { move = new Vector2(1f, 0f), snow = true, black = true, piece = PieceKind.Queen, aimPoint = new Vector3(-12.34f, 1.5f, 28.07f), ride = 2 };
                bool ok = YardWire.ReadInput((byte[])YardWire.Input(42, 9, 1234, sent).Clone(), 42, out _, out _, out var got);
                Check("SNN1 the snow key, the piece, the side and the point aimed at travel with a player's keys", ok && got.snow && got.black && got.piece == PieceKind.Queen
                      && (got.aimPoint - sent.aimPoint).magnitude < 0.02f && got.ride == 2 && !got.chess, ok ? got.piece + ", aim " + V(got.aimPoint) : "not read");
                var people = new List<PersonNet>
                {
                    new PersonNet { id = 11, black = true, snow = SnowPhase.Ball, stone = true }, new PersonNet { id = 12, snow = SnowPhase.Ball, stone = true }, new PersonNet { id = 13, snow = SnowPhase.Throwing },
                };
                var back = new List<PersonNet>();
                byte[] told = (byte[])YardWire.People(42, 777, people, 12).Clone();
                bool read = YardWire.ReadPeople(told, 42, out uint at, back);
                Check("SNN2 everybody's side and hands come out as they went in, a stone told only to whose it is", read && at == 777 && back.Count == 3 && back[0].id == 11 && back[0].black
                      && back[0].snow == SnowPhase.Ball && !back[0].stone && back[1].stone && !back[1].black && back[2].snow == SnowPhase.Throwing && !YardWire.ReadPeople(told, 43, out _, back), read ? told.Length + " bytes for three" : "not read");
                var ball = new SnowNote { kind = SnowNote.Throw, ball = 65000, stamp = 99, who = 12, stone = true, at = new Vector3(1.25f, 0.75f, -3f), way = new Vector3(-11.5f, 4.25f, 9.75f) };
                var end = new SnowNote { kind = SnowNote.End, ball = 65000, stamp = 140, who = 13, stone = true, body = (byte)BodyId.Head, at = new Vector3(-4f, 0.9f, 2f), way = Vector3.left };
                bool one = YardWire.ReadSnow((byte[])YardWire.Snow(42, ball).Clone(), 42, out var ball2), two = YardWire.ReadSnow((byte[])YardWire.Snow(42, end).Clone(), 42, out var end2);
                Check("SNN3 a snowball's start and end come out as they went in; the throw does not give the stone away", one && two && ball2.kind == SnowNote.Throw && ball2.ball == 65000 && ball2.who == 12
                      && !ball2.stone && ball2.at == ball.at && (ball2.way - ball.way).magnitude < 0.003f && end2.kind == SnowNote.End && end2.stone && end2.body == (byte)BodyId.Head && end2.who == 13
                      && (end2.way - end.way).magnitude < 0.003f, one && two ? YardWire.SnowBytes + " bytes each" : "not read");
            });
        }

        // The second player wants to be a black queen and throws at this PC's pawn; this PC simulates.
        static void AddNetSnowSteps()
        {
            Vector3 mine = new Vector3(3.2f, 0f, 7.6f), its = new Vector3(8.4f, 0f, 7.6f);
            int hits = 0, from = 0;
            float since = 0f;
            Add("the online yard: the second player wants to be a black queen", 0f, () =>
            {
                Check("SNN4 what the second player asks to be, this PC puts on its pawn; its own stays as it is", OtherPawn.Piece == PieceKind.Queen && OtherPawn.Team == Teams.Black
                      && OtherPawn.skin.sharedMaterial == BlackOf(PieceKind.Queen) && Pawn.Piece == PieceKind.Pawn && Pawn.Team == Teams.White, OtherPawn.Piece + ", team " + OtherPawn.Team);
                for (int i = 0; i < 2; i++) Yard.Bots.PinForTest(i, new Vector3(11f + 2f * i, 0.3f, 2f), 200f, 20f);   // out of the way
                OtherPawn.GetComponent<RagdollDriver>().Teleport(its + Vector3.up * 0.05f, Quaternion.Euler(0f, 270f, 0f));
                Put(mine, 90f);
                hits = Yard.Snow.HitsShown;
                from = fake.Sent.Count;
                since = Time.time;
            }, () => { Feed(Vector2.zero, 270f, piece: PieceKind.Queen, black: true); return OtherPawn.Piece == PieceKind.Queen && OtherPawn.Team == Teams.Black; }, 4f);
            Add("the online yard: the second player's snowball", 0f, () =>
            {
                int people = 0, balls = 0, ends = 0;
                bool blackTold = false, ballTold = false, onMe = false;
                var into = new List<PersonNet>();
                for (int n = from; n < fake.Sent.Count; n++)
                {
                    var p = fake.Sent[n];
                    if (p.peer != Other) continue;
                    if (YardWire.ReadPeople(p.bytes, fake.Match, out _, into))
                    {
                        people++;
                        foreach (var who in into) if (who.id == Other) { blackTold |= who.black; ballTold |= who.snow == SnowPhase.Ball; }
                    }
                    else if (YardWire.ReadSnow(p.bytes, fake.Match, out var note))
                    {
                        if (note.kind == SnowNote.Throw && note.who == Other) balls++;
                        if (note.kind == SnowNote.End) { ends++; onMe |= note.who == Me; }
                    }
                }
                Check("SNN5 its snow key and its click throw a ball here, which hits this PC's pawn", Yard.Snow.HitsShown > hits && Yard.Snow.LastHit == Pawn, "hits " + (Yard.Snow.HitsShown - hits) + ", hands " + OtherPawn.Snow.Hands.Phase);
                Check("SNN6 it is told its side, its hands, the ball thrown and whom it hit", people > 10 && blackTold && ballTold && balls == 1 && ends == 1 && onMe,
                      people + " words of everybody, " + balls + " thrown, " + ends + " ended, on this PC's pawn " + onMe);
            }, () =>
            {
                // Half a second to come to stand, the key until there is a ball, then the click at this PC's pawn.
                float t = Time.time - since;
                var phase = OtherPawn.Snow.Hands.Phase;
                bool ready = phase == SnowPhase.Ball && t > 1.6f;
                Feed(Vector2.zero, 270f, piece: PieceKind.Queen, black: true, snow: t > 0.5f && t < 1.6f, shovePress: ready, aimPoint: MiddleOf(Pawn));
                return Yard.Snow.HitsShown > hits;
            }, 8f);
            Add("the online yard: the second player is a white pawn again", 0f, () =>
            {
                Check("SNN7 and back again", OtherPawn.Piece == PieceKind.Pawn && OtherPawn.Team == Teams.White, OtherPawn.Piece + ", team " + OtherPawn.Team);
                Spawner.MoveTo(Spawner.StartPosition, Spawner.StartRotation);
                var at = Yard.SeatOf(OtherPawn);
                OtherPawn.GetComponent<RagdollDriver>().Teleport(at.Start, at.StartRotation);
            }, () => { Feed(Vector2.zero, 0f); return OtherPawn.Piece == PieceKind.Pawn && OtherPawn.Team == Teams.White; }, 4f);
            Add("the online yard: both at their places", 1f, () => { otherFrom = OtherPawn.Hips.position; stepStart = Time.time; });
        }

        // While the packets of the second player's flight are kept for the replay, this PC's pawn turns black and throws a ball; when they
        // are played back to this PC (another one simulates then) it has to show all of it from them.
        static readonly HashSet<SnowPhase> tapeHands = new HashSet<SnowPhase>();
        static int tapeThrown, tapeLanded;
        static bool tapeBlack;

        static void SnowForTape(float t)
        {
            if (t < 0.1f) { Yard.Local.Black = true; Put(new Vector3(8.4f, 0f, 7.6f), 180f); Look(180f, 25f); }   // at the snow just ahead
            YardSnow.KeyForTest = t > 0.9f && t < 1.9f;
            if (t > 2.1f && Pawn.Snow.Hands.Phase == SnowPhase.Ball) Click();
        }

        static void BeginSnowReplay()
        {
            YardSnow.KeyForTest = false;
            tapeHands.Clear();
            tapeThrown = Yard.Snow.Thrown;
            tapeLanded = Yard.Snow.Landed;
            tapeBlack = false;
            Yard.Pieces.Dress(Pawn, false);   // white here again: only the packets make it black
        }

        static void WatchSnowReplay()
        {
            tapeHands.Add(Pawn.Snow.Hands.Phase);
            tapeBlack |= Pawn.Team == Teams.Black && Pawn.skin.sharedMaterial == BlackOf(PieceKind.Pawn);
        }

        static void CheckSnowReplay()
        {
            Check("SNN8 with another PC simulating, a throw is shown from the packets alone: the packing, the ball, the throw and where it ends",
                  tapeHands.Contains(SnowPhase.Packing) && tapeHands.Contains(SnowPhase.Ball) && tapeHands.Contains(SnowPhase.Throwing) && Yard.Snow.Thrown == tapeThrown + 1 && Yard.Snow.Landed == tapeLanded + 1
                  && Yard.Snow.InFlight == 0, string.Join(", ", tapeHands) + "; " + (Yard.Snow.Thrown - tapeThrown) + " thrown, " + (Yard.Snow.Landed - tapeLanded) + " landed");
            Check("SNN9 and so is a side", tapeBlack && Pawn.Team == Teams.Black, "team " + Pawn.Team);
            Yard.Local.Black = false;
        }
    }
}
