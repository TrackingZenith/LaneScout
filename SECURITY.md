# Security and privacy

## What leaves the computer

Lane Scout requires no API key, Steam password or session cookie. It reads the active account ID and installation locations from Windows and reads the local game log. It matches roster names locally. The embedded model computes ratings on the PC.

The app requests public match and player records from [Deadlock API](https://api.deadlock-api.com/docs) using numeric identifiers, filters and a fixed broadcast query. Hero portraits come from its asset host. Clicking a profile arrow opens that player’s Statlocker page in your browser. These services can see the connecting IP address and their respective requests. Your own Steam account ID may appear in a request. The app does not send the console log, send chat messages, run a server or include developer analytics.

The optional HUD reader writes names, account IDs, hero selections and lane assignments into the local console log. Treat the entire log and any saved screenshots as private. Removing the reader does not erase existing logs.

## Local access

Run as a normal Windows user. Keep Steam and the local game and build folders under your control. The app checks the Steam path and embedded publisher signature using Windows’ local certificate cache. It accepts local unlinked game paths and only removes a reader matching the embedded bytes. A compromised PC or writable game installation can still affect results. Log messages and public records are estimates and are unsuitable for authenticating anyone.

Building downloads pinned Python packages and a hash-checked script template. Run builds from a clean checkout in a new environment. The optional study tools have separate dependencies and can create large datasets containing public account IDs. Keep them on your own PC.

## Before sharing

Use only the reviewed source tree. Check every staged file and the full history of any existing repository. Exclude raw data, console logs, screenshots, credentials, local paths, generated game files and executables. Enable secret scanning and push protection where available. See [GitHub’s advice on preventing data leaks](https://docs.github.com/en/code-security/tutorials/secure-your-organization/prevent-data-leaks). If an actual secret has been disclosed, revoke or rotate it before cleaning copies.

Review Valve’s policies and the license of each component before distribution. This project is unofficial and the technical checks do not establish that a game modification or live assistance is permitted.

## Reporting concerns

Use a private reporting channel where available. Share the version, affected component and a description with synthetic examples. Omit credentials, real player data, screenshots and full logs.
