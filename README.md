# Multiplayer Tower Defense (Unity 6)

## Opis projektu

Gra wieloosobowa PvP typu **Tower Defense z elementami FPS** tworzona w **Unity 6 (`6000.4.2f1`)**. Dwóch graczy łączy się w lobby (niebieski i czerwony zamek), zajmuje pozycje na dachach swoich wież i broni własnej twierdzy przed falami figur szachowych nadciągających z przeciwnego zamku. Za pokonywanie przeciwników gracze zdobywają monety, które mogą przeznaczyć na ulepszanie łuku podczas meczu.

### Stos technologiczny
- **Silnik:** Unity 6 (`6000.4.2f1`)
- **Renderowanie i wejście:** Universal Render Pipeline (`17.4.0`), Input System (`1.19.0`)
- **Sieć:** Netcode for GameObjects (`2.13.3`), Unity Transport (`2.7.4`), Unity Relay & Authentication, LAN Discovery
- **Audio:** FMOD Studio
- **Interfejs:** UI Toolkit (ekrany Age of Chess w `Assets/UI/AgeOfChess`) podpięty do istniejących `ConnectionHUD`, `LobbyUI` i `GameplayHUD`

---

## Instrukcja uruchomienia

### 1. Uruchomienie w Unity Editorze
1. Otwórz projekt w **Unity `6000.4.2f1`**.
2. Załaduj scenę `Assets/Scenes/SampleScene.unity`.
3. Upewnij się, że w **Edit → Project Settings → Player → Active Input Handling** ustawiona jest opcja **Both**.
4. Naciśnij **Play**, aby uruchomić ekran tytułowy Age of Chess (Play → lista gier / Host Game / Direct Connect).
5. Jeden gracz zakłada pokój (**Host**), drugi dołącza (**Client**), obaj potwierdzają gotowość w lobby, po czym host rozpoczyna mecz (**Start Match**).
6. Mecz kończy się, gdy HP jednego zamku spadnie do zera (lub po ukończeniu wszystkich fal — wygrywa zamek z wyższym HP). Pojawia się ekran wyników; host może **zrestartować mecz** na tej samej mapie lub **wrócić do lobby** (ponowne ready + Start Match).

### 2. Tryby połączenia multiplayer
- **Unity Relay (gra przez internet bez przekierowania portów):**
  1. W **Edit → Project Settings → Services** podepnij projekt Unity ID.
  2. Host wybiera **Host New Match (Generate Code)** i przekazuje wygenerowany kod drugiemu graczowi.
  3. Klient wpisuje kod i klika **Join Match with Code**.
- **Direct IP / LAN (sieć lokalna lub VPN):**
  - Host nasłuchuje na porcie `7777`; klient łączy się bezpośrednio podając adres IP hosta lub korzysta z wykrywania w sieci lokalnej (LAN).
- **Lista gier (Browse / Refresh):**
  - Działa w **tej samej sieci lokalnej** (lub na jednym PC: edytor + build) przez **UDP discovery** (port `47777`).
  - Przy hoście Relay wpis na liście zawiera **join code** — nadal trzeba być w LAN, żeby beacon dotarł.
  - Gra przez internet **bez wspólnej sieci** wymaga **kodu Relay** (lista nie zastępuje matchmakingu w chmurze).

### 3. Interfejs Age of Chess (UI Toolkit)
- Ekrany: tytułowy, lista gier (LAN / Relay), hostowanie, Direct Connect, lobby, HUD rozgrywki, koniec meczu (gotowy, gra go jeszcze nie wywołuje) i ustawienia (głośność i czułość myszy zapisują się w `PlayerPrefs`, ale nie sterują jeszcze FMOD ani obrotem kamery).
- `AgeOfChessUIBridge` (`Assets/Scripts/UI`) uruchamia się samoczynnie w scenie z `ConnectionHUD`, ładuje prefab `Assets/UI/AgeOfChess/Resources/AgeOfChessUI.prefab` i przekazuje zdarzenia UI do `ConnectionHUD` / `LobbyUI` oraz dane gry do UI. Całą logikę sieciową nadal wykonują dotychczasowe komponenty.
- Gdy prefab zniknie, działa dotychczasowy IMGUI (stare okna są tylko wyłączane po podpięciu nowego UI).
- Po zmianie `AgeOfChess.uxml` / `.uss` wystarczy zapis plików; prefab i PanelSettings odtwarza **Tools → Multiplayer → Age of Chess UI → Rebuild UI prefab**.

### 4. Budowanie wersji PC (Windows Standalone)
1. W górnym menu Unity wybierz **Tools → Multiplayer → Build Windows Standalone (.exe)**.
2. Gotowy build zostanie zapisany w katalogu `Builds/`.
3. Do testów lokalnych na jednym komputerze można uruchomić jednocześnie edytor Unity (jako Host) oraz zbudowany plik `.exe` (jako Client).

### Sterowanie w grze
| Klawisz / Akcja | Działanie |
|---|---|
| `W` `A` `S` `D` / Strzałki | Poruszanie się po dachu wieży |
| Ruch myszą | Rozglądanie się i celowanie |
| `LPM` (przytrzymanie i puszczenie) | Naciąg cięciwy i wystrzelenie strzały |
| `E` | Ulepszenie łuku za zdobyte monety |
| `Esc` | Menu pauzy (wznów / wyjście z gry) |

---

## Architektura systemu multiplayer

Projekt używa modelu **host–klient**: jeden gracz jest jednocześnie **serwerem i klientem** (host), drugi łączy się jako **czysty klient**. Limit sesji: **2 graczy** (`LobbyLimits.MaxPlayers`). Stack: **Netcode for GameObjects (NGO)** + **Unity Transport (UTP)** + opcjonalnie **Unity Relay & Authentication**.

### Warstwy i odpowiedzialności

| Element | Rola |
|--------|------|
| **NGO** (`NetworkManager`, `NetworkObject`, RPC, `NetworkVariable`) | Połączenia, replikacja stanu, zdarzenia meczu |
| **Unity Transport** | Przesył pakietów (Relay lub Direct IP) |
| **Unity Relay** | Gra przez internet bez przekierowania portów (join code) |
| **LANDiscoveryManager** | Osobny kanał **UDP** (port `47777`) — tylko **przeglądarka sesji w LAN**, nie jest częścią protokołu NGO |

**Autorytet:** host (serwer) zarządza lobby, startem meczu, falami, walidacją trafień, HP wrogów i zamków oraz końcem rozgrywki. Klient wysyła wejście i żądania (np. strzał); stan krytyczny odbiera z replikacji.

### Hierarchia w scenie

- Na obiekcie **`NetworkManager`** (i jego dzieciach) **nie występują** gameplayowe `NetworkBehaviour` — są tam m.in. `NetworkBootstrap`, `ConnectionHUD`, `GameplayRuntimeBootstrap`.
- Logika sieciowa meczu siedzi na **`GameplaySystems`** z własnym **`NetworkObject`**: `SessionManager`, `GameplayMatchController`, `WaveSpawner`, `CastleHealthManager`, `MatchEndController` itd.

Zasada ogranicza konflikty spawnu i upraszcza konfigurację NGO.

### Wejście do gry — ścieżki połączenia

1. **Host Relay** — alokacja Relay, ustawienie `UnityTransport.SetHostRelayData`, `PrepareSessionConnection`, `StartHost()`, start broadcastu LAN z metadanymi sesji (w tym join code).
2. **Klient Relay** — `JoinAllocation` + kod, `SetClientRelayData`, `PrepareSessionConnection`, `StartClient()`.
3. **Direct IP** — transport na porcie `7777` (domyślnie); host i klient przez `StartHost` / `StartClient` po `PrepareSessionConnection`.
4. **Browse Games** — klient nasłuchuje beaconów UDP; host w lobby wysyła je cyklicznie. Po kliknięciu Join lista przekazuje kod Relay lub IP do tej samej logiki co ręczne łączenie.

Dla Relay **nie** używa się metody `NetworkBootstrap.StartHost()` nadpisującej transport — Relay konfiguruje `ConnectionHUD`.

### `NetworkBootstrap` i zatwierdzanie połączenia

Przed każdym `StartHost` / `StartClient` wywoływane jest **`PrepareSessionConnection(nazwaGracza)`**, które:

- włącza **Connection Approval** (host może odrzucić połączenie, np. pełne lobby),
- ustawia **`CreatePlayerObject = false`** — postać gracza **nie** spawnuje się przy samym dołączeniu,
- wysyła **nazwę gracza** w payloadzie połączenia (UTF-8).

Gracze pojawiają się na mapie dopiero po **starcie meczu** (`PlayerSpawnService`).

### Sesja i lobby (`SessionManager`)

`SessionManager` utrzymuje zsynchronizowaną listę **`PlayerData`** (NGO `NetworkList`): `ClientId`, nazwa, **ready**, czy host, **`TeamSlot`** (0 = niebieski zamek, 1 = czerwony).

- Host rejestruje graczy przy połączeniu; domyślnie jest **ready**.
- Klient: togglowanie ready (`SetReadyRpc`), zmiana nazwy wyświetlanej, wybór drużyny w lobby (**Blue / Red**). Przy dwóch graczach wybór jednej drużyny automatycznie przypisuje drugą stronę przeciwnikowi.
- **Start Match** — tylko host, gdy wszyscy są ready → `BeginGameplayClientRpc` na wszystkich klientach.

### Start rozgrywki (`GameplayMatchController`)

Po starcie meczu (wszystkie maszyny): ukrycie menu i lobby, wyłączenie scenowego `MainCamera`, kolory drużyn na zamkach.

Tylko **host (serwer)**:

1. Reset HP zamków (`CastleHealthManager`).
2. Wymuszenie rozdzielenia drużyn przy dwóch graczach (`EnsureDistinctTeamSlotsBeforeMatch`).
3. Spawn graczy na dachach wież (`PlayerSpawnService` + `TeamVisualUtility`, pozycja z bounds wieży i raycast na dach; synchronizacja pozycji u klienta przez `NetworkPlayerPresentation.ServerApplySpawnPose` + ClientRpc).
4. Start fal (`WaveSpawner` — dual-lane, eskalacja liczby i prędkości minionów).

Rozgrywka odbywa się w **tej samej scenie** (`SampleScene`); osobne ładowanie sceny gameplay jest wyłączone w MVP.

### Synchronizacja w meczu

| System | Sposób synchronizacji |
|--------|------------------------|
| Lobby (lista, ready, imię, drużyna) | `NetworkList` + RPC na serwer |
| Ruch i celownik gracza | Lokalnie u **właściciela** postaci (bez pełnej replikacji pozycji gracza; `NetworkTransform` na prefabie gracza wyłączony) |
| Strzały | Owner → **ServerRpc**; serwer raycast → `EnemyHealth` |
| HP wrogów | `NetworkVariable` (zapis tylko serwer) |
| Pozycja minionów | Symulacja na serwerze; replikacja przez **`NetworkVariable`** (bez aktywnego `NetworkTransform` na wrogach) |
| HP zamków | `NetworkVariable` w `CastleHealthManager` |
| Fale / koniec meczu | `WaveSpawner` + `MatchEndController` (`NetworkVariable` / RPC) |

### Koniec meczu i po meczu

- Mecz kończy się przy **0 HP** zamku lub po **ukończeniu wszystkich fal** (wygrywa wyższe HP zamku; możliwy remis).
- `MatchEndController` zatrzymuje fale, czyści miniony, pokazuje **`MatchResultsUI`** u wszystkich.
- Host: **Restart Match** (ta sama arena) lub **Return to Lobby** (ponowne ready + Start Match).
- **Quit Game** / wyjście z wyników: rozłączenie NGO i zamknięcie builda lub zatrzymanie Play Mode w edytorze (`GameExitUtility`).

### Ograniczenia MVP (świadome)

- Brak publicznej listy serwerów przez internet (tylko LAN discovery + kod Relay).
- Brak dedykowanego serwera — wyłącznie topologia host–klient.
- Brak osobnej sceny „tylko gameplay” i pełnej replikacji animacji/ruchu drugiego gracza w FPS.

---

## Informacja o użytych assetach

Wszystkie zasoby graficzne, modele 3D, animacje, elementy interfejsu oraz oprawa dźwiękowa wykorzystane w projekcie są **autorskimi assetami stworzonymi przez członków zespołu**. W projekcie nie użyto zewnętrznych paczek assetów ani gotowych modeli ze sklepu Unity Asset Store.

---

## Informacja o wykorzystaniu AI

Wszystkie elementy projektu — kod źródłowy, systemy rozgrywki i sieci, modele 3D, animacje, interfejs użytkownika oraz udźwiękowienie — zostały opracowane samodzielnie przez zespół, bez wykorzystania narzędzi AI.

---

## Wkład pracy członków zespołu

- **Jerzy Półtorak** (`Jerzynek`)
  - Projekt i implementacja interfejsu użytkownika (UI): ekrany łączenia z sesją, lobby gotowości graczy oraz HUD rozgrywki (paski zdrowia zamków, licznik fal i przeciwników, celownik, wyświetlanie monet oraz statusu ulepszeń łuku).

- **Adam Przybylak** (`Admiel`)
  - Modelowanie łuku, przygotowanie riga oraz animacji naciągu i strzału.
  - Kompleksowe udźwiękowienie gry w oparciu o FMOD (dźwięki naciągu i wystrzału łuku, efekty trafienia przeciwników, sygnały rozpoczęcia kolejnych fal).

- **Kacper Przerwa** (`KacperX852`)
  - Wszystkie modele 3D otoczenia i postaci: zamki obu drużyn oraz modele przeciwników (figury szachowe).
  - Konfiguracja i generowanie prefabów figur szachowych, paski życia nad przeciwnikami, dopracowanie kolorystyki drużyn w assetach, balans wytrzymałości zamków i jednostek, system monet za pokonywanie przeciwników oraz mechanika ulepszania łuku pod klawiszem `E`.

- **Łukasz Jęksa** (`j3ksa`)
  - Architektura i implementacja systemu sieciowego (Netcode for GameObjects): `NetworkBootstrap`, `SessionManager`, obsługa połączeń Unity Relay, Direct IP oraz `LANDiscoveryManager`, synchronizacja sesji, spawnowanie graczy oraz pozostała infrastruktura sieciowa i narzędzia edytorowe projektu.
  - System fal i typów przeciwników w rozgrywce (`WaveSpawner`, dual-lane, eskalacja fal), kolorystyka drużyn w runtime (`TeamVisualUtility`, wizualizacja zamków, graczy i minionów), końcówka meczu (wyniki, restart, powrót do lobby).
