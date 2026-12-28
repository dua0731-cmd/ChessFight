using System;
using ChessFight.Game;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab.Net
{
    /// <summary>
    /// R1228: a client's picture goes on for a moment when the next snapshot is late (Core RunOnPicture; the study's stage 1).
    /// It draws a frame only where that happens - in a race that is on, on a PC that plays in it and draws another's snapshots; a
    /// spectator's picture and one with F7's own lead stay as they were. Every other frame is <see cref="Playback"/>'s own, and
    /// all of them are with the switch off (RunOnSwitch; F5 in a development build) or once it has stopped itself.
    /// </summary>
    public sealed partial class SteamPawnRushLink
    {
        const KeyCode RunOnKey = KeyCode.F5;
        const float RunOnToldFor = 4f;
        readonly RunOnPicture runOn = new RunOnPicture(RagdollPawn.Count, 0);
        IRunOnLink runOnSide;
        // This frame's picture may go on past the newest snapshot: those a pawn's speed is taken from stay (TrimBuffer).
        bool runOnReady;
        string runOnText = "", runOnHostText = "", runOnStopTold = "";
        float runOnTellUntil;

        void StartRunOn()
        {
            runOnSide = new RunOnSide(this);
            runOn.Switch(RunOnSwitch.Stage(Environment.GetCommandLineArgs(), Debug.isDebugBuild));
            TellRunOn(0f);
        }

        void RunOnKeys()
        {
            if (!Debug.isDebugBuild || !LegacyKeys.Down(RunOnKey) || ChatBox.KeysHeld) return;
            runOn.Switch(runOn.Stage > 0 && runOn.Stopped == "" ? 0 : RunOnSwitch.Development);
            runOnStopTold = "";
            TellRunOn(RunOnToldFor);
            Debug.Log("[ChessFight] " + runOnText);
        }

        // True when it drew this frame: Playback has nothing left to do.
        bool RunOnDraws()
        {
            runOnReady = false;
            if (runOn.Idle) return false;
            bool wanted = !ownLead && !Spectating && !ended && Racing();
            runOnReady = wanted && runOn.Stage > 0 && runOn.Stopped == "";
            bool drew = true;
            try
            {
                drew = runOn.Frame(runOnSide, ref playback, delay.Milliseconds, Time.unscaledDeltaTime * 1000d,
                                   Time.realtimeSinceStartupAsDouble * 1000d, wanted);
            }
            catch (Exception e) { runOn.Stop(Debug.isDebugBuild ? e.ToString() : e.GetType().Name + " " + e.Message); }
            if (runOn.Stopped != runOnStopTold)
            {
                runOnStopTold = runOn.Stopped;
                TellRunOn(RunOnToldFor);
                Debug.LogWarning("[ChessFight] 이어 그리기를 이 경기에서는 끔 (원래 방식으로 계속): " + runOn.Stopped);
            }
            if (!drew) return false;
            if (Recording) record.Picture(runOn.MovedMs);
            ownLeadMs = 0d;
            presses.Drawn(NowMs(), playback);
            TrimBuffer();
            return true;
        }

        // R306 [5] / R1228: the snapshots the picture has passed go - but the oldest a pawn's speed is still taken from.
        // 32: a second's 60 snapshots trimmed at the playback time anyway; the cap only bounds a stalled playback.
        void TrimBuffer()
        {
            while (buffer.Count > 2 && ((buffer[1].hostTimeMs < playback
                                         && !(runOnReady && RunOnPicture.Keeps(buffer[buffer.Count - 1].hostTimeMs, buffer[1].hostTimeMs))) || buffer.Count > 32))
            {
                spare.Push(buffer[0]);
                buffer.RemoveAt(0);
            }
        }

        string RunOnLine() => authority ? "" : "이어 그리기 (F5): " + (runOn.Stopped != "" ? "스스로 꺼짐" : runOn.Stage > 0 ? "켜짐" : "꺼짐")
                                             + (runOn.Count.Ms > 0d ? " · " + runOn.Count : "");

        void TellRunOn(float seconds)
        {
            runOnText = "이어 그리기 " + (runOn.Stopped != "" ? "스스로 꺼짐" : runOn.Stage > 0 ? "켬" : "끔 (원래 방식)") + " · F5";
            runOnHostText = runOnText + " (이 PC가 호스트라 지금은 쓰지 않음)";
            runOnTellUntil = Time.realtimeSinceStartup + seconds;
        }

        // For CornerGui: a moment when it changes, and for as long as a far line is played (F11) or it has stopped itself.
        string RunOnWords() => Time.realtimeSinceStartup < runOnTellUntil ? (authority ? runOnHostText : runOnText)
                             : !authority && (FakeLineOn || runOn.Stopped != "") ? runOnText : "";

        /// <summary>This link's buffer and pawns, as RunOnPicture reads and draws them.</summary>
        sealed class RunOnSide : IRunOnLink
        {
            readonly SteamPawnRushLink link;
            readonly RaycastHit[] hits = new RaycastHit[16];
            public RunOnSide(SteamPawnRushLink link) { this.link = link; }

            public int Snapshots => link.buffer.Count;
            public double TimeMs(int snapshot) => link.buffer[snapshot].hostTimeMs;
            public double ObstacleTime(int snapshot) => link.buffer[snapshot].obstacleTime;
            public int Pawns(int snapshot) => link.buffer[snapshot].count;
            public ulong Id(int snapshot, int pawn) => link.buffer[snapshot].At(pawn).id;
            public bool Snap(int snapshot, int pawn) => link.buffer[snapshot].At(pawn).snap;

            public void Read(int snapshot, int pawn, float[] pose)
            {
                var from = link.buffer[snapshot].At(pawn);
                pose[0] = from.hips.x;
                pose[1] = from.hips.y;
                pose[2] = from.hips.z;
                for (int i = 0, k = 3; i < from.rotations.Length; i++)
                {
                    var turn = from.rotations[i];
                    pose[k++] = turn.x;
                    pose[k++] = turn.y;
                    pose[k++] = turn.z;
                    pose[k++] = turn.w;
                }
            }

            // Anything solid that is no pawn and nothing loose, as RagdollPawn's own probes (SolidRay).
            public float Standing(ulong id, float x, float y, float z, float down)
            {
                if (!link.runners.TryGetValue(id, out var r) || r.Pawn == null) return float.NaN;
                int n = Physics.RaycastNonAlloc(new Vector3(x, y, z), Vector3.down, hits, down + r.Pawn.standHeight, ~0, QueryTriggerInteraction.Ignore);
                float nearest = float.NaN;
                for (int i = 0; i < n; i++)
                {
                    var hit = hits[i];
                    if (hit.distance >= nearest || RagdollPawn.ColliderOwner.ContainsKey(hit.collider) || r.Pawn.PassesThrough(hit.collider)) continue;
                    var body = hit.collider.attachedRigidbody;
                    if (body == null || body.isKinematic) nearest = hit.distance;
                }
                return y - nearest + r.Pawn.standHeight;
            }

            public void Obstacles(double time, double rate) => link.hostObstacles.Sample(time, Time.timeAsDouble, rate);

            public void Draw(int from, int to, int pawn, float t, float[] pose)
            {
                var b = link.buffer[to].At(pawn);
                if (!link.runners.TryGetValue(b.id, out var r) || r.Pawn == null) return;
                var a = b;
                var earlier = link.buffer[from];
                for (int j = 0; j < earlier.count; j++) if (earlier.At(j).id == b.id) { a = earlier.At(j); break; }
                var drawn = link.blend;
                RagdollPose.Blend(a, b, t, drawn);
                drawn.hips = new Vector3(pose[0], pose[1], pose[2]);
                for (int i = 0, k = 3; i < drawn.rotations.Length; i++, k += 4)
                    drawn.rotations[i] = new Quaternion(pose[k], pose[k + 1], pose[k + 2], pose[k + 3]);
                r.Pawn.ApplyNetworkPose(drawn);
            }
        }
    }
}
