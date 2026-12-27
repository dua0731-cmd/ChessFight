#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using ChessFight.Game;
using ChessFight.Network;
using UnityEngine;
using UnityEngine.UIElements;

namespace ChessFight.PawnRush.Editor
{
    // R1193, -voicePieces: the whole-match voice's parts as Unity runs them, and only these. As the rest of the check: no Steam, no
    // microphone, nothing audible, no window.
    //   -voiceWavs <folder>    16-bit mono .wav files: what is "said"
    //   -voiceSpeech <folder>  the recogniser's files (SpeechReader)
    // The words: SpeechToText on Unity's own Mono, fed as the microphone would be. The voices: both, of all six pieces at once,
    // through the real VoicePlayback; how loud each comes out, what is broken in it, what one costs. The pictures: SpeechBubbles
    // over stand-ins, the talkers and the match sheet with the other team in them, the settings' voice page to its end.
    public static partial class VoiceCheck
    {
        static readonly PieceKind[] Six = { PieceKind.Pawn, PieceKind.Knight, PieceKind.Bishop, PieceKind.Rook, PieceKind.Queen, PieceKind.King };

        sealed class Line
        {
            public string Name;
            public float[] Sound;
            public int Rate;
            public double Seconds => (double)Sound.Length / Rate;
        }

        static string Word(string name)
        {
            var args = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(args, name);
            return at >= 0 && at + 1 < args.Length ? args[at + 1] : "";
        }

        static IEnumerator Pieces()
        {
            var said = new List<Line>();
            string folder = Word("-voiceWavs");
            if (Directory.Exists(folder)) foreach (string file in Directory.GetFiles(folder, "*.wav").OrderBy(f => f)) said.Add(Wav(file));
            if (said.Count == 0) { errors.Add("nothing to say: no .wav in [" + folder + "]"); yield break; }
            foreach (var part in new Func<IEnumerator>[] { () => Words(said, Word("-voiceSpeech")), () => Voices(said), Bubbles, Panels })
            {
                var steps = part();
                while (true)
                {
                    bool more;
                    try { more = steps.MoveNext(); }
                    catch (Exception e) { errors.Add(e.ToString()); more = false; }   // the other parts still run
                    if (!more) break;
                    yield return null;
                }
            }
        }

        // ---------- the words ----------

        static IEnumerator Words(List<Line> said, string folder)
        {
            if (!SpeechReader.Present(folder)) { errors.Add("the recogniser's files are not in [" + folder + "]"); yield break; }
            var live = new SpeechToText(folder, "ko");
            double begin = watch.Elapsed.TotalMilliseconds;
            int from = frames.Count;
            live.Start();
            while (!live.Ready && live.Problem == "" && watch.Elapsed.TotalMilliseconds - begin < 60000) yield return null;
            if (!live.Ready) { errors.Add("the recogniser did not start: " + live.Problem); live.Dispose(); yield break; }
            lines.Add($"the recogniser is ready after {watch.Elapsed.TotalMilliseconds - begin:0} ms");
            Report("while it is read in", from, frames.Count);
            from = frames.Count;
            foreach (var line in said)
            {
                double started = Time.realtimeSinceStartupAsDouble, first = -1, last = -1;
                int given = 0;
                bool over = false;
                string shown = "";
                while (!over)
                {
                    double now = Time.realtimeSinceStartupAsDouble;
                    int due = Math.Min(line.Sound.Length, (int)((now - started) * line.Rate));
                    if (due > given)
                    {
                        var pcm = Pcm(line.Sound, given, due - given);
                        live.Hear(pcm, pcm.Length, line.Rate, 1f, true, now);
                        given = due;
                    }
                    live.Tick(now);
                    while (live.Next(out var saying))
                    {
                        string text = saying.Cry != Cry.None ? saying.Cry.ToString() : SpeechFilter.Cover(saying.Text);
                        last = now - started;
                        if (text != "" && first < 0) first = last;
                        if (text != "") shown = text;
                        over = saying.Last && given == line.Sound.Length;
                    }
                    if (now - started > line.Seconds + 6) break;
                    yield return null;
                }
                lines.Add($"{line.Name} ({line.Seconds:0.0} s): [{shown}], first words after {first:0.0} s, all after {last:0.0} s{(over ? "" : ", its end never came")}");
                if (shown == "") errors.Add("no words came of " + line.Name);
            }
            Report("while it reads", from, frames.Count);
            live.Dispose();
        }

        // ---------- the voices ----------

        // On a piece's object after PieceVoiceOutput: what is about to be played, measured, then wiped.
        sealed class Meter : MonoBehaviour
        {
            public int Blocks, Bad;
            public long Loud;
            public double Sum, Peak;

            void OnAudioFilterRead(float[] data, int channels)
            {
                Blocks++;
                double sum = 0;
                for (int i = 0; i < data.Length; i++)
                {
                    double v = data[i];
                    if (double.IsNaN(v) || Math.Abs(v) > 1.05) { Bad++; continue; }
                    sum += v * v;
                    Peak = Math.Max(Peak, Math.Abs(v));
                }
                if (sum > data.Length * 1e-5) { Sum += sum; Loud += data.Length; }   // over -50 dB: not the silence between the words
                Array.Clear(data, 0, data.Length);
            }
        }

        // What the runtime has done behind a loading screen, one a frame: how long each would have stopped a match for.
        static IEnumerator Ready(string what, Func<bool> warm)
        {
            var each = new List<double>();
            for (bool more = true; more && each.Count < 100;)
            {
                double begin = watch.Elapsed.TotalMilliseconds;
                more = warm();
                if (more) each.Add(watch.Elapsed.TotalMilliseconds - begin);
                yield return null;
            }
            lines.Add($"made ready behind the loading screen, {what}: {each.Count}, the longest {each.DefaultIfEmpty(0).Max():0.0} ms, all {each.Sum():0.0} ms");
        }

        static IEnumerator Voices(List<Line> said)
        {
            const int rate = PieceVoices.Rate;
            var talk = new List<float>();
            foreach (var line in said)
            {
                for (int i = 0; i < line.Seconds * rate - 1; i++)
                {
                    double at = (double)i * line.Rate / rate;
                    int k = (int)at;
                    talk.Add(k + 1 < line.Sound.Length ? (float)(line.Sound[k] + (line.Sound[k + 1] - line.Sound[k]) * (at - k)) : 0f);
                }
                talk.AddRange(new float[rate / 2]);
            }
            var sound = talk.ToArray();
            speakers = new GameObject("Voice speakers").AddComponent<VoicePlayback>();
            speakers.PieceOf = id => Six[(int)id - 1];
            for (var ready = Ready("the six pieces' sounds", speakers.Warm); ready.MoveNext();) yield return null;
            var readings = new TalkReading[TalkWire.MaxReadings];
            foreach (var voice in new[] { PieceVoiceKind.Feel, PieceVoiceKind.Taps })
            {
                speakers.Clear();
                speakers.PieceVoice = voice;
                yield return null;
                yield return null;
                int from = frames.Count, given = 0;
                var ear = new TalkEar();
                double started = Time.realtimeSinceStartupAsDouble;
                while (Time.realtimeSinceStartupAsDouble - started < (double)sound.Length / rate + 1)
                {
                    int due = Math.Min(sound.Length, (int)((Time.realtimeSinceStartupAsDouble - started) * rate));
                    if (due - given >= rate / 50 || (due > given && due == sound.Length))
                    {
                        var pcm = Pcm(sound, given, due - given);
                        int count = ear.Hear(pcm, pcm.Length, 1, readings);
                        for (ulong id = 1; id <= 6; id++) speakers.PushPiece(id, readings, count);
                        given = due;
                        foreach (var output in speakers.GetComponentsInChildren<PieceVoiceOutput>())
                            if (output.GetComponent<Meter>() == null) output.gameObject.AddComponent<Meter>();
                    }
                    yield return null;
                }
                Report("six pieces talk at once, " + voice, from, frames.Count);
                var meters = speakers.GetComponentsInChildren<Meter>();
                foreach (var m in meters)
                    lines.Add($"  {m.name,-20} {(m.Loud > 0 ? 10 * Math.Log10(m.Sum / m.Loud) : -99):0.0} dB, peak {m.Peak:0.00}, {m.Blocks} blocks, bad samples {m.Bad}");
                if (meters.Length != 6 || meters.Any(m => m.Loud == 0)) errors.Add(voice + ": not all six pieces are heard");
                if (meters.Any(m => m.Bad > 0)) errors.Add(voice + ": broken samples");
            }
            // What one costs: the thread the sound is made on has to do this for everyone who talks. And listening to oneself.
            var whole = new TalkReading[sound.Length / PieceVoices.Hop + 1];
            var all = Pcm(sound, 0, sound.Length);
            double heard = watch.Elapsed.TotalMilliseconds;
            int spoken = new TalkEar().Hear(all, all.Length, 1, whole);
            lines.Add($"listening to oneself takes of a core: {(watch.Elapsed.TotalMilliseconds - heard) / 10 / ((double)sound.Length / rate):0.0} %, {spoken} readings");
            foreach (var voice in new[] { PieceVoiceKind.Feel, PieceVoiceKind.Taps })
            {
                var costs = new List<string>();
                foreach (var kind in Six)
                {
                    var file = Resources.Load<TextAsset>(PieceVoices.BankName(kind));
                    if (file == null) { errors.Add("no syllables: " + PieceVoices.BankName(kind)); continue; }
                    var made = PieceVoices.Make(voice, kind, SyllableBank.Read(file.bytes));
                    double begin = watch.Elapsed.TotalMilliseconds, sum = 0;
                    for (int i = 0; i < spoken; i++)
                    {
                        made.Hear(whole[i]);
                        for (int k = 0; k < PieceVoices.Hop; k++) sum += made.Step();
                    }
                    costs.Add($"{kind} {(watch.Elapsed.TotalMilliseconds - begin) / 10 / ((double)sound.Length / rate):0.0} %");
                    if (double.IsNaN(sum)) errors.Add($"{voice}, {kind}: not a number");
                    yield return null;
                }
                lines.Add($"one voice takes of a core, {voice}: {string.Join(", ", costs)}");
            }
            speakers.Clear();
        }

        // ---------- the bubbles ----------

        sealed class StandIn : ISpeakingPiece
        {
            public ulong Id { get; set; }
            public bool Self { get; set; }
            public bool Shown => true;
            public PieceKind Kind { get; set; }
            public Vector3 Head { get; set; }

            public bool OnScreen(Camera camera, out Vector3 point)
            {
                point = camera.WorldToScreenPoint(Head + Vector3.up * .5f);
                return point.z > 0f;
            }
        }

        // Without a Game view nobody calls OnGUI, and a runtime panel refuses an IMGUIContainer: this does what the container
        // does around its handler, with the engine's own (not public) functions.
        static void Paint(Action gui, RenderTexture onto)
        {
            var engine = typeof(GUI).Assembly;
            Type clip = engine.GetType("UnityEngine.GUIClip"), stateType = engine.GetType("UnityEngine.ObjectGUIState");
            MethodInfo begin = Engine(typeof(GUIUtility), "BeginContainer", stateType), end = Engine(typeof(GUIUtility), "Internal_EndContainer"),
                       reset = Engine(typeof(GUIUtility), "ResetGlobalState"), pop = Engine(clip, "Internal_PopParentClip"),
                       push = Engine(clip, "Internal_PushParentClip", typeof(Matrix4x4), typeof(Matrix4x4), typeof(Rect));
            object state = Activator.CreateInstance(stateType, true);
            var was = RenderTexture.active;
            bool srgb = GL.sRGBWrite;
            RenderTexture.active = onto;
            GL.PushMatrix();
            GL.LoadPixelMatrix(0, onto.width, onto.height, 0);
            GL.sRGBWrite = false;   // the colours as they are written
            begin.Invoke(null, new[] { state });
            try
            {
                Event.current = new Event { type = EventType.Repaint };
                push.Invoke(null, new object[] { Matrix4x4.identity, Matrix4x4.identity, new Rect(0, 0, onto.width, onto.height) });
                reset.Invoke(null, null);
                gui();
                pop.Invoke(null, null);
            }
            finally
            {
                end.Invoke(null, null);
                GL.sRGBWrite = srgb;
                GL.PopMatrix();
                RenderTexture.active = was;
                (state as IDisposable)?.Dispose();
            }
        }

        static MethodInfo Engine(Type type, string name, params Type[] with) =>
            type.GetMethod(name, Any, null, with, null) ?? throw new MissingMethodException(type.Name + "." + name + ", there is: " +
                string.Join(" | ", type.GetMethods(Any).Where(m => m.Name.Contains(name.Replace("Internal_", ""))).Select(m => m.ToString())));

        static IEnumerator Bubbles()
        {
            int wide = Screen.width, tall = Screen.height;
            lines.Add($"the screen here: {wide} x {tall}");
            var world = new RenderTexture(wide, tall, 24, RenderTextureFormat.ARGB32);
            var screen = new RenderTexture(wide, tall, 24, RenderTextureFormat.ARGB32);
            world.Create();
            screen.Create();
            var view = new GameObject("View") { tag = "MainCamera" };
            var camera = view.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.62f, .74f, .84f);
            camera.targetTexture = world;
            view.transform.SetPositionAndRotation(new Vector3(0f, 2.6f, -7f), Quaternion.Euler(8f, 0f, 0f));
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.transform.rotation = Quaternion.Euler(45f, 30f, 0f);

            // The second: a Chinese player's words on a Korean PC (the letters come from another font, and there are no spaces).
            var words = new[] { "", SpeechFilter.Cover("他妈的谁推我下去的你们等着我马上回来"), "내 신발 어디 갔어", SpeechFilter.Cover("씨발 진짜 뭐야"), "살려줘", "이번에는 진짜로 내가 먼저 결승선에 들어간다니까" };
            VoiceBoard.Running = true;
            VoiceBoard.Self = 1;
            var there = new List<StandIn>();
            for (int i = 0; i < 6; i++)
            {
                var foot = new Vector3((i % 3 - 1) * 3.6f, 0f, i < 3 ? 0f : 9f);
                var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                body.transform.position = foot + Vector3.up;
                there.Add(new StandIn { Id = (ulong)i + 1, Self = i == 0, Kind = Six[i], Head = foot + Vector3.up * 1.6f });
                SpeakingPieces.Add(there[i]);
            }
            var bubbles = new GameObject("Bubbles").AddComponent<SpeechBubbles>();
            var paint = (Action)Delegate.CreateDelegate(typeof(Action), bubbles, typeof(SpeechBubbles).GetMethod("OnGUI", Any));
            for (var ready = Ready("the bubbles' shapes", bubbles.Warm); ready.MoveNext();) yield return null;
            // The letters, as behind a loading screen, but one lot a frame: what each of them costs. The first lot opens the
            // display font, the last ones the other fonts.
            Paint(() => { }, screen);
            var lots = new List<(double took, string letters)>();
            for (string lot = "-"; lot != "";)
            {
                double begin = watch.Elapsed.TotalMilliseconds;
                Paint(() => lot = bubbles.Letters(0f), screen);
                if (lot != "") lots.Add((watch.Elapsed.TotalMilliseconds - begin, lot));
                yield return null;
            }
            if (lots.Count > 0)
                lines.Add($"the letters made ready beforehand: {lots.Count} lots, {lots.Sum(l => l.took):0} ms in all, the first {lots[0].took:0.0}, the middle one " +
                          $"{Median(lots.Select(l => l.took).ToList()):0.0}, the dearest {string.Join(", ", lots.OrderByDescending(l => l.took).Take(6).Select(l => l.letters + " " + l.took.ToString("0.0")))}");

            void Draw(string name)
            {
                Graphics.Blit(world, screen);
                Paint(paint, screen);
                if (name != "") Shot(name, screen);
            }

            // The first of them only talks: "…".
            Talkers(0);
            VoiceBoard.SetTalking(talking);
            for (int i = 0; i < 40; i++) { Draw(""); yield return null; }
            // Letters that were not made ready are made in the frame they first stand in: most of the Chinese sentence's.
            var letters = new List<double>();
            for (int i = 1; i < 6; i++)
            {
                bubbles.Say((ulong)i + 1, 1, true, i == 4, words[i]);
                double begin = watch.Elapsed.TotalMilliseconds;
                Draw("");
                letters.Add(watch.Elapsed.TotalMilliseconds - begin);
            }
            lines.Add($"the first frame of a new sentence takes {string.Join(", ", letters.Select(l => l.ToString("0.0")))} ms");
            for (int i = 0; i < 4; i++) { yield return null; Draw(""); }
            Draw("bubbles_pop");
            for (int i = 0; i < 60; i++) { Draw(""); yield return null; }
            Draw("bubbles");
            var costs = new List<double>();
            for (int i = 0; i < 60; i++)
            {
                double begin = watch.Elapsed.TotalMilliseconds;
                Paint(paint, screen);
                costs.Add(watch.Elapsed.TotalMilliseconds - begin);
                yield return null;
            }
            lines.Add($"six bubbles on the screen take {Median(costs):0.00} ms a frame, at most {costs.Max():0.00}");
            // They go again: none left on the picture.
            for (double until = Time.realtimeSinceStartupAsDouble + 5; Time.realtimeSinceStartupAsDouble < until;) { Draw(""); yield return null; }
            Draw("bubbles_gone");

            UnityEngine.Object.Destroy(bubbles.gameObject);
            UnityEngine.Object.Destroy(view);
            foreach (var piece in there) SpeakingPieces.Remove(piece);
            Talkers();
            VoiceBoard.SetTalking(talking);
            yield return null;
        }

        // ---------- the panels ----------

        static IEnumerator Panels()
        {
            picture = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32);
            picture.Create();
            RuntimePanels.CaptureTarget = picture;
            try { hud = new GameObject("Voice HUD").AddComponent<VoiceHud>(); hud.Build(); }
            finally { RuntimePanels.CaptureTarget = null; }
            hud.NameOf = NameOf;
            hud.Sheet = Sheet;
            VoiceBoard.Running = VoiceBoard.PartyUsable = VoiceBoard.TeamUsable = VoiceBoard.AllUsable = true;
            VoiceBoard.Self = 1;
            VoiceBoard.Target = VoiceChannel.All;
            hud.Where = VoiceHud.Layout.Match;
            talking.Clear();
            foreach (ulong id in new ulong[] { 1, 7, 9 }) talking.Add((id, VoiceChannel.All));
            talking.Add((3, VoiceChannel.Team));
            VoiceBoard.SetTalking(talking);
            for (int i = 0; i < 40; i++) yield return null;
            Shot("all_talkers");
            typeof(VoiceHud).GetMethod("SetOpen", Any).Invoke(hud, new object[] { true });
            for (int i = 0; i < 30; i++)
            {
                typeof(VoiceHud).GetField("sheetAlpha", Any).SetValue(hud, 1f);   // no key held: it would fade
                yield return null;
            }
            Shot("all_sheet");
            typeof(VoiceHud).GetField("open", Any).SetValue(hud, false);
            Talkers();
            VoiceBoard.SetTalking(talking);

            var page = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32);
            page.Create();
            var tabs = (IList)typeof(SettingsWindow).GetMethod("Schema", Any).Invoke(null, null);
            for (int t = 0; t < tabs.Count; t++)
            {
                var pages = (Array)tabs[t].GetType().GetField("Pages", Any).GetValue(tabs[t]);
                for (int p = 0; p < pages.Length; p++)
                    if ((string)pages.GetValue(p).GetType().GetField("Name", Any).GetValue(pages.GetValue(p)) == "음성 채팅")
                    {
                        typeof(SettingsWindow).GetField("tabIndex", Any).SetValue(null, t);
                        typeof(SettingsWindow).GetField("pageIndex", Any).SetValue(null, p);
                    }
            }
            RuntimePanels.CaptureTarget = page;
            try { SettingsWindow.Open(); }
            finally { RuntimePanels.CaptureTarget = null; }
            for (int i = 0; i < 90; i++) yield return null;
            Shot("all_settings_1", page);
            var window = typeof(SettingsWindow).GetField("current", Any).GetValue(null);
            typeof(SettingsWindow).GetMethod("ScrollTo", Any).Invoke(window, new object[] { 99999f });
            for (int i = 0; i < 20; i++) yield return null;
            Shot("all_settings_2", page);
            SettingsWindow.Close();
            yield return null;
        }

        // ---------- the sound files ----------

        static byte[] Pcm(float[] sound, int from, int count)
        {
            var pcm = new byte[count * 2];
            for (int i = 0; i < count; i++)
            {
                short v = (short)(Mathf.Clamp(sound[from + i], -1f, 1f) * 32767f);
                pcm[2 * i] = (byte)v;
                pcm[2 * i + 1] = (byte)(v >> 8);
            }
            return pcm;
        }

        static Line Wav(string path)
        {
            var b = File.ReadAllBytes(path);
            int at = 12;
            while (BitConverter.ToInt32(b, at) != 0x61746164) at += 8 + BitConverter.ToInt32(b, at + 4);   // "data"
            int n = Math.Min(BitConverter.ToInt32(b, at + 4), b.Length - at - 8) / 2;
            var line = new Line { Name = Path.GetFileName(path), Rate = BitConverter.ToInt32(b, 24), Sound = new float[n] };
            for (int i = 0; i < n; i++) line.Sound[i] = BitConverter.ToInt16(b, at + 8 + 2 * i) / 32768f;
            return line;
        }
    }
}
#endif
