using System.Collections;
using System.Globalization;
using System.IO;
using System.Text;
using ChessFight.Gameplay;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// R1155: being held and mashing out of it, filmed as the held player sees it - the mash cue (GripHudGui) is IMGUI, so
    /// the screen itself is captured and a window is needed (no -batchmode, no -nographics):
    ///
    ///   RagdollLab.exe -screen-fullscreen 0 -screen-width 1280 -screen-height 720 -ragdollGripCue &lt;folder&gt; [-ragdollGripRate 6]
    ///                  [-ragdollGripWay 1]   (R1158: 1 by repulsion, 0 by count; else as the settings say)
    ///
    /// One captor, then two. Each writes &lt;folder&gt;/&lt;name&gt;/f_0000.png... at 30 fps and a line of clicks and seconds in
    /// &lt;folder&gt;/grip_cue.txt.
    /// </summary>
    public partial class LabAutoTest
    {
        static bool GripCueRequested => Arg("-ragdollGripCue") != null;

        RagdollDriver cueDriver;
        GUIStyle cueStyle;

        void OnGUI()
        {
            if (cueDriver == null) return;
            if (cueStyle == null) cueStyle = new GUIStyle(GUI.skin.label);
            GripHudGui.Draw(cueDriver, cueStyle);
        }

        IEnumerator RunGripCue(string folder)
        {
            Directory.CreateDirectory(folder);
            Time.timeScale = 1f;
            Time.fixedDeltaTime = 1f / game.physicsRate;
            Time.captureFramerate = 30;
            var cam = game.labCamera;
            cam.enabled = true;
            LabCamera.GameTimeClock = true;
            float rate = float.TryParse(Arg("-ragdollGripRate"), NumberStyles.Float, CultureInfo.InvariantCulture, out float r) && r > 0f ? r : 6f;
            var p = game.tuning.values;
            float way = p.struggleByForce;
            if (float.TryParse(Arg("-ragdollGripWay"), NumberStyles.Float, CultureInfo.InvariantCulture, out float asked)) p.struggleByForce = asked;
            var lines = new StringBuilder(p.struggleByForce >= .5f ? "by repulsion\n" : "by count\n");
            foreach (int captors in new[] { 1, 2 }) yield return GripCue(folder, captors, rate, lines);
            File.WriteAllText(Path.Combine(folder, "grip_cue.txt"), lines.ToString());
            p.struggleByForce = way;
            Time.captureFramerate = 0;
            LabCamera.GameTimeClock = false;
        }

        IEnumerator GripCue(string root, int captors, float rate, StringBuilder lines)
        {
            yield return Clear();
            string name = "captors_" + captors, folder = Path.Combine(root, name);
            Directory.CreateDirectory(folder);
            var victim = Spawn(new Vector3(6f, 0f, 2f), Vector3.forward, "victim");
            var holders = new RagdollPawn[captors];
            for (int i = 0; i < captors; i++)
            {
                // the first in front, the second behind
                float side = i == 0 ? 1f : -1f;
                holders[i] = Spawn(new Vector3(6f, 0f, 2f + side * 1.05f), i == 0 ? Vector3.back : Vector3.forward, "captor");
            }
            cueDriver = victim.GetComponent<RagdollDriver>();
            if (cueDriver == null) cueDriver = victim.gameObject.AddComponent<RagdollDriver>();
            game.labCamera.soloTarget = victim;
            game.labCamera.yaw = 35f;
            game.labCamera.pitch = 14f;
            game.labCamera.distance = 3.6f;
            int before = victim.Escapes, clicks = 0, shot = 0;
            float t = 0f, heldAt = -1f, firstClick = -1f, nextClick = 0f, freedAt = -1f, most = 0f;
            while (t < 14f && (freedAt < 0f || t < freedAt + 1f))
            {
                bool all = true;
                for (int i = 0; i < captors; i++)
                {
                    float side = i == 0 ? 1f : -1f;
                    Drive(holders[i], freedAt >= 0f ? Vector3.zero : Vector3.back * (side * (t < .8f ? .3f : .12f)), grab: freedAt < 0f);
                    all &= holders[i].HoldingPawn(out _);
                }
                if (heldAt < 0f && victim.BeingHeld && (all || t > 2.5f)) { heldAt = t; nextClick = t + .6f; }
                bool click = heldAt >= 0f && freedAt < 0f && t >= nextClick && victim.BeingHeld;
                if (click)
                {
                    nextClick += 1f / rate;
                    if (firstClick < 0f) firstClick = t;
                    clicks++;
                    GripHudGui.FilmClick = true;
                }
                Drive(victim, Vector3.zero, shove: click);
                most = Mathf.Max(most, victim.EscapeProgress);
                if (freedAt < 0f && victim.Escapes > before) freedAt = t;
                ScreenCapture.CaptureScreenshot(Path.Combine(folder, $"f_{shot++:D4}.png"));
                yield return null;
                t += Time.deltaTime;
            }
            lines.AppendLine(string.Format(CultureInfo.InvariantCulture,
                "{0}: {1:0.#} clicks a second, {2} clicks, {3}, the bar at most {4:0.00}, all captors had hold {5}", name, rate, clicks,
                freedAt >= 0f ? $"free {freedAt - firstClick:0.00} s after the first click" : "not free in 14 s", most, heldAt >= 0f));
            cueDriver = null;
            yield return Clear();
        }
    }
}
