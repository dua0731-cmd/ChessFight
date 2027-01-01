using System;
using ChessFight.Game;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab.Net
{
    /// <summary>
    /// R1225: the match's line on this link - the record of it (MatchLineRecorder) and, in a development build alone, a fake one
    /// to somebody overseas (FakeLine): F11 goes through the distances, Shift + F11 through the home lines, or
    /// "-fakeLine=130,g3" from the start. It delays and loses this PC's Pawn Rush messages both ways, half the round trip each,
    /// so one PC with it plays as if it were far away and the others notice nothing but that. What Steam itself says (its ping,
    /// the room's own words, voice) stays real.
    /// </summary>
    public sealed partial class SteamPawnRushLink
    {
        const KeyCode FakeLineKey = KeyCode.F11;
        struct FakePacket { public ulong Peer; public byte[] Bytes; public bool Reliable, More; }

        MatchLineRecorder record;
        // Null in a released build. Off, or after anything in it threw (fakeBroken), the messages go as they always did.
        FakeWay<FakePacket> fakeOut, fakeIn;
        FakeLineProfile fakeProfile;
        bool fakeBroken;
        string fakeText = "", cornerText = "", cornerFake = "", cornerRunOn = "";
        GUIStyle cornerStyle;

        void StartLine()
        {
            record = MatchLineRecorder.Make(session, "폰 러쉬");
            if (!Debug.isDebugBuild) return;
            fakeOut = new FakeWay<FakePacket>();
            fakeIn = new FakeWay<FakePacket>();
            SetFakeLine(FakeLineProfile.Parse(Environment.GetCommandLineArgs()));
        }

        bool Recording => record != null && !record.Done && !ended && Started();
        bool FakeLineOn => fakeOut != null && fakeProfile.Active;

        void FakeLineKeys()
        {
            if (fakeOut == null || fakeBroken || !LegacyKeys.Down(FakeLineKey) || ChatBox.KeysHeld) return;
            if (Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl)) return;   // 폰 러쉬 추가판's 7th rank (LateHelpRule)
            bool worse = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);   // (the old input is there: LegacyKeys.Down heard it)
            SetFakeLine(worse ? fakeProfile.Worse() : fakeProfile.Farther());
        }

        void SetFakeLine(FakeLineProfile profile)
        {
            bool told = fakeProfile.Active || profile.Active;
            fakeProfile = fakeOut.Profile = fakeIn.Profile = profile;
            fakeText = profile.Active ? $"회선 흉내 중: {profile} · F11 거리, Shift+F11 회선" : "";
            if (!profile.Active) PumpFakeLine();   // before anything this frame sends
            if (told) Debug.Log("[ChessFight] 회선 흉내: " + (profile.Active ? profile.ToString() : "꺼짐"));
        }

        // Once a frame, after the real messages were read: what is due goes out and comes in. Off: all that was still on its way
        // goes at once, before anything sent after it.
        void PumpFakeLine()
        {
            if (fakeOut == null || fakeOut.Count + fakeIn.Count == 0) return;
            double now = Time.realtimeSinceStartupAsDouble;
            // Half a frame early, so that waiting for the frame adds nothing on average.
            SendFake(fakeProfile.Active ? now + Math.Min(0.02, Time.unscaledDeltaTime * 0.5) : double.PositiveInfinity);
            while (fakeIn.Take(fakeProfile.Active ? now : double.PositiveInfinity, out var p, out double due))
            {
                try { if (session.IsPeer(p.Peer)) Handle(p.Peer, p.Bytes, Math.Min(now, due)); }
                catch (Exception e) { ReceiveErrors.Log(Channel, e); }   // as a real one that throws (Receive)
            }
        }

        void SendFake(double until)
        {
            try
            {
                while (fakeOut.Take(until, out var p, out _))
                    if (Reaches(p.Peer)) PostNow(p.Peer, p.Bytes, p.Reliable, p.More);
            }
            catch (Exception e) { DropFakeLine(e); }
        }

        // True when the fake line took it (or lost it): the caller is done with it.
        bool FakeSend(ulong id, byte[] bytes, bool reliable, bool more)
        {
            if (!FakeLineOn) return false;
            try
            {
                // A copy: a packet's array is written over by the next one of its length (PacketPool).
                fakeOut.Push(new FakePacket { Peer = id, Bytes = (byte[])bytes.Clone(), Reliable = reliable, More = more }, Time.realtimeSinceStartupAsDouble, reliable);
                return true;
            }
            catch (Exception e) { DropFakeLine(e); return false; }
        }

        bool FakeReceive(ulong id, byte[] bytes, double arrivedAt, bool reliable)
        {
            if (!FakeLineOn) return false;
            try
            {
                fakeIn.Push(new FakePacket { Peer = id, Bytes = (byte[])bytes.Clone() }, arrivedAt, reliable);
                return true;
            }
            catch (Exception e) { DropFakeLine(e); return false; }
        }

        void DropFakeLine(Exception e)
        {
            // What is still on its way goes with the next PumpFakeLine.
            fakeProfile = default;
            fakeText = "";
            if (fakeBroken) return;
            fakeBroken = true;
            Debug.LogWarning("[ChessFight] 회선 흉내를 끔 (원래 방식으로 계속): " + e.GetType().Name + " " + e.Message);
        }

        // The end of the link: the record's line, and the last words still on the fake line (the result among them).
        void EndLine()
        {
            record?.End("결과 전에 끝남");
            if (fakeOut != null && fakeOut.Count > 0) SendFake(double.PositiveInfinity);
        }

        // A development build's words at the bottom left, under the chat: the fake line for as long as it is on, so that nobody
        // takes it for the real one, and beside it how the picture is drawn (R1228).
        void CornerGui()
        {
            if (!Debug.isDebugBuild || Event.current.type != EventType.Repaint) return;
            string runOnWords = RunOnWords();
            if (fakeText == "" && runOnWords == "") return;
            if (!ReferenceEquals(cornerFake, fakeText) || !ReferenceEquals(cornerRunOn, runOnWords))
            {
                cornerFake = fakeText;
                cornerRunOn = runOnWords;
                cornerText = fakeText + (fakeText != "" && runOnWords != "" ? "  |  " : "") + runOnWords;
            }
            if (cornerStyle == null) cornerStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.LowerLeft, fontStyle = FontStyle.Bold, wordWrap = false };
            float s = Mathf.Max(1f, Screen.height / 1080f);
            cornerStyle.fontSize = Mathf.RoundToInt(16f * s);
            var at = new Rect(8f * s, Screen.height - 28f * s, Screen.width - 16f * s, 24f * s);
            cornerStyle.normal.textColor = Color.black;
            GUI.Label(new Rect(at.x + s, at.y + s, at.width, at.height), cornerText, cornerStyle);
            cornerStyle.normal.textColor = new Color(1f, .64f, .23f);
            GUI.Label(at, cornerText, cornerStyle);
        }
    }
}
