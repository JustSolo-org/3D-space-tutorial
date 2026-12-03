# UPGRADE_PLAN — Star Citizen / Battlefield 6 / Ace Combat 8 Grade Space Combat VFX, Audio & HUD

**Project:** 3D space tutorial (Unity 6000.6.0f1, URP 17.6.0)  
**Scope:** `Assets/_project/` — complete VFX/SFX/HUD/camera overhaul, 100% ship-agnostic

---

## Milestone 1: Foundation & Asset Pipeline ✅ IN PROGRESS
- [ ] Audit local assets (`Vefects`, `Detonator`, `Laser Weapons Sound Pack`)
- [ ] Download free URP-compatible assets (Kenney, Unity VFX Graph Samples, Freesound, OpenGameArt)
- [ ] Update `3DSpaceShooter.asmdef` with URP/VFX Graph refs
- [ ] Create core C# types: `IShipTelemetry`, `PlayerShipRegistry`, `ShipVisualProfile`, `ShipMountRig`, `VfxPoolManager`
- [ ] Add Boost/Afterburner input to `IMovementControls`, `DesktopMovementControls`, `Player Input.inputactions`
- [ ] Wire `ShipControl` non-destructively
- [ ] Zero C# compile errors

## Milestone 2: Core Architecture & Ship-Agnostic Rig
- [ ] Implement `ShipMountRig.AutoDiscover()` with name heuristics
- [ ] Create default `ShipVisualProfile` asset
- [ ] Integrate `ShipControl` → `IShipTelemetry` + `PlayerShipRegistry`
- [ ] Validate ship swap (Engine1 ↔ Sparrow_Fighter)

## Milestone 3: VFX Graphs & Custom Shaders
- [ ] `SC_PlasmaBolt.vfx` + `.shader` (HDR core/sheath/ribbon)
- [ ] `SC_BlasterMuzzleFlash.vfx`, `SC_BlasterImpactShield/Hull.vfx`
- [ ] `SC_MissilePlume.vfx` (2-stage), `SC_MissileExplosion.vfx`
- [ ] `SC_EngineTrail.vfx` + `SC_EngineHeatHaze.shader` (throttle, Mach diamonds, heat haze)
- [ ] `SC_WingtipTrail.vfx`
- [ ] `SC_EnergyShield.shader` (hex/Voronoi, 8-hit ripple array)
- [ ] `Shield.TakeDamage` → `MaterialPropertyBlock` ripple array
- [ ] `DynamicCombatLighting` pooled lights

## Milestone 4: Audio Layering & Camera Juice
- [ ] `AudioPool` layered playback (transient + sub + loop)
- [ ] Blaster/Missile/Engine/Shield SFX layers with pitch/volume modulation
- [ ] `SC_CameraJuice`: Cinemachine Impulse, speed-reactive FOV, space dust streaks
- [ ] ChromaticAberration reactive to damage/boost

## Milestone 5: Battlefield 6 + Ace Combat 8 Flight HUD
- [ ] `HUDLayoutBuilder` → full HUD hierarchy (Canvas + TMP SDF Orbitron)
- [ ] `SC_PitchLadder`, `SC_FlightPathMarker`, `SC_GunLeadPipper`
- [ ] `SC_TelemetryTapes` (Speed/MACH, Throttle, G-load, Range/Closure, Hull/Shield arcs)
- [ ] `SC_HeadingCompass`, `SC_TargetingSuite` (AC8 lock progression), `SC_RWRThreatRing`
- [ ] `SC_HUDTheme` presets, `SC_CockpitParallax`
- [ ] Migrate legacy UI (`CombatReticleUI`, `TargetIndicator`, `RadarHUDUI`, `PlayerStatusHUDUI`)
- [ ] Full integration dogfight test

---

## Free Asset Sources (CC0/MIT/Unity Companion License)
| Asset | URL | License | Target Path |
|-------|-----|---------|-------------|
| Unity VFX Graph Samples | `github.com/Unity-Technologies/VisualEffectGraph-Samples` | Unity Companion | `Assets/_project/VFX/Reference/` |
| Kenney Particle Pack | `github.com/Calinou/kenney-particle-pack` | CC0 | `Assets/ThirdParty_Free/Textures/KenneyParticles/` |
| Kenney Sci-Fi Audio | `kenney.nl/assets/sci-fi-machines` | CC0 | `Assets/ThirdParty_Free/Audio/KenneySciFi/` |
| Freesound Space Engine | `freesound.org/people/Kenney/sounds/355137/` | CC0 | `Assets/ThirdParty_Free/Audio/Freesound/` |
| OpenGameArt Laser SFX | `opengameart.org/content/laser-sound-effects` | CC0 | `Assets/ThirdParty_Free/Audio/OpenGameArt/` |
| Unity Free VFX Flipbooks | `unity.com/blog/engine-platform/free-vfx-image-sequences-flipbooks` | CC0 | `Assets/ThirdParty_Free/Textures/UnityFlipbooks/` |

## Procedural Fallbacks (Editor Scripts)
- `TextureGenerator`: Noise3D, HexGrid, Flipbook baker, Spark sprites
- `AudioClipSynthesizer`: Engine loop, blaster transient, missile explosion layers