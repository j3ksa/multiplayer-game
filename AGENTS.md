# AGENTS.md

## Purpose

Blueprint for AI contributors. Treat this file and `.agents/skills` as the architectural source of truth.

**Maturity:** Unity 6 project with **2-player lobby → in-scene PvP defense** (tower-top FPS, dual-lane waves, castle HP, team colors). Not all roadmap phases are done — see `implementation-roadmap` and postmortems under `.agents/postmortems/`.

## Project Intent

Unity multiplayer tower defense for PC with FPS on the tower roof. Long-term: PvE competition, PvP attack/defend, co-op.

## Current Repository Maturity

- Unity `6000.4.2f1`.
- Packages: NGO `2.13.3`, UTP, Relay/Auth, **URP `17.4.0`**, **Input System `1.19.0`**.
- **Networking:** `NetworkBootstrap`, `SessionManager`, `PlayerData`, `ConnectionHUD` (Relay + Direct IP), `LANDiscoveryManager`.
- **Gameplay (MVP):** `GameplayMatchController`, `PlayerSpawnService`, `WaveSpawner`, `CastleHealthManager`, dual-lane `TowerSpawnRegistry`, team visuals, player/enemy prefabs, `GameplayRuntimeBootstrap`, `EnvironmentRuntimeSetup`.
- **UI:** Connection HUD, lobby (`LobbyUI`), gameplay HUD (mixed Canvas + IMGUI fallbacks).
- **Editor:** `BuildHelper`, multiplayer setup menu under `Tools/Multiplayer`.

## Recommended Technical Direction

- Unity 6 PC, C#, **NGO host-client** authority.
- Gameplay code today: **MonoBehaviour + NGO** (not ECS/DOTS for MVP).
- URP for rendering; Input System with **Active Input Handling = Both**.
- Relay + Authentication for WAN without port forwarding.

Host authoritative for: lobby, match start, waves, enemy movement simulation, damage, future towers/score/end-of-round.

## AI Working Rules

- Prefer small, reversible changes.
- **NGO hierarchy:** No `NetworkBehaviour` on `NetworkManager` or its children. Networked logic on separate GameObjects with `NetworkObject` (e.g. `GameplaySystems`).
- **Connection start:** `ConnectionHUD` (and any new entry points) must call `NetworkBootstrap.PrepareSessionConnection` before `StartHost`/`StartClient`. Do not use `NetworkBootstrap.StartHost` for Relay flows — it overwrites relay transport.
- **Player spawn:** Deferred until match start; use `PlayerSpawnService` + `SpawnAsPlayerObject` on the prefab's `NetworkObject`.
- **NGO 2.13:** Use `NetworkObject.InScenePlaced`, not `IsSceneObject`. Avoid invalid `GetComponent() ?? AddComponent()` as a standalone statement — use helper patterns (`GetOrAdd` where present).
- **Enemies:** Server moves transforms; prefer `NetworkVariable` position sync with `NetworkTransform` **disabled** unless owner authority is aligned.
- **URP:** No hard dependency on URP asm in runtime scripts if it causes compile breaks — use prefab setup or reflection for optional components.
- **UI rule:** uGUI + TMP with `[SerializeField]` hooks; IMGUI fallback only when references unassigned. **Do not** put `<color=` / `<b>` markup in IMGUI strings — use `ImGuiUi` (`GUI.color` / bold style).
- Update **README.md** when architecture or player-facing flow materially changes.
- Read **`gameplay-mvp-runtime`** before changing spawn/waves/castles/match start.

## Skills Layout

| Skill | When to read |
|-------|----------------|
| `project-overview` | Status, scope, modes |
| `network-architecture` | Stack, authority, approval, hierarchy |
| `session-flow` | Host/join → lobby → match → (future) end |
| `synchronization-strategy` | Per-system sync choices |
| `implementation-roadmap` | Phases and checkboxes |
| `gameplay-mvp-runtime` | SampleScene loop, castle names, pitfalls |
| `unity-project-setup` | URP, Input System, NGO API, pink materials |
| `unity-ecs-patterns` | Future DOTS/perf work — **not** default for current gameplay code |

Postmortems: `.agents/postmortems/`.

## Networking Guidance

- Event-driven match phase (`SessionManager`, `GameplayMatchController`).
- Host validates shots and spawns; clients own input and local camera.
- Scene anchors: `Castle 1` (blue), `Castle 1 (1)` (red); child `Tower` = FPS roof spawn; `Tower (1)` = gate; per-team enemy lanes (see `gameplay-mvp-runtime`).
- **Lobby cap:** `LobbyLimits.MaxPlayers` (2); Relay and approval use the same limit.

## Known Open Decisions

- Lobby listing backend vs join-code-only.
- ~~Max players per session.~~ **Set to 2** (`LobbyLimits`).
- Dedicated gameplay scene naming and loading.
- Dedicated server vs host-only.

## Scope Guardrail

AI may implement and extend **existing** gameplay and networking systems. Do not assume tower placement, end-of-match, or full client prediction are finished unless code and skills say so.