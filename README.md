# Mobile 3D Tactical Shooter: Depo Operasyonu (Taktik TDM)

[![License: MIT](https://img.shields.io/badge/License-MIT-yellow.svg)](LICENSE)
[![Unity 6](https://img.shields.io/badge/Unity-6000.3%20LTS-black.svg)](https://unity.com/)
[![URP](https://img.shields.io/badge/render%20pipeline-URP%2017-blue.svg)](Packages/manifest.json)
[![Android ARM64](https://img.shields.io/badge/Android-ARM64%20%7C%20Vulkan-3ddc84.svg)](#android-arm64-optimization)
[![C#](https://img.shields.io/badge/language-C%23-9b4f96.svg)](Assets/Scripts)

**Depo Operasyonu: Taktik TDM** is a landscape **4v4 team deathmatch** mobile shooter built with **Unity 6 and the Universal Render Pipeline**. The player fights alongside three AI teammates against four enemy bots inside a large industrial warehouse lit by skylight shafts and hanging lamps. The game is designed for phones (developed and tested for the Poco X7 Pro) with multi-touch controls, 120 FPS targets and a dark glassmorphic Turkish UI.

![Gameplay](docs/gameplay.jpg)

| Lobby and weapon select | AWM scope (4x / 8x) | Warehouse layout |
| --- | --- | --- |
| ![Lobby](docs/lobby.jpg) | ![Scope](docs/scope.jpg) | ![Map overview](docs/map_overview.jpg) |

> **About this repository.** This is the gameplay source of the project: all C# runtime scripts, editor build tooling, custom shaders and the package manifest, plus screenshots from real builds. The heavy art (GLB models, 4K PBR texture sets, HDRI, audio) is not included because of size, so the scenes cannot be opened as-is. The code is published to document the architecture and to be reused in other Unity mobile shooters.

## Gameplay

- **Mode:** 4v4 TDM, first team to **40 kills** wins, **5 minute** time limit, respawns with short spawn protection.
- **Weapons:**

| Weapon | Role | Damage | Headshot | RPM | Magazine |
| --- | --- | --- | --- | --- | --- |
| M4A1 | Balanced assault rifle, red dot | 27 | 2.0x | 780 | 30 |
| AK-47 | High damage, hard recoil | 35 | 2.0x | 600 | 30 |
| AWM | Bolt-action sniper, 4x / 8x scope | 120 | 2.5x | 45 | 5 |

## Architecture

~~~text
                     +-------------------+
                     |   MatchManager    |  teams, score, timer, spawns, NavMesh build
                     +---------+---------+
                               |
        +----------------------+-----------------------+
        |                                              |
 +------+-------+                              +-------+------+
 | PlayerController |  <-- TouchControls       |    BotAI     |  NavMeshAgent
 | move, look, jump |      floating joystick   | patrol /     |
 | crouch, sprint   |      right-half look     | engage /     |
 +------+-------+                              | hunt / retreat|
        |                                      +-------+------+
 +------+-------+                                      |
 | PlayerWeapon |  viewmodel, recoil, ADS, reload      |
 +------+-------+                                      |
        |                                              |
        +------------------+---------------------------+
                           |
                    +------+------+        +---------+
                    |   Combat    |------->|   FX    |  tracers, impacts, muzzle flash
                    | hitscan ray |        +---------+
                    +------+------+
                           |
                    +------+------+        +---------+
                    |    Actor    |<-------|   HUD    |  score, minimap, kill feed, hit markers
                    | hp, team    |        +---------+
                    +-------------+
~~~

### Source map

| File | Responsibility |
| --- | --- |
| Assets/Scripts/Core/MatchManager.cs | Match flow, 4v4 bot spawning, score and timer, runtime NavMesh baking |
| Assets/Scripts/Core/Actor.cs | Shared base for player and bots: health, team, aim/head points, stats |
| Assets/Scripts/Core/PlayerController.cs | First-person movement with CharacterController, camera, recoil application, respawn |
| Assets/Scripts/Core/TouchControls.cs | Raw multi-touch: floating left joystick, right-half look, fire/ADS/jump/crouch/reload buttons (the fire button also drags the camera) |
| Assets/Scripts/Core/Weapons.cs | Weapon definitions: damage, headshot multiplier, RPM, magazine, recoil, spread, ADS FOV |
| Assets/Scripts/Core/PlayerWeapon.cs | Viewmodel animation (bob, sway, recoil kick, reload, bolt, weapon switch), shooting, ammo |
| Assets/Scripts/Core/Combat.cs | Hitscan ballistics: spread, raycasts, separate head hit zones, friendly-fire detection |
| Assets/Scripts/Core/BotAI.cs | Cover-aware bot: patrol, engage (strafe + burst fire), hunt last known position, retreat to cover |
| Assets/Scripts/Core/SoldierVisual.cs | Rigged operator: native idle/combat clips through a Playable mixer plus procedural locomotion/aim layer |
| Assets/Scripts/Core/FX.cs | Tracers, bullet impacts, sparks, smoke and muzzle flashes |
| Assets/Scripts/Core/Settings.cs | Persistent settings: sensitivity, ADS sensitivity, quality, FPS cap, aim assist |
| Assets/Scripts/Core/GameAssets.cs | Runtime asset registry (prefabs, audio clips, icons) |
| Assets/Scripts/Core/AutoTest.cs | Headless smoke test enabled only with the -autotest command-line flag |
| Assets/Scripts/UI/HUD.cs | In-match HUD: score bar, timer, minimap, kill feed, ammo, health, hit markers, pause and end screens |
| Assets/Scripts/UI/LobbyController.cs | Lobby: operator showcase, weapon selection with stat bars, settings |
| Assets/Scripts/UI/UIF.cs | Small UGUI factory for the dark glassmorphic UI, safe-area handling |
| Assets/Shaders/ | Lightweight additive and alpha-blended particle shaders for mobile FX |
| Assets/Editor/BuildWarehouseGame.cs | Scripted project setup, procedural scene building and Android/Linux builds |
| Assets/Editor/DepoAssetPostprocessor.cs | Automatic Android texture import settings (ASTC compression, mipmaps, normal maps) |
| Assets/Editor/ShotTaker.cs, ModelInspector.cs | Offline screenshot and model inspection tools |

## Technical highlights

### Touch controls
Raw Input.touches are used instead of virtual joysticks from the UI, so several fingers work at once: move with a floating joystick on the left half, look by dragging on the right half, and keep aiming while holding the fire button.

### Weapon recoil and ballistics
Each weapon has its own recoil pitch/yaw, hip-fire and ADS spread, ADS FOV and fire rate. Shots are hitscan traces from the camera with separate head hit zones; recoil kicks the camera and the viewmodel and recovers smoothly. The sniper adds bolt cycling and a two-step scope zoom.

### Bot AI
Bots use NavMeshAgents and a four-state brain (patrol, engage, hunt, retreat). They strafe while firing in bursts, have skill-dependent reaction times and accuracy, chase the last known position of a lost target and fall back to cover when hurt.

### Rendering and PBR
URP with PBR materials (albedo, normal, metallic/smoothness, AO), an HDRI sky, volumetric-looking light shafts, post-processing and team-colored operator accents.

### Dark glassmorphic HUD
The UI is built in code through the UIF factory: translucent dark glass panels with thin borders, gold/blue/red accents, safe-area fitting for notches and punch-hole cameras.

## Android ARM64 optimization

Configured by Assets/Editor/BuildWarehouseGame.cs and DepoAssetPostprocessor.cs:

- **IL2CPP** scripting backend, **ARM64** only
- Android min SDK 26, target SDK 35
- **Vulkan** first, OpenGLES3 fallback
- **ASTC 6x6** texture compression (ASTC 5x5 for normal maps), mipmaps and anisotropic filtering
- GPU skinning, target frame rate selectable up to 120 FPS, vSync off
- Landscape only, fullscreen, render outside safe area

Release signing is read from environment variables (DEPO_KEYSTORE_PATH, DEPO_KEYSTORE_PASS, DEPO_KEYALIAS_NAME, DEPO_KEYALIAS_PASS); no keystore or password is stored in this repository.

## Requirements

- Unity **6000.3 LTS** (project built with 6000.3.31f1)
- Packages: Universal RP 17.3, AI Navigation 2.0, glTFast 6.22, uGUI 2.0 (see Packages/manifest.json)

## Credits

3D models and PBR textures come from free sources such as Poly Haven and Sketchfab (CC0 / CC-BY where applicable). Please check each asset's license before redistributing art.

## License

Code is released under the [MIT License](LICENSE).
