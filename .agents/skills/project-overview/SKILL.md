---
name: project-overview
description: "Use when: you need the high-level game concept, target platform, game modes, repository status, or a quick summary of what this Unity multiplayer project is building."
---

# Project Overview

## Summary

Unity 6 PC multiplayer tower defense with FPS on the rooftop. **Two players** (blue vs red) host/join, ready in lobby, then defend their castle from tower-top hitscan while **both sides** spawn colored minions that march on the **opponent’s** castle (escalating waves, castle HP).

## Planned Modes (long-term)

- PvE survival competition
- PvP attack and defend
- Co-op defense

**Current MVP** exercises a single-host wave defense loop in `SampleScene` (no mode selector yet).

## Current Repository State (as of lobby → gameplay MVP)

### Implemented

- Networking: `NetworkBootstrap`, `SessionManager`, `PlayerData`, Relay + Direct IP `ConnectionHUD`
- Lobby: ready state, host match start
- In-scene gameplay start (no gameplay scene load by default)
- Player prefab: tower-top move/look/shoot, URP local camera; spawn on own castle FPS `Tower` roof
- Dual-lane waves: blue minions from `Castle 1`, red from `Castle 1 (1)`; escalating count + speed
- Castle HP, IMGUI gameplay HUD (wave, threats, HP bar)
- Server-authoritative hitscan damage

### Not yet implemented

- End-of-match summary and return to lobby
- Tower placement / build economy
- Dedicated gameplay scene or map rotation
- Score/resource UI polish
- DOTS/ECS gameplay (uses **MonoBehaviour + NGO** today)

## Key paths

- Scene: `Assets/Scenes/SampleScene.unity`
- Gameplay: `Assets/Scripts/Gameplay/`
- Networking: `Assets/Scripts/Networking/`
- UI: `Assets/Scripts/UI/`
- Docs: `README.md`, `AGENTS.md`, `.agents/skills/`, `.agents/postmortems/`

## Constraints

- Target platform: PC
- Primary language: C#
- Unity `6000.4.2f1`, NGO host-client authority