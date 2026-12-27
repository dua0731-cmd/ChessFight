using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using ChessFight.Game;
using UnityEngine;
using UnityEngine.Rendering;
using B = ChessFight.PawnRush.RoyalJewelWorkshopBuilder;

namespace ChessFight.PawnRush.Editor
{
    // R1123 12-25: the hall's own light, a part of the Fx check, only with -jwLight. With -jwLightOff the hall is drawn as it
    // was before (course 2's plain interior) and its numbers written to light.txt; a run with the light on reads such a file
    // (-jwLightWas) and may be darker in no view ("너무 어두워졌어") nor burn more of it white ("눈뽕").
    public static partial class RoyalJewelWorkshopFxCheck
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void LightOff() { if (Has("-jwLightOff")) RoyalJewelWorkshopLighting.Enabled = false; }

        static readonly (string name, Vector3 eye, Vector3 target, float fov)[] LightViews =
        {
            ("1_entry", V(0f, 4.6f, -3f), V(-3f, 5f, 40f), 66f),
            ("2_from_south", V(-26f, 26f, 4f), V(10f, 5f, 80f), 72f),
            ("3_from_north", V(-24f, 31f, 131f), V(12f, 4f, 45f), 72f),
            ("4_west_wall", V(26f, 14f, 62f), V(-32f, 9f, 52f), 68f),
            ("5_bins", V(-16f, 5.5f, 5f), V(-26f, 1f, 24f), 66f),
            ("6_saws", V(22f, 9.5f, 41f), V(28f, 4.8f, 58f), 66f),
            ("7_grindstones", V(28f, 12.5f, 74.5f), V(25f, 8.6f, 92f), 66f),
            ("8_polishing", V(12f, 22f, 104f), V(26f, 14f, 117f), 62f),
            ("9_crown", V(17f, 23.5f, 126f), V(-2f, 21f, 130f), 62f),
            ("10_water", V(-8f, 6f, 40f), V(-18f, -1.5f, 66f), 66f),
            ("12_under_the_glass", V(-14f, 2.2f, 31f), V(-32f, 9f, 40f), 62f),
            ("13_patches", V(-4f, 13f, 62f), V(17f, 4f, 62f), 60f),
            ("11_ceiling", V(-3f, 4f, 45f), V(0f, 38f, 90f), 80f),
        };

        static float BigMean(Texture2D picture, out float white)
        {
            double sum = 0; int burnt = 0;
            var dots = picture.GetPixels32();
            foreach (var d in dots)
            {
                sum += .2126 * d.r + .7152 * d.g + .0722 * d.b;
                if (d.r >= 250 && d.g >= 250 && d.b >= 250) burnt++;
            }
            white = (float)burnt / dots.Length;
            return (float)(sum / dots.Length);
        }

        static float ShotMean(string name, out float white)
        {
            Shot(name);
            var picture = new Texture2D(2, 2);
            picture.LoadImage(File.ReadAllBytes(Path.Combine(Folder, name + ".jpg")));
            float mean = BigMean(picture, out white);
            UnityEngine.Object.DestroyImmediate(picture);
            return mean;
        }

        static float Shade()
        {
            var got = new Color[2];
            RenderSettings.ambientProbe.Evaluate(new[] { Vector3.forward, Vector3.back }, got);
            return (got[0].grayscale + got[1].grayscale) * .5f;
        }

        static string Arg(string name)
        {
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, name);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }

        // The light eases by the frames' own time, a frame here takes what it takes: until it is there, at most 1500 frames.
        static IEnumerator Settle(RoyalJewelWorkshopLighting mood, float weight)
        {
            for (int i = 0; i < 1500 && (mood == null ? i < 120 : mood.Weight != weight); i++) yield return null;
            for (int i = 0; i < 3; i++) yield return null;
        }

        static IEnumerator HallLight()
        {
            bool off = Has("-jwLightOff");
            IEnumerator w;
            var mood = placed.GetComponentInChildren<RoyalJewelWorkshopLighting>();
            Put(V(0f, .1f, 6f));
            Aim(LightViews[0].eye, LightViews[0].target, 66f);
            for (int i = 0; i < 400 && !off && (mood == null || !mood.Built); i++) { mood = placed.GetComponentInChildren<RoyalJewelWorkshopLighting>(); yield return null; }
            var sun = RenderSettings.sun;
            Log("      sun " + (sun != null ? sun.name + " " + F(sun.intensity) + ", its way in the hall " + frame.InverseTransformDirection(sun.transform.forward).ToString("F2") : "none") + ", shadows " + F(QualitySettings.shadowDistance) + " m");
            if (!off)
            {
                Check("light made", mood != null && mood.Built, mood == null ? "none" : "built");
                if (mood == null || !mood.Built) yield break;
            }
            // (the camera's own place decides)
            Aim(V(-10f, 6f, 40f), V(0f, 5f, 70f));
            w = Settle(mood, 1f); while (w.MoveNext()) yield return null;
            var was = new Dictionary<string, (float mean, float white)>();
            string file = Arg("-jwLightWas");
            if (!off && file != null)
                foreach (var line in File.ReadAllLines(file).Select(l => l.Split(' ')).Where(l => l.Length == 3))
                    was[line[0]] = (float.Parse(line[1], CultureInfo.InvariantCulture), float.Parse(line[2], CultureInfo.InvariantCulture));
            var lines = new List<string>();
            float least = 9f, most = 0f, whiter = 0f; string table = "";
            foreach (var v in LightViews)
            {
                Aim(v.eye, v.target, v.fov);
                for (int i = 0; i < 6; i++) yield return null;
                float mean = ShotMean("light_" + v.name, out float white);
                lines.Add(v.name + " " + mean.ToString("0.00", CultureInfo.InvariantCulture) + " " + white.ToString("0.00000", CultureInfo.InvariantCulture));
                if (was.TryGetValue(v.name, out var b))
                {
                    least = Mathf.Min(least, mean / b.mean); most = Mathf.Max(most, mean / b.mean); whiter = Mathf.Max(whiter, white - b.white);
                    table += "\n        " + v.name + ": brightness " + F(b.mean) + " -> " + F(mean) + ", burnt white " + F(b.white * 100f) + " -> " + F(white * 100f) + " %";
                }
                else table += "\n        " + v.name + ": brightness " + F(mean) + ", burnt white " + F(white * 100f) + " %";
            }
            File.WriteAllLines(Path.Combine(Folder, "light.numbers"), lines);
            if (was.Count > 0)
            {
                Check("light not darker", least >= .98f, "brightness x " + F(least) + " to x " + F(most) + table);
                Check("light burns nothing", whiter < .02f, "at most " + F(whiter * 100f) + " % more of a picture white");
            }
            else Log("      views" + table);
            foreach (int k in new[] { 1, 0, 3 })
            {
                Aim(LightViews[k].eye, LightViews[k].target, LightViews[k].fov);
                for (int i = 0; i < 4; i++) yield return null;
                float with = 1e9f, less = 1e9f;
                for (int round = 0; round < (off ? 2 : 4); round++)
                {
                    with = Mathf.Min(with, DrawMs());
                    if (off) continue;
                    RoyalJewelWorkshopLighting.Hold = 0f;
                    for (int i = 0; i < 3; i++) yield return null;
                    less = Mathf.Min(less, DrawMs());
                    RoyalJewelWorkshopLighting.Hold = 1f;
                    for (int i = 0; i < 3; i++) yield return null;
                }
                RoyalJewelWorkshopLighting.Hold = -1f;
                Log("      " + LightViews[k].name + ": " + F(with) + " ms a picture (1920x1080)" + (off ? "" : ", " + F(less) + " without the hall's light"));
            }
            if (off) yield break;

            var looks = Arg("-jwLooks");
            if (looks != null && File.Exists(looks))
                foreach (var line in File.ReadAllLines(looks))
                {
                    var words = line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                    if (words.Length < 2) continue;
                    var kept = JsonUtility.ToJson(mood);
                    foreach (var word in words.Skip(1))
                    {
                        var field = typeof(RoyalJewelWorkshopLighting).GetField(word.Split('=')[0]);
                        var n = word.Split('=')[1].Split(',').Select(x => float.Parse(x, CultureInfo.InvariantCulture)).ToArray();
                        field.SetValue(mood, n.Length == 1 ? n[0] : n.Length == 3 ? new Color(n[0], n[1], n[2]) : (object)new Vector4(n[0], n[1], n[2], n[3]));
                    }
                    mood.Refresh();
                    string means = "";
                    foreach (int i in new[] { 0, 1, 3, 7 })
                    {
                        Aim(LightViews[i].eye, LightViews[i].target, LightViews[i].fov);
                        for (int k = 0; k < 6; k++) yield return null;
                        float mean = ShotMean("look_" + words[0] + "_" + LightViews[i].name, out float white);
                        means += " " + LightViews[i].name + " " + F(mean) + " (" + F(white * 100f) + " %)";
                    }
                    Log("      look " + words[0] + ":" + means);
                    JsonUtility.FromJsonOverwrite(kept, mood);
                    mood.Refresh();
                }

            // left: the scene's own sun and sky exactly; back: the hall's again
            Aim(V(-10f, 6f, 40f), V(0f, 5f, 70f));
            w = Settle(mood, 1f); while (w.MoveNext()) yield return null;
            float inside = mood.Weight, shade = Shade();
            var there = RenderSettings.sun;
            bool hung = mood.OnTheSun;
            Aim(V(0f, 6f, -60f), V(0f, 5f, 0f));
            w = Settle(mood, 0f); while (w.MoveNext()) yield return null;
            float far = mood.Weight, open = Shade();
            bool let = there != null && there.cookie == null && Shader.GetGlobalFloat("_JWSunOn") == 0f && mood.Mask == null;
            Aim(V(0f, 6f, -4.5f), V(0f, 5f, 30f));
            for (int i = 0; i < 400; i++) yield return null;
            float half = mood.Weight;
            Shot("light_way_in");
            Aim(V(-10f, 6f, 40f), V(0f, 5f, 70f));
            w = Settle(mood, 1f); while (w.MoveNext()) yield return null;
            Check("light by the camera's place", inside > .99f && far < .001f && half > .1f && half < .95f && hung && let && mood.OnTheSun,
                  "weight " + F(inside) + " inside, " + F(half) + " at the door, " + F(far) + " outside; the picture on the sun " + hung + " inside, let go outside " + let + ", back " + mood.OnTheSun);
            Check("the sky's light lasts", shade > .02f && open > .02f && Mathf.Abs(Shade() - shade) < .05f * shade, "on a level face " + F(shade) + " inside, " + F(open) + " outside, " + F(Shade()) + " back");
        }
    }
}
