# The X-ray in its slot while capturing, and the extras in view (IMG-SLOTPIC)

Status (2026-12-18): approved (owner: "Build it"), built ([port note IMG-SLOTPIC](../port-notes/IMG-SLOTPIC.md)); its gallery G-IMG-SLOTPIC approved
(2026-12-18). Staff request (owner, 2026-12-17, quoted exactly): "In the Imaging module, when taking
xrays, the mount currently shows Yellow, then turns Green when xray is taken in that space. I want to see the xray taken in that space, at the
time of capture. Allow to take extra xrays. Even if the mount is full, can keep taking xrays"

It changes the capture session window's slot map ([imaging-capture-design.md](imaging-capture-design.md), section 7.3 step 3) and shows the
extras of [imaging-extra-xrays-in-layout.md](imaging-extra-xrays-in-layout.md) in it.

## Today

- The capture session's slot map (**Slots: tap an empty slot to take it next, or a taken slot to retake it**) draws each slot of the mount
  as a coloured box with its number and teeth: grey empty, yellow the next one, green taken, orange skipped. The X-ray itself shows only in
  **Last image** beside the map, and only the last one.
- **Extras already work** (IMG-EXTRAS, 2026-12-03, in 0.4): once every slot has an X-ray the sensor stays ready, and each further X-ray is
  saved in the mount's unmounted bar as **Extra 1**, **Extra 2**, ... until **End**. The window says so only in a line of text ("Every slot
  has an image. Further X-rays go to the unmounted bar; press End when done."); the map shows no extras, so it looks as if the series is over.

## The change

1. **Each taken slot shows its X-ray.** The moment an X-ray is saved, its slot in the map shows the picture, fitted in the slot with the
   slot's rotation (as Last image shows it), and the slot number and teeth in a small band at the slot's foot. A slot taken before the
   session (a session on a mount that already has X-rays) shows its X-ray too, read from the stored image when the session opens.
2. **The next slot** stays as today: empty, the yellow fill and the thick border, so the target is still obvious at a glance; skipped stays
   orange. A retaken slot shows the new X-ray (the old one goes to the unmounted bar, as today).
3. **The extras in view.** Once the first extra is taken, a strip opens along the foot of the map, **Extras**, with a tile for each extra in
   the order taken (Extra 1, Extra 2, ...), each showing its X-ray. While every slot is taken, the strip ends in a yellow tile **Extra n
   (next)**, the target of the next exposure, so the map always shows where the next X-ray goes. The slots get smaller to make room; with
   more extras than fit, the strip scrolls to the newest.
4. **The words** under the map say: *Every slot is taken. Keep exposing: each X-ray is added as an extra. Press End when done.* The Target
   line names the next extra, as today.
5. **Unchanged:** where X-rays are saved, Retake (a slot's), Skip, tapping a slot, the end summary and the audit entries; per slot and
   continuous capture; single X-rays without a mount.

## How

- `CaptureSessionController` keeps, for each slot and each extra of the session, a small picture (the preview already made for Last image,
  scaled down to at most 160 pixels; no new decoding), and the slots already filled when the session starts read theirs from the stored
  image once. `CaptureSessionViewModel.GetSlotTiles` gives each tile its picture and places the extras' strip; `FrmCaptureSession` draws
  it. Nothing is stored anywhere new.
- Tests (fake TWAIN source, no hardware): a slot shows its picture when its X-ray is saved; a retake replaces it; a mount with X-rays
  before the session; the extras' strip after the last slot, its next tile, and many extras. A gallery of the session at 100% and 150%:
  two of four slots taken, the mount full with two extras, before and after.
