# NEMESIS PROTOCOL

> **A dark-fantasy boss-fighter where the dragon learns how you play—and mutates to counter you.**

Built with **Unity 6 (URP, C# / .NET Standard 2.1)** and **ML-Agents**, with zero Python or CUDA required in the shipped Windows build.

![Nemesis Protocol — Sunken Colosseum Key Art Showcase](docs/showcase_colosseum.jpg)
*Key art showcase: **Vexarion, The Adaptive Wyrm** confronting **The Ashen Hunter** inside the Sunken Colosseum beneath a glowing floor prediction reticle.*

---

## In-Game Gameplay

![Nemesis Protocol — Live In-Game Screenshot](docs/gameplay_screenshot.jpg)
*Actual Unity 6 gameplay: **Vexarion (DNA Gen 104)** with active **Obsidian Armor (89%)**, radial ground fissure crack & flying stone debris, flickering ember braziers, glowing rune rings, and **The Ashen Hunter**.*

---

## What It Is

**Nemesis Protocol** pits you—**The Ashen Hunter**—against **Vexarion, The Adaptive Wyrm** inside a 90m ruined stone amphitheater. Rather than fighting a fixed pattern script, Vexarion continuously tracks your habits over a rolling 30-second window (directional dodge bias, ranged spam, melee greed, engagement distance, and healing thresholds) and adapts both its **combat decisions** and its **body**.

### Adaptive Dragon Mutations

![Vexarion's Three Adaptive Mutations](docs/showcase_mutations.jpg)
*Concept showcase of Vexarion's three mutation states triggered by player habits.*

| Mutation | Emissive Telegraph | Triggered By | Counter Effect |
| :--- | :--- | :--- | :--- |
| **Baseline** | Electric Cyan (`#00F0FF`) | Default state | Balanced attacks & strafing |
| **Obsidian Armor** | Molten Amber (`#FF6B2B`) | Ranged spam (`RangedUptimeRatio > 0.55`) | Extrudes dorsal obsidian plates, lowers ranged damage (`1.0× → 0.4×`), reflects bolts via **Obsidian Aegis** (`1.35×` speed) |
| **Hunter Tail IK** | Crimson Red (`#FF3B30`) | Directional dodge abuse (`DodgeLeft/Right > 0.55`) | Scales up the dormant barbed tail blade and punishes side-rolls with wide **Tail Whip Sweeps** |
| **Kinetic Fissure Aura** | Ultraviolet (`#B026FF`) | Melee greed (`MeleeGreedRatio > 0.55`) | Widens the glowing chest core and adds a radial shockwave slam to **Crushing Bite** |

---

## Core Architecture & Features

- **Rolling 30s Habit Tracker (`HabitTracker.cs`)** — Zero-allocation timestamped queues tracking 12 behavioral metrics (`HabitVector`) with isolated per-arena events for parallel training.
- **Hybrid AI Brain (`BossAgent.cs` + `OnlineAdapter.cs`)** — Combines an exported **Unity Inference / Sentis `.onnx` PPO policy** (`VexarionDragon.onnx`, 28 observations → 2 continuous move + 6 discrete actions) with a pure-C# online policy-gradient adapter (`OnlineAdapter`) that evolves weights and feint delays between rounds. Falls back cleanly to a built-in habit-reading heuristic AI when no model is attached.
- **Shareable Boss DNA (`BossDNAPersistence.cs`)** — Automatically persists evolved DNA to `vexarion_dna.bin` and encodes/decodes GZip + Base64 **`NEMS-`** share codes so you can copy/paste mutated dragons with friends.
- **Neural Telemetry HUD (`[TAB]`)** — Displays live Softmax action probabilities, 3 mutation gauges, top detected player habit, DNA export/import controls, and drives the **Ground Prediction Heatmap** shader directly on the Colosseum floor.
- **Procedural Dark-Fantasy Vertical Slice** — Custom URP HLSL shaders (`ArenaHeatmap`, `DragonObsidian`, `NightStormSkybox`, `ObsidianAegisShield`, `SlashArc`, `CrackedFissure`, `SoftParticle`), procedurally sculpted articulated dragon & hunter meshes (with real `Mut_ObsidianSpikes` and `Mut_ChestFissureVent` blendshapes), PBR scale/wing/blade/stone maps, Bloom/ACES/Vignette post-processing, mesh slash arcs, ground crack fissures with flying debris, cyan breath mist, hitstop, screen shake, flickering ember braziers, and synthesized SFX + dynamic boss drone.
- **Full Combat Loop** — Stamina-based dodge-rolls with i-frames, Runed Greatsword swings, Arcane Wrist-Crossbow, 3 Crimson Flasks per round, balanced boss attack cooldowns, title screen, and pause menu (`ESC`).

---

## Controls

| Action | Keyboard / Mouse | Gamepad |
| :--- | :--- | :--- |
| Move | `W` `A` `S` `D` | Left Stick |
| Dodge-Roll (i-frames) | `Space` | South Button (`A` / `Cross`) |
| Runed Greatsword (Melee) | `Left Click` / `J` | West Button (`X` / `Square`) |
| Arcane Crossbow (Ranged) | `Right Click` / `K` | East Button (`B` / `Circle`) |
| Crimson Flask (Heal) | `R` / `Q` | North Button (`Y` / `Triangle`) |
| Neural Telemetry & Heatmap | `Tab` | — |
| Pause / Volume | `Esc` | — |

---

## Quick Start (Unity 6)

1. Open the repository in **Unity 6 (`6000.7.1f1`)**.
2. Click **`Tools → Nemesis Protocol → Build Colosseum (Playable — Full VFX & AI)`**.
   - Generates sculpted meshes/textures under `Assets/_Project/GeneratedArt/`, rebuilds `CrossbowBolt.prefab` and `Assets/_Project/Scenes/Colosseum.unity`, and auto-wires `Assets/_Project/Models/VexarionDragon.onnx`.
3. Press **Play** and click **Enter the Colosseum**.

### Building a Standalone Windows `.exe`

1. Open **`File → Build Profiles`**.
2. Ensure **only** `Assets/_Project/Scenes/Colosseum.unity` is checked (at index `0`).
3. Select **Windows** and click **Build** into a folder outside `Assets/` (e.g. `Builds/Windows/`).

> **Distribution tip:** Standalone builds are excluded from Git via `.gitignore` (`Builds/`). To let others play without building from source, zip the output folder (`NemesisProtocol-Windows.zip`) and upload it under **GitHub → Releases** (or itch.io).

---

## Retraining Vexarion (ML-Agents PPO)

Requires **Python 3.10.x** (left outside the shipped Unity build).

1. In Unity, run **`Tools → Nemesis Protocol → Build Colosseum (Training — 4x Parallel)`**.
2. In PowerShell, launch the trainer (automatically creates `training/.venv` and installs `mlagents==1.1.0` + `setuptools==80.9.0`):
   ```powershell
   .\training\train_vexarion.ps1 -RunId vexarion_v2
   ```
3. When it prints `Listening on port 5004`, press **Play** in Unity.
   - During training, `BossAgent` isolates events per arena and automatically bypasses `OnlineAdapter` so PPO receives clean on-policy feedback.
   - Resume an interrupted run anytime with `-Resume`.
4. Copy `results\<RunId>\VexarionDragon.onnx` into `Assets/_Project/Models/VexarionDragon.onnx` and rebuild the playable scene.

---

## Project Layout

```text
Assets/_Project/
├── Editor/                  # NemesisGrayboxBuilder & ProceduralArtGenerator
├── GeneratedArt/            # Sculpted meshes (with blendshapes), PBR maps, Volume Profile
├── Materials/               # URP materials
├── Models/                  # Exported VexarionDragon.onnx brain
├── Prefabs/                 # CrossbowBolt prefab
├── Scenes/                  # Colosseum.unity & Colosseum_Training_4x.unity
├── Scripts/
│   ├── AI/                  # HabitTracker, OnlineAdapter, BossAgent, BossDNAPersistence
│   ├── Boss/                # BossCombatController, MutationController, DragonProceduralAnimator
│   ├── Core/                # CombatContracts, HealthComponent, Hitbox, Projectile, VFX, Audio, Camera
│   ├── Player/              # PlayerController, HunterProceduralAnimator, TrainingDummyBot
│   └── UI/                  # CombatHUD, TelemetryHUD, GameFlowManager
└── Shaders/                 # ArenaHeatmap, DragonObsidian, NightStormSkybox, ObsidianAegisShield, SlashArc, CrackedFissure, SoftParticle
training/
├── boss_config.yaml         # PPO hyperparameters
└── train_vexarion.ps1       # One-command Python 3.10 venv + trainer launcher
docs/
├── gameplay_screenshot.jpg  # Actual Unity 6 gameplay screenshot
├── showcase_colosseum.jpg   # Key art showcase
└── showcase_mutations.jpg   # Adaptive mutations showcase
```
