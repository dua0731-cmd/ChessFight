using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace ChessFight.PawnRush.Editor
{
    // R1018 (pr/2, the user 12-06: "계속 쓸 때 마다 changes가 생겨 난 바꾼적이 없는데"): the blockout dumps for Blender
    // (RoyalObservatoryBlockoutDump, BanquetBlockoutDump) wrote themselves again when the editor loaded and the builder's
    // file was newer than the JSON. A checkout or a pull stamps both files with the time it wrote them, in no set order,
    // so on other PCs the JSON was written again with nobody having touched the builder, and it showed up as a change
    // ("푸쉬 테스트" 8bccad5e, R1009's commit). Now the JSON carries the builder's content hash ("builder"), and the
    // editor writes it again by itself only when the builder's text is not the one it was made from.
    static class BlockoutDumpStamp
    {
        static readonly Regex Recorded = new Regex("\"builder\"\\s*:\\s*\"([0-9a-f]{40})\"");

        // SHA-1 of the builder's text, line endings as LF (a Windows checkout has CRLF), no byte order mark.
        public static string BuilderHash(string builderPath)
        {
            string text = File.ReadAllText(builderPath, Encoding.UTF8).Replace("\r\n", "\n");
            using (var sha = SHA1.Create())
            {
                var sb = new StringBuilder(40);
                foreach (byte b in sha.ComputeHash(new UTF8Encoding(false).GetBytes(text))) sb.Append(b.ToString("x2"));
                return sb.ToString();
            }
        }

        // The hash a dump was made from; null when the file has none (an older dump: then only the menu writes it).
        static string RecordedHash(string jsonPath)
        {
            using (var reader = new StreamReader(jsonPath, Encoding.UTF8))
            {
                var head = new char[1024];
                int n = reader.Read(head, 0, head.Length);
                var m = Recorded.Match(new string(head, 0, n));
                return m.Success ? m.Groups[1].Value : null;
            }
        }

        // Write the dump again by itself: there is none yet, or its builder's text has changed since.
        public static bool Stale(string jsonPath, string builderPath)
        {
            if (!File.Exists(builderPath)) return false;
            if (!File.Exists(jsonPath)) return true;
            string recorded = RecordedHash(jsonPath);
            return recorded != null && recorded != BuilderHash(builderPath);
        }

        // Writes `text` (LF) only when it differs from what is there apart from line endings, keeping the file's own
        // line endings (CRLF in a Windows checkout), so writing the same dump changes nothing on disk. True when written.
        public static bool WriteIfChanged(string path, string text)
        {
            string old = File.Exists(path) ? File.ReadAllText(path, Encoding.UTF8) : null;
            if (old != null && old.Replace("\r\n", "\n") == text) return false;
            if (old != null && old.Contains("\r\n")) text = text.Replace("\n", "\r\n");
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, text, new UTF8Encoding(false));
            return true;
        }
    }
}
