# Extra X-rays in a layout go to the unmounted bar

Status (2026-12-03): built ([port note IMG-EXTRAS](../port-notes/IMG-EXTRAS.md)). Staff request and owner decision:
[owner-questions.md](../decisions/owner-questions.md), "Camera photos' category and extra X-rays in a layout (2026-12-03)".
It changes step 6 of section 7.3 and the full-mount cases of section 7.4 in [imaging-capture-design.md](imaging-capture-design.md).

## The problem

In the capture session, a layout (mount) takes one X-ray per slot. When every slot has an image:

- per slot (the default), the session finishes on its own (`CaptureSessionEndReason.MountFull`);
- continuous with safe disable, the sensor is disabled and the session ends;
- continuous without safe disable, the sensor stays enabled and every further image goes to **unassigned captures** on that computer
  (`MountFullContinuous`), for someone to file later.

An extra X-ray today needs **Retake** first, which moves a slot's image out of the way.

## The change

1. **The sensor stays ready after the last slot.** When every slot has an image, the session does not finish: per slot it enables again,
   continuous keeps running. It ends only on **End** (or Cancel, a patient change, or the window closing, as today).
2. **Each further image goes to the mount's unmounted bar**: a new unmounted item (`MountPlacement.CreateUnmountedItem`, ItemOrder -1) in
   the same mount, the document saved as any captured image (section 7.8), labelled **Extra 1**, **Extra 2**, ... in the order taken. It is
   for the same patient, provider and mount, never unassigned captures.
3. **The window** says *Every slot has an image. Further X-rays go to the unmounted bar; press End when done.* as a notice (since IMG-SLOTPIC,
   2026-12-18: *Every slot is taken. Keep exposing: each X-ray is added as an extra in the unmounted bar. Press End when done.*, and the
   slot map shows each extra in a strip under the slots: [capture-slot-pictures.md](capture-slot-pictures.md)); the indicator
   and the Target line name the next extra, *Extra 3 (unmounted bar)*, in the waiting colour (not the error colour it used), and no slot is
   highlighted as the target.
4. **Only skipped slots left:** the same. Further exposures go to the unmounted bar; tapping a skipped slot takes it (the next image goes
   there). The **Take the skipped slots** start is no longer offered: the sensor stays ready instead.
5. **Retake** stays a slot's: an extra is already in the unmounted bar, so take another instead.
6. **Audit and summary:** each extra makes the usual ImageCreate entries (target "Unmounted", the document described "Extra N"); the
   session summary and its audit entry count them: *6 images, 0 retakes, 2 extras in the unmounted bar, 0 quarantined*.
7. **Unassigned captures** keep every other case (an image after End, from another enable, after a patient change, a failed save). A
   session waiting for a deliberate start after recovered or redelivered images filled the last slot still finishes, as before: the sensor
   was not enabled then.

Single images (no mount) are unchanged: **Take another** already continues until End.

## Code and tests

- `CaptureSessionController`: no `Finish(MountFull)` while the session is enabled; `GetNoSlotLeftText` becomes the unmounted target; the
  receive path places the image in a new unmounted item instead of quarantining it; `AdvanceTarget` keeps the unmounted bar as target.
- `CaptureSessionText`: the new indicator text, `GetExtraLabel(n)`; `MountFullContinuous` and the full-mount quarantine reason go.
- `CaptureAuditText`, the summary: extras.
- Tests (fake TWAIN source, no hardware): per slot and continuous, with and without safe disable, the mount filled then extras land as
  Extra 1, Extra 2 in the unmounted bar; only skipped slots left, and a tapped skipped slot taken; End after extras; the scratch database
  with two extras. Gallery: the session window with the mount full and two extras, and with a skipped slot left, at 100% and 150%.
