---
name: session-flow
description: "Use when: you need the required player flow for host, join, lobby ready-up, gameplay scene loading, match ending, or post-match transitions."
---

# Session Flow

## Connection Methods

1. **Unity Relay (WAN)** — host generates join code; clients join by code; `UnityTransport` relay data set by `ConnectionHUD` (not full `NetworkBootstrap.StartHost`, which would overwrite relay).
2. **Direct IP (LAN/VPN)** — port `7777` default.

**Before any start:** `NetworkBootstrap.PrepareSessionConnection(displayName)` so approval runs and auto player spawn is off until match start.

## Implemented Flow (MVP)

1. Connection HUD (host or join).
2. Session connected → `LobbyUI` + `SessionManager` player list.
3. Each client toggles ready.
4. Host starts match → `SessionManager.StartMatch()`.
5. **All clients:** `BeginGameplayClientRpc` hides menu/lobby.
6. **Host only:** `GameplayMatchController` resets `CastleHealthManager`, spawns players on **per-team tower roofs**, starts `WaveSpawner` (dual lanes, escalating count/speed).
7. **All clients:** disable scene `MainCamera`; team tint on castles; `GameplayHUD` (wave, local castle HP, threat count).
8. Gameplay in **same scene** (`loadSceneOnMatchStart` false on `SessionManager`).

**Lobby size:** 2 players max (`LobbyLimits`).

## Planned (not fully implemented)

6. Optional `NetworkSceneManager` load to dedicated gameplay scene.
7. Objective defeat / survival end condition.
8. Result summary.
9. Restart or return to lobby.

## Lobby Expectations (current)

- Synchronized player list via `SessionManager` + `PlayerData`
- Host-controlled start when all ready (existing lobby logic)
- No separate map select in MVP

## Castle HP (MVP)

- `CastleHealthManager` on `GameplaySystems`; minion reach at opponent gate reduces that castle’s HP (server).
- End-of-match on zero HP **not yet implemented** (no summary UI).

## End-of-Match (target)

When castle/tower objective or wave failure resolves:

- Host locks wave spawner and replication
- Shared summary UI
- Host or unanimous restart → reset spawn registry, clear enemies, return connection HUD or reload lobby state