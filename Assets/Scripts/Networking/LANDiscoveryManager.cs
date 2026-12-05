using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace MultiplayerGame.Networking
{
    /// <summary>
    /// Information about a discovered multiplayer game session.
    /// </summary>
    public class DiscoveredServer
    {
        public string ServerId { get; set; }
        public string ServerName { get; set; }
        public string HostPlayerName { get; set; }
        public string ConnectionType { get; set; } // "Relay" or "DirectIP"
        public string Address { get; set; }       // Relay Join Code or IP address
        public ushort Port { get; set; }
        public int CurrentPlayers { get; set; }
        public int MaxPlayers { get; set; }
        public float LastSeenTime { get; set; }
    }

    /// <summary>
    /// Lightweight UDP broadcast discovery manager for local network & loopback discovery.
    /// Broadcasts active games and allows clients to browse available games in real time.
    /// </summary>
    public class LANDiscoveryManager : MonoBehaviour
    {
        public static LANDiscoveryManager Instance { get; private set; }

        private const int DiscoveryPort = 47777;
        private const string MagicHeader = "TD_LOBBY_V1";
        private const float TimeoutSeconds = 4.5f;

        private readonly struct IncomingBeacon
        {
            public readonly string Message;
            public readonly IPEndPoint RemoteEndPoint;

            public IncomingBeacon(string message, IPEndPoint remoteEndPoint)
            {
                Message = message;
                RemoteEndPoint = remoteEndPoint;
            }
        }

        private UdpClient broadcastClient;
        private UdpClient listenerClient;
        private CancellationTokenSource broadcastCts;
        private CancellationTokenSource listenerCts;

        private readonly ConcurrentDictionary<string, DiscoveredServer> activeServers = new ConcurrentDictionary<string, DiscoveredServer>();
        private readonly List<DiscoveredServer> cachedServerList = new List<DiscoveredServer>();
        private readonly ConcurrentQueue<IncomingBeacon> incomingBeacons = new ConcurrentQueue<IncomingBeacon>();

        private bool listChangedOnMainThread;

        public bool IsBroadcasting { get; private set; }
        public bool IsListening { get; private set; }
        public string LastListenerError { get; private set; }

        public event Action OnServerListUpdated;

        private string currentServerId = "";
        private string currentServerName = "Tower Defense Game";
        private string currentHostName = "Host";
        private string currentConnectionType = "DirectIP";
        private string currentAddress = "127.0.0.1";
        private ushort currentPort = 7777;
        private int currentPlayers = 1;
        private int maxPlayers = LobbyLimits.MaxPlayers;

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

        private void Update()
        {
            ProcessIncomingBeaconsOnMainThread();

            if (IsListening)
            {
                float now = Time.time;
                bool changed = false;

                foreach (var pair in activeServers)
                {
                    if (now - pair.Value.LastSeenTime > TimeoutSeconds)
                    {
                        activeServers.TryRemove(pair.Key, out _);
                        changed = true;
                    }
                }

                if (changed)
                {
                    UpdateCachedList();
                    NotifyListUpdated();
                }
            }

            if (listChangedOnMainThread)
            {
                listChangedOnMainThread = false;
                NotifyListUpdated();
            }
        }

        private void OnDestroy()
        {
            StopAll();
        }

        private void OnApplicationQuit()
        {
            StopAll();
        }

        public void StopAll()
        {
            StopBroadcasting();
            StopListening();
        }

        #region Broadcasting (Host)

        public void StartBroadcasting(string serverName, string hostName, string connectionType, string address, ushort port, int currentCount, int maxCount)
        {
            StopBroadcasting();

            currentServerId = Guid.NewGuid().ToString("N").Substring(0, 8);
            currentServerName = serverName;
            currentHostName = hostName;
            currentConnectionType = connectionType;
            currentAddress = address;
            currentPort = port;
            currentPlayers = currentCount;
            maxPlayers = maxCount;

            broadcastCts = new CancellationTokenSource();
            IsBroadcasting = true;

            try
            {
                broadcastClient = new UdpClient();
                broadcastClient.EnableBroadcast = true;
                broadcastClient.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                _ = BroadcastLoopAsync(broadcastCts.Token);
                Debug.Log($"[LANDiscovery] Started broadcasting session '{serverName}' (Type: {connectionType}, Addr: {address})");
            }
            catch (Exception ex)
            {
                Debug.LogError($"[LANDiscovery] Failed to initialize broadcast client: {ex.Message}");
                IsBroadcasting = false;
            }
        }

        public void UpdatePlayerCount(int count)
        {
            currentPlayers = count;
        }

        public void StopBroadcasting()
        {
            if (!IsBroadcasting)
            {
                return;
            }

            IsBroadcasting = false;
            if (broadcastCts != null)
            {
                broadcastCts.Cancel();
                broadcastCts.Dispose();
                broadcastCts = null;
            }

            if (broadcastClient != null)
            {
                try { broadcastClient.Close(); } catch { }
                broadcastClient = null;
            }

            Debug.Log("[LANDiscovery] Stopped broadcasting session.");
        }

        private async Task BroadcastLoopAsync(CancellationToken token)
        {
            while (!token.IsCancellationRequested && IsBroadcasting)
            {
                try
                {
                    string message = $"{MagicHeader}|{currentServerId}|{currentServerName}|{currentHostName}|{currentConnectionType}|{currentAddress}|{currentPort}|{currentPlayers}|{maxPlayers}";
                    byte[] data = Encoding.UTF8.GetBytes(message);
                    IReadOnlyList<IPEndPoint> targets = GetBroadcastEndpoints();

                    if (broadcastClient != null)
                    {
                        for (int i = 0; i < targets.Count; i++)
                        {
                            IPEndPoint target = targets[i];
                            try
                            {
                                await broadcastClient.SendAsync(data, data.Length, target);
                            }
                            catch (Exception sendEx)
                            {
                                Debug.LogWarning($"[LANDiscovery] Beacon send failed ({target}): {sendEx.Message}");
                            }
                        }
                    }
                }
                catch (ObjectDisposedException)
                {
                    break;
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[LANDiscovery] Broadcast error: {ex.Message}");
                }

                try
                {
                    await Task.Delay(1000, token);
                }
                catch (TaskCanceledException)
                {
                    break;
                }
            }
        }

        #endregion

        #region Listening (Client / Browser)

        public void StartListening()
        {
            StopListening();

            activeServers.Clear();
            cachedServerList.Clear();
            incomingBeacons.Clear();
            LastListenerError = null;
            listenerCts = new CancellationTokenSource();

            try
            {
                listenerClient = CreateSharedUdpSocket();
                IsListening = true;
                _ = ListenerLoopAsync(listenerCts.Token);
                Debug.Log($"[LANDiscovery] Started listening for active game sessions on port {DiscoveryPort}...");
            }
            catch (Exception ex)
            {
                LastListenerError = ex.Message;
                Debug.LogError($"[LANDiscovery] Failed to bind listener socket: {ex.Message}");
                IsListening = false;
            }
        }

        public void StopListening()
        {
            if (!IsListening && listenerClient == null)
            {
                return;
            }

            IsListening = false;
            if (listenerCts != null)
            {
                listenerCts.Cancel();
                listenerCts.Dispose();
                listenerCts = null;
            }

            if (listenerClient != null)
            {
                try { listenerClient.Close(); } catch { }
                listenerClient = null;
            }

            Debug.Log("[LANDiscovery] Stopped listening for sessions.");
        }

        public void ClearServers()
        {
            activeServers.Clear();
            UpdateCachedList();
            NotifyListUpdated();
        }

        private async Task ListenerLoopAsync(CancellationToken token)
        {
            while (!token.IsCancellationRequested && IsListening)
            {
                try
                {
                    if (listenerClient == null)
                    {
                        break;
                    }

                    UdpReceiveResult result = await listenerClient.ReceiveAsync();
                    string message = Encoding.UTF8.GetString(result.Buffer);
                    incomingBeacons.Enqueue(new IncomingBeacon(message, result.RemoteEndPoint));
                }
                catch (ObjectDisposedException)
                {
                    break;
                }
                catch (Exception ex)
                {
                    if (!token.IsCancellationRequested)
                    {
                        Debug.LogWarning($"[LANDiscovery] Listener receive error: {ex.Message}");
                    }
                }
            }
        }

        private void ProcessIncomingBeaconsOnMainThread()
        {
            while (incomingBeacons.TryDequeue(out IncomingBeacon beacon))
            {
                if (!TryParseBeacon(beacon.Message, beacon.RemoteEndPoint, out DiscoveredServer server))
                {
                    continue;
                }

                server.LastSeenTime = Time.time;
                activeServers[server.ServerId] = server;
                UpdateCachedList();
                listChangedOnMainThread = true;
            }
        }

        private static bool TryParseBeacon(string message, IPEndPoint remoteEndPoint, out DiscoveredServer server)
        {
            server = null;
            if (string.IsNullOrEmpty(message) || !message.StartsWith(MagicHeader, StringComparison.Ordinal))
            {
                return false;
            }

            string[] parts = message.Split('|');
            if (parts.Length < 9)
            {
                return false;
            }

            string serverId = parts[1];
            string serverName = parts[2];
            string hostName = parts[3];
            string connectionType = parts[4];
            string address = parts[5];
            ushort.TryParse(parts[6], out ushort port);
            int.TryParse(parts[7], out int currentCount);
            int.TryParse(parts[8], out int maxCount);

            if (connectionType == "DirectIP" && (address == "127.0.0.1" || address == "0.0.0.0"))
            {
                if (remoteEndPoint != null && !IPAddress.IsLoopback(remoteEndPoint.Address))
                {
                    address = remoteEndPoint.Address.ToString();
                }
            }

            server = new DiscoveredServer
            {
                ServerId = serverId,
                ServerName = serverName,
                HostPlayerName = hostName,
                ConnectionType = connectionType,
                Address = address,
                Port = port,
                CurrentPlayers = currentCount,
                MaxPlayers = maxCount,
            };

            return true;
        }

        private void UpdateCachedList()
        {
            cachedServerList.Clear();
            cachedServerList.AddRange(activeServers.Values);
        }

        private void NotifyListUpdated()
        {
            OnServerListUpdated?.Invoke();
        }

        public IReadOnlyList<DiscoveredServer> GetActiveServers()
        {
            return cachedServerList;
        }

        #endregion

        #region Network helpers

        public static string GetPreferredLanIPv4()
        {
            try
            {
                foreach (NetworkInterface networkInterface in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (networkInterface.OperationalStatus != OperationalStatus.Up)
                    {
                        continue;
                    }

                    if (networkInterface.NetworkInterfaceType == NetworkInterfaceType.Loopback)
                    {
                        continue;
                    }

                    IPInterfaceProperties properties = networkInterface.GetIPProperties();
                    foreach (UnicastIPAddressInformation address in properties.UnicastAddresses)
                    {
                        if (address.Address.AddressFamily != AddressFamily.InterNetwork)
                        {
                            continue;
                        }

                        if (IPAddress.IsLoopback(address.Address))
                        {
                            continue;
                        }

                        return address.Address.ToString();
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[LANDiscovery] Failed to resolve LAN IP: {ex.Message}");
            }

            return "127.0.0.1";
        }

        private static UdpClient CreateSharedUdpSocket()
        {
            Socket socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
            socket.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
            try
            {
                socket.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ExclusiveAddressUse, false);
            }
            catch (Exception)
            {
                // Not supported on all platforms; ReuseAddress alone is enough for most cases.
            }

            socket.Bind(new IPEndPoint(IPAddress.Any, DiscoveryPort));

            return new UdpClient { Client = socket };
        }

        private static IReadOnlyList<IPEndPoint> GetBroadcastEndpoints()
        {
            var endpoints = new List<IPEndPoint>
            {
                new IPEndPoint(IPAddress.Broadcast, DiscoveryPort),
                new IPEndPoint(IPAddress.Loopback, DiscoveryPort),
            };

            try
            {
                foreach (NetworkInterface networkInterface in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (networkInterface.OperationalStatus != OperationalStatus.Up)
                    {
                        continue;
                    }

                    if (networkInterface.NetworkInterfaceType == NetworkInterfaceType.Loopback)
                    {
                        continue;
                    }

                    foreach (UnicastIPAddressInformation address in networkInterface.GetIPProperties().UnicastAddresses)
                    {
                        if (address.Address.AddressFamily != AddressFamily.InterNetwork)
                        {
                            continue;
                        }

                        IPAddress directed = GetSubnetBroadcastAddress(address);
                        if (directed == null)
                        {
                            continue;
                        }

                        var directedEndpoint = new IPEndPoint(directed, DiscoveryPort);
                        if (!ContainsEndpoint(endpoints, directedEndpoint))
                        {
                            endpoints.Add(directedEndpoint);
                        }

                        var hostEndpoint = new IPEndPoint(address.Address, DiscoveryPort);
                        if (!IPAddress.IsLoopback(address.Address) && !ContainsEndpoint(endpoints, hostEndpoint))
                        {
                            endpoints.Add(hostEndpoint);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[LANDiscovery] Failed to enumerate broadcast endpoints: {ex.Message}");
            }

            return endpoints;
        }

        private static bool ContainsEndpoint(List<IPEndPoint> endpoints, IPEndPoint candidate)
        {
            for (int i = 0; i < endpoints.Count; i++)
            {
                IPEndPoint existing = endpoints[i];
                if (existing.Address.Equals(candidate.Address) && existing.Port == candidate.Port)
                {
                    return true;
                }
            }

            return false;
        }

        private static IPAddress GetSubnetBroadcastAddress(UnicastIPAddressInformation unicast)
        {
            IPAddress mask = unicast.IPv4Mask;
            if (mask == null)
            {
                return null;
            }

            byte[] ipBytes = unicast.Address.GetAddressBytes();
            byte[] maskBytes = mask.GetAddressBytes();
            if (ipBytes.Length != 4 || maskBytes.Length != 4)
            {
                return null;
            }

            var broadcastBytes = new byte[4];
            for (int i = 0; i < 4; i++)
            {
                broadcastBytes[i] = (byte)(ipBytes[i] | ~maskBytes[i]);
            }

            return new IPAddress(broadcastBytes);
        }

        #endregion
    }
}