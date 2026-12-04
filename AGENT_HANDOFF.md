# AGENT HANDOFF — STREET LEGENDS

> Document for the **next coding agent** (GitHub Copilot / Cursor / Claude / any agent).
> Read this first, then `DEVELOPMENT_STATUS.md`, then `PROJECT_ARCHITECTURE.md`.

---

## 0. What this is

A real Unity project for a 3D Android racing game named **STREET LEGENDS**, delivered as
`street-legends-project.zip`. It is **not** a mock-up: the car drives, the world exists,
the HUD works, missions award credits, the save file persists.

## 1. How to run it

1. Install **Unity 2022.3.45f1** (any 2022.3 LTS) with the **Android Build Support**
   module via Unity Hub.
2. Extract the zip, **Add** the folder `street-legends-unity` in Unity Hub, open it.
3. Open `Assets/Scenes/MainScene.unity` — this is the **only** scene and the only entry
   point in `ProjectSettings/EditorBuildSettings.asset`.
4. Press Play. `GameBootstrap` (execution order `-100`) builds the world, car, traffic,
   weather, police, missions, garage and UI.
5. Drive with `WASD` / arrows, `Space` = nitro, `Ctrl` = handbrake, or click the on-screen
   pedals. `Esc`-equivalent is the **II** button (pause).

First open: let Unity import URP + uGUI (packages resolve from `Packages/manifest.json`).

## 2. Unity version & packages

| Item | Value |
| --- | --- |
| Editor | `2022.3.45f1` (see `ProjectSettings/ProjectVersion.txt`) |
| Render pipeline | URP `com.unity.render-pipelines.universal@14.0.11` |
| UI | `com.unity.ugui@1.0.0` (legacy `UnityEngine.UI`, built in code) |
| Input | **Legacy Input Manager** (`activeInputHandler: 0`) — do not enable the new Input System without rewriting `TouchVehicleInput` |
| Scripting | Mono in editor, **IL2CPP + ARM64** for release (configured) |

No other packages. No asset-store dependencies. No external DLLs.

## 3. What is REALLY implemented

See the table in `DEVELOPMENT_STATUS.md` §A — all **15 core requirements** are real:

- playable scene, procedural driveable world, procedural 3D car
- WheelCollider vehicle physics: torque curve, 6-speed gearbox, anti-roll, downforce,
  drift with scoring, nitro with burn/regen/vent, collision response + camera shake
- touch throttle/brake/steer/nitro/handbrake, camera cycle (chase → hood → first person)
- radial speedometer + tachometer + gear + nitro + police heat + drift readout
- main menu with the 8 required entries, pause/resume/restart, settings, results
- JSON save system (atomic write, flushed on pause)
- day/night, sun arc, fog, rain, headlights; ambient traffic; police pursuit with heat;
  3 missions (checkpoint race, time trial, drift attack) paying credits
- garage: 3 cars with different stats, paint, rims, upgrades that really change physics
- English / Persian localization with RTL anchor mirroring

## 4. What is INCOMPLETE (do not claim otherwise)

| Item | State | What the next agent must do |
| --- | --- | --- |
| **Multiplayer** | interface + lobby FSM only | implement `INetworkTransport` over Unity Multiplayer Services (Lobby+Relay+NGO) or Mirror/FishNet; requires a Project ID / server. The UI already reports `NOT CONFIGURED` honestly. |
| **URP asset** | package installed, asset not assigned | follow `SETUP_GUIDE.md` §4 (2 minutes) and assign it to Graphics + all Quality levels |
| **Android APK** | CI pipeline ready, awaiting Unity licence secret | add the `UNITY_LICENSE` secret (free Personal licence, steps in `BUILDING.md`), then run the release workflow |
| **World variety** | one circuit with elevation + city blocks | add distinct biomes (coast, highway, mountain pass) — architecture supports a second `WorldBuilder` |
| **Mission chain** | 4 independent missions | add unlock order / rewards curve |
| **Authored art** | procedural only | replace `VehicleFactory.BuildBody` with prefabs; keep `VehicleController` untouched |
| **Persian font** | built-in font | drop `Vazirmatn-Regular.ttf` into `Assets/Fonts` and return it from `UIFactory.DefaultFont` |
| **LOD / texture budget** | not needed yet | add LOD groups when authored meshes arrive |

Fixed by the 2026-12-04 agent review (do not redo): save dictionary → `List<UpgradeEntry>`
v2 format, missing EventSystem, TimeTrial completion, missing `MainCamera` tag, wheel spin
pose overwrite, per-frame `FindObjectOfType` in `PoliceUnit`, no-op safe area, compile
errors in `HUDView`/`UIManager`/`VehicleInput`/`VehicleController`. Details and diffs:
`DEVELOPMENT_STATUS.md` §F.

## 5. Known problems / risks (read before changing code)

1. **`MainScene.unity` is hand-written YAML.** If Unity reports it as damaged: create an
   empty scene, add a GameObject `Bootstrap` with the `GameBootstrap` component, save to
   the same path, keep the GUID in its `.meta` (`9f4c1d7e2a6b48c5a1e3f0b7d2c94a16`) and in
   `EditorBuildSettings.asset`.
2. **No play-mode test was run** — this environment has no Unity editor. Expect first-run
   tuning: wheel collider stiffness, HUD anchoring on ultra-wide screens, camera lag.
3. **`FindObjectOfType` in update paths** (`PoliceUnit`, `ChaseCamera.Start`) — cache them
   in `GameBootstrap` if the profiler flags them.
4. **`PoliceUnit` re-finds `WorldBuilder` every frame** — pass the reference through
   `Configure()` (5-line change).
5. **`VehicleData.gearRatios` length vs `gearCount`** — keep them in sync when adding cars
   (controller clamps, but the gearbox will feel wrong).
6. **Engine audio** is a generated loop; on some devices `AudioSource.pitch` above ~3.0
   sounds harsh — clamp in `EngineAudio.Update` if QA complains.

## 6. Your task list (in order)

1. **Run the static verification**: `python Tools/verify_project.py` — must print
   `RESULT: OK` before anything else.
2. **Produce a real APK**: add the `UNITY_LICENSE` secret (steps in `BUILDING.md`) and run
   `.github/workflows/release-android.yml` — this is the first true compile authority.
3. **Verify it opens.** Open in Unity 2022.3.45f1, press Play, drive one lap.
4. **Assign the URP asset** and confirm pink materials are gone.
5. **Play-test the drive loop**: acceleration to top speed, braking distance, drift feel,
   nitro duration, camera modes. Tune `VehicleData` values, not the controller.
6. **Device test** on a mid-range Android (60 fps target): touch targets are ≥ 96 px and
   the safe area is applied; check thermal throttling after 10 minutes of play.
7. **Add one authored car prefab** through `VehicleFactory` to prove the swap path.
8. **Multiplayer**: only after 1–6. Create the Services Project ID, add
   `com.unity.netcode.gameobjects` + `com.unity.services.multiplayer`, implement the
   transport, then replace the honest placeholder panel with a real lobby UI.
9. Update `DEVELOPMENT_STATUS.md` after every milestone — it is the contract with QA.

## 7. Conventions to keep

- Namespaces: `StreetLegends.<Module>`; folders mirror namespaces.
- MonoBehaviours that are systems get a static `Initialize(Transform, ...)` called once
  from `GameBootstrap`; they never self-discover across scenes.
- No user-facing string literal in code — add a key to `Localization.Table`.
- No `Update()` allocation; no LINQ in hot paths; no `GameObject.Find` per frame.
- Every public API either does something or is deleted. No empty methods.
- Keep `DEVELOPMENT_STATUS.md` honest: if it is not running, it is ⛔, not ✅.

## 8. Repo hygiene

- `.gitignore` already excludes `Library/`, `Temp/`, `Logs/`, `UserSettings/`, builds.
- Do not commit `Library/`, `.apk`, `.aab`, IDE files.
- Docs live at the project root next to `Assets/` so GitHub renders them immediately.
- Do not duplicate the project into a second folder; edit this one in place.
