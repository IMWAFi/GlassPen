<p align="center">
  <img src="assets/app-256.png" width="120" alt="GlassPen icon">
</p>

<h1 align="center">GlassPen</h1>

<p align="center">
  Draw on top of anything on your Windows screen (games, videos, slides, web pages)<br>
  from a frosted-glass toolbar that stays out of your way.
</p>

<p align="center">
  <a href="https://github.com/IMWAFi/GlassPen/releases/latest"><img src="https://img.shields.io/github/v/release/IMWAFi/GlassPen?label=release&color=0A84FF" alt="Latest release"></a>
  <a href="https://github.com/IMWAFi/GlassPen/releases"><img src="https://img.shields.io/github/downloads/IMWAFi/GlassPen/total?color=30D158" alt="Downloads"></a>
  <img src="https://img.shields.io/badge/Windows-10%20%7C%2011-0078D4?logo=windows" alt="Windows 10 | 11">
  <img src="https://img.shields.io/badge/.NET%20Framework-4.8-512BD4" alt=".NET Framework 4.8">
</p>

<p align="center">
  <b>English</b> · <a href="README.ar.md">العربية</a>
</p>

<p align="center">
  <a href="https://github.com/IMWAFi/GlassPen/releases/latest/download/GlassPen.exe"><b>⬇&nbsp; Download GlassPen.exe</b></a>
  &nbsp;·&nbsp; portable, about 400&nbsp;KB, no installer
</p>

---

## Features

- **Instant.** GlassPen waits in the system tray. Press <kbd>Alt</kbd>+<kbd>Q</kbd> and the pen is ready. Press it again, or <kbd>Esc</kbd>, to get back to your game: your drawings stay on screen and the mouse goes back to the app underneath.
- **Drawing tools.** Pen, highlighter, eraser, line, arrow, rectangle, ellipse and triangle, in 7 colors and 3 thicknesses.
- **Filled shapes.** Drop a solid rectangle or circle (a white card, for example) and draw on it in another color. Drag it by its handle and everything drawn on it moves along.
- **Sticky notes.** Click anywhere and type. Arabic and English text are both laid out correctly. Drag a note by its top bar.
- **Paste images.** <kbd>Ctrl</kbd>+<kbd>V</kbd> pastes a copied image (a Snipping Tool capture, an image file copied in File Explorer, any bitmap). You can move it, resize it from its corner and remove it with its ✕ button.
- **Snapshots.** <kbd>Ctrl</kbd>+<kbd>S</kbd> saves the screen with your drawings as a PNG in `Pictures\GlassPen` and copies it to the clipboard, ready to paste in Discord or anywhere else.
- **Invisible toolbar on streams.** The toolbar is hidden from screen capture. People watching your Discord stream see your drawings but not the toolbar.
- **Follows scrolling.** When you scroll a web page or a document, your drawings stay on the content they mark. You can turn this off from the toolbar.
- **Game-safe mode.** Over a fullscreen game or video, GlassPen only draws. It stops reading the screen, stops forwarding the mouse wheel and pauses scroll following.
- **Lightweight.** A single small executable. It needs no installer and no runtime beyond what Windows already has.

## Requirements

- **Windows 10 (version 2004 or later) or Windows 11**
- .NET Framework 4.8, which is already part of these Windows versions

## Download and install

1. Download **[GlassPen.exe](https://github.com/IMWAFi/GlassPen/releases/latest/download/GlassPen.exe)** from the [latest release](https://github.com/IMWAFi/GlassPen/releases/latest).
2. Put it in a folder of your own, for example `Documents\GlassPen`. GlassPen saves its `settings.ini` next to the executable, so don't put it in `Program Files`.
3. Double-click `GlassPen.exe`.
   The app isn't code-signed, so Windows SmartScreen may show *"Windows protected your PC"*. Click **More info**, then **Run anyway**.
4. A notification confirms that GlassPen is ready, and its icon appears in the system tray. Look under the **^** arrow if you don't see it.
5. *(Optional)* To launch it automatically, right-click the tray icon and select **Start with Windows**.

## Quick start

| Step | What to do |
|:---:|---|
| 1 | Press <kbd>Alt</kbd>+<kbd>Q</kbd>. The toolbar slides in at the top center of the screen under your mouse, and the screen becomes your canvas. |
| 2 | Draw. Choose tools and colors from the toolbar or with the keys below. |
| 3 | Press <kbd>Esc</kbd> or <kbd>Alt</kbd>+<kbd>Q</kbd> to go back to your app. The drawings stay visible and clicks pass through them. |
| 4 | Press <kbd>Alt</kbd>+<kbd>Q</kbd> again to keep drawing. The ✕ button on the toolbar closes the pen and erases everything. |

You can also left-click the tray icon to start drawing.

## Keyboard shortcuts

These shortcuts work while the pen is active.

| Key | Action |
|---|---|
| <kbd>Alt</kbd>+<kbd>Q</kbd> | Show the pen, or go back to your app with the drawings kept (works from anywhere) |
| <kbd>Esc</kbd> | Go back to your app with the drawings kept |
| <kbd>P</kbd> · <kbd>H</kbd> · <kbd>E</kbd> | Pen · Highlighter · Eraser |
| <kbd>L</kbd> · <kbd>A</kbd> · <kbd>R</kbd> · <kbd>O</kbd> · <kbd>T</kbd> | Line · Arrow · Rectangle · Ellipse · Triangle |
| <kbd>F</kbd> | Filled shapes on/off. Switches to a solid rectangle; press <kbd>O</kbd> for a solid circle |
| <kbd>N</kbd> | Sticky note: click anywhere and type |
| <kbd>1</kbd> – <kbd>7</kbd> | Colors: red, yellow, green, blue, purple, white, black |
| <kbd>Ctrl</kbd>+<kbd>Z</kbd> | Undo |
| <kbd>Ctrl</kbd>+<kbd>V</kbd> | Paste a copied image |
| <kbd>Ctrl</kbd>+<kbd>S</kbd> | Snapshot: saved to `Pictures\GlassPen` and copied to the clipboard |
| <kbd>Delete</kbd> | Clear everything (can be undone) |

The toolbar also has buttons for **line thickness**, **follow scrolling** (on/off), **back to app** and **close and clear**. Hover over any button to see what it does.

## Using GlassPen with games and Discord

- **Run the game in Borderless or Windowed mode.** In exclusive fullscreen, Windows doesn't let any overlay appear on top of the game, so you won't see GlassPen or any other overlay there.
- **Share your entire screen in Discord**, not just the game window. Your drawings are a separate window on top of the game, so friends see them only when the whole screen is shared.
- The toolbar never appears in the stream or in snapshots. Only your drawings do.
- Over a fullscreen window, GlassPen switches to **game-safe mode**. It doesn't read the screen and it doesn't send any input to the game.

## Settings

Right-click the tray icon and select **Change hotkey (settings.ini)** to open the settings file in Notepad. The file sits next to `GlassPen.exe`:

```ini
# GlassPen settings
# Hotkey examples : Alt+Q   Ctrl+Alt+G   Ctrl+Shift+D   Alt+Oem3 (the key left of 1)
Hotkey = Alt+Q
# Drawings follow the page when it is scrolled (true / false)
FollowScroll = true
```

| Setting | Description | Default |
|---|---|---|
| `Hotkey` | Global shortcut that opens the pen. It must contain at least one of `Ctrl`, `Alt`, `Shift` or `Win`, plus a key. | `Alt+Q` |
| `FollowScroll` | Keep drawings on the content when the page under them is scrolled. You can also switch it from the toolbar. | `true` |

After you change the hotkey, restart GlassPen: select **Exit** from the tray menu, then run it again. If another program already uses the hotkey, GlassPen tells you at startup.

## Troubleshooting

<details>
<summary><b>Nothing happens when I press Alt+Q</b></summary>

Another program is probably using the same shortcut. GlassPen shows a warning at startup when this happens. Choose another `Hotkey` in `settings.ini` and restart GlassPen.
</details>

<details>
<summary><b>My drawings don't show up over the game</b></summary>

The game is running in exclusive fullscreen. Switch it to **Borderless** or **Windowed fullscreen** in the game's video settings.
</details>

<details>
<summary><b>My friends on Discord can't see my drawings</b></summary>

Share your **entire screen** instead of the game window.
</details>

<details>
<summary><b>Windows says "Windows protected your PC"</b></summary>

This SmartScreen message appears for apps that aren't code-signed. Click **More info**, then **Run anyway**. You can also build GlassPen yourself from source (see below).
</details>

<details>
<summary><b>Where are my snapshots?</b></summary>

In `Pictures\GlassPen`, named by date and time, for example `GlassPen_2026-01-01_20-30-00.png`. The last one is also on the clipboard.
</details>

## Uninstall

1. Right-click the tray icon and clear **Start with Windows** if it's checked.
2. Select **Exit**.
3. Delete `GlassPen.exe` and `settings.ini`. Your snapshots stay in `Pictures\GlassPen`.

## Build from source

You don't need Visual Studio. The build script uses the Roslyn C# compiler and the .NET Framework 4.8 reference assemblies. On the first build it downloads them from nuget.org into `.tools\`.

```powershell
git clone https://github.com/IMWAFi/GlassPen.git
cd GlassPen
powershell -ExecutionPolicy Bypass -File build.ps1
```

The executable is written to `bin\GlassPen.exe`. Add `-Debug` for a debug build.

<details>
<summary><b>Regenerating the icons</b></summary>

The toolbar icons (`src\Icons.cs`) and the app icon (`assets\app.ico`) are generated from Microsoft's Fluent UI System Icons. This step needs Node.js and Python with Pillow:

```powershell
cd tools
npm install
npm run assets
py make-ico.py
```
</details>

### Project layout

| Path | Contents |
|---|---|
| `src/App.cs` | Entry point, tray icon, global hotkey, start with Windows |
| `src/OverlayWindow.cs` | Full-screen drawing surface: tools, shapes, undo, snapshots, keyboard |
| `src/ToolbarWindow.cs` | Frosted-glass toolbar |
| `src/StickyNote.cs` · `src/PastedImage.cs` | Sticky notes and pasted images |
| `src/BoardHandle.cs` | Drag handle that moves a filled shape with what's drawn on it |
| `src/ScrollFollower.cs` | Keeps drawings on the content when the page scrolls |
| `src/Settings.cs` | `settings.ini` reader and writer |
| `src/Native.cs` | Win32 interop |
| `build.ps1` | Build script |
| `tools/` | Icon generation scripts |

## Credits

The toolbar icons come from [Fluent UI System Icons](https://github.com/microsoft/fluentui-system-icons) by Microsoft, under the MIT License. See [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
