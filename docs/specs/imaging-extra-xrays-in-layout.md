# Extra X-rays in a layout go to the unmounted bar

Status (2026-12-03): approved by the owner, not built. Staff request and owner decision:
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
3. **The indicator** says *Every slot has an image. Further X-rays go to the unmounted bar; press End when done.* in the waiting colour
   (not the error colour it uses today), and the mini-map shows the unmounted bar as the target.
4. **Only skipped slots left:** the same. Further exposures go to the unmounted bar; **Take the skipped slots** still fills the skipped
   slots on purpose.
5. **Retake** works on an extra too: it is moved out as today's retakes are; tapping an empty slot still makes it the target.
6. **Audit and summary:** each extra makes the usual ImageCreate entry, naming "unmounted (Extra N)"; the session summary counts extras
   beside images and retakes.
7. **Unassigned captures** keep every other case (an image after End, from another enable, after a patient change, a failed save).

Single images (no mount) are unchanged: **Take another** already continues until End.

## Code and tests

- `CaptureSessionController`: no `Finish(MountFull)` while the session is enabled; `GetNoSlotLeftText` becomes the unmounted target; the
  receive path places the image in a new unmounted item instead of quarantining it; `AdvanceTarget` keeps the unmounted bar as target.
- `CaptureSessionText`: the new indicator text, `GetExtraLabel(n)`; `MountFullContinuous` and the full-mount quarantine reason go.
- `CaptureAuditText`, the summary: extras.
- Tests (fake TWAIN source, no hardware): per slot and continuous, with and without safe disable, the mount filled then three more
  exposures land as Extra 1 to 3 in the unmounted bar; only skipped slots left; a retake of an extra; End after extras; a failed save of an
  extra pauses as any failed save does. Gallery: the session window with the mount full and two extras, at 100% and 150%.
