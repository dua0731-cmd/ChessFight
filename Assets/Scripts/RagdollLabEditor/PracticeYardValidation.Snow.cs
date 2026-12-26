using System;
using System.Collections.Generic;
using System.Linq;
using ChessFight.Game;
using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;
using L = ChessFight.RagdollLab.PracticeYardLayout;
using Object = UnityEngine.Object;

namespace ChessFight.RagdollLab.Editor
{
    /// <summary>
    /// The practice yard's automatic check, the other pieces and the two sides to try (YardPieces) and the snowball fight
    /// (YardSnow; R1159). Offline: each pad turns the pawn into its piece and the last one changes its side, looks and all, and
    /// each piece's own skill starts in the yard; in the snow a ball is packed by one click of the right button, aimed with the
    /// left one held (the camera, the way drawn) and thrown when it is let go of, called off, thrown again with a stone in it, and
    /// the bot it hits throws back; the snow it leaves lies on the body it hit; and it plays a key of the big keyboard, and startles
    /// an eagle. Online (the made-up second player of
    /// PracticeYardValidation.Net.cs): what it asks to be and its throw happen here and are told to it; and with the other PC
    /// simulating, this one shows a throw from the packets alone. No button is pressed: the right one is YardSnow.KeyForTest, the
    /// left one the pawn's own command.
    /// With -yardOnlySnow (Run-PracticeYard.ps1 -OnlySnow) only the offline ones run; with -yardOnlyOnline the steps in the snow and
    /// everything online.
    /// It proves the rules, not that a throw feels good or how it looks: that is the pictures' and the user's own play.
    /// </summary>
    public static partial class PracticeYardValidation
    {
        static bool OnlySnow => Array.IndexOf(Environment.GetCommandLineArgs(), "-yardOnlySnow") >= 0;
        static bool OnlyOnline => Array.IndexOf(Environment.GetCommandLineArgs(), "-yardOnlyOnline") >= 0;

        // A piece put on this PC's pawn as its player's wish: YardPieces puts a pawn back to what its seat says it is.
        static void Wear(PieceKind piece)
        {
            Yard.Local.Piece = piece;
            Pawn.SetPiece(piece);
        }

        // The left button held through this frame's physics steps, as the spawner hands it on: it is up again when this is not asked
        // for any more.
        static void Hold() => Spawner.Driver.SetCommand(new CharacterCommand { ShoveHeld = true, Aim = Pawn.Facing });

        // One click of the right button.
        static void Pack(string name)
        {
            Add("snow: " + name, 0.1f, () => { YardSnow.KeyForTest = true; settled = 0; });
            Add("snow: " + name + ", the button up", 0.15f, () => YardSnow.KeyForTest = false);
        }

        // The left button held and the view turned to a point, until both have been there for a while; then it is let go of.
        static void Aim(string name, Func<Vector3> at, float held, Action act) =>
            Add(name, 0f, act, () =>
            {
                Hold();
                LookAt(at());
                settled = Pawn.Snow.Hands.Phase == SnowPhase.Aiming && Pawn.Snow.Hands.Since > held && (Yard.Local.AimPoint - at()).magnitude < 0.45f ? settled + 1 : 0;
                return settled > 6;
            }, 6f);

        static int settled;

        // Whether a press of the right button would be the snow's (else it is the grab), standing and looking as it does now.
        static bool RightIsTheSnows()
        {
            bool snows = Yard.Snow.TakesRight(true);
            Yard.Snow.TakesRight(false);
            return snows;
        }

        static Vector3 MiddleOf(RagdollPawn pawn) => pawn.Hips.position + Vector3.up * 0.25f;

        static Vector3 HeadOf(RagdollPawn pawn) => pawn.bodies[(int)BodyId.Head].position;

        // The newest snow on a body and that body's skin, both as they are drawn now: how far any of the snow is from the skin at
        // most, how far it stands out of it at most (m), and the share of it that lies deeper in it than its own rim should. By the
        // skin's faces, not by its points: a rook's tower has none between its hem and its battlements.
        static bool LiesOn(SkinnedMeshRenderer body, out float away, out float thick, out float within, out int points)
        {
            away = thick = within = 0f;
            points = 0;
            var snow = new List<Vector3>();
            if (body == null || !Yard.Snow.MarkPoints(body, snow) || snow.Count == 0) return false;
            var baked = new Mesh();
            body.BakeMesh(baked, true);
            var place = body.transform.localToWorldMatrix;
            var at = baked.vertices;
            var faces = baked.triangles;
            Object.DestroyImmediate(baked);
            Vector3 middle = Vector3.zero;
            foreach (var p in snow) middle += p / snow.Count;
            for (int i = 0; i < at.Length; i++) at[i] = place.MultiplyPoint3x4(at[i]);
            var near = new List<Vector3>();   // three to a face
            for (int f = 0; f < faces.Length; f += 3)
            {
                Vector3 a = at[faces[f]], b = at[faces[f + 1]], c = at[faces[f + 2]];
                if ((OnFace(middle, a, b, c) - middle).sqrMagnitude > 0.09f || Vector3.Cross(b - a, c - a).sqrMagnitude < 1e-16f) continue;
                near.Add(a); near.Add(b); near.Add(c);
            }
            if (near.Count == 0) return false;
            int deep = 0;
            foreach (var p in snow)
            {
                // The nearest face; of several that share the nearest point, the one that says most clearly on which side it is.
                float least = float.MaxValue, high = 0f;
                for (int f = 0; f < near.Count; f += 3)
                {
                    Vector3 off = p - OnFace(p, near[f], near[f + 1], near[f + 2]);
                    float d = off.magnitude;
                    if (d > least + 1e-5f) continue;
                    float side = Vector3.Dot(off, Vector3.Cross(near[f + 1] - near[f], near[f + 2] - near[f]).normalized);
                    if (d < least - 1e-5f || Mathf.Abs(side) > Mathf.Abs(high)) high = side;
                    least = Mathf.Min(least, d);
                }
                away = Mathf.Max(away, least);
                thick = Mathf.Max(thick, high > 0f ? least : 0f);
                if (high < 0f && least > 0.015f) deep++;
            }
            points = snow.Count;
            within = deep / (float)snow.Count;
            return true;
        }

        // The point of a triangle that is nearest to p.
        static Vector3 OnFace(Vector3 p, Vector3 a, Vector3 b, Vector3 c)
        {
            Vector3 ab = b - a, ac = c - a, ap = p - a;
            float d1 = Vector3.Dot(ab, ap), d2 = Vector3.Dot(ac, ap);
            if (d1 <= 0f && d2 <= 0f) return a;
            Vector3 bp = p - b;
            float d3 = Vector3.Dot(ab, bp), d4 = Vector3.Dot(ac, bp);
            if (d3 >= 0f && d4 <= d3) return b;
            float vc = d1 * d4 - d3 * d2;
            if (vc <= 0f && d1 >= 0f && d3 <= 0f) return a + ab * (d1 / (d1 - d3));
            Vector3 cp = p - c;
            float d5 = Vector3.Dot(ab, cp), d6 = Vector3.Dot(ac, cp);
            if (d6 >= 0f && d5 <= d6) return c;
            float vb = d5 * d2 - d1 * d6;
            if (vb <= 0f && d2 >= 0f && d6 <= 0f) return a + ac * (d2 / (d2 - d6));
            float va = d3 * d6 - d5 * d4;
            if (va <= 0f && d4 - d3 >= 0f && d5 - d6 >= 0f) return b + (c - b) * ((d4 - d3) / (d4 - d3 + d5 - d6));
            float all = 1f / (va + vb + vc);
            return a + ab * (vb * all) + ac * (vc * all);
        }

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
            Vector3 stand = new Vector3(8.6f, 0f, 7.6f), foe = new Vector3(2.6f, 0f, 7.4f), close = new Vector3(7.75f, 0f, 7.6f);
            int thrown = 0, hits = 0, stones = 0, landed = 0, back = 0, notes = 0;
            float eyeWas = 0f, fovWas = 0f;
            Vector3 pawnWas = Vector3.zero, botWas = Vector3.zero, drawnEnd = Vector3.zero;
            RagdollPawn Bot() => Yard.Bots[0];
            float EyeOff() => (Yard.Orbit.transform.position - MiddleOf(Pawn)).magnitude;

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
            Add("snow: the player's own view", 0.8f, () =>
            {
                PlayerPicture("95_snow_player_view");
                eyeWas = EyeOff();
                fovWas = Camera.main.fieldOfView;
                Check("SN16 in the snow with nobody at hand the right button is the snow's", RightIsTheSnows(), "the bot " + M(Flat(Bot().Hips.position - Pawn.Hips.position).magnitude) + " m off");
                Yard.Bots.PinForTest(0, close, 90f, 60f);
            });
            // The right button is the grab's as well: whose a press is.
            Add("snow: somebody within reach", 0.5f, () =>
            {
                Check("SN16b with somebody right in front it is the grab's, as everywhere", !RightIsTheSnows(), "the bot " + M(Flat(Bot().Hips.position - Pawn.Hips.position).magnitude) + " m in front");
                Look(180f, 62f);
            });
            Add("snow: the snow at its feet looked at", 0.3f, () =>
            {
                Check("SN16c but looking down at the snow it is the snow's, whoever stands there", RightIsTheSnows(), "from " + V(Yard.Orbit.transform.position) + " along " + V(Yard.Orbit.transform.forward));
                Yard.Bots.PinForTest(0, foe, 90f, 120f);
                Look(270f, 14f);
            });
            Pack("one click");
            Add("snow: packing", 0f, () =>
            {
                Check("SN2 one click of the right button in the snow, and the pawn packs", Pawn.Snow.Hands.Phase == SnowPhase.Packing && YardSnow.OnSnow(Pawn), Pawn.Snow.Hands.Phase + ", " + M(Pawn.Snow.Hands.Since) + " s");
                Vector3 at = Pawn.Hips.position;
                Picture("96_snow_packing", at + new Vector3(-1.5f, 0.45f, -1.7f), at + Vector3.up * 0.15f, 42f);
            }, () => Pawn.Snow.Hands.Phase == SnowPhase.Packing && Pawn.Snow.Hands.Since > 0.1f, 2f);
            Add("snow: packed", 0.7f, () =>
            {
                Check("SN3 half a second later it has a ball, the button long up, and nothing in it", Pawn.Snow.Hands.Phase == SnowPhase.Ball && !Pawn.Snow.Hands.Stone, Pawn.Snow.Hands.Phase.ToString());
                Vector3 at = Pawn.Hips.position;
                Picture("96_snow_ball", at + new Vector3(-1.5f, 0.45f, -1.7f), at + Vector3.up * 0.15f, 42f);
                PlayerPicture("96_snow_ball_player_view");
                Check("SN17 with the ball only carried the camera stays where it was", Mathf.Abs(EyeOff() - eyeWas) < 0.5f && Mathf.Abs(Camera.main.fieldOfView - fovWas) < 1f,
                      M(eyeWas) + " m -> " + M(EyeOff()) + " m from the pawn");
                settled = 0;
                thrown = Yard.Snow.Thrown;
            }, () => Pawn.Snow.Hands.Phase == SnowPhase.Ball, 3f);
            Aim("snow: aimed at the bot", () => MiddleOf(Bot()), 0.9f, () =>
            {
                Check("SN4 the point aimed at is what the middle of the screen is on", (Yard.Local.AimPoint - MiddleOf(Bot())).magnitude < 0.45f, "off " + M((Yard.Local.AimPoint - MiddleOf(Bot())).magnitude) + " m");
                Check("SN17b with the left button held the camera has come in over the shoulder, and the ball waits in the hand", EyeOff() < Mathf.Min(eyeWas - 0.8f, 3.4f) && Camera.main.fieldOfView < fovWas - 5f
                      && Pawn.Snow.Hands.HasBall && Yard.Snow.Thrown == thrown, M(eyeWas) + " m -> " + M(EyeOff()) + " m from the pawn, view " + M(fovWas) + " -> " + M(Camera.main.fieldOfView) + " degrees");
                drawnEnd = Yard.Snow.AimEnds;
                Check("SN18 the way it will go is drawn, and ends on the one aimed at", Yard.Snow.AimsAtPawn && (drawnEnd - MiddleOf(Bot())).magnitude < 0.5f, "ends at " + V(drawnEnd) + ", the bot at " + V(MiddleOf(Bot())));
                PlayerPicture("97_snow_aiming");
                Vector3 at = Pawn.Hips.position;
                Picture("97_snow_aiming_side", at + new Vector3(-0.6f, 0.55f, -2.3f), at + Vector3.up * 0.25f, 44f);
                hits = Yard.Snow.HitsShown; stones = Yard.Snow.StonesShown;
                pawnWas = Pawn.Hips.position;
                botWas = Bot().Hips.position;
            });
            Add("snow: hit", 0f, () =>
            {
                Check("SN5 let go of, it flies, and hits the one aimed at, who sways", Yard.Snow.Thrown == thrown + 1 && Yard.Snow.HitsShown == hits + 1 && Yard.Snow.LastHit == Bot() && Bot().Staggered
                      && Yard.Snow.StonesShown == stones, (Yard.Snow.Thrown - thrown) + " thrown, " + (Yard.Snow.HitsShown - hits) + " hit, swaying " + Bot().Staggered);
                Check("SN18b it went the way that was drawn", (Yard.Snow.LastEnd - drawnEnd).magnitude < 0.2f, "drawn to " + V(drawnEnd) + ", ended at " + V(Yard.Snow.LastEnd));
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
            });
            // The same onto its head: the snow left there is the head's own shape (user 12-25, of the flat ones: "뚫고 가더라고").
            Pack("a second ball");
            Aim("snow: aimed at its head", () => HeadOf(Bot()), 0.3f, () => hits = Yard.Snow.HitsShown);
            Add("snow: on its head", 0f, () => { }, () => Yard.Snow.HitsShown > hits, 3f);
            Add("snow: what stays there", 0.35f, () =>
            {
                bool there = LiesOn(Bot().skin, out float away, out float thick, out float within, out int points);
                Check("SN19 the snow on a head lies on it: every bit of it at the skin, none of the head through it", there && away < 0.06f && thick > 0.012f && within < 0.02f,
                      there ? points + " points, the farthest " + M(away * 100f) + " cm from the skin, " + M(thick * 100f) + " cm thick, " + M(within * 100f) + " % in it" : "no snow on it");
                Vector3 at = HeadOf(Bot());
                Picture("98_snow_on_the_head", at + new Vector3(1.05f, 0.25f, -0.7f), at, 40f);
                Picture("98_snow_on_the_head_side", at + new Vector3(0.25f, 0.45f, -1.1f), at, 40f);
            });
            // Aimed, and thought better of.
            Pack("a third ball");
            Aim("snow: aimed, then called off", () => MiddleOf(Bot()), 0.3f, () => { thrown = Yard.Snow.Thrown; YardSnow.KeyForTest = true; });
            Add("snow: called off", 0.15f, () => YardSnow.KeyForTest = false, () => Pawn.Snow.Hands.Phase == SnowPhase.Ball, 2f);
            Add("snow: still in the hand", 1.6f, () =>
            {
                Check("SN20 the right button calls a throw off: the ball stays in the hand", Pawn.Snow.Hands.Phase == SnowPhase.Ball && Yard.Snow.Thrown == thrown && EyeOff() > eyeWas - 0.6f,
                      Pawn.Snow.Hands.Phase + ", " + (Yard.Snow.Thrown - thrown) + " thrown, the camera " + M(EyeOff()) + " m off");
            });
            Add("snow: the right button held on the ball", 0.2f, () => { YardSnow.KeyForTest = true; });
            Add("snow: hiding a stone", 0f, () =>
            {
                Check("SN8 the right button held with a ball in the hand works on the ball", Pawn.Snow.Hands.Phase == SnowPhase.Hiding && !Pawn.Snow.Hands.Stone, Pawn.Snow.Hands.Phase.ToString());
                Vector3 at = Pawn.Hips.position;
                Picture("99_snow_hiding", at + new Vector3(-1.5f, 0.45f, -1.7f), at + Vector3.up * 0.15f, 42f);
            }, () => Pawn.Snow.Hands.Phase == SnowPhase.Hiding && Pawn.Snow.Hands.Since > 0.2f, 2f);
            Add("snow: hidden", 0f, () =>
            {
                Check("SN9 there is a stone in it now", Pawn.Snow.Hands.Phase == SnowPhase.Ball && Pawn.Snow.Hands.Stone, Pawn.Snow.Hands.Phase + ", stone " + Pawn.Snow.Hands.Stone);
                YardSnow.KeyForTest = false;
                settled = 0;
            }, () => Pawn.Snow.Hands.Phase == SnowPhase.Ball, 3f);
            Aim("snow: aimed again", () => MiddleOf(Bot()), 0.3f, () => { hits = Yard.Snow.HitsShown; stones = Yard.Snow.StonesShown; });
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
            Add("snow: hands needed", 0f, () =>
            {
                Yard.Bots.PinForTest(0, new Vector3(9f, 0.3f, 2f), 200f, 60f);
                Put(stand, 270f);
            });
            Add("snow: in place again", 1.5f, () => { });
            Pack("a ball for that");
            Add("snow: knocked down with a ball in the hands", 0f, () => Pawn.TakeHit(Vector3.right * 3f + Vector3.up * 0.6f, 0.6f, 0f, true), () => Pawn.Snow.Hands.Phase == SnowPhase.Ball, 4f);
            Add("snow: fallen apart", 0.25f, () =>
            {
                Check("SN12 knocked down, the ball in its hands falls apart", Pawn.Snow.Hands.Phase == SnowPhase.Empty, Pawn.Snow.Hands.Phase + ", " + Pawn.State);
                Put(Spawner.StartPosition, Spawner.StartRotation.eulerAngles.y);   // no snow there
            });
            Add("snow: off the snow", 1.5f, () => { YardSnow.KeyForTest = true; });
            Add("snow: none packed there", 0.9f, () =>
            {
                Check("SN13 where no snow lies the right button packs nothing, and is the grab's", Pawn.Snow.Hands.Phase == SnowPhase.Empty && !YardSnow.OnSnow(Pawn) && !RightIsTheSnows(), Pawn.Snow.Hands.Phase.ToString());
                YardSnow.KeyForTest = false;
                // As a queen: larger, her own arms and mittens.
                Wear(PieceKind.Queen);
                Put(stand, 270f);
                Yard.Bots.PinForTest(0, foe, 90f, 60f);
            });
            Add("snow: a queen", 0.9f, () => { });
            Pack("a queen packs");
            Add("snow: a queen's ball", 0.3f, () =>
            {
                Vector3 at = Pawn.Hips.position;
                Picture("99_snow_queen", at + new Vector3(-1.7f, 0.6f, -1.9f), at + Vector3.up * 0.3f, 44f);
                Check("SN14 another piece packs a ball too", Pawn.Snow.Hands.Phase == SnowPhase.Ball, Pawn.Snow.Hands.Phase.ToString());
                settled = 0;
            }, () => Pawn.Snow.Hands.Phase == SnowPhase.Ball, 3f);
            // At the row's rook: a ball that ends on a figure leaves its snow on the figure's own shape.
            Aim("snow: at a figure", () => Yard.Pieces.PadAt(3) + new Vector3(0f, 0.6f, L.PieceBehind), 0.3f, () => { landed = Yard.Snow.Landed; hits = Yard.Snow.HitsShown; });
            Add("snow: on a figure", 0f, () => { }, () => Yard.Snow.Landed > landed, 4f);
            Add("snow: what stays on it", 0.35f, () =>
            {
                bool there = LiesOn(Yard.Pieces.FigureAt(Yard.Snow.LastEnd), out float away, out float thick, out float within, out int points);
                Check("SN15 the figures of the row stop a ball, which leaves its snow on them, on their own shape", Yard.Snow.Landed == landed + 1 && Yard.Snow.HitsShown == hits && there && away < 0.07f && thick > 0.012f && within < 0.03f,
                      "landed " + (Yard.Snow.Landed - landed) + ", hits " + (Yard.Snow.HitsShown - hits) + (there ? "; " + points + " points, the farthest " + M(away * 100f) + " cm from the skin, " + M(thick * 100f) + " cm thick, " + M(within * 100f) + " % in it" : "; no snow on it"));
                Vector3 at = Yard.Snow.LastEnd;
                Vector3 back = Flat(Pawn.Hips.position - at).normalized;   // from where it was thrown, a little to the side
                Picture("99_snow_on_a_figure", at + back * 1.3f + Vector3.Cross(Vector3.up, back) * 0.6f + Vector3.up * 0.3f, at, 40f);
            });
            // There is more to hit than pawns: the big keyboard, and the eagles.
            Add("snow: a ball at a key", 0f, () =>
            {
                Vector3 key = Yard.Piano.KeyCentre(12);
                notes = Yard.Piano.NotesPlayed;
                landed = Yard.Snow.Landed;
                Yard.Snow.ThrowForTest(Pawn, key + new Vector3(-3.5f, 1.2f, 0f), key);
            });
            Add("snow: the key hit", 0f, () =>
            {
                Check("SN21 a ball that comes down on the big keyboard plays the key it hits", Yard.Snow.Landed == landed + 1 && Yard.Piano.NotesPlayed == notes + 1 && Yard.Piano.LastKey == 12,
                      (Yard.Snow.Landed - landed) + " landed at " + V(Yard.Snow.LastEnd) + ", " + (Yard.Piano.NotesPlayed - notes) + " notes, the last key " + Yard.Piano.LastKey);
                Vector3 at = Yard.Piano.KeyCentre(12);
                Picture("99_snow_on_a_key", at + new Vector3(-2.6f, 1.5f, -1.2f), at, 46f);
            }, () => Yard.Snow.Landed > landed, 3f);
            Add("snow: a ball at an eagle", 0f, () =>
            {
                var e = Eagle(0);
                hits = e.SnowHits;
                Vector3 front = Quaternion.Euler(0f, e.Perch.yaw, 0f) * Vector3.forward, body = e.Body.bounds.center;
                Yard.Snow.ThrowForTest(Pawn, body + front * 4f + Vector3.up * 0.4f, body);
            });
            Add("snow: the eagle hit", 0.25f, () => { }, () => Eagle(0).SnowHits > hits, 3f);
            Add("snow: the eagle's face", 0f, () =>
            {
                var e = Eagle(0);
                Check("SN22 an eagle hit by one starts and cries out, and stays where it is", e.SnowHits == hits + 1 && e.Feeling == EagleMood.Surprised && e.Crying && e.Now == YardEagle.Mode.Perched,
                      (e.SnowHits - hits) + " hit, " + e.Feeling + ", crying " + e.Crying + ", " + e.Now);
                Vector3 front = Quaternion.Euler(0f, e.Perch.yaw, 0f) * Vector3.forward, body = e.Body.bounds.center;
                Picture("99_snow_eagle_startled", body + front * 3f + Vector3.up * 0.7f + Vector3.Cross(Vector3.up, front) * 0.9f, body + Vector3.up * 0.35f, 44f);
            });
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
                Check("SNN1 the right button in the snow, the piece, the side and the point aimed at travel with a player's keys", ok && got.snow && got.black && got.piece == PieceKind.Queen
                      && (got.aimPoint - sent.aimPoint).magnitude < 0.02f && got.ride == 2 && !got.chess, ok ? got.piece + ", aim " + V(got.aimPoint) : "not read");
                var people = new List<PersonNet>
                {
                    new PersonNet { id = 11, black = true, snow = SnowPhase.Ball, stone = true }, new PersonNet { id = 12, snow = SnowPhase.Ball, stone = true }, new PersonNet { id = 13, snow = SnowPhase.Rolling }, new PersonNet { id = 14, rolled = true },
                };
                var back = new List<PersonNet>();
                byte[] told = (byte[])YardWire.People(42, 777, people, 12).Clone();
                bool read = YardWire.ReadPeople(told, 42, out uint at, back);
                Check("SNN2 everybody's side and hands come out as they went in, a stone told only to whose it is", read && at == 777 && back.Count == 4 && back[0].id == 11 && back[0].black && back[3].rolled && !back[2].rolled
                      && back[0].snow == SnowPhase.Ball && !back[0].stone && back[1].stone && !back[1].black && back[2].snow == SnowPhase.Rolling && !YardWire.ReadPeople(told, 43, out _, back), read ? told.Length + " bytes for four" : "not read");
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
            bool held = false;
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
                bool blackTold = false, ballTold = false, aimTold = false, onMe = false;
                var into = new List<PersonNet>();
                for (int n = from; n < fake.Sent.Count; n++)
                {
                    var p = fake.Sent[n];
                    if (p.peer != Other) continue;
                    if (YardWire.ReadPeople(p.bytes, fake.Match, out _, into))
                    {
                        people++;
                        foreach (var who in into) if (who.id == Other) { blackTold |= who.black; ballTold |= who.snow == SnowPhase.Ball; aimTold |= who.snow == SnowPhase.Aiming; }
                    }
                    else if (YardWire.ReadSnow(p.bytes, fake.Match, out var note))
                    {
                        if (note.kind == SnowNote.Throw && note.who == Other) balls++;
                        if (note.kind == SnowNote.End) { ends++; onMe |= note.who == Me; }
                    }
                }
                Check("SNN5 its two buttons pack, aim and throw a ball here, which hits this PC's pawn", Yard.Snow.HitsShown > hits && Yard.Snow.LastHit == Pawn, "hits " + (Yard.Snow.HitsShown - hits) + ", hands " + OtherPawn.Snow.Hands.Phase);
                Check("SNN6 it is told its side, its hands, the ball thrown and whom it hit", people > 10 && blackTold && ballTold && aimTold && balls == 1 && ends == 1 && onMe,
                      people + " words of everybody, " + balls + " thrown, " + ends + " ended, on this PC's pawn " + onMe);
            }, () =>
            {
                // Half a second to come to stand, a click of the right button, then the left one held and let go of at this PC's pawn.
                float t = Time.time - since;
                bool hold = t > 1.6f && t < 2.2f;
                Feed(Vector2.zero, 270f, piece: PieceKind.Queen, black: true, snow: t > 0.5f && t < 0.7f, shovePress: hold && !held, hold: hold, aimPoint: MiddleOf(Pawn));
                held = hold;
                return Yard.Snow.HitsShown > hits;
            }, 8f);
            AddNetSnowmanSteps();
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
            YardSnow.KeyForTest = t > 0.9f && t < 1.1f;
            if (t > 2.1f && t < 2.7f) Hold();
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
            Check("SNN8 with another PC simulating, a throw is shown from the packets alone: the packing, the ball, the aim, the throw and where it ends",
                  tapeHands.Contains(SnowPhase.Packing) && tapeHands.Contains(SnowPhase.Ball) && tapeHands.Contains(SnowPhase.Aiming) && tapeHands.Contains(SnowPhase.Throwing) && Yard.Snow.Thrown == tapeThrown + 1 && Yard.Snow.Landed == tapeLanded + 1
                  && Yard.Snow.InFlight == 0, string.Join(", ", tapeHands) + "; " + (Yard.Snow.Thrown - tapeThrown) + " thrown, " + (Yard.Snow.Landed - tapeLanded) + " landed");
            Check("SNN9 and so is a side", tapeBlack && Pawn.Team == Teams.Black, "team " + Pawn.Team);
            Yard.Local.Black = false;
        }
    }
}
