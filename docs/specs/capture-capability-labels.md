# Capture settings without hex numbers: the driver names its capabilities

Status (2026-12-05): built in the program (package IMG-CAPLABEL, [port note](../port-notes/IMG-CAPLABEL.md)); the source's part,
twain-contract 1.6, is its own project's. Owner decision: [owner-questions.md](../decisions/owner-questions.md), "Capture
settings without hex numbers (2026-12-05)". It extends the owner's rule of 2026-11-26 ("as humanly readable as possible (no hex values.
Translate those to enums)", [imaging-capture-owner-questions.md](../decisions/imaging-capture-owner-questions.md)) to the rows of Capture
settings that still take numbers, and changes FB-1's capability names ([port note FB-1](../port-notes/FB-1.md)).

## The problem

Capture settings (Setup > Imaging > Devices, the device, **Capture settings**) has eight rows per device whose value is a number from the
TWAIN source's published contract, written in hex:

| Row | What it says | Example today |
|---|---|---|
| `SafeDisableCap` | which custom capability turns safe disable on | `0x8002` |
| `RedeliverCap` | which one asks for redelivery | `0x8003` |
| `NoActivateCap` | which one keeps the sensor software's window from taking the focus | `0x8004` |
| `ContinuousCap` | which one turns continuous mode on | `0x8001` |
| `SettingsCap` | which one carries the driver's settings | `0x8005` |
| `SettingsSchemaCap` | which one carries the description of those settings | `0x8006` |
| `RefusedDisableCodes` | which condition codes mean "disable refused" | `0x8006\|0x8007` |
| `DisplayItem` | which extended image information item is the display image | `0x8001` |

The `[Twain]` section of the older Mount / Acquire has `SafeDisableCap` and `RefusedDisableCodes` too.

The program cannot name these numbers itself: a number from 0x8000 up means what each source's contract says, and different sources use
the same number for different things, so the code names no source and lists no numbers (vendor neutrality,
[imaging-capture-design.md](imaging-capture-design.md)). FB-1 lets an administrator list names in each computer's capture.ini
(`[CapabilityNames] NAME=0x8001`); without that list, which nobody keeps, every row shows hex.

## The change

The source names its own capabilities, through TWAIN's standard label messages, and the program shows the names.

1. **The program asks the source.** Each time a session or Test capture opens a source (state 4), it reads `CAP_SUPPORTEDCAPS` and, for
   every listed number from 0x8000 to 0xFFFF (at most 64), asks `DG_CONTROL / DAT_CAPABILITY / MSG_GETLABEL` (`0x000A`) and
   `MSG_GETHELP` (`0x0009`), TWAIN 2.1 and later. A source that does not answer (any return code but success) gives no name; nothing else
   changes. Asking never sets anything, so it is safe with any source.
2. **What is accepted.** A `TW_ONEVALUE` holding `TWTY_STR32`, `STR64`, `STR128`, `STR255` or `STR1024`, or a `TWTY_HANDLE` to a UTF-8
   string (the source is TWAIN 2: `DF_DS2`), read up to its terminating NUL and never past its type's size (a handle: at most 4,096
   bytes). The source is untrusted input: a label is trimmed and kept only when it is 1 to 64 characters of letters, digits, spaces and
   `-()/.,'+&:` with no control characters; help, the same characters plus `;`, `!` and `?`, up to 255 characters, longer cut at a word.
   A refused label leaves that number unnamed and writes the reason to the capture log; the others are kept.
3. **Saved beside capture.ini.** The names go to `source-capabilities-<device>.json` beside capture.ini (like the driver's settings
   description, `source-settings-<device>.json`), written only when they changed: the source's ProductName and version, then one entry per
   number (`number`, `label`, `help`). Through the 32-bit helper they come back with the source information, as the settings description
   does (the helper's wire gains a list; the helper ships with the program, so both sides change in one release).
4. **Condition codes and image information items.** TWAIN has no label message for these. They are named by the driver's settings
   description (twain-contract 1.6 adds two optional lists to it, `conditionCodes` and `extImageInfo`, each of `number` and `label`, read
   with the same character rules). A source without them keeps these two rows as numbers.
5. **Capture settings shows names.**
   - **A capability row** (`*Cap`) becomes a list: **(not used)**, then each named capability of the source, by its label, with its help
     under the list ("Continuous mode: keeps the sensor ready between slots"). The number appears only in the help line's end, in
     brackets, for support.
   - **`DisplayItem`** becomes a list of the named image information items, **(none: off)** first, as the category picker beside it.
   - **`RefusedDisableCodes`** shows the codes by name ("Images pending | Closing") and takes them typed by name or number, separated by
     `|`; the help line lists the names. (Designed as a list of ticks; built in the screen's value box instead, which needs no new control
     in the window's layout, for a row that is set once.)
   - **The grid** shows the label for every named number (`Continuous mode`, `Images pending | Closing`); a number no source named shows as
     written with "(unnamed)".
   - **Before any name is known** (no Test capture yet, or a source without labels) the rows stay text boxes, and the help line says: "Run
     Test capture once: a sensor driver that names its capabilities then shows them here by name." FB-1's `[CapabilityNames]` stays as the fallback, below the
     driver's names (a driver's label wins for the same number).
6. **What is stored does not change.** capture.ini and the shared settings in the database keep the hex number (`ContinuousCap=0x8001`),
   so the gated settings hash, every reader of the file and the sharing of DEVSET are unchanged, and no setting moves. A list choice writes
   the number; a value typed as a name is stored as its number (as FB-1 does).
7. **Test capture and the capture log** name what they report: Test capture's settings list "ContinuousCap=0x8001 (Continuous mode)"
   (the number first, as before, so a search for it still finds the line), and the capture log lists the names read at open ("The source
   names its capabilities, for Capture settings: Continuous mode (0x8001), ...") and the reason for each refused one.

Nothing here changes what the program sends to a source or when. Labels are only read and shown.

## The driver's part (twain-contract 1.6)

Built by the sensor source's own project, by its rules; the program needs nothing else from it.

- Answer `MSG_GETLABEL` and `MSG_GETHELP` for each custom capability (`TW_ONEVALUE`, `TWTY_STR255`, UTF-8, plain words: for example
  "Continuous mode" and "Keeps the sensor ready between slots; each image is offered as it is taken"), and list `TWQC_GETLABEL` and
  `TWQC_GETHELP` in their `MSG_QUERYSUPPORT` answer.
- Add `conditionCodes` and `extImageInfo` to the settings description, with a label for each of its custom condition codes and image
  information items.
- A 1.5 source keeps working: the rows stay numbers until 1.6 is installed and Test capture runs once.

## Code and tests

- `ImagingDeviceManager`: `TwainSession.GetCapabilityText` (MSG_GETLABEL or MSG_GETHELP; the accepted containers and bounds of step 2);
  `TwainCaptureSession` reads them at open into `TwainCaptureSourceInfo.ListCapabilityLabels`; `TwainHelperWire` carries the list; a
  `TwainCapabilityLabels` class checks, saves and reads `source-capabilities-<device>.json` (written like `TwainSourceSettings.SaveSchema`).
- `ImagingCapture`: `CaptureCapabilityNames` merges the driver's labels (first) with `[CapabilityNames]` (second); `SourceSettingsSchema`
  reads `conditionCodes` and `extImageInfo`; `CaptureSettingsModel` loads the names for the device; `FrmCaptureSettings` shows the names
  and the lists; `TestCaptureModel` names the capabilities in its settings list.
- Tests (ImagingDeviceManagerTests with the simulated source `FakeHelperSource`, ImagingCaptureTests): each accepted container type, a refused label (too long,
  control characters, not UTF-8), a source that does not answer, at most 64 numbers, the file written only on change and read back, the
  wire round trip, the merge order, a name storing the number, the codes by name, the grid's text, and unchanged stored values and
  gated hash.
- A before/after gallery of Capture settings at 100% and 150% (UI rule), with and without names.
- Docs: the runbook's section 15 and the setup steps that name numbers, the how-to [share a sensor's settings](../how-to/share-sensor-settings.md),
  the capture design's settings section, and a port note.
