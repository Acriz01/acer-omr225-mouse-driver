# OMR225 Control

English · [繁體中文](README.md)

A replacement settings app for the Acer OMR225 mouse. It configures buttons, lighting, polling rate, and onboard macros. This is a **0.1 preview**.

![Button assignment screen](OMR225-Control/preview.png)

> This is an independent project, not official software from Acer, DELUX, or Logitech.

## Features and status

| Feature | Windows | macOS (Apple Silicon) |
|---|---|---|
| Nine button assignments | Yes | Yes |
| Lighting effect, brightness, speed, and color | Yes | Yes |
| Polling rate: 125, 250, 500, or 1000 Hz | Yes | Yes |
| Record and write onboard macros | Yes | Not yet |
| Import and export `.psf` profiles | Yes | Not yet |
| Open a program from a mouse button | Yes, while the app is running | Not yet |
| Nine interface languages | Yes | Yes |

- Connect the mouse by USB cable. The app recognizes only `04F3:026E` and does not configure it over Bluetooth or a wireless receiver.
- Effects of hardware writes and retention after power loss are **not yet fully verified on a real mouse**.
- The macOS version has not been compiled or run on a Mac.
- Writing a macro first erases the macros already on the mouse.

## Download and run (Windows)

1. Download `OMR225-Control-v<version>-Windows.zip` from [Releases](https://github.com/Acriz01/acer-omr225-mouse-driver/releases) and extract the whole folder.
2. Connect the mouse by USB cable.
3. Run `OMR225-Control.exe`. Keep the `.exe.config` file beside it.

Requires 64-bit Windows 10 or 11 with .NET Framework 4.8.

> **Windows may show a blue "Windows protected your PC" screen.** The app has no paid code-signing certificate, so Windows cannot identify the publisher. Make sure the file came from this repository's Releases page, then choose **More info** → **Run anyway**. If you prefer, build it from source using the steps below.

## Layout

```text
OMR225-Control/          Windows version
  Source/                Source, tests, translations, and technical docs
  README.txt             Notes for the portable build
  preview.png            Interface preview
OMR225-Control-macOS/    macOS source and packaging script
```

This repository holds source code only. Build the executables yourself. Vendor software, firmware, and personal profiles are not included.

## Build for Windows

Requires 64-bit Windows 10 or 11 with .NET Framework 4.8. No separate developer tools are needed.

```powershell
cd OMR225-Control\Source
.\build.ps1 -Test
.\dist\OMR225-Control.exe
```

`-Test` also runs the offline tests, which never access the mouse. Keep the `.exe.config` file beside the executable.

## Build for macOS

Requires an Apple Silicon Mac, macOS 13 or later, and Swift 5.9 or later.

```bash
cd OMR225-Control-macOS
/bin/bash build-app.sh
open 'dist/OMR225 Control.app'
```

## Documentation

- [Windows guide](OMR225-Control/Source/README.en.md)
- [macOS guide](OMR225-Control-macOS/README.en.md)
- [Architecture](OMR225-Control/Source/docs/ARCHITECTURE.md) (Chinese)
- [Mouse protocol](OMR225-Control/Source/docs/PROTOCOL.md)
- [Testing and known limits](OMR225-Control/Source/docs/TESTING.md) (Chinese)
- [Contributing](OMR225-Control/Source/docs/CONTRIBUTING.md)

## License

[MIT License](LICENSE)
