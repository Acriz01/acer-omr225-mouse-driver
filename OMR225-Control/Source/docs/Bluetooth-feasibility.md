# Bluetooth memory slots and paired-computer identities

Investigation date: 2026-11-05. Scope: read-only static inspection. No pairing,
unpairing, flash access or mouse command was performed for this investigation.

## Decision for the Windows release

The embedded firmware contains real BT1/BT2/BT3 bonding logic. However, the
inspected Windows application and the settings/status packets recovered so far
do **not establish a supported command to read each slot's paired computer
identity or friendly name**.

Therefore the application must not present a guessed list of paired computers.
A list of devices paired with Windows is not the list of computers stored in
this mouse. A manual label would also not satisfy a request for automatic,
device-derived identities.

This is an unresolved capability, not proof that every firmware version makes
it impossible. The release should describe the limitation honestly and keep the
feature out of the functional settings UI until a real read path is verified.

## Evidence in the embedded mouse application

Reference binary and hash are documented in [PROTOCOL.md](PROTOCOL.md).
The following offsets refer to **decoded BIN resource 366**, after skipping the
16-byte resource header and removing the two CRC bytes following each 32 data
bytes. These are not the original executable's file offsets.

| Evidence | Decoded location | Interpretation |
|---|---|---|
| `BT1 bonded = %x` | `0x930`, referenced by Thumb ADR at `0x792` | Internal slot-1 bond status exists |
| `BT2 bonded = %x` | `0x944`, referenced at `0x7da` | Internal slot-2 bond status exists |
| `BT3 bonded = %x` | `0x958`, referenced at `0x81a` | Internal slot-3 bond status exists |
| NVDS read calls with tags `0x18`, `0x28`, `0x38` | calls at `0x750`, `0x798`, `0x6e2` respectively | Nonvolatile records participate in startup bond-state detection |
| Six-byte all-`ff` checks before a bonded log path | e.g. `0x756..0x792` | Address-like record content is used to decide whether a stored bond is present |
| `peeraddr1=%x,%x,%x,%x,%x,%x` | `0x1a3c`, referenced at `0x18e4` | Six-byte peer address diagnostics exist |
| `peeraddr2=%x,%x,%x,%x,%x,%x` | `0x1a5c`, referenced at `0x18fe` | Another peer-address diagnostic exists |
| `chg to BLE1`, `chg to BLE2`, `chg to BLE3` | `0x1b40`, `0x1b50`, `0x1b60` | Three Bluetooth modes have internal switch paths |
| `BT1/BT2/BT3 Write System Type ...` | `0x2860`, `0x28a8..0x2904` | Per-slot system-type values are also handled internally |
| `peer_addr_type = NO_PUBLIC_ADDR` / `PUBLIC_ADDR` | `0x3924`, `0x3cec` | Firmware distinguishes address kinds |

The `peeraddr1` and `peeraddr2` labels must **not** be assumed to mean BT slot 1
and BT slot 2. They occur in an advertising/address-management path; the exact
record association has not been fully decoded. "System type" likewise does
not establish a computer name; it may distinguish an OS/input-report variant.

The decoded image's `BT Mouse 5.2` string is the mouse's own USB/device identity
string. It is not a paired computer's name.

No host/computer-name storage string or name-reading routine was identified in
the inspected decoded ASCII/UTF-16 strings. A name could theoretically be
stored without a diagnostic string, so absence from the string list alone is
not proof of absence from all firmware data.

## Why current HID evidence is insufficient

The recovered normal paths are:

- Feature report `05`: fixed `1010` signature followed by an online flag.
- Input report `04`: active DPI slot, polling interval, battery/charging,
  lighting/runtime fields, and a sensor identifier.
- Feature report `06`: setting commands and a weak original reply-marker
  heuristic, documented separately.

None of these fields, as currently established, contains three bond records,
three host addresses, host names or a slot-to-host identity table. The original
Windows application's visible strings/imports also provide no confirmed
BT1/BT2/BT3 host-list UI or corresponding reader.

The firmware also carries IAP/raw-flash-related paths. Their presence does not
turn them into a stable, documented Bluetooth-slot query. The project does not
use firmware-update traffic or arbitrary memory reads as ordinary settings
operations.

## Addresses are not friendly names

Even if a future command exposes six-byte addresses, a Bluetooth address is not
equivalent to a computer's user-facing name. Bluetooth LE can use changing
resolvable private addresses and identity-resolution keys exchanged during
bonding. An implementation must first establish whether a returned value is a
current private address, a stable identity address, or something else.

This follows the Bluetooth SIG's description of privacy and address resolution:
[Core specification, architecture/privacy](https://www.bluetooth.com/wp-content/uploads/Files/Specification/HTML/Core-54/out/en/architecture%2C-mixing%2C-and-conventions/architecture.html).

The firmware's own public/non-public address diagnostics make this distinction
relevant to the investigation, but they do not establish exactly which privacy
mode this particular mouse uses with every paired computer.

## Remaining verification needed

1. Obtain the actual device's complete feature/input report descriptors and
   confirm whether this firmware exposes any additional ordinary query path.
2. Finish the feature-command dispatcher analysis and trace any bond-record
   read branch to an actual response payload, if one exists.
3. Match response fields to slot numbers through controlled, reversible
   verification with known computers. This has not been performed.
4. Only if real addresses/identities are available, determine whether actual
   names can be obtained. Do not infer a friendly name from a manufacturer OUI
   or an unrelated Windows Bluetooth device list.

If the firmware has no suitable read command, automatic display may require a
firmware change or a cooperating application on each computer. Neither option
is currently proven for OMR225 and neither should be represented as available.
