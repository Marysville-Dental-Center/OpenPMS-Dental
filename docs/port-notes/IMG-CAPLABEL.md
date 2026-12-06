# Port note: IMG-CAPLABEL (Capture settings without hex numbers)

Why: the owner (2026-12-05) found the capability rows of Capture settings still in hex (`ContinuousCap=0x8001`) and chose "Driver labels
them": the TWAIN source names its own custom capabilities through TWAIN's standard label messages, and the program shows the names. The
program still names no source and lists no numbers. Design: [specs/capture-capability-labels.md](../specs/capture-capability-labels.md);
decision: [owner-questions.md](../decisions/owner-questions.md), "Capture settings without hex numbers (2026-12-05)".

## What changes

1. **Reading the names** (`ImagingDeviceManager`):
   - `TwainSession.GetCapabilityText` sends `DG_CONTROL / DAT_CAPABILITY / MSG_GETLABEL` (`0x000A`) or `MSG_GETHELP` (`0x0009`) in state
     4 or later. It takes a `TW_ONEVALUE` of `TWTY_STR32` to `STR1024` (read to its NUL, never past the type's size) or a `TWTY_HANDLE`
     (at most 4,096 bytes, freed), decodes strict UTF-8 and frees the container. Anything else is refused with the reason.
   - `TwainCaptureSession.ReadCapabilityLabels`, at each open after the settings description: `CAP_SUPPORTEDCAPS`, the numbers from
     0x8000 (at most 64), the label and help of each. A source that does not answer (a TWAIN 1 source, or one before contract 1.6) gives
     no names and no log line; nothing is set.
   - `TwainCapabilityLabels` checks each text (label: 1 to 64 letters, digits, spaces and `-()/.,'+&:`; help: those plus `;!?`, up to 255
     characters, longer cut at a word) and saves `source-capabilities-<N>.json` beside capture.ini, written only when it changed. Reading
     it back checks every entry again and is capped at 64 KB.
   - The capture log lists the names read, and the reason for each refused label or help.
   - The 32-bit helper's wire carries the list (`TwainHelperCommands.VERSION` 4; the helper ships with the program).
2. **Condition codes and display items** (`SourceSettingsSchema`): the settings description's optional `conditionCodes` and
   `extImageInfo` lists (`number`, `label`; contract 1.6). An entry that fails the label check, is below 0x8000 or is listed twice is left
   out; the description itself is still taken.
3. **Capture settings** (`CaptureCapabilityNames`, `CaptureSettingsModel`, `FrmCaptureSettings`):
   - The names for the device come from the source first (the saved labels, then the description's lists), then capture.ini
     `[CapabilityNames]` (FB-1). A source's name wins for the same number.
   - The grid shows each named number by its name, in Value, Default, Last saved and the "edited, was" note. A number without a name
     shows as written, with "(unnamed)" once the source names others.
   - A capability or `DisplayItem` row with names is a list: **(not used)** or **(none: off)**, then the named ones. A number no source
     named stays in the list as written.
   - `RefusedDisableCodes` takes names or numbers separated by `|` (the design's ticks were built as the value box; see the design).
   - The help line gives the source's description of the chosen capability with its number in brackets, or the names that can be typed.
     Before any name is known it says to run Test capture once.
   - What is stored does not change: the hex number, so the gated hash, DEVSET sharing and every reader of capture.ini are as before.
4. **Test capture** names each capability after its number: "ContinuousCap=0x8001 (Continuous mode)", and the source's custom capability
   lines the same way.

## Tests

- `TwainCapabilityLabelsTests` (new, ImagingDeviceManagerTests), against the simulated source `FakeHelperSource`, which now answers
  `CAP_SUPPORTEDCAPS`, `MSG_GETLABEL` and `MSG_GETHELP` in a chosen container and item type:
  - labels and help read and saved;
  - every string type and a handle;
  - refused labels (control characters, too long, not UTF-8, other characters) with their log lines;
  - another item type, and not a `TW_ONEVALUE`;
  - a source without names (nothing saved, nothing logged);
  - more than 64 numbers;
  - the checks, and the file written only when it changed and checked when read.
- The helper wire round trip covers the new list by reflection (`TwainHelperWireTests`); `DisplayItemTests` checks the wire version 4.
- `CaptureCapabilityNamesTests` (new, ImagingCaptureTests): names in the grid, "(unnamed)", stored numbers (any case, a label with
  parentheses, code lists, per kind), the choices and the help.
- `SourceSettingsSchemaTests`: the two optional lists, bad entries left out.
- `CaptureSettingsModelTests`: names from the saved labels and from capture.ini, the source first, per device.
- `TestCaptureModelTests`: the name after the number.
- Runs: ImagingDeviceManagerTests 633 passed, 1 skipped; ImagingCaptureTests 1000 passed, 8 skipped; NoHqTests 143 passed.

## Gallery (G-IMG-CAPLABEL)

`CaptureSettingsGallery` has two new states, drawn with `OPMS_DEVSET_GALLERY` at 100% and 150%:

- `capture-settings-device-capability-hex-`: the before picture. A source that names nothing, as every source did before contract 1.6,
  with the hex values and the "Run Test capture once" help.
- `capture-settings-device-capability-names-`: the after picture. The same values named by the source, with the ContinuousCap row's list
  and the source's help.

The layout audit covers both states (every control inside the window, no overlap, no text cut). The lead's audit of the first after
pictures found the line under the value still saying "last saved: 0x8001"; it now names it. The owner approved the gallery on 2026-12-05
("Approve gallery"); rows `G-IMG-CAPLABEL` in `approved.tsv`.

## Not in this package

The source's part (contract 1.6: answering the label messages and the description's two lists) is built by the source's own project.
Until a 1.6 source is installed and Test capture has run once, every row looks as before.

Checked against the first contract 1.6 source (2026-12-05):
- It answers MSG_GETLABEL and MSG_GETHELP as a `TW_ONEVALUE` of `TWTY_STR255`, and any other capability with `TWCC_CAPBADOPERATION`.
  The program takes that failure as "no name", with no log line.
- Its MSG_QUERYSUPPORT answers gain the `TWQC_GETLABEL` and `TWQC_GETHELP` bits. The program tests bits only, so nothing else changes.
- Its labels, help and code names pass the checks unchanged (`TwainCapabilityLabelsTests.Contract16Texts_PassUnchanged`).
