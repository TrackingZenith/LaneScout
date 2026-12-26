# Privacy and game risks

Lane Scout is unofficial. Valve has not confirmed approval. Live assistance and game modifications can put your account at risk. Review the [Steam Subscriber Agreement](https://store.steampowered.com/subscriber_agreement/) before use.

- Keep your game log private. The HUD reader writes player names, Steam IDs, heroes and lanes there. Removing the reader leaves the log in place.
- Lane Scout matches names and calculates scores locally. It never uploads the log. [Deadlock API](https://api.deadlock-api.com/docs) receives public account, hero and match IDs, filters and broadcast queries. This can include your Steam ID. Broadcast requests may count toward spectator limits.
- The asset host receives portrait requests. Statlocker opens when you click a profile link. These services can see your IP address.

## Building and sharing

Run as a normal Windows user. The build reads your local HUD and verifies a [Deadlock Mod Manager template](https://github.com/deadlock-mod-manager/deadlock-mod-manager/blob/main/apps/desktop/src-tauri/src/panorama/script_template.vjs_c) by hash. For offline builds, place the verified template in `src/blank.vjs_c` after installing dependencies.

The executable embeds modified game content and a script container derived from Deadlock Mod Manager. See the [upstream license](LICENSE-DMM.txt). Check distribution rights before sharing binaries.

Report concerns privately. Omit credentials, screenshots and real player data.
