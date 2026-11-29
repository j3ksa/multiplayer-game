---
name: unity-project-setup
description: "Use when: fixing pink materials, missing URP scripts, Input System errors, or first-time Unity 6 package setup for this repository."
---

# Unity Project Setup (Unity 6 + URP + NGO)

## Required packages (manifest.json)

- `com.unity.netcode.gameobjects` `2.13.3`
- `com.unity.transport` `2.7.4`
- `com.unity.render-pipelines.universal` `17.4.0` (matches Unity 6000.4)
- `com.unity.inputsystem` `1.19.0`
- Unity Relay / Authentication / Core (see `Packages/manifest.json`)

## Player Settings

- **Active Input Handling:** `Both` (requires Input System package installed).
- Restart Editor after changing input mode.

## URP

- Project uses URP (`PC_RPAsset`, `UniversalRenderPipelineGlobalSettings`).
- Materials must use **URP Lit** (or compatible), not Built-in Standard.
- Runtime `EnvironmentRuntimeSetup` can upgrade shaders in Play Mode; prefer converting assets in Editor once.

## NGO 2.13 API notes

- Use `NetworkObject.InScenePlaced` instead of obsolete `IsSceneObject`.
- Spawn player with `Instantiate` + `NetworkObject.SpawnAsPlayerObject(clientId, destroyWithScene)`.
- Do not attach `NetworkBehaviour` to `NetworkManager` hierarchy.

## Scene object hygiene

If Inspector shows **Missing (Script)** on Main Camera, Directional Light, Global Volume:

1. Remove missing component.
2. Re-add: `Universal Additional Camera Data`, `Universal Additional Light Data`, `Volume` (+ profile).

## Castle FBX

Castle meshes under `Assets/Castle/` should import with **Generate Colliders** when possible (`addColliders: 1`, `isReadable: 1` in `.meta`) so physics matches art without relying only on runtime `MeshCollider` injection.

## Services

Relay host/join needs Unity Gaming Services project linked (**Edit → Project Settings → Services**).