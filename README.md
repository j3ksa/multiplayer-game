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

### 2. Tryby połączenia multiplayer
- **Unity Relay (gra przez internet bez przekierowania portów):**
  1. W **Edit → Project Settings → Services** podepnij projekt Unity ID.
  2. Host wybiera **Host New Match (Generate Code)** i przekazuje wygenerowany kod drugiemu graczowi.
  3. Klient wpisuje kod i klika **Join Match with Code**.
- **Direct IP / LAN (sieć lokalna lub VPN):**
  - Host nasłuchuje na porcie `7777`; klient łączy się bezpośrednio podając adres IP hosta lub korzysta z wykrywania w sieci lokalnej (LAN).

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
  - Implementacja systemów rozgrywki: system fal i zróżnicowane typy przeciwników (`WaveSpawner`, konfiguracja i generowanie prefabów figur szachowych, paski życia nad przeciwnikami, kolorystyka drużyn, balans wytrzymałości zamków i jednostek), system monet za pokonywanie przeciwników oraz mechanika ulepszania łuku pod klawiszem `E`.

- **Łukasz Jęksa** (`j3ksa`)
  - Architektura i implementacja systemu sieciowego (Netcode for GameObjects): `NetworkBootstrap`, `SessionManager`, obsługa połączeń Unity Relay, Direct IP oraz `LANDiscoveryManager`, synchronizacja sesji, spawnowanie graczy oraz pozostała infrastruktura sieciowa i narzędzia edytorowe projektu.
