# Windows setup

1. Close Deadlock and sign in to Steam.
2. [Download LaneScout.exe](https://github.com/TrackingZenith/LaneScout/raw/bb8e2932a75c4707a7c7f6921526ae252b85c0ca/LaneScout.exe) and save it somewhere you control. Run it as a normal user.
3. Click **Set up and launch**. If the reader is already installed, click **Launch Deadlock**.
4. Queue for a normal 6v6 and press **Alt+Tab** during swaps. Lower scores suggest an easier matchup. Make the swap in Deadlock.

The EXE is portable. Keep it and open it each time you play. It requires Windows x64 with .NET Framework 4.8, Steam, Deadlock and an internet connection. You don't need Python, a mod manager or an API key to play.

## Verify the download

Version 5.2 is unsigned. Windows may show an unknown publisher warning. Check the file before opening it. In PowerShell from the download folder, run `Get-FileHash .\LaneScout.exe -Algorithm SHA256`. The expected SHA-256 is

```text
1a14e20fd098e50f0a1c098592a6e861489f2310a7a2ef5a7dd915407da1a7ab
```

If the hash differs, don't run the file.

## Setup and removal

The first setup builds the HUD reader from your local game files. If add-ons are disabled, Lane Scout backs up `gameinfo.gi` beside the original and adds the required search paths. It leaves working mod manager settings intact. [Read the privacy and game risks](SECURITY.md).

Close Deadlock and select **Settings > Swap reader > Remove reader** before deleting the EXE. Removal undoes Lane Scout's settings when the marked entries are unchanged and no other add-ons rely on them. Backups and game logs stay on your PC.

## Troubleshooting

- **Other add-ons or custom settings** - Lane Scout won't automatically enable unknown files. Check the folder and use your existing mod manager to enable trusted add-ons.
- **Account or game missing** - Open **Settings > Steam and game log**. Select `console.log` or `gameinfo.gi` in the local citadel folder. Network drives and linked folders are unsupported.
- **Steam verification or logging failed** - Set `-condebug` in Deadlock's Steam launch options and start the game from Steam.
- **HUD or template changed** - Check for an updated build. After game patches, use the original EXE to remove its reader before installing a different reader version.

## Optional source build

Install Deadlock through Steam. Use 64-bit Windows with .NET Framework 4.8 and 64-bit Python 3.12. Download the source ZIP from GitHub, extract it and open PowerShell in the folder containing `build.ps1`.

```powershell
python -m venv .venv
.\.venv\Scripts\python.exe -m pip install -r .\src\requirements.txt
.\build.ps1
```

The build creates `LaneScout.exe` in that folder. If it cannot find Deadlock, set `DEADLOCK_CITADEL` to the full path of your `Deadlock\game\citadel` folder and rerun the build.

