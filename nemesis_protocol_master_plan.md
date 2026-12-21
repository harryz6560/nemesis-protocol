# Master Implementation Plan: *NEMESIS PROTOCOL*

**Repository:** `nemesis-protocol`  
**Target Engine:** Unity 6 (Universal 3D / URP, C# / .NET Standard 2.1)  
**Target Platform:** Steam (Windows PC & Steam Deck — Zero Python/CUDA in shipped build)  
**Source of Truth:** `Assets/_Project/Scripts/Core/CombatContracts.cs`

---

## 1. Visual Identity & Character Bible

### A. The Boss: *VEXARION, THE ADAPTIVE WYRM*
* **Archetype:** Colossal quadruped Western dragon (~6m tall at the shoulder, ~18m wingspan) with jagged obsidian-slate scales, heavy horned skull, tattered leathery wings, and glowing subterranean fissures.
* **Emissive Telegraphing:**
  * **Baseline:** Electric Cyan (`#00F0FF`) fissures pulsing steadily across the chest and jaws.
  * **Obsidian Armor (`ObsidianArmor`):** Molten Amber (`#FF6B2B`) erupting along dorsal/shoulder crystals (counters ranged spam).
  * **Hunter Tail IK (`HunterTailIK`):** Crimson Red (`#FF3B30`) surging down the barbed tail and wing-spurs (counters directional dodge abuse).
  * **Kinetic Fissure Aura (`KineticFissureAura`):** Ultraviolet (`#B026FF`) venting from the split ribcage/chest core (counters melee greed).

### B. The Player: *THE ASHEN HUNTER*
* **Scale & Kit:** ~1.8m tall dark-fantasy slayer with a tattered cloak, **Runed Greatsword** (melee), **Arcane Wrist-Crossbow** (ranged), **Dodge-Roll** (0.35s duration, 0.22s i-frames), and **Crimson Flask** (0.6s heal lock).

### C. The Arena: *THE SUNKEN COLOSSEUM*
* **Geometry:** 20m–25m radius ruined circular stone amphitheater with broken pillars, cracked flagstones, and a projected **Ground Prediction Heatmap** shader when Neural Telemetry (`[TAB]`) is active.

---

## 2. 3D Model Building & Unity 6 Asset Pipeline

### Dragon Rigging & Blendshapes (Blender → Unity 6)
1. **Rig Type:** Export `.fbx` → Unity Import Settings → **Rig → Animation Type: `Generic`**.
2. **Required Bones:** `Root`, `Spine_01..03`, `Neck_01..03`, `Head`, `Jaw`, `L/R_Wing_01..03`, `L/R_FrontLeg`, `L/R_BackLeg`, `Tail_01..06`.
3. **Blendshapes (Shape Keys):**
   * Index `0` (`Mut_ObsidianSpikes`): Extrudes jagged obsidian plates along neck, shoulders, and forelegs.
   * Index `1` (`Mut_ChestFissureVent`): Widens chest fissures to expose the glowing core.
4. **Dormant IK Socket:** Parent barbed tail mesh (`HunterTailRoot`) to `Tail_06`, scaled to `(0.001, 0.001, 0.001)` by default.
5. **Unity `Animation Rigging`:**
   * `MultiAimConstraint` on `Head` and `Neck_03` targeting the Player.
   * `TwoBoneIKConstraint` on `Tail_04 → Tail_05 → Tail_06` targeting `TailIKTarget`.
6. **URP Shader Graph (`Assets/_Project/Shaders/SG_DragonObsidian.shadergraph`):**
   * Inputs: `_BaseMap`, `_NormalMap`, `_FissureMask`, `_ArmorProgress` (0–1), `_AuraProgress` (0–1), `_FissureColor` (HDR).

---

## 3. Global Rules for Coding Agents

1. Target **Unity 6 (URP, C# / .NET Standard 2.1)**.
2. **NEVER** modify `Assets/_Project/Scripts/Core/CombatContracts.cs`.
3. **NEVER** output `.unity`, `.prefab`, `.meta`, or `.mat` YAML files.
4. **NEVER** use `Rigidbody.velocity` (deprecated in Unity 6); always use `Rigidbody.linearVelocity`.
5. **NEVER** use `GameObject.Find()` or `FindObjectOfType()` in `Update()`. Use `[SerializeField]` or `CombatEvents`.
6. Output complete, compilable C# code with zero `// TODO` stubs.

---

## 4. Development Tickets

### TICKET-01: Core Contracts & Event Bus *(COMPLETED)*
* **File:** `Assets/_Project/Scripts/Core/CombatContracts.cs`
* **Namespace:** `NemesisProtocol.Core`
* **Status:** Completed. Defines `PlayerCombatState`, `DodgeDirection`, `BossAction`, `MutationType`, `HabitVector` (12 floats), `BossTelemetrySnapshot`, `IDamageable`, and `CombatEvents`.

---

### TICKET-02: Rolling 30-Second Habit Tracker
* **File:** `Assets/_Project/Scripts/AI/HabitTracker.cs`
* **Namespace:** `NemesisProtocol.AI`
* **Depends On:** `CombatContracts.cs`
* **Spec:**
  1. `MonoBehaviour` subscribing to `CombatEvents.OnPlayerDodged`, `OnPlayerAttacked`, and `OnPlayerHealed` in `OnEnable()` and unsubscribing in `OnDisable()`.
  2. Tracks player events over `[SerializeField] private float windowSeconds = 30f` using lightweight timestamped queues (no per-frame LINQ allocations).
  3. Accepts `[SerializeField] private Transform playerTransform`, `[SerializeField] private Transform bossTransform`, and `[SerializeField] private float arenaRadius = 20f` to sample normalized engagement distance every `0.25f`s.
  4. Exposes `public HabitVector CurrentHabits { get; private set; }`.
  5. Smoothly ramps `MutationArmorLevel` (when `RangedUptimeRatio > 0.55f`), `MutationTailLevel` (when `DodgeLeftRatio` or `DodgeRightRatio > 0.55f`), and `MutationAuraLevel` (when `MeleeGreedRatio > 0.55f`) from `0f` to `1f`, raising `CombatEvents.RaiseMutationLevelChanged` whenever a level changes by `>= 0.02f`.
  6. Includes `public string GetTopHabitSummary()` for the HUD and `public void ResetTracker()` for ML-Agents episode resets.

---

### TICKET-03: Health, Hitbox & Reflectable Projectile
* **File:** `Assets/_Project/Scripts/Core/HealthComponent.cs`
* **Namespace:** `NemesisProtocol.Core`
* **Depends On:** `CombatContracts.cs`
* **Spec:**
  1. `HealthComponent : MonoBehaviour, IDamageable` with `maxHp = 100f`, `isBoss` flag, `rangedDamageMultiplier = 1f` (clamped `0.1f..1f`), `IsInvulnerable`, `TakeDamage(float amount, Vector3 hitPoint, bool isRanged)`, `Heal(float amount)`, `SetInvulnerable(bool)`, `SetRangedDamageMultiplier(float)`, and `ResetHealth()`.
  2. Raises `CombatEvents.RaiseBossDamaged` or `CombatEvents.RaisePlayerDamaged` based on `isBoss`.
  3. Include `Hitbox : MonoBehaviour` (trigger collider with per-swing `HashSet<IDamageable>`, `Activate(float damage, bool isRanged, GameObject owner)`, `Deactivate()`) and `Projectile : MonoBehaviour` (`Rigidbody.linearVelocity`, `Launch(Vector3 dir, float speed, float damage, GameObject owner)`, `Reflect(Vector3 newDir, GameObject newOwner)` boosting speed `1.35x`) in the same file or adjacent files in `Assets/_Project/Scripts/Core/`.

---

### TICKET-04: Event-Driven Player Controller (*The Ashen Hunter*)
* **File:** `Assets/_Project/Scripts/Player/PlayerController.cs`
* **Namespace:** `NemesisProtocol.Player`
* **Depends On:** `CombatContracts.cs`, `HealthComponent.cs`
* **Spec:**
  1. Uses `CharacterController` + Unity `InputSystem` (`Move`, `Dodge`, `Melee`, `Ranged`, `Heal`).
  2. Supports bot control via `public bool useExternalBotInput = false;` and `public void InjectBotInput(Vector2 move, bool dodge, bool melee, bool ranged, bool heal)`.
  3. Exposes `public PlayerCombatState CurrentState { get; private set; }`.
  4. Dodge (`0.35s` duration, `0.22s` i-frames) calculates relative `DodgeDirection` and calls `CombatEvents.RaisePlayerDodged(dir)`.
  5. Melee (`0.12s` startup, `0.18s` active, `0.15s` recovery) activates `Hitbox` and calls `CombatEvents.RaisePlayerAttacked(false)`.
  6. Ranged (`0.5s` cooldown) spawns `Projectile` toward `lockOnTarget` and calls `CombatEvents.RaisePlayerAttacked(true)`.
  7. Heal (`0.6s` lock) heals `35f` HP and calls `CombatEvents.RaisePlayerHealed(health.NormalizedHp)`.
  8. `public void ResetPlayer(Vector3 spawnPos)` safely toggles `CharacterController.enabled` to teleport cleanly.

---

### TICKET-05: Dragon Boss Combat Controller
* **File:** `Assets/_Project/Scripts/Boss/BossCombatController.cs`
* **Namespace:** `NemesisProtocol.Boss`
* **Depends On:** `CombatContracts.cs`, `HealthComponent.cs`
* **Spec:**
  1. Executes all 6 `BossAction` moves via coroutines with optional `float feintDelay`:
     * `IdleOrStrafe`: Repositions/circles player.
     * `ClawSwipe`: Fast melee sweep (`14f` dmg).
     * `CrushingBite`: Heavy slam/bite (`28f` dmg; triggers `5.0m` radial shockwave if `KineticFissureAura` is active).
     * `WingedPounce`: Gap-closing lunge (`20f` dmg).
     * `TailWhipSweep`: Wide anti-dodge flank sweep (`22f` dmg).
     * `ObsidianAegis`: Raises armored wings for `1.0f`s; deflects incoming `Projectile` via `Reflect(...)`.
  2. Exposes `public bool IsBusy { get; private set; }` and `public event Action<BossAction, bool> OnActionCompleted;` (action, landedHit).

---

### TICKET-06: Pure C# Online Adaptation & `BossDNA`
* **File:** `Assets/_Project/Scripts/AI/OnlineAdapter.cs`
* **Namespace:** `NemesisProtocol.AI`
* **Depends On:** `CombatContracts.cs`
* **Spec:**
  1. Pure C# class (no `MonoBehaviour`, zero external dependencies).
  2. Maintains `float[6, 12] _weights`, `float[6] _feintDelays`, a 256-entry replay buffer, and `public int Generation { get; private set; }`.
  3. `RecordExperience(HabitVector habits, BossAction action, bool landedHit)`
  4. `EvolveBetweenRounds(int gradientSteps = 50, float learningRate = 0.02f)` updates weights and feint delays (`0f..0.25f`).
  5. `ApplyAdaptation(BossAction baseAction, HabitVector habits, out float feintDelay, out float[] normalizedScores)` applies Softmax and returns the adapted `BossAction`.
  6. `SerializeDNA()` / `DeserializeDNA(byte[] data)` with 4-byte `"NEMS"` header + version byte.

---

### TICKET-07: ML-Agents Dragon Brain (`BossAgent`)
* **File:** `Assets/_Project/Scripts/AI/BossAgent.cs`
* **Namespace:** `NemesisProtocol.AI`
* **Depends On:** `CombatContracts.cs`, `HealthComponent.cs`, `PlayerController.cs`, `HabitTracker.cs`, `BossCombatController.cs`, `OnlineAdapter.cs`
* **Spec:**
  1. Inherits from `Unity.MLAgents.Agent`.
  2. Exact **28-float** observation vector: 16 spatial/combat floats (relative position, distances, facing dot, boss/player normalized HP, 6-float one-hot `PlayerCombatState`) + 12 `HabitVector` floats via `CopyToArray`.
  3. Continuous actions `[0..1]`: `(moveX, moveZ)`. Discrete action `[0]`: `BossAction` (size 6).
  4. Routes runtime actions through `OnlineAdapter.ApplyAdaptation(...)` and raises `CombatEvents.RaiseTelemetryUpdated(snapshot)`.
  5. Rewards: `+1.0f` hit, `+1.5f` counter-habit hit, `-0.8f` damaged, `-0.1f` whiff, `-0.001f` step penalty, `±3.0f` on kill/death.

---

### TICKET-08: Dummy Bot Archetypes (Offline Training)
* **File:** `Assets/_Project/Scripts/Player/TrainingDummyBot.cs`
* **Namespace:** `NemesisProtocol.Player`
* **Depends On:** `CombatContracts.cs`, `PlayerController.cs`
* **Spec:**
  1. Drives `PlayerController.InjectBotInput(...)` across 6 archetypes (`LeftDodgeSpammer`, `RightDodgeSpammer`, `KitingArcher`, `GreedyMelee`, `PanicHealer`, `Balanced`).
  2. Randomly switches archetype every `25f`s mid-episode so Vexarion learns to read `HabitVector` rather than memorizing one pattern.

---

### TICKET-09: Procedural Dragon Mutation Controller
* **File:** `Assets/_Project/Scripts/Boss/MutationController.cs`
* **Namespace:** `NemesisProtocol.Boss`
* **Depends On:** `CombatContracts.cs`, `HealthComponent.cs`
* **Spec:**
  1. Subscribes to `CombatEvents.OnMutationLevelChanged`.
  2. Smoothly drives `bossMesh.SetBlendShapeWeight(0, armor * 100f)`, `SetBlendShapeWeight(1, aura * 100f)`, `bossHealth.SetRangedDamageMultiplier(Mathf.Lerp(1f, 0.4f, armor))`, `hunterTailRoot.localScale`, `tailIK.weight`, and `MaterialPropertyBlock` (`_ArmorProgress`, `_AuraProgress`, `_FissureColor`).

---

### TICKET-10: Neural Telemetry HUD & Ground Heatmap
* **File:** `Assets/_Project/Scripts/UI/TelemetryHUD.cs`
* **Namespace:** `NemesisProtocol.UI`
* **Depends On:** `CombatContracts.cs`, `HabitTracker.cs`
* **Spec:**
  1. Subscribes to `CombatEvents.OnTelemetryUpdated`.
  2. Toggles visibility with `[TAB]`, updates 6 Softmax action probability bars, 3 mutation bars (`Obsidian Armor`, `Hunter Tail IK`, `Kinetic Fissure Aura`), and displays `HabitTracker.GetTopHabitSummary()`.
  3. Updates colosseum floor shader (`_HeatmapCenter`, `_HeatmapRadius`, `_HeatmapIntensity`) via `MaterialPropertyBlock` using `snapshot.PredictedPlayerPos` and `snapshot.PredictionConfidence`.

---

### TICKET-11: Shareable Boss DNA Persistence
* **File:** `Assets/_Project/Scripts/AI/BossDNAPersistence.cs`
* **Namespace:** `NemesisProtocol.AI`
* **Depends On:** `OnlineAdapter.cs`
* **Spec:**
  1. Saves/loads `OnlineAdapter.SerializeDNA()` to `Application.persistentDataPath/vexarion_dna.bin`.
  2. Encodes/decodes GZip + Base64 shareable strings prefixed with `"NEMS-"` so players can share mutated dragons with friends.

---

## 5. Offline ML-Agents Training Config (`training/boss_config.yaml`)

```yaml
behaviors:
  VexarionDragon:
    trainer_type: ppo
    hyperparameters:
      batch_size: 1024
      buffer_size: 10240
      learning_rate: 3.0e-4
      beta: 5.0e-3
      epsilon: 0.2
      lambd: 0.95
      num_epoch: 3
      learning_rate_schedule: linear
    network_settings:
      normalize: true
      hidden_units: 256
      num_layers: 3
    reward_signals:
      extrinsic:
        gamma: 0.99
        strength: 1.0
    max_steps: 2000000
    time_horizon: 128
    summary_freq: 20000
```