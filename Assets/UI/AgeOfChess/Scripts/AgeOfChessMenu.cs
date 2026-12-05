using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

// Age of Chess UI: nawigacja miedzy ekranami z AgeOfChess.uxml + API dla gry.
//
// Ekrany: Title -> Menu (lista serwerow, Back / Connect) -> Host / Direct -> Lobby -> Hud -> End, oraz Settings.
// Kontroler sam sie podpina po wczytaniu sceny z UIDocument (jak wczesniej), nie trzeba dodawac komponentu.
//
// DemoMode = true (projekt podgladowy): UI dziala samodzielnie na danych przykladowych, jest pasek F1.
// W grze UI tworzy AgeOfChessUIBridge (Assets/Scripts/UI): wywoluje Attach(document, demoMode: false), podpina
// zdarzenia (HostRequested, JoinCodeRequested, ReadyToggled, StartRequested...) pod ConnectionHUD / LobbyUI
// i wola SetServers / SetLobby / SetHud / ShowEnd z danymi z gry.

public enum AoCScreen { Title, Menu, Host, Direct, Lobby, Hud, End, Settings }

public struct AoCServerInfo
{
    public string Name;
    public string Host;
    public string ConnectionType;
    public int Players;
    public int MaxPlayers;
}

public struct AoCPlayerInfo
{
    public string Name;
    public bool IsHost;
    public bool IsReady;
    public bool IsLocal;
    public Color TeamColor;
}

public struct AoCHudInfo
{
    public bool HasBow;              // false = linie lucznika ukryte
    public int Coins;
    public string BowLine;           // np. "Bow Lv.2 | DMG: 12-18"
    public string UpgradeLine;       // np. "[E] Upgrade Bow (50 coins)"; pusta = ukryta
    public bool CanAffordUpgrade;
    public string CastleLabel;
    public Color TeamColor;
    public int CastleHp;
    public int CastleMaxHp;
    public int Wave;
    public int TotalWaves;
    public int Threats;
    public int PerTeam;
}

public class AgeOfChessUI
{
    public static AgeOfChessUI Instance { get; private set; }
    public static event Action<AgeOfChessUI> Created;

    // Ustawienia zapisane lokalnie (PlayerPrefs). Gra moze je odczytac.
    public static float MasterVolume => PlayerPrefs.GetFloat("aoc.vol.master", 0.8f);
    public static float MusicVolume => PlayerPrefs.GetFloat("aoc.vol.music", 0.8f);
    public static float SfxVolume => PlayerPrefs.GetFloat("aoc.vol.sfx", 0.8f);
    public static float MouseSensitivity => PlayerPrefs.GetFloat("aoc.mouse", 1f);

    // Gra wylacza automatyczne podpinanie (robi to AgeOfChessUIBridge przez Attach).
    public static bool AutoAttach = true;

    public bool DemoMode = true;
    public AoCScreen Current { get; private set; } = AoCScreen.Title;

    // --- zdarzenia z UI do gry ---
    public event Action PlayRequested;
    public event Action RefreshRequested;
    public event Action<int> JoinServerRequested;                 // indeks z listy przekazanej do SetServers
    public event Action<string, bool, ushort> HostRequested;      // nazwa lobby, true = Relay / false = Direct IP, port
    public event Action<string> JoinCodeRequested;
    public event Action<string, ushort> JoinDirectRequested;
    public event Action<string> PlayerNameChanged;
    public event Action CopyCodeRequested;
    public event Action ReadyToggled;
    public event Action StartRequested;
    public event Action LeaveRequested;
    public event Action ReturnToLobbyRequested;
    public event Action MainMenuRequested;

    readonly VisualElement root;
    readonly VisualElement rootStyled;
    readonly Dictionary<AoCScreen, VisualElement> screens = new Dictionary<AoCScreen, VisualElement>();
    readonly List<Button> serverRows = new List<Button>();
    readonly List<AoCServerInfo> serverData = new List<AoCServerInfo>();
    int selectedServer = -1;
    AoCScreen previousScreen = AoCScreen.Title;
    bool hostRelay = true;
    bool demoHost = true;
    bool demoReady;
    string demoTitle = "Demo Lobby";
    string demoMode = "Online";
    string demoCode = "";
    VisualElement devBar;

    static readonly Color BlueTeam = new Color(0.29f, 0.55f, 1f);
    static readonly Color RedTeam = new Color(0.9f, 0.33f, 0.29f);

    // ---------- start ----------

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Init()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (!AutoAttach)
            return;
        foreach (var document in UnityEngine.Object.FindObjectsByType<UIDocument>(FindObjectsSortMode.None))
            Attach(document, true);
    }

    // Podpina kontroler pod UIDocument z AgeOfChess.uxml. Drugie wywolanie dla tego samego drzewa zwraca istniejacy kontroler.
    public static AgeOfChessUI Attach(UIDocument document, bool demoMode)
    {
        var rootElement = document != null ? document.rootVisualElement : null;
        if (rootElement == null || rootElement.Q("screen-menu") == null)
            return null;
        if (Instance != null && Instance.root == rootElement)
            return Instance;
        Instance = new AgeOfChessUI(rootElement, demoMode);
        Created?.Invoke(Instance);
        return Instance;
    }

    AgeOfChessUI(VisualElement rootElement, bool demoMode)
    {
        DemoMode = demoMode;
        root = rootElement;
        rootStyled = root.Q("root") ?? root;
        screens[AoCScreen.Title] = root.Q("screen-title");
        screens[AoCScreen.Menu] = root.Q("screen-menu");
        screens[AoCScreen.Host] = root.Q("screen-host");
        screens[AoCScreen.Direct] = root.Q("screen-direct");
        screens[AoCScreen.Lobby] = root.Q("screen-lobby");
        screens[AoCScreen.Hud] = root.Q("screen-hud");
        screens[AoCScreen.End] = root.Q("screen-end");
        screens[AoCScreen.Settings] = root.Q("screen-settings");

        BindTitle();
        BindMenu();
        BindHost();
        BindDirect();
        BindLobby();
        BindEnd();
        BindSettings();
        if (DemoMode)
            BuildDevBar();

        ShowScreen(AoCScreen.Title);
        if (DemoMode)
            LoadDemoServers();
    }

    // ---------- nawigacja ----------

    public void ShowScreen(AoCScreen screen)
    {
        if (screen != Current)
            previousScreen = Current;
        Current = screen;
        foreach (var pair in screens)
        {
            if (pair.Value != null)
                pair.Value.EnableInClassList("aoc-hidden", pair.Key != screen);
        }

        var inGame = screen == AoCScreen.Hud;
        rootStyled.EnableInClassList("aoc-ingame", inGame);
        root.Q("bg-layer")?.EnableInClassList("aoc-hidden", inGame);
        root.Q("title")?.EnableInClassList("aoc-title--small", screen != AoCScreen.Title);
    }

    // ---------- ekran 1: tytulowy ----------

    void BindTitle()
    {
        var play = root.Q<Button>("play-button");
        if (play != null)
            play.clicked += () =>
            {
                PlayRequested?.Invoke();
                ShowScreen(AoCScreen.Menu);
            };

        Click("title-settings", () => ShowScreen(AoCScreen.Settings));
    }

    // ---------- ekran 2: menu (lista serwerow) ----------

    void BindMenu()
    {
        Click("menu-back", () => ShowScreen(AoCScreen.Title));
        Click("menu-host", () => { SetStatus(""); ShowScreen(AoCScreen.Host); });
        Click("menu-direct", () => { SetStatus(""); ShowScreen(AoCScreen.Direct); });

        Click("refresh", () =>
        {
            SetStatus("Refreshing server list...");
            RefreshRequested?.Invoke();
            if (DemoMode)
                LoadDemoServers();
        });

        Click("menu-connect", () =>
        {
            if (selectedServer < 0 || selectedServer >= serverData.Count)
            {
                SetStatus("Select a game from the list first.");
                return;
            }
            var server = serverData[selectedServer];
            SetStatus("Joining '" + server.Name + "'...");
            JoinServerRequested?.Invoke(selectedServer);
            if (DemoMode)
            {
                demoHost = false;
                OpenDemoLobby(server.Name, "LAN (Direct IP)", "");
            }
        });

        var nameField = root.Q<TextField>("player-name");
        if (nameField != null)
        {
            nameField.value = PlayerPrefs.GetString("aoc.player", "Player");
            nameField.RegisterValueChangedCallback(e =>
            {
                PlayerPrefs.SetString("aoc.player", e.newValue);
                PlayerNameChanged?.Invoke(e.newValue);
            });
        }

        UpdateConnectButton();
    }

    // Nazwa gracza z gry (pole w menu).
    public void SetPlayerName(string playerName)
    {
        var field = root.Q<TextField>("player-name");
        if (field != null && field.value != playerName)
            field.SetValueWithoutNotify(playerName ?? "");
    }

    public void SetCrosshair(bool visible)
    {
        root.Q("hud-crosshair")?.EnableInClassList("aoc-hidden", !visible);
    }

    public void SetStatus(string message)
    {
        var text = message ?? "";
        foreach (var name in new[] { "menu-status", "host-status", "direct-status" })
        {
            var label = root.Q<Label>(name);
            if (label != null)
                label.text = text;
        }
    }

    public void SetServers(IList<AoCServerInfo> servers)
    {
        var list = root.Q<ScrollView>("server-list");
        list.Clear();
        serverRows.Clear();
        serverData.Clear();
        selectedServer = -1;

        var count = servers == null ? 0 : servers.Count;
        if (count == 0)
        {
            list.Add(MakeLabel("No games found. Refresh or host your own.", "aoc-empty"));
            UpdateConnectButton();
            return;
        }

        for (var i = 0; i < count; i++)
        {
            var index = i;
            var server = servers[i];
            serverData.Add(server);
            var full = server.Players >= server.MaxPlayers;

            // Format wiersza jak w Figmie: "Name: Gargamel | Players: 2/2"
            var row = new Button(() => SelectServer(index));
            row.text = "Name: " + server.Name + " | Players: " + server.Players + "/" + server.MaxPlayers + (full ? "  (Full)" : "");
            row.AddToClassList("aoc-ui");
            row.AddToClassList("aoc-serverrow");
            if (full)
                row.AddToClassList("aoc-serverrow--full");
            list.Add(row);
            serverRows.Add(row);
        }
        UpdateConnectButton();
    }

    void SelectServer(int index)
    {
        selectedServer = index;
        for (var i = 0; i < serverRows.Count; i++)
            serverRows[i].EnableInClassList("aoc-serverrow--selected", i == index);
        SetStatus("");
        UpdateConnectButton();
    }

    void UpdateConnectButton()
    {
        var connect = root.Q<Button>("menu-connect");
        if (connect == null)
            return;
        var ok = selectedServer >= 0 && selectedServer < serverData.Count
                 && serverData[selectedServer].Players < serverData[selectedServer].MaxPlayers;
        connect.SetEnabled(ok);
    }

    void LoadDemoServers()
    {
        SetServers(new List<AoCServerInfo>
        {
            new AoCServerInfo { Name = "Gargamel", Host = "Kasia", ConnectionType = "LAN", Players = 2, MaxPlayers = 2 },
            new AoCServerInfo { Name = "Smerfowo", Host = "Mateusz", ConnectionType = "Relay", Players = 1, MaxPlayers = 2 },
            new AoCServerInfo { Name = "Pawn Storm", Host = "Olek", ConnectionType = "LAN", Players = 1, MaxPlayers = 2 },
        });
        SetStatus("");
    }

    // ---------- ekran 2b: host ----------

    void BindHost()
    {
        Click("host-back", () => ShowScreen(AoCScreen.Menu));
        Click("mode-relay", () => SetHostMode(true));
        Click("mode-direct", () => SetHostMode(false));

        Click("host-create", () =>
        {
            var name = Text("host-name");
            ushort port = ParsePort(Text("host-port"));
            HostRequested?.Invoke(name, hostRelay, port);
            if (DemoMode)
            {
                SetStatus(hostRelay ? "Hosting via Relay! Code: K7P2QX" : "Hosting Direct IP on port " + port + "!");
                demoHost = true;
                OpenDemoLobby(name, hostRelay ? "Online (Relay)" : "LAN (Direct IP)", hostRelay ? "K7P2QX" : "");
            }
        });

        SetHostMode(true);
    }

    void SetHostMode(bool relay)
    {
        hostRelay = relay;
        root.Q("mode-relay").EnableInClassList("aoc-hexbtn--on", relay);
        root.Q("mode-direct").EnableInClassList("aoc-hexbtn--on", !relay);
        root.Q("host-port-row").EnableInClassList("aoc-hidden", relay);
    }

    // ---------- ekran 2c: direct connect ----------

    void BindDirect()
    {
        Click("direct-back", () => ShowScreen(AoCScreen.Menu));

        Click("direct-connect", () =>
        {
            var code = Text("join-code").Trim();
            if (!string.IsNullOrEmpty(code))
            {
                SetStatus("Joining Relay with code: " + code + "...");
                JoinCodeRequested?.Invoke(code);
                if (DemoMode)
                {
                    demoHost = false;
                    OpenDemoLobby("Demo Lobby", "Online (Relay)", code.ToUpperInvariant());
                }
                return;
            }

            var ip = Text("direct-ip").Trim();
            if (string.IsNullOrEmpty(ip))
            {
                SetStatus("Enter a Relay code or an IP address.");
                return;
            }
            ushort port = ParsePort(Text("direct-port"));
            SetStatus("Connecting to " + ip + ":" + port + "...");
            JoinDirectRequested?.Invoke(ip, port);
            if (DemoMode)
            {
                demoHost = false;
                OpenDemoLobby("Demo Lobby", "LAN (Direct IP)", "");
            }
        });
    }

    // ---------- ekran 3: lobby ----------

    void BindLobby()
    {
        Click("lobby-copy", () =>
        {
            CopyCodeRequested?.Invoke();
            var code = root.Q<Label>("lobby-code").text;
            if (DemoMode || !string.IsNullOrEmpty(code))
            {
                GUIUtility.systemCopyBuffer = code;
                SetLobbyStatus("Join code copied to clipboard!");
            }
        });

        Click("lobby-ready", () =>
        {
            ReadyToggled?.Invoke();
            if (DemoMode)
            {
                demoReady = !demoReady;
                RefreshDemoLobby();
            }
        });

        Click("lobby-start", () =>
        {
            StartRequested?.Invoke();
            if (DemoMode)
            {
                SetLobbyStatus("Starting match...");
                ShowDemoHud();
            }
        });

        Click("lobby-leave", () =>
        {
            LeaveRequested?.Invoke();
            if (DemoMode)
                ShowScreen(AoCScreen.Menu);
        });
    }

    public void SetLobbyStatus(string message)
    {
        var label = root.Q<Label>("lobby-status");
        if (label != null)
            label.text = message ?? "";
    }

    // Wolac przy kazdej zmianie lobby (odpowiednik LobbyUI.RefreshCustomUI).
    public void SetLobby(string title, string mode, string joinCode, IList<AoCPlayerInfo> players, int maxPlayers,
        bool isHost, bool isLocalReady, bool allReady)
    {
        root.Q<Label>("lobby-title").text = string.IsNullOrEmpty(title) ? "Game Lobby" : title;
        root.Q<Label>("lobby-mode").text = "Mode: " + mode;
        root.Q<Label>("lobby-code").text = string.IsNullOrEmpty(joinCode) ? "N/A (Direct)" : joinCode;
        root.Q("lobby-copy").EnableInClassList("aoc-hidden", string.IsNullOrEmpty(joinCode));

        var count = players == null ? 0 : players.Count;
        root.Q<Label>("lobby-count").text = count + " / " + maxPlayers + " Players";

        var roster = root.Q("lobby-roster");
        roster.Clear();
        for (var i = 0; i < count; i++)
            roster.Add(MakePlayerRow(players[i]));

        // Klient: Ready / Cancel. Host: Start aktywny, gdy wszyscy gotowi.
        var ready = root.Q<Button>("lobby-ready");
        ready.EnableInClassList("aoc-hidden", isHost);
        ready.text = isLocalReady ? "Cancel" : "Ready";

        var start = root.Q<Button>("lobby-start");
        start.EnableInClassList("aoc-hidden", !isHost);
        start.text = "Start";
        start.SetEnabled(allReady);
        SetLobbyStatus(isHost && !allReady ? "Waiting for players..." : "");
    }

    VisualElement MakePlayerRow(AoCPlayerInfo player)
    {
        var row = new VisualElement();
        row.AddToClassList("aoc-serverrow");
        row.pickingMode = PickingMode.Ignore;

        if (player.IsLocal)
            row.Add(MakeLabel("(YOU)", "aoc-item__you"));

        var role = MakeLabel(player.IsHost ? "HOST" : "PLAYER", "aoc-item__role");
        role.style.color = player.TeamColor;
        row.Add(role);

        var name = MakeLabel(player.Name, "aoc-serverrow__text");
        name.style.color = player.TeamColor;
        row.Add(name);

        var badge = MakeLabel(player.IsReady ? "READY" : "NOT READY", "aoc-item__badge");
        badge.style.color = player.IsReady ? new Color(0.2f, 0.85f, 0.2f) : new Color(1f, 0.65f, 0.1f);
        row.Add(badge);
        return row;
    }

    void OpenDemoLobby(string title, string mode, string code)
    {
        demoReady = false;
        demoTitle = title;
        demoMode = mode;
        demoCode = code;
        RefreshDemoLobby();
        ShowScreen(AoCScreen.Lobby);
    }

    void RefreshDemoLobby()
    {
        // Demo: dwoch graczy; drugi (gotowy) nie jest lokalny. Host moze startowac, gdy drugi gotowy.
        var players = new List<AoCPlayerInfo>
        {
            new AoCPlayerInfo { Name = demoHost ? "You" : "Kasia", IsHost = true, IsReady = true, IsLocal = demoHost, TeamColor = BlueTeam },
            new AoCPlayerInfo { Name = demoHost ? "Kasia" : "You", IsHost = false, IsReady = demoHost || demoReady, IsLocal = !demoHost, TeamColor = RedTeam },
        };
        var allReady = players[0].IsReady && players[1].IsReady;
        SetLobby(demoTitle, demoMode, demoCode, players, 2, demoHost, !demoHost && demoReady, allReady);
    }

    // ---------- ekran 4: HUD ----------

    public void SetHud(AoCHudInfo hud)
    {
        root.Q<Label>("hud-castle").text = hud.CastleLabel + " HP";
        root.Q<Label>("hud-hp").text = hud.CastleHp + " / " + hud.CastleMaxHp;

        var fill = root.Q("hud-bar-fill");
        var normalized = hud.CastleMaxHp <= 0 ? 0f : Mathf.Clamp01((float)hud.CastleHp / hud.CastleMaxHp);
        fill.style.width = new Length(normalized * 100f, LengthUnit.Percent);
        fill.style.backgroundColor = hud.TeamColor;

        root.Q<Label>("hud-wave").text = hud.Wave <= 0 ? "Starting waves..." : "Wave " + hud.Wave + " / " + hud.TotalWaves;
        root.Q<Label>("hud-threats").text = "Minions attacking you: " + hud.Threats;
        root.Q<Label>("hud-perteam").text = "Spawned per team this wave: " + hud.PerTeam;

        root.Q("hud-bow-block")?.EnableInClassList("aoc-hidden", !hud.HasBow);
        var coins = root.Q<Label>("hud-coins");
        if (coins != null)
            coins.text = "Coins: " + hud.Coins;
        var bow = root.Q<Label>("hud-bow");
        if (bow != null)
            bow.text = hud.BowLine ?? "";
        var upgrade = root.Q<Label>("hud-upgrade");
        if (upgrade != null)
        {
            upgrade.text = hud.UpgradeLine ?? "";
            upgrade.EnableInClassList("aoc-hidden", string.IsNullOrEmpty(hud.UpgradeLine));
            upgrade.EnableInClassList("aoc-hud__upgrade--ok", hud.CanAffordUpgrade);
        }
    }

    public void ShowHud()
    {
        ShowScreen(AoCScreen.Hud);
    }

    void ShowDemoHud()
    {
        SetHud(new AoCHudInfo
        {
            CastleLabel = "Blue Castle",
            TeamColor = BlueTeam,
            CastleHp = 72,
            CastleMaxHp = 100,
            Wave = 3,
            TotalWaves = 10,
            Threats = 5,
            PerTeam = 6,
        });
        ShowScreen(AoCScreen.Hud);
    }

    // ---------- ekran 5: koniec meczu ----------

    void BindEnd()
    {
        Click("end-lobby", () =>
        {
            ReturnToLobbyRequested?.Invoke();
            if (DemoMode)
            {
                demoReady = false;
                RefreshDemoLobby();
                ShowScreen(AoCScreen.Lobby);
            }
        });

        Click("end-menu", () =>
        {
            MainMenuRequested?.Invoke();
            if (DemoMode)
                ShowScreen(AoCScreen.Menu);
        });
    }

    public void ShowEnd(bool victory, string detail)
    {
        var title = root.Q<Label>("end-title");
        title.text = victory ? "VICTORY" : "DEFEAT";
        title.EnableInClassList("aoc-end__title--victory", victory);
        title.EnableInClassList("aoc-end__title--defeat", !victory);
        root.Q<Label>("end-detail").text = detail ?? "";
        ShowScreen(AoCScreen.End);
    }

    // ---------- ekran 6: ustawienia ----------

    void BindSettings()
    {
        BindChessBar("set-master", "aoc.vol.master", 0.8f, 0f, 1f);
        BindChessBar("set-music", "aoc.vol.music", 0.8f, 0f, 1f);
        BindChessBar("set-sfx", "aoc.vol.sfx", 0.8f, 0f, 1f);
        BindChessBar("set-mouse", "aoc.mouse", 1f, 0.1f, 3f);

        var fullscreen = root.Q<Button>("set-fullscreen");
        if (fullscreen != null)
        {
            fullscreen.text = Screen.fullScreen ? "ON" : "OFF";
            fullscreen.clicked += () =>
            {
                Screen.fullScreen = !Screen.fullScreen;
                fullscreen.text = Screen.fullScreen ? "ON" : "OFF";
            };
        }

        Click("settings-back", () => ShowScreen(previousScreen == AoCScreen.Settings ? AoCScreen.Title : previousScreen));
    }

    // Pasek szachowy (Figma: Volume_chess_bar): 10 pol, klik lub przeciagniecie ustawia wartosc.
    void BindChessBar(string name, string key, float defaultValue, float min, float max)
    {
        var bar = root.Q(name);
        if (bar == null)
            return;

        const int cells = 10;
        var squares = new List<VisualElement>();
        for (var i = 0; i < cells; i++)
        {
            var square = new VisualElement();
            square.AddToClassList("aoc-chesssq");
            if (i % 2 == 0)
                square.AddToClassList("aoc-chesssq--even");
            square.pickingMode = PickingMode.Ignore;
            bar.Add(square);
            squares.Add(square);
        }

        Action<float> apply = normalized =>
        {
            var on = Mathf.RoundToInt(normalized * cells);
            for (var i = 0; i < cells; i++)
                squares[i].EnableInClassList("aoc-chesssq--on", i < on);
        };
        apply(Mathf.InverseLerp(min, max, PlayerPrefs.GetFloat(key, defaultValue)));

        var dragging = false;
        Action<float> setFromX = x =>
        {
            var width = bar.resolvedStyle.width;
            var normalized = width <= 0f ? 0f : Mathf.Clamp01(x / width);
            normalized = Mathf.Round(normalized * cells) / cells;
            apply(normalized);
            PlayerPrefs.SetFloat(key, Mathf.Lerp(min, max, normalized));
        };

        bar.RegisterCallback<PointerDownEvent>(e =>
        {
            dragging = true;
            bar.CapturePointer(e.pointerId);
            setFromX(e.localPosition.x);
            e.StopPropagation();
        });
        bar.RegisterCallback<PointerMoveEvent>(e =>
        {
            if (dragging)
                setFromX(e.localPosition.x);
        });
        bar.RegisterCallback<PointerUpEvent>(e =>
        {
            dragging = false;
            if (bar.HasPointerCapture(e.pointerId))
                bar.ReleasePointer(e.pointerId);
        });
    }

    // ---------- pasek podgladu (tylko w edytorze; F1 pokazuje/ukrywa) ----------

    void BuildDevBar()
    {
        devBar = new VisualElement();
        devBar.AddToClassList("aoc-devbar");
        devBar.pickingMode = PickingMode.Position;

        AddDevButton("Title", () => ShowScreen(AoCScreen.Title));
        AddDevButton("Menu", () => ShowScreen(AoCScreen.Menu));
        AddDevButton("Host", () => ShowScreen(AoCScreen.Host));
        AddDevButton("Direct", () => ShowScreen(AoCScreen.Direct));
        AddDevButton("Lobby (host)", () => { demoHost = true; OpenDemoLobby("Demo Lobby", "Online (Relay)", "K7P2QX"); });
        AddDevButton("Lobby (client)", () => { demoHost = false; OpenDemoLobby("Demo Lobby", "Online (Relay)", "K7P2QX"); });
        AddDevButton("HUD", ShowDemoHud);
        AddDevButton("Victory", () => ShowEnd(true, "Waves survived: 10 / 10   Castle HP: 40 / 100"));
        AddDevButton("Defeat", () => ShowEnd(false, "Your castle fell on wave 6 / 10"));
        AddDevButton("Settings", () => ShowScreen(AoCScreen.Settings));

        root.Add(devBar);
#if !UNITY_EDITOR
        devBar.AddToClassList("aoc-hidden");
#endif
        root.focusable = true;
        root.RegisterCallback<KeyDownEvent>(e =>
        {
            if (e.keyCode == KeyCode.F1)
                devBar.ToggleInClassList("aoc-hidden");
        }, TrickleDown.TrickleDown);
    }

    void AddDevButton(string label, Action action)
    {
        var button = new Button(action) { text = label };
        button.AddToClassList("aoc-ui");
        button.AddToClassList("aoc-devbar__btn");
        devBar.Add(button);
    }

    // ---------- pomocnicze ----------

    void Click(string name, Action action)
    {
        var button = root.Q<Button>(name);
        if (button != null)
            button.clicked += action;
    }

    string Text(string name)
    {
        var field = root.Q<TextField>(name);
        return field == null ? "" : field.value;
    }

    static ushort ParsePort(string text)
    {
        return ushort.TryParse(text, out var port) && port > 0 ? port : (ushort)7777;
    }

    static Label MakeLabel(string text, string extraClass)
    {
        var label = new Label(text);
        label.AddToClassList("aoc-ui");
        label.AddToClassList(extraClass);
        return label;
    }
}
