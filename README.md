# Linux Unity Mouse Compatibility 1.0.0

If you enjoy what you see here and would like to support me, you can use these links to donate to me: [Ko-fi](https://ko-fi.com/lnrwk), [Buy Me a Coffee](https://buymeacoffee.com/loonerwikif), or [PayPal](https://paypal.me/loonerwikisupport). Thank you for your consideration, and I do hope you enjoy what I did.

<p align="center">
  <img src="Wiki%20tan%20Money.webp" alt="Wiki-tan with money" width="256">
</p>

**Contact LoonerWiki:** [GitHub](https://github.com/LoonerWiki) · [X](https://x.com/loonerwiki) · [Bluesky](https://bsky.app/profile/loonerwiki.bsky.social) · [Telegram channel](https://t.me/loonerwiki) · Discord: `loonerwiki`

This plugin works around missed clicks after moving Balloon Pump Simulator to another monitor on Linux. Start **Play Modded.sh**, keep **Fullscreen Window** selected and move the game to the display you want. Try clicking the **Options** gear and dragging the **Camera** slider. No calibration or primary-display change is needed.

## Verify the download

Download the ZIP and its matching `.sha512` file from the same release or GitHub Actions run. In the folder containing both files, run `sha512sum --check` with the checksum filename. For example, for build 2:

```sh
sha512sum --check LinuxUnityMouseCompatibility-1.0.0-build-2-Plugin.zip.sha512
```

Check that the ZIP reports `OK` before extracting it. Each build generates a checksum for its own ZIP, even when the version number stays the same.

## Install or disable

With the game closed, place `LinuxUnityMouseCompatibility.dll` in `BepInEx/plugins/` and use your BepInEx 5 launcher. If upgrading, remove the old `MouseCompatibility.dll` from that folder. The renamed plugin keeps your existing settings and is enabled by default on a new installation. Launching `BalloonPumpSimulator.x86_64` directly runs the original game.

To disable the workaround, close the game and set `Enabled = false` in `BepInEx/config/local.balloonpump.mousecompatibility.cfg`. To uninstall, remove just `BepInEx/plugins/LinuxUnityMouseCompatibility.dll`.

## What it corrects

In the affected Unity build, one mouse movement can produce a correct position followed by a second copy shifted by a monitor. Button and wheel events can carry the same shift. The plugin keeps the last local position for those events and removes the duplicate movement before Unity combines the samples. It preserves the original buttons, wheel values and timestamps.

The workaround runs only for a focused Linux **Fullscreen Window** with multiple monitors and one active game display. Windowed mode and locked-cursor controls are left alone. It needs a valid local mouse position, so if the pointer was stationary during a monitor switch, move it slightly inside the game.

`BepInEx/LogOutput.log` shows `Watching for displaced fullscreen mouse input.` at startup and `Corrected a fullscreen mouse position offset.` once when a correction occurs. If an update changes Unity's input hook, check the log for a warning.

Tested with the Linux x86-64 Mono game, Unity 6000.5.4f1 and BepInEx 5.4.23.6. No other mods are required. [Unity issue UUM-150215](https://issuetracker.unity.com/issues/24153/mouse-input-hit-detection-fails-when-player-is-set-to-fullscreen-window-and-located-on-a-secondary-monitor-on-linux)

## Identify a build

Look for `Build:` in `BepInEx/LogOutput.log`. For example, `1.0.0+build.2.attempt.1.gf078b023` means plugin version **1.0.0**, build **2**, first attempt, commit **f078b023**. The DLL also records the full Git commit and branch or tag when available. A local build with uncommitted changes to tracked files adds `.dirty`.

## Publish an existing build

GitHub Actions builds pushes to any branch or tag containing the workflow. You can also select **Actions → Build Linux Unity Mouse Compatibility → Run workflow** once the workflow is on the default branch. Each new run gets a build number. A second attempt at build 2 adds `-attempt-2` to the filenames. Publishing stays manual.

1. Open the successful run in **Actions**. Under **Artifacts**, download the ZIP and `.sha512` with the same build and attempt. Verify the ZIP as above.
2. Open **Releases → Draft a new release**. Choose an unused release tag pointing to the commit in the run summary. You can create a new tag in the form if the target branch still points to that commit.
3. Attach both downloaded files unchanged. For Plugin Manager, leave **Pre-release** unchecked and select **Set as latest release**. Click **Publish release** when ready.

If the branch has moved, tag the original commit locally and push that tag before step 2. For example, replace `COMMIT_SHA` with the full commit from build 2:

```sh
git tag v1.0.0-build-2 COMMIT_SHA
git push origin refs/tags/v1.0.0-build-2
```

A tag push can start another build. Keep the files from the run you tested. To add a missing checksum to an existing editable release, use **Edit → Update release**. Keep one plugin ZIP per release. Plugin Manager compares the version in `[BepInPlugin]`, so increase that version before building an update for existing users.

## Package locally

Place the repository beside `BepInEx/` and `BalloonPumpSimulator_Data/` under the name `LinuxUnityMouseCompatibility`. From the repository, run `./build.sh --package 2` with an unused build number. The ZIP and checksum go into `../Releases/LinuxUnityMouseCompatibility/1.0.0/`. Running `./build.sh` without arguments builds the DLL directly into `BepInEx/plugins/`.
