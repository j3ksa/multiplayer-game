---
name: gameplay-mvp-runtime
description: "Use when: debugging or extending the in-scene MVP loop (lobby start, player spawn on tower, waves, shooting, castle spawn targets) in SampleScene."
---

# Gameplay MVP Runtime (SampleScene)

## Scene layout (authoritative names)

- **Player rooftop FPS tower:** standalone `Tower` prefab instance (~`40.847, 19.848, -37.447`) — player spawns here.
- **Player castle:** `Castle 1` — objective; child **`Tower (1)`** is march target for enemies.
- **Enemy castle:** `Castle 1 (1)` — spawn origin; child **`Tower (1)`** is enemy spawn anchor.
- **GameplaySystems** GameObject: `NetworkObject` + `SessionManager` + `GameplayMatchController` + `WaveSpawner` + `GameplayHUD` (not under `NetworkManager`).
- **NetworkManager:** `NetworkBootstrap`, `GameplayRuntimeBootstrap`, `ConnectionHUD`, `UnityTransport` only (no `NetworkBehaviour` children except bootstrap `MonoBehaviour`s).

## Match start chain (host)

1. `LobbyUI` → `SessionManager.StartMatch()` → `OnMatchStarted` + `BeginGameplayClientRpc`.
2. `GameplayMatchController.StartHostGameplay()`:
   - `PlayerSpawnService.SpawnAllConnectedPlayers()`
   - `WaveSpawner.StartMatchWaves()`
3. All clients: `OnGameplayBegan` hides menu/lobby (`ConnectionHUD`, `LobbyUI`).

## Connection before spawn

- `ConnectionHUD` must call `NetworkBootstrap.PrepareSessionConnection(playerName)` **before** `StartHost` / `StartClient`.
- Sets `ConnectionApproval = true`, `CreatePlayerObject = false`, disables auto lobby spawn.
- **Do not** call full `NetworkBootstrap.StartHost()` for Relay — it overwrites transport relay data.

## Bootstrap (`GameplayRuntimeBootstrap`)

Runs early (`DefaultExecutionOrder(-500)`):

- `EnvironmentRuntimeSetup.Apply()` — URP material upgrade + mesh colliders on static meshes.
- `EnsureSpawnRegistry()` — creates/updates `SpawnPoints` with player + enemy markers from castle `Tower (1)` transforms.
- Wires `WaveSpawner` enemy prefab from serialized reference.

## Key scripts

| Script | Role |
|--------|------|
| `PlayerSpawnService` | Host spawn/teleport players at `TowerSpawnRegistry` points |
| `TowerTopPlayerMotor` | Owner/local WASD + rooftop radius clamp |
| `TowerTopPlayerLook` | Owner mouse look |
| `PlayerWeapon` | Owner fire → server raycast → `EnemyHealth` |
| `NetworkPlayerPresentation` | Local camera, cursor lock, hide body mesh |
| `EnemyMovement` | Server march; `NetworkVariable` position (NetworkTransform disabled) |
| `GameplayInput` | Input System + legacy fallback |

## Prefabs

- `Assets/Prefabs/Player.prefab` — must stay in `DefaultNetworkPrefabs` + NetworkManager PlayerPrefab.
- `Assets/Prefabs/Enemy.prefab` — layer **Enemy** (6) for hitmask; registered in network prefab list.

## Common failures

| Symptom | Likely cause |
|---------|----------------|
| UI hides, no player | Compile errors; spawn registry missing; approval off |
| Pink materials | URP package missing or Built-in Standard materials |
| No move/look | Input System package missing; not owner/local player |
| Enemies idle | Broken enemy prefab ref; server not host; movement/sync conflict |
| Camera black | No enabled camera; URP camera data missing on player cam |

## Editor menu

`Tools/Multiplayer/Setup Gameplay Prefabs And Scene` — refreshes prefabs, `GameplaySystems`, spawn points (preferred for clean YAML vs runtime-only bootstrap).