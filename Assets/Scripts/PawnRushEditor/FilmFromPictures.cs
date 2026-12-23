using System;
using System.Globalization;
using System.IO;
using UnityEditor;
using UnityEditor.Media;
using UnityEngine;

namespace ChessFight.PawnRush.Editor
{
    /// <summary>
    /// R1152: the pictures of a folder (every .jpg and .png by name, all of one size - what -botFilm and -ragdollGripCue
    /// write) made into one H.264 .mp4 with Unity's own encoder, on a PC without ffmpeg:
    ///
    ///   Unity -batchmode -projectPath &lt;project&gt; -executeMethod ChessFight.PawnRush.Editor.FilmFromPictures.RunBatch
    ///         -filmFolder &lt;folder&gt; [-filmOut &lt;file.mp4&gt;] [-filmFps 30] -logFile &lt;file&gt;
    /// </summary>
    public static class FilmFromPictures
    {
        static string Arg(string name)
        {
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, name);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }

        public static void RunBatch()
        {
            int code = 1;
            try
            {
                string folder = Arg("-filmFolder");
                string to = Arg("-filmOut") ?? folder.TrimEnd('/', '\\') + ".mp4";
                int fps = int.TryParse(Arg("-filmFps"), NumberStyles.Integer, CultureInfo.InvariantCulture, out int f) && f > 0 ? f : 30;
                Debug.Log("[Film] " + Make(folder, to, fps) + " pictures in " + to);
                code = 0;
            }
            catch (Exception e) { Debug.LogException(e); }
            EditorApplication.Exit(code);
        }

        public static int Make(string folder, string to, int fps)
        {
            var files = Array.FindAll(Directory.GetFiles(folder), f => f.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".png", StringComparison.OrdinalIgnoreCase));
            if (files.Length == 0) throw new FileNotFoundException("no pictures in " + folder);
            Array.Sort(files, StringComparer.Ordinal);
            var read = new Texture2D(2, 2);
            Texture2D frame = null;
            MediaEncoder encoder = null;
            try
            {
                foreach (string file in files)
                {
                    if (!read.LoadImage(File.ReadAllBytes(file))) throw new InvalidDataException(file);
                    if (encoder == null)
                    {
                        frame = new Texture2D(read.width, read.height, TextureFormat.RGBA32, false);
                        encoder = new MediaEncoder(to, new VideoTrackAttributes
                        {
                            frameRate = new MediaRational(fps), width = (uint)read.width, height = (uint)read.height, includeAlpha = false,
                            bitRateMode = VideoBitrateMode.Medium,
                        });
                    }
                    frame.SetPixels32(read.GetPixels32());
                    frame.Apply(false);
                    encoder.AddFrame(frame);
                }
            }
            finally
            {
                encoder?.Dispose();
                UnityEngine.Object.DestroyImmediate(read);
                if (frame != null) UnityEngine.Object.DestroyImmediate(frame);
            }
            return files.Length;
        }
    }
}
