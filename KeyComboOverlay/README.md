# Key Combo Overlay

A small Windows tray utility that shows keyboard shortcuts as an on-screen overlay. It's handy for screen recordings, demos and teaching.

## What it shows

| Pressed | Shown |
|---|---|
| Any key while **Ctrl** or **Alt** is held | `Ctrl + Shift + S`, `Alt + Tab`, `Ctrl + Esc` … |
| Any key while **Shift + Win** are held | `Shift + Win + S`, `Shift + Win + ←` … |
| Modifier-only chords that include Ctrl or Alt, or Shift + Win alone | `Ctrl + Alt`, `Ctrl + Shift`, `Shift + Win` (shown on release) |
| **Esc**, **Win** (tapped alone), **F1–F12** | `Esc`, `Win`, `F5`, `Shift + F5` |
| Anything else (plain typing, Shift + letter, …) | nothing |

Holding a key down (auto-repeat) is ignored. You can change the single-key list, and turn on `Win + key` combinations, in the settings.

## Behaviour

* **Never blocks input.** The global keyboard hook runs on its own thread. It only observes keys and always passes them on. The overlay is click-through and never takes focus.
* **Queue.** If a combination is already on screen, new ones wait their turn. Each one stays up for the configured time. When the queue is full, the oldest waiting entry is dropped.
* **Repeat collapse** (optional). Pressing the same combination several times in a row shows one entry with a counter, such as `Ctrl + Z ×3`, instead of a long queue.

## Running

Run `KeyComboOverlay.exe`. A keycap icon appears in the notification area.

* **Double-click the icon** or choose **Settings…** to open the settings editor. Changes preview live. **Save** keeps them and **Cancel** reverts.
* Other menu items: **Show test combination**, **Open settings file**, **Reload settings file**, **Pause**, **Start with Windows** and **Exit**.

It needs the .NET 9 Desktop Runtime. To build a version that doesn't, see *Building*.

## Settings

The settings are stored in `%APPDATA%\KeyComboOverlay\settings.json`. Comments and trailing commas are allowed in this file.

| Setting | Default | Meaning |
|---|---|---|
| `DisplayDurationMs` | 1500 | How long each combination stays fully visible |
| `FadeInMs` / `FadeOutMs` | 80 / 250 | Fade times (0 = none) |
| `MaxQueueLength` | 20 | How many combinations can wait |
| `CollapseRepeats` | true | `Ctrl + Z ×3` instead of three queue entries |
| `SingleKeys` | `Escape, Win, F1-F12` | Keys shown on their own (key names, ranges allowed) |
| `ShowWinCombos` | false | Also show `Win + E` and similar (Shift + Win + key is always shown) |
| `IgnoreInjectedKeys` | false | Ignore keys sent by software or macro tools |
| `Anchor` | `BottomCenter` | `TopLeft`, `TopCenter`, `TopRight`, `MiddleLeft`, `Center`, `MiddleRight`, `BottomLeft`, `BottomCenter`, `BottomRight` |
| `Monitor` | `Primary` | `Primary`, `Cursor`, `ActiveWindow`, or a number such as `2` |
| `Margin`, `OffsetX`, `OffsetY` | 60, 0, 0 | Position fine-tuning, in pixels at 100% scaling |
| `Style` | `Keycaps` | `Keycaps` (separate key caps) or `Text` (`Ctrl + C`) |
| `Opacity` | 0.9 | 0.1 to 1.0 for the whole overlay. **1.0 = opaque** |
| `FontFamily`, `FontSize`, `Bold` | Segoe UI, 20, true | Font |
| `TextColor`, `KeyColor`, `KeyBorderColor`, `SeparatorColor`, `PanelColor` | dark theme | `#AARRGGBB` or `#RRGGBB`. The alpha channel lets you make each element semi-transparent. A `PanelColor` with alpha `00` hides the background panel |
| `Separator` | `+` | Text between keys |
| `CornerRadius`, `KeyCornerRadius`, `PanelPadding`, `KeySpacing`, `KeyPaddingX`, `KeyPaddingY`, `BorderWidth`, `KeyDepth` | | Shape and spacing |

**Fully opaque:** set `Opacity` to `1.0` and give every color the alpha `FF`.
**Semi-transparent:** lower `Opacity`, for example to `0.6`, or lower the alpha of individual colors, for example `PanelColor: "#80000000"`.

In the settings window, the color picker only picks opaque colors. To make a color semi-transparent there, type `A, R, G, B` (for example `128, 0, 0, 0`).

## Limitations

* Windows doesn't let a normal app see keys typed into windows that run **as administrator**. To show shortcuts in those windows, run the overlay as administrator too.
* Keys typed on the secure desktop (UAC prompts, Ctrl+Alt+Del, the lock screen) are never visible to any app.
* On layouts with **AltGr**, Windows reports AltGr as Ctrl + Alt. Typing an AltGr character, such as `@` on a German keyboard, therefore shows as `Ctrl + Alt + Q`.

## Building

```powershell
dotnet build -c Release
# single-file exe (needs .NET 9 Desktop Runtime on the target machine):
dotnet publish -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -o publish
# or fully self-contained (larger file, no runtime needed):
dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true -o publish-standalone
```

## Troubleshooting

Set the environment variable `KEYCOMBO_DEBUG=1` before starting the app. Key events, detected combinations and overlay updates are then logged to `%TEMP%\KeyComboOverlay.log`.

## Source map

| File | Purpose |
|---|---|
| `KeyboardHookThread.cs` | Global low-level keyboard hook on a dedicated thread (observe only) |
| `ComboDetector.cs` | Rules for what to show, modifier tracking and stuck-key recovery |
| `OverlayWindow.cs` | Click-through layered window, display queue, fade and position |
| `ComboRenderer.cs` | Draws key caps or text to a per-pixel-alpha bitmap |
| `AppSettings.cs` | Settings model, JSON load and save, settings-window metadata |
| `SettingsForm.cs` | Settings editor with live preview |
| `TrayContext.cs` | Tray icon, menu, Start with Windows |
