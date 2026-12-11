# Starfall Interceptor — 3D Tactical Space Combat Game

**Starfall Interceptor** is a cross-platform 3D tactical space fighter game built in **Unity 6 (`6000.6.0f1`)** with the **Universal Render Pipeline (URP)**, **C#**, and **Unity's New Input System**. What began as a foundational Unity space-shooter learning project was architected and expanded into a full **12-mission, 4-act campaign** targeting both **Desktop (Windows)** and **Android Mobile**, featuring a PID-assisted flight instructor, predictive ballistics, custom URP shaders and VFX, layered spatial audio, and a customizable mobile HUD.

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
| Target Platforms | Android ([V2.5 APK on GitHub Releases](https://github.com/JustSolo-org/Starfall_Interceptor/releases)), Windows Desktop (Editor / Standalone) |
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

## Credits & Third-Party Licenses

- **Tutorial Foundation:** Originally started while following the [**Make a 3D Space Shooter in Unity**](https://www.youtube.com/playlist?list=PLHcOLPSLOK7PNvLAdnqicE_BeqoNH7Zwz) series by **Midnite Oil Software LLC**, then substantially expanded with custom campaign, mobile, shader, HUD, and audio systems.
- **Free / CC0 / MIT Assets:** All third-party textures, audio clips, and skyboxes are documented with sources and licenses in [Assets/ThirdParty_Free/SOURCES.md](Assets/ThirdParty_Free/SOURCES.md).

---

## License

This project is licensed under the **MIT License** — see [LICENSE](LICENSE) for details.
