# Changelog

All notable changes to Live Desktop (Canlı Masaüstü) are listed here.
This project follows [Semantic Versioning](https://semver.org/).

## [2.0.3] — 2026-12-29

### Fixed
- **Epic games missing from the games panel.** The rewritten Epic Games Launcher (December 2026) keeps its records in a new place, so games installed or moved since then did not show up. The panel now reads the new records as well as the old ones. Games that are still downloading for the first time, and leftover records of removed games, are not listed.
- **Black desktop at startup, without a video wallpaper.** The app asked Windows to load the wallpaper again each time it started. If the picture had been moved or deleted, that could leave the desktop black. The wallpaper is now left alone unless a video was covering it, and a missing picture is never loaded again.
- **Black desktop after sign-in when the wallpaper picture was moved.** Windows only remembers where the picture is, so moving it (for example into the hidden pocket or the vault) left the desktop black after the next sign-in. The app now notices this, keeps a copy of the picture in its data folder and uses that. The uninstaller does the same with a copy in Pictures. Slideshows, Spotlight and a different picture per monitor are left alone.
- **Epic games now have cover art**, taken from the launcher's own image cache.

## [2.0.2] — 2026-12-23

### Added
- **Panels can be dragged.** Hold the title (or any empty part) of the pocket, vault, folders or games panel and move it, e.g. to reach a file behind it. The next time it opens at its usual place again.

### Fixed
- **Side strip disappeared at random.** "Show desktop" could still cover the strip, because Windows does not always announce that it raised the desktop. The app now follows the real window order, so the strip is back on top of the desktop right away and goes below the apps again afterwards. An open music panel does the same.
- **Side strip could take the keyboard.** Activating the desktop could hand the keyboard to the hidden strip.
- **Games panel could not be closed.** If Windows took the focus away while the panel was opening, it stayed on screen and ✕, Esc and clicks outside did nothing. It now closes like the other panels: with ✕, Esc, a click outside, or a second click on the same spot.
- A panel opened from the tray menu could appear behind the active window.
- The ✕ of the panels disappeared in a light blue square when the mouse was over it.
- **Keyboard not given back.** Closing a panel could send the keyboard to the desktop instead of the app that had it before.
- **Empty panel.** Opening a page while the previous one was still closing left it invisible.
- **Pinning a file closed the panel.** Dropping a file on the strip opened the pins page and closed it again.
- The strip no longer vanishes when the mouse comes back while it is fading out, stays for a moment after a page is closed, does not get stuck after an interrupted drag, and returns to its edge if Windows moves it (e.g. after a resolution change).

### Changed
- The opening, closing and dragging code of the panels is now shared (`PopupPanel`) instead of repeated in each one, and the side strip's pages have their own window.

## [2.0.1] — 2026-12-17

### Added
- **Folders panel: "Add folder" button.** Opens the Windows folder picker; several folders can be added at once. The panel now also opens when the list has a single folder (so folders can be added from it).
- **Installer.** `LiveDesktop-Setup-2.0.1.exe` installs for the current user (no admin rights), or finds an existing installation (1.x included) and updates it in place: the running copy is closed, files are replaced, files of old versions are removed, and shortcuts, the Apps list entry and "Start with Windows" are updated. The portable zip is still available.

### Fixed
- **Vault: changes to opened files were lost.** Opening a file or folder from the vault decrypted a temporary copy, but edits made there (an edited document, a new file inside an opened folder) were never saved back, and the copy was deleted when the app closed. Changes are now encrypted back into the vault a few seconds after they happen.
- **Vault: temporary copies stayed on disk.** A copy is now deleted as soon as no program is using it, instead of staying until the app restarts.
- **Panels closed when a file was clicked.** Clicking a file in File Explorer, to drag it into the pocket, vault or side strip, could close the panel or hide it behind the Explorer window. Now a click on a file or a drag keeps the panel open and brings it back above Explorer (without taking the keyboard); a click anywhere else, also on an empty spot in Explorer, closes it.
- **"Show desktop" hid the side strip.** Win+D or the far corner of the taskbar brought a desktop window to the front that covered the desktop widgets. They now stay visible while the desktop is shown and go back below the apps afterwards.
- **Right-click menus** use the app's theme (dark, rounded, accent highlight) instead of the white Windows menu, and file/folder tiles have a cleaner hover effect (soft highlight instead of a blurry zoom).
- **Black desktop at startup.** When the app started together with Windows, the video could end up in a desktop layer that Explorer replaced a moment later, leaving the desktop black. The video now shows the normal wallpaper until its first frame, checks its place and fixes it, and falls back to the normal wallpaper if the video cannot be played.
- **Keyboard focus stuck on the app.** The video wallpaper could become the active window, and closed panels could keep the keyboard, so keys did not reach the app the user switched to. The video can no longer be activated, the side strip no longer takes the keyboard, and closing a panel gives the keyboard back to the previous app.
- Unpacking the new version over a 1.x folder left both `CanliMasaustu.exe` and `LiveDesktop.exe`, and both could run at once (two tray icons). The new version now closes the old one and removes its exe.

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

First release: invisible hidden hotspots, hidden pocket, AES‑256 encrypted vault, side strip (pins, to-do, notes, YouTube Music / Spotify), folder shortcuts, Steam/Epic game launcher, video wallpaper, screensaver, themes and a setup wizard.

[2.0.3]: https://github.com/C-A-Y-L-A-K/CanliMasaustu/releases/tag/v2.0.3
[2.0.2]: https://github.com/C-A-Y-L-A-K/CanliMasaustu/releases/tag/v2.0.2
[2.0.1]: https://github.com/C-A-Y-L-A-K/CanliMasaustu/releases/tag/v2.0.1
[2.0.0]: https://github.com/C-A-Y-L-A-K/CanliMasaustu/releases/tag/v2.0.0
[1.1.1]: https://github.com/C-A-Y-L-A-K/CanliMasaustu/releases/tag/v1.1.1
[1.0.0]: https://github.com/C-A-Y-L-A-K/CanliMasaustu/releases/tag/v1.0.0
