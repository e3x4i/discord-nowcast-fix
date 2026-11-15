# Discord Nowcast Fix

Show the media playing in your apps in your Discord profile. Nowcast reads the system media session for apps such as Spotify, SoundCloud, Telegram, browsers, and local players, then sends a Rich Presence activity to the Discord desktop client.

## What's new on Windows

- A graphite desktop interface inspired by e3x4i.cc, with a media editor, Discord preview, and tray controls.
- Edit the current title, artist, and album. Pick a local cover or paste a direct HTTPS image URL.
- Save a recurring title trim with **Remember trim**. Nowcast applies it to future titles from the same browser when they match the saved pattern. **Forget rule** removes it.
- Look up film posters on Wikipedia when a browser reports a title in the Rezka format. A manual cover takes priority.
- When **Start with Windows** is enabled, Nowcast starts in the tray at sign-in by default. Turn off **Start in the tray when signing in to Windows** in Settings to show the main window at sign-in.
- Windows updates are manual.

Windows 10 or 11 and the Discord desktop client are required. See [Releases](https://github.com/e3x4i/discord-nowcast-fix/releases) for the Windows installer. Close any running copy of Nowcast before installing. The installer runs for the current user and adds a Start menu shortcut.

## Linux (beta)

The Linux version shows the same kind of Discord activity, including cover art, playback timing, a source button, and a custom status. It reads playback through MPRIS from Spotify, browsers, Telegram, VLC, and other compatible players. If a browser doesn't provide a site address, the activity may show the browser name.

Choose the package for your distribution when Linux assets are available on [Releases](https://github.com/e3x4i/discord-nowcast-fix/releases).

- Ubuntu, Debian, Mint, or Pop!_OS can install the matching `.deb` with `sudo apt install ./discord-nowcast_amd64.deb` on amd64.
- Fedora and openSUSE can install the matching `.rpm` with their package manager.
- Other distributions can run the executable AppImage or standalone binary. Choose the asset matching your architecture.

You can also build the Linux binary with `cd linux && go build -o discord-nowcast .`.

KDE, Cinnamon, XFCE, MATE, and Budgie generally show the tray icon directly. GNOME may require the [AppIndicator extension](https://extensions.gnome.org/extension/615/appindicator-support/). Discord installations from Flatpak and Snap are detected automatically. With Vesktop, enable arRPC.

The tray menu offers status visibility, autostart, settings, logs, and diagnostics. Settings live in `~/.config/discord-nowcast/config.json`. Set `ownPicture` for a custom status image, `fallbackPicture` for tracks without cover art, or `checkUpdates` to `false` to disable Linux release notifications. You can print diagnostics with `discord-nowcast --diagnostics`.

## Build the Windows installer

Run `powershell -NoProfile -ExecutionPolicy Bypass -File build-installer.ps1` from the repository root. The script uses the .NET Framework C# compiler and Inno Setup 6. If Inno Setup is installed in a custom location, pass `-Compiler` with the path to `ISCC.exe`.

## License

Discord Nowcast Fix is based on the original [discord-nowcast](https://github.com/playsin333/discord-nowcast).

MIT. See [LICENSE](LICENSE) for the original copyright and license notice.
