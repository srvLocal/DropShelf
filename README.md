<p align="center">
  <img src="assets/banner.svg" alt="DropShelf — macOS Dropover-style floating drag-and-drop shelf for Windows 10/11" width="100%" />
</p>

<p align="center">
  <a href="https://github.com/srvLocal/DropShelf/releases/latest">
    <img src="https://img.shields.io/badge/Release-v1.0.0-2563EB?style=flat-square&logo=github" alt="Release v1.0.0" />
  </a>
  <a href="https://github.com/srvLocal/DropShelf/actions/workflows/build.yml">
    <img src="https://img.shields.io/badge/Build%20and%20Test-Actions-18181C?style=flat-square&logo=githubactions" alt="Build and Test" />
  </a>
  <img src="https://img.shields.io/badge/Platform-Windows%2010%20%2F%2011%20x64-18181C?style=flat-square&logo=windows11" alt="Windows 10 / 11 x64" />
  <img src="https://img.shields.io/badge/Size-~189%20KB-18181C?style=flat-square" alt="Size ~189 KB" />
  <img src="https://img.shields.io/badge/Tests-24%20passing-22C55E?style=flat-square" alt="24 Tests Passing" />
  <a href="LICENSE">
    <img src="https://img.shields.io/badge/License-MIT-A1A1AA?style=flat-square" alt="MIT License" />
  </a>
</p>

<p align="center">
  <strong>English</strong> · <a href="README.ru.md">Русский</a>
  &nbsp;&nbsp;|&nbsp;&nbsp;
  <a href="https://github.com/srvLocal/DropShelf/releases/latest"><strong>⬇ Download v1.0.0</strong></a>
</p>

---

**DropShelf** brings macOS's beloved *Dropover / Yoink*-style floating file shelf to **Windows 10 & 11** as a tiny, native, zero-dependency utility crafted with a Carbon/Porcelain Fluent interface. Built using Windows' built-in .NET Framework 4.8 compiler (`csc.exe`), it runs at 0% idle CPU and uses zero global hooks.

## Screenshots

<p align="center">
  <table>
    <tr>
      <td align="center" valign="top">
        <img src="assets/shelf-dark.png" alt="DropShelf Floating Shelf" width="250" /><br/>
        <sub><b>Floating Shelf</b> · Stack drag, thumbnails, ZIP &amp; clipboard</sub>
      </td>
      <td align="center" valign="top">
        <img src="assets/settings-dark.png" alt="DropShelf Settings" width="380" /><br/>
        <sub><b>Settings</b> · Compact 3-tab Fluent UI &amp; customizable triggers</sub>
      </td>
      <td align="center" valign="top">
        <img src="assets/tray-menu-dark.png" alt="DropShelf Tray Menu" width="200" /><br/>
        <sub><b>System Tray Menu</b> · Status header &amp; timed pause</sub>
      </td>
    </tr>
  </table>
</p>

## Features

- **Shake while dragging:** Wiggle the mouse while holding a file (`LMB` down) to summon a floating shelf right beside your cursor — automatically ignores window dragging/resizing (`GUI_INMOVESIZE`) so it never fights Aero Shake.
- **Screen edge trigger *(optional)*:** Hold a dragged file near the left, right, or both screen edges for a configurable delay (`120–700 ms`) to slide open a shelf.
- **Up to 4 simultaneous shelves:** Collect files, folders, screenshots, and text snippets across multiple File Explorer windows, browser tabs, or apps, and drop them anywhere at once.
- **Stack drag (`Drag all`):** Grab the whole batch in a single drag-out motion or drag individual items back out.
- **Clipboard & image/text snippets:** Paste directly into a shelf with `Ctrl+V` (files, images, or text saved as temporary `.png` / `.txt` clips), or copy everything back with **`Copy`** / `Ctrl+C`.
- **One-click ZIP archive:** Pack all items on a shelf (including nested folders) into a single `.zip` file ready to drag straight into Telegram, Slack, Discord, or email.
- **Native thumbnails & shell icons:** Crisp rounded previews for images (`PNG/JPG/BMP/GIF`) and real Windows shell icons for documents, archives, and folders.
- **Smart behavior & cleanup:** Pin/unpin shelves, auto-close after dragging out, auto-hide empty shelves, always-on-top floating mode, and automatic removal of app-created temporary snippets/ZIPs on exit.
- **Customizable global hotkeys (click-to-rebind):** Click any keycap in **General → Hotkeys** to rebind (right-click resets to default; conflicts swap automatically):
  - **`Ctrl + Alt + D`** opens or creates a shelf anywhere.
  - **`Ctrl + Alt + P`** toggles pause/resume.
  - **`Ctrl + Alt + S`** opens Settings (ideal when the tray icon is hidden).
- **Compact 3-tab Windows 11 UI:** **General** / **Shelf** / **Games** tabs with an in-app **Auto / Dark / Light** theme switcher (Carbon Dark / Porcelain Light), native rounded corners, instant **RU/EN** localization, status-header tray menu with **timed pause** (`15m / 30m / 1h`), and **Profile ▾** menu (export JSON, validated import, reset to defaults).
- **Graphical installer & portable mode:** Zero-admin `DropShelf-Setup.exe` with Start Menu shortcut and standard Windows uninstall support, optional **Show tray icon** toggle, and portable mode (`portable.txt` next to `DropShelf.exe`).

## Why DropShelf?

| Feature | DropShelf | Commercial Shelf Apps | Manual Dual-Pane Copy |
| :--- | :---: | :---: | :---: |
| Shake-while-dragging & edge dwell | **Both built-in** | Often paid | No |
| Text snippets, image clips & 1-click ZIP | **Built-in** | Partial / Paid | No |
| Zero global `WH_MOUSE_LL` hooks | **Yes** | Varies | Yes |
| Auto-pause in games & fullscreen | **Yes** | No | Yes |
| Completely free & open-source (MIT) | **Yes** | Paid / Subscription | Yes |
| Binary size | **~189 KB** | ~30–150 MB | — |

> [!NOTE]
> **Game & Anti-Cheat Safety:** DropShelf never installs `WH_MOUSE_LL` or `WH_KEYBOARD_LL` hooks. It relies strictly on passive Raw Input (`RIDEV_INPUTSINK`) and standard Windows OLE drag-and-drop, and auto-pauses in fullscreen/borderless apps and detected games (Steam multi-drive libraries, Epic, Riot, Battle.net, GOG, EA, Ubisoft, XboxGames, plus `WTSEnumerateProcesses` fallback). Manually removed games are saved to a whitelist so they are never re-added automatically.

## Installation

> [!TIP]
> **Windows SmartScreen:** Because DropShelf is an open-source, self-funded utility without a paid code-signing certificate, Windows SmartScreen may show a warning on first launch. Every release is compiled transparently by GitHub Actions — verify **`SHA256SUMS.txt`**, click **More info → Run anyway**, or build from source in seconds.

### Option 1 — Installer (Recommended)
1. Download **`DropShelf-Setup.exe`** from [Releases](https://github.com/srvLocal/DropShelf/releases/latest).
2. Double-click to install or update (no administrator rights required).
3. Optionally verify integrity against **`SHA256SUMS.txt`**.

### Option 2 — Portable
1. Download **`DropShelf.exe`** from [Releases](https://github.com/srvLocal/DropShelf/releases/latest).
2. Place an empty `portable.txt` file next to it to store `settings.json` and `dropshelf.log` alongside the executable.

### Option 3 — Build from Source
No .NET SDK, Rust, or Visual Studio required — uses Windows' built-in C# 5 compiler:

```powershell
# Build dist\DropShelf.exe and dist\DropShelf-Setup.exe
.\build.ps1

# Build and run all 24 unit tests
.\build.ps1 -Test
```

## Controls & Shortcuts

| Action | Result |
| :--- | :--- |
| Shake mouse while dragging a file | Opens a floating shelf beside the cursor |
| Hold dragged file at screen edge *(optional)* | Slides open a shelf at the left/right edge |
| Drag files / text / images onto shelf | Adds them with icons, thumbnails & size |
| `Ctrl + V` inside shelf | Pastes files, images, or text from clipboard |
| Drag **`Drag all`** bar or individual row | Drags items out to any app or folder |
| `Ctrl + C` or **`Copy`** button | Copies all shelf items to clipboard |
| **`ZIP`** button | Packs all shelf items into a single `.zip` archive |
| `Esc` *(when unpinned)* | Closes the focused shelf |
| `Ctrl + Alt + D` | Open / create a shelf |
| `Ctrl + Alt + P` | Quick Pause / Resume |
| `Ctrl + Alt + S` | Open Settings (even when tray icon is hidden) |
| Double-click / Right-click tray icon | Open Settings / Status menu with timed pause (`15m / 30m / 1h`) |

## Project Structure

```text
src/         Native C# 5 source (Raw Input, OLE drag-drop, ZIP storage, Fluent UI)
installer/   Graphical Setup & Uninstaller embedding DropShelf.exe
tests/       24 unit tests covering shake/edge detectors, storage, ZIP, hotkeys & settings
assets/      Repository banner and v1.0 UI screenshots
packaging/   Ready-to-submit winget manifests (SystemFix.DropShelf)
build.ps1    Zero-dependency build & test script using built-in .NET Framework 4.8 csc.exe
```

## License

[MIT License](LICENSE) — © 2027 **SystemFix**
