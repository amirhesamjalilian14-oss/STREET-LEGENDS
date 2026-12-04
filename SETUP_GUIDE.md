# SETUP GUIDE — STREET LEGENDS

## 1. Requirements

| Tool | Version | Notes |
| --- | --- | --- |
| Unity Editor | **2022.3.45f1** (any 2022.3 LTS works) | `ProjectSettings/ProjectVersion.txt` |
| Platform module | Android Build Support + SDK/NDK/OpenJDK | installed via Unity Hub |
| Disk | ~6 GB free | Library folder is generated on first open |

Optional: Visual Studio 2022 / Rider / VS Code with the C# extension.

## 2. Open the project

1. Extract `street-legends-project.zip`.
2. Unity Hub → **Add** → select the `street-legends-unity` folder.
3. Open it with 2022.3 LTS. First import takes 1–3 minutes (URP + uGUI resolve from
   `Packages/manifest.json`).
4. Open `Assets/Scenes/MainScene.unity`.
5. Press **Play**. The world, car, traffic and HUD are created by `GameBootstrap`.

> If the scene looks empty in Edit mode, that is expected: everything except the
> directional light and the `Bootstrap` object is generated at runtime by design
> (see `PROJECT_ARCHITECTURE.md` §2).

## 3. Editor controls

| Input | Action |
| --- | --- |
| `W` / `↑` | throttle |
| `S` / `↓` | brake |
| `A` `D` / `←` `→` | steering |
| `Space` / `Left Shift` | nitro |
| `Left Control` | handbrake (initiates drift) |

On-screen buttons are always active, so you can also click the HUD with the mouse.

## 4. Graphics pipeline (URP)

The project ships with `com.unity.render-pipelines.universal` in the manifest and all
material creation falls back to the built-in `Standard` shader if the URP shader is not
assigned yet. To finish the URP switch (recommended, takes one minute):

1. `Edit → Project Settings → Graphics`
2. **Scriptable Render Pipeline Settings** → `+` → `Create → Rendering → URP Asset (with Universal Renderer)`
3. Save the asset under `Assets/Settings/URP-Android.asset`
4. `Edit → Project Settings → Quality` → assign the same asset to each quality level
5. In the URP asset: disable *HDR*, set *Render Scale* 0.8–1.0, *Shadows: Soft Shadows*
   with a 1024–2048 map on Medium/High only

Code that already adapts: `VehicleFactory.MakeMaterial` prefers
`Universal Render Pipeline/Lit`, `WeatherSystem` prefers
`Universal Render Pipeline/Particles/Unlit`.

## 5. Build an APK

> **Automated option:** `.github/workflows/release-android.yml` builds the APK + AAB on
> GitHub Actions and attaches them to a Release. One-time Unity licence secret setup is
> documented in `BUILDING.md` (free Personal licence, ~10 minutes).


1. `File → Build Settings`
   - Platform: **Android** → Switch Platform
   - Scene list must contain exactly `Assets/Scenes/MainScene.unity` (already configured
     in `ProjectSettings/EditorBuildSettings.asset`)
2. `Edit → Project Settings → Player`
   - Company: `StreetLegendsStudio`
   - Product: `STREET LEGENDS`
   - Package Name: `com.streetlegendsstudio.racing`
   - Minimum API: **Android 8.0 (API 24)**, Target API 34
   - Orientation: Auto Rotation (landscape left/right enabled)
   - Architecture: **ARM64 only** (`AndroidTargetArchitectures: 2`)
   - Scripting Backend: **IL2CPP**, API Compatibility: .NET Standard 2.1
3. **Build And Run** with a device connected, or **Build** to produce
   `Builds/street-legends.apk`.

### Recommended Player Settings for this project

- Colour Space: **Linear** (already set)
- Graphics APIs: **OpenGLES3 (explicit)** — the broadest compatibility choice for
  mid-range devices; URP 14 is fully GLES3-capable. If you only target Vulkan-capable
  devices, add Vulkan at the top of the list in Player Settings → Other Settings.
- Static/Dynamic batching: default; the world marks generated geometry static
- Managed Stripping: **Medium**
- `ProjectSettings.asset` already enables `AndroidFilterTouchesWhenObscured` so a
  notification tap does not steer the car.

## 6. Performance checklist before shipping

- Keep real-time lights ≤ 8 (street lamps already respect this budget)
- Traffic density slider: 8–14 cars on mid-range devices
- Quality level 0/1/2 maps to `QualitySettings` (menu → Settings → Graphics)
- Rain particle budget is 600; lower `maxParticles` for low-end devices
- All generated meshes are combined per material; no per-frame allocations in
  `VehicleController`, `TrafficCar` or `HUDView` update paths

## 7. Troubleshooting

| Symptom | Fix |
| --- | --- |
| Pink materials | URP asset not assigned (§4) — code falls back, but assign it for correct lighting |
| No engine sound in a build | device muted / `AudioListener` paused while in menu; check `EngineAudio` volume |
| Scene missing from build | `File → Build Settings → Add Open Scenes` |
| Save file not written | check `Application.persistentDataPath` in logcat (`street_legends_save.json`) |
| Steering feels inverted | Settings → Steering sensitivity; the value wraps 0.50 → 1.75 |
