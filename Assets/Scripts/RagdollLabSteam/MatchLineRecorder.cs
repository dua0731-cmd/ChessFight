using System;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab.Net
{
    /// <summary>
    /// R1225: keeps a match's line (MatchLineLog) for its link and writes it to Player.log once, at the result or when the link
    /// goes. It only listens: the link hands it numbers and reads nothing back. Anything that throws in it ends the record for
    /// that match and the match goes on without it.
    /// </summary>
    public sealed class MatchLineRecorder
    {
        readonly SteamSession session;
        readonly string mode;
        MatchLineLog log;
        // Read while the match runs: at its end the room may be gone.
        string region = "";
        int guessMs = -1, people, bots;
        bool watching;

        MatchLineRecorder(SteamSession session, string mode)
        {
            this.session = session;
            this.mode = mode;
            log = new MatchLineLog();
        }

        /// <summary>Null when it is switched off (MatchLineSwitch): the link then does nothing it did not before.</summary>
        public static MatchLineRecorder Make(SteamSession session, string mode) =>
            session != null && MatchLineSwitch.On(Environment.GetCommandLineArgs()) ? new MatchLineRecorder(session, mode) : null;

        public bool Done => log == null;

        public void Snapshot(uint tick, uint hostMs, double receivedMs)
        {
            if (log == null) return;
            try { log.Host(session.Host); log.Snapshot(tick, hostMs, receivedMs); }
            catch (Exception e) { Drop(e); }
        }

        public void Frame()
        {
            if (log == null) return;
            try { log.Frame(Time.unscaledDeltaTime * 1000d); }
            catch (Exception e) { Drop(e); }
        }

        public void Picture(double movedMs)
        {
            if (log == null) return;
            try { log.Picture(Time.unscaledDeltaTime * 1000d, movedMs); }
            catch (Exception e) { Drop(e); }
        }

        /// <summary>The host stamps a snapshot now.</summary>
        public void Stamp()
        {
            if (log == null) return;
            try { log.Stamp((Time.realtimeSinceStartupAsDouble - Time.unscaledTimeAsDouble) * 1000d); }
            catch (Exception e) { Drop(e); }
        }

        public void Trial(bool passed, double beforeStart)
        {
            if (log == null) return;
            try { log.Trial(passed, beforeStart); }
            catch (Exception e) { Drop(e); }
        }

        /// <summary>Once a second of the match, the link's own counts in <paramref name="s"/>; Steam's are read here.</summary>
        public void Second(LineSecond s)
        {
            if (log == null) return;
            try
            {
                log.Host(session.Host);
                var routes = SteamRoute.Summary(session);
                s.PingMs = routes.PingMs;
                s.Relayed = routes.Relayed;
                s.Direct = routes.Direct;
                log.Second(s);
                if (region == "" && log.Seconds % 10 == 1) region = SteamRegion.Nearest();
                if (!s.Host && guessMs < 0 && log.Seconds % 10 == 1) guessMs = session.GuessedPing(session.Host);
                people = bots = 0;
                foreach (ulong id in session.Roster.Keys) if (BotIdentity.IsBot(id)) bots++; else people++;
                watching = !session.Roster.ContainsKey(session.Self);
            }
            catch (Exception e) { Drop(e); }
        }

        /// <summary>The match is over for this PC: its line, once.</summary>
        public void End(string how)
        {
            if (log == null) return;
            var done = log;
            log = null;
            try
            {
                string line = done.Line(mode, how, people, bots, watching, region, guessMs);
                if (line != "") Debug.LogFormat(LogType.Log, LogOption.NoStacktrace, null, "{0}", line);
            }
            catch (Exception e) { Drop(e); }
        }

        void Drop(Exception e)
        {
            log = null;
            Debug.LogWarning("[ChessFight] 경기 회선 기록을 이 판에서는 멈춤 (경기는 그대로): " + e.GetType().Name + " " + e.Message);
        }
    }
}
