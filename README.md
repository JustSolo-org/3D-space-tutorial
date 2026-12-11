# Starfall Interceptor — 3D Tactical Space Combat Game

**Starfall Interceptor** is a cross-platform 3D tactical space fighter game built in **Unity 6 (`6000.6.0f1`)** with the **Universal Render Pipeline (URP)**, **C#**, and **Unity's New Input System**. What began as a foundational Unity space-shooter learning project was architected and expanded into a full **12-mission, 4-act campaign** targeting both **Desktop (Windows)** and **Android Mobile**, featuring a PID-assisted flight instructor, predictive ballistics, custom URP shaders and VFX, layered spatial audio, and a customizable mobile HUD.

---

## Gameplay Showcase

> [**Watch the 60-Second Gameplay Highlight Reel (MP4)**](https://github.com/JustSolo-org/Starfall_Interceptor/releases/download/v3.0.0/Starfall_Interceptor_Showcase_60s.mp4)

### Combat Highlights (GIFs)

| Dogfight & Hex Shield Ripple | Missile Lock & Kill |
|---|---|
| ![Dogfight and hex shield ripple](Docs/media/gif_01_shield_dogfight.gif) | ![Missile lock and explosion](Docs/media/gif_02_missile_kill.gif) |

| Orbital Hub Flyby & Shield Shockwave | Double Kill in Crimson Nebula |
|---|---|
| ![Orbital Hub flyby and shield shockwave](Docs/media/gif_03_orbital_hub_shield.gif) | ![Double kill in crimson nebula](Docs/media/gif_04_double_kill_nebula.gif) |

### Screenshots

| Violet Starfield Combat | Solar Dust Nebula & Ringed Giant |
|---|---|
| ![Violet Starfield combat](Docs/media/03_shield_ripple_combat.png) | ![Solar Dust Nebula planets](Docs/media/04_solar_dust_planets.png) |

| Orbital Bastion (Mission 11) | Low Earth Orbit Shield Shockwave |
|---|---|
| ![Orbital Hub defense](Docs/media/05_orbital_hub_defense.png) | ![Shield shockwave above Earth](Docs/media/06_shield_shockwave_earth.png) |

| Crimson Nebula Shield Impact | Low Earth Orbit Missile Kill |
|---|---|
| ![Crimson nebula shield ripple](Docs/media/07_crimson_nebula_shield.png) | ![Low Earth Orbit missile kill](Docs/media/08_earth_missile_kill.png) |

---

## Key Engineering Highlights

- **Ship-Agnostic Flight & Telemetry Architecture:** Decoupled gameplay systems using `IShipTelemetry`, `PlayerShipRegistry`, `ShipMountRig` (auto-discovered hardpoints), `ShipDataSo` (physics/weapon ScriptableObjects), and `ShipVisualProfile` so player and AI ships share modular propulsion, shield, weapon, and HUD pipelines.
- **Strategy-Pattern Cross-Platform Controls + PID Instructor:** Unified `IMovementControls` and `IWeaponControls` interfaces across **Desktop** (mouse/keyboard), **Gamepad**, **AI** (`CollisionAvoidance` + `PIDController`), and **Mobile** (`MobileMovementControls` with touch virtual stick, `AttitudeSensor`/gyroscope steering, exponential precision curves, and WEP boost).
- **12-Mission, 4-Act Campaign System:** Data-driven encounter progression (`MissionManager` + `MissionCatalog`) streaming additive mission scenes (`Mission_01`–`Mission_10` light skybox/spawn scenes over the shared `Main` arena, plus bespoke station-defense `Mission_11` and convoy-escort `Mission_12` set-piece scenes) across 6 objective modes (*Eliminate Waves*, *Survive Timer*, *Clear Targets & Enemies*, *Boss Showdown*, *Defend Structure*, and *Escort Convoy*), with persistent star ratings (`CampaignProgress`).
- **Predictive Ballistics & Homing Ordnance:** Dual-blaster thermal/capacitor simulation with staggered firing, lock-on radar seeker (`RadarScreen`), alternating `MissileLauncher` racks with cold-gas ejection + delayed motor ignition (`Missile`), and quadratic intercept prediction (`TargetIndicator.TryCalculateInterceptPosition`).
- **Tactical Flight HUD & Runtime Android HUD Customizer:** Multi-layer uGUI/TMP flight instrumentation (`SC_FlightHUD`, `SC_PitchLadder`, `SC_FlightPathMarker`, `SC_GunLeadPipper`, `SC_HeadingCompass`, `SC_TelemetryTapes`, `SC_RWRThreatRing`, `CombatReticleUI`, `SafeAreaFitter`) paired with an interactive drag-and-resize **Android HUD Layout Customizer** (`MobileHudCustomizer`, `MobileHudLayoutStore`) persisted via `PlayerPrefs`.
- **Custom URP Shaders, Pooled VFX & Layered Spatial Audio:** Custom shaders for energy shields (hit-ripple arrays via `MaterialPropertyBlock`), engine plumes, heat haze, boost slipstreams, plasma bolts, and planetary atmospheres/rings; object-pooled VFX (`VfxPoolManager`), detachable multi-layer sleek blue missile trails (`SC_MissilePlume`, `SC_DetachableTrail`), dynamic combat lighting (`DynamicCombatLighting`), Cinemachine camera impulses (`SC_CameraJuice`), and pooled 3D audio (`AudioPoolManager`, `SoundManager`, `MusicManager`).

---

## Tech Stack

| Category | Technology / Package |
|---|---|
| Engine | Unity `6000.6.0f1` (Universal Render Pipeline `17.6.0`) |
| Language | C# |
| Input | Unity Input System (`1.20.0`) — Keyboard/Mouse, Gamepad, Touch, Gyroscope/Attitude |
| Camera | Cinemachine (`6.6.0`) + `SC_CameraJuice` |
| UI | uGUI (`2.6.0`), TextMeshPro (`Orbitron-Regular SDF`), `SafeAreaFitter` |
| VFX / Shaders | URP ShaderLab / HLSL, Particle System, TrailRenderer |
| Target Platforms | Android ([V3.0 APK on GitHub Releases](https://github.com/JustSolo-org/Starfall_Interceptor/releases/tag/v3.0.0)), Windows Desktop ([V3.0 Windows on GitHub Releases](https://github.com/JustSolo-org/Starfall_Interceptor/releases/tag/v3.0.0-windows) · [`windows-build`](https://github.com/JustSolo-org/Starfall_Interceptor/tree/windows-build)) |
| Version Control | Git & Git LFS |

---

## Campaign & Environments

| Act | Missions | Highlights |
|---|---|---|
| **Act I — Flight School & Border Patrol** | M1 *First Sortie*, M2 *Missile Lock*, M3 *Debris Field* | Orbital patrol above Earth (`Sky_LowEarthOrbit`), long-range missile lock (`Sky_DeepVoidGalaxies`), asteroid belt navigation |
| **Act II — Sector Defense & Escalation** | M4 *Two-Ship Intercept*, M5 *Hold the Line*, M6 *Shatter Zone*, M7 *Heavy Interceptor* | Multi-wave wing pairs (`Sky_CobaltNebula`), timed survival, target asteroid demolition (`Sky_SolarDustNebula`), armored mini-boss |
| **Act III — Strike Force & Final Showdown** | M8 *Furball*, M9 *Blackout Gauntlet*, M10 *Operation Starfall* | High-density dogfights (`Sky_VioletStarfield`), timed veteran intercept, 3-stage Command Gunship showdown |
| **Act IV — Deep Orbit Defense & Escort** | M11 *Orbital Bastion*, M12 *Iron Lifeline* | Defend *Orbital Hub Alpha* (`SpaceStationController`) in Low Earth Orbit; escort *HMS Aegis* (`EscortShipController`) to the Warp Gate |

---

## Project Structure

```text
Assets/_project/
├── Audio/                  # Music & laser/combat SFX
├── Data/                   # ShipDataSo & ShipVisualProfile assets (Kestrel, Sparrow, Escort)
├── Fonts/                  # Orbitron SDF font assets
├── Materials/              # Ship, world, planet & VFX materials
├── prefab/                 # Ships, Weapons (Missile, Blaster, Turret), World props, UI
├── Resources/              # HUD icons & HUDTheme presets (Cyan, Amber, Green, Red, White)
├── Scenes/                 # MainMenu, Main, and additive Mission_01..Mission_12 scenes
├── script/
│   ├── Asteroid/           # Destructible & fracturing asteroids
│   ├── Camera/             # SC_CameraJuice (FOV, impulse, space dust)
│   ├── Core/               # IShipTelemetry, PlayerShipRegistry, ShipMountRig, VfxPoolManager
│   ├── Effects/            # Engine/wingtip VFX, boost slipstream, detachable missile trails
│   ├── Managers/           # GameManager, GameSettings, CameraManager, UIManager, Sound/Music
│   ├── Missions/           # MissionDefinition (incl. MissionCatalog & CampaignProgress), MissionManager
│   ├── ship controle/      # Desktop, Gamepad, Mobile (Touch/Gyro PID), AI & Shield controllers
│   ├── ShipSystems/        # DamageHandler, DamageDelegator, RadarScreen, HealthBar
│   ├── UI/                 # StartMenuUI, MobileHUDUI, MobileHudCustomizer, CombatReticleUI, HUD/
│   ├── Weapons/            # Blaster, Projectile, Missile, MissileLauncher, Turret
│   └── World/              # PlanetController, SpaceStationController, EscortShipController
├── Shaders/                # Custom URP shaders (Shield, Plume, HeatHaze, PlasmaBolt, Planet/Ring)
├── Skyboxes/               # 5 CC0 space & orbital skybox sets + materials
└── VFX/                    # Blaster, Engine, Missile (SC_MissilePlume), Shield & Camera VFX prefabs
```

---

## Setup & Controls

1. Clone the repository with [Git LFS](https://git-lfs.com):
   ```bash
   git clone https://github.com/JustSolo-org/Starfall_Interceptor.git
   cd Starfall_Interceptor
   git lfs install
   git lfs pull
   ```
2. Open the project in **Unity `6000.6.0f1`** via Unity Hub.
3. Open `Assets/_project/Scenes/MainMenu.unity` (or `Assets/_project/Scenes/Main.unity`) and press **Play**.
4. **Controls:**
   - **Desktop:** Mouse pointer steering, `W/S` or `Up/Down` throttle, `Q/E` roll, `Left Shift` boost/WEP, `Left Click` blasters, `Right Click` missile, `C` cursor toggle, `Esc` / `F1` pause.
   - **Gamepad:** Right stick pitch/yaw, Left stick Y throttle, `LB/RB` roll, `L3` boost, triggers/face buttons fire.
   - **Android / Mobile:** Virtual aim stick or Gyroscope steering, vertical throttle slider, WEP boost, roll buttons, Auto-Fire toggle, Zoom, Camera toggle, and customizable button layout (**Settings / Pause → Customize HUD**).

---

## Version History & Releases

Download pre-built Android APKs (`com.starfall.spaceshooter`, Android 8.0 / API 26+) and Windows x64 builds from [GitHub Releases](https://github.com/JustSolo-org/Starfall_Interceptor/releases):
- Latest (Android): [**V3.0.0**](https://github.com/JustSolo-org/Starfall_Interceptor/releases/tag/v3.0.0)
- Latest (Windows): [**V3.0.0 (Windows)**](https://github.com/JustSolo-org/Starfall_Interceptor/releases/tag/v3.0.0-windows) ([`windows-build` branch](https://github.com/JustSolo-org/Starfall_Interceptor/tree/windows-build))
- Previous (Android): [**V2.5.0**](https://github.com/JustSolo-org/Starfall_Interceptor/releases/tag/v2.5.0)
- Archive: [**V1.0–V2.5 Historical APK Archive**](https://github.com/JustSolo-org/Starfall_Interceptor/releases/tag/historical-apk-archive)

### V3.0 Windows (`v3.0.0-windows` — 2026-12-12, 261.66 MB, [`windows-build`](https://github.com/JustSolo-org/Starfall_Interceptor/tree/windows-build))
- **PID Mouse Pointer Aim & Auto-Bank:** Upgraded `DesktopMovementControls` with `ScreenPointToRay` pointer aiming, PID damping, and coordinated auto-bank (with `Q`/`E` manual roll override).
- **Interactive Keybinding Customizer:** Added `DesktopKeybindStore` and `KeybindCustomizerUI` (**Settings / Pause → Keybindings**) for runtime rebinding of 9 desktop actions (`W`/`S`, `Q`/`E`, `Left Shift`, `LMB`/`RMB`, `Z` Zoom, `V` Switch Camera) persisted via `PlayerPrefs`.
- **Higher PC Quality & Reticle Parity:** Configured `PC_RPAsset` (`4x MSAA`, `250m` shadows), `120 FPS` default (`60 / 120 / 144 / Unlimited`), `VSync`, `Fullscreen / Windowed` toggle, live mouse pointer reticle + gun-bore pipper (`CombatReticleUI`), and disabled the horizon pitch ladder for 6-DOF space combat.

### V3.0 (`v3.0.0` — 2026-12-11, 101.89 MB)
- **Pooled URP Explosion VFX & Layered Spatial Audio:** Replaced the legacy Detonator dependency with `VfxPoolManager` pooled URP explosion VFX and `AudioPoolManager` layered combat audio.
- **Flight, Shield & AI Combat Fixes:**
  - Fixed `PIDController` derivative damping and first-frame derivative-kick suppression.
  - Fixed `Shield` overflow damage pass-through to the hull `DamageHandler` and guarded multi-hit shader ripples.
  - Updated `EnemyShipController` retreat/reposition logic and switched obstacle probing to `Physics.SphereCastNonAlloc`.
  - Updated campaign mission parameters and input smoothing.
- **Mobile & Performance Improvements:**
  - Fixed Android default quality level (`GameSettings.ResetDefaults()` keeps mobile at quality level `0`) and added mobile auto-pause on app background (`OnApplicationPause`).
  - Reduced per-frame GC allocations and lookups in `SC_TelemetryTapes`, `SC_GunLeadPipper`, and `MobileHUDUI`.
- **Unity 6 & Engineering Hygiene:**
  - Added `[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]` domain-reload resets across static registries and singletons.
  - Added EditMode NUnit unit tests (`PIDControllerTests`, `TargetInterceptTests`, `CampaignProgressTests`) and documented the architecture in [Docs/ARCHITECTURE.md](Docs/ARCHITECTURE.md).
  - Cleaned up Git LFS `.glb` pointers, orphaned `.meta` files, and prototype editor artifacts.

### V2.5 (`v2.5.0` — 2026-12-10, 90.86 MB)
- Added a long, sleek blue missile trail using `SC_MissilePlume`.
- Added five CC0 space skyboxes and applied them across missions.
- Fixed and recalibrated UI sensitivity sliders.
- Added runtime Android HUD position and size customization with `MobileHudCustomizer`.
- Fixed `PooledAudioSource` reparenting when its parent is being disabled.
- Set Android `versionName` to `2.5.0` (`versionCode` `10`).

### V2.4 (2026-12-05, 77.79 MB)
- C# hotfix; scene and asset data unchanged.

### V2.3 (2026-12-05, 77.79 MB)
- Code and scene/UI asset updates.

### V2.2 (2026-12-05, 77.79 MB)
- Added the 12-mission campaign and multi-scene build settings.

### V2.1 (2026-12-05, 74.56 MB)
- Reduced APK size by ~88%, stripped release libraries, and removed unused/demo resources.

### V2.0 (2026-12-05, 644.01 MB)
- Major overhaul introducing URP shaders, VFX packs, spatial audio, tactical flight HUD, and world assets.

### V1.3 (2026-11-28, 265.13 MB)
- Gameplay and mobile polish.

### V1.2 (2026-11-28, 264.38 MB)
- Code and scene iteration.

### V1.1 (2026-11-28, 264.38 MB)
- Added app icon and Android resources; updated C# scripts and `data.unity3d`.

### V1.0 (2026-11-28, 264.05 MB)
- Initial `arm64-v8a` IL2CPP Android build with mobile gameplay, touch/gyro HUD, and single-bundle `data.unity3d` packaging.

---

## Credits & Third-Party Licenses

- **Tutorial Foundation:** Originally started while following the [**Make a 3D Space Shooter in Unity**](https://www.youtube.com/playlist?list=PLHcOLPSLOK7PNvLAdnqicE_BeqoNH7Zwz) series by **Midnite Oil Software LLC**, then substantially expanded with custom campaign, mobile, shader, HUD, and audio systems.
- **Free / CC0 / MIT Assets:** All third-party textures, audio clips, and skyboxes are documented with sources and licenses in [Assets/ThirdParty_Free/SOURCES.md](Assets/ThirdParty_Free/SOURCES.md).

---

## License

This project is licensed under the **MIT License** — see [LICENSE](LICENSE) for details.
