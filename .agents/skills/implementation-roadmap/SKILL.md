---
name: implementation-roadmap
description: "Use when: you need the planned implementation phases, high-level development order, or the main milestones for building the multiplayer systems in this repository."
---

# Implementation Roadmap

## Phase 1 (Completed)

- [x] Lock working Unity version (`6000.4.2f1`).
- [x] Install core multiplayer packages:
  - `com.unity.netcode.gameobjects` (NGO) `2.13.3`.
  - `com.unity.transport` (UTP) `2.7.4`.
  - `com.unity.services.relay` `1.1.1`.
  - `com.unity.services.authentication` `3.3.4`.
  - `com.unity.services.core` `1.14.0`.
- [x] Establish core networking architecture (`NetworkBootstrap.cs`, `SessionManager.cs`, `PlayerData.cs`).
- [x] Build multi-device connection HUD supporting both **Unity Relay (Join Codes)** and **Direct IP (LAN/VPN)**.
- [x] Implement 1-click Windows standalone build tool (`BuildHelper.cs`).

## Phase 2 (Mostly complete — MVP in SampleScene)

- [x] Networked player prefab and deferred spawn until match start (`PrepareSessionConnection` + `PlayerSpawnService`).
- [x] Tower-top FPS movement, look, local URP camera (`Player.prefab`).
- [x] LAN discovery + server list UX (`LANDiscoveryManager` / Connection HUD).
- [x] Lobby ready-state and host match start (`SessionManager`, `LobbyUI`).
- [x] In-scene match start via `GameplayMatchController` (lobby hides; no scene reload).
- [ ] Remote player representation (motor not fully networked).
- [ ] Dedicated lobby → gameplay scene split (`SessionManager.loadSceneOnMatchStart`).

## Phase 3 (In progress)

- [x] Enemy waves — spawn at enemy castle `Tower (1)`, march to player castle `Tower (1)` (`WaveSpawner`, `EnemyMovement`).
- [x] Hitscan shooting and host damage (`PlayerWeapon`, `EnemyHealth`).
- [x] Enemy health replication (`NetworkVariable`).
- [ ] Player / castle objective damage when enemies arrive.
- [ ] Tower placement validation.
- [ ] Score, wave UI, and full round state sync.

## Phase 4 (Not started)

- [ ] End-of-match result summary.
- [ ] Restart, next level, and return-to-lobby flow.
- [ ] Network stress testing: latency simulation, disconnect handling, and state recovery.

## Supporting work completed

- [x] URP + Input System packages and pink-material / missing-script mitigation (`EnvironmentRuntimeSetup`, `unity-project-setup` skill).
- [x] Postmortem for lobby → gameplay debugging (`.agents/postmortems/lobby-to-gameplay-mvp.md`).

## Notes

Gameplay MVP is **MonoBehaviour + NGO**, not DOTS. See `gameplay-mvp-runtime` and `unity-ecs-patterns` (future performance path).