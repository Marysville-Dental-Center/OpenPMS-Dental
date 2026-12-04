# Port note: IMG-EXTRAS, extra X-rays in a layout go to the unmounted bar

Design: [imaging-extra-xrays-in-layout.md](../specs/imaging-extra-xrays-in-layout.md), approved by the owner on 2026-12-03 (decision
record: [owner-questions.md](../decisions/owner-questions.md), "Camera photos' category and extra X-rays in a layout"). Staff request:
"When taking xrays in a layout, allow extra xrays to be taken without clicking "retake". Just keep taking xrays and extra xrays to go into
the unmounted bar on the bottom."

## What changed

- A full mount no longer finishes the capture session (per slot) or stops the sensor (continuous with safe disable), and further images no
  longer go to unassigned captures (continuous without it). The session enables again, or keeps running, until **End**.
- Each further image is saved as any captured image into a new unmounted item of the mount (ItemOrder -1, `RadiographImport`'s existing
  "no slot" path) with Document.Description **Extra 1**, **Extra 2**, ... The same holds once every slot that was not skipped has an image;
  tapping a skipped slot (also the one left as the target) takes it.
- The window: a notice (*Every slot has an image. Further X-rays go to the unmounted bar; press End when done.*), the indicator and Target
  line naming the next extra, no slot highlighted as the target. Retake applies to slots only.
- The summary and its ImageCreate entry count extras: "..., 2 extras in the unmounted bar, ...".
- Unchanged: single images (Take another), unassigned captures for every other case, and the finish of a session waiting for a deliberate
  start after recovered or redelivered images filled the last slot.

## Code

`ImagingCapture/Session/CaptureSessionController.cs`: `IsExtraTargetNow`, `CountExtras`, the enable for an extra (IdxTarget -1), the save
into the unmounted bar, `ContinueAfterEnable` and `PostEnable` without the full-mount finish, `ChangeTarget` taking a skipped target slot;
`GetNoSlotLeftText` and the full-mount stops removed. `CaptureSessionText`: `MountFullExtras`, `OnlySkippedLeftExtras`, `GetExtraLabel`,
`GetExtraTargetText` (the old full-mount texts removed). `CaptureSessionTypes`, `CaptureAuditText`: `CountExtras` in the summary.

## Tests

ImagingCaptureTests: the controller tests of a full mount and of only skipped slots rewritten for extras (per slot and continuous, with and
without safe disable), a tapped skipped slot, the summary text; `CaptureSessionSaveDbTests.FourBw_ExtrasAfterTheLastSlot_...` on the
scratch database (two unmounted items, "Extra 1" and "Extra 2", the summary entry). Tests that ended at a full mount now press End
(`EndWhileEnabled`).

## Gallery (G-IMG-EXTRAS)

`XrayExtrasGallery` (`OPMS_XRAY_EXTRAS_GALLERY`): the session window with the four slots filled and two extras, and with slot 1 skipped,
waiting for the next extra, at 100% and 150%. There is no "before" picture of the same moment: before, the session had finished.
Audited: the skipped slot no longer shows the target's highlight while extras are taken (fixed); the notice fits at both scales. **Approved by the owner on 2026-12-03** (gallery G-IMG-EXTRAS in
[approved.tsv](../../tests/WindowChecksTests/UiApproved/approved.tsv)).
