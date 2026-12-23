<div align="center">

<img src="docs/logo.png" width="120" alt="Live Desktop logo"/>

# Live Desktop

**An interactive desktop for Windows — your wallpaper becomes something you can click.**

Click an object in your wallpaper → a hidden pocket opens. Move to the screen edge → an icon strip slides out.
Leave the PC idle → the screen softly blurs into a clock.

[![Latest release](https://img.shields.io/github/v/release/C-A-Y-L-A-K/CanliMasaustu?label=release&color=7AA2F7)](../../releases/latest)
![Windows](https://img.shields.io/badge/Windows-10%20%7C%2011-0078D6?logo=windows11&logoColor=white)
![.NET Framework](https://img.shields.io/badge/.NET%20Framework-4.8-512BD4?logo=dotnet&logoColor=white)
![WPF](https://img.shields.io/badge/UI-WPF-6A2C91)
![Languages](https://img.shields.io/badge/languages-English%20%7C%20T%C3%BCrk%C3%A7e-38D9C9)
[![License: MIT](https://img.shields.io/badge/license-MIT-green)](LICENSE)

[**⬇ Download**](../../releases/latest) · [Features](#-features) · [Install](#-install) · [Usage](#-usage) · [Uninstall](#%EF%B8%8F-uninstall) · [Build](#%EF%B8%8F-build-from-source) · [🇹🇷 Türkçe](README.tr.md)

</div>

---

## ✨ Features

| | Feature | What it does |
|---|---|---|
| 🎯 | **Hidden hotspots** | Pick any spot on your desktop — a rectangle, circle, freehand outline or polygon (e.g. the silhouette of something in your wallpaper). Clicking it opens a panel. Hotspots are **completely invisible**: they never block icons and nothing gives them away. |
| 🔒 | **Hidden pocket** | Files and folders you drop into it disappear from the desktop; drag them out to take them back. Like the other panels, it can be moved by its title. |
| 🛡️ | **Encrypted vault** | Stores files encrypted with **AES‑256**; even the file names are encrypted. Locks itself after 5 minutes of inactivity. Forgot the password? Reset it with your **4 recovery pictures**. |
| 🗂️ | **Side strip** | A thin handle on the screen edge. Hover it and an icon strip slides out: **Pins**, **To-do**, **Notes** and **Music**. Drag it to the right, left or top edge. |
| 🎵 | **Music** | **YouTube Music** plays inside the panel; **Spotify** is controlled through the Spotify app (play/pause, skip, per-app volume). The wallpaper video's sound is lowered automatically while music plays. |
| 📁 | **Folder shortcuts** | Click a hotspot to open your favourite folders as tiles. |
| 🎮 | **Game launcher** | Lists your **Steam** and **Epic Games** titles with cover art and starts them with one click. New installs show up automatically. |
| 🎬 | **Video wallpaper** | Plays a video behind your desktop icons, with adjustable volume. |
| 🌙 | **Screensaver** | When the PC is idle the picture slowly blurs and a large clock and date appear. Never starts during a full-screen game or video. |
| 🎨 | **Themes** | 8 themes (6 dark, 2 light) and adjustable panel opacity, applied instantly. |
| 🌐 | **Two languages** | English and Turkish, switchable at any time from the tray menu or the setup wizard. |

Plus: animated panels, a themed tray menu, start with Windows, and a clean uninstaller.

## 📸 Screenshots

<table>
  <tr>
    <td align="center" width="50%"><img src="docs/en/setup.png"/><br/><sub>Setup wizard on first launch</sub></td>
    <td align="center" width="25%"><img src="docs/en/side-strip.png"/><br/><sub>Side strip with the to-do list</sub></td>
    <td align="center" width="25%"><img src="docs/en/tray-menu.png"/><br/><sub>Tray menu</sub></td>
  </tr>
  <tr>
    <td align="center"><img src="docs/en/games.png"/><br/><sub>Game launcher</sub></td>
    <td align="center"><img src="docs/en/vault-lock.png"/><br/><sub>Encrypted vault</sub></td>
    <td align="center"><img src="docs/en/vault-recovery.png"/><br/><sub>Password recovery with pictures</sub></td>
  </tr>
</table>

<p align="center"><img src="docs/en/screensaver.png" width="760"/><br/><sub>Screensaver: your wallpaper blurs, with the time and date on top</sub></p>

## 📥 Install

1. Download **`LiveDesktop-Setup-X.Y.Z.exe`** from [**Releases**](../../releases/latest).
2. Run it and click **Install**. It installs for your user account only (no admin rights) into `%LOCALAPPDATA%\Programs\Live Desktop`, and adds a Start menu shortcut, an optional desktop shortcut and an entry in Windows **Settings → Apps**.
3. Live Desktop starts and the **setup wizard** opens.

**Requirements:** Windows 10 or 11 · .NET Framework 4.8 (built into Windows) · Microsoft Edge WebView2 Runtime (built into Windows 11; only needed for the music panel).

> The app is not code-signed, so Windows SmartScreen may warn on first launch: **More info → Run anyway**.

**Updating:** run the new setup. It finds the installed version (1.x included), closes it, updates it in the same folder and removes files the new version no longer uses. Settings, hidden areas, notes, the pocket and the vault are kept.

**Portable:** each release also has a `LiveDesktop-vX.Y.Z-win.zip`. Extract it to any folder and run `LiveDesktop.exe`.

## 🧭 Usage

**1 · Choose features.** Tick the features you want, choose the background (Windows wallpaper or a video) and the language.

**2 · Draw their places.** For each feature press *Pick area* and draw, on your desktop, the spot that opens it — for example over the cat in your wallpaper. Four drawing modes:

| Mode | How |
|---|---|
| ▭ Rectangle | Drag (Shift: square) |
| ◯ Circle / ellipse | Drag (Shift: perfect circle) |
| ✏ Freehand | Hold the button and trace around the shape |
| ⬡ Polygon | Click each corner, click the first point to finish |

Areas cannot overlap; the other areas are shown with dashed outlines while you draw.

**3 · Choose a look.** Pick a theme and the panel opacity, and finish.

Change settings any time: **right-click the icon next to the clock → Settings**. On Windows 11 the icon may be in the hidden icons area (**^**).

### 🔑 Vault password recovery

The first time you open the vault you pick **4 of 9 pictures, in order** (sun, moon, star, heart, gamepad, music, house, camera, plane). If you ever forget the password, click **I forgot my password** on the lock screen, click the same 4 pictures in the same order and choose a new password. Your files stay where they are.

- The pictures are shuffled every time, so someone watching cannot learn their positions.
- After 5 wrong sequences recovery is blocked for 5 minutes (your password still works).
- You can change the pictures later with the 🖼 button in the vault.

### Shortcuts

| Where | What it does |
|---|---|
| Click a hidden hotspot | Opens its panel; click again → closes |
| Handle on the screen edge | Hover → the side strip opens |
| ⠿ at the start of the strip | Drag → move along the edge or to another edge |
| `Esc` in a panel | Closes the panel |
| Right-click the tray icon | Menu (language, music, vault, games, video sound, exit…) |
| Double-click the tray icon | Settings |

## 🗑️ Uninstall

Any of these:

- Windows **Settings → Apps → Installed apps → Live Desktop → Uninstall**
- Right-click the tray icon → **Uninstall…**
- **`Uninstall.exe`** in the program folder

The uninstaller closes Live Desktop and **removes everything**: program files, `%LOCALAPPDATA%\CanliMasaustu` (settings, notes, pins, YouTube Music sign-in, pocket, vault), temporary files, and the startup and Apps list entries. Finally it deletes itself.

So you do not lose anything:

- **Files in the hidden pocket** are moved to a *From the Hidden Pocket* folder on your desktop first (default).
- **Notes and to-dos** can be saved to a text file on your desktop.
- If the **vault** contains files, a clear warning is shown and nothing happens until you confirm. Extract your files from the vault first.
- Files you put into the program folder yourself are left alone.

## 🔐 Privacy & security

- All data stays on your PC in `%LOCALAPPDATA%\CanliMasaustu`. Nothing is sent anywhere.
- **Vault:** files are encrypted with AES‑256 (CBC) and protected against tampering with HMAC‑SHA256. A random data key encrypts the files; it is stored wrapped by a key derived from your password (PBKDF2‑SHA256, 200,000 rounds) and, if set, by a key derived from your recovery pictures (PBKDF2‑SHA256, 300,000 rounds). Neither the password nor the pictures are stored.
- **About the recovery pictures:** there are 3,024 possible sequences. Inside the app every guess takes about 2 seconds and guesses are limited, but someone who copies your vault files could try all of them offline much faster. The pictures protect against casual access; your password is the real protection. If you do not want this trade-off, choose **Not now** when asked.
- **The hidden pocket is not encrypted.** It moves files into a hidden folder; use the vault for anything important.
- When a file goes into the vault, the original is deleted the normal way; special recovery tools might still find it on the disk.
- **Opening** a vault file decrypts a copy into a hidden temporary folder so a normal program can use it. Changes you make there are encrypted back into the vault within seconds, and the copy is deleted once no program is using it.

## 🎵 About music

- **YouTube Music** runs inside the panel with the site's own interface. You can sign in; with **YouTube Premium** there are no ads.
- **Spotify** tracks are copy-protected (DRM) and cannot play in an embedded browser, so the panel connects to the **Spotify app**: it shows the current track and controls play/pause and skipping.

## 🛠️ Build from source

1. Install **Visual Studio 2022** with the ".NET desktop development" workload.
2. Clone the repository and open `LiveDesktop.sln`.
3. Press **F5**. The WebView2 NuGet package is restored on the first build.

```powershell
git clone https://github.com/C-A-Y-L-A-K/CanliMasaustu.git
```

### Project structure

```
LiveDesktop/
├─ App.xaml(.cs)             Startup, tray menu, building the windows, single instance, error log
├─ VideoWallpaper.xaml(.cs)  Video wallpaper that plays behind the desktop icons
├─ Core/
│  ├─ DesktopClicks.cs       Invisible hotspots: a low-level mouse hook on its own thread
│  ├─ Shape.cs               Rectangle / ellipse / polygon areas, hit testing, overlap checks
│  ├─ Vault.cs               AES-256 vault, password + recovery-picture key wrapping
│  ├─ VaultOpenCopies.cs     Opened vault files: changes saved back, temporary copies cleaned up
│  ├─ Storage.cs             Settings (cached, atomic writes), pins, the pocket folder
│  ├─ Config.cs              The wizard's choices, start with Windows
│  ├─ Lang.cs                Turkish / English texts ({c:T ...} in XAML)
│  ├─ Games.cs               Finding Steam and Epic games
│  ├─ AudioSessions.cs       Per-app volume (Windows Core Audio)
│  ├─ Native.cs              Windows API: desktop layer, z-order, idle time, icons
│  └─ Themes.cs, Animations.cs, Notes.cs
└─ Widgets/                  Panels: pocket, vault, side strip, music, games, folders,
                             screensaver, setup wizard, area picker, tray menu
Setup/                       LiveDesktop-Setup.exe — installs or updates (the program files are embedded at build time)
Uninstaller/                 Uninstall.exe — removes the program and all of its data
```

### How it works

- The **video wallpaper** is placed in Windows' `WorkerW` layer, behind the desktop icons.
- **Hotspots are not windows.** Mouse clicks are watched with a low-level hook (`WH_MOUSE_LL`) running on its own thread. A panel opens only if the click is inside the drawn shape, went straight to the desktop and there is no icon under it (checked with UI Automation), so desktop icons and drag-and-drop keep working normally.
- **Desktop widgets** are windows *owned* by the desktop, so they stay below other apps but remain visible with Win+D. If Explorer restarts, everything is rebuilt automatically.
- Settings and notes are written atomically (temp file + replace), so a crash or power cut never leaves a half-written file.

## 📄 License

Released under the [MIT License](LICENSE).

See [CHANGELOG.md](CHANGELOG.md) for the version history.
