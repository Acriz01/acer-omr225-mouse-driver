# OMR225 protocol evidence and implementation boundary

This document records static evidence from the supplied Windows executable. No
packet described here has been sent to the mouse during this investigation.
Static correspondence is not a substitute for a successful hardware readback.

## Reference binary

- Original file: `acer_OMR225 PRO/GamingMS.exe`
- Size: 9,062,400 bytes
- SHA-256: `f0ee58e8c1cb27b12e00409c2eeb98b87afc991039ca138b7c94dd26fff2928c`
- x86 image base: `0x400000`
- All offsets below are **file offsets**, not process addresses.
- In this image's `.text` section, VA = file offset + `0x400c00`.

The original binary is not included in this project. Report formats are
documented independently; do not redistribute manufacturer assets by default.

## Identity and endpoint selection

At `0x324da..0x325e0` the original executable enumerates HID collections and
explicitly compares VID `04f3` with PID `026e`, `026f`, and `026d`. The initial
release must only enable this project's tested wired identity, `04f3:026e`.
Logitech `046d` devices, including the co-connected G502, are not candidates.

Two different selection conditions occur in that code:

1. `HIDP_CAPS.InputReportByteLength == 32` identifies an input-notification path.
2. `HIDP_CAPS.UsagePage == 0x000a` identifies a settings-related path.

**Do not confuse InputReportByteLength with FeatureReportByteLength.** The
settings code calls `HidD_SetFeature` / `HidD_GetFeature` with 32-byte buffers,
but the enumeration comparison at `0x324f9` is the input length field.

The connected device exposes MI_00 as a mouse and MI_01 collections for keyboard,
consumer, system and two page-000a usages. Before an actual setting write, confirm
the exact collection's feature capabilities and reject ambiguity. Being the
first HID mouse, sharing the string "Gaming Mouse", or occupying the same USB hub
does not establish identity.

## GetFeature 05: online status, not complete settings

At `0x38d60..0x38dff`, the original code fills a buffer with `ff`, places `05` in
byte 0, and calls `HidD_GetFeature(handle, buffer, 32)`.

The parser at `0x38e10` requires:

| Byte | Expected / meaning |
|---|---|
| 0 | `05` |
| 1..4 | `31 30 31 30` (ASCII `1010`) |
| 5 | zero = offline; nonzero = online |

This does **not** return all DPI values, button assignments or a profile. Do not
populate a complete "current device settings" screen from defaults and label it
as a successful device read.

## Input report 04: runtime notification

The ReadFile path beginning at `0x32ded` checks report ID `04`; the following
parser uses these fields (equivalent receiver paths exist elsewhere):

| Byte | Observed use |
|---|---|
| 0 | `04` |
| 2 | zero-based active DPI slot |
| 3 | polling interval code: `08`=125, `04`=250, `02`=500, `01`=1000 Hz |
| 4 | battery percentage |
| 5 | charging state: `01` charging, `02` full (original UI forces 100%), otherwise normal |
| 6 | lighting mode code |
| 7 | application-launch action index (not implemented here) |
| 8 | runtime capability/rate category used by the original UI (not decoded here) |
| 9 | sensor code used to choose the original application's encoder table |

The original maps sensor byte `20` to model number `3220`, `11` to `3311`, `25`
to `3325`, and several other values to other sensors (`0x33120..0x3334f`). These
are software-selection identifiers, not independently verified PCB markings.

The current codec rejects malformed report sizes and unreasonable slot/battery
values. Unrecognized polling codes remain unknown rather than being guessed.

## Feature report 06: settings envelope

Observed repeatedly in the original executable at `0x35220..0x352f9`,
`0x36c21..0x376bd`, and other setter functions:

| Byte | Meaning |
|---|---|
| 0 | Report ID `06` |
| 1 | command |
| 2 | sequence counter, incremented for each constructed request |
| 3 | command-dependent page/flags |
| 4 | additive checksum |
| 5..31 | payload / zero padding |

The checksum is the low 8 bits of the sum of all 32 bytes with byte 4 cleared.
The original implementation sums alternating even and odd bytes and then adds
the sums. It is **not** the two's-complement value that makes the whole frame
sum zero (`0x3526b..0x35288`, repeated at other setters).

Example polling-rate frame for 1000 Hz and sequence zero:

```text
06 04 00 01 0c 01 00 00 00 00 00 00 00 00 00 00
00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00
```

### Polling rate

Command `04`, page byte `01`, payload byte 5 containing the interval code.
Setter evidence: `0x3726f..0x3733a`. Encoder evidence: `0x3674a..0x367a6`.
The codec deliberately only exposes 125/250/500/1000 Hz.

### DPI pages: framing recovered, physical conversion remains conditional

The 34-byte intermediate DPI block at object offset `0xd86e0` is built from:

- active slot byte;
- enabled-mask byte;
- eight little-endian X encoder words;
- eight little-endian Y encoder words.

The wire format sends **two** command-02 frames:

| Field | X page | Y page |
|---|---|---|
| byte 3 | `02` | `12` |
| byte 5 | active slot | active slot |
| byte 6 | enabled mask | enabled mask |
| bytes 7..22 | eight X encoder words | eight Y encoder words |
| bytes 23..31 | zero | zero |

Evidence: X page `0x36c21..0x36d7f`; Y page `0x36e20..0x36f7f`;
intermediate layout `0x3688f..0x36981`.

The executable selects sensor-specific lookup tables at `0x7d80..0x96ff`. Many
sensors use identity words; at least one uses a different mapping and some add
one. Therefore the codec accepts **already encoded words**, not physical DPI.
Do not expose a generic `DPI / 100` converter based only on the filename or the
default PSF values. Confirm the live sensor code and applicable table first.

### Other command evidence, not yet a public writer

- command `01`, page `01`: button/action mapping path (`0x3656b..0x36610`).
  Individual action encodings need separate validation.
- command `03`, page `01`: 24-byte DPI-indicator-color payload derived from
  eight per-slot colors (`0x369cd..0x36ad8`, `0x37022..0x371c8`).
  This is **not necessarily the main decorative lighting effect**.
- command `05`: value converted from profile field at `0x9b56bc`; semantic
  verification needed (setter `0x3738e`).
- command `09`: value from profile field at `0x9b56c4`; semantic verification
  needed (setter `0x374ae`).
- command `06`: 25-byte lighting-related configuration (`0x375d3`).
- command `07`: two bytes derived from profile string values (`0x37840`).
- command `0f`, payload `ff`: meaning not established (`0x38b90`). **Do not use
  this as a read-only query**; it may perform a reset/restore-style operation.
- commands `10`/`11`: macro transfer and initialization. See the slot-zero upload below.

## Acknowledgements and honest UI state

After setting report 06, the original code sleeps approximately 60 ms (some
macro paths use 120 ms), clears a 32-byte buffer, sets byte 0 to `06`, and calls
`HidD_GetFeature` on that buffer. It checks **only whether response byte 1 is
nonzero**. A zero result causes up to four attempts in several routines.

The inspected paths do not validate an echoed command, sequence, checksum or
the desired setting value. This is evidence for an original retry heuristic,
not a documented positive-acknowledgement schema or complete settings readback.

Consequently:

- distinguish OS transmission success from device response and value readback;
- never label an unverified file edit as "applied to mouse";
- a polling write can be verified against a later input-04 polling code;
- DPI/button write verification requires additional device-state evidence;
- an original-style nonzero marker alone is not sufficient for this project's
  stronger claim of a successfully verified setting.

## Explicitly excluded traffic

Report `bf`, 136-byte feature transfers at `0x514xx..0x538xx` belong to
firmware/IAP-related code. Report `bc`, eight-byte transfers at `0x24436` are
also outside ordinary settings work. Neither is exposed by this codec. No
firmware flashing, receiver pairing or unverified generic command sender is
provided.

The public libratbag BK3633 PR describes a different mouse/firmware protocol.
Its report numbers must not replace this executable's directly observed ones.

## Independent OMR225 Pro implementation

The OEM constructor at `0x4404e..0x4466e` initializes all nine assignments.
The physical DPI+ and DPI− controls use `40 02 00` and `40 03 00`.
The horizontal wheel directions use `60 06 00` and `60 07 00`.
The original sender at `0x36360..0x36503` swaps the Forward and Back
records before sending the complete command-01 map. The Windows editor
starts a draft from these defaults and requires a complete supported map
with the physical left click intact. An acknowledgement is not a readback
of each mapping.

The [macOS protocol notes](https://github.com/totoanew/acer-omr225-pro-macos/blob/main/docs/PROTOCOL.md)
report testing against the same wired VID/PID, `04f3:026e`. They corroborate
the Feature-06 checksum and report all eight lighting modes working on the
author's unit. This is live evidence for that unit, while our embedded image
has fewer animation branches. Validate the live behavior on this unit before
changing the compatibility labels. The macOS notes describe a common
32-byte report. Our Windows lighting path reproduces the OEM caller's
33-byte buffer. Compare the platform API conventions before changing it.

For button work, their notes describe nine three-byte records and a
Forward/Back order swap between PSF and the wire. Their six-control layout
needs reconciliation with the nine controls shown in our OEM UI before a
full map is written. Macro initialization replaces the onboard macro area.

### Windows preview macro upload

`OnboardMacroProtocol` uses OEM event encoding recovered at `0x3547e..0x354ec`. Each event occupies three bytes. The high nibble of byte 0 is the event kind (`20` modifier down, `A0` modifier up, `30` key down, `B0` key up). The remaining 12 bits in bytes 0 and 1 hold the delay. Byte 2 is the modifier mask or keyboard usage. Each editable step releases all held keys before the configured delay.

Command `11`, page `01`, carries `FF` to initialize the macro area. Command `10` sends 25-byte data chunks with a page byte containing the zero-based index in the high nibble and the total chunk count in the low nibble. Its payload starts with the chunk length plus one and the slot number, followed by the event bytes. Fifteen chunks carry up to 125 events. The app uses slot 0 and sets the chosen button's action to `900000` using command `01` after the chunks.

The decoded firmware schedules a 4 KiB flash-sector erase at `0x7D000` for initialization and writes the completed slot to that area. The app requires USB and explicit confirmation, and stops the transfer after a missing ACK. ACKs do not establish playback or retention after a power cycle.
The pairing feature clears BT1/BT2 records; it provides no paired-host name
lookup or 2.4 GHz receiver compatibility evidence.
