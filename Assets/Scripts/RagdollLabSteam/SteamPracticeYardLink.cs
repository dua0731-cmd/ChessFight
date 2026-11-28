using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using ChessFight.Game;
using ChessFight.Network;
using Steamworks;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ChessFight.RagdollLab.Net
{
    /// <summary>
    /// The practice yard online over Steam (R895): the carrier of <see cref="YardNet"/>, which holds the yard's network
    /// play itself (who simulates, the pawns, the eagles, the bots). This class only says who is in the yard and moves the
    /// packets on Steam's channel 36 (31 the match room's motion, 32 the lab, 33 the old Sword Fight link, 34 Pawn Rush,
    /// 35 the Sword Fight match, 40 the voice). It boots itself in the practice yard's scene and goes with it. Like the
    /// match links it never initializes or shuts down Steam and never reports a silent host.
    /// R918 (Docs/Player/PRACTICE_YARD_DESIGN_v0.2.md §4-A): the yard is the waiting room, a Steam room of its own
    /// (SteamSession.Yard.cs) - players of any mode and any match room, so most of them are strangers to this PC's match
    /// room and party. Who is in the yard, who simulates it and whom packets go to and come from are the yard's room's
    /// (SteamSession.YardMembers, YardOwner, IsYardPeer), not the match room's. This link tells the session when the PC
    /// simulating the yard goes unheard (YardOwnerSilence: past YardRoom.SilenceSeconds most of the others moving the
    /// yard on) and whom it hears (YardHeard), and closes the line to a player met only here once that one has left.
    /// </summary>
    [DefaultExecutionOrder(-960)]   // the members are read before YardNet (-950) asks for them
    public sealed class SteamPracticeYardLink : MonoBehaviour, IYardCarrier
    {
        const int Channel = 36;
        const float MembersEvery = 0.25f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            SceneManager.sceneLoaded -= OnScene;
            SceneManager.sceneLoaded += OnScene;
            Attach(SceneManager.GetActiveScene());
        }

        static void OnScene(Scene scene, LoadSceneMode mode) => Attach(scene);

        static void Attach(Scene scene)
        {
            if (scene.name != SceneNames.PracticeYard) return;
            var runtime = NetworkRuntime.Instance;
            if (runtime == null || runtime.Session == null || !runtime.Session.Online) return;
            if (FindFirstObjectByType<SteamPracticeYardLink>() != null) return;
            var go = new GameObject("ChessFight Practice Yard Net");
            SceneManager.MoveGameObjectToScene(go, scene);   // gone with the yard's scene
            go.AddComponent<SteamPracticeYardLink>();
        }

        SteamSession session;
        YardNet net;
        Callback<SteamNetworkingMessagesSessionRequest_t> requests;
        readonly IntPtr[] incoming = new IntPtr[64];
        readonly PacketPool inbound = new PacketPool(Mathf.Max(RagdollNetProtocol.MaxBytes, YardWire.MaxBytes));
        List<ulong> members = new List<ulong>();
        static readonly List<ulong> Nobody = new List<ulong>();
        ulong owner, room;
        float membersAt = -1f;
        // R918: when a packet last came from each player here, and since when this PC has taken `owner` to simulate the
        // yard - the owner's silence counts from the later of the two. And everybody this link has talked to.
        readonly Dictionary<ulong, float> heardAt = new Dictionary<ulong, float>();
        readonly HashSet<ulong> talked = new HashSet<ulong>();
        readonly List<ulong> dropped = new List<ulong>();
        float ownerSince;

        public ulong Self => session.Self;
        public ulong Match => InYard ? session.Yard : 0;
        public ulong Owner => InYard ? owner : 0;
        public IReadOnlyList<ulong> Members => InYard ? members : Nobody;
        public string Name(ulong id) => session.Name(id);
        // In the yard's room with the yard's scene up (the match room has nothing to do with it any more).
        bool InYard => session != null && session.Online && session.Yard != 0 && session.YardScene;

        void Awake()
        {
            session = NetworkRuntime.Instance != null ? NetworkRuntime.Instance.Session : null;
            if (session == null) { enabled = false; return; }
            requests = Callback<SteamNetworkingMessagesSessionRequest_t>.Create(c =>
            {
                ulong id = c.m_identityRemote.GetSteamID64();
                // R918: a player of the yard is mostly not of this PC's match room or party.
                if (session.IsPeer(id) || session.IsYardPeer(id)) SteamNetworkingMessages.AcceptSessionWithUser(ref c.m_identityRemote);
            });
        }

        void OnDestroy()
        {
            requests?.Dispose();
            if (net != null && ReferenceEquals(net.Carrier, this)) net.Carrier = null;
            // This PC leaving the yard closes nothing: its last word to the next PC simulating the yard may still be on
            // its way (reliable), and closing a line drops what it still has to send. Steam closes an unused line itself
            // after a few minutes.
        }

        void Update()
        {
            if (net == null)
            {
                var course = PracticeYardCourse.Current;
                net = course != null ? course.Net : null;
                if (net != null) net.Carrier = this;
            }
            // Who is here is the yard's room's member data: read a few times a second, not every frame.
            float now = Time.realtimeSinceStartup;
            if (now < membersAt) return;
            membersAt = now + MembersEvery;
            if (InYard)
            {
                if (session.Yard != room) { room = session.Yard; heardAt.Clear(); }
                var was = members;
                members = session.YardMembers();
                ulong next = session.YardOwner();
                if (next != owner) { owner = next; ownerSince = now; }
                // The PC simulating the yard unheard: the session says so once it is long enough (YardRoom.SilenceSeconds).
                if (owner != 0 && owner != session.Self && members.Count >= 2)
                {
                    float last = heardAt.TryGetValue(owner, out float at) ? Mathf.Max(at, ownerSince) : ownerSince;
                    session.YardOwnerSilence(owner, now - last);
                }
                foreach (ulong id in was) if (!members.Contains(id)) Close(id);
            }
            else
            {
                if (members.Count > 0) members = new List<ulong>();
                owner = 0; room = 0;
            }
        }

        // The line to a player gone from the yard that is in neither this PC's match room nor its party: nothing else of
        // the game uses it.
        void Close(ulong id)
        {
            if (session == null || id == 0 || id == session.Self || !talked.Contains(id) || session.IsPeer(id) || session.IsYardPeer(id)
                || Array.IndexOf(session.PartyMembers, id) >= 0) return;
            talked.Remove(id);
            heardAt.Remove(id);
            var identity = new SteamNetworkingIdentity();
            identity.SetSteamID64(id);
            SteamNetworkingMessages.CloseSessionWithUser(ref identity);
        }

        public void Send(ulong to, byte[] bytes, bool reliable)
        {
            if (session == null || bytes == null || to == 0 || to == session.Self || !session.IsYardPeer(to) || BotIdentity.IsBot(to)) return;
            talked.Add(to);
            var identity = new SteamNetworkingIdentity();
            identity.SetSteamID64(to);
            var handle = GCHandle.Alloc(bytes, GCHandleType.Pinned);
            try
            {
                SteamNetworkingMessages.SendMessageToUser(ref identity, handle.AddrOfPinnedObject(), (uint)bytes.Length,
                    SteamSend.Flags(reliable), Channel);
            }
            finally { handle.Free(); }
        }

        public void Receive(Action<ulong, byte[]> deliver)
        {
            if (session == null) return;
            float now = Time.realtimeSinceStartup;
            // Everything that arrived, not one buffer's worth (as the match links, R297).
            for (int round = 0; round < 8; round++)
            {
                int count = SteamNetworkingMessages.ReceiveMessagesOnChannel(Channel, incoming, incoming.Length);
                for (int i = 0; i < count; i++)
                {
                    try
                    {
                        var msg = SteamNetworkingMessage_t.FromIntPtr(incoming[i]);
                        ulong id = msg.m_identityPeer.GetSteamID64();
                        if (!session.IsYardPeer(id) || msg.m_cbSize <= 0 || msg.m_cbSize > YardWire.MaxBytes) continue;
                        // R918: heard - its silence (if it simulates the yard) starts again, and the session stops
                        // counting it as unheard.
                        heardAt[id] = now;
                        talked.Add(id);
                        session.YardHeard(id);
                        byte[] bytes = inbound.Get(msg.m_cbSize);
                        Marshal.Copy(msg.m_pData, bytes, 0, bytes.Length);
                        deliver(id, bytes);
                    }
                    catch (Exception e)
                    {
                        // One message that throws must not cost the others, nor leave them unreleased.
                        ReceiveErrors.Log(Channel, e);
                    }
                    finally
                    {
                        SteamNetworkingMessage_t.Release(incoming[i]);
                        incoming[i] = IntPtr.Zero;
                    }
                }
                if (count < incoming.Length) break;
            }
        }
    }
}
