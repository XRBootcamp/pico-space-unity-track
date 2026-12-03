# Tutorial Portal (com.mixedworld.tutorialportal)

Editor-only start window for tutorial projects. Works on Unity 6000.3 and 6000.6.
Requires `com.mixedworld.spatialadapterpatch` (the patch logic lives there).

## Install
Copy the folders `com.mixedworld.tutorialportal` and `com.mixedworld.spatialadapterpatch` into the project's `Packages/` folder (next to `Assets/`).
Menu: **Tutorial → Portal**. The window opens once per session when the project opens
(directly on the patch tab if the patch is needed). Toggle on the Start tab.

## Tabs
- **Start** – text from `Config/portal.json`, Unity version, build target check.
- **Assets** – list from `Config/portal.json` (or a project override at `Assets/TutorialPortal/portal.json`);
  the tab is hidden while the list is empty.
  - **Tutorial models**: when the project contains `com.mixedworld.tutorialmodels`, the tab shows its Polyfork models
    with an *Import* button, and the portal opens on this tab while models are missing.
  - Asset Store packages: *Download* opens `storeUrl`. When the `.unitypackage` is in the local Asset Store cache
    (`ASSETSTORE_CACHE_PATH`, else the location set in *Preferences → Package Manager*, else
    `~/Library/Unity/Asset Store-5.x` / `%APPDATA%\Unity\Asset Store-5.x`) the entry shows
    **Downloaded** + *Import*. Without `cacheFileName` the cache file is matched by `displayName` (case/punctuation ignored).
    After an import through Unity it shows **Installed** (remembered in `UserSettings/TutorialPortalImported.txt`),
    or when the optional `installedPath` exists.
  - UPM packages (`upmPackageName` + `upmIdentifier`): *Download* installs directly via Package Manager.
  - Files (`downloadUrl` + `downloadPath`): *Download* fetches the file into `Temp/`, checks `sizeBytes` and `sha256`,
    then moves it to `downloadPath`. Shown as **Installed** while the file exists with the expected size.
  - Entries with `required: true` make the portal open on the Assets tab while they are missing.
- **Patch for Unity 6.6** – buttons and status for `com.mixedworld.spatialadapterpatch`, which makes PICO Spatial Adapter 6.1.0
  compile on Unity 6000.5+ (see its README). The same actions are in the menu **Tools → PICO Spatial Adapter**.

## Asset entry fields (`Config/portal.json`)
| Field | Meaning |
|---|---|
| displayName, publisher, description | Shown in the list |
| storeUrl | Asset Store page opened by *Download* |
| cacheFileName | Optional: exact file name in the Asset Store cache |
| installedPath | Optional: folder/file that exists after import |
| upmPackageName, upmIdentifier | Optional: UPM package instead of Asset Store (direct install) |
| downloadUrl, downloadPath | Optional: a file downloaded directly to `downloadPath` (e.g. a model file); add the path to `.gitignore` |
| sha256, sizeBytes | Optional checks for `downloadUrl` |
| required | Optional: open the portal on the Assets tab while this asset is missing |

## PICO settings guard
On the first import of a fresh clone PICO's `PXR_ProjectSetting.GetProjectConfig()` can run before
`Assets/Resources/PXR_ProjectSetting.asset` is imported; it then writes a default asset over the project's settings
(hand tracking off, PICO Spatial off). `PicoSettingsGuard` keeps a copy of the healthy file in
`ProjectSettings/TutorialPortal/PXR_ProjectSetting.asset.backup` (refreshed on every editor start) and restores it when
that happens. Commit the backup together with the settings.

## Notes
- PICO officially supports Unity 6000.3 LTS. The patch is relevant in PICO Spatial and PICO XR mode: both templates contain the PICO Spatial Adapter.
