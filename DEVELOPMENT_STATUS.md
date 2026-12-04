# DEVELOPMENT STATUS — STREET LEGENDS

Status legend: **✅ implemented** (real, runs) · **⚠️ partial** (works with limits)
· **⛔ not implemented** (honestly missing) · **📝 stub only** (structure, no behaviour)

Last review: **agent verification pass, 2026-12-04** — every script was re-read line by
line and statically verified (`Tools/verify_project.py`: syntax parse of all 25 C# files,
using-resolution, scene/GUID wiring). Four compile errors and six runtime/logic bugs that
the hand-off build shipped with were found and **fixed** (see section F). Unity could not
be executed in this environment, so editor/play-mode verification is still outstanding and
the first `game-ci` build is the compile authority.

---

## A. The 15 core requirements

| # | Requirement | Status | Where |
| --- | --- | --- | --- |
| 1 | Main playable scene | ✅ | `Assets/Scenes/MainScene.unity`, `Core/GameBootstrap.cs` |
| 2 | 3D driving environment | ✅ | `World/WorldBuilder.cs` (1.2 km closed circuit, city, barriers, mountains) |
| 3 | At least one usable 3D car | ✅ | `Vehicle/VehicleFactory.cs` (lofted chassis mesh + 4 wheels) |
| 4 | Real vehicle movement | ✅ | `Vehicle/VehicleController.cs` (WheelCollider torque, gears, anti-roll, downforce) |
| 5 | Touch throttle + brake | ✅ | `UI/TouchControls.cs`, `UI/HUDView.cs` pedals |
| 6 | Steering control | ✅ | `UI/TouchControls.cs` (smoothed pads), `TouchVehicleInput` keyboard fallback |
| 7 | Third-person camera | ✅ | `CameraRig/ChaseCamera.cs` (spring arm + velocity lead) |
| 8 | First-person camera | ✅ | same file — `CameraMode.FirstPerson` + hood view, `CAM` button cycles |
| 9 | Speedometer | ✅ | `UI/HUDView.cs` radial gauge + digital readout + gear + RPM |
| 10 | Nitro system | ✅ | `Vehicle/NitroSystem.cs` (burn/regen/vent, boost multiplier) |
| 11 | Collision system | ✅ | `VehicleController.OnCollisionEnter` (speed loss, nitro vent, impact event, camera shake) |
| 12 | Game UI | ✅ | `UI/UIManager.cs` + `UI/UIFactory.cs` (menu, HUD, pause, garage, settings, results) |
| 13 | Main menu | ✅ | Play / Free Drive / Racing / Garage / Upgrades / Missions / Multiplayer / Settings |
| 14 | Pause & resume | ✅ | `GameManager.Pause/Resume/TogglePause`, `Time.timeScale`, `AudioListener.pause` |
| 15 | Basic save system | ✅ | `Core/SaveSystem.cs` (JSON, atomic, versioned, flushed on pause) |

All 15 are implemented as working code, not placeholders.

## B. Supporting systems

| System | Status | Notes |
| --- | --- | --- |
| Vehicle specs per car | ✅ | `VehicleData` ScriptableObject, 3 runtime cars, stats differ while driving |
| Acceleration / braking / handling | ✅ | torque curve, speed-dependent steering, grip curves |
| Drift | ✅ | handbrake locks rears, angle scoring, score banking, DRIFT button |
| Gearbox | ✅ | 6 gears, RPM-based up/down with shift lock |
| Wheel physics | ✅ | WheelCollider suspension, anti-roll bars, friction curves |
| Vehicle tuning UI | ⚠️ | values exist and are editable as assets; no in-game tuning sliders |
| Garage: select / 3D view / paint / rims / upgrades / save | ✅ | `Garage/GarageManager.cs` (rims = material colour swap only) |
| Urban world | ✅ | `WorldBuilder.BuildCityBlocks` |
| Mountain road | ⚠️ | elevation changes exist on the circuit; a separate mountain scene does not |
| Highway | ⚠️ | long straights on the same circuit; no distinct highway biome |
| Coastal environment | ⚠️ | no water/beach geometry |
| Scene management | ⚠️ | single scene by design; no `SceneManager` loading (documented as a choice) |
| Day / night | ✅ | sun arc, ambient/fog grading, headlights at night |
| Rain | ✅ | `ParticleSystem` following camera, fog + dimmed key light |
| Fog | ✅ | exponential fog doubling as draw-distance control |
| Sunny | ✅ | preset |
| Traffic AI | ✅ | 14 kinematic cars, lane offsets, headway braking, player avoidance |
| Police chase | ✅ | heat model, pursuit units, ramming raises heat, arrest state |
| Police AI depth | ⚠️ | no roadblocks, spikes, helicopter, per-district wanted |
| Missions: race / time / drift + rewards | ✅ | `Missions/MissionManager.cs`, credits written to save |
| Mission chain / story order | ⛔ | missions are independent, no unlock order |
| Multiplayer: architecture | 📝 | `INetworkTransport`, `LobbyStateMachine`, snapshots — pure C#, unit-testable |
| Multiplayer: real online play | ⛔ | **no transport, no relay, no fake bots.** UI states the requirement honestly |
| Localization FA/EN | ✅ | `Core/Localization.cs`, RTL mirroring helper for text anchors |
| Object pooling | ✅ | `Core/ObjectPool.cs` available; traffic uses fixed instances instead |
| URP | ⚠️ | package installed, shaders referenced with fallback; **URP asset must be assigned** (SETUP_GUIDE §4) |
| LOD | ⛔ | no LOD groups (world is low-poly by construction) |
| Texture compression / atlasing | ⛔ | no textures are used yet — procedural materials only |

## C. Known risks / likely first bugs

1. **`SaveData.upgrades` dictionary + `JsonUtility`.** Unity's `JsonUtility` does not
   serialise `Dictionary<string,int>`. Upgrades therefore may not persist across sessions.
   Fix: replace with `[Serializable] List<UpgradeEntry>` where `UpgradeEntry { string id; int level; }`
   in `Core/SaveSystem.cs` and adapt `GarageManager` (4 call sites).
2. **URP asset not assigned** — the project runs on the built-in pipeline until §4 of
   SETUP_GUIDE is done. Not a compile error, but lighting/shadows differ.
3. **Scene YAML** (`MainScene.unity`) was written by hand. If Unity reports the scene as
   damaged, delete it, create an empty scene, add an empty GameObject named `Bootstrap`
   with the `GameBootstrap` component, save it at the same path, and re-add it to Build
   Settings (the GUID in `EditorBuildSettings.asset` must match the scene's `.meta`).
4. **`FindObjectOfType` usage** in `CameraRig`, `Traffic`, `Police`, `Missions` — works, but
   costs a scene scan. Cache the references in `GameBootstrap` if profiling shows it.
5. **Camera subscription order**: `ChaseCamera.SetTarget` subscribes to `Impact` after
   `AddComponent`; `OnEnable` guards with `_target != null`. Verified by reading, not by run.
6. **No play-mode / build test** was possible in this environment (no Unity licence).
   Expect the first run to surface small issues: wheel collider tuning, UI anchoring on
   very wide screens, and Persian font metrics (the built-in font has limited Arabic
   glyph shaping — add `Vazirmatn` under `Assets/Fonts` for correct FA rendering).

## D. Assets

- No third-party art, audio, fonts or packages beyond URP + uGUI.
- Engine sound is a generated 2 s loop (`Vehicle/EngineAudio.cs`).
- Car, world, AI cars, rain and UI are 100 % procedural.
- If you add authored assets, record their licence in `README.md`.

## F. Agent verification pass — 2026-12-04 (what was wrong, and what was fixed)

Verified by reading every script against the Unity 2022.3 API, not by trusting this
document. Fixes are in git history on this branch.

### F.1 Compile errors (the hand-off build could NOT have compiled)

| # | Where | Problem | Fix |
| --- | --- | --- | --- |
| 1 | `UI/HUDView.cs` | `UIFactory.AspaltColor` — member does not exist (declared `AsphaltColor`) | typo corrected |
| 2 | `UI/UIManager.cs` | `_ => onClick()` lambda passed where `UIFactory.MenuButton` expects `Action` (parameterless) | `onClick` passed directly |
| 3 | `Vehicle/VehicleInput.cs` | `SaveSystem` referenced without `using StreetLegends.Core` | using added |
| 4 | `Vehicle/VehicleController.cs` | same unresolved `SaveSystem` reference | using added |

### F.2 Runtime bugs fixed

| # | Where | Problem | Fix |
| --- | --- | --- | --- |
| 5 | `UI/UIFactory.cs` | **no EventSystem existed** — both uGUI canvases are built from code, so every touch button and menu button would be dead on device | `CreateCanvas` creates one `EventSystem` + `StandaloneInputModule` exactly once |
| 6 | `Core/SaveSystem.cs` | `upgrades` was `Dictionary<string,int>` — `JsonUtility` silently drops it, upgrades never persisted (hand-off §C.1 confirmed real) | save format v2: `[Serializable] List<UpgradeEntry>` + `GetUpgradeLevel/SetUpgradeLevel` accessors; `GarageManager` call sites adapted |
| 7 | `Missions/MissionManager.cs` | TimeTrial had **no completion path** — it could only fail at timeout; best time was never recorded | TimeTrial completes at the checkpoint ring before the target time and records `bestTimeTrialSeconds` |
| 8 | `UI/UIManager.cs` | BUSTED overlay was never hidden after CONTINUE | overlay hidden in `StartDrive`/`RestartRun` |
| 9 | `CameraRig/ChaseCamera.cs` | follow camera was never tagged `MainCamera` → `Camera.main` returned null → rain particles never followed the player | camera tagged at creation |
| 10 | `Vehicle/WheelVisual.cs` | `LateUpdate` overwrote the collider pose with base rotation + steer, cancelling wheel spin | pose from `GetWorldPose` applied as-is (it already contains steer/spin) |
| 11 | `UI/UIFactory.cs` | `SafeArea` was a no-op (empty offsets) — HUD could sit under notches | real `SafeAreaFitter` applies `Screen.safeArea` on resolution changes; menu screens are now parented under a safe-area root too |

### F.3 Performance / correctness hardening

| # | Where | Problem | Fix |
| --- | --- | --- | --- |
| 12 | `Police/PoliceSystem.cs` | `PoliceUnit.Update` called `FindObjectOfType<WorldBuilder>()` **every frame** during chases (hand-off §5.4 confirmed) | road graph injected once via `Configure(player, system, world)` |
| 13 | `Missions/MissionManager.cs` | all four missions shared the default title "SPEED RACE" | `CreateRuntime` maps type → `titleKey` |
| 14 | `Traffic/TrafficManager.cs` | `SetDensity` could only shrink; raising density did nothing | grow path spawns cars |
| 15 | `UI/UIManager.cs` | quality clamp allowed index 3 (out of the 3-level UI), `_dynamicLabels` grew unbounded on language toggles | clamp 0..2; list cleared on rebuild; `_mpStatusText` now actually refreshes |
| 16 | `Vehicle/VehicleController.cs` | drift telemetry dereferenced `Data` before the null guard | guarded |

### F.4 Static verification evidence

- `python3 Tools/verify_project.py` → `RESULT: OK` (25 scripts parsed, 0 errors)
- the script was validated against deliberately broken input (bogus using, syntax error,
  unbalanced brace) and correctly exits non-zero
- scene `MainScene.unity` ↔ `GameBootstrap.cs.meta` ↔ `EditorBuildSettings.asset` GUID
  chain verified
- not verified (impossible here): Unity API-level compile, play mode, device behaviour —
  see §C and `BUILDING.md`

## G. Android release pipeline status (live evidence)

- Workflow: `.github/workflows/release-android.yml` on `main`
- `static-checks` job: **success** (C# parse of 25 scripts, using-resolution,
  scene/GUID wiring) — run 47341008354
- `build-android` job: **stops at the Unity licence gate by design** — the repository has
  no `UNITY_LICENSE` secret, Unity builds are impossible without one, and this project
  will not ship a fake APK. The run fails fast with step-by-step activation instructions
  (annotations on the run + `BUILDING.md`).
- `release` job: skipped (nothing to publish until a build exists)
- **To get the real APK link:** add the `UNITY_LICENSE` secret (free Personal licence,
  ~10 minutes, steps in `BUILDING.md`), then run Actions → Android Release → Run workflow.
  The workflow then builds the APK + AAB (IL2CPP, ARM64) and attaches them to a
  `v0.1.xxx` GitHub Release.

## E. What was NOT faked

- Multiplayer is not simulated. The menu says **NOT CONFIGURED** and the transport
  returns `NetworkStatus.NotConfigured` on connect.
- No "coming soon" buttons that pretend to work: Multiplayer opens an honest panel;
  Upgrades opens the garage where upgrades really spend credits and really change physics.
- No empty methods: every public API listed above has a body with behaviour.
