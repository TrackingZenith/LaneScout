# Lane Scout

A Windows companion for Deadlockâ€™s lane swap window. It reads the current matchup, shows the six opponents grouped by lane and updates the recommendation when the pairings change.

**[Setup and troubleshooting](GUIDE.md)** Â· Windows x64 Â· Steam Â· Deadlock Â· No API key

This is a source release. [Build the app](#build-from-source) on the PC where Deadlock is installed. The reader modifies the local HUD and writes player IDs and names to the game log. Keep that log private. Valve has not confirmed approval for this tool.

## Using Lane Scout

With a locally built copy, open **LaneScout.exe**, enable the swap reader and select **Launch Deadlock**. Alt+Tab during swaps. You can queue again without resetting the app. The next lobby replaces the previous result.

Steam account detection is local. A Steam ID alone cannot supply live lanes. The reader uses the gameâ€™s add-ons path and `console.log`. Deadlock Mod Manager is optional. If public data arrives late or the HUD does not expose the pairs, Lane Scout may be unable to recommend a lane in time.

## Model and tests

The initial pick uses local estimates for each hero, lane and hero pairing. It updates as the previous weekâ€™s player history arrives. The [evaluation report](EVALUATION.md) explains the test on 111,821 held-out games and what it can measure. [Study files](study/README.md) are optional and contain no individual match records.

Run `test.ps1` to exercise the packaged model, timing filters, lane swaps and log reader offline.

## Build from source

Use 64-bit Windows with .NET Framework 4.8, 64-bit CPython 3.12 and a local Steam installation of Deadlock. Python is needed only for building. From PowerShell in the extracted source directory, run

```powershell
python -m venv .venv
.\.venv\Scripts\Activate.ps1
python -m pip install -r requirements.txt
.\build.ps1
```

The five Windows build dependencies are pinned by version and wheel hash. Use a clean virtual environment. See [security notes](SECURITY.md) for what leaves the PC and what to exclude from a release.

The builder finds Deadlock in Steamâ€™s library folders. If necessary, set the environment variable `DEADLOCK_CITADEL` to the full path of the gameâ€™s `game\citadel` folder first.

The build reads the local team HUD, verifies a [script template from Deadlock Mod Manager](https://github.com/deadlock-mod-manager/deadlock-mod-manager/blob/main/apps/desktop/src-tauri/src/panorama/script_template.vjs_c) against the SHA-256 digest in `addon.py`, and packages the reader in `LaneScout.exe`. For offline builds, supply that exact template as `blank.vjs_c` next to the builder. The build never installs the reader or changes game files.

## Privacy and distribution

The app uses [Deadlock API](https://api.deadlock-api.com/docs) directly from each PC. Read the [data and risk notes](GUIDE.md#data-and-risks) before use. Keep logs, screenshots with player information, account IDs, credentials and local builds out of source control.

The source archive excludes compiled game resources. The local executable embeds a modified game HUD and a script container derived from the [GPLv3 Deadlock Mod Manager project](https://github.com/deadlock-mod-manager/deadlock-mod-manager). See [the upstream license](LICENSE-DMM.txt). Deadlock and its game content belong to Valve. Check permissions and applicable license terms before distributing generated files. This is an unofficial project, with no guarantee of approval or compatibility.
