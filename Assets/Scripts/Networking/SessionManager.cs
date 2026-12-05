using System;
using System.Text;
using FMOD.Studio;
using FMODUnity;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MultiplayerGame.Networking
{
    /// <summary>
    /// Host-authoritative session manager that tracks connected players,
    /// ready states, lobby metadata, and coordinates match transitions.
    /// </summary>
    public class SessionManager : NetworkBehaviour
    {
        public static SessionManager Instance { get; private set; }

        [Header("Scene Configuration")]
        [SerializeField] private string gameplaySceneName = "SampleScene";

        [Header("Music (FMOD)")]
        [SerializeField] private EventReference serverMusic;
        [Tooltip("Odznaczone: gra od razu po dołączeniu do serwera. Zaznaczone: dopiero po kliknięciu Start przez hosta.")]
        [SerializeField] private bool waitForMatchStart = false;

        // Host-authoritative synchronized lobby name
        private readonly NetworkVariable<FixedString64Bytes> lobbyName = new NetworkVariable<FixedString64Bytes>(
            new FixedString64Bytes("Multiplayer Game"),
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        // Host-authoritative synchronized list of players in the current session
        private readonly NetworkList<PlayerData> players = new NetworkList<PlayerData>(
            new System.Collections.Generic.List<PlayerData>(),
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        public NetworkList<PlayerData> Players => players;
        public string CurrentLobbyName => lobbyName.Value.ToString();
        public bool IsMatchStarted { get; private set; } = false;

        public event Action OnPlayersChanged;
        public event Action<bool> OnAllPlayersReadyStatusChanged;
        public event Action OnMatchStarted;
        public event Action OnGameplayBegan;
        public event Action OnReturnedToLobby;

        [Header("Match Start")]
        [SerializeField] private bool loadSceneOnMatchStart;

        private EventInstance musicInstance;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);
        }

        public override void OnNetworkSpawn()
        {
            players.OnListChanged += HandlePlayersListChanged;
            IsMatchStarted = false;

            if (IsServer)
            {
                NetworkManager.Singleton.OnClientConnectedCallback += HandleServerClientConnected;
                NetworkManager.Singleton.OnClientDisconnectCallback += HandleServerClientDisconnected;

                // Register host player
                RegisterPlayer(NetworkManager.Singleton.LocalClientId, isHost: true);
            }
            else
            {
                // Request server to set client's display name
                string localName = PlayerPrefs.GetString("Multiplayer_PlayerName", $"Player_{NetworkManager.Singleton.LocalClientId}");
                UpdateLocalPlayerDisplayName(localName);
            }

            if (!waitForMatchStart)
            {
                StartServerMusic();
            }
        }

        public override void OnNetworkDespawn()
        {
            players.OnListChanged -= HandlePlayersListChanged;
            IsMatchStarted = false;
            StopServerMusic(false);

            if (IsServer && NetworkManager.Singleton != null)
            {
                NetworkManager.Singleton.OnClientConnectedCallback -= HandleServerClientConnected;
                NetworkManager.Singleton.OnClientDisconnectCallback -= HandleServerClientDisconnected;
            }
        }

        public override void OnDestroy()
        {
            StopServerMusic(true);
            base.OnDestroy();
        }

        private void StartServerMusic()
        {
            if (serverMusic.IsNull || musicInstance.isValid())
            {
                return;
            }

            musicInstance = RuntimeManager.CreateInstance(serverMusic);
            musicInstance.start();
        }

        private void StopServerMusic(bool immediate)
        {
            if (!musicInstance.isValid())
            {
                return;
            }

            musicInstance.stop(immediate
                ? FMOD.Studio.STOP_MODE.IMMEDIATE
                : FMOD.Studio.STOP_MODE.ALLOWFADEOUT);
            musicInstance.release();
            musicInstance.clearHandle();
        }

        public void SetLobbyName(string name)
        {
            if (IsServer && !string.IsNullOrEmpty(name))
            {
                lobbyName.Value = new FixedString64Bytes(name);
            }
        }

        private void HandleServerClientConnected(ulong clientId)
        {
            if (!IsServer) return;
            RegisterPlayer(clientId, isHost: clientId == NetworkManager.ServerClientId);
        }

        private void HandleServerClientDisconnected(ulong clientId)
        {
            if (!IsServer) return;
            UnregisterPlayer(clientId);
        }

        private void RegisterPlayer(ulong clientId, bool isHost)
        {
            // Avoid duplicate registrations
            for (int i = 0; i < players.Count; i++)
            {
                if (players[i].ClientId == clientId)
                {
                    return;
                }
            }

            string playerName = $"Player_{clientId}";
            if (isHost)
            {
                playerName = PlayerPrefs.GetString("Multiplayer_PlayerName", "Host");
                if (NetworkBootstrap.Instance != null && !string.IsNullOrEmpty(NetworkBootstrap.Instance.LocalPlayerName))
                {
                    playerName = NetworkBootstrap.Instance.LocalPlayerName;
                }
            }
            else if (NetworkBootstrap.Instance != null
                     && NetworkBootstrap.Instance.TryConsumeApprovedConnectionName(clientId, out string approvedName))
            {
                playerName = approvedName;
            }

            byte teamSlot = isHost ? (byte)0 : (byte)1;
            PlayerData newPlayer = new PlayerData(clientId, playerName, isReady: isHost, isHost: isHost, teamSlot: teamSlot);
            players.Add(newPlayer);
            Debug.Log($"[SessionManager] Registered player: {newPlayer}");

            // Update LAN discovery player count if broadcasting
            if (LANDiscoveryManager.Instance != null && LANDiscoveryManager.Instance.IsBroadcasting)
            {
                LANDiscoveryManager.Instance.UpdatePlayerCount(players.Count);
            }
        }

        private void UnregisterPlayer(ulong clientId)
        {
            for (int i = 0; i < players.Count; i++)
            {
                if (players[i].ClientId == clientId)
                {
                    Debug.Log($"[SessionManager] Unregistered player: {players[i]}");
                    players.RemoveAt(i);
                    break;
                }
            }

            if (LANDiscoveryManager.Instance != null && LANDiscoveryManager.Instance.IsBroadcasting)
            {
                LANDiscoveryManager.Instance.UpdatePlayerCount(players.Count);
            }
        }

        private void HandlePlayersListChanged(NetworkListEvent<PlayerData> changeEvent)
        {
            OnPlayersChanged?.Invoke();
            OnAllPlayersReadyStatusChanged?.Invoke(AreAllPlayersReady());
        }

        /// <summary>
        /// Request to update player's display name from client to host.
        /// </summary>
        public void UpdateLocalPlayerDisplayName(string newName)
        {
            if (string.IsNullOrWhiteSpace(newName) || NetworkManager.Singleton == null)
            {
                return;
            }

            string trimmed = newName.Trim();
            if (IsServer)
            {
                ApplyPlayerName(NetworkManager.Singleton.LocalClientId, trimmed);
            }
            else
            {
                SetPlayerNameRpc(trimmed);
            }
        }

        [Rpc(SendTo.Server)]
        private void SetPlayerNameRpc(string newName, RpcParams rpcParams = default)
        {
            if (string.IsNullOrWhiteSpace(newName))
            {
                return;
            }

            ApplyPlayerName(rpcParams.Receive.SenderClientId, newName);
        }

        private void ApplyPlayerName(ulong clientId, string newName)
        {
            if (!IsServer || string.IsNullOrWhiteSpace(newName))
            {
                return;
            }

            for (int i = 0; i < players.Count; i++)
            {
                if (players[i].ClientId != clientId)
                {
                    continue;
                }

                PlayerData updated = players[i];
                updated.PlayerName = new FixedString64Bytes(newName.Trim());
                players[i] = updated;
                Debug.Log($"[SessionManager] Updated name for client {clientId}: {updated.PlayerName}");
                return;
            }
        }

        public void UpdateLocalTeamPreference(byte teamSlot)
        {
            if (NetworkManager.Singleton == null)
            {
                return;
            }

            byte normalized = (byte)(teamSlot > 0 ? 1 : 0);
            if (IsServer)
            {
                ApplyTeamPreference(NetworkManager.Singleton.LocalClientId, normalized);
            }
            else
            {
                SetPreferredTeamSlotRpc(normalized);
            }
        }

        [Rpc(SendTo.Server)]
        private void SetPreferredTeamSlotRpc(byte teamSlot, RpcParams rpcParams = default)
        {
            ApplyTeamPreference(rpcParams.Receive.SenderClientId, (byte)(teamSlot > 0 ? 1 : 0));
        }

        /// <summary>
        /// Guarantees two lobby players never share a team slot before rooftop spawn.
        /// </summary>
        public void EnsureDistinctTeamSlotsBeforeMatch()
        {
            if (!IsServer || players.Count < 2 || NetworkManager.Singleton == null)
            {
                return;
            }

            if (players.Count == 2)
            {
                PlayerData a = players[0];
                PlayerData b = players[1];

                if (a.TeamSlot == b.TeamSlot)
                {
                    ulong hostId = NetworkManager.ServerClientId;
                    if (a.ClientId == hostId)
                    {
                        a.TeamSlot = 0;
                        b.TeamSlot = 1;
                    }
                    else if (b.ClientId == hostId)
                    {
                        b.TeamSlot = 0;
                        a.TeamSlot = 1;
                    }
                    else
                    {
                        a.TeamSlot = 0;
                        b.TeamSlot = 1;
                    }

                    players[0] = a;
                    players[1] = b;
                    Debug.LogWarning("[SessionManager] Both players had the same team slot; forced host/client split (Blue/Red).");
                }

                return;
            }

            for (int i = 0; i < players.Count; i++)
            {
                PlayerData player = players[i];
                if (player.TeamSlot > 1)
                {
                    player.TeamSlot = player.IsHost ? (byte)0 : (byte)1;
                    players[i] = player;
                }
            }
        }

        private void ApplyTeamPreference(ulong clientId, byte requestedSlot)
        {
            if (!IsServer)
            {
                return;
            }

            requestedSlot = (byte)(requestedSlot > 0 ? 1 : 0);

            if (players.Count == 2)
            {
                for (int i = 0; i < players.Count; i++)
                {
                    PlayerData player = players[i];
                    player.TeamSlot = player.ClientId == clientId ? requestedSlot : (byte)(1 - requestedSlot);
                    players[i] = player;
                }

                Debug.Log($"[SessionManager] Team prefs updated. Requested slot {requestedSlot} for client {clientId}.");
                return;
            }

            for (int i = 0; i < players.Count; i++)
            {
                if (players[i].ClientId != clientId)
                {
                    continue;
                }

                PlayerData solo = players[i];
                solo.TeamSlot = requestedSlot;
                players[i] = solo;
                return;
            }
        }

        /// <summary>
        /// Request to toggle or set ready state from a client.
        /// </summary>
        [Rpc(SendTo.Server)]
        public void SetReadyRpc(bool isReady, RpcParams rpcParams = default)
        {
            ulong senderClientId = rpcParams.Receive.SenderClientId;

            for (int i = 0; i < players.Count; i++)
            {
                if (players[i].ClientId == senderClientId)
                {
                    PlayerData updated = players[i];
                    updated.IsReady = isReady;
                    players[i] = updated;
                    Debug.Log($"[SessionManager] Updated ready state for client {senderClientId}: {isReady}");
                    return;
                }
            }
        }


        /// <summary>
        /// Checks whether all players in the session are marked ready.
        /// </summary>
        public bool AreAllPlayersReady()
        {
            if (players.Count == 0) return false;

            for (int i = 0; i < players.Count; i++)
            {
                if (!players[i].IsReady)
                {
                    return false;
                }
            }
            return true;
        }

        /// <summary>
        /// Checks if the local player is currently marked ready.
        /// </summary>
        public bool IsLocalPlayerReady()
        {
            if (NetworkManager.Singleton == null) return false;
            ulong localClientId = NetworkManager.Singleton.LocalClientId;

            for (int i = 0; i < players.Count; i++)
            {
                if (players[i].ClientId == localClientId)
                {
                    return players[i].IsReady;
                }
            }
            return false;
        }

        /// <summary>
        /// Host-only action to start match and trigger networked scene load.
        /// </summary>
        public void StartMatch()
        {
            if (!IsServer)
            {
                Debug.LogWarning("[SessionManager] Only the host can start the match.");
                return;
            }

            if (!AreAllPlayersReady())
            {
                Debug.LogWarning("[SessionManager] Cannot start match: Not all players are ready.");
                return;
            }

            var matchEnd = GetComponent<MultiplayerGame.Gameplay.MatchEndController>();
            matchEnd?.ResetMatchEndStateServer();

            IsMatchStarted = true;
            OnMatchStarted?.Invoke();

            // Stop public broadcast once game begins
            if (LANDiscoveryManager.Instance != null)
            {
                LANDiscoveryManager.Instance.StopBroadcasting();
            }

            BeginGameplayClientRpc();
        }

        /// <summary>
        /// Host-only: leave gameplay phase and return connected players to the ready lobby.
        /// </summary>
        public void ReturnToLobbyFromHost()
        {
            if (!IsServer)
            {
                return;
            }

            ResetReadyStatesForLobby();
            IsMatchStarted = false;

            var matchEnd = GetComponent<MultiplayerGame.Gameplay.MatchEndController>();
            matchEnd?.ResetMatchEndStateServer();

            ReturnToLobbyClientRpc();
        }

        private void ResetReadyStatesForLobby()
        {
            for (int i = 0; i < players.Count; i++)
            {
                PlayerData player = players[i];
                player.IsReady = player.IsHost;
                players[i] = player;
            }
        }

        [ClientRpc]
        private void ReturnToLobbyClientRpc()
        {
            IsMatchStarted = false;
            Debug.Log("[SessionManager] Returned to lobby.");
            OnReturnedToLobby?.Invoke();
        }

        [ClientRpc]
        private void BeginGameplayClientRpc()
        {
            IsMatchStarted = true;
            Debug.Log("[SessionManager] Gameplay began (in-scene).");
            OnGameplayBegan?.Invoke();

            if (waitForMatchStart)
            {
                StartServerMusic();
            }

            if (!IsServer)
            {
                return;
            }

            if (!loadSceneOnMatchStart)
            {
                return;
            }

            Debug.Log($"[SessionManager] Loading gameplay scene: {gameplaySceneName}");
            if (NetworkManager.Singleton.SceneManager != null)
            {
                NetworkManager.Singleton.SceneManager.LoadScene(gameplaySceneName, LoadSceneMode.Single);
            }
            else
            {
                SceneManager.LoadScene(gameplaySceneName, LoadSceneMode.Single);
            }
        }
    }
}