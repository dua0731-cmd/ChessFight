using System.Collections.Generic;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.Game
{
    // R1185: the stage Sword Fight's pieces come on to as they are picked (LoadingScreenView.PickShow.cs): one piece with its sword, moved by
    // SwordEntrances, drawn every frame into a clear picture over the hall (Backdrops/PickHall, whose floor is seen by the same camera). It
    // stands far below the scenes with its own light (SwordLight), and draws only when asked.
    public sealed class PickStage
    {
        public const float StageWide = 1280f, StageTall = 720f;
        // The camera on the 1280 x 720 stage: its focal length, where its axis meets it, how far back and up its eye is and how high it aims
        // (metres of a figure at its own size). make_duel_stages.py draws PickHall's floor by these.
        const float Focal = 2069f, AxisX = 640f, AxisY = 341f, Back = 15f, EyeUp = 3.4f, AimUp = 1.58f;
        static readonly Vector3 Origin = new Vector3(0f, -2100f, 0f);

        /// <summary>One point along the blade's last moment: near the guard and the tip on the stage, how strong its light is and whether the
        /// piece stands before it.</summary>
        public struct Glow { public Vector2 Low, Tip; public float Light; public bool Behind; }

        public readonly List<Glow> Trail = new List<Glow>();
        public RenderTexture Picture { get; private set; }

        GameObject root;
        Camera camera;
        SwordLight light;
        SwordFigure figure;
        PieceKind shown = PieceKind.Pawn;
        int shownTeam = -1, shownSkin = -2;
        SwordStance stance = SwordStance.Rest;

        /// <summary>How large a piece stands: the small ones come nearer, so that all fill the middle of the screen.</summary>
        public static float Size(PieceKind kind) =>
            kind == PieceKind.Rook ? 1.32f : kind == PieceKind.Knight ? 1.36f : kind == PieceKind.Bishop ? 1.13f : 1f;

        /// <summary>The piece on it now (the pawn: none).</summary>
        public PieceKind Shown => shown;
        public bool Holds(PieceKind kind, int team, int skin) => figure != null && shown == kind && shownTeam == team && shownSkin == skin;

        void Build(int width, int height)
        {
            root = new GameObject("Pick Stage");
            root.transform.position = Origin;
            light = new SwordLight(root.transform);
            var rig = new GameObject("Pick Camera");
            rig.transform.SetParent(root.transform, false);
            camera = rig.AddComponent<Camera>();
            camera.enabled = false;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.16f, .09f, .04f, 0f);
            camera.nearClipPlane = 1f;
            camera.farClipPlane = 60f;
            camera.allowHDR = false;
            camera.allowMSAA = true;
            rig.transform.localPosition = new Vector3(0f, EyeUp, -Back);
            rig.transform.LookAt(root.transform.TransformPoint(new Vector3(0f, AimUp, 0f)));
            const float near = 1f;
            camera.projectionMatrix = Matrix4x4.Frustum(-AxisX / Focal * near, (StageWide - AxisX) / Focal * near, -(StageTall - AxisY) / Focal * near, AxisY / Focal * near, near, 60f);
            Picture = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4, name = "Pick Stage" };
            Picture.Create();
        }

        /// <summary>Puts this piece on the stage in place of the one before.</summary>
        public void Hold(PieceKind kind, int team, int skin, GameObject model, int width, int height)
        {
            if (root == null) Build(width, height);
            figure?.Destroy();
            figure = SwordFigure.Build(kind, team, skin, model, root.transform);
            GameCharacters.SweepSkinned();   // smooth at once (the sweep comes by once a second)
            shown = kind;
            shownTeam = team;
            shownSkin = skin;
            Trail.Clear();
        }

        /// <summary>The stance `frame` frames into the entrance, or into the raising of the sword once it is `chosen` (frames since, below 0:
        /// not yet), drawn into Picture. False while nothing stands here.</summary>
        public bool Show(float frame, float chosen)
        {
            if (figure == null) return false;
            float size = Size(shown);
            Trail.Clear();
            if (frame < SwordEntrances.Frames + TrailFrames && chosen < 0f) Follow(frame, size);
            stance = SwordEntrances.At(shown, frame);
            if (chosen >= 0f) stance = SwordEntrances.Chosen(shown, SwordEntrances.At(shown, frame - chosen), chosen);
            figure.Stand(stance, size);
            light.Draw(camera, Picture, shownTeam);
            return true;
        }

        // The light the blade leaves behind: where it was over the last few frames of the entrance, bright only where it was fast.
        const float TrailFrames = 5.5f, TrailStep = .25f, TrailPiece = .16f, Slow = .16f, Fast = .34f;
        const int TrailMost = 14;

        void Follow(float frame, float size)
        {
            float axis = Depth(new Vector3(0f, LobbyStage.MenuTall(shown) * .5f * size, 0f)), most = 0f;
            int steps = Mathf.RoundToInt(TrailFrames / TrailStep);
            bool any = false;
            float before = 0f;
            Vector3 low = default, tip = default;
            for (int i = steps; i >= 0; i--)
            {
                float at = frame - i * TrailStep;
                if (at < 0f) continue;
                figure.Stand(SwordEntrances.At(shown, at), size);
                if (!figure.Blade(out var lowNow, out var tipNow)) return;
                float gone = any ? (tipNow - tip).magnitude / size : 0f, speed = gone / TrailStep;
                // (a cut goes half round between two of these: its curve in as many pieces as it needs)
                int pieces = any ? Mathf.Clamp(Mathf.CeilToInt(gone / TrailPiece), 1, TrailMost) : 1;
                for (int k = 1; k <= pieces; k++)
                {
                    float share = k / (float)pieces, then = at - TrailStep * (1f - share);
                    if (k < pieces)
                    {
                        figure.Stand(SwordEntrances.At(shown, then), size);
                        figure.Blade(out low, out tip);
                    }
                    else { low = lowNow; tip = tipNow; }
                    float light = any ? Lit(Mathf.Lerp(before, speed, share), (frame - then) / TrailFrames) : 0f;
                    most = Mathf.Max(most, light);
                    var middle = root.transform.InverseTransformPoint(Vector3.Lerp(low, tip, .6f));
                    Trail.Add(new Glow { Low = Seen(low), Tip = Seen(tip), Light = light, Behind = Depth(middle) > axis + .05f * size });
                }
                before = speed;
                any = true;
            }
            if (most < .02f) Trail.Clear();
        }

        static float Lit(float speed, float age) => Mathf.Clamp01((speed - Slow) / Fast) * Mathf.Pow(Mathf.Clamp01(1f - age), 1.25f);

        float Depth(Vector3 local) => -camera.worldToCameraMatrix.MultiplyPoint(root.transform.TransformPoint(local)).z;

        // Where a point of the world is on the 1280 x 720 stage.
        Vector2 Seen(Vector3 world)
        {
            var p = camera.worldToCameraMatrix.MultiplyPoint(world);
            float deep = Mathf.Max(.1f, -p.z);
            return new Vector2(AxisX + Focal * p.x / deep, AxisY - Focal * p.y / deep);
        }

        /// <summary>Where the piece's feet would touch the floor on the stage, and how high over it they are (metres).</summary>
        public Vector2 Feet(out float high)
        {
            float size = Size(shown);
            high = stance.Y;
            return root == null ? new Vector2(AxisX, 553f) : Seen(root.transform.TransformPoint(new Vector3(stance.X, 0f, stance.Z) * size));
        }

        public void Dispose()
        {
            figure = null;
            shown = PieceKind.Pawn;
            if (root != null) Object.Destroy(root);
            root = null;
            camera = null;
            if (Picture != null) { Picture.Release(); Object.Destroy(Picture); Picture = null; }
            Trail.Clear();
        }
    }
}
