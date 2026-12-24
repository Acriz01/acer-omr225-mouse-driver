# OMR225 Control

[繁體中文](README.md) · English

OMR225 Control is an independent Windows configuration utility for the Acer OMR225 mouse. This preview covers selected settings over USB and can edit Acer `.psf` profiles offline. It uses WPF and .NET Framework 4.8 on Windows 10 or 11 x64.

## Interface language

The default language follows the Windows display language. Use the selector in the lower-left corner to override it, then reopen the app. The available languages are English, Traditional Chinese, Simplified Chinese, Korean, Ukrainian, Spanish, Russian, Japanese, and French. Regional variants such as `fr-FR` and `fr-CA` share one catalog. Other system languages fall back to English. The catalogs in `locales/` are embedded in the executable.

## Features and verification status

| Feature | Preview status |
| --- | --- |
| Wired device detection | Targets USB `04F3:026E` and checks report capabilities before sending settings. |
| Lighting | Offers the eight modes exposed by the original Windows menu. Select a swatch or enter a custom hex color for steady or breathing mode. Applying one color to every DPI slot replaces the stored indicator colors for all slots. |
| Polling rate | Offers 125, 250, 500, and 1,000 Hz. The device workflow checks runtime status before and after applying a change. Hardware writes still need verification. |
| Profile files | Import, edit, reload, rename, and save copies. Unknown fields, encodings, line endings, and macro records are preserved. |
| Button assignments | Edit nine controls and send the complete map over USB. Capture keyboard chords or choose media controls, Home, End, Snipping Tool, and local program shortcuts. The physical left click is protected. Hardware writes still need verification. |
| DPI | View and preserve slot data. Sensor conversion remains pending. |
| Macros | Record, reorder, and time editable steps. Save a draft in a profile or explicitly upload it to onboard slot 0 over USB. Playback and persistence still need hardware verification. |
| Wireless and advanced settings | Receiver pairing, firmware updates, automatic Bluetooth host identification, and notification-triggered lighting remain outside this preview. |

The embedded firmware examined during development contains paths for Colorful Streaming, Breathing, Steady, and Off. Neon, Snake, Colorful Steady, and Wave use the commands from the original Windows menu. Actual behavior can vary by firmware and still needs checking on the target mouse. See [lighting research](docs/LIGHTING-PROTOCOL-RESEARCH.md).

The interactive Windows app identified the wired OMR225 and received an online status reply. Successful persistent settings writes and behavior after a power cycle are still unverified. See [testing notes](docs/TESTING.md).

## Using the interface

- **Buttons** lets you select a numbered marker on the mouse or switch to **All 9 buttons** to review the draft. Select a row and edit the action on the right. The row updates immediately. Hover over it to see the full assignment.
- **Lighting** offers 18 swatches and six-digit hex input. For Steady and Breathing, the mouse illustration shows a static preview of your custom color. Applying a single color replaces every DPI indicator color. The preview survives page changes and resets when you load a profile or restart the app. Exporting a profile does not save the preview settings.
- **Macros** prompts you to capture the first step. Select a step to edit its delay or remove it. Move buttons are available only where the step can move. Click the capture button again to cancel recording.
- **Applying and exporting** are separate operations. Green buttons with a mouse icon send settings to the device. Applying a button map asks for confirmation because the entire nine-button map will be replaced. **Export profile** only saves a `.psf` copy.

## Technology stack

- **Language and runtime.** The app is written in C# 5 and targets .NET Framework 4.8 on Windows x64.
- **Windows UI.** WPF renders the main window layout defined in `src/Omr225.App/Shell.xaml`. C# builds the settings pages and handles interactions.
- **Mouse communication.** C# uses P/Invoke to call native Windows APIs. SetupAPI enumerates HID devices, and the Windows HID API queries their capabilities and reads and writes HID reports.
- **Build.** The PowerShell script `build.ps1` invokes the C# compiler included with .NET Framework. The build requires no NuGet packages.

## Build and run

Open PowerShell in the project directory on an x64 Windows computer with .NET Framework 4.8.

```powershell
.\build.ps1
.\build.ps1 -Test

# In a fresh STA PowerShell session, exercise the WPF controls offline
.\tests\InterfaceTests.ps1 -Locale en
```

The executable is built at `dist\OMR225-Control.exe`. Keep its accompanying `.exe.config` file alongside it. Connect the mouse with a USB data cable for device operations. Profile editing works offline.

```powershell
# Launch the app
.\dist\OMR225-Control.exe

# Open a profile at startup
.\dist\OMR225-Control.exe --profile 'C:\path\my-profile.psf'

# Save device metadata without sending settings
.\dist\OMR225-Control.exe --diagnose 'C:\path\diagnostics.txt'

# Render an offline interface preview
.\dist\OMR225-Control.exe --profile 'C:\path\my-profile.psf' --render-preview '.\preview.png' --page Buttons
```

## Work with profiles

1. Export a `.psf` from the original Acer software and keep the original file.
2. Open it in OMR225 Control and edit the supported settings.
3. Save a new copy. The exporter requires at least one left-click assignment.
4. Import the copy into the Acer app for its original profile fields. Open the copy in OMR225 Control to edit its app-specific macro draft.
5. The button, lighting, polling-rate, and macro controls apply their settings separately.

## Assign buttons and edit macros

The mouse cannot report its button map. After each apply, the app stores the nine assignments and the macro draft in `%LOCALAPPDATA%\OMR225-Control\last-applied.psf` and resumes from them at the next normal start. Delete that file to return to factory defaults. Older OEM profiles describe only six buttons. Factory defaults fill the missing ones, and importing leaves the file unchanged.

Select a control on the Buttons page, then choose a preset or use **Capture keystroke** to capture one key or chord. Presets include volume, mute, play/pause, previous, next, stop, Home, End, cut/copy/paste (`Ctrl+X/C/V`), and the Windows Snipping Tool shortcut (`Win+Shift+S`). Applying the button map sends all nine assignments. The physical left button must remain left click.

The macOS companion uses `⌘X/C/V` and `⌘⇧5` for its equivalent presets. The mouse stores concrete HID keystrokes, so it sends the same chord after moving between operating systems. Reapply the button map with the destination app to use that system's presets. Manually captured chords retain their recorded key codes.

To launch an application from a mouse button, select an existing local `.exe` and apply the button map. The mouse emits Ctrl+Alt+Shift+F2 through F9 depending on the control. The same chord on a keyboard can also launch the program while OMR225 Control is running. The program path lives in memory for the session. Select the program again after restarting the app or loading a profile.

On the Macros page, record one key or chord per step. Reorder or remove steps and set the delay after each step from 0 to 4,095 ms. A draft can contain up to 24 steps. Its onboard encoding can contain up to 125 press and release events. The page shows the current usage and rejects a step that would exceed the limit. Exporting a `.psf` saves the editable sequence in `Omr225ControlMacroV1` and preserves the original Acer macro blocks in the file.

To upload, connect by USB, choose any control except the physical left button, and confirm **Write and assign macro**. **This clears the onboard macro area**, writes the new macro to slot 0, and sends the current nine-button map. Controls already pointing to slot 0 will run the new macro. If a transfer stops after the erase, the previous onboard macros may already be gone. The firmware uses flash for the onboard macro area. Playback and retention after power cycling remain unverified on the target mouse.

## Project layout

| Path | Role |
| --- | --- |
| `src/Omr225.Core/` | Profile format and protocol models |
| `src/Omr225.Windows/` | Windows HID enumeration, identity checks, and device I/O |
| `src/Omr225.App/` | WPF interface and workflows |
| `locales/` | Interface translations |
| `tests/` | Offline regression tests |
| `build-icons.ps1` | Rebuild the Windows icon from `src/Omr225.App/AppMark.xaml`. Pass `-MacProject` with the path to the macOS source folder to also generate its ICNS file. |
| `docs/` | Architecture, protocol research, and testing notes |

See the [architecture](docs/ARCHITECTURE.md), [contribution guide](docs/CONTRIBUTING.md), and [protocol notes](docs/PROTOCOL.md). The project is independent of Acer, DELUX, and Logitech. Distribution excludes the vendor executable, firmware, skins, and user macros. The source code is available under the MIT License.
