# Linux Unity Mouse Compatibility 1.0.0

This plugin works around missed clicks after moving Balloon Pump Simulator to another monitor on Linux. Start **Play Modded.sh**, keep **Fullscreen Window** selected and move the game to the display you want. Try clicking the **Options** gear and dragging the **Camera** slider. No calibration or primary-display change is needed.

## Install or disable

With the game closed, place `LinuxUnityMouseCompatibility.dll` in `BepInEx/plugins/` and use your BepInEx 5 launcher. If upgrading, remove the old `MouseCompatibility.dll` from that folder. The renamed plugin keeps your existing settings and is enabled by default on a new installation. Launching `BalloonPumpSimulator.x86_64` directly runs the original game.

To disable the workaround, close the game and set `Enabled = false` in `BepInEx/config/local.balloonpump.mousecompatibility.cfg`. To uninstall, remove just `BepInEx/plugins/LinuxUnityMouseCompatibility.dll`.

## What it corrects

In the affected Unity build, one mouse movement can produce a correct position followed by a second copy shifted by a monitor. Button and wheel events can carry the same shift. The plugin keeps the last local position for those events and removes the duplicate movement before Unity combines the samples. It preserves the original buttons, wheel values and timestamps.

The workaround runs only for a focused Linux **Fullscreen Window** with multiple monitors and one active game display. Windowed mode and locked-cursor controls are left alone. It needs a valid local mouse position, so if the pointer was stationary during a monitor switch, move it slightly inside the game.

`BepInEx/LogOutput.log` shows `Watching for displaced fullscreen mouse input.` at startup and `Corrected a fullscreen mouse position offset.` once when a correction occurs. If an update changes Unity's input hook, check the log for a warning.

Tested with the Linux x86-64 Mono game, Unity 6000.5.4f1 and BepInEx 5.4.23.6. No other mods are required. [Unity issue UUM-150215](https://issuetracker.unity.com/issues/24153/mouse-input-hit-detection-fails-when-player-is-set-to-fullscreen-window-and-located-on-a-secondary-monitor-on-linux)
