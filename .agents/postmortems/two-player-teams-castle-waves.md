# Postmortem: 2-Player Teams, Castle/Wave UX, and Dual-Lane Minions

## Goal

- Cap sessions at **2 players** (host + client).
- Team colors (**blue / red**) on players, castles, and minions.
- Clean **IMGUI** lobby/menu (no literal `<color=…>` tags).
- **Dual-lane waves:** each player’s colored minions spawn at **their** castle and march on the **opponent’s** castle.
- **Escalating waves** (more minions and faster movement per wave).
- **Castle HP** when minions reach the defender’s gate; HUD for wave + HP.

## What Went Wrong

### 1. Player spawn height after Editor setup tool

**Cause:** `GetTowerRooftopSpawnPosition` used `tower.position + 19.85f` on Y. The FPS `Tower` pivot is at the **base** (~Y≈0.3 world), so spawns landed ~Y≈20 — **inside castle mesh**, not on the roof (~Y≈40).

**Symptom:** Camera inside geometry; no proper FPS view until fixes.

**Fix:** Rooftop position from **renderer bounds** (`bounds.max.y + offset`) in `TeamVisualUtility.GetTowerRooftopSpawnPosition`. **Re-apply** player spawn transforms every play in `GameplayRuntimeBootstrap` via `TeamVisualUtility.PlaceCastleRooftopPlayerSpawns` (do not trust stale scene `PlayerSpawn_*` only).

### 2. Scene Main Camera vs player camera

**Cause:** SampleScene `Main Camera` stayed enabled at match start while player `NetworkPlayerPresentation` had not yet taken over.

**Symptom:** View stuck at editor camera; “camera doesn’t snap to player.”

**Fix:** `GameplayMatchController.DisableSceneMainCamera()` on gameplay began; `PlayerSpawnService` calls `NetworkPlayerPresentation.RefreshLocalView()` after spawn/teleport.

### 3. IMGUI rich-text markup shown literally

**Cause:** Fallback `GUILayout.Label` strings used `<color=…>` / `<b>` without a rich-text `GUIStyle`.

**Symptom:** Visible tags in lobby/browser HUD.

**Fix:** `ImGuiUi` helpers (`LabelBold`, `LabelMuted`, `LabelColored`, `DrawFilledBar`) — use `GUI.color` and `FontStyle.Bold`, not markup strings.

### 4. Single enemy lane (wrong PvP model)

**Cause:** Original MVP spawned all minions near **red** castle marching to **blue** only.

**Symptom:** User expected blue minions from blue castle and red from red; alternating `spawnIndex % 2` colored random lanes without origin semantics.

**Fix:** `TowerSpawnRegistry` **per-team** spawn arrays (`blueTeamEnemySpawnPoints`, `redTeamEnemySpawnPoints`) and march targets (`blueMinionMarchTarget` → red gate, `redMinionMarchTarget` → blue gate). `WaveSpawner` spawns **pairs** per tick (one per team).

### 5. HUD enemy count included “your” minions

**Cause:** `CountAliveEnemies()` counted **all** `EnemyHealth` instances.

**Symptom:** “Enemies alive” included outgoing friendly-colored minions.

**Fix:** `MinionWaveUtility.CountLivingMinions(attackerTeamSlot)` where `attackerTeamSlot = GetAttackerTeamSlot(localCastleIndex)` — only minions **threatening the local player’s castle**.

### 6. Fixed-height gameplay HUD clipped text

**Cause:** `GUILayout.BeginArea(..., height: 118)` too small for multi-line content.

**Fix:** Vertical layout with tall `BeginArea` height; split wave lines; `DrawFilledBar` for castle HP.

## What Works Now

| Area | Implementation |
|------|------------------|
| Lobby size | `LobbyLimits.MaxPlayers = 2`; Relay allocation + `NetworkBootstrap` approval |
| Team color | `NetworkPlayerPresentation`, `TeamBaseVisuals`, `EnemyPresentation` |
| Player spawn | Roster index → `PlayerSpawn_*` on correct castle **FPS Tower** roof |
| Waves | `WaveSpawner`: `perTeam = base + waveIndex * extra`; `totalWaves`; speed via `EnemyMovement.ConfigureForWave` |
| Castle damage | `CastleHealthManager` (networked); `EnemyMovement` reach gate → damage opponent castle |
| HUD | `GameplayHUD`: castle HP bar, wave X/Y, threats-to-you count |

## Authoritative scene names

- **Blue team castle:** `Castle 1` (child FPS `Tower` = rooftop spawn; `Tower (1)` = gate marker).
- **Red team castle:** `Castle 1 (1)` (same child naming).
- **GameplaySystems:** `SessionManager`, `GameplayMatchController`, `WaveSpawner`, `CastleHealthManager`, `GameplayHUD`, `NetworkObject` (in-scene).

## Editor / AI checklist

1. After changing castles/towers, run **`Tools/Multiplayer/Setup Gameplay Prefabs And Scene`** or rely on runtime `EnsureSpawnRegistry` (player spawns refresh every boot).
2. **Never** use raw `<color=` in IMGUI strings; use `ImGuiUi`.
3. **Player rooftop:** use mesh **bounds**, not `tower.position + fixed Y`.
4. **WaveSpawner** on `GameplaySystems` must use new fields (`totalWaves`, `baseEnemiesPerTeam`, …) — old `WaveDefinition[]` in scene YAML is obsolete.
5. HUD “minions attacking you” must filter by **opponent team slot**, not total `EnemyHealth` count.

## Open follow-ups

- [ ] End match when castle HP hits 0 (win/loss UI).
- [ ] Canvas/TMP gameplay HUD instead of IMGUI-only.
- [ ] Wave-complete logic: wait only for threats per player vs all minions on map.
- [ ] Network sync of optional opponent castle HP on HUD.

## Lessons

1. Imported tower pivots are at the **base** — always derive walkable roof from **renderer bounds** or a dedicated empty spawn anchor.
2. **PvP minion lanes** need registry fields per team, not one `enemySpawnPoints` array.
3. **IMGUI** default labels do not parse Unity rich text; treat tags as literal.
4. Re-run or refresh spawn registry when scene tools write transforms once — runtime bootstrap should **recompute** anchors from castle hierarchy.