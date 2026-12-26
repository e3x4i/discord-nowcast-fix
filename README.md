# Discord Nowcast Fix

[Русский](README.ru.md) · [Download the latest release](https://github.com/e3x4i/discord-nowcast-fix/releases/latest)

**2.1.0** is available as the [stable release](https://github.com/e3x4i/discord-nowcast-fix/releases/tag/v2.1.0). Playing media now takes priority over automatic application activities by default. In Activity → Configure music → Sources, choose a source to pin it immediately; the choice survives restarts. A missing pinned source is awaited rather than replaced. Return to Automatic selection to unpin it. The media-priority switch is under Behavior; apply music settings after changing it. Explicit custom statuses keep their priority.

Show what is playing in Windows applications in your Discord activity. A Windows desktop fork of [the original Discord Nowcast by playsin](https://github.com/playsin333/discord-nowcast), maintained by **e3x4i**.

Covers, custom pictures and automatic application icons no longer require an account in 2.1.0. Discord sign-in is optional and remains available for profile import.

## Download

Download **Discord-Nowcast-Fix-Setup-2.1.0.exe** from Releases. Choose **English** or **Russian** in the installer: the same language is used in the application. English is the default. Two portable ZIPs are also provided, one for each language. Extract the whole archive before starting `Nowcast.Fix.exe`.

Requires 64-bit Windows 10/11, .NET Framework 4.8 and the Discord desktop app. Windows media integration depends on the player exposing its current media session. There is no Linux build in this release. The executable is not code signed.

## Features

- Game studio with a bundled library of over 25,000 games, native-process and RPC/console filters, searchable names/IDs/EXEs and cached game icons.
- Variety and sequential hours sessions, 1/2/4/8-hour presets, a custom timer, smart breaks and local history import/export. Experimental RPC is opt-in; completed intervals do not guarantee Discord badges.
- ChatGPT desktop application detection with a bundled icon. Chat titles and message contents are not read.
- Profile-frame spacing preserves decorative overflow while keeping names, hints and activity readable. Recycled game rows cancel obsolete image requests.
- The original marketplace tab and its account-menu links have been removed. The separate local cosmetics catalog remains available.

- Full English and Russian interface resources, including dialogs, tooltips and tray menus. User titles and media metadata keep their original language.
- Grayscale interface with evenly spaced top tabs, a sliding selection indicator and animated page transitions.
- Edit the active media title, artist, album and cover while retaining playback timing.
- Save title cleanup rules, automatically remove common Rezka title clutter, and look up film posters on Wikipedia.
- Use player covers, custom image files or image URLs. Cover uploads work without signing in, through the fork's own service with upload and storage limits.
- Discord sign-in and profile import through `nowcast.e3x4i.cc`.
- Search a bundled cosmetics catalog; download selected assets and cache them locally. Preview avatar decorations, profile frames and effects inside Nowcast.
- Custom statuses, application activity integrations, local statistics and startup settings, including starting in the tray at Windows login.
- Automatic updates are disabled. Install future releases manually.

Cosmetics are **local previews**: selecting an item does not purchase, unlock or apply a Discord decoration. Discord OAuth does not expose every profile effect. The public cosmetics catalog is a bundled third-party snapshot, so availability can change. Media art and external services depend on network availability and matching data.

## Build

On Windows with .NET Framework 4.8:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1 -Language en
powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1 -Language ru
```

Outputs are in `build/Nowcast-en` and `build/Nowcast-ru`. Both contain the complete runtime assets and both language resources. `language.txt` selects the default; `--lang=en` or `--lang=ru` overrides it for a launch.

Install Inno Setup 6 or newer, then compile `installer.iss` after building English. The installer bundles both languages and writes the user's language choice. `package.ps1` builds both portable archives, the installer and SHA-256 checksums.

The repository contains production source and required assets. Development previews, beta executables, personal settings, sessions, caches and test output are excluded. Portable settings live in the `data` folder beside the executable; the protected account session lives in the current user's Local AppData. Back up your settings before moving an existing portable installation.

## Account and cover backend

`server/accounts` contains the Cloudflare Worker and D1 schema used for login and cover hosting. See [backend setup](server/accounts/README.md) for self-hosting. Discord tokens and client secrets stay on the server; the Windows client stores its own session using Windows DPAPI. No deployment credentials are included.

## Credits and license

Original project: [playsin333/discord-nowcast](https://github.com/playsin333/discord-nowcast). Original copyright and the [MIT license](LICENSE) are retained. Fork changes by e3x4i. Third-party notices are included in `third-party`; cosmetic metadata and media assets retain their respective owners' rights.
