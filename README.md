# Multiplayer Game

## Overview

Unity 6 PC multiplayer tower defense with FPS on the tower roof. Host or join, ready in the lobby, then defend from an elevated position while enemies march from the enemy castle toward yours.

Planned modes (long-term):

- PvE survival competition
- PvP attack and defend
- Co-op defense

**Current MVP:** single-scene loop in `SampleScene` — lobby start → tower-top move/look/shoot → host-driven waves.

## Current Status

- **Engine:** Unity 6 (`6000.4.2f1`)
- **Rendering / input:** URP `17.4.0`, Input System `1.19.0` (use **Both** in Player Settings)
- **Networking:** NGO `2.13.3`, UTP `2.7.4`, Unity Relay & Authentication (WAN join codes)
- **Playable flow:** Connection HUD → lobby ready → host start → spawn on tower → waves from `Castle 1 (1)` → shoot enemies
- **Docs for contributors:** `AGENTS.md`, `.agents/skills/`, postmortem at [`.agents/postmortems/lobby-to-gameplay-mvp.md`](.agents/postmortems/lobby-to-gameplay-mvp.md)

### Main scripts

| Area | Paths |
|------|--------|
| Connect / Relay | `Assets/Scripts/UI/ConnectionHUD.cs`, `Networking/NetworkBootstrap.cs` |
| Lobby / match | `Networking/SessionManager.cs`, `UI/LobbyUI.cs`, `Gameplay/GameplayMatchController.cs` |
| Player / combat | `Gameplay/PlayerSpawnService.cs`, prefabs under `Assets/Prefabs/` |
| Waves / enemies | `Gameplay/WaveSpawner.cs`, `EnemyMovement.cs`, `EnemyHealth.cs` |
| Scene bootstrap | `Gameplay/GameplayRuntimeBootstrap.cs`, `EnvironmentRuntimeSetup.cs` |

### Still open (see implementation roadmap)

- End-of-match and return to lobby
- Castle / tower objective when enemies reach the goal
- Tower placement and scoring polish
- Optional dedicated gameplay scene load

## How to Run & Test

### In the Unity Editor

1. Open in Unity `6000.4.2f1`.
2. Open `Assets/Scenes/SampleScene.unity`.
3. Ensure **Edit → Project Settings → Player → Active Input Handling** is **Both**.
4. Press **Play** — use the Multiplayer Session HUD.
5. Host → ready all players (multi-instance or build) → **Start match** → rooftop gameplay.

### Unity Relay (different networks)

1. **Edit → Project Settings → Services** — link a Unity project ID.
2. Host: **Host New Match (Generate Code)** → share join code.
3. Client: paste code → **Join Match with Code**.

### Direct IP

Host on port `7777`; clients connect by LAN/VPN IP.

### Build for Windows

**Tools → Multiplayer → Build Windows Standalone (.exe)** → output in `Builds/`.

## Troubleshooting

See `.agents/postmortems/lobby-to-gameplay-mvp.md` and the `unity-project-setup` / `gameplay-mvp-runtime` skills. Common issues: pink materials (URP conversion), missing scripts on scene lights/camera (re-add URP components), compile errors blocking spawn/waves.

## Ownership

Current repository contributors:

- j3ksa
- KacperX852
- Admiel
- Jerzynek