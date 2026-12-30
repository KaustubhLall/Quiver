using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using Microsoft.Xna.Framework.Input;
using Steamworks;

namespace Quiver
{
    // Single-threaded: Connect, Poll, Send and Dispose must use the Steam callback thread.
    internal sealed class Lobby : IDisposable
    {
        private const int Channel = 23;
        private const int FrameChannel = 24;
        private const int MaxPayload = 65536;
        private const int MaxFramePayload = 14 * 22;
        private const string Protocol = "quiver-2";
        private readonly Stopwatch clock = Stopwatch.StartNew();
        private readonly CSteamID self;
        private readonly bool localDlc;
        private CSteamID peer, lobby, candidate;
        private bool disposed, entered, ready, invited, joining;
        private string failure;
        private long nextCheck;
        private Callback<GameLobbyJoinRequested_t> invite;
        private Callback<LobbyChatUpdate_t> members;
        private Callback<P2PSessionRequest_t> session;
        private Callback<P2PSessionConnectFail_t> sessionFail;
        private CallResult<LobbyCreated_t> created;
        private CallResult<LobbyEnter_t> joined;

        public bool IsHost { get; private set; }
        public bool BothDlc { get; private set; }
        internal string PairId { get { return Progress.PairId(self.m_SteamID,peer.m_SteamID); } }

        private Lobby()
        {
            self = SteamUser.GetSteamID();
            localDlc = Directory.Exists(Path.Combine(Program.Root,"DarkWorldContent")) && SteamApps.BIsSubscribedApp(new AppId_t(337840)) &&
                       SteamApps.BIsDlcInstalled(new AppId_t(337840));
        }

        public static Lobby Connect()
        {
            if (Console.IsInputRedirected)
                throw new InvalidOperationException("Quiver needs an interactive console for friend selection. Run the launcher directly.");
            if (!SteamUser.BLoggedOn() || SteamUtils.GetAppID() != new AppId_t(251470) ||
                !SteamApps.BIsSubscribedApp(new AppId_t(251470)))
                throw new InvalidOperationException("Sign in to Steam online with a TowerFall license (app 251470), then retry.");
            Lobby result = new Lobby();
            try
            {
                Console.WriteLine("Quiver: invite-only two-player netplay. Escape cancels any setup step.");
                string mode;
                do { mode = result.ReadLine("Host [H] or Join [J]: ", 120000).Trim().ToUpperInvariant(); }
                while (mode != "H" && mode != "J");
                result.IsHost = mode == "H";
                result.peer = result.SelectFriend();
                Console.WriteLine("Selected " + SafeName(SteamFriends.GetFriendPersonaName(result.peer)) +
                    " [" + result.peer + "]. Escape cancels.");
                result.RegisterCallbacks();
                if (result.IsHost)
                    result.Host();
                else
                    result.Guest();
                Console.WriteLine("Connected to " + SafeName(SteamFriends.GetFriendPersonaName(result.peer)) +
                    ". Common content: " + (result.BothDlc ? "base game and Dark World." : "base game only."));
                return result;
            }
            catch { result.Dispose(); throw; }
        }

        private CSteamID SelectFriend()
        {
            List<CSteamID> friends = new List<CSteamID>();
            int count = SteamFriends.GetFriendCount(EFriendFlags.k_EFriendFlagImmediate);
            for (int i = 0; i < count; i++)
            {
                CSteamID id = SteamFriends.GetFriendByIndex(i, EFriendFlags.k_EFriendFlagImmediate);
                if (SteamFriends.GetFriendRelationship(id) != EFriendRelationship.k_EFriendRelationshipFriend) continue;
                friends.Add(id);
                Console.WriteLine(friends.Count + ": " + SafeName(SteamFriends.GetFriendPersonaName(id)) + " [" + id + "]");
            }
            if (friends.Count == 0) throw new InvalidOperationException("Add the other player as a Steam friend first.");
            while (true)
            {
                int index;
                string text = ReadLine(IsHost ? "Friend to invite (number or search): " : "Expected host (number or search): ", 120000).Trim();
                if (int.TryParse(text, out index) && index > 0 && index <= friends.Count) return friends[index - 1];
                Console.WriteLine("Choose a number from these matches. Enter a blank line for all friends.");
                for (int i=0; i<friends.Count; i++)
                {
                    var name = SafeName(SteamFriends.GetFriendPersonaName(friends[i]));
                    if (name.IndexOf(text,StringComparison.OrdinalIgnoreCase)>=0)
                        Console.WriteLine((i+1) + ": " + name + " [" + friends[i] + "]");
                }
            }
        }

        private static string SafeName(string name)
        {
            if (name == null) return "Unknown friend";
            StringBuilder text = new StringBuilder();
            foreach (char c in name) if (!char.IsControl(c)) text.Append(c);
            return text.ToString();
        }

        private void RegisterCallbacks()
        {
            invite = Callback<GameLobbyJoinRequested_t>.Create(delegate(GameLobbyJoinRequested_t e)
            {
                if (disposed || IsHost || joining || entered) return;
                if (e.m_steamIDFriend != peer || !IsFriend(peer))
                { Console.WriteLine("Ignored invite from someone other than your selected host."); return; }
                if (candidate.m_SteamID != 0) return;
                candidate = e.m_steamIDLobby;
                if (!candidate.IsValid() || !SteamMatchmaking.RequestLobbyData(candidate))
                    Fail("Steam could not read the invited lobby.");
            });
            members = Callback<LobbyChatUpdate_t>.Create(delegate(LobbyChatUpdate_t e)
            {
                if (!disposed && entered && e.m_ulSteamIDLobby == lobby.m_SteamID)
                {
                    if (e.m_ulSteamIDUserChanged == peer.m_SteamID &&
                        (e.m_rgfChatMemberStateChange & 30u) != 0)
                        Fail("The other player left the lobby. Start a new session to reconnect.");
                    nextCheck = 0;
                }
            });
            session = Callback<P2PSessionRequest_t>.Create(delegate(P2PSessionRequest_t e)
            {
                if (disposed || e.m_steamIDRemote != peer || !entered || !IsFriend(peer))
                { SteamNetworking.CloseP2PSessionWithUser(e.m_steamIDRemote); return; }
                try
                {
                    if (!CheckReady()) { SteamNetworking.CloseP2PSessionWithUser(peer); return; }
                    if (!SteamNetworking.AcceptP2PSessionWithUser(peer)) Fail("Steam rejected the P2P session.");
                }
                catch (Exception error) { Fail(error.Message); SteamNetworking.CloseP2PSessionWithUser(peer); }
            });
            sessionFail = Callback<P2PSessionConnectFail_t>.Create(delegate(P2PSessionConnectFail_t e)
            {
                if (!disposed && e.m_steamIDRemote == peer)
                    Fail("Steam P2P connection failed (error " + e.m_eP2PSessionError + "). Check Steam connectivity and retry.");
            });
            created = CallResult<LobbyCreated_t>.Create(delegate(LobbyCreated_t e, bool io)
            {
                if (disposed) return;
                if (io || e.m_eResult != EResult.k_EResultOK) { Fail("Steam could not create the private lobby: " + e.m_eResult); return; }
                lobby = new CSteamID(e.m_ulSteamIDLobby);
                entered = true;
            });
            joined = CallResult<LobbyEnter_t>.Create(delegate(LobbyEnter_t e, bool io)
            {
                if (disposed) return;
                if (io || e.m_EChatRoomEnterResponse != (uint)EChatRoomEnterResponse.k_EChatRoomEnterResponseSuccess)
                { Fail("Steam refused lobby entry (response " + e.m_EChatRoomEnterResponse + "). Ask the host for a new invite."); return; }
                if (e.m_ulSteamIDLobby != candidate.m_SteamID)
                { SteamMatchmaking.LeaveLobby(new CSteamID(e.m_ulSteamIDLobby)); Fail("Rejected unexpected lobby entry."); return; }
                lobby = candidate;
                entered = true;
            });
        }

        // A solo probe exercises the real callback and lobby configuration paths.
        // No friend is selected or invited and Dispose leaves immediately.
        public static void CheckPrivateLobby()
        {
            using (var test = new Lobby())
            {
                test.IsHost = true;
                test.RegisterCallbacks();
                test.CreatePrivateLobby();
                if (SteamMatchmaking.GetLobbyOwner(test.lobby) != test.self ||
                    SteamMatchmaking.GetNumLobbyMembers(test.lobby) != 1 ||
                    SteamMatchmaking.GetLobbyMemberLimit(test.lobby) != 2 ||
                    SteamMatchmaking.GetLobbyData(test.lobby,"qv_protocol") != Protocol ||
                    !SteamMatchmaking.SetLobbyJoinable(test.lobby,false))
                    throw new IOException("Steam private lobby metadata check failed.");
            }
            Program.Log("PASS: created private two-seat Steam lobby, checked sole member, owner and protocol, locked and left. No invitations sent.");
        }

        // Exercise the shipped Steam networking ABI against this account only.
        public static void CheckLoopback()
        {
            var id = SteamUser.GetSteamID();
            const int count = 120;
            const int delay = 3;
            int received = 0;
            var clock = Stopwatch.StartNew();
            var accept = Callback<P2PSessionRequest_t>.Create(delegate(P2PSessionRequest_t request)
            {
                if (request.m_steamIDRemote == id) SteamNetworking.AcceptP2PSessionWithUser(id);
            });
            try
            {
                Action<byte[]> send = delegate(byte[] data)
                {
                    SendPacket(id, 7, data, FrameChannel, MaxFramePayload, EP2PSend.k_EP2PSendUnreliable);
                };
                Func<byte[]> receive = delegate
                {
                    SteamAPI.RunCallbacks();
                    if (clock.ElapsedMilliseconds > 15000) throw new TimeoutException("No Steam gameplay loopback response.");
                    return ReadPacket(id, 7, FrameChannel, MaxFramePayload);
                };
                var frames = new Frames(true, send, receive, delay);
                var pads = new GamePadState[2];
                for (int sent = 0; sent < count + delay; sent++)
                {
                    CheckCancel();
                    frames.Step(new Pad { X = (short)sent }, 1234, pads);
                    if (sent < delay) { Thread.Sleep(16); continue; }
                    GamePadState expected = new Pad { X = (short)(sent - delay) }.State();
                    if (!pads[0].Equals(expected) || !pads[1].Equals(expected))
                        throw new IOException("Local and remote gameplay loopback samples disagreed at frame " + received + ".");
                    received++;
                    Thread.Sleep(16);
                }
                if (received != count) throw new IOException("Incomplete gameplay loopback result.");
                Program.Log("PASS: 120 delayed gameplay samples agreed locally and remotely via Steam unreliable P2P channel 24 to this account.");
            }
            finally
            {
                accept.Unregister();
                SteamNetworking.CloseP2PChannelWithUser(id,FrameChannel);
            }
        }

        private void CreatePrivateLobby()
        {
            created.Set(SteamMatchmaking.CreateLobby(ELobbyType.k_ELobbyTypePrivate, 2));
            Wait(delegate { return entered; }, 30000, "creating lobby");
            if (!SteamMatchmaking.SetLobbyType(lobby, ELobbyType.k_ELobbyTypePrivate) ||
                !SteamMatchmaking.SetLobbyMemberLimit(lobby, 2) ||
                !SteamMatchmaking.SetLobbyData(lobby, "qv_protocol", Protocol) ||
                !SteamMatchmaking.SetLobbyData(lobby, "qv_host", self.ToString()) ||
                !SteamMatchmaking.SetLobbyData(lobby, "qv_peer", peer.ToString()) ||
                !SteamMatchmaking.SetLobbyData(lobby, "qv_darkworld", localDlc ? "1" : "0"))
                throw new IOException("Steam could not configure the private lobby.");
            PublishMember();
        }

        private void Host()
        {
            CreatePrivateLobby();
            Console.WriteLine("Ask your friend to select Join and your name BEFORE accepting the Steam invite.");
            while (ReadLine("Type INVITE to send one Steam invite to your selected friend: ", 120000).Trim().ToUpperInvariant() != "INVITE")
                Console.WriteLine("No invite sent. Type INVITE or press Escape.");
            if (!IsFriend(peer) || !SteamMatchmaking.InviteUserToLobby(lobby, peer))
                throw new IOException("Steam could not send the invite to that friend.");
            invited = true;
            Console.WriteLine("Invite sent. Lobby ID (fallback for your selected friend): " + lobby);
            Console.WriteLine("Waiting up to two minutes for your friend to accept...");
            Wait(CheckReady, 120000, "waiting for your friend");
            if (!SteamMatchmaking.SetLobbyJoinable(lobby, false))
                throw new IOException("Steam could not lock the completed lobby.");
        }

        private void Guest()
        {
            Console.WriteLine("Now accept the Steam lobby invite from your selected host. Other invites are ignored.");
            string fallback = ReadLine("Accept the invite, or paste the lobby ID your selected host provides: ", 120000,
                delegate { return candidate.m_SteamID != 0; });
            if (candidate.m_SteamID == 0)
            {
                ulong lobbyId;
                if (!UInt64.TryParse(fallback.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out lobbyId))
                    throw new IOException("Expected a numeric lobby ID from your selected host.");
                candidate = new CSteamID(lobbyId);
                if (!candidate.IsValid() || !SteamMatchmaking.RequestLobbyData(candidate))
                    throw new IOException("Steam could not read that lobby. Ask your selected host for a fresh invite.");
            }
            Wait(delegate
            {
                if (candidate.m_SteamID == 0) return false;
                // Lobby data is asynchronous; wait until its protocol field is present.
                string protocol = SteamMatchmaking.GetLobbyData(candidate, "qv_protocol");
                if (String.IsNullOrEmpty(protocol)) return false;
                ValidateLobby(candidate);
                return true;
            }, 120000, "waiting for the selected host's invite");
            joining = true;
            joined.Set(SteamMatchmaking.JoinLobby(candidate));
            Wait(delegate { return entered; }, 30000, "joining lobby");
            ValidateLobby(lobby);
            PublishMember();
            Wait(CheckReady, 30000, "checking peer protocol and content");
        }

        private void PublishMember()
        {
            SteamMatchmaking.SetLobbyMemberData(lobby, "qv_protocol", Protocol);
            SteamMatchmaking.SetLobbyMemberData(lobby, "qv_darkworld", localDlc ? "1" : "0");
        }

        private void ValidateLobby(CSteamID id)
        {
            CSteamID host = IsHost ? self : peer;
            CSteamID guest = IsHost ? peer : self;
            if (!IsFriend(peer) || ((entered || IsHost) &&
                (SteamMatchmaking.GetLobbyOwner(id) != host || SteamMatchmaking.GetLobbyMemberLimit(id) != 2)) ||
                SteamMatchmaking.GetLobbyData(id, "qv_protocol") != Protocol ||
                SteamMatchmaking.GetLobbyData(id, "qv_host") != host.ToString() ||
                SteamMatchmaking.GetLobbyData(id, "qv_peer") != guest.ToString())
                throw new IOException("Rejected lobby: wrong owner, players, capacity or Quiver protocol.");
            string dlc = SteamMatchmaking.GetLobbyData(id, "qv_darkworld");
            if (dlc != "0" && dlc != "1") throw new IOException("Rejected lobby: missing Dark World metadata.");
        }

        private bool CheckReady()
        {
            if (!entered || (IsHost && !invited)) return false;
            ValidateLobby(lobby);
            int count = SteamMatchmaking.GetNumLobbyMembers(lobby);
            bool foundSelf = false, foundPeer = false;
            if (count > 2) throw new IOException("Rejected lobby with too many members.");
            for (int i = 0; i < count; i++)
            {
                CSteamID id = SteamMatchmaking.GetLobbyMemberByIndex(lobby, i);
                if (id == self) foundSelf = true;
                else if (id == peer) foundPeer = true;
                else throw new IOException("Rejected unexpected lobby member. Start a new private lobby.");
            }
            if (!foundSelf || !foundPeer)
            {
                if (ready) throw new IOException("A player is no longer in the lobby.");
                return false;
            }
            string protocol = SteamMatchmaking.GetLobbyMemberData(lobby, peer, "qv_protocol");
            string dlc = SteamMatchmaking.GetLobbyMemberData(lobby, peer, "qv_darkworld");
            if (String.IsNullOrEmpty(protocol) || String.IsNullOrEmpty(dlc)) return false;
            if (protocol != Protocol || (dlc != "0" && dlc != "1"))
                throw new IOException("Peer uses an incompatible Quiver protocol or content declaration.");
            string hostDlc = SteamMatchmaking.GetLobbyData(lobby, "qv_darkworld");
            if (hostDlc != (IsHost ? (localDlc ? "1" : "0") : dlc))
                throw new IOException("Host content metadata changed unexpectedly.");
            bool commonDlc = localDlc && dlc == "1";
            if (ready && BothDlc != commonDlc) throw new IOException("Peer content changed during the session.");
            BothDlc = commonDlc;
            ready = true;
            return true;
        }

        private static bool IsFriend(CSteamID id)
        { return SteamFriends.GetFriendRelationship(id) == EFriendRelationship.k_EFriendRelationshipFriend; }

        private void Fail(string message)
        { if (failure == null) { failure = message; Console.Error.WriteLine("Quiver: " + message); } }

        private void ThrowIfFailed()
        {
            if (disposed) throw new ObjectDisposedException("Lobby");
            if (failure != null) throw new IOException(failure);
        }

        private void Wait(Func<bool> condition, int milliseconds, string action)
        {
            long until = clock.ElapsedMilliseconds + milliseconds;
            while (true)
            {
                SteamAPI.RunCallbacks();
                ThrowIfFailed();
                if (condition()) return;
                CheckCancel();
                if (clock.ElapsedMilliseconds >= until) throw new TimeoutException("Timed out " + action + ". Retry with both players ready.");
                Thread.Sleep(20);
            }
        }

        internal static void CheckCancel()
        {
            if (Console.IsInputRedirected) return;
            while (Console.KeyAvailable)
                if (Console.ReadKey(true).Key == ConsoleKey.Escape) throw new OperationCanceledException("Quiver setup canceled.");
        }

        private string ReadLine(string prompt, int milliseconds, Func<bool> completed = null)
        {
            Console.Write(prompt);
            StringBuilder text = new StringBuilder();
            long until = clock.ElapsedMilliseconds + milliseconds;
            while (true)
            {
                SteamAPI.RunCallbacks();
                ThrowIfFailed();
                if (completed != null && completed()) { Console.WriteLine(); return ""; }
                if (clock.ElapsedMilliseconds >= until) throw new TimeoutException("No setup choice received. Run the launcher again when ready.");
                if (!Console.KeyAvailable) { Thread.Sleep(20); continue; }
                ConsoleKeyInfo key = Console.ReadKey(true);
                if (key.Key == ConsoleKey.Escape) throw new OperationCanceledException("Quiver setup canceled.");
                if (key.Key == ConsoleKey.Enter) { Console.WriteLine(); return text.ToString(); }
                if (key.Key == ConsoleKey.Backspace)
                { if (text.Length > 0) { text.Length--; Console.Write("\b \b"); } }
                else if (!char.IsControl(key.KeyChar) && text.Length < 80) { text.Append(key.KeyChar); Console.Write(key.KeyChar); }
            }
        }

        public void Send(byte[] data)
        { SendOnChannel(data, Channel, MaxPayload, EP2PSend.k_EP2PSendReliable); }

        public void SendFrame(byte[] data)
        { SendOnChannel(data, FrameChannel, MaxFramePayload, EP2PSend.k_EP2PSendUnreliable); }

        private void SendOnChannel(byte[] data, int channel, int maxPayload, EP2PSend sendType)
        {
            ThrowIfFailed();
            if (!ready) throw new InvalidOperationException("Lobby is not ready.");
            try { SendPacket(peer, lobby.m_SteamID, data, channel, maxPayload, sendType); }
            catch (IOException error) { Fail(error.Message); ThrowIfFailed(); }
        }

        public byte[] Poll()
        { return PollOnChannel(Channel, MaxPayload); }

        public byte[] PollFrame()
        { return PollOnChannel(FrameChannel, MaxFramePayload); }

        private byte[] PollOnChannel(int channel, int maxPayload)
        {
            ThrowIfFailed();
            SteamAPI.RunCallbacks();
            ThrowIfFailed();
            if (clock.ElapsedMilliseconds >= nextCheck)
            {
                nextCheck = clock.ElapsedMilliseconds + 500;
                if (!SteamUser.BLoggedOn()) Fail("Steam went offline.");
                else if (!CheckReady()) Fail("Peer metadata is no longer available.");
                ThrowIfFailed();
            }
            try { return ReadPacket(peer, lobby.m_SteamID, channel, maxPayload); }
            catch (IOException error) { Fail(error.Message); ThrowIfFailed(); return null; }
        }

        private static void SendPacket(CSteamID target, ulong lobbyId, byte[] data,
            int channel, int maxPayload, EP2PSend sendType)
        {
            byte[] packet = EncodePacket(lobbyId, data, maxPayload);
            if (!SteamNetworking.SendP2PPacket(target, packet, (uint)packet.Length, sendType, channel))
                throw new IOException("Steam could not queue a P2P packet on channel " + channel + ".");
        }

        private static byte[] ReadPacket(CSteamID expectedPeer, ulong lobbyId, int channel, int maxPayload)
        {
            uint size;
            if (!SteamNetworking.IsP2PPacketAvailable(out size, channel)) return null;
            if (size < 9 || size > maxPayload + 8)
                throw new IOException("Rejected an invalid or oversized P2P packet on channel " + channel + ".");
            byte[] packet = new byte[(int)size];
            uint read;
            CSteamID sender;
            if (!SteamNetworking.ReadP2PPacket(packet, size, out read, out sender, channel))
                throw new IOException("Steam could not read the queued P2P packet on channel " + channel + ".");
            if (sender != expectedPeer) { SteamNetworking.CloseP2PSessionWithUser(sender); return null; }
            if (read != size) return null;
            return DecodePacket(lobbyId, packet, maxPayload);
        }

        public string RouteStats()
        {
            const string unavailable = "route=unavailable queued=unavailable";
            if (disposed || !ready || peer.m_SteamID == 0) return unavailable;
            try
            {
                P2PSessionState_t state;
                if (!SteamNetworking.GetP2PSessionState(peer, out state)) return unavailable;
                string route = state.m_bConnectionActive == 0 ? "unavailable" :
                    (state.m_bUsingRelay != 0 ? "relay" : "direct");
                return "route=" + route + " queued=" + state.m_nPacketsQueuedForSend.ToString(CultureInfo.InvariantCulture);
            }
            catch { return unavailable; }
        }

        // Pure framing functions also permit offline boundary checks without starting Steam.
        internal static byte[] EncodePacket(ulong lobbyId, byte[] data)
        { return EncodePacket(lobbyId, data, MaxPayload); }

        private static byte[] EncodePacket(ulong lobbyId, byte[] data, int maxPayload)
        {
            if (data == null || data.Length == 0 || data.Length > maxPayload)
                throw new ArgumentException("Payload must contain 1 to " + maxPayload + " bytes.", "data");
            byte[] packet = new byte[data.Length + 8];
            Buffer.BlockCopy(BitConverter.GetBytes(lobbyId), 0, packet, 0, 8);
            Buffer.BlockCopy(data, 0, packet, 8, data.Length);
            return packet;
        }

        internal static byte[] DecodePacket(ulong lobbyId, byte[] packet)
        { return DecodePacket(lobbyId, packet, MaxPayload); }

        private static byte[] DecodePacket(ulong lobbyId, byte[] packet, int maxPayload)
        {
            if (packet == null || packet.Length < 9 || packet.Length > maxPayload + 8 ||
                BitConverter.ToUInt64(packet, 0) != lobbyId) return null;
            byte[] data = new byte[packet.Length - 8];
            Buffer.BlockCopy(packet, 8, data, 0, data.Length);
            return data;
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            // v7 callbacks expose Unregister/Cancel rather than IDisposable.
            if (invite != null) invite.Unregister();
            if (members != null) members.Unregister();
            if (session != null) session.Unregister();
            if (sessionFail != null) sessionFail.Unregister();
            if (created != null) created.Cancel();
            if (joined != null) joined.Cancel();
            if (peer.m_SteamID != 0)
            {
                SteamNetworking.CloseP2PChannelWithUser(peer, Channel);
                SteamNetworking.CloseP2PChannelWithUser(peer, FrameChannel);
            }
            if (entered && lobby.m_SteamID != 0) SteamMatchmaking.LeaveLobby(lobby);
            ready = false;
        }
    }
}
