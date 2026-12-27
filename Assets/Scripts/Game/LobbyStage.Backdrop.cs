using UnityEngine;
#if CF_URP
using UnityEngine.Rendering.Universal;
#endif

namespace ChessFight.Game
{
    // R1135: behind the pages (기물 도감, 도전과제, 전적, 꾸미기) the hall goes out of focus: one small still of it without the party,
    // blurred, on a sheet before the camera (Resources/Lobby/PageHall.shader), and the hall itself is not drawn while a page is up
    // - only what stands on the stand. In JY's screens the pages lie over a soft warm hall too. The still is taken again when
    // the window's shape or the quality changes. R1185: the blurred hall gives way to the leaning walnut planks of every menu
    // (Resources/Backdrops), bright ones under the shop (the user 2026-12-28: "화면 자체도 다른 것들보다 밝은 느낌이면 좋겠고").
    public sealed partial class LobbyStage
    {
        const int SoftWide = 640, SoftSteps = 4;
        const float SoftIn = .3f, SoftOut = .16f;

        RenderTexture softSharp, softBlurred;
        Material softSheet, softBlur;
        GameObject softQuad;
        float softness, softAspect, softNear, softShop;
        bool softWanted, softUp;
        int hallMask, softQuality;
        CameraClearFlags hallClear;
        Color hallBack;

        /// <summary>The hall is a blurred still: a page is up.</summary>
        public bool HallSoft => softUp;

        /// <summary>The page is the shop: on the bright planks.</summary>
        public bool Shop { get; set; }

        // The name screen lies over all of the lobby (or a skill of 기물 도감 is seen by its own camera): nothing of the hall is drawn meanwhile. Whatever else changes what the
        // camera draws takes this off first (Uncover); the next frame puts it back.
        bool covered;
        int coverMask;

        void TickCover()
        {
            bool on = NameScreen.Covers || theatre != null;   // R1135 ⑤: or the codex's own camera shows it (LobbyStage.Theatre.cs)
            if (on == covered) return;
            if (!on) { Uncover(); return; }
            coverMask = view.cullingMask;
            view.cullingMask = 0;
            covered = true;
        }

        void Uncover()
        {
            if (!covered) return;
            view.cullingMask = coverMask;
            covered = false;
        }

        void SoftHall(bool on)
        {
            on &= !walking;
            if (!hall || view == null || on == softWanted) return;
            Uncover();
            softWanted = on;
            if (!on || softUp) return;
            if (!TakeSoft()) return;
            softUp = true;
            hallMask = view.cullingMask;
            hallClear = view.clearFlags;
            hallBack = view.backgroundColor;
            view.cullingMask = 1 << MirrorLayer;
            view.clearFlags = CameraClearFlags.SolidColor;
            view.backgroundColor = Color.black;
            softQuad.SetActive(true);
            softness = GameSettings.ReduceShake ? 1f : 0f;
            softSheet.SetFloat("_Focus", softness);
            softSheet.SetFloat("_Shop", softShop = Shop ? 1f : 0f);
        }

        void TickSoft(float dt)
        {
            if (!softUp) return;
            if (walking) { softWanted = false; EndSoft(); return; }   // off to the gate from a page
            if (softWanted && (Mathf.Abs(softAspect - view.aspect) > .01f || softQuality != Finery))
            {
                Uncover();
                view.cullingMask = hallMask;
                view.clearFlags = hallClear;
                TakeSoft();
                view.cullingMask = 1 << MirrorLayer;
                view.clearFlags = CameraClearFlags.SolidColor;
            }
            softness = GameSettings.ReduceShake ? (softWanted ? 1f : 0f) : Mathf.MoveTowards(softness, softWanted ? 1f : 0f, dt / (softWanted ? SoftIn : SoftOut));
            softSheet.SetFloat("_Focus", Smooth(softness));
            softNear = GameSettings.ReduceShake ? (lookNear && GoodUp ? 1f : 0f) : Mathf.MoveTowards(softNear, lookNear && GoodUp ? 1f : 0f, dt / SlideTime);
            softSheet.SetFloat("_Near", Smooth(softNear));
            if (softWanted) softShop = GameSettings.ReduceShake ? (Shop ? 1f : 0f) : Mathf.MoveTowards(softShop, Shop ? 1f : 0f, dt / SoftIn);   // going out it stays what it is
            softSheet.SetFloat("_Shop", Smooth(softShop));
            if (softWanted || softness > 0f) return;
            EndSoft();
        }

        void EndSoft()
        {
            if (!softUp) return;
            Uncover();
            softUp = false;
            view.cullingMask = hallMask;
            view.clearFlags = hallClear;
            view.backgroundColor = hallBack;
            softQuad.SetActive(false);
        }

        // One look at the empty hall from where the camera stands, as light (no post effects: the page's own picture gets them).
        bool TakeSoft()
        {
            if (softSheet == null)
            {
                Shader sheet = Resources.Load<Shader>("Lobby/PageHall"), blur = Resources.Load<Shader>("Menu/SoftBlur");
                if (sheet == null || blur == null) return false;
                softSheet = new Material(sheet) { name = "Page hall" };
                Texture2D wood = Resources.Load<Texture2D>("Backdrops/Walnut"), bright = Resources.Load<Texture2D>("Backdrops/WalnutBright");
                if (wood != null)
                {
                    softSheet.SetTexture("_Wood", wood);
                    softSheet.SetTexture("_WoodBright", bright != null ? bright : wood);
                    softSheet.SetFloat("_Planks", 1f);
                }
                softBlur = new Material(blur) { name = "Page hall blur" };
                softQuad = LastSceneArt.Part(view.transform, "Page Hall", LastSceneArt.Panel(1f, 1f), softSheet, new Vector3(0f, 0f, 40f), null, null, false);
                softQuad.layer = MirrorLayer;
                softQuad.SetActive(false);
            }
            softAspect = view.aspect;
            softQuality = Finery;
            float tall = 2f * 40f * Mathf.Tan(view.fieldOfView * .5f * Mathf.Deg2Rad) * 1.1f;
            softQuad.transform.localScale = new Vector3(tall * softAspect, tall, 1f);

            int w = SoftWide, h = Mathf.Clamp(Mathf.RoundToInt(w / Mathf.Max(.5f, softAspect)) / 16 * 16, 160, 640);
            Fit(ref softSharp, w, h, 24, "Page hall");
            Fit(ref softBlurred, w / 2, h / 2, 0, "Page hall, blurred");
            var target = view.targetTexture;
            var active = RenderTexture.active;
            var here = view.transform.position;
            // Without the party and what stands on the stand (all of it PartyLook's layer), their shades on the floor and in the board.
            int mask = view.cullingMask;
            view.cullingMask = mask & ~(1 << MirrorLayer);
            foreach (var shade in shades) if (shade != null) shade.gameObject.SetActive(false);   // TickShade shows them again
            bool mirrored = mirrorSheet != null && mirrorSheet.activeSelf;
            if (mirrored) mirrorSheet.SetActive(false);
#if CF_URP
            var data = view.GetUniversalAdditionalCameraData();
            bool post = data.renderPostProcessing;
            data.renderPostProcessing = false;
#endif
            try
            {
                view.targetTexture = softSharp;
                view.aspect = softAspect;
                view.Render();
            }
            finally
            {
                view.targetTexture = target;
                view.ResetAspect();
#if CF_URP
                data.renderPostProcessing = post;
#endif
                view.cullingMask = mask;
                if (mirrored) mirrorSheet.SetActive(true);
                view.transform.position = here;
            }
            var steps = new RenderTexture[SoftSteps];
            Texture from = softSharp;
            for (int i = 0; i < SoftSteps; i++)
            {
                steps[i] = RenderTexture.GetTemporary(Mathf.Max(8, w >> (i + 1)), Mathf.Max(8, h >> (i + 1)), 0, RenderTextureFormat.ARGBHalf);
                steps[i].filterMode = FilterMode.Bilinear;
                steps[i].wrapMode = TextureWrapMode.Clamp;
                Graphics.Blit(from, steps[i], softBlur, 0);
                from = steps[i];
            }
            for (int i = SoftSteps - 1; i > 0; i--) Graphics.Blit(steps[i], i == 1 ? softBlurred : steps[i - 1], softBlur, 1);
            foreach (var step in steps) RenderTexture.ReleaseTemporary(step);
            RenderTexture.active = active;
            softSheet.SetTexture("_Sharp", softSharp);
            softSheet.SetTexture("_Soft", softBlurred);
            return true;
        }

        static void Fit(ref RenderTexture picture, int w, int h, int depth, string name)
        {
            if (picture != null && picture.width == w && picture.height == h) return;
            if (picture != null) { picture.Release(); Destroy(picture); }
            picture = new RenderTexture(w, h, depth, RenderTextureFormat.ARGBHalf) { name = name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        }

        void DisposeSoft()
        {
            foreach (var picture in new[] { softSharp, softBlurred }) if (picture != null) { picture.Release(); Destroy(picture); }
            if (softSheet != null) Destroy(softSheet);
            if (softBlur != null) Destroy(softBlur);
        }
    }
}
