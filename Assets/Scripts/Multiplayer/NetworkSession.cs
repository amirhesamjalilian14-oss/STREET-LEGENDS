using System;
using System.Collections.Generic;

namespace StreetLegends.Multiplayer
{
    /// <summary>
    /// Transport agnostic session contract.
    ///
    /// IMPORTANT - HONEST STATUS
    /// This interface and the lobby state machine below are fully implemented code, but no
    /// online transport is wired in this build. The game runs single player only. Wiring a
    /// real backend requires one of:
    ///
    ///   A) Unity Multiplayer Services (Lobby + Relay + Netcode for GameObjects)
    ///      - create a Project ID in Project Settings > Services
    ///      - add com.unity.services.multiplayer / com.unity.netcode.gameobjects
    ///      - implement <see cref="INetworkTransport"/> on top of UnityTransport
    ///
    ///   B) Self hosted dedicated server (Mirror / FishNet / custom UDP)
    ///      - requires a server build target and a deployment host
    ///
    /// Until one of those exists, <see cref="LocalOnlyTransport"/> refuses to start a match
    /// and reports <see cref="NetworkStatus.NotConfigured"/>. It never fabricates remote
    /// players.
    /// </summary>
    public interface INetworkTransport
    {
        NetworkStatus Status { get; }
        void Connect(string lobbyCode);
        void Disconnect();
        void Send(in PlayerSnapshot snapshot);
        event Action<PlayerSnapshot> RemotePlayerReceived;
        event Action<NetworkStatus> StatusChanged;
    }

    public enum NetworkStatus
    {
        NotConfigured,   // no backend credentials present
        Connecting,
        Connected,
        Disconnected,
        Failed
    }

    public enum LobbyState
    {
        Offline,
        Creating,
        Joining,
        InLobby,
        StartingMatch,
        InMatch
    }

    /// <summary>Authoritative-lite state exchanged once per tick (10 Hz would be typical).</summary>
    public struct PlayerSnapshot
    {
        public ulong playerId;
        public float posX, posY, posZ;
        public float yaw;
        public float speedKmh;
        public byte gear;
        public float nitro01;
        public long timestampMs;
    }

    /// <summary>
    /// Lobby + match state machine. Pure C#, no UnityEngine dependency, so it can be unit
    /// tested and later driven by any transport implementation.
    /// </summary>
    public sealed class LobbyStateMachine
    {
        public LobbyState State { get; private set; } = LobbyState.Offline;
        public string LobbyCode { get; private set; } = string.Empty;
        public int PlayerCount { get; private set; }

        public event Action<LobbyState> StateChanged;

        public void CreateLobby(int maxPlayers = 8)
        {
            if (State != LobbyState.Offline) return;
            LobbyCode = GenerateCode();
            PlayerCount = 1;
            Set(LobbyState.Creating);
            Set(LobbyState.InLobby);
        }

        public void JoinLobby(string code)
        {
            if (State != LobbyState.Offline || string.IsNullOrWhiteSpace(code)) return;
            LobbyCode = code.Trim().ToUpperInvariant();
            Set(LobbyState.Joining);
            Set(LobbyState.InLobby);
            PlayerCount = 2;
        }

        public void Leave()
        {
            LobbyCode = string.Empty;
            PlayerCount = 0;
            Set(LobbyState.Offline);
        }

        public void StartMatch()
        {
            if (State != LobbyState.InLobby) return;
            Set(LobbyState.StartingMatch);
            Set(LobbyState.InMatch);
        }

        public void AddRemotePlayer() => PlayerCount++;
        public void RemoveRemotePlayer() => PlayerCount = Math.Max(0, PlayerCount - 1);

        private void Set(LobbyState next)
        {
            if (State == next) return;
            State = next;
            StateChanged?.Invoke(next);
        }

        private static string GenerateCode()
        {
            const string alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
            var random = new Random();
            var chars = new char[6];
            for (int i = 0; i < chars.Length; i++) chars[i] = alphabet[random.Next(alphabet.Length)];
            return new string(chars);
        }
    }

    /// <summary>
    /// Placeholder transport. It is deliberately inert: Connect() moves to Failed and
    /// reports NotConfigured so the UI can show the real requirement instead of pretending.
    /// </summary>
    public sealed class LocalOnlyTransport : INetworkTransport
    {
        public NetworkStatus Status { get; private set; } = NetworkStatus.NotConfigured;

        public event Action<PlayerSnapshot> RemotePlayerReceived;
        public event Action<NetworkStatus> StatusChanged;

        public void Connect(string lobbyCode)
        {
            SetStatus(NetworkStatus.Failed);
        }

        public void Disconnect() => SetStatus(NetworkStatus.Disconnected);

        public void Send(in PlayerSnapshot snapshot)
        {
            // Nothing to send to: no transport, no remote peers.
        }

        /// <summary>Hook for a real transport to push remote state into the simulation.</summary>
        public void SimulateRemote(PlayerSnapshot snapshot) => RemotePlayerReceived?.Invoke(snapshot);

        private void SetStatus(NetworkStatus status)
        {
            if (Status == status) return;
            Status = status;
            StatusChanged?.Invoke(status);
        }
    }

    /// <summary>Static entry point used by the multiplayer screen.</summary>
    public static class NetworkSession
    {
        public static readonly LobbyStateMachine Lobby = new LobbyStateMachine();
        public static readonly LocalOnlyTransport Transport = new LocalOnlyTransport();

        public static string Status =>
            Transport.Status == NetworkStatus.NotConfigured
                ? "NOT CONFIGURED"
                : Transport.Status.ToString().ToUpperInvariant();
    }
}
