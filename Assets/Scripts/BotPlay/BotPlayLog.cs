using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

namespace ChessFight.BotPlay
{
    // One JSON object a line (JSONL), one file a match. Built by hand (no JSON package in the project's runtime):
    // Line("fall").S("bot", "W1").F("t", 12.5f).V("pos", p).End(). Numbers use the invariant culture.
    public sealed class BotPlayLog : IDisposable
    {
        readonly StreamWriter writer;
        readonly StringBuilder line = new StringBuilder(256);
        bool open;

        public string Path { get; }

        public BotPlayLog(string path)
        {
            Path = path;
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path));
            writer = new StreamWriter(path, false, new UTF8Encoding(false)) { AutoFlush = false };
        }

        BotPlayLog() { Path = ""; }

        // R1124 (bots in a real match, PawnRushBotRunner.Host.cs): a log that writes nowhere: no file and no player's name
        // is kept on the host. R1150: nor is a line built to be dropped (its strings were garbage in the host's frames).
        public static BotPlayLog Off() => new BotPlayLog();

        public BotPlayLog Line(string ev, float t)
        {
            if (writer == null) return this;
            if (open) End();
            line.Clear();
            line.Append("{\"ev\":");
            Quote(ev);
            line.Append(",\"t\":").Append(t.ToString("0.###", CultureInfo.InvariantCulture));
            open = true;
            return this;
        }

        public BotPlayLog S(string key, string value)
        {
            if (writer == null) return this;
            Key(key);
            if (value == null) line.Append("null");
            else Quote(value);
            return this;
        }

        public BotPlayLog I(string key, long value)
        {
            if (writer == null) return this;
            Key(key);
            line.Append(value.ToString(CultureInfo.InvariantCulture));
            return this;
        }

        public BotPlayLog F(string key, float value, string format = "0.###")
        {
            if (writer == null) return this;
            Key(key);
            line.Append(float.IsNaN(value) || float.IsInfinity(value) ? "null" : value.ToString(format, CultureInfo.InvariantCulture));
            return this;
        }

        public BotPlayLog B(string key, bool value)
        {
            if (writer == null) return this;
            Key(key);
            line.Append(value ? "true" : "false");
            return this;
        }

        public BotPlayLog V(string key, Vector3 v)
        {
            if (writer == null) return this;
            Key(key);
            line.Append('[').Append(Num(v.x)).Append(',').Append(Num(v.y)).Append(',').Append(Num(v.z)).Append(']');
            return this;
        }

        public BotPlayLog Strings(string key, IEnumerable<string> values)
        {
            if (writer == null) return this;
            Key(key);
            line.Append('[');
            bool first = true;
            foreach (var v in values)
            {
                if (!first) line.Append(',');
                first = false;
                if (v == null) line.Append("null"); else Quote(v);
            }
            line.Append(']');
            return this;
        }

        // A value already written as JSON (an array of samples).
        public BotPlayLog Raw(string key, string json)
        {
            if (writer == null) return this;
            Key(key);
            line.Append(json);
            return this;
        }

        public void End()
        {
            if (!open) return;
            line.Append('}');
            if (writer != null) writer.WriteLine(line.ToString());
            open = false;
        }

        public void Flush()
        {
            End();
            writer?.Flush();
        }

        public void Dispose()
        {
            End();
            writer?.Flush();
            writer?.Dispose();
        }

        public static string Num(float v) => float.IsNaN(v) || float.IsInfinity(v) ? "null" : v.ToString("0.##", CultureInfo.InvariantCulture);

        void Key(string key)
        {
            line.Append(',');
            Quote(key);
            line.Append(':');
        }

        void Quote(string s)
        {
            line.Append('"');
            foreach (char c in s)
            {
                switch (c)
                {
                    case '"': line.Append("\\\""); break;
                    case '\\': line.Append("\\\\"); break;
                    case '\n': line.Append("\\n"); break;
                    case '\r': line.Append("\\r"); break;
                    case '\t': line.Append("\\t"); break;
                    default:
                        if (c < ' ') line.Append("\\u").Append(((int)c).ToString("x4"));
                        else line.Append(c);
                        break;
                }
            }
            line.Append('"');
        }
    }
}
