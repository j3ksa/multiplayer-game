using System.Collections.Generic;
using System.Text;
using MultiplayerGame.Gameplay;
using MultiplayerGame.Networking;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UIElements;

namespace MultiplayerGame.UI
{
    /// <summary>
    /// Connects the Age of Chess UI Toolkit screens (Assets/UI/AgeOfChess) to the existing game logic.
    /// The UI replaces the IMGUI fallbacks of <see cref="ConnectionHUD"/>, <see cref="LobbyUI"/> and
    /// <see cref="GameplayHUD"/>; those components keep doing all the networking work, this class only
    /// forwards UI events to them and feeds the UI with their data.
    /// The UI is spawned from the prefab Resources/AgeOfChessUI in every scene that contains a ConnectionHUD.
    /// If the prefab is missing, the old IMGUI keeps working.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public class AgeOfChessUIBridge : MonoBehaviour
    {
        private const string PrefabResource = "AgeOfChessUI";
        private const float ServerPollInterval = 0.5f;
        private const float HudRefreshInterval = 0.1f;

        private UIDocument document;
        private AgeOfChessUI ui;

        private ConnectionHUD connection;
        private LobbyUI lobby;
        private GameplayHUD hud;
        private SessionManager session;
        private bool uiWired;
        private bool lobbyWired;
        private bool hudWired;
        private bool sessionWired;

        private readonly List<DiscoveredServer> serverSnapshot = new List<DiscoveredServer>();
        private string serverSignature = "\u0001";
        private float nextServerPoll;
        private float nextHudRefresh;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void DisableDemoAutoAttach()
        {
            // In the game the UI is attached by this bridge (demoMode: false), not by the demo auto-attach.
            AgeOfChessUI.AutoAttach = false;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Spawn()
        {
            if (FindFirstObjectByType<AgeOfChessUIBridge>() != null || FindFirstObjectByType<ConnectionHUD>() == null)
            {
                return;
            }

            GameObject prefab = Resources.Load<GameObject>(PrefabResource);
            if (prefab == null)
            {
                Debug.LogWarning($"[AgeOfChessUI] Resources/{PrefabResource}.prefab not found; using the IMGUI fallback.");
                return;
            }

            Instantiate(prefab).name = "AgeOfChessUI";
        }

        private void Awake()
        {
            document = GetComponent<UIDocument>();
        }

        private void OnDestroy()
        {
            if (connection != null) connection.StatusChanged -= HandleConnectionStatus;
            if (lobby != null) lobby.StatusChanged -= HandleLobbyStatus;
            if (session != null) session.OnPlayersChanged -= RefreshLobby;
        }

        private void Update()
        {
            if (ui == null)
            {
                ui = AgeOfChessUI.Attach(document, false);
                if (ui == null)
                {
                    return;
                }
            }

            ResolveGameReferences();
            SyncScreens();
            PollServers();
        }

        #region Wiring

        private void ResolveGameReferences()
        {
            if (connection == null)
            {
                connection = ConnectionHUD.Instance;
            }

            if (connection != null && !uiWired)
            {
                uiWired = true;
                connection.UseExternalUI();
                connection.StatusChanged += HandleConnectionStatus;
                ui.SetPlayerName(connection.PlayerName);

                ui.HostRequested += (name, relay, port) => connection.HostGame(name, relay, port);
                ui.JoinCodeRequested += code => connection.JoinWithCode(code);
                ui.JoinDirectRequested += (ip, port) => connection.JoinDirect(ip, port);
                ui.JoinServerRequested += HandleJoinServer;
                ui.RefreshRequested += () => connection.OnRefreshServerListClicked();
                ui.PlayerNameChanged += name => connection.OnPlayerNameInputChanged(name);
            }

            if (lobby == null)
            {
                lobby = LobbyUI.Instance;
            }

            if (lobby != null && !lobbyWired)
            {
                lobbyWired = true;
                lobby.UseExternalUI();
                lobby.StatusChanged += HandleLobbyStatus;

                ui.ReadyToggled += () => lobby.OnToggleReadyClicked();
                ui.StartRequested += () => lobby.OnStartMatchClicked();
                ui.LeaveRequested += () => lobby.LeaveLobby();
            }

            if (hud == null)
            {
                hud = FindFirstObjectByType<GameplayHUD>();
            }

            if (hud != null && !hudWired)
            {
                hudWired = true;
                hud.UseExternalUI();
            }

            if (session == null)
            {
                session = SessionManager.Instance;
            }

            if (session != null && !sessionWired)
            {
                sessionWired = true;
                session.OnPlayersChanged += RefreshLobby;
                session.OnAllPlayersReadyStatusChanged += HandleAllReadyChanged;
            }
        }

        private void HandleConnectionStatus(string message)
        {
            ui?.SetStatus(message);
        }

        private void HandleLobbyStatus(string message)
        {
            ui?.SetLobbyStatus(message);
        }

        private void HandleAllReadyChanged(bool allReady)
        {
            RefreshLobby();
        }

        private void HandleJoinServer(int index)
        {
            if (connection != null && index >= 0 && index < serverSnapshot.Count)
            {
                connection.JoinServer(serverSnapshot[index]);
            }
        }

        #endregion

        #region Screen synchronisation

        private void SyncScreens()
        {
            NetworkManager network = NetworkManager.Singleton;
            bool online = network != null && (network.IsClient || network.IsServer);
            bool matchStarted = online && session != null && session.IsMatchStarted;

            if (matchStarted)
            {
                if (ui.Current != AoCScreen.Hud)
                {
                    ui.ShowHud();
                }

                if (Time.unscaledTime >= nextHudRefresh)
                {
                    nextHudRefresh = Time.unscaledTime + HudRefreshInterval;
                    RefreshHud();
                }

                return;
            }

            if (online)
            {
                if (ui.Current != AoCScreen.Lobby)
                {
                    ui.ShowScreen(AoCScreen.Lobby);
                    RefreshLobby();
                }

                return;
            }

            // Offline again (left the lobby, host closed, connection failed): back to the connection menu.
            if (ui.Current == AoCScreen.Lobby || ui.Current == AoCScreen.Hud || ui.Current == AoCScreen.End)
            {
                ui.ShowScreen(AoCScreen.Menu);
            }
        }

        private void RefreshLobby()
        {
            if (ui == null || lobby == null)
            {
                return;
            }

            NetworkManager network = NetworkManager.Singleton;
            var players = new List<AoCPlayerInfo>();
            bool isHost = network != null && network.IsHost;
            bool isLocalReady = false;
            bool allReady = false;
            string title = "Game Lobby";

            if (session != null && network != null)
            {
                if (!string.IsNullOrEmpty(session.CurrentLobbyName))
                {
                    title = session.CurrentLobbyName;
                }

                ulong localId = network.LocalClientId;
                for (int i = 0; i < session.Players.Count; i++)
                {
                    PlayerData p = session.Players[i];
                    players.Add(new AoCPlayerInfo
                    {
                        Name = p.PlayerName.ToString(),
                        IsHost = p.IsHost,
                        IsReady = p.IsReady,
                        IsLocal = p.ClientId == localId,
                        TeamColor = NetworkPlayerPresentation.GetTeamColor(i)
                    });
                }

                isLocalReady = session.IsLocalPlayerReady();
                allReady = session.AreAllPlayersReady();
            }

            ui.SetLobby(title, lobby.ConnectionModeInfo, lobby.ActiveJoinCode, players, LobbyLimits.MaxPlayers,
                isHost, isLocalReady, allReady);
        }

        private void RefreshHud()
        {
            int castle = GameplayHUD.ResolveLocalCastleIndex();
            int current = 0;
            int max = 100;
            if (CastleHealthManager.Instance != null)
            {
                current = CastleHealthManager.Instance.GetCastleHealth(castle);
                max = CastleHealthManager.Instance.MaxCastleHealth;
            }

            WaveSpawner waves = hud != null ? hud.WaveSpawner : null;
            int wave = waves != null ? waves.CurrentWaveDisplay : 0;
            int total = waves != null ? waves.TotalWaves : 0;
            int threats = 0;
            int perTeam = 0;
            if (waves != null && wave > 0)
            {
                int attackerSlot = MinionWaveUtility.GetAttackerTeamSlot(castle);
                threats = MinionWaveUtility.CountLivingMinions(attackerSlot);
                perTeam = waves.GetEnemiesPerTeamForWave(wave - 1);
            }

            var info = new AoCHudInfo
            {
                CastleLabel = castle == 0 ? "Blue Castle" : "Red Castle",
                TeamColor = NetworkPlayerPresentation.GetTeamColor(castle),
                CastleHp = current,
                CastleMaxHp = max,
                Wave = wave,
                TotalWaves = total,
                Threats = threats,
                PerTeam = perTeam
            };

            PlayerWeapon weapon = GameplayHUD.ResolveLocalPlayerWeapon();
            if (weapon != null)
            {
                info.HasBow = true;
                info.Coins = weapon.Coins;
                info.BowLine = $"Bow Lv.{weapon.BowLevel}{(weapon.IsMaxBowLevel ? " (MAX)" : string.Empty)} | DMG: {weapon.CurrentMinDamage}-{weapon.CurrentMaxDamage}";
                info.UpgradeLine = weapon.IsMaxBowLevel ? string.Empty : $"[E] Upgrade Bow ({weapon.NextUpgradeCost} coins)";
                info.CanAffordUpgrade = weapon.CanAffordUpgrade;
            }

            ui.SetHud(info);
            ui.SetCrosshair(GameplayHUD.IsLocalPlayerSpawned());
        }

        #endregion

        #region Server list

        // The discovery list changes on every broadcast; poll and rebuild the UI list only when its content changes,
        // so the selected row does not reset every second.
        private void PollServers()
        {
            if (Time.unscaledTime < nextServerPoll || LANDiscoveryManager.Instance == null)
            {
                return;
            }

            nextServerPoll = Time.unscaledTime + ServerPollInterval;

            IReadOnlyList<DiscoveredServer> servers = LANDiscoveryManager.Instance.GetActiveServers();
            var signature = new StringBuilder();
            for (int i = 0; i < servers.Count; i++)
            {
                DiscoveredServer s = servers[i];
                signature.Append(s.ServerName).Append('|').Append(s.HostPlayerName).Append('|').Append(s.ConnectionType)
                    .Append('|').Append(s.Address).Append('|').Append(s.Port).Append('|').Append(s.CurrentPlayers)
                    .Append('/').Append(s.MaxPlayers).Append('\n');
            }

            string text = signature.ToString();
            if (text == serverSignature)
            {
                return;
            }

            serverSignature = text;
            serverSnapshot.Clear();
            var list = new List<AoCServerInfo>(servers.Count);
            for (int i = 0; i < servers.Count; i++)
            {
                DiscoveredServer s = servers[i];
                serverSnapshot.Add(s);
                list.Add(new AoCServerInfo
                {
                    Name = s.ServerName,
                    Host = s.HostPlayerName,
                    ConnectionType = s.ConnectionType,
                    Players = s.CurrentPlayers,
                    MaxPlayers = s.MaxPlayers
                });
            }

            ui.SetServers(list);
        }

        #endregion
    }
}
