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

You can install it with the MSI for your PC's architecture, or run the exe from `publish.ps1` directly; see *Building*.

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

You need the .NET 10 SDK (or later). For development, `dotnet build KeyComboOverlay.sln` builds the app and the tests.

### Release builds and installers

`publish.ps1`, in the repository root, builds a single-file `KeyComboOverlay.exe` for each Windows architecture. With `-Msi` it also builds an MSI installer for each one:

```powershell
.\publish.ps1 -Msi -Test
```

| Output | What it is |
|---|---|
| `artifacts\publish\win-x64\KeyComboOverlay.exe` | Most PCs (64-bit Intel/AMD) |
| `artifacts\publish\win-arm64\KeyComboOverlay.exe` | ARM PCs (Snapdragon / Copilot+ PCs) |
| `artifacts\publish\win-x86\KeyComboOverlay.exe` | 32-bit Windows 10 only |
| `artifacts\msi\KeyComboOverlay-<version>-<arch>.msi` | An installer for each of the above |

* **Self-contained by default.** The exes include .NET, so they run on any Windows 10/11 PC of that architecture with nothing else installed. Each is about 45 MB, and each MSI about 40 MB. Add `-FrameworkDependent` for small (~0.2 MB) exes that need the .NET 10 Desktop Runtime installed. The MSIs don't check for that runtime.
* `-Architectures x64,arm64` builds only the ones you list. `-Test` runs the unit tests first.
* **Which one do people need?** The x64 build works on all 64-bit Windows, and through emulation on ARM PCs as well. A 64-bit keyboard hook also sees keys typed into 32-bit apps. The ARM64 build is the native, faster option on ARM PCs. The x86 build is only for 32-bit Windows 10.

### The MSI installers

The installers are built with the [WiX Toolset](https://wixtoolset.org) v5, which `dotnet` downloads from NuGet automatically. There is nothing extra to install. The installer is defined in `installer\Package.wxs`.

* Installs for all users into `Program Files\Key Combo Overlay` (`Program Files (x86)` for the x86 package) and adds a Start menu shortcut. Installing needs admin rights.
* It's removed from **Settings > Apps** like any other app.
* **Upgrades:** raise `<Version>` in `KeyComboOverlay\KeyComboOverlay.csproj` and rebuild. Installing the new MSI replaces the old version, whichever architecture that was. Installing an older version over a newer one is refused. Never change the `UpgradeCode` in `Package.wxs`, or Windows will treat the next version as a separate product.
* **Silent install** (for deployment tools such as Intune or Group Policy):

  ```powershell
  msiexec /i KeyComboOverlay-1.0.0-x64.msi /qn
  ```
* Uninstalling doesn't remove the per-user "Start with Windows" entry or the settings file in `%APPDATA%\KeyComboOverlay`. Turn off "Start with Windows" from the tray menu before uninstalling.
* The MSIs and exes aren't code-signed, so Windows SmartScreen will warn "Windows protected your PC" when someone first runs them. Signing them needs a code-signing certificate.

## Testing

Run these from the repository root.

```powershell
dotnet test tests/KeyComboOverlay.Tests        # unit tests: fast, no windows, safe anywhere
dotnet test tests/KeyComboOverlay.SmokeTests   # smoke tests: run the real exe (about 10 s)
dotnet test KeyComboOverlay.sln                # both
```

* **Unit tests** (`tests/KeyComboOverlay.Tests`) cover the logic without a keyboard hook or a window:
  * which key presses are shown and how they are named
  * the display queue and repeat counter
  * settings parsing, validation and JSON
  * overlay placement and drawing
* **Smoke tests** (`tests/KeyComboOverlay.SmokeTests`) start `KeyComboOverlay.exe` and send it real key presses. They check that:
  * the overlay appears, queues, counts repeats and hides on time
  * it lands at the configured corner
  * it is click-through and never takes focus
  * keys still reach Windows
  * opaque and 50% opacity look right on screen

  To smoke-test a published build, set `KEYCOMBO_EXE` to that exe. For example, to test the x86 build from a 32-bit test process:

  ```powershell
  $env:KEYCOMBO_EXE = "artifacts\publish\win-x86\KeyComboOverlay.exe"
  dotnet test tests/KeyComboOverlay.SmokeTests --arch x86
  ```

  The smoke tests send only harmless keys: modifier chords such as Ctrl + Alt, and F24, which no Windows shortcut uses. They use their own settings file, so your settings aren't touched, and they can run while your normal copy is running. They need an unlocked desktop. **Don't type while they run.** On CI (`CI=true`) they skip unless `KEYCOMBO_SMOKE=1` is set.

## Troubleshooting

Set the environment variable `KEYCOMBO_DEBUG=1` before starting the app. Key events, detected combinations and overlay updates are then logged to `%TEMP%\KeyComboOverlay.log`.

Other environment variables, used mainly by the smoke tests:
* `KEYCOMBO_LOG`: a different log file path.
* `KEYCOMBO_SETTINGS`: a different settings file. A copy started this way runs as its own instance, alongside the normal one.

## Source map

| Folder or file | Purpose |
|---|---|
| `KeyComboOverlay/` | The app (files below) |
| `tests/KeyComboOverlay.Tests/` | Unit tests |
| `tests/KeyComboOverlay.SmokeTests/` | Smoke tests that drive the real exe |
| `installer/` | WiX project for the MSI installers |
| `publish.ps1` | Builds every architecture, and optionally the MSIs, into `artifacts/` |

App files in `KeyComboOverlay/`:

| File | Purpose |
|---|---|
| `KeyboardHookThread.cs` | Global low-level keyboard hook on a dedicated thread (observe only) |
| `ComboDetector.cs` | Rules for what to show, modifier tracking and stuck-key recovery |
| `OverlayWindow.cs` | Click-through layered window, fade timing and position |
| `DisplayQueue.cs` | Queue of combinations waiting to be shown, and the repeat counter |
| `ComboRenderer.cs` | Draws key caps or text to a per-pixel-alpha bitmap |
| `AppSettings.cs` | Settings model, JSON load and save, settings-window metadata |
| `SettingsForm.cs` | Settings editor with live preview |
| `TrayContext.cs` | Tray icon, menu, Start with Windows |

