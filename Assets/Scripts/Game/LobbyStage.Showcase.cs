using System;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.Game
{
    // R736 (the lobby's 기물 도감 tab, mock-up A): the chosen piece big on the lobby's board, between the HUD's list on
    // the left and its panel on the right, turning slowly; a drag across the stage turns it (NetworkHudView.CodexSpin).
    // The party steps off the board while 기물 도감 or 전적 is up.
    // R1135: the 전적 page's piece - the one played most - on a round stand of its own over the page's numbers. The stand is
    // held to its place and size on the screen (`stand` says both), a set way in front of the camera, so it fits the page in
    // any window; the piece looks at the camera and only sways.
    // R1135 (2026-12-23): in the kingdom hall every page's piece stands so, on a low round stand, in the party's own light, the hall
    // behind it out of focus (LobbyStage.Backdrop.cs); 기물 도감's turns, and is turned by a drag, as before. What 도전과제 and
    // 꾸미기 show stands there too (LobbyStage.Goods.cs), and glides to the middle and near for 크게 보기 (LobbyStage.Look.cs).
    public sealed partial class LobbyStage
    {
        // About 1.9 m tall for a pawn, a head over the lineup's own player (1.3).
        const float ShowcaseScale = 1.9f;
        // Where the piece's feet go on screen (from the bottom left): the gap between the HUD's list and panel.
        static readonly Vector2 ShowcaseViewport = new Vector2(.415f, .27f);
        // Turning by itself (radians a second), and how long a drag holds it still after.
        const float ShowcaseTurn = .35f, ShowcaseHold = 2.5f;

        const float StandAwayElsewhere = 9f, StandAwayHall = 5.7f, StandRadius = .84f, StandHeight = .085f;
        float StandAway => hall ? StandAwayHall : StandAwayElsewhere;
        const float StandSway = .45f;   // radians to each side
        // How tall a piece stands there (the stand's metres), and in a match (a pawn 1.53 m, the others by
        // RagdollPawn.PieceHeightOverPawn), by PieceKind: what it holds is as big against it as there.
        static float StoodTall(PieceKind kind) =>
            kind == PieceKind.King ? 2.4f : kind == PieceKind.Queen ? 2.3f : kind == PieceKind.Bishop ? 2.25f : kind == PieceKind.Knight ? 2.15f : kind == PieceKind.Rook ? 2.05f : 1.95f;
        static float MatchTall(PieceKind kind) =>
            1.53f * (kind == PieceKind.King ? 1.2f : kind == PieceKind.Queen ? 1.16f : kind == PieceKind.Bishop ? 1.12f : kind == PieceKind.Knight ? 1.08f : kind == PieceKind.Rook ? 1.04f : 1f);
        // How tall the menu's figures are at a scale of 1, feet to top (measured on their meshes 2026-12-23).
        internal static float MenuTall(PieceKind kind) =>
            kind == PieceKind.King ? 3.09f : kind == PieceKind.Queen ? 2.81f : kind == PieceKind.Bishop ? 2.53f : kind == PieceKind.Knight ? 2.26f : kind == PieceKind.Rook ? 1.98f : 1.75f;
        const float SwordTop = 2.52f;   // a raised sword's point no higher than this: its piece a little smaller if need be

        LastSceneFigure showcase;
        GameObject standBody;
        Transform standShade;   // under it
        Func<Vector3> standAt;
        bool standTurns;
        float standPiece = 1f, standFigure = 2f;   // the figure's scale there, and how tall that is
        float standDisc = 1f;
        Vector3 standSpot;     // the top of the stand, in the stage
        float standSize = 1f;  // how big a metre on it is there
        float showcaseSince, armedSince;
        int armSkin = -1;             // the sword skin in its hand (CourtInventory; -1: the piece's own sword)
        ResourceRequest armLoading;   // that skin's model on its way
        PieceKind showcaseKind;
        int showcaseTeam = -1;
        bool partyAway;
        /// <summary>The party is off the board and the hall goes out of focus: a page or the mode screen is up.</summary>
        public bool PartyOut => partyAway;
        float showcaseYaw, showcaseHeldUntil;

        // Away: the party off the board (any tab but 로비). Piece: what stands there instead (null: nothing) - on the board, or
        // with `stand` on the stand, its feet at that fraction of the screen from the bottom left, z the share of the screen's
        // height a metre there takes. Turns: slowly round and round, else it looks at the camera and sways. Armed: with the
        // sword it fights with, or with `skin` (a sword skin of 꾸미기; -1: none worn) in its place.
        public void Showcase(bool away, PieceKind? piece, int team, Func<Vector3> stand = null, bool turns = false, bool armed = false, int skin = -1)
        {
            if (view == null) stand = null;
            armed &= stand != null && piece != null && piece.Value != PieceKind.Pawn;
            bool same = armed && (ownSword != null || armLoading != null) && armSkin == skin && goodItem < 0 && showcaseKind == piece.Value && showcaseTeam == team;
            if (!same) EndGood();
            standDisc = standDiscTo = 1f;   // after a ride or a sword alone
            lookPitch = 0f;
            PartyAway(away);
            if (piece == null)
            {
                DropFigure();
                Stand(null);
                return;
            }
            if (showcase != null && showcaseKind == piece.Value && showcaseTeam == team && (standAt != null) == (stand != null))
            {
                if (stand != null) { standAt = stand; standTurns = turns; }
                Arm(armed, skin);
                return;
            }
            if (showcase != null) Destroy(showcase.Root);
            showcaseKind = piece.Value;
            showcaseTeam = team;
            showcaseSince = Time.unscaledTime;
            if (stand != null) showcaseYaw = 0f;
            Stand(stand);
            standTurns = turns;
            if (standAt != null)
            {
                StandFigure("Record " + showcaseKind);
                Arm(armed, skin);
                if (armLoading != null) showcase.Root.SetActive(false);   // it comes with its sword: its size goes by it
                HoldStand();
                return;
            }
            var at = ShowcaseSpot();
            // Facing the camera, as the lineup does.
            var toward = view != null ? transform.InverseTransformPoint(view.transform.position) : at + Vector3.forward;
            toward.y = at.y;
            showcase = MenuArt.Figure(transform, showcaseKind, team == 1 ? 1 : 0, at, toward, ShowcaseScale * stageScale);
            showcase.Root.name = "Codex " + showcaseKind;
        }

        // The piece's own sword or the skin worn for it in its hand, or put away.
        void Arm(bool armed, int skin)
        {
            if (!armed)
            {
                if (ownSword != null) Destroy(ownSword);
                ownSword = null;
                armLoading = null;
                Grow(null);
                Appear();
                return;
            }
            if (ownSword != null || armLoading != null) return;   // the same sword: Showcase put another one away
            armSkin = skin;
            string source = SwordSkins.Source(skin);
            armLoading = source.Length > 0 ? Resources.LoadAsync<GameObject>(source) : null;
            if (armLoading == null || armLoading.isDone) Draw();
        }

        // The sword into the hand, a skin's once its model is loaded.
        void Draw()
        {
            var model = armLoading != null ? armLoading.asset as GameObject : null;
            armLoading = null;
            ownSword = model != null ? SkinSword(model, showcaseKind, armSkin) : OwnSword(showcaseKind, showcaseTeam);
            Grow(ownSword != null ? ownSword.transform : null);
            armedSince = Time.unscaledTime;
            Appear();
        }

        // A figure that waited for its sword drops on the stand now.
        void Appear()
        {
            if (showcase == null || showcase.Root.activeSelf) return;
            showcase.Root.SetActive(true);
            showcaseSince = armedSince = Time.unscaledTime;
        }

        void PartyAway(bool away)
        {
            if (partyAway != away)
            {
                partyAway = away;
                for (int i = 0; i < Spots; i++) if (bodies[i] != null) bodies[i].SetActive(!away);
            }
            SoftHall(away);
        }

        void DropFigure()
        {
            if (showcase != null) Destroy(showcase.Root);
            showcase = null;
            showcaseTeam = -1;
        }

        // showcaseKind of showcaseTeam in the party's light, as tall as its kind stands there.
        void StandFigure(string name)
        {
            showcase = MenuArt.Figure(transform, showcaseKind, showcaseTeam == 1 ? 1 : 0, Vector3.zero, Vector3.forward, 1f);
            showcase.Root.name = name;
            Grow(null);
            PartyLook(showcase.Root);
            GameCharacters.Round(showcase.Root);
        }

        // The figure's size, for a sword raised in its hand smaller if its point would reach too high.
        void Grow(Transform sword)
        {
            standFigure = StoodTall(showcaseKind);
            if (sword != null)
            {
                float over = .47f + .93f * SwordOver(sword) / MatchTall(showcaseKind);   // the point over the feet, in heights of the piece
                standFigure = Mathf.Min(standFigure, SwordTop / over);
            }
            standPiece = standFigure / MenuTall(showcaseKind);
        }

        // The stand itself: a low disc of dark polished wood with a gold rim, its shade under it (null: put away).
        void Stand(Func<Vector3> at)
        {
            standAt = at;
            if (standBody != null) standBody.SetActive(at != null);
            if (at == null || standBody != null) return;
            standBody = StandDisc(transform, "Record Stand");
            if (!hall) { PartyLook(standBody); return; }
            var flat = Quaternion.Euler(90f, 0f, 0f);
            standShade = LastSceneArt.Part(standBody.transform, "Under", LastSceneArt.Panel(1f, 1f), FootShade(), new Vector3(0f, -StandHeight - .03f, .02f), flat, new Vector3(3.1f, 2.7f, 1f), false).transform;
            LayFloor();
            PartyLook(standBody);
        }

        static Material FootShade() => LastSceneArt.Blended("stand shade", MenuArt.RadialTexture(), ShadeColor);

        // The disc with its rims, its top at the parent's middle, and the shade of what stands on it (the name screen's too).
        internal static GameObject StandDisc(Transform parent, string name)
        {
            var body = LastSceneArt.Group(parent, name, Vector3.zero);
            var t = body.transform;
            var gold = MenuArt.BrassMetal();
            var wood = MenuArt.Wood(MenuArt.DarkWood, .72f, new Vector2(3f, 1f));
            LastSceneArt.Part(t, "Disc", LastSceneArt.Cylinder(StandRadius * 1.03f, StandRadius, StandHeight, 96), wood, new Vector3(0f, -StandHeight / 2f, 0f), null, null, false);
            LastSceneArt.Part(t, "Rim", MenuArt.Torus(StandRadius, .017f, 96), gold, new Vector3(0f, -.006f, 0f), null, null, false);
            LastSceneArt.Part(t, "Inlay", MenuArt.Torus(StandRadius * .84f, .007f, 96), gold, new Vector3(0f, .001f, 0f), null, null, false);
            LastSceneArt.Part(t, "Foot", MenuArt.Torus(StandRadius * 1.03f, .012f, 96), gold, new Vector3(0f, -StandHeight, 0f), null, null, false);
            LastSceneArt.Part(t, "Shade", LastSceneArt.Panel(1f, 1f), FootShade(), new Vector3(0f, .010f, 0f), Quaternion.Euler(90f, 0f, 0f), new Vector3(1.5f, 1.3f, 1f), false);
            return body;
        }

        // The stand to its place on the screen, and the figure on it.
        void HoldStand()
        {
            var at = StandNow();
            float open = 2f * Mathf.Tan(view.fieldOfView * .5f * Mathf.Deg2Rad);
            float size = at.z * open * StandAway;   // 1 on a 16:9 window
            var ray = view.ViewportPointToRay(new Vector3(at.x, at.y, 0f));
            float along = Mathf.Max(.2f, Vector3.Dot(ray.direction, view.transform.forward));
            var spot = transform.InverseTransformPoint(ray.GetPoint(StandAway / along));
            standSpot = spot;
            standSize = size;
            standBody.transform.localPosition = spot;
            standBody.transform.localRotation = Quaternion.identity;
            standBody.transform.localScale = Vector3.one * (size * standDisc);
            // its shade on the floor is there only while it stands upright (크게 보기)
            if (standShade != null) standShade.localScale = new Vector3(3.1f, 2.7f, 1f) * Mathf.Clamp01(1.2f - Mathf.Abs(lookPitch) / 10f);
            if (showcase == null) return;
            showcase.Root.transform.localScale = Vector3.one * (standPiece * size);
            var toward = transform.InverseTransformPoint(view.transform.position);
            toward.y = spot.y;
            showcase.Place(spot, toward);
        }

        // On the stand: it drops on, waves hello - or draws its sword - and stands there breathing.
        void StandPose(float t, float dt)
        {
            if (theatre != null) showcaseHeldUntil = t + .4f;   // R1135 ⑤: its skill ends facing the way it began
            float age = t - showcaseSince, breath = Mathf.Sin(t * 1.9f);
            if (t >= showcaseHeldUntil) showcaseYaw = !standTurns ? Mathf.Lerp(showcaseYaw, 0f, 1f - Mathf.Exp(-dt * 3f)) : age > 1.6f ? showcaseYaw + ShowcaseTurn * dt : showcaseYaw;
            var p = new FigurePose
            {
                Yaw = showcaseYaw + (standTurns ? 0f : StandSway * Mathf.Sin(t * .5f)), Squash = -.011f * breath, Tip = .015f * Mathf.Sin(t * .61f)
            };
            float left = ArmDown + .14f + .05f * breath, right = left;
            if (!GameSettings.ReduceShake)
            {
                float land = Mathf.Clamp01(age / .2f);
                p.Jump += .3f * (1f - land * land);
                if (age > .2f) p.Squash += .09f * Mathf.Sin(Mathf.Clamp01((age - .2f) / .26f) * Mathf.PI);
                if (ownSword == null && age < 2.1f)
                {
                    float hello = Smooth(Mathf.Clamp01((age - .3f) / .22f)) * Smooth(Mathf.Clamp01((2.1f - age) / .32f));
                    right = Mathf.Lerp(right, 1.72f + .42f * Mathf.Sin(age * 12.5f), hello);
                }
            }
            float draw = ownSword == null ? 0f : GameSettings.ReduceShake ? 1f : Smooth(Mathf.Clamp01((t - armedSince - .05f) / .42f));
            if (ownSword != null) right = Mathf.Lerp(right, .42f, draw) + .04f * breath;
            p.ArmLeft = left;
            p.ArmRight = right;
            showcase.Pose(p);
            if (ownSword != null) HoldSword(ownSword.transform, draw, t);
        }

        public void SpinShowcase(float degrees)
        {
            showcaseYaw += degrees * Mathf.Deg2Rad;
            showcaseHeldUntil = Time.unscaledTime + ShowcaseHold;
        }

        // On the board where the camera sees the gap between the HUD's list and panel (kept on the board).
        Vector3 ShowcaseSpot()
        {
            var fallback = MenuArt.Web(-1f * stageScale, Top, .5f * stageScale);
            if (view == null) return fallback;
            var plane = new Plane(transform.up, transform.TransformPoint(new Vector3(0f, Top, 0f)));
            var ray = view.ViewportPointToRay(new Vector3(ShowcaseViewport.x, ShowcaseViewport.y, 0f));
            if (!plane.Raycast(ray, out float distance)) return fallback;
            var local = transform.InverseTransformPoint(ray.GetPoint(distance));
            float edge = BoardSize * BoardScale * .5f - .6f * stageScale;   // QA 20: the hall's smaller board
            local.x = Mathf.Clamp(local.x, -edge, edge);
            local.z = Mathf.Clamp(local.z, -edge, edge);
            local.y = Top;
            return local;
        }

        void TickShowcase(float t, float dt)
        {
            Uncrop();
            TickSoft(dt);
            if (GoodUp) { TickLook(dt); HoldStand(); TickGood(t, dt); Crop(); return; }
            if (showcase == null) return;
            if (armLoading != null && armLoading.isDone) Draw();
            if (standAt != null)
            {
                HoldStand();
                StandPose(t, dt);
                return;
            }
            if (Time.unscaledTime >= showcaseHeldUntil) showcaseYaw += ShowcaseTurn * dt;
            float b = Mathf.Max(0f, Mathf.Sin(t * 2.4f));
            showcase.Pose(new FigurePose { Yaw = showcaseYaw, Jump = b * .05f, Squash = -.03f * b, Arm = .25f + .2f * Mathf.Sin(t * 2.4f) });
        }
    }
}
