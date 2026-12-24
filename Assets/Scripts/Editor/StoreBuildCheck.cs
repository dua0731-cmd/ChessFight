using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEngine;

namespace ChessFight.Editor
{
    /// <summary>
    /// R1190 (Docs/Project/WORKPLAN_UI_BOTS_STEAM.md 4-3): reads a finished Windows build and says what in it must not go to
    /// Steam. NetworkSetup.BuildStore ends with it, so a build with a play record, its secret, the log share, a test scene or
    /// this PC's address in it fails instead of being uploaded. It reads the files, not the code: a switch that is only turned
    /// off is still found.
    ///
    /// The check itself is checked with a test build, which has everything the lists below name: CheckBatch on one
    /// (-executeMethod ChessFight.Editor.StoreBuildCheck.CheckBatch -storeCheck &lt;folder&gt;) must find every line of them, and
    /// says which it did not - a class renamed, a text changed - so that the list does not go stale without a word.
    /// </summary>
    public static class StoreBuildCheck
    {
        // Classes the build for Steam is compiled without (#if !CHESSFIGHT_STORE), as the DLLs' name tables spell them.
        static readonly string[] Classes =
        {
            "PawnRushPlayRecord", "SwordFightPlayRecord", "PawnRushPlayLog", "PlayRecordFiles",   // what a match writes down
            "PlayLogWire", "PlayLogSender", "PlayLogStore", "PlayLogHooks",                       // the log share and its settings page
            "SteamLeaderboards", "FindOrCreateLeaderboard",                                       // the 순위 boards (BuildKind.Ranks), Steam's own call
        };

        // Texts of the parts left out, as the DLLs keep them.
        static readonly string[] Texts =
        {
            "-noPlayRecord", "cfrec", "cflogs", "다른 플레이어 로그 받기", "움직임과 입력 기록 허용",
            "시험 규칙: 탈주 기록을 지웠어요",   // F9 in the lobby
            "botplay_args.txt",
        };

        // What reads the words the game was started with. Only Steam's lobby invite may (SteamSession.Initialize).
        static readonly string[] ArgumentReaders = { "GetCommandLineArgs", "get_CommandLine" };
        const string InviteReader = "ChessFight.Network.Steam.dll";

        // Only the build for Steam has this one (BuildKind).
        const string StoreMark = "NoArguments";

        // The play records' secret: the class that holds it and the field.
        const string SecretClass = "PawnRushPlayRecord", SecretField = "Secret";

        /// <summary>Everything wrong with the build in <paramref name="folder"/> (the folder of the exe), in words; empty: it may
        /// go to Steam. <paramref name="scenes"/> has to be in it, <paramref name="testScenes"/> must not.</summary>
        public static List<string> Problems(string folder, string[] scenes, string[] testScenes)
        {
            var problems = new List<string>();
            var missed = new List<string>();
            Read(folder, scenes, testScenes, Secret(problems), problems, missed);
            return problems;
        }

        /// <summary>The reading itself, without Unity. <paramref name="missed"/>: the lines of the lists above that are not in
        /// this build - all of them in one for Steam, none in a test build.</summary>
        public static void Read(string folder, string[] scenes, string[] testScenes, byte[] secret, List<string> problems, List<string> missed)
        {
            string data = Directory.Exists(folder) ? Directory.GetDirectories(folder, "*_Data").FirstOrDefault() : null;
            string managed = data == null ? null : Path.Combine(data, "Managed");
            if (managed == null || !Directory.Exists(managed))
            {
                // (An IL2CPP build has no DLLs to read: this check would have to learn its global-metadata.dat first.)
                problems.Add("no <name>_Data/Managed folder in " + folder + ": not a finished Windows build with the Mono backend");
                return;
            }

            var dlls = Directory.GetFiles(managed, "*.dll").OrderBy(f => f, StringComparer.Ordinal)
                .Select(f => (name: Path.GetFileName(f), bytes: File.ReadAllBytes(f))).ToList();
            var ours = dlls.Where(d => d.name.StartsWith("ChessFight", StringComparison.Ordinal) || d.name.StartsWith("Assembly-CSharp", StringComparison.Ordinal)).ToList();
            if (!ours.Any(d => Has(d.bytes, Name(StoreMark)))) problems.Add("it was not compiled as the build for Steam (BuildKind.StoreDefine)");

            void Look(string what, string item, IEnumerable<(string name, byte[] bytes)> where, byte[] pattern)
            {
                var found = where.Where(d => Has(d.bytes, pattern)).Select(d => d.name).ToList();
                if (found.Count == 0) missed.Add(what + " " + item);
                else problems.Add(what + " " + item + " is in " + string.Join(", ", found));
            }
            foreach (string name in Classes) Look("the class", name, ours, Name(name));
            foreach (string text in Texts) Look("the text", "\"" + text + "\"", ours, Encoding.Unicode.GetBytes(text));
            if (secret != null && secret.Length > 0) Look("the play records' secret", "(" + secret.Length + " bytes)", dlls, secret);
            foreach (string name in StoreAssemblyFilter.LeftOut)
                if (dlls.Any(d => string.Equals(d.name, name, StringComparison.OrdinalIgnoreCase))) problems.Add(name + " is in it: the game does not use it (StoreAssemblyFilter)");
                else missed.Add(name);
            foreach (string name in ArgumentReaders)
                foreach (var dll in ours.Where(d => d.name != InviteReader && Has(d.bytes, Name(name))))
                    problems.Add(dll.name + " reads the start arguments itself (" + name + "): it has to ask BuildKind.TestArguments");

            // The classes Unity starts by itself, listed when the build was made.
            string starts = Path.Combine(data, "RuntimeInitializeOnLoads.json");
            if (File.Exists(starts))
            {
                string text = File.ReadAllText(starts);
                foreach (string name in Classes.Where(name => text.Contains("\"" + name + "\""))) problems.Add("RuntimeInitializeOnLoads.json starts " + name);
            }

            // A development build writes the address of the PC that made it here.
            string boot = Path.Combine(data, "boot.config");
            if (!File.Exists(boot)) problems.Add("no boot.config");
            else foreach (string line in File.ReadAllLines(boot))
                if (line.StartsWith("player-connection", StringComparison.Ordinal))
                    problems.Add("boot.config has a development build's line \"" + line.Split('=')[0] + "\" (this PC's address)");

            // The scene list, by path.
            string managers = Path.Combine(data, "globalgamemanagers");
            if (!File.Exists(managers)) problems.Add("no globalgamemanagers, so the scenes cannot be read");
            else
            {
                byte[] bytes = File.ReadAllBytes(managers);
                foreach (string scene in scenes) if (!Has(bytes, Encoding.UTF8.GetBytes(scene))) problems.Add("the scene " + scene + " is missing");
                foreach (string scene in testScenes) if (Has(bytes, Encoding.UTF8.GetBytes(scene))) problems.Add("the test scene " + scene + " is in it");
            }

            // The names a player's settings folder gets (LocalLow/<company>/<product>).
            string info = Path.Combine(data, "app.info");
            if (File.Exists(info) && File.ReadAllText(info).Contains("DefaultCompany")) problems.Add("its company is still DefaultCompany (app.info)");

            // Files that must not be uploaded. steam_appid.txt: Steam takes the App ID from it before its own.
            foreach (string path in Directory.GetFileSystemEntries(folder, "*", SearchOption.AllDirectories))
            {
                string name = Path.GetFileName(path);
                if (name == "steam_appid.txt" || name == "botplay_args.txt" || name.EndsWith(".pdb", StringComparison.OrdinalIgnoreCase) ||
                    name.IndexOf("DoNotShip", StringComparison.OrdinalIgnoreCase) >= 0 || name.IndexOf("DontShipIt", StringComparison.OrdinalIgnoreCase) >= 0)
                    problems.Add(name + " must not be in the folder that is uploaded");
            }
            if (!File.Exists(Path.Combine(folder, NetworkSetup.Notices))) problems.Add(NetworkSetup.Notices + " is missing: the licences of the fonts and of Steamworks.NET have to go with every copy");
            if (Directory.GetFiles(data, "steam_api64.dll", SearchOption.AllDirectories).Length == 0) problems.Add("steam_api64.dll is missing: the game cannot reach Steam");
        }

        /// <summary>Reads the build named after -storeCheck and ends the Editor: 0 when it may go to Steam, else 1.</summary>
        public static void CheckBatch()
        {
            string[] words = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(words, "-storeCheck");
            string folder = at >= 0 && at + 1 < words.Length ? Path.GetFullPath(words[at + 1]) : NetworkSetup.StoreFolder;
            var problems = new List<string>();
            var missed = new List<string>();
            Read(folder, NetworkSetup.StoreScenes, NetworkSetup.TestScenes, Secret(problems), problems, missed);
            Debug.Log("[StoreCheck] " + folder + "\n" + (problems.Count == 0 ? "[StoreCheck] PASS" : "[StoreCheck] " + problems.Count + " problems:\n  " + string.Join("\n  ", problems)) +
                      (missed.Count == 0 ? "" : "\n[StoreCheck] Not in it (all of these are in a test build): " + string.Join("; ", missed)));
            UnityEditor.EditorApplication.Exit(problems.Count == 0 ? 0 : 1);
        }

        // From the code in the Editor, so that nobody has to copy it here.
        static byte[] Secret(List<string> problems)
        {
            var secret = AppDomain.CurrentDomain.GetAssemblies()
                .Where(a => a.GetName().Name.StartsWith("ChessFight", StringComparison.Ordinal))
                .SelectMany(a => a.GetTypes()).FirstOrDefault(t => t.Name == SecretClass)
                ?.GetField(SecretField, BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public)?.GetValue(null) as byte[];
            if (secret == null || secret.Length == 0)
                problems.Add("the play records' secret was not found in the code (" + SecretClass + "." + SecretField + "), so it was not looked for: correct this check");
            return secret;
        }

        // A name in a DLL's table ends in a zero byte; a longer name may share its end, so nothing is asked of what stands before.
        static byte[] Name(string name) => Encoding.UTF8.GetBytes(name + "\0");

        static bool Has(byte[] bytes, byte[] pattern)
        {
            for (int i = Array.IndexOf(bytes, pattern[0]); i >= 0 && i <= bytes.Length - pattern.Length; i = Array.IndexOf(bytes, pattern[0], i + 1))
            {
                int n = 1;
                while (n < pattern.Length && bytes[i + n] == pattern[n]) n++;
                if (n == pattern.Length) return true;
            }
            return false;
        }
    }
}
