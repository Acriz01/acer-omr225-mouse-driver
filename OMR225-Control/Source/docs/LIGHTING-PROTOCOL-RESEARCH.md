# Lighting alerts: protocol findings and implementation boundary

Investigation date: 2026-11-05. No hardware writes, firmware changes or original
application execution were performed for this investigation.

Requested behavior:

- adjustable low-battery threshold (for example below 15%): slow red flashing;
- a lower critical threshold (for example below 5%): faster red flashing;
- a short DPI-specific color indication on a DPI change;
- Windows application notifications (for example LINE): a short indication
  while the mouse is awake, with an application toggle.

The trigger/coordinator logic can be implemented and tested independently. The
hardware effect path is **not yet established as a safe, temporary arbitrary-RGB
operation**. Do not implement these effects by rapidly changing saved settings.

## Evidence conventions

The reference EXE hash and identity rules are in [PROTOCOL.md](PROTOCOL.md).
"EXE offset" below means a file offset in the original `GamingMS.exe`.
"Decoded offset" means the decoded BIN-366 mouse application after its 16-byte
header and the two CRC bytes following each 32 bytes of data are removed.

The embedded image and the actual mouse share `04f3:026e`, but differ in device
revision/name fields. Firmware observations therefore establish strong related
implementation evidence, not proof that every instruction matches the actual
running revision.

## General-lighting command: recovered original construction

The original popup creates rows 1, 2, 3, 4, 5, 6, 9 and 10 at EXE
offsets `0x6fa30..0x6fb8a`. The click handler at `0x6feb0` uses the table at
`0x2199bb` to select modes 01, 02, 03, 04, 05, 06, 07 and 00 respectively.
The corresponding labels are Colorful Streaming, Breathing, Steady, Neon,
Snake, Colorful Steady, Wave and Off. The language loader at `0x2b9a4`
indexes the names by numeric resource key.

The embedded image animates 01 and 02, renders the active DPI color in
03, and turns lighting off for 00. For 04 through 07 its renderer uses
the inactive PWM values at `0x4fca..0x4fce`. Those four commands are
included for original-menu compatibility and their output on the live
device remains unverified.

The PC application creates its general-lighting payload at EXE offsets
`0x36b50..0x36b9b` and sends it at `0x375d3..0x37667`.

| Wire byte | Value / source |
|---|---|
| 0 | Feature Report ID `06` |
| 1 | command `06` |
| 2 | incrementing sequence |
| 3 | `01` |
| 4 | sum of bytes 0..31 with byte 4 zero, modulo 256 |
| 5 | `00` in the inspected PC construction |
| 6 | lighting mode from `Lighting1ModeValue` first byte |
| 7 | `((Brightness[mode] + 1) << 4) | (Speed[mode] + 1)` |
| 8 | source byte at `Lighting1` structure offset `0x215` |
| 9..31 | zero in the inspected construction |
| 32 | extra zero padding in this particular setter |

The saved profile serializer identifies the per-mode speed array at structure
offset `0x0b` and brightness array at `0x15` (EXE `0x2f334..0x2f3d0`). This
matters: **brightness is the high nibble; speed is the low nibble** in the
construction above.

The serializer places the `Lighting1Direction` array at structure offset
`0x214` (EXE `0x2f514..0x2f56f`), making source byte `0x215` its second entry.
The on-device meaning/range of this particular byte is not independently
verified. It must not be casually renamed "awake", "motion disable" or similar.

### Important 33-byte exception

Unlike the other recovered normal-setting setters, this general-lighting path
pushes `0x21` (33) as `HidD_SetFeature`'s length at EXE `0x37660`. It still asks
for a 32-byte Feature-06 acknowledgement afterwards. The checksum loop covers
the first 32 bytes; byte 32 is zero padding from the original cleared buffer.

Do not silently feed this command through a codec that assumes every write is
32 bytes. Nor should the application issue it before its actual report length
and acceptance behavior are verified.

### Maximum feature length is not a per-report length

The decoded USB HID descriptor at `0x148f0..0x14920` puts Feature reports 05/06
(32 bytes), BC (8 bytes), and BD/BE/BF (136 bytes) in one collection. Therefore a
maximum `HIDP_CAPS.FeatureReportByteLength` of 136 does not mean report 06 is a
136-byte setting packet. Conversely filtering only on maximum length 32 can
exclude the correct collection. Resolve capabilities for the particular report
ID and preserve the device identity/collection checks.

The parent investigation has since observed the actual collection's maximum
feature length as 136 and a separate input collection as 32 through the native
application. Per-ID capability handling belongs in the Windows transport.

## Arbitrary temporary RGB is not established

The 25-byte general-lighting payload in the inspected PC path only populates
the four leading fields above. It does not transmit a fixed R/G/B triplet from
the template's `Lighting1FixedColor` data. That template data is serialized to
PSF, but this is not evidence that the normal setter uses it.

The embedded USB command dispatcher at decoded `0x12808..0x129d3` routes command
06 to approximately `0x1291c`: it changes lighting-mode/parameter RAM and calls
the effect-reset helper at `0x4b76`. This agrees with selecting a firmware
effect. No supported volatile "show this arbitrary RGB for N milliseconds"
command has been recovered.

Command 03 is a separate per-DPI indicator-color payload. It must not be used
as an arbitrary whole-mouse decorative RGB command.

## Persistence: ordinary changes appear to schedule flash storage

The same embedded settings dispatcher sets RAM byte `0x4009ee` to 1 at its
common completion path (`0x12952`), including the command-06 branch.

The state machine at decoded `0x68a8..0x691b` reads that same byte. Its observed
operations include:

| State | Observed operation |
|---|---|
| 1 | erase operation over 0x1000 bytes at flash address `0x7c000`; call at `0x68f6` to `0x83b4`; then state becomes 2 |
| 2 | write 0x65 (101) bytes from RAM `0x401210` to `0x7c000`; call at `0x6908` to `0x834e`; then state is cleared |

The helper at `0x83b4` calculates page-aligned erase spans and loops in 0x1000
increments. The helper at `0x834e` programs data through the flash routines.
These observations provide strong static evidence for an erase-and-save
workflow rather than an exclusively volatile lighting update.

Commands can potentially coalesce while the main loop services the flag, so
this does not prove exactly one erase for every packet. It **does** mean that
repeated normal-setting writes cannot be treated as wear-free animation frames.
The physical flash part/endurance and the exact current firmware behavior have
not been verified; no numerical lifetime claim is made here.

For red flashing, repeatedly switching a persisted effect on/off is therefore
not an acceptable implementation until a nonpersistent path is established.

## Restoring the previous lighting state

The existing GetFeature-05 status and input-04 runtime packet are not a complete
lighting snapshot. Runtime byte 6 supplies a mode code but not all parameters,
colors or save semantics. The inspected Feature-06 acknowledgement is also not
a complete settings readback.

Consequently a temporary override cannot promise to restore the user's exact
prior state merely by remembering imported defaults. Restoration needs a
verified device readback or a known state that the application itself applied
and continues to own, plus a suitable volatile override path.

## Existing DPI indication: useful lead, incomplete behavior proof

The normal program has eight stored DPI indicator colors and a command-03
payload for them (EXE `0x369cd..0x36ad8`, `0x37022..0x371c8`). Firmware routines
around decoded `0x4a50..0x4b75` contain timers and a current-DPI-index lookup that
loads three bytes from a per-slot color table (`0x4b10..0x4b40`).

This is a meaningful lead that some DPI-specific indication may already be
handled on the mouse. It does not yet establish exact pulse duration, which
physical LED it controls, interaction with the general effect, or support for a
new host-driven temporary color. Prefer validating the existing onboard
indication before adding a host animation loop.

## Battery alerts and awake detection

The recovered runtime input packet has battery percent at byte 4, charging
state at byte 5 and DPI slot at byte 2. Those fields can drive an independent
alert policy once real reports are received. Stale, absent or invalid battery
data must not become an invented zero-percent warning.

The embedded firmware contains a `low bat` diagnostic at decoded `0x10608`,
referenced by the path around `0x10480`. This confirms an internal low-battery
branch. It does **not** establish an adjustable percent threshold, a specific
red LED effect, or an exposed HID command to change the firmware's threshold.

GetFeature-05 exposes an online flag. It is not proven to distinguish every
sleep state, and asking a device for a report could itself affect power state.
A connected Windows device node or recently cached battery percentage is not
proof that a Bluetooth mouse is currently awake.

Until a non-waking awake check is established, a strict "only while awake"
lighting feature must skip uncertain cases rather than wake the mouse by
repeated requests. The current wired connection is a separate power/charging
scenario and does not validate wireless sleep behavior.

## Practical implementation split

**Can be built and tested now without device effects:** configurable threshold
validation, warning/critical severity selection, DPI-change detection from
runtime metadata, notification-event routing, per-feature toggles, duration and
priority coordination, cancellation on disconnect, and a visual preview.

**Keep hardware output unavailable until verified:** arbitrary red on/off,
timed DPI color overrides, LINE/Windows-notification RGB, exact state restore,
and strict non-waking sleep behavior.

Enabling real output requires a verified volatile RGB/effect path, documented
restore behavior, correct per-report lengths, and awake detection. The device
identity checks must continue to exclude the connected Logitech G502 for every
read and write.
