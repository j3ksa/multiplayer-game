---
name: network-architecture
description: "Use when: you need the recommended Unity multiplayer stack, authority model, transport guidance, or network responsibilities for future implementation work."
---

# Network Architecture

## Stack

| Package | Version (approx) |
|---------|------------------|
| NGO | 2.13.3 |
| UTP | 2.7.4 |
| Relay | 1.1.1 |
| Authentication | 3.3.4 |
| URP | 17.4.0 |
| Input System | 1.19.0 |

Topology: **host-client**; host authoritative for match/waves/combat resolution.

## Critical NGO Hierarchy Rule

`NetworkManager` GameObject (and children) must **not** carry gameplay `NetworkBehaviour` types.

Allowed on `NetworkManager` root/children:

- `NetworkManager`, `UnityTransport`
- `NetworkBootstrap`, `GameplayRuntimeBootstrap`, `ConnectionHUD` (`MonoBehaviour` only)

Networked managers live on **`GameplaySystems`** (or similar) with its own `NetworkObject`:

- `SessionManager`, `GameplayMatchController`, `WaveSpawner`, networked UI helpers

## Connection approval and player spawn

MVP defers player objects until match start:

- `ConnectionApproval = true`
- `CreatePlayerObject = false`
- Client-side auto spawn disabled in project network config

`PrepareSessionConnection` in `NetworkBootstrap` configures approval; `ConnectionHUD` invokes it **without** replacing Relay `UnityTransport` settings.

Host match start: `PlayerSpawnService.SpawnAsPlayerObject` per connected client at registry points.

## Relay vs Direct

- **Relay:** `ConnectionHUD` configures transport; share join code.
- **Direct:** IP:7777; same approval path via `PrepareSessionConnection`.

## Authority Model

| Domain | Owner |
|--------|--------|
| Lobby / ready / match start | Host |
| Wave spawns | Host |
| Enemy movement targets | Host (simulated; replicate position) |
| Hitscan damage | Host validates RPC raycast |
| Local camera / input / tracers (cosmetic) | Owning client |
| Tower placement (future) | Host validates |
| Score / results (future) | Host |

## Sync patterns in use

- **Player motor/look:** local prediction on owner; not fullNetworkTransform MVP.
- **Enemies:** `NetworkVariable` position + yaw; **NetworkTransform disabled** on enemy prefab (avoid fighting server moves).
- **Shots:** `ServerRpc` from owner; health on `NetworkVariable`.

## Protocol guidance

- Unreliable or client-side for transient presentation.
- Reliable RPCs / variables for damage, spawn, match phase changes.

## Open decisions

- Lobby service vs join-code only (server list UX exists; backend TBD)
- ~~Max players per session~~ **MVP fixed at 2** (`LobbyLimits.MaxPlayers`)
- Dedicated server vs host-only long-term