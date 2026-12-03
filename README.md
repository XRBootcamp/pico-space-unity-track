# PICO Unity Tutorial · Week 1: Productivity Garden (PICO Spatial)

**Goal of this week:** two PICO Spatial apps that run side by side in your room and talk to each other. A to-do list
(XRTodo) and a garden bed (XRGarden): every finished task grows a plant in the garden. You build both with an AI coding
agent (Claude Code), PICO's MCP tools and the PICO CLI, and test them in the PICO Emulator.

| Folder | App |
|---|---|
| `XRTodo/` | A to-do list in a window. Finishing a task plants a seed in the garden |
| `XRGarden/` | A garden bed in a volume whose plants grow with every finished task. It can be scaled and expands into Full Space |

## Branches
| Branch | What's in it |
|---|---|
| `week1-a-start` | Where the video starts. Clone this one to build along |
| `week1-b-end` | The finished apps, chapter checkpoints tagged `week1/*` |

```
git clone -b week1-a-start https://github.com/XRBootcamp/pico-space-unity-track.git
git tag -l "week1/*"                      # the chapter commits
git diff week1/ch04-todo-finish-tasks -- XRTodo/        # compare your work with a chapter
git checkout week1/ch04-todo-finish-tasks -- XRTodo/    # or reset to it (close Unity first)
```

## What you need
- Unity **6000.3.24f1** with Android Build Support
- The PICO Emulator (no headset needed), or a PICO Space Pro with PICO OS 6
- Claude Code with the PICO CLI and Unity MCP (set up below, once per project folder)

## Start the PICO Emulator (macOS)
1. Download it from [PICO Developer resources](https://developer.picoxr.com/resources/) and unzip it.
2. In a terminal in the unzipped folder: `chmod +x start-emulator.sh` once, then `./start-emulator.sh`.
   On the first start macOS may ask for your password (it removes the quarantine flag).
3. `adb` comes with the emulator in its `platform-tools` folder: add it to your `PATH`. `adb devices` lists
   the emulator’s serial while it runs, for example `emulator-5554`.
4. Move around: W/A/S/D and the mouse wheel, Q/E down and up, right-drag turns your head, Cmd+R resets the view.

[PICO Emulator deep dive (video)](https://www.youtube.com/watch?v=_3cWshyFhCw) ·
[Navigate the emulator UI](https://developer.picoxr.com/document/spatial-toolkit/pico-emulator-ui/) ·
[Emulator hand tracking](https://developer-cn.picoxr.com/en/document/spatial-toolkit/emulator-handtracking/)

## Agent, PICO CLI and Unity MCP
1. Install Claude Code (`curl -fsSL https://claude.ai/install.sh | bash`), run `claude` once and log in.
2. Start `claude` in the project folder (`XRTodo/` or `XRGarden/`) and let it run PICO's
   [installation guide](https://github.com/Pico-Developer/PICO-Intelligent-Plugins/blob/main/docs/pico-cli-installation-guide.md):
   `pico-cli setup --agent-tool claude-code --scope local --platform unity`. Then restart the agent.
3. In Unity: *Edit → Project Settings → AI → Unity MCP*: confirm the connection and enable the PICO tools. Allow both
   MCP servers in the agent (`pico-dev-knowledge`, `unity-mcp`) and ask "Can you see my scene?".

## Open and run
1. Open `XRTodo` or `XRGarden` in Unity 6000.3.24f1 with **Android** as build target.
2. XRGarden only: the **Tutorial Portal** opens on the *Assets* tab. Click **Import** to get the plant models (free
   models from polyfork.dev, not part of the repository for licence reasons).
3. Try it live with [Play-to-PICO](https://developer.picoxr.com/document/pico-unity-pico-spatial-guide/play-to-pico/),
   or build both apps and start them side by side in the emulator.

## Good to know
- **Play-to-PICO:** restart the server app in the emulator before each Play. After you stop, the emulator keeps showing
  the last frame. Material colours (`_BaseColor`) update live with
  [dynamic materials](https://developer.picoxr.com/document/pico-unity-pico-spatial-guide/9taglb7w/).
- **Clicks in the emulator:** rest the pointer on a button for about a second before you click; quick clicks can get lost.
- **The two apps talk through an Android broadcast** (chapter 7): test that part with both apps built and installed,
  not in Play-to-PICO.
- **Start over:** the apps save the list and the garden on the device: `adb shell pm clear mixed.world.xrtodo`,
  `adb shell pm clear mixed.world.xrgarden`.
- **Fresh clone:** the first time Unity opens a project, the PICO SDK can reset its PICO settings to the defaults. The
  Tutorial Portal puts them back and says so in the Console. Nothing to do for you.
- **Changed prefabs after a build:** during an Android build PICO's Spatial Adapter writes `PrefabId` components into
  prefabs, so git shows them as changed. That is harmless: keep them or discard them (`git checkout -- <path>`).
- **One adb only:** two different adb versions (e.g. Unity's and Homebrew's) restart each other's server
  (`daemon not running; starting now`) and devices drop out of `adb devices`. Use one of them.
- **`pico-cli doctor` reports errors right after the setup:** usually a timeout. Run it again.
- **Unity 6.6:** PICO supports Unity 6000.3 LTS. If you open a project with 6.6 anyway, apply **Patch for Unity 6.6** in
  the Tutorial Portal and don't commit the result (the patched adapter must not be shared).

## Links
[PICO Spatial mode](https://developer.picoxr.com/document/pico-unity-pico-spatial-guide/pico-spatial-mode-overview/) ·
[Unity UI in PICO Spatial](https://developer.picoxr.com/document/pico-unity-pico-spatial-guide/unity-ui/) ·
[Spatial input](https://developer.picoxr.com/document/pico-unity-pico-spatial-guide/spatial-input/) ·
[Spatial camera (Full Space)](https://developer.picoxr.com/document/pico-unity-pico-spatial-guide/spatial-camera/) ·
[Supported Unity features](https://developer.picoxr.com/document/pico-unity-pico-spatial-guide/supported-unity-features-and-components/) ·
[Android broadcasts](https://developer.android.com/develop/background-work/background-tasks/broadcasts) ·
[PICO Unity SDK](https://developer.picoxr.com/document/pico-unity-quickstart/)
