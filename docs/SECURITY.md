# Privacy and game risks

Lane Scout is unofficial. Valve has not confirmed approval. Live assistance and game modifications can put your account at risk. Review the [Steam Subscriber Agreement](https://store.steampowered.com/subscriber_agreement/) before use.

- Keep your game log private. The HUD reader writes player names, Steam IDs, heroes and lanes there. Removing the reader leaves the log in place.
- Lane Scout matches names and calculates scores locally. It never uploads the log. [Deadlock API](https://api.deadlock-api.com/docs) receives public account, hero and match IDs, filters and broadcast queries. This can include your Steam ID. Broadcast requests may count toward spectator limits.
- The asset host receives portrait requests. Statlocker opens when you click a profile link. These services can see your IP address.

## Installation

The portable EXE is unsigned. [Verify the download](GUIDE.md#verify-the-download) and run it without administrator privileges.

Setup reads the HUD from the local game archive and fetches a [Deadlock Mod Manager template](https://github.com/deadlock-mod-manager/deadlock-mod-manager/blob/main/apps/desktop/src-tauri/src/panorama/script_template.vjs_c) from GitHub. It checks the HUD, template and assembled reader against the expected SHA-256 values before installing. GitHub can see the request and your IP address. See the [upstream license](LICENSE-DMM.txt).

Setup enables add-ons only on recognized stock settings with no other dormant files. It backs up the config before editing. Only install add-ons you trust.

Report concerns privately. Omit credentials, screenshots and real player data.
