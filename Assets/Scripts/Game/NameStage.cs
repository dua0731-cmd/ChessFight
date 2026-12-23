using System.Collections.Generic;
using ChessFight.Network;
using UnityEngine;
#if CF_URP
using UnityEngine.Rendering.Universal;
#endif

namespace ChessFight.Game
{
    // R1135: the pawn of the name screen (NameScreen): the game's own, on the stand the lobby's pages have. It turns all the way
    // round very slowly, as the user asked for that screen (R84: "이름 씬 오른쪽 체스가 아주 천천히 360도"), and a drag turns it; it
    // hops a little at every letter and jumps for joy at the finished name. (Until now it was a flat drawing of a glass pawn:
    // a quarter turn round, only a plank was seen.) It stands far below the scene the screen opened over, in lamps of its own,
    // and is drawn into a picture with nothing round it, which NameHud's name-pawn shows.
    [DisallowMultipleComponent]
    public sealed class NameStage : MonoBehaviour
    {
        const uint OwnLayer = 1u << 7;          // a rendering layer nothing else has: only its own lamps
        const float Below = -900f, Lens = 20f;
        const float Tall = 1.95f, MenuPawnTall = 1.75f;
        const float ShownFrom = -.36f, ShownTall = 2.75f;   // metres the picture shows, from under the stand up
        const float TurnSeconds = 24f, Hello = 2.4f, HopEvery = .32f;

        Camera view;
        RenderTexture picture;
        LastSceneFigure pawn;
        float yaw, held, born, hoppedAt = -10f, cheeredAt = -10f;
        readonly List<Material> own = new List<Material>();

        public static NameStage Open(Transform parent)
        {
            var stage = new GameObject("Name Stage").AddComponent<NameStage>();
            stage.transform.SetParent(parent, false);
            stage.transform.position = new Vector3(0f, Below, 0f);
            stage.Build();
            return stage;
        }

        void Build()
        {
            var middle = LastSceneArt.Group(transform, "Lamps", new Vector3(0f, Tall * .55f, 0f)).transform;
            LobbyStage.FrontSpot(middle, "Key", new Vector3(-3.4f, 3.2f, -4.4f), 0xEAF5FF, .84f, 62f, OwnLayer, false);
            LobbyStage.FrontSpot(middle, "Front", new Vector3(1.2f, .4f, -6f), 0xEAF5FF, .26f, 60f, OwnLayer, false);
            LobbyStage.FrontSpot(middle, "Fill", new Vector3(4.6f, .8f, -3.4f), 0xC8D6FF, .24f, 70f, OwnLayer, false);
            LobbyStage.FrontSpot(middle, "Edge", new Vector3(3.6f, 2.8f, 4.2f), 0xFFCE90, .7f, 70f, OwnLayer, false);
            LobbyStage.FrontSpot(middle, "Edge left", new Vector3(-4.4f, 2.2f, 3.6f), 0xFFEAC8, .4f, 70f, OwnLayer, false);

            Look(LobbyStage.StandDisc(transform, "Stand"));
            pawn = MenuArt.Figure(transform, PieceKind.Pawn, 0, Vector3.zero, Vector3.back, Tall / MenuPawnTall);
            Look(pawn.Root);
            GameCharacters.Round(pawn.Root);   // it is as tall as the screen allows

            view = new GameObject("Name Eye").AddComponent<Camera>();
            view.transform.SetParent(transform, false);
            float half = ShownTall * .5f, away = half / Mathf.Tan(Lens * .5f * Mathf.Deg2Rad);
            var at = new Vector3(0f, ShownFrom + half, 0f);
            view.transform.localPosition = at + Quaternion.Euler(6f, 0f, 0f) * Vector3.back * away;
            view.transform.LookAt(transform.TransformPoint(at));
            view.fieldOfView = Lens;
            view.nearClipPlane = .5f;
            view.farClipPlane = 30f;
            view.clearFlags = CameraClearFlags.SolidColor;
            view.backgroundColor = new Color(.30f, .20f, .11f, 0f);   // the wood behind it: its soft edges melt into that
            view.allowHDR = false;
            view.enabled = false;   // until it has a picture (Fit)
#if CF_URP
            var data = view.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = false;
            data.renderShadows = false;
            data.requiresDepthOption = CameraOverrideOption.Off;
            data.requiresColorOption = CameraOverrideOption.Off;
#endif
            born = Time.unscaledTime;
        }

        // Lit by its own lamps alone, the same over the title's scene and the lobby's.
        void Look(GameObject body)
        {
            var mine = new Dictionary<Material, Material>();
            foreach (var r in body.GetComponentsInChildren<Renderer>(true))
            {
                r.renderingLayerMask = OwnLayer;
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null || !mats[i].HasProperty("_OwnLights")) continue;
                    if (!mine.TryGetValue(mats[i], out var lit))
                    {
                        mine[mats[i]] = lit = new Material(mats[i]) { name = mats[i].name + " (name)" };
                        lit.SetFloat("_OwnLights", 1f);
                        lit.SetFloat("_SkyShare", 0f);
                        own.Add(lit);
                    }
                    mats[i] = lit;
                }
                r.sharedMaterials = mats;
            }
        }

        /// <summary>The picture, so many dots wide and high; the same one until the size changes.</summary>
        public RenderTexture Fit(int wide, int high)
        {
            if (picture != null && picture.width == wide && picture.height == high) return picture;
            view.targetTexture = null;
            if (picture != null) { picture.Release(); Destroy(picture); }
            picture = new RenderTexture(wide, high, 16, RenderTextureFormat.ARGB32) { name = "Name pawn", antiAliasing = 4, wrapMode = TextureWrapMode.Clamp };
            view.targetTexture = picture;
            view.enabled = true;
            return picture;
        }

        /// <summary>How high something so many metres over the floor is in the picture, 0 at its foot, 1 at its top.</summary>
        public float HeightAt(float metres) => view.WorldToViewportPoint(transform.TransformPoint(new Vector3(0f, metres, 0f))).y;
        public const float Head = Tall;

        /// <summary>A letter came or went.</summary>
        public void Hop()
        {
            if (Time.unscaledTime - hoppedAt >= HopEvery) hoppedAt = Time.unscaledTime;
        }

        /// <summary>The name is chosen.</summary>
        public void Cheer() => cheeredAt = Time.unscaledTime;

        public void Turn(float degrees)
        {
            yaw += degrees * Mathf.Deg2Rad;
            held = Time.unscaledTime + 1.2f;
        }

        void Update()
        {
            if (pawn == null) return;
            float t = Time.unscaledTime, age = t - born, breath = Mathf.Sin(t * 1.9f);
            bool still = GameSettings.ReduceShake;
            if (age > Hello && t >= held && cheeredAt < 0f) yaw += Mathf.PI * 2f / TurnSeconds * Time.unscaledDeltaTime;
            var p = new FigurePose { Yaw = yaw, Squash = -.011f * breath, Tip = .012f * Mathf.Sin(t * .61f) };
            float left = -.48f + .05f * breath, right = left;
            if (!still)
            {
                // it waves as the screen opens
                float hello = Mathf.SmoothStep(0f, 1f, (age - .5f) / .22f) * Mathf.SmoothStep(0f, 1f, (Hello - age) / .32f);
                right = Mathf.Lerp(right, 1.72f + .42f * Mathf.Sin(age * 12.5f), hello);
                LobbyStage.Spring(ref p, t - hoppedAt, 0f, .3f, .1f);
                if (cheeredAt > 0f)
                {
                    float joy = t - cheeredAt, up = Mathf.SmoothStep(0f, 1f, joy / .12f);
                    // round to the front, both arms up
                    yaw = Mathf.LerpAngle(yaw * Mathf.Rad2Deg, 0f, 1f - Mathf.Exp(-Time.unscaledDeltaTime * 12f)) * Mathf.Deg2Rad;
                    for (int k = 0; k < 3; k++) LobbyStage.Spring(ref p, joy, k * .4f, .38f, .26f);
                    left = Mathf.Lerp(left, 1.6f + .5f * Mathf.Clamp01(p.Jump * 5f), up);
                    right = left;
                }
            }
            p.ArmLeft = left;
            p.ArmRight = right;
            pawn.Pose(p);
        }

        void OnDestroy()
        {
            if (view != null) view.targetTexture = null;
            if (picture != null) { picture.Release(); Destroy(picture); }
            foreach (var m in own) if (m != null) Destroy(m);
        }
    }
}
