using System;
using ChessFight.Game;
using ChessFight.Network;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ChessFight.RagdollLab
{
    // Reuse each shipped actor, clip, expression, prop and effect. There is no physical
    // character or AudioListener on this stage. The existing lobby camera is never moved.
    public sealed class CourtPerformance : ICourtPerformance
    {
        readonly GameObject stage;
        readonly Camera camera;
        readonly Material suit;
        readonly Action<float, Camera> sample;
        readonly Action release;
        readonly float start, duration;
        public RenderTexture Texture { get; private set; }
        bool disposed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Install()
        {
            CourtTheatre.Create = (piece, index) => new CourtPerformance(piece, index);
            EmoteKeys.PlayerPiece = LocalPiece;
        }

        static PieceKind LocalPiece()
        {
            foreach (var actor in RagdollPawn.All)
                if (actor != null && actor.IsSelf && actor.isActiveAndEnabled) return actor.Piece;
            return PieceKind.Pawn;
        }

        public CourtPerformance(PieceKind piece, int index)
        {
            if (!EmoteSlots.HasEmotes(piece) || index < 0 || index >= EmoteSlots.PerPiece) return;
            var origin = new Vector3(480f, 155f, 520f);
            stage = new GameObject("Shop performance");
            stage.transform.position = origin;
            var pawn = Resources.Load<GameObject>("PieceModels/PawnRush/" + piece);
            var skin = pawn != null ? pawn.GetComponentInChildren<SkinnedMeshRenderer>(true) : null;
            suit = skin != null && skin.sharedMaterial != null
                ? new Material(skin.sharedMaterial)
                : LitMaterials.NewLit(SlantBox.Hex(0xFFF0D1), .45f, .03f);
            // A slight three-quarter angle also avoids the ambiguous FromToRotation
            // for antiparallel vectors in the imported actors' rest poses.
            Vector3 facing = new Vector3(.12f, 0f, -1f).normalized;
            switch (piece)
            {
                case PieceKind.Pawn:
                {
                    var player = new PawnEmotePlayer(PawnEmoteCatalog.All[index], suit, origin, facing,
                        stage.transform);
                    release = player.Dispose;
                    if (!player.Valid) break;
                    duration = player.Info.length;
                    player.FlashScale = GameSettings.FlashScale;
                    sample = player.Evaluate;
                    break;
                }
                case PieceKind.Rook:
                {
                    var player = new RookEmotePlayer(RookEmoteCatalog.All[index], suit, origin, facing, 1.55f, false,
                        stage.transform);
                    release = player.Dispose;
                    if (!player.Valid) break;
                    duration = player.Info.length;
                    player.FlashScale = GameSettings.FlashScale;
                    sample = player.Evaluate;
                    break;
                }
                case PieceKind.Knight:
                {
                    var player = new KnightEmotePlayer(KnightEmoteCatalog.All[index], suit, origin, facing, 1.55f, false,
                        stage.transform);
                    release = player.Dispose;
                    if (!player.Valid) break;
                    duration = player.Info.length;
                    player.FlashScale = GameSettings.FlashScale;
                    sample = player.Evaluate;
                    break;
                }
                case PieceKind.Bishop:
                {
                    var player = new BishopEmotePlayer(BishopEmoteCatalog.All[index], suit, origin, facing, 1.55f, false,
                        stage.transform);
                    release = player.Dispose;
                    if (!player.Valid) break;
                    duration = player.Info.length;
                    player.FlashScale = GameSettings.FlashScale;
                    sample = player.Evaluate;
                    break;
                }
                case PieceKind.Queen:
                {
                    var player = new QueenEmotePlayer(QueenEmoteCatalog.All[index], suit, origin, facing, 1.55f, false,
                        stage.transform);
                    release = player.Dispose;
                    if (!player.Valid) break;
                    duration = player.Info.length;
                    player.FlashScale = GameSettings.FlashScale;
                    sample = player.Evaluate;
                    break;
                }
            }
            if (sample == null) { Dispose(); return; }
            var eye = new GameObject("Shop preview");
            eye.transform.SetParent(stage.transform, false);
            eye.transform.localPosition = new Vector3(-.9f, 1.32f, -4.25f);
            eye.transform.LookAt(origin + (piece == PieceKind.Pawn ? .68f : .8f) * Vector3.up);
            camera = eye.AddComponent<Camera>();
            camera.tag = "Untagged";
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.clear;
            camera.fieldOfView = piece == PieceKind.Pawn ? 28f : piece == PieceKind.Rook ? 38f : 34f;
            camera.nearClipPlane = .1f;
            camera.farClipPlane = 12f;
            camera.allowHDR = false;
            camera.useOcclusionCulling = false;
            camera.depth = -40;
            Texture = new RenderTexture(576, 576, 24, RenderTextureFormat.ARGB32) { name = "Shop emote" };
            camera.targetTexture = Texture;
            camera.aspect = 1;
            start = Time.unscaledTime;
            Advance();
        }

        public void Advance()
        {
            if (disposed || camera == null) return;
            sample(Mathf.Repeat(Time.unscaledTime - start, Mathf.Max(.1f, duration)), camera);
        }

#if UNITY_EDITOR
        public void SampleIcon(float fraction)
        {
            camera.fieldOfView *= 1.21f;
            sample(duration * Mathf.Clamp01(fraction), camera);
            camera.Render();
        }
#endif
        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            if (stage != null) stage.SetActive(false);
            if (camera != null) camera.targetTexture = null;
            release?.Invoke();
            if (Texture != null) { Texture.Release(); Object.Destroy(Texture); Texture = null; }
            if (suit != null) Object.Destroy(suit);
            if (stage != null) Object.Destroy(stage);
        }
    }
}
