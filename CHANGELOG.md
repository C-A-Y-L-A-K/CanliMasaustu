# Changelog

All notable changes to Live Desktop (Canlı Masaüstü) are listed here.
This project follows [Semantic Versioning](https://semver.org/).

## [2.0.0] — 2026-12-16

### Added
- **English interface.** The whole app is available in English and Turkish. Pick the language in the setup wizard or switch it any time from the tray menu (*Language*). By default it follows the Windows display language.
- **Vault password recovery with pictures.** When the vault is first opened you pick 4 of 9 pictures in order. If you forget the password, *I forgot my password* lets you click the same pictures and choose a new one, without losing files. Pictures are shuffled every time, and after 5 wrong sequences recovery is blocked for 5 minutes.
- Starting the app a second time no longer creates a second copy; it opens Settings in the running one.
- Explorer crashes/restarts are detected: the video wallpaper and panels come back by themselves. The video also adapts when the display layout changes.
- Unexpected errors are written to `hatalar.log` and shown as a short notification instead of closing the app.

### Changed
- The program is now **`LiveDesktop.exe`** (was `CanliMasaustu.exe`). Settings and data are kept; "Start with Windows" moves to the new exe automatically.
- Source code, comments, file and folder names are now in English (`LiveDesktop/`, `Uninstaller/`, `LiveDesktop.sln`).
- Vault keys are now wrapped (random data key + password key), so the password can be changed without re-encrypting files. Existing vaults are upgraded automatically on the next unlock.
- The uninstaller follows the app's language and also removes the new exe.

### Fixed
- The mouse hook runs on its own thread, so Windows can no longer silently remove it when the UI is busy (hidden hotspots stopping to work).
- Settings, notes and to-dos are written atomically; a crash or power cut cannot corrupt them.
- Settings are cached in memory and written in batches (dragging a volume slider no longer writes the file dozens of times per second).
- Music panel: opening it while it was still starting could show "Could not open YouTube Music"; closing it during a status update could crash the app.
- Opening a large file from the vault no longer freezes the UI.
- A single unreadable Steam manifest no longer empties the whole game list.
- A broken wallpaper image no longer crashes the screensaver; huge wallpapers are decoded at screen size.
- Process handle leaks while watching Spotify.
- The vault lock icon was black on dark themes.

## [1.1.1] — 2026-12-16

### Added
- **Uninstaller (`Uninstall.exe`).** Removes the program and all of its data (AppData included) and finally deletes itself. Pocket files are moved to the desktop, notes can be saved, and the vault asks for confirmation if it contains files.
- The app appears in Windows **Settings → Apps** and the tray menu has *Uninstall…*.

## [1.0.0] — 2026-12-16

First release: invisible hidden hotspots, hidden pocket, AES‑256 encrypted vault, Opera GX style side strip (pins, to-do, notes, YouTube Music / Spotify), folder shortcuts, Steam/Epic game launcher, video wallpaper, screensaver, themes and a setup wizard.

[2.0.0]: https://github.com/C-A-Y-L-A-K/CanliMasaustu/releases/tag/v2.0.0
[1.1.1]: https://github.com/C-A-Y-L-A-K/CanliMasaustu/releases/tag/v1.1.1
[1.0.0]: https://github.com/C-A-Y-L-A-K/CanliMasaustu/releases/tag/v1.0.0
