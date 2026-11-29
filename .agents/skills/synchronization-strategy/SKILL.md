---
name: synchronization-strategy
description: "Use when: you need guidance on how to synchronize movement, shots, enemies, towers, resources, scores, and round-state data in the planned multiplayer architecture."
---

# Synchronization Strategy

## Principle

Match the sync mechanism to authority. Do not stack NGOs components that all write the same transform.

## Player (implemented)

- Input on owner (`IsOwner || IsLocalPlayer` for motor/look/presentation).
- Movement: local `CharacterController` on owner; remote players see capsule at spawn (no full NetworkTransform motor in MVP).
- Aim: owner-only mouse look; no replicated pitch/yaw for remotes yet.

## Shots and damage (implemented)

- Owner `PlayerWeapon` sends `ServerRpc` with camera ray.
- Host raycasts (layer includes Enemy), applies `EnemyHealth` (server writes `NetworkVariable` health).
- Tracers: local line on fire + optional RPC for other clients; cosmetic only.

## Enemy waves (implemented)

- Host `WaveSpawner` spawns `NetworkObject` prefabs at enemy castle `Tower (1)`.
- Host `EnemyMovement` sets path to player castle `Tower (1)`.
- Position replication: `NetworkVariable<Vector3>` + yaw variable; clients interpolate in `Update` / tick.
- **Avoid** enabling `NetworkTransform` on enemies while server directly moves `transform` without owner client authority.

## Match phase (implemented)

- `SessionManager` networked bool / events for match started.
- `GameplayMatchController` host-only gameplay bootstrap on match start.

## Towers and build (planned)

- Client placement request → host validation → spawn networked tower prefab.

## Score, resources, results (planned)

- Host `NetworkVariable` or reliable RPC on wave clear / castle damage.
- End screen reads replicated summary state.

## Scene anchors

Spawn and march targets resolve by **hierarchy names** at runtime (`Castle 1`, `Castle 1 (1)`, child `Tower (1)`). Prefer stable names over magic world coordinates in new code.