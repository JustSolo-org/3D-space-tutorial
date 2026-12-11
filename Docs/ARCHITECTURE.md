# Starfall Interceptor — Architecture Overview

## 1. Core Telemetry & Ship-Agnostic Decoupling
- **`IShipTelemetry` & `ShipTelemetryData`** (`Assets/_project/script/Core/IShipTelemetry.cs`): `ShipControl` publishes an immutable `readonly struct` snapshot once per `LateUpdate` via `OnTelemetryUpdate`, avoiding per-frame allocations and decoupling simulation from HUD/camera consumers.
- **`PlayerShipRegistry`** (`Assets/_project/script/Core/PlayerShipRegistry.cs`): Event-driven active ship registry (`OnShipSwapped`, `OnPlayerRegistered`) so HUD, camera, and mission systems bind without `FindWithTag` polling.
- **`ShipMountRig`** (`Assets/_project/script/Core/ShipMountRig.cs`): Auto-discovers engine nozzles, blaster muzzles, missile hardpoints, wingtip emitters, and camera anchors by child naming convention, computing combined hull bounds for shield dome scaling.
- **Data Assets**: `ShipDataSo` (`Assets/_project/script/ScriptableObjects/ShipDataSo.cs`) stores handling/weapon tuning; `ShipVisualProfile` (`Assets/_project/script/Core/ShipVisualProfile.cs`) stores colors, VFX prefabs, and layered SFX clips.

## 2. Control Strategy, Desktop Keybinding & AI Flight
- **`IMovementControls` & `IWeaponControls`** (`Assets/_project/script/ship controle/`): Input strategies decouple `ShipControl`, `ShipEngine`, `Blaster`, and `MissileLauncher` from input hardware:
  - `DesktopMovementControls` / `DesktopWeaponControls`: War Thunder-inspired Pointer Aim + PID Instructor (`_pitchPid`, `_yawPid`) with coordinated auto-bank (manual `Q`/`E` roll override), `ScreenPointToRay` steering in 3rd-person (and FOV-scaled bore aiming in Cockpit), `GameSettings.DesktopSensitivity` / `DesktopInvertPitch`, and gamepad fallback.
  - `GamePadMovementControls` / `GamePadWeaponControls`
  - `MobileMovementControls` / `MobileWeaponControls` (virtual stick + `AttitudeSensor`/gyroscope + WEP boost)
  - `AIShipMovementControls` / `AIShipWeaponControls`
- **Customizable Desktop Keybindings (`DesktopKeybindStore` & `KeybindCustomizerUI`)**:
  - `DesktopKeybindStore` (`Assets/_project/script/ship controle/DesktopKeybindStore.cs`) persists Unity New Input System binding overrides (`SaveBindingOverridesAsJson` / `LoadBindingOverridesFromJson`) in `PlayerPrefs` and notifies `DesktopMovementControls`, `DesktopWeaponControls`, and `CameraManager` live via `BindingsChanged`.
  - `KeybindCustomizerUI` (`Assets/_project/script/UI/KeybindCustomizerUI.cs`) provides interactive runtime rebinding (`PerformInteractiveRebinding` with `Esc` cancel and pointer-axis exclusion) for 9 desktop actions (*Throttle Up/Down*, *Roll Left/Right*, *Boost / WEP*, *Primary Fire*, *Launch Missile*, *Target Zoom*, and *Switch Camera*).
- **PID & Obstacle Avoidance**:
  - `PIDController` (`PIDController.cs`) exposes `UpdateError(dt, error)` using `ErrorRateOfChange` derivative damping (with first-frame kick suppression and `Reset()` state clearing).
  - `CollisionAvoidance` (`CollisionAvoidance.cs`) runs `SphereCastNonAlloc`/`RaycastNonAlloc` probes against obstacles while ignoring self and allowing close-range target passes.
  - `EnemyShipController` (`EnemyShipController.cs`) drives a 4-state FSM (`Patrol`, `Attack`, `Reposition`, `Retreat`) with single-retreat commitment and `Physics.SphereCastNonAlloc` obstacle probing.

## 3. Weapons, Ballistics & Shields
- **Blasters & Projectiles** (`Blaster.cs`, `Projectile.cs`): Models capacitor energy, barrel heat/jamming, staggered multi-barrel cadence, dynamic convergence, and swept `RaycastNonAlloc` collision checks between physics steps. `ShipControl` syncs `Blaster.AutoFireEnabled` to `GameSettings.DesktopAutoFire` on Desktop (or `MobileControlSettings.AutoFire` on Mobile).
- **Predictive Lead** (`TargetIndicator.TryCalculateInterceptPosition`): Solves the quadratic intercept equation accounting for both shooter and target velocities.
- **Missiles & Radar** (`RadarScreen.cs`, `MissileLauncher.cs`, `Missile.cs`): Lock-on seeker cone progression, alternating racks, cold-gas rack ejection followed by delayed motor ignition, and lead pursuit.
- **Shields & Damage** (`Shield.cs`, `DamageHandler.cs`): `MaterialPropertyBlock` 8-ripple hit array, overflow damage pass-through to parent hull `DamageHandler`, and a 20% minimum recharge threshold before broken shields re-enable.

## 4. HUD, Camera, Graphics & Settings
- **Tactical Flight HUD (`SC_FlightHUD`) & Reticle (`CombatReticleUI`)**:
  - `SC_FlightHUD` (`Assets/_project/script/UI/HUD/SC_FlightHUD.cs`) drives `SC_FlightPathMarker`, `SC_GunLeadPipper` (with cached parent `Canvas`), `SC_BoreCrosshair`, `SC_TelemetryTapes` (cached numeric display keys for zero steady-frame string allocations), `SC_HeadingCompass`, `SC_TargetingSuite`, `SC_RWRThreatRing`, and `SC_CockpitParallax` (`SC_PitchLadder` is disabled on the Windows 6-DOF space HUD).
  - `CombatReticleUI` (`Assets/_project/script/UI/CombatReticleUI.cs`) tracks `Mouse.current.position` directly on Desktop so the player sees both their aim reticle and the projected gun-bore convergence pipper (`_borePipperRoot`).
- **Camera & Desktop Quality (`CameraManager`, `GameSettings`, `PC_RPAsset`)**:
  - `CameraManager` (`Assets/_project/script/Managers/CameraManager.cs`) binds rebindable `Ship/Zoom` (`Z`) and `Ship/SwitchCamera` (`V`) actions alongside `1`–`3` camera keys and Cinemachine FOV zoom.
  - `GameSettings` (`Assets/_project/script/Managers/GameSettings.cs`) defaults Desktop to max quality (`PC_RPAsset` with 4x MSAA and 250m shadows), `120 FPS` (cycling `60 / 120 / 144 / Unlimited`), VSync, Fullscreen/Windowed mode, `DesktopInvertPitch`, and `DesktopAutoFire`.
- **Menus (`StartMenuUI`)**: Adapts Settings and Pause panels for Desktop/Windows (Mouse Sensitivity, Invert Pitch, Auto-Fire, VSync, Window Mode, Keybindings customizer) vs. Mobile (`MobileHUDUI` + `MobileHudCustomizer`).

## 5. Pooling, Audio & Campaign
- **Pooling** (`Assets/_project/script/Core/VfxPoolManager.cs`): `VfxPoolManager` (pooled particles/VFX/projectiles with scene-unload cleanup), `AudioPoolManager` (pooled 3D `AudioSource`s), and `DynamicCombatLighting` (pooled point lights).
- **Campaign** (`Assets/_project/script/Missions/`): `MissionManager` additively streams `Mission_01`–`Mission_12` over `Main.unity`, tracks 6 objective modes, and persists stars/unlocks via `CampaignProgress`.
- **Unity 6 Domain-Reload Safety**: Static registries, pooled singletons, and static events implement `[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]` resets for fast Play Mode iteration without domain reload.

## 6. Verification
- **EditMode Unit Tests** (`Assets/_project/Tests/EditMode/`): NUnit tests covering `PIDController` (`PIDControllerTests`), `TargetIndicator.TryCalculateInterceptPosition` (`TargetInterceptTests`), `CampaignProgress` / `MissionCatalog` (`CampaignProgressTests`), and `DesktopKeybindStore` (`DesktopKeybindTests`).
- **CI Workflow** (`.github/workflows/tests.yml`): Runs EditMode tests via `game-ci/unity-test-runner@v4` on `main`, `android-build`, and `windows-build`.
