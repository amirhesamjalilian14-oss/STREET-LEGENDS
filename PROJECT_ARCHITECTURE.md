# PROJECT ARCHITECTURE — STREET LEGENDS

## 1. Principles

1. **One entry point.** `Core.GameBootstrap` is the only object in the scene besides the
   key light. Everything else is created by it in a fixed order, so there is never a
   question about which object owns which responsibility.
2. **Data in ScriptableObjects, behaviour in MonoBehaviours.** Numbers that a designer
   would tune (`VehicleData`, `MissionData`) are assets; systems are components.
3. **No UI-to-physics coupling.** The HUD reads telemetry and writes intent
   (`VehicleInputState`). The vehicle never references a UI type.
4. **No hidden singletons beyond system facades.** `TrafficManager`, `WeatherSystem`,
   `PoliceSystem`, `MissionManager`, `GarageManager` expose one static instance each and
   are always parented under the bootstrap so they die with it.
5. **Mobile first.** Kinematic AI traffic, pooled particles, ≤8 real-time lights,
   no LINQ or allocation in per-frame paths.

## 2. Runtime composition (startup order)

```
MainScene.unity
 └── Bootstrap  ── GameBootstrap (executionOrder -100)
      ├── GameManager                    state machine + Time.timeScale
      ├── SaveSystem.Load()              JSON profile
      ├── Localization.Initialize()       fa / en
      ├── WorldBuilder.Build()
      │    ├── Ground, Road mesh, LaneMarks
      │    ├── CityBlocks + Barriers       (static)
      │    ├── Backdrop mountains          (static)
      │    ├── StreetLights (8 real lights, rest emissive)
      │    └── Checkpoints[8]               (trigger spheres)
      ├── VehicleFactory.CreatePlayer()
      │    ├── Rigidbody + BoxCollider
      │    ├── Lofted chassis mesh + cabin/aero parts
      │    ├── 4 × WheelCollider + WheelVisual
      │    ├── NitroSystem, TouchVehicleInput
      │    ├── ChaseCamera (Camera + AudioListener)
      │    └── EngineAudio (generated loop clip)
      ├── TrafficManager.Initialize()     14 kinematic route followers
      ├── WeatherSystem.Initialize()      sun arc, fog, rain, headlights
      ├── PoliceSystem.Initialize()       heat model + pursuit units
      ├── MissionManager.Initialize()     4 missions
      ├── GarageManager.Initialize()      3 vehicles, paint, rims, upgrades
      └── UIManager.Create()
           ├── EventSystem                created once by UIFactory (uGUI input)
           ├── HUDView (canvas 1)         speedo, bars, touch controls (safe-area fitted)
           └── screens (canvas 1)         menu, pause, garage, settings,
                                          missions, multiplayer, results, busted
```

## 3. Module map

| Namespace | Owns | Talks to |
| --- | --- | --- |
| `StreetLegends.Core` | bootstrap, `GameManager`, `SaveSystem`, `Localization`, `ObjectPool` | everything (root) |
| `StreetLegends.Vehicle` | `VehicleData`, `VehicleController`, `NitroSystem`, input, factory, audio | `Core`, `CameraRig` |
| `StreetLegends.CameraRig` | `ChaseCamera` (chase / hood / first person) | `Vehicle` telemetry |
| `StreetLegends.World` | `WorldBuilder` road graph + geometry | `Vehicle` (materials) |
| `StreetLegends.AI` | `AICarBuilder`, `PoliceSiren` | `Vehicle` materials |
| `StreetLegends.Traffic` | `TrafficManager`, `TrafficCar` | `World` path, `Core` |
| `StreetLegends.Weather` | `WeatherSystem` | `Core` (pause), `Vehicle` headlights |
| `StreetLegends.Police` | `PoliceSystem`, `PoliceUnit` | `World`, `Core` |
| `StreetLegends.Missions` | `MissionData`, `MissionManager` | `World` checkpoints, `Vehicle` drift, `Core` save |
| `StreetLegends.Garage` | `GarageManager`, catalogue | `VehicleData`, `Core` save |
| `StreetLegends.Multiplayer` | `INetworkTransport`, `LobbyStateMachine`, `NetworkSession` | **none yet** |
| `StreetLegends.UI` | `UIFactory`, `UIManager`, `HUDView`, `TouchControls` | all of the above, read-mostly |

Dependency direction is strictly downward: `UI → systems → vehicle/world → core`.
No system references `UI`.

## 4. Frame data flow

```
Touch / keyboard
   └─► TouchControls.Update()  writes VehicleInputState
         └─► TouchVehicleInput.Update()   (IVehicleInput)
               └─► VehicleController.FixedUpdate()
                     ├── steering / motor / brake torque
                     ├── gearbox + RPM
                     ├── drift scoring ──► MissionManager (drift attack)
                     └── collisions ─────► PoliceSystem heat, ChaseCamera shake
                                             TrafficCar nudge

WorldBuilder road graph
   ├─► TrafficCar.Update()      progress += speed / trackLength
   ├─► PoliceUnit.Update()      chase controller blended with tangent
   └─► MissionManager.Update()  checkpoint ring, timer, rewards

WeatherSystem.Update()  →  sun rotation, fog, ambient, headlights, rain follow

GameManager.StateChanged
   └─► UIManager.OnGameStateChanged()  toggles screens + HUD
```

## 5. State machine

```
MainMenu ──Play/FreeDrive──► Driving ──pause──► Paused ──resume──► Driving
   │                            │                  │
   │◀──────── main menu ────────┴── restart ───────┘
   ├──Garage──► Garage ──back──► MainMenu
   ├──Racing/Missions──► MissionBriefing ──start──► Driving
   └──Multiplayer/Settings (overlays on MainMenu)

Driving ──mission end──► Results ──continue──► MainMenu
Driving ──police arrest──► (overlay) ──continue──► Driving
```

`Time.timeScale` is `0` only in `Paused`; `Busted` uses `0.25` so the world keeps moving
slowly behind the overlay. Every transition also flushes `SaveSystem.Save()`.

## 6. Save format

`Application.persistentDataPath/street_legends_save.json` — flat, versioned:

```json
{
  "version": 1,
  "language": "en",
  "selectedVehicleId": "sl_sprinter",
  "paintHex": "#FF7A18",
  "rimStyle": 0,
  "upgrades": [ { "vehicleId": "sl_sprinter", "level": 2 } ],
  "credits": 5000,
  "bestTimeTrialSeconds": 0,
  "completedMissions": 0,
  "totalDriftScore": 0,
  "steeringSensitivity": 1.0,
  "cameraShake": true,
  "qualityLevel": 1
}
```

Writes are atomic (`.tmp` + replace). The file is flushed on pause, on app pause, and on
every state change out of `Driving`.

> Note: `upgrades` is a `List<UpgradeEntry>` (v2 save format). It used to be a
> `Dictionary<string,int>`, which `JsonUtility` silently drops — upgrade purchases did not
> survive a restart until this was fixed (see `DEVELOPMENT_STATUS.md`, agent review).

## 7. Extension points

| Want to… | Do this |
| --- | --- |
| add a car | add a `VehicleData` asset, register it in `GarageManager.BuildCatalogue()` |
| add a mission | add a `MissionData` asset, register it in `MissionManager.BuildMissionList()` |
| swap in authored car art | replace `VehicleFactory.BuildBody` with a prefab instantiate; `VehicleController` is untouched |
| add a world | add a `WorldBuilder` variant; traffic/police/missions consume the road graph only |
| wire real multiplayer | implement `INetworkTransport` (see `Multiplayer/NetworkSession.cs` header) |
| add a language | extend `Localization.Table` and add a language code to `SaveData.language` |
