# Lane Scout for Windows

Lane Scout recommends a lane during Deadlockâ€™s swap window using the opposing heroes, their pairings and recent player results. You make the swap in Deadlock. The app needs no API key or Steam password.

## First launch

1. Sign in to Steam on the PC that runs Deadlock. Close the game and open **LaneScout.exe**.
2. Lane Scout looks for the active Steam account and game folder. If either is missing, open **Settings â†’ Steam and game log**. Enter your own account ID or SteamID64. Use the folder icon to choose `console.log` or `gameinfo.gi` in `Deadlock\game\citadel`. Overrides last until you close the app.
3. Click **Enable swap reader** and confirm. If the app says add-ons are disabled, follow one of the setup options below, then click **Check again**. If you already see **Launch Deadlock**, skip this step.
4. Select **Launch Deadlock**. This starts Steam with `-condebug` for this session. Keep Lane Scout open and queue for a normal 6v6.
5. During swaps, **Alt+Tab** to see the recommended lane. Lower scores indicate a potentially easier lane. The lowest-rated individual can be in a different lane.

**Heroes only** means the estimate uses the two heroes, their assigned lane and the map side when known. Lane Scout automatically adds the playersâ€™ last seven days of form when available. The pick may change as stats arrive or opponents swap. Scores are relative ratings. The wider the gap between the two lowest scores, the stronger the signal in testing. A score of 50 does not mean a 50% chance of winning.

Games, win rate and KDA show the previous 90 days on that hero. The six-minute lead column covers the previous seven days on that hero. A dash means no matching sample.

The result stays visible after the game. Queue again when you like. The next lobby replaces the old result automatically. **Last match** reviews a previous game. The back arrow or **Esc** exits a review.

## If add-ons are disabled

Deadlock Mod Manager is optional. The reader needs the game to load `citadel/addons` before the base `citadel` content. Lane Scout can create that directory and install the reader. It does not edit `gameinfo.gi`.

- **Using [Deadlock Mod Manager](https://github.com/deadlock-mod-manager/deadlock-mod-manager/blob/main/apps/docs/content/docs/using-mod-manager/getting-started.mdx)** â€” Check the game path and enable modded play. Use **Launch modded** to apply the configuration, close the game, then return to Lane Scout. Avoid running another reader such as Live Bridge at the same time.
- **Without a manager** â€” Close Deadlock. Back up the current `game/citadel/gameinfo.gi` outside the game folder. Follow the [manual setup guide](https://wiki.divineskins.gg/en/docs/deadlock/getting-started/install-by-hand) for the `SearchPaths` block. Preserve the language and low-violence entries. Check that `Game citadel/addons`, `Mod citadel` and `Write citadel` occur before `Game citadel`. Lane Scout handles the numbered VPK. Skip downloading any other mod.

## Troubleshooting

- **Steam verification failed** — Lane Scout checks the Steam installation path and Valve signature using Windows’ local trust cache. You can still launch Deadlock directly from Steam with `-condebug` and leave Lane Scout open.
- **Unsupported path** — Use local game files on a fixed or removable drive. The app skips network paths, symbolic links and junctions.

- **Game log disconnected** â€” Close the game and use **Launch Deadlock**. If you launch from Steam or another manager, include `-condebug` in Deadlockâ€™s launch options.
- **Waiting for lanes** â€” Lane Scout updates automatically when it receives valid pairs. A missing reader, a HUD conflict, an update or a delayed public feed can prevent a recommendation before swaps end. **Settings â†’ Swap reader** shows whether the reader has reported in this session.
- **Not enough data** â€” At least two lanes need estimates for both heroes. Missing player histories use hero estimates when available. **Too close to call** means the top two scores differ by less than half a point.
- **After a game update** â€” Check that add-ons are still enabled. To remove the reader, close Deadlock and choose **Settings â†’ Swap reader â†’ Remove reader**. Only a file matching this buildâ€™s reader is removed. If changing reader versions, remove the old reader with its original app first.

## Data and risks

The reader adds one HUD file. It writes available names, Steam IDs, heroes and lanes to the local game log. Keep that log private. The app reads the active Steam account and local game files, sends no gameplay inputs and does not upload the log.

[Deadlock API](https://api.deadlock-api.com/docs) receives the requested public account, hero and match IDs, filters and broadcast query. Lane Scout keeps display-name matching on your PC. Its image host serves portraits. Public data can be delayed, incomplete or rate limited. A public broadcast request may count toward spectator limits. If identities remain uncertain, the affected players may receive hero-only estimates. Statlocker opens only when you click a profile arrow.

Lane Scout is unofficial. Valve has not confirmed approval for this tool. Live assistance and game modifications can put an account at risk. Review the [Steam Subscriber Agreement, sections 2 and 4](https://store.steampowered.com/subscriber_agreement/) before using or distributing it.
