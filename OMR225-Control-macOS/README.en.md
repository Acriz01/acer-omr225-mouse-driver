# OMR225 Control for macOS

[繁體中文](README.md) · English

A SwiftUI preview for Apple Silicon that communicates with the wired Acer OMR225 mouse through IOKit. The source and packaging script were prepared on Windows. The first compilation, launch, and hardware tests require an Apple Silicon Mac.

## Current scope

- macOS 13 or later, targeting `arm64`.
- USB identification of the wired OMR225 as `04F3:026E`.
- Nine-control button mapping, macOS shortcuts, lighting, and 125, 250, 500, or 1,000 Hz polling rate settings.
- Hardware application and retention after a power cycle await verification. Windows `.psf` import, onboard macro editing, and wireless configuration remain future work.

## Using the interface

The sidebar pairs each page name with an icon. The Buttons page lists all nine assignments. A lock marks the protected left click. Use the menus in the other rows to choose actions. The app saves the draft on this Mac and sends the full map to the mouse after confirmation.

Lighting disables brightness or speed when the effect does not use that control. For Steady and Breathing, applying one color to all DPI indicators overwrites the colors for every slot. The bottom bar shows communication progress and errors. The build script includes the multi-resolution `Omr225.icns` app icon in the bundle.

## Language and shortcuts

The interface follows the first preferred macOS language by default. The picker offers Traditional Chinese, Simplified Chinese, English, Korean, Ukrainian, Spanish, Russian, Japanese, and French. Other languages fall back to English.

The Cut, Copy, and Paste presets send `⌘X`, `⌘C`, and `⌘V`. Screenshot sends `⌘⇧5`. The Windows and macOS presets use their respective key codes. The mouse continues to emit its stored chord after a change of operating system. Reapply the map in the matching app to switch presets. [Apple keyboard shortcuts](https://support.apple.com/guide/mac-help/keyboard-shortcuts-mchlgtd_kbd01/mac) · [Apple screenshot guide](https://support.apple.com/en-euro/guide/mac-help/mh26782/mac)

## Build on Apple Silicon

1. Copy the entire `OMR225-Control-macOS` directory to your Mac.
2. Use a Swift 5.9 or later toolchain. If you need Xcode Command Line Tools, run `xcode-select --install` in a native Terminal session. [Apple installation instructions](https://developer.apple.com/documentation/xcode/installing-the-command-line-tools/)
3. Run the following commands from the project directory.

```bash
/bin/bash build-app.sh
open 'dist/OMR225 Control.app'
```

The script builds an `arm64` executable, packages the locale catalogs under `Contents/Resources/Locales`, and verifies the ad hoc signature. Rebuilding stages the new bundle before replacing the output and keeps the previous bundle in a `.omr225-previous.*` directory under `dist`.

Run `swift test` from the project directory for offline checks of macOS shortcuts, settings frame checksums, and system language resolution.

Once built, you can copy the entire `dist/OMR225 Control.app` to Applications or another compatible Apple Silicon Mac. The app bundle contains the executable and its locale catalogs. Ad hoc signing is for local development. Use Developer ID signing and Apple notarization for public distribution. [Apple distribution guidance](https://developer.apple.com/developer-id/)

## Project sources

The project uses an independently written SwiftUI interface and IOKit transport. The bundle excludes vendor executables, firmware, and source code from the reference project. [IOKit HID report API](https://developer.apple.com/documentation/iokit/1588656-iohiddevicesetreport) · [Public protocol notes for the same model](https://github.com/totoanew/acer-omr225-pro-macos/blob/main/docs/PROTOCOL.md)
