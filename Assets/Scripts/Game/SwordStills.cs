using System.Collections.Generic;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.Game
{
    // The pieces of Sword Fight's screens as the match's own 3D models, each holding its player's sword (R977: the flat chess icons read as
    // pasted on; R1185: with the sword, seen a little from above as the stages behind them are), one clear picture for each piece, side and
    // sword: the pick's row, our team's panels and the clash. Each is drawn once far below the scenes, then only shown; one drawn for our
    // side looks to the right, and the other side's is the same turned over.
    public sealed class SwordStills
    {
        /// <summary>One drawn piece: where its feet are in the picture (shares of it from the top left) and how much of its height it takes.</summary>
        public sealed class Still
        {
            public RenderTexture Picture;
            public Vector2 Feet;
            public float Tall;

            /// <summary>Where the picture goes for its piece to stand at `feet`, `tall` high.</summary>
            public Rect Place(Vector2 feet, float tall, bool turned = false)
            {
                float side = tall / Tall;
                return new Rect(feet.x - (turned ? 1f - Feet.x : Feet.x) * side, feet.y - Feet.y * side, side, side);
            }

            /// <summary>The square of the picture its head fills (HexFace).</summary>
            public Rect Head
            {
                get
                {
                    float side = Tall * .60f;
                    return new Rect(Feet.x - side * .5f, Feet.y - Tall - side * .07f, side, side);
                }
            }
        }

        const int Size = 768, Probe = 128;
        const float Fov = 18f, Pitch = 8f;
        // the picture's side over what it holds: a little room round it
        const float Margin = 1.05f;
        static readonly Vector3 Origin = new Vector3(0f, -1800f, 0f);

        readonly Dictionary<int, Still> stills = new Dictionary<int, Still>();
        readonly SwordModels models;
        GameObject root;
        Camera camera;
        SwordLight light;
        Texture2D probe;

        public SwordStills(SwordModels models) { this.models = models; }

        static int Key(PieceKind kind, int team, int skin) => ((int)kind * 2 + (team == 1 ? 1 : 0)) * 256 + skin + 1;

        /// <summary>The picture of a piece in its team's colours with that sword, drawn now if it is not yet. Null for a pawn (no pick) and
        /// while its sword is on its way.</summary>
        public Still Get(PieceKind kind, int team, int skin) => Get(kind, team, skin, false);

        /// <summary>The same, waiting for the sword (the editor's own pictures).</summary>
        public Still Now(PieceKind kind, int team, int skin) => Get(kind, team, skin, true);

        Still Get(PieceKind kind, int team, int skin, bool wait)
        {
            if (kind == PieceKind.Pawn) return null;
            if (stills.TryGetValue(Key(kind, team, skin), out var done) && (done == null || done.Picture != null && done.Picture.IsCreated())) return done;
            return models.Ready(kind, skin, out var model, wait) ? Draw(kind, team, skin, model) : null;
        }

        /// <summary>Whether that picture is there (one still to be drawn may be asked for a frame at a time).</summary>
        public bool Has(PieceKind kind, int team, int skin) => kind == PieceKind.Pawn || stills.ContainsKey(Key(kind, team, skin));

        public void Dispose()
        {
            foreach (var still in stills.Values)
                if (still?.Picture != null)
                {
                    still.Picture.Release();
                    Object.Destroy(still.Picture);
                }
            stills.Clear();
            if (root != null) Object.Destroy(root);
            root = null;
            if (probe != null) Object.Destroy(probe);
            probe = null;
        }

        void Build()
        {
            root = new GameObject("Sword Stills");
            root.transform.position = Origin;
            light = new SwordLight(root.transform);
            var rig = new GameObject("Camera");
            rig.transform.SetParent(root.transform, false);
            camera = rig.AddComponent<Camera>();
            camera.enabled = false;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.10f, .06f, .03f, 0f);
            camera.fieldOfView = Fov;
            camera.aspect = 1f;
            camera.nearClipPlane = .3f;
            camera.farClipPlane = 80f;
            camera.allowHDR = false;
            camera.allowMSAA = true;
        }

        Still Draw(PieceKind kind, int team, int skin, GameObject model)
        {
            if (root == null) Build();
            SwordFigure figure = null;
            try { figure = SwordFigure.Build(kind, team, skin, model, root.transform); }
            catch (System.Exception e) { Debug.LogWarning("[Loading] 결투 화면 기물 모델을 만들지 못했습니다: " + kind + " - " + e.Message); }
            if (figure == null) return stills[Key(kind, team, skin)] = null;
            // R1148: smooth, as it is in the match (drawn and gone before the once-a-second sweep, it kept its flat faces)
            GameCharacters.SweepSkinned();
            figure.Stand(SwordStance.Narrow, 1f);

            // a first, generous frame, a small draw to find what it really covers (a skin's sword may be any shape), then the frame round that
            float tall = LobbyStage.MenuTall(kind), view = tall * 2.1f;
            var aim = new Vector3(0f, tall * .62f, 0f);
            Frame(aim, view);
            if (Covered(view, out var seen))
            {
                aim += camera.transform.localRotation * new Vector3(seen.center.x, seen.center.y, 0f);
                view = Mathf.Max(seen.width, seen.height) * Margin;
                Frame(aim, view);
            }
            var target = RenderTexture.GetTemporary(new RenderTextureDescriptor(Size, Size, RenderTextureFormat.ARGB32, 24) { msaaSamples = 4 });
            var picture = new RenderTexture(Size, Size, 0, RenderTextureFormat.ARGB32) { name = "Sword still " + kind + (team == 1 ? " black" : " white") };
            picture.Create();
            light.Draw(camera, target, team);
            Graphics.Blit(target, picture);
            RenderTexture.ReleaseTemporary(target);
            Vector3 feet = At(Vector3.zero), top = At(new Vector3(0f, tall, 0f));
            figure.Destroy();
            return stills[Key(kind, team, skin)] = new Still { Picture = picture, Feet = new Vector2(feet.x, 1f - feet.y), Tall = Mathf.Max(.1f, top.y - feet.y) };
        }

        // Where a point of the stage falls in the frame, from its bottom left.
        Vector3 At(Vector3 local)
        {
            var p = camera.worldToCameraMatrix.MultiplyPoint(root.transform.TransformPoint(local));
            float half = Mathf.Tan(Fov * .5f * Mathf.Deg2Rad) * Mathf.Max(.1f, -p.z);
            return new Vector3(p.x / half * .5f + .5f, p.y / half * .5f + .5f, -p.z);
        }

        // The camera a little above, `view` across at `aim`.
        void Frame(Vector3 aim, float view)
        {
            var turn = Quaternion.Euler(Pitch, 0f, 0f);
            camera.transform.localRotation = turn;
            camera.transform.localPosition = aim - turn * Vector3.forward * (view * .5f / Mathf.Tan(Fov * .5f * Mathf.Deg2Rad));
        }

        // Draws the frame small and finds the covered pixels: their box about the frame's middle, in metres.
        bool Covered(float view, out Rect seen)
        {
            seen = default;
            var small = RenderTexture.GetTemporary(Probe, Probe, 24, RenderTextureFormat.ARGB32);
            light.Draw(camera, small, 0);
            if (probe == null) probe = new Texture2D(Probe, Probe, TextureFormat.RGBA32, false);
            var was = RenderTexture.active;
            RenderTexture.active = small;
            probe.ReadPixels(new Rect(0, 0, Probe, Probe), 0, 0);
            probe.Apply(false);
            RenderTexture.active = was;
            RenderTexture.ReleaseTemporary(small);
            var pixels = probe.GetPixels32();
            int x0 = Probe, y0 = Probe, x1 = -1, y1 = -1;
            for (int y = 0; y < Probe; y++)
                for (int x = 0; x < Probe; x++)
                    if (pixels[y * Probe + x].a > 24)
                    {
                        if (x < x0) x0 = x;
                        if (x > x1) x1 = x;
                        if (y < y0) y0 = y;
                        if (y > y1) y1 = y;
                    }
            if (x1 < 0) return false;
            // texture rows run up from the foot; a pixel's edges, not its middle
            float Along(float px) => (px / Probe - .5f) * view;
            seen = Rect.MinMaxRect(Along(x0), Along(y0), Along(x1 + 1), Along(y1 + 1));
            return seen.width > .01f && seen.height > .01f;
        }
    }
}
