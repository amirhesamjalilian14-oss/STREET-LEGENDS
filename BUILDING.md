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

### One-time setup — TWO supported ways

Unity Personal is free for this revenue level. **Never commit licence files or
credentials to the repo** — they only ever go into encrypted Actions secrets.

#### Way 1 (recommended): fully automated Personal licence, no manual file handling

The workflow signs in to Unity's licence service by itself and builds in the same run.

1. Create a free Unity account at <https://id.unity.com> (or use an existing one).
2. GitHub → **Settings → Secrets and variables → Actions → New repository secret**:
   - `UNITY_EMAIL` — the e-mail you log in to Unity with
   - `UNITY_PASSWORD` — that account's password
3. Verification-code channel (Unity asks for one at sign-in) — add **one** of these:
   - Authenticator app → add secret `UNITY_TOTP_KEY` = the setup key shown at
     `id.unity.com/en/settings/tfa/new` under *"Can't scan the barcode?"*
   - No authenticator app → Unity e-mails the code; the pipeline reads it over IMAP.
     Supported mailboxes: **Gmail, Outlook/Hotmail, Yahoo, Foxmail, QQ** (IMAP enabled).
     If your mail password differs from `UNITY_PASSWORD`, add secret `EMAIL_PASSWORD`.
     (For Gmail, use an App Password: myaccount.google.com → Security → App passwords.)
4. Run **Actions → Android Release → Run workflow**. The job generates the activation
   file, acquires the Personal licence and builds the APK/AAB in one run.
5. If the mailbox is not IMAP-readable (other providers), use Way 2 below — the failed
   run still uploads a `unity-activation-file` artifact with the `.alf` for you.

> Your Unity credentials live in GitHub's encrypted secret store and are only exposed
> to the workflow steps that need them. They are never printed to logs or committed.

#### Way 2 (fallback): manual .alf → .ulf

1. Generate the activation file — Windows command prompt (Unity Hub installed):

   ```bat
   "C:\Program Files\Unity\Hub\Editor\2022.3.45f1\Editor\Unity.exe" -batchmode -nographics -quit -logFile manual.log -createManualActivationFile
   ```

   Linux / macOS, or Docker (no local Unity needed):

   ```bash
   unity-editor -batchmode -nographics -quit -logFile - -createManualActivationFile
   # or:
   docker run --rm -v "$(pwd)":/activity unityci/editor:ubuntu-2022.3.45f1-android-3.1.0 \
     xvfb-run -a unity-editor -logFile - -nographics -batchmode -quit -createManualActivationFile
   ```

   → creates **`Unity_v2022.3.45f1.alf`** in the current folder.
2. Upload the `.alf` at <https://license.unity3d.com/manual>, choose the **Personal**
   licence when asked, and download the returned **`.ulf`** licence file.
3. GitHub → **Settings → Secrets and variables → Actions → New repository secret**:
   - Name: `UNITY_LICENSE` — Value: the **entire content** of the `.ulf` file (it is text).

   (Pro/Plus users instead add `UNITY_EMAIL`, `UNITY_PASSWORD`, `UNITY_SERIAL`.)
4. Run the workflow (**Actions → Android Release → Run workflow**) to produce the APK/AAB.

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
