# BUILDING STREET LEGENDS — Android APK / AAB

The project builds with **Unity 2022.3.45f1** (any 2022.3 LTS), **IL2CPP**, **ARM64**,
**minSdk 24 / API 34**. There are two supported build paths. Both need a Unity licence —
Unity does not allow licence-free builds, and this project never ships a fake APK.

---

## Path A — GitHub Actions (recommended)

The workflow [`.github/workflows/release-android.yml`](.github/workflows/release-android.yml)
does everything automatically:

1. **static-checks** — C# syntax parse + scene/GUID wiring (`Tools/verify_project.py`),
   no licence needed, runs on every push/PR.
2. **build-android** — `game-ci/unity-builder@v4`:
   - platform `Android`, export type `androidPackage` (APK) + `androidAppBundle` (AAB)
   - scripting backend and architecture come from `ProjectSettings/ProjectSettings.asset`
     (IL2CPP + ARM64 only)
3. **release** — uploads `StreetLegends-APK` / `StreetLegends-AAB` artifacts (30 days)
   and creates a GitHub Release (`v0.1.xxx`) with both files attached.

### One-time setup (required — ~10 minutes, free)

Unity Personal is free for this revenue level. Generate a licence file and add it as a
repository secret. **Never commit licence files.**

1. Download and install [Unity Hub](https://unity.com/download), then Unity **2022.3.45f1**
   (or any 2022.3 LTS) with the **Android Build Support** module. Sign in with your Unity
   account — the free **Personal** licence activates automatically for local use.
2. Create the manual activation request file for CI — run in a terminal, in any folder:

   Windows (command prompt):
   ```bat
   "C:\Program Files\Unity\Hub\Editor\2022.3.45f1\Editor\Unity.exe" -batchmode -nographics -quit -logFile manual.log -createManualActivationFile
   ```

   Linux / macOS (with Unity installed), or Docker (no local Unity needed):
   ```bash
   unity-editor -batchmode -nographics -quit -logFile - -createManualActivationFile
   # or:
   docker run --rm -v "$(pwd)":/activity unityci/editor:ubuntu-2022.3.45f1-android-3.1.0 \
     xvfb-run -a unity-editor -logFile - -nographics -batchmode -quit -createManualActivationFile
   ```

   → creates **`Unity_v2022.3.45f1.alf`** in the current folder.
3. Upload the `.alf` at <https://license.unity3d.com/manual>, choose the **Personal**
   licence when asked, and download the returned **`.ulf`** licence file.
4. On GitHub → **Settings → Secrets and variables → Actions → New repository secret**:
   - Name: `UNITY_LICENSE` — Value: the **entire content** of the `.ulf` file (it is text).

   (Pro/Plus users instead add `UNITY_EMAIL`, `UNITY_PASSWORD`, `UNITY_SERIAL`.)
5. Re-run the workflow (**Actions → Android Release → Run workflow**). The run now
   proceeds through activation and produces the APK/AAB.

### Where to get the APK after a successful run

- **Release (permanent):** repo **Releases** tab → `v0.1.xxx` → `StreetLegends.apk`
- **Artifact (30-day retention):** the workflow run page → artifacts →
  `StreetLegends-APK.zip`

---

## Path B — Local build on your machine

1. Unity Hub → **Add** → select this repo folder (it contains `Assets/`,
   `Packages/`, `ProjectSettings/`) → open with 2022.3 LTS.
2. First import resolves URP + uGUI from `Packages/manifest.json` (1–3 min).
3. `File → Build Settings` → platform **Android** → **Switch Platform**
   (scene list already contains only `Assets/Scenes/MainScene.unity`).
4. `Edit → Project Settings → Player` already carries the shipping configuration:

   | Setting | Value |
   | --- | --- |
   | Package name | `com.streetlegendsstudio.racing` |
   | Version / code | `0.1.0` / `1` |
   | Min API / Target | 24 / automatic (highest installed, 34) |
   | Scripting backend | IL2CPP |
   | Architectures | ARM64 only |
   | Orientation | Auto rotation, landscape left/right |
   | Colour space | Linear |
   | Graphics API | OpenGLES3 (explicit — broadest device compatibility; URP 14 is fully GLES3 capable. Vulkan can be added in Player Settings for Vulkan-capable devices) |

5. **Build** → `StreetLegends.apk` (release signing uses your own keystore;
   `androidUseCustomKeystore` is off by default, which produces a debug-signed APK
   suitable for side-loading — create a keystore before Play Store upload).

---

## What CI *cannot* do here

- The sandbox/CI has no Unity licence by itself; **nobody** can build a Unity APK
  without one. That is a hard vendor constraint, not a project gap.
- No device testing is possible in CI — real-device QA (touch latency, thermal,
  safe-area on notched screens) still needs a phone.

## Verification status of the code

`Tools/verify_project.py` (run in CI) verifies: C# syntax parse of all scripts,
balanced delimiters, resolvable `using` directives, and scene ↔ meta ↔ build-settings
GUID wiring. It cannot substitute a Unity compilation; the first real build in
`game-ci` is the compile authority. Anything it reports gets fixed before release.
