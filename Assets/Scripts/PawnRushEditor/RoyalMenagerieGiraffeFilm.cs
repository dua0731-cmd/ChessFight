using System;
using System.IO;
using ChessFight.Gameplay;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;
using T = ChessFight.PawnRush.RoyalMenagerieTimes;

namespace ChessFight.PawnRush.Editor
{
    // RoyalMenageriePlayCheck: a film of the first giraffe through one whole cycle (a run with RM_GIR_FILM=1; 12-25, the user:
    // "기린도 애니메이션이 이상하고 … 특히 목 90도로 꺾이는 게 별로임"): 30 pictures a second (the game's time steps by 1/30 s) from
    // the three places it is seen from - standing on its back, coming along the north-east tier, looking up from the beach -
    // and from the side: gir_film_<view>_<n>.jpg, n its place in the cycle in 30ths. The places are off the pen's own bearings,
    // so the giraffe before and after a change is filmed from the same spots. RM_GIR_FILM=back,beach: only those.
    public static partial class RoyalMenageriePlayCheck
    {
        static readonly (string name, Vector3 eye, Vector3 at, float view)[] GirFilmFrom =
        {
            ("back", new Vector3(-.5f, 7.7f, -2.6f), new Vector3(0f, 6.2f, 3.6f), 62f),
            ("tier", new Vector3(3.2f, 8.6f, -6.5f), new Vector3(0f, 6.2f, 2f), 60f),
            ("beach", new Vector3(3.4f, 6.9f, 9.2f), new Vector3(0f, 6.9f, 4.4f), 66f),
            ("side", new Vector3(11.5f, 6.4f, 1.6f), new Vector3(0f, 5.7f, 1.6f), 58f),
            ("west", new Vector3(-10.5f, 6.8f, 2.2f), new Vector3(0f, 5.9f, 2.2f), 62f),
        };
        static int girFilmed = -1;
        static RenderTexture girFilmInto;
        static Texture2D girFilmPicture;

        static void GiraffeFilm()
        {
            string which = Environment.GetEnvironmentVariable("RM_GIR_FILM");
            if (string.IsNullOrEmpty(which) || zoo == null || girFilmed >= 330) return;
            if (steps <= 1) { girFilmed = -1; Time.captureDeltaTime = 1f / 30f; }
            double u = T.Mod(ObstacleClock.Now - T.GirOff[0], T.GirCycle);
            if (girFilmed < 0 && (Time.timeAsDouble - placedAt < 1.0 || u > 1.0 / 30)) return;
            girFilmed++;
            if (girFilmed >= 330)
            {
                Time.captureDeltaTime = 0f;
                Log("      the giraffe's film: 330 pictures from each place (gir_film_*.jpg)");
                return;
            }
            const int width = 800, height = 500;
            if (girFilmInto == null) { girFilmInto = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32); girFilmInto.Create(); }
            if (girFilmPicture == null) girFilmPicture = new Texture2D(width, height, TextureFormat.RGB24, false);
            Vector3 a = T.P(41f, 40f, 0f), across = (T.P(28f, 40f, 0f) - a).normalized;
            Vector3 stand = T.P(41f, 40f, 3.2f) + across * 2.5f;
            var turn = Quaternion.LookRotation(across, Vector3.up);
            var cam = new GameObject("Giraffe film camera").AddComponent<Camera>();
            var before = RenderTexture.active;
            try
            {
                foreach (var (name, eye, at, view) in GirFilmFrom)
                {
                    if (which != "1" && !which.Contains(name)) continue;
                    cam.transform.position = zoo.TransformPoint(stand + turn * eye);
                    cam.transform.rotation = Quaternion.LookRotation(zoo.TransformPoint(stand + turn * at) - cam.transform.position, Vector3.up);
                    cam.fieldOfView = view;
                    cam.aspect = (float)width / height;
                    var request = new RenderPipeline.StandardRequest { destination = girFilmInto };
                    if (GraphicsSettings.currentRenderPipeline != null && RenderPipeline.SupportsRenderRequest(cam, request)) RenderPipeline.SubmitRenderRequest(cam, request);
                    else { cam.targetTexture = girFilmInto; cam.Render(); cam.targetTexture = null; }
                    RenderTexture.active = girFilmInto;
                    girFilmPicture.ReadPixels(new Rect(0f, 0f, width, height), 0, 0);
                    girFilmPicture.Apply();
                    File.WriteAllBytes(Path.Combine(RoyalMenagerieValidation.Folder, "gir_film_" + name + "_" + girFilmed.ToString("0000") + ".jpg"), girFilmPicture.EncodeToJPG(88));
                }
            }
            finally
            {
                RenderTexture.active = before;
                Object.DestroyImmediate(cam.gameObject);
            }
        }
    }
}
