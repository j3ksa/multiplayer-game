# Postmortem: Lobby → Playable Gameplay MVP (SampleScene)

## Goal

After host lobby start, each player should:

- See tower-top FPS view (camera, move, look, shoot).
- Face host-authoritative enemy waves marching toward the player's castle.
- Play in the same scene (no dedicated gameplay scene reload).

## What Was Broken (Root Causes)

### 1. Compile errors blocked all new gameplay logic

- NGO 2.13: `NetworkObject.IsSceneObject` is `bool?` → use `InScenePlaced`.
- Invalid statement: `GetComponent<T>() ?? AddComponent<T>()` used as a bare statement.
- URP type reference from runtime assembly → use reflection or prefab setup, not `using UnityEngine.Rendering.Universal` in `Assembly-CSharp`.
- `SpawnAsPlayerObject` is on `NetworkObject`, not `NetworkSpawnManager`.

**Symptom:** UI hid on match start, but no spawn/waves/camera fixes ran (stale or missing assembly).

### 2. Match start hid UI before gameplay started

- `SessionManager.IsMatchStarted` + `BeginGameplayClientRpc` hide lobby/menu on **all** clients.
- Player spawn + waves only ran on host via `GameplayMatchController` → easy to get “empty screen” if spawn failed.

### 3. Players spawned in lobby (wrong lifecycle)

- `ConnectionHUD` called `NetworkManager.StartHost()` without connection approval.
- Scene had `AutoSpawnPlayerPrefabClientSide: 1`, `ConnectionApproval: 0`.
- `PlayerSpawnService` skipped clients that already had a `PlayerObject`.

**Fix:** `NetworkBootstrap.PrepareSessionConnection()` before every host/client start (Relay transport untouched).

### 4. Missing / broken content wiring

- **Enemy prefab:** invalid YAML file IDs → Unity lost references (`WaveSpawner` “Enemy prefab not assigned”).
- **URP package** was not in `manifest.json` while scene used URP → pink materials, missing script warnings on Main Camera / lights / volume.
- **Castle materials** used Built-in Standard shader → magenta ground.
- Castle FBX import: `addColliders: 0` → player fell through geometry until runtime mesh colliders.

### 5. Camera and input

- Player camera lacked URP `UniversalAdditionalCameraData`; scene Main Camera disabled → “Display 1 no cameras rendering”.
- Input System package missing while **Active Input Handling = Both**.
- Movement/look gated on `IsOwner` only while camera used `IsLocalPlayer`; ownership not always set on spawn.
- `GameplayInput` reads `Keyboard.current` / `Mouse.current` with legacy fallback.

### 6. Enemy movement not replicated

- `NetworkTransform` on enemies fought server-side `transform.position` writes.
- **Fix:** disable enemy `NetworkTransform`; sync via `NetworkVariable<Vector3>` + yaw in `EnemyMovement`.

### 7. Spawn/target semantics (design iteration)

- First iteration: spawn near player tower (debug).
- Desired loop: spawn at **`Tower (1)` inside `Castle 1 (1)`**, march to **`Tower (1)` inside `Castle 1`**.
- `GameplayRuntimeBootstrap.EnsureSpawnRegistry()` resolves castle transforms by name and rewrites spawn points each boot.

## What Works Now (MVP)

| System | Implementation |
|--------|----------------|
| Connect | Relay + Direct IP via `ConnectionHUD`; approval via `PrepareSessionConnection` |
| Lobby | `SessionManager` + `LobbyUI` ready + host start |
| Match start | `GameplayMatchController` → `PlayerSpawnService` + `WaveSpawner` (host only) |
| Player | `Assets/Prefabs/Player.prefab` — motor, look, weapon, presentation |
| Enemies | `Assets/Prefabs/Enemy.prefab` — waves from enemy castle tower toward player castle |
| Shooting | Owner RPC → host raycast → `EnemyHealth`; local + RPC tracers |
| Scene setup | `GameplayRuntimeBootstrap`, `EnvironmentRuntimeSetup`, optional `Tools/Multiplayer/Setup Gameplay Prefabs And Scene` |

## Packages Added During Fix

- `com.unity.render-pipelines.universal` `17.4.0`
- `com.unity.inputsystem` `1.19.0`

## Editor Checklist (Humans)

1. **Project Settings → Player → Active Input Handling:** `Both` (requires Input System package).
2. Link **Unity Gaming Services** for Relay if using join codes.
3. If pink materials persist: **Edit → Rendering → Materials → Convert Selected Built-in Materials to URP**.
4. Missing scripts on scene objects: re-add URP components (`Universal Additional Camera Data`, `Universal Additional Light Data`, `Volume`).
5. Tweak spawn drama: move `SpawnPoints/EnemySpawns` children or adjust `GameplayRuntimeBootstrap` castle name lookups (`Castle 1`, `Castle 1 (1)`, child `Tower (1)`).

## Open Follow-Ups

- [ ] End-of-match UI and return to lobby.
- [x] Player castle damage when minions reach gate — see `two-player-teams-castle-waves.md` (`CastleHealthManager`).
- [ ] Score + wave HUD polish (Canvas, not only IMGUI); partial IMGUI in `GameplayHUD`.
- [ ] Optional dedicated gameplay scene (`SessionManager.loadSceneOnMatchStart`).
- [ ] Replace runtime material/collider hacks with one-time Editor setup + committed scene YAML.
- [ ] Multi-client playtest (client ownership, tracer RPC dedup).

## Lessons for Future AI Contributors

1. **Always verify Unity compiles** before debugging runtime — lobby UI is not proof gameplay scripts loaded.
2. **Never bypass `NetworkBootstrap` approval** when using custom Relay transport setup.
3. **Do not use NGO 2.13 `IsSceneObject` in conditions** — use `InScenePlaced`.
4. **URP projects need URP package + URP shaders** on materials; default Standard = pink.
5. **Enemy/player movement authority:** if server moves transforms, align with NGO sync (disable conflicting `NetworkTransform` or use owner authority correctly).
6. **Scene anchors:** prefer named hierarchy (`Castle 1 (1)` / `Tower (1)`) over hard-coded world coords when bootstrap runs.