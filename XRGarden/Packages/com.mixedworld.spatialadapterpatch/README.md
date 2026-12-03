# PICO Spatial Adapter Patch for Unity 6.6

Makes PICO Spatial Adapter 6.1.0 compile on Unity 6000.5+ (e.g. 6.6). Editor-only, no dependencies.

## Install
Copy the folder `com.mixedworld.spatialadapterpatch` into the project's `Packages/` folder.

## Use
**Tools → PICO Spatial Adapter → Apply Unity 6.6 Patch**. The result is shown in the Console.

To revert: **Tools → PICO Spatial Adapter → Revert Unity 6.6 Patch**, then close Unity, delete the shown folder and reopen the project.

## Notes
- Contains no PICO code. Do not commit or share the patched adapter in `Packages/com.bytedance.pico.spatialadapter/` – its license forbids redistribution.
- On Unity 6.6, choose **Ignore** in the Safe Mode dialog before applying the patch.
