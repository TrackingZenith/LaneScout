# Setup

Lane Scout uses a HUD add-on. Valve has not confirmed approval. [Read the risks](SECURITY.md) before playing.

## Build on Windows

Install Deadlock through Steam. Use 64-bit Windows with .NET Framework 4.8 and 64-bit Python 3.12. Download the source ZIP from GitHub, extract it and open PowerShell in the folder containing `build.ps1`.

```powershell
python -m venv .venv
.\.venv\Scripts\python.exe -m pip install -r .\src\requirements.txt
.\build.ps1
```

The build creates `LaneScout.exe` in that folder. If it cannot find Deadlock, set `DEADLOCK_CITADEL` to the full path of your `Deadlock\game\citadel` folder and rerun the build.

## Play

1. Sign in to Steam and close Deadlock.
2. Open **LaneScout.exe** and select **Enable swap reader** if prompted.
3. Click **Launch Deadlock** and queue for a normal 6v6.
4. Press **Alt+Tab** during swaps. Lower scores mean an easier estimated matchup. Make the swap in Deadlock.

The next lobby replaces the previous result automatically.

## Troubleshooting

**Add-ons disabled**  
Enable modded play in [Deadlock Mod Manager](https://github.com/deadlock-mod-manager/deadlock-mod-manager/blob/main/apps/docs/content/docs/using-mod-manager/getting-started.mdx), launch once and close the game. Alternatively, back up `gameinfo.gi` and follow the [manual setup](https://wiki.divineskins.gg/en/docs/deadlock/getting-started/install-by-hand) for `SearchPaths`. The game must load `citadel/addons` before `citadel`. Lane Scout installs the reader itself.

**Account or game missing**  
Open **Settings > Steam and game log**. Enter your own Steam ID and select `console.log` or `gameinfo.gi` from the local citadel folder. Network drives and linked folders are unsupported.

**Steam verification failed or log disconnected**  
Set `-condebug` in the game's Steam launch options and restart Deadlock through Steam.

**Waiting for lanes**  
Check **Settings > Swap reader**. After updates, check that add-ons are still enabled. Close Deadlock before removing the reader. Use the original app version to remove an older reader.
