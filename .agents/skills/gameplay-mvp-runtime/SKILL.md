---
name: gameplay-mvp-runtime
description: "Use when: debugging or extending the in-scene MVP loop (lobby start, player spawn on tower, waves, shooting, castle spawn targets) in SampleScene."
---

# Gameplay MVP Runtime (SampleScene)

## Session model

- **Max players:** `LobbyLimits.MaxPlayers` (2) — host roster index 0 = blue, 1 = red.
- **Team colors:** blue slot 0, red slot 1 (`NetworkPlayerPresentation.GetTeamColor`).

## Scene layout (authoritative names)

- **Blue castle:** `Castle 1` — child **`Tower`** = FPS rooftop spawn; child **`Tower (1)`** = gate / march target for **red** minions.
- **Red castle:** `Castle 1 (1)` — same pattern; **blue** minions march to this gate.
- **GameplaySystems** GameObject: `NetworkObject` + `SessionManager` + `GameplayMatchController` + `WaveSpawner` + `CastleHealthManager` + `GameplayHUD` (not under `NetworkManager`).
- **SpawnPoints:** `TowerSpawnRegistry` — `PlayerSpawns`, `EnemySpawns/BlueTeamSpawns`, `EnemySpawns/RedTeamSpawns`, `BlueMinionMarchTarget`, `RedMinionMarchTarget`.

## Match start chain (host)

1. `LobbyUI` → `SessionManager.StartMatch()` → `OnMatchStarted` + `BeginGameplayClientRpc`.
2. **All clients:** `GameplayMatchController` → `TeamBaseVisuals`, **disable scene `MainCamera`**, hide lobby/menu.
3. **Host:** `CastleHealthManager.ResetForMatch()` → `PlayerSpawnService.SpawnAllConnectedPlayers()` → `WaveSpawner.StartMatchWaves()`.

## Connection before spawn

- `ConnectionHUD` must call `NetworkBootstrap.PrepareSessionConnection(playerName)` **before** `StartHost` / `StartClient`.
- Sets `ConnectionApproval = true`, `CreatePlayerObject = false`, disables auto lobby spawn.
- **Do not** call full `NetworkBootstrap.StartHost()` for Relay — it overwrites relay transport.

## Bootstrap (`GameplayRuntimeBootstrap`)

Runs early (`DefaultExecutionOrder(-500)`):

- `EnvironmentRuntimeSetup.Apply()` — URP material upgrade + mesh colliders on static meshes.
- `EnsureSpawnRegistry()` — **recomputes** player rooftop spawns via `TeamVisualUtility.PlaceCastleRooftopPlayerSpawns` (mesh **bounds** on FPS `Tower`, not `position + 19.85`).
- Builds dual enemy lanes and march targets; wires `WaveSpawner` enemy prefab.

## Waves and minions (PvP lanes)

- Each wave spawns **`baseEnemiesPerTeam + waveIndex * extraEnemiesPerWave`** per **team** (paired spawns: blue + red each interval).
- **Blue minions (slot 0):** spawn blue lane → march to red gate → damage **red** castle HP.
- **Red minions (slot 1):** spawn red lane → march to blue gate → damage **blue** castle HP.
- Speed: `EnemyMovement.ConfigureForWave(waveIndex, minionBaseMoveSpeed, minionMoveSpeedPerWave)` on spawn (server).
- HUD **threat count:** `MinionWaveUtility.CountLivingMinions(GetAttackerTeamSlot(localCastleIndex))` — not total enemies on map.

## Key scripts

| Script | Role |
|--------|------|
| `PlayerSpawnService` | Host spawn/teleport on roster-indexed tower roofs; `RefreshLocalView` |
| `TowerSpawnRegistry` | Player + per-team enemy spawns + march targets |
| `TeamVisualUtility` | Castle/tower tint, rooftop position from bounds, player spawn placement |
| `CastleHealthManager` | Networked castle HP; minion reach applies damage |
| `WaveSpawner` | Escalating wave count + speed config |
| `EnemyPresentation` / `EnemyMovement` | Team color, march, reach → castle damage |
| `NetworkPlayerPresentation` | Local camera, cursor lock, hide body, team tint |
| `PlayerWeapon` | Owner fire → server raycast → `EnemyHealth` |
| `GameplayHUD` | IMGUI: castle HP bar, wave, threats (use `ImGuiUi`, no rich-text tags) |

## Prefabs

- `Assets/Prefabs/Player.prefab` — NGO player object + `EnemyPresentation` N/A.
- `Assets/Prefabs/Enemy.prefab` — layer **Enemy** (6); `EnemyHealth`, `EnemyMovement`, `EnemyPresentation`.

## Common failures

| Symptom | Likely cause |
|---------|----------------|
| Camera inside castle | Stale/wrong `PlayerSpawn_*` Y; rooftop not from tower **bounds** |
| No player camera | Scene `MainCamera` still on; presentation not refreshed after spawn |
| Literal `<color=gray>` in UI | IMGUI label with rich-text tags — use `ImGuiUi` |
| Wrong minion colors/lanes | Single-lane registry; missing `BlueTeamSpawns` / `RedTeamSpawns` |
| Pink minions | `EnemyPresentation` + `TeamVisualUtility.EnsureUrpLitRenderer` |
| Enemies idle | Broken prefab ref; server not host; movement/sync conflict |

## Editor menu

`Tools/Multiplayer/Setup Gameplay Prefabs And Scene` — adds `CastleHealthManager`, dual lanes, rooftop player spawns (`TeamVisualUtility`). Prefer runtime bootstrap refresh every play for spawn **positions**.

## Postmortem

See `.agents/postmortems/two-player-teams-castle-waves.md`.