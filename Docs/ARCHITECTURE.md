# Starfall Interceptor — Architecture Overview

## 1. Core Telemetry & Ship-Agnostic Decoupling
- **`IShipTelemetry` & `ShipTelemetryData`** (`Assets/_project/script/Core/IShipTelemetry.cs`): `ShipControl` publishes an immutable `readonly struct` snapshot once per `LateUpdate` via `OnTelemetryUpdate`, avoiding per-frame allocations and decoupling simulation from HUD/camera consumers.
- **`PlayerShipRegistry`** (`Assets/_project/script/Core/PlayerShipRegistry.cs`): Event-driven active ship registry (`OnShipSwapped`, `OnPlayerRegistered`) so HUD, camera, and mission systems bind without `FindWithTag` polling.
- **`ShipMountRig`** (`Assets/_project/script/Core/ShipMountRig.cs`): Auto-discovers engine nozzles, blaster muzzles, missile hardpoints, wingtip emitters, and camera anchors by child naming convention, computing combined hull bounds for shield dome scaling.
- **Data Assets**: `ShipDataSo` (`Assets/_project/script/ScriptableObjects/ShipDataSo.cs`) stores handling/weapon tuning; `ShipVisualProfile` (`Assets/_project/script/Core/ShipVisualProfile.cs`) stores colors, VFX prefabs, and layered SFX clips.

## 2. Control Strategy & AI Flight
- **`IMovementControls` & `IWeaponControls`** (`Assets/_project/script/ship controle/`): Input strategies decouple `ShipControl`, `ShipEngine`, `Blaster`, and `MissileLauncher` from input hardware:
  - `DesktopMovementControls` / `DesktopWeaponControls` (mouse pointer steering, keyboard throttle/roll/boost)
  - `GamePadMovementControls` / `GamePadWeaponControls`
  - `MobileMovementControls` / `MobileWeaponControls` (virtual stick + `AttitudeSensor`/gyroscope + WEP boost)
  - `AIShipMovementControls` / `AIShipWeaponControls`
- **PID & Obstacle Avoidance**:
  - `PIDController` (`PIDController.cs`) exposes `UpdateError(dt, error)` using `ErrorRateOfChange` derivative damping (with first-frame kick suppression and `Reset()` state clearing).
  - `CollisionAvoidance` (`CollisionAvoidance.cs`) runs `SphereCastNonAlloc`/`RaycastNonAlloc` probes against obstacles while ignoring self and allowing close-range target passes.
  - `EnemyShipController` (`EnemyShipController.cs`) drives a 4-state FSM (`Patrol`, `Attack`, `Reposition`, `Retreat`) with single-retreat commitment.

## 3. Weapons, Ballistics & Shields
- **Blasters & Projectiles** (`Blaster.cs`, `Projectile.cs`): Models capacitor energy, barrel heat/jamming, staggered multi-barrel cadence, dynamic convergence, and swept collision checks between physics steps.
- **Predictive Lead** (`TargetIndicator.TryCalculateInterceptPosition`): Solves the quadratic intercept equation accounting for both shooter and target velocities.
- **Missiles & Radar** (`RadarScreen.cs`, `MissileLauncher.cs`, `Missile.cs`): Lock-on seeker cone progression, alternating racks, cold-gas rack ejection followed by delayed motor ignition, and lead pursuit.
- **Shields & Damage** (`Shield.cs`, `DamageHandler.cs`): `MaterialPropertyBlock` 8-ripple hit array, overflow damage pass-through to parent hull `DamageHandler`, and a 20% minimum recharge threshold before broken shields re-enable.

## 4. Pooling, Audio & Campaign
- **Pooling** (`Assets/_project/script/Core/VfxPoolManager.cs`): `VfxPoolManager` (pooled particles/VFX/projectiles with scene-unload cleanup), `AudioPoolManager` (pooled 3D `AudioSource`s), and `DynamicCombatLighting` (pooled point lights).
- **Campaign** (`Assets/_project/script/Missions/`): `MissionManager` additively streams `Mission_01`–`Mission_12` over `Main.unity`, tracks 6 objective modes, and persists stars/unlocks via `CampaignProgress`.
- **Unity 6 Domain-Reload Safety**: Static registries, pooled singletons, and static events implement `[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]` resets for fast Play Mode iteration without domain reload.

## 5. Verification
- **EditMode Unit Tests** (`Assets/_project/Tests/EditMode/`): NUnit tests covering `PIDController`, `TargetIndicator.TryCalculateInterceptPosition`, and `CampaignProgress` / `MissionCatalog`.

## 6. Platform Branches
- **`main` / `android-build`:** Primary Android & shared codebase (`V3.0.0` APK on GitHub Releases).
- **`windows-build`:** Dedicated Windows Desktop branch (`v3.0.0-windows` on GitHub Releases) adding `DesktopKeybindStore`, `KeybindCustomizerUI`, `DesktopMovementControls` PID pointer aim + auto-bank, `CombatReticleUI` mouse aim indicator, and `PC_RPAsset` 4x MSAA / 250m shadow defaults.
