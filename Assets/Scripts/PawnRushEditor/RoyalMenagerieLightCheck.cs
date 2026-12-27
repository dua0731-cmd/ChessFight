using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using ChessFight.Game;
using UnityEngine;
using T = ChessFight.PawnRush.RoyalMenagerieTimes;
using Object = UnityEngine.Object;

namespace ChessFight.PawnRush.Editor
{
    // R1121 12-27: the zoo's own light, a part of the effects check, only with -rfLight (Tools/Run-RoyalMenagerieFx.ps1 -Light):
    // every view drawn without it (weight 0: the scene's light exactly) and with it. It may be darker in no view ("너무
    // 어두워졌어") nor burn more of it white ("눈뽕"). -rfLooks <file>: other numbers tried, a line each: a name, then field=value.
    public static partial class RoyalMenagerieFxCheck
    {
        static (string name, Vector3 eye, Vector3 target, float fov)[] LightViews => new[]
        {
            ("01_overview", new Vector3(0f, 44f, -40f), new Vector3(0f, 0f, 56f), 60f),
            ("02_entry", new Vector3(0f, 2.8f, -2f), new Vector3(-6f, 4f, 40f), 66f),
            ("03_tigers", T.P(226f, 32f, 3f), T.P(268f, 39f, 3f), 64f),
            ("04_elephants", new Vector3(-19f, 3.4f, 45f), new Vector3(8f, 1.2f, 62f), 62f),
            ("05_kangaroos", T.P(82f, 45f, T.L1 + 3f), T.P(56f, 45f, T.L1 + 1.5f), 62f),
            ("06_beach", T.P(28.6f, 45f, T.L2 + 2.3f), T.P(21f, 45.3f, T.L2 + .2f), 60f),
            ("07_pond", T.P(17f, 40f, T.L2 + 4.5f), T.P(-8f, 45f, T.L2), 64f),
            ("08_orangutans", T.P(-3f, 44f, T.L2 + 3f), T.P(-20f, 46f, T.L2 + 3f), 62f),
            ("09_back_over_it", new Vector3(-20f, 19f, 88f), new Vector3(6f, 0f, 40f), 72f),
            ("10_dome", new Vector3(0f, 2f, 48f), new Vector3(8f, 26f, 78f), 72f),
        };

        static float Seen(string name, out float white)
        {
            Shot(name);
            Shot(name);      // twice: the Editor leaves a shader out of the first picture it is drawn in
            var picture = new Texture2D(2, 2);
            picture.LoadImage(File.ReadAllBytes(Path.Combine(Folder, name + ".jpg")));
            double sum = 0; int burnt = 0;
            var dots = picture.GetPixels32();
            foreach (var d in dots)
            {
                sum += .2126 * d.r + .7152 * d.g + .0722 * d.b;
                if (d.r >= 250 && d.g >= 250 && d.b >= 250) burnt++;
            }
            Object.DestroyImmediate(picture);
            white = (float)burnt / dots.Length;
            return (float)(sum / dots.Length);
        }

        static string After(string name)
        {
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, name);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }

        static float Shade()
        {
            var got = new Color[2];
            RenderSettings.ambientProbe.Evaluate(new[] { Vector3.forward, Vector3.back }, got);
            return (got[0].grayscale + got[1].grayscale) * .5f;
        }

        static IEnumerator ZooLight()
        {
            RoyalMenagerieLighting mood = null;
            for (int i = 0; i < 600 && (mood == null || !mood.Built); i++) { mood = placed.GetComponentInChildren<RoyalMenagerieLighting>(); yield return null; }
            Check("light made", mood != null && mood.Built && mood.Bars > 0, mood == null ? "none" : "built, the cage in " + mood.Bars + " pieces");
            if (mood == null || !mood.Built) yield break;
            IEnumerator Still(int frames) { for (int i = 0; i < frames; i++) yield return null; }
            IEnumerator w;
            var sun = RenderSettings.sun;
            Log("      sun " + (sun != null ? F(sun.intensity) + ", its way in the zoo " + frame.InverseTransformDirection(sun.transform.forward).ToString("F2") : "none") + ", shadows " + F(QualitySettings.shadowDistance) + " m");
            var pick = After("-rfViews");
            var views = LightViews.Where(v => pick == null || pick.Split(',').Contains(v.name.Substring(0, 2))).ToArray();
            Check("light views chosen", views.Length > 0, views.Length + (pick == null ? "" : " of -rfViews " + pick));
            if (views.Length == 0) yield break;
            float least = 9f, most_ = 0f, whiter = -1f; string table = "";
            foreach (var v in views)
            {
                Aim(v.eye, v.target, v.fov);
                RoyalMenagerieLighting.Hold = 0f;
                w = Still(4); while (w.MoveNext()) yield return null;
                float before = Seen("light_" + v.name + "_before", out float white0);
                RoyalMenagerieLighting.Hold = 1f;
                w = Still(4); while (w.MoveNext()) yield return null;
                float after = Seen("light_" + v.name + "_now", out float white1);
                least = Mathf.Min(least, after / before); most_ = Mathf.Max(most_, after / before); whiter = Mathf.Max(whiter, white1 - white0);
                table += "\n        " + v.name + ": brightness " + F(before) + " -> " + F(after) + ", burnt white " + F(white0 * 100f) + " -> " + F(white1 * 100f) + " %";
            }
            Check("light not darker", least >= .98f, "brightness x " + F(least) + " to x " + F(most_) + table);
            Check("light burns nothing", whiter < .02f, "at most " + F(whiter * 100f) + " % more of a picture white");

            var looks = After("-rfLooks");
            if (looks != null && File.Exists(looks))
                foreach (var line in File.ReadAllLines(looks))
                {
                    var words = line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                    if (words.Length < 2) continue;
                    var kept = JsonUtility.ToJson(mood);
                    foreach (var word in words.Skip(1))
                    {
                        var field = typeof(RoyalMenagerieLighting).GetField(word.Split('=')[0]);
                        var n = word.Split('=')[1].Split(',').Select(x => float.Parse(x, CultureInfo.InvariantCulture)).ToArray();
                        field.SetValue(mood, n.Length == 1 ? n[0] : n.Length == 3 ? new Color(n[0], n[1], n[2]) : (object)new Vector4(n[0], n[1], n[2], n[3]));
                    }
                    mood.Refresh();
                    string means = "";
                    foreach (var v in views.Where(v => v.name.StartsWith("01") || v.name.StartsWith("04") || v.name.StartsWith("08")))
                    {
                        Aim(v.eye, v.target, v.fov);
                        w = Still(4); while (w.MoveNext()) yield return null;
                        means += " " + v.name + " " + F(Seen("look_" + words[0] + "_" + v.name, out float white)) + " (" + F(white * 100f) + " %)";
                    }
                    Log("      look " + words[0] + ":" + means);
                    JsonUtility.FromJsonOverwrite(kept, mood);
                    mood.Refresh();
                }
            if (Has("-rfLooksOnly")) yield break;

            // what it costs: the best of three turns each
            foreach (var v in views.Where(v => v.name.StartsWith("04") || v.name.StartsWith("09")))
            {
                Aim(v.eye, v.target, v.fov);
                float with = 1e9f, less = 1e9f;
                for (int turn = 0; turn < 3; turn++)
                {
                    RoyalMenagerieLighting.Hold = 1f; w = Still(3); while (w.MoveNext()) yield return null; with = Mathf.Min(with, FrameTime());
                    RoyalMenagerieLighting.Hold = 0f; w = Still(3); while (w.MoveNext()) yield return null; less = Mathf.Min(less, FrameTime());
                }
                Log("      " + v.name + " drawn at 1600 x 900: " + F(with) + " ms, without the zoo's light " + F(less) + " ms");
            }

            // the camera's own place decides: in, at the gate, away (the scene's own sun and sky exactly), back in
            cam.tag = "MainCamera";
            cam.enabled = true;
            RoyalMenagerieLighting.Hold = -1f;
            IEnumerator Settle(float to) { for (int i = 0; i < 1200 && mood.Weight != to; i++) yield return null; for (int i = 0; i < 3; i++) yield return null; }
            Aim(new Vector3(0f, 4f, 30f), new Vector3(0f, 3f, 60f), 60f);
            w = Settle(1f); while (w.MoveNext()) yield return null;
            float inside = mood.Weight, shade = Shade();
            bool hung = mood.OnTheSun, stillBars = mood.GetComponentsInChildren<Renderer>(true).Any(r => r.name.StartsWith("RM_Z6_Cage") && r.shadowCastingMode != UnityEngine.Rendering.ShadowCastingMode.Off);
            Aim(new Vector3(0f, 4f, -70f), new Vector3(0f, 3f, 0f), 60f);
            w = Settle(0f); while (w.MoveNext()) yield return null;
            float far = mood.Weight, open = Shade();
            bool let = !mood.OnTheSun && (RenderSettings.sun == null || RenderSettings.sun.cookie == null);
            Aim(new Vector3(0f, 4f, -12f), new Vector3(0f, 3f, 30f), 60f);
            // (until it has stood still for ten frames)
            float was = -1f;
            for (int i = 0, same = 0; i < 1200 && same < 10; i++) { yield return null; same = mood.Weight == was && was < 1f && was > 0f ? same + 1 : 0; was = mood.Weight; }
            float half = mood.Weight;
            Seen("light_way_in", out _);
            Aim(new Vector3(0f, 4f, 30f), new Vector3(0f, 3f, 60f), 60f);
            w = Settle(1f); while (w.MoveNext()) yield return null;
            Check("light by the camera's place", inside > .99f && far < .001f && half > .1f && half < .95f && hung && !stillBars && let && mood.OnTheSun,
                  "weight " + F(inside) + " inside, " + F(half) + " in the corridor, " + F(far) + " outside; the cage's picture on the sun " + hung + " inside, let go outside " + let + ", back " + mood.OnTheSun);
            Check("the sky's light lasts", shade > .02f && open > .02f && Mathf.Abs(Shade() - shade) < .05f * shade, "on an upright face " + F(shade) + " inside, " + F(open) + " outside, " + F(Shade()) + " back");
            // the place taken away: the sun is let go
            var light = RenderSettings.sun;
            Object.Destroy(mood);
            yield return null; yield return null;
            Check("let go when it leaves", light == null || light.cookie == null, "the sun's picture " + (light != null && light.cookie != null ? light.cookie.name : "none"));
        }
    }
}
