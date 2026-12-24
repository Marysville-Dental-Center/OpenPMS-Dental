# Blockouts moved on the schedule; images out of and into mounts (FB-2b)

> **Status (2026-12-03): built.** FB-2b-1, blockouts ([port note](../port-notes/FB-2b-1.md)); FB-2b-2, mounts ([port note](../port-notes/FB-2b-2.md)). The owner answered
> section 10 on 2026-12-02; the build follows in two packages (section 9). No schema change, no new permission, no new preference.
> **Round 2 (owner, 2026-12-02):** approved mocks 1, 3, 4, 5 and 6; **no "Move blockout?" question**: "no i don't need another thing to
> click. just drag and drop is fine". A drop moves the blockout at once (3.1).

Two staff requests, quoted exactly:

1. "On the schedule, allow drag and drop of the Block outs (like that you can do with the appointment blocks). Allow to edit Blockout by
   double clicking it."
2. "In the Imaging module, allow to unmount images/xrays and save that image/xray as a single image, without the mount. Also, allow multiple
   images/xrays to be selected and then grouped into a mount."

The owner, 2026-12-02 ([owner-questions.md](../decisions/owner-questions.md), "Staff requests may replace Open Dental's behaviour"): "Obey
what staff wants. change my earlier rule. You can replace OD", and "Design now, build after". CLAUDE.md's UI rule now reads that Open
Dental's own menus, modules and windows stay as they are unless staff ask for a change, and that such a change needs a design and approval:
this document is that design for package FB-2b. The other requests of FB-2 have their own designs.

## Mocks

Pictures for staff to review before anything is built (owner, 2026-12-02: "Don't start implementing. commit and push the design with
mocks. I'll have staff review first."). Each shows the program at 100%, today's window first where there is one, then the change with
numbered callouts explained under the picture. Fictional data only. How they were made: [fb2-mocks/README.md](fb2-mocks/README.md).

**Mock 1. A blockout dragged on the schedule.** Approved by the owner (2026-12-02). A half-transparent copy follows the pointer, snapped to the increment, with the new time shown; the original stays outlined until the drop.

Today:

![A blockout dragged on the schedule, today](fb2-mocks/fb2b-blockout-drag-before.png)

Mock: not built:

![A blockout dragged on the schedule, mock: not built](fb2-mocks/fb2b-blockout-drag-after.png)

**Mock 2. "Move blockout?" on the drop.** Dropped by the owner (2026-12-02): no question; the drop moves the blockout. Refusals still
give their reason and write nothing. The picture is kept for the record.

!["Move blockout?" on the drop, mock: not built](fb2-mocks/fb2b-blockout-move-prompt-after.png)

**Mock 3. Double-click zones on a blockout.** Approved by the owner (2026-12-02). The top band edits (Edit Blockout); lower in an ordinary blockout a double-click still books; a blocking blockout edits anywhere.

Today:

![Double-click zones on a blockout, today](fb2-mocks/fb2b-blockout-double-click-before.png)

Mock: not built:

![Double-click zones on a blockout, mock: not built](fb2-mocks/fb2b-blockout-double-click-after.png)

**Mock 4. Images out of a mount.** Approved by the owner (2026-12-02). Save as Single Image on a mount slot's right-click, Split into Single Images on a mount; nothing is copied or deleted.

Today:

![Images out of a mount, today](fb2-mocks/fb2b-mount-single-image-before.png)

Mock: not built:

![Images out of a mount, mock: not built](fb2-mocks/fb2b-mount-single-image-after.png)

**Mock 5. Several images selected, Group into Mount....** Approved by the owner (2026-12-02). Ctrl+click and Shift+click select several images in the image list; Group into Mount... on its right-click.

Today:

![Several images selected, Group into Mount..., today](fb2-mocks/fb2b-group-into-mount-before.png)

Mock: not built:

![Several images selected, Group into Mount..., mock: not built](fb2-mocks/fb2b-group-into-mount-after.png)

**Mock 6. The Group into Mount window.** Approved by the owner (2026-12-02). Layout (a simple grid or a mount layout), order, preview, category, description and date; an ordinary standalone window.

![The Group into Mount window, mock: not built](fb2-mocks/fb2b-group-into-mount-window-after.png)

## Contents

- [Mocks](#mocks)

1. [Where this sits: changes to Open Dental's windows on Open Dental's data](#1-where-this-sits-changes-to-open-dentals-windows-on-open-dentals-data)
2. [Blockouts today](#2-blockouts-today)
3. [Blockouts: the proposed behaviour](#3-blockouts-the-proposed-behaviour)
4. [Mounts today](#4-mounts-today)
5. [Mounts: the proposed behaviour](#5-mounts-the-proposed-behaviour)
6. [Where it lives](#6-where-it-lives)
7. [Windows, galleries and the layout grid](#7-windows-galleries-and-the-layout-grid)
8. [Code and tests](#8-code-and-tests)
9. [Risks and the package's steps](#9-risks-and-the-packages-steps)
10. [Questions for the owner](#10-questions-for-the-owner)

## 1. Where this sits: changes to Open Dental's windows on Open Dental's data

Both requests change how existing Open Dental windows act on Open Dental's own tables: the Appointments module on `schedule` and
`scheduleop` rows of type Blockout, the Imaging module on `document`, `mount`, `mountitem` and `imagedraw`. They add no data of their own
and no fork table. So they **keep the direct database path**, through the business methods those windows already use (`Schedules.Update`,
`Documents.Update`, `Mounts`, `MountItems`, `ImageDraws`), and are not built on the OpenPMS API, for three reasons:

- **One writer per table** ([the program's API mode](openpms-api-mode.md), section 1): until the appointments and documents areas move to
  the API, the program is the one writer of these tables. A second writer through the API, for one gesture, would break that rule.
- **The move comes for free later:** the API mode routes whole areas at the business methods' existing interception point, "without
  changing a screen". Code that goes through `Schedules` and `Documents` moves with its area; code written against the API now would have
  to be kept in step with the direct path until then.
- CLAUDE.md's "New features take the API path" is about features whose data the API owns from the start (the CRM, workflow, front desk
  devices). A new gesture on an Open Dental record in an Open Dental window is a change to that window, not such a feature.

## 2. Blockouts today

### 2.1 In the program (the 24.3 code plus the 25.1 and 25.4 permission work)

- **Data.** A blockout is one `schedule` row (`SchedType` Blockout) for one date, with `StartTime`, `StopTime`, `BlockoutType` (a
  definition in Blockout Types), `Note` and `DateTStamp`, and one `scheduleop` row per operatory it covers. There is no multi-day or
  recurring blockout: the Blockout Cut-Copy-Paste tool's repeat makes separate rows, one per day.
- **Drawing.** `ControlApptPanel.DrawBlockouts` paints each blockout into the background bitmap, under the appointments, in every visible
  operatory it covers (day and week views). Appointments are drawn narrower so a strip of the blockout shows at their right. There is no
  hit test for a blockout in the panel: `ControlAppt.GetClickedSchedule` finds it afterwards from the clicked time and operatory.
- **Right-click** on the schedule outside an appointment raises `ApptMainAreaRightClicked`; `ControlAppt` opens `menuBlockout`: Edit
  Blockout, Cut, Copy, Paste, Delete Blockout, Delete Web Sched ASAP blockout, Add Blockout, Blockout Cut-Copy-Paste, Clear All Blockouts
  for Day (Op only, Clinic only), Edit Blockout Types. Each item is enabled by the permission for the blockout under the mouse
  (`BlockoutPerms`).
- **Moving one today** takes Cut and Paste: Cut deletes the row (`Schedules.Delete`, logged as Cut), Paste inserts a new row at the clicked
  time rounded down to the view's increment, in the clicked operatory only, with the same length; it refuses a blockout past midnight and an
  overlap with another blockout in a shared operatory, unless the `ReplaceExistingBlockout` preference is on and the type blocks scheduling,
  when it asks and deletes the overlapped ones (which needs their delete permission).
- **Editing** is Edit Blockout on the right-click menu, which opens `FormScheduleBlockEdit`: type, start and stop (half-hour steps from
  7:00 in the drop-downs, any time typed), operatories, note, Delete. Saving checks the permission of the old and new type, the same
  overlap rule, then `Schedules.Update` (which signals) and `Schedules.BlockoutLogHelper(Edit)`.
- **Double-click on a blockout today does not edit it.** `ControlApptPanel.OnDoubleClick` treats any double-click outside an appointment as
  "make an appointment here": with AppointmentCreate it refuses on a blockout whose type blocks scheduling ("Appointment cannot be created on
  a blockout marked as 'Block appointment scheduling'"), and otherwise opens the patient search to book an appointment at that time and
  operatory (`contrApptPanel_ApptMainAreaDoubleClicked`). So on an ordinary blockout, double-click is how staff book into it.
- **Appointments** are dragged with the left button (`OnMouseDown`, `OnMouseMove`, `OnMouseUp`): a 3-pixel threshold, a ghost
  (`contrTempAppt`), the time rounded to the nearest increment (`RoundTimeToNearestIncrement`, `MinPerIncr`), the operatory and in week view
  the day from `RoundToNearestDateAndOp`, AppointmentMove checked on drop and then "Move Appointment?" (Yes/No). The bottom 8 pixels resize
  (AppointmentResize, no question). There is no undo.
- **Permissions** (25.1 and 25.4, [features-25.1.md](features-25.1.md), [features-25.4.md](features-25.4.md)): an unflagged blockout needs
  Blockout Add (add, paste, copy), Blockout Edit (edit) or Blockout Delete (delete, cut, clear); a blockout whose type is flagged NS (blocks
  scheduling) or DC (no cut, copy or paste) needs Blockouts Flagged. The 25.4 spec already says that "moving or resizing a blockout by
  dragging counts as Edit".
- **Audit:** `Schedules.BlockoutLogHelper` writes one security log entry per action under the permission that covers it, naming the type,
  the date, the times and the operatories.
- **Signals:** `Schedules.Insert`, `Update` and `Delete` (with `hasSignal`) call `Signalods.SetInvalidSched`, so other workstations
  showing that date refresh. `Schedules.Update(scheduleNew,scheduleOld,...)` signals only the new row's date.

### 2.2 Open Dental through 26.2

Open Dental's manual ([Blockouts](https://opendental.com/manual/blockouts.html), current) adds, edits, cuts, copies, pastes and clears
blockouts from the right-click menu only; Edit Blockout "is only enabled when right-clicking on an existing Blockout". It describes no
dragging, no resizing and no double-click on a blockout, and the release notes of 24.4 to 26.2 surveyed in [features-25.1.md](features-25.1.md)
to [features-26.2.md](features-26.2.md) add only the permissions (25.1, 25.4), the duplicate check (26.1) and Advanced Appointment Search
over several blockout types (26.2). So both parts of the request are new behaviour, not a port.

## 3. Blockouts: the proposed behaviour

### 3.1 Drag to move

- **Grab.** Left button down on a blockout where no appointment covers it (the blockout's free area, or the strip at an appointment's right),
  then a move of 3 pixels or more, as for appointments. A press without that move stays a click and does what it does today.
- **The ghost.** The blockout is drawn in its colour, half transparent, with its type and note, following the pointer in the column it is
  over; the original stays in place, outlined, until the drop. Its top snaps to the view's increment (`MinPerIncr`, the same rounding as an
  appointment), so the length never changes on a move. In week view it can change day as well as operatory, as an appointment can; in day
  view it stays on the day.
- **The drop** (`ControlAppt.contrApptPanel_BlockoutMoved`, logic in `BlockoutMove`, section 8):
  1. Nothing happens if the time, operatory and day are unchanged.
  2. Permission: Blockout Edit for an unflagged type, Blockouts Flagged for an NS or DC type (`BlockoutPerms.GetPermType(Edit, type)`);
     without it, the usual "not authorized" message and the ghost snaps back.
  3. No question: the drop moves the blockout (owner, 2026-12-02: "just drag and drop is fine"; this replaces the "Move blockout?" of
     question 2). Only the rare cases below still ask or refuse.
  4. Refused, with the reason, when it would start before midnight or end after it ("This Blockout would go past midnight", as Paste says).
  5. **Fresh data:** the row is read again (`ScheduleNum`); if it is gone or its `DateTStamp`, times, type or operatories differ from what was
     drawn, "This blockout was changed on another computer." and the schedule refreshes. Nothing is written.
  6. **Overlap with blockouts** is checked against the database for the target date (`Schedules.Overlaps` with no list), exactly as Edit and
     Paste do: refused ("Blockouts not allowed to overlap.") unless `ReplaceExistingBlockout` is on and the type blocks scheduling; then the
     delete permission of each overlapped one and the same "Continuing will delete the existing blockout(s)" question.
  7. **Appointments** are not moved and never block the drop (Edit allows the same today). When the type blocks scheduling (NS) and its new
     time covers appointments in its operatories, or when appointments of a type restricted to this blockout type (Block Scheduling) are
     left outside it, one question lists how many and their times, without patient names (question 4).
  8. Save: `Schedules.Update(scheduleNew, scheduleOld, validate:true, hasSignal:true)`; when the day changed, `Signalods.SetInvalidSched` for
     the old date too, so workstations showing either day refresh. Then the audit entry and `RefreshPeriodSchedules`.
- **Several operatories.** A blockout covering several operatories is one row. A time change moves it in all of them (the ghost is drawn in
  each visible one); dropping it in another operatory moves only the grabbed operatory to the target and keeps the others (question 3). A
  target operatory the blockout already covers, or one in another clinic, is refused with the reason. Operatories not in the current view
  stay linked as they are.
- **Recurring and multi-day.** None exist in the data (2.1); a drag moves only the day's row. Blockouts made by the Cut-Copy-Paste repeat
  are separate rows and do not follow.
- **Web Sched ASAP blockouts** (`SchedType` WebSchedASAP, kept for adopted data) are not draggable; Delete stays their only action.

### 3.2 Resize

The bottom edge of a blockout (the same band as an appointment's, `HitTestApptBottom`, scaled with the DPI) shows the up-down cursor; dragging it changes `StopTime`,
snapped to the increment, never less than one increment and never past midnight. Same permission, fresh-data, overlap, appointment and
signal rules as a move; no question, as appointment resizing asks none. The top edge does not resize (an appointment's does not either; a
move then a resize does it).

### 3.3 Double-click to edit

A double-click on a blockout opens **Edit Blockout** (`FormScheduleBlockEdit`, unchanged) on it, exactly as the right-click item does,
with the same permission check. Because a double-click inside an ordinary blockout books an appointment today (2.1), the proposal keeps
both (question 1):

- on a blockout whose type **blocks scheduling** (NS), the whole blockout opens Edit Blockout: today that double-click only shows a refusal;
- on any other blockout, the **label band** opens Edit Blockout: the top increment of the blockout, where its type name is drawn; a
  double-click anywhere else inside it books an appointment as today. The pointer shows a hand over the label band, so staff can see the
  difference;
- a double-click on an appointment that sits on a blockout opens the appointment, as today.

### 3.4 Undo, audit, signals and concurrency

- **Undo:** none, as for appointments; a drag back or Edit Blockout reverses a move, and the audit entry records where it was. With no
  question before a move (owner, 2026-12-02), the ghost's time label is what shows where it will land.
- **Audit:** one entry per move or resize, under the permission that covered it (Blockout Edit or Blockouts Flagged), with the existing
  `BlockoutAction.Edit`, its text naming both places: "Blockout of type Lunch moved from 2027-01-04 12:00-13:00, operatory OP 2, to
  2027-01-05 12:30-13:30, operatory OP 3" (resize: "resized"). A replacement also writes the delete entries Paste writes today.
- **Signals:** 3.1 step 8. A workstation dragging a blockout that another has just changed gets the fresh-data refusal (3.1 step 5).
- **Middle Tier** (kept, unshipped): the new code's one read (the row and its operatories by `ScheduleNum`) carries the usual remoting
  check; the rest composes existing remoted methods (`Overlaps`, `Update`, `SecurityLogs.MakeLogEntry`) under `Meth.NoCheckMiddleTierRole()`.

## 4. Mounts today

### 4.1 In the program

- **Data.** Each image in a mount is an ordinary `document` row with its own file (FileName in the patient's folder, or the database or
  cloud store), whose `MountItemNum` points at a `mountitem` of the `mount`. Its own `DocCategory` equals the mount's
  (`Documents.UpdateDocCategoryForMountItems`); its rotation, flip, crop, windowing, teeth, note, signature and the program's own adjust
  settings (`documentadjust`, keyed by DocNum, IMG-P3a) all live on the document. The mount holds a layout (items with position, size,
  order, teeth, text) copied from a mount definition (`MountDef`, Setup > Imaging > Mounts) by `Mounts.CreateMountFromDef`; it keeps no
  MountDefNum. Items with `ItemOrder` 0 are text, -1 are "unmounted" (in the mount, without a slot).
- **The image list** (`WpfControls.UI.ImageSelector`): categories with their documents and mounts as rows or as 100 x 100 thumbnails. It
  selects **one** item (`_nodeObjTagSelected`); dragging a row to another category moves it (`DraggedToCategory`: ImageEdit, SignedImageEdit
  for a signed image, logged); files dragged in from Windows are imported. A document with `MountItemNum` not 0 is not listed; its mount is.
- **Unmount** (Imaging toolbar, `ControlImages.ToolBarUnmount_Click`): the selected slot's image moves to a new unmounted item of the
  **same mount** (`ItemOrder` -1) and shows in the unmounted bar under the mount (`UnmountedBar`: Remount, Retake, Close). It stays in the
  mount and out of the image list. Remount puts an unmounted image into the selected empty slot (and moves an image already there to the
  unmounted area), translating AI drawings. FB-1's Retake uses the same area.
- **Deleting** a mount that holds images deletes the mount and every image in it, after "Delete the entire mount and all images?"
  (ImageDelete, SignedImageEdit). A mount slot's image can be deleted on its own.
- **Getting an image into a mount** today: acquire into it (the capture session, the camera session), paste into a selected slot (which
  saves a copy), or files imported while a mount is selected. There is no way to put an existing single image into a mount without copying
  it, and no way to take an image out of a mount as a single image except Copy and Paste into a category, which also copies.
- **Drawings** (`imagedraw`): those on a single image have `DocNum`; those on a mount have `MountNum` and are in the mount's coordinates;
  AI drawings on a mount item carry both (Remount translates them).
- **The program's additions** ([IMG-P1](../port-notes/IMG-P1.md) to [IMG-P4e](../port-notes/IMG-P4e.md), [FB-1](../port-notes/FB-1.md)):
  double-click opens the image viewer window, Teeth, Enhance with per-image adjust and Ctrl+Z / Ctrl+Y undo
  ([IMG-P3c-1](../port-notes/IMG-P3c-1.md)), photo mounts with slot guides (`mountitemguide`, [IMG-P4a](../port-notes/IMG-P4a.md)),
  Retake X-ray on a slot, the capture and camera sessions. None takes an image out of a mount or makes a mount from existing images.

### 4.2 Open Dental through 26.2

The manual's [Imaging Module](https://opendental.com/manual/images.html) page has Unmount ("Only available when viewing mounts. Select an
image from the mount, then click to unmount it"; it then "appears in a section at the bottom"), Remount, delete after unmounting, and Adjust
(drag an image to another position in the mount). [Mount Definitions](https://opendental.com/manual/mountdefinitions.html) are the
templates. Neither page, nor the release notes surveyed through 26.2, offers saving a mounted image as a single image, selecting several
images, or making a mount from existing images. So both are new behaviour; Open Dental's Unmount and unmounted bar stay as they are.

## 5. Mounts: the proposed behaviour

Principle: **nothing is copied and nothing is deleted.** Every image keeps its `document` row, its DocNum and its file, untouched; only
`MountItemNum`, `DocCategory` and, where empty, `Description` and `ToothNumbers` change. So 16-bit and DICOM X-rays, their windowing, the
adjust settings, signatures (their hash covers the file and the note, neither of which changes), capture metadata and links to the
document (statements, tasks, claim attachments) all stay as they are.

### 5.1 Save as single image (one image out of its mount)

- **Where:** "Save as Single Image" on the image area's right-click menu when a mount slot holding an image is selected (after Retake
  X-ray...), and a "Single Image" button in the unmounted bar for the selected unmounted image (after Retake).
- **What it does** (after "Save this image as a single image? The mount keeps an empty slot."):
  - the document's `MountItemNum` becomes 0; it appears in the image list in the mount's category, selected;
  - `DocCategory` stays the mount's; `DateCreated` stays (the date it was taken); rotation, flip, crop and windowing stay, so it looks as it
    did in the slot;
  - an empty `Description` becomes the mount's description and the slot's label (its photo guide label, else its teeth, else "slot N"),
    e.g. "FMX, #3-#5"; a description it has is kept (question 7). Empty `ToothNumbers` take the slot's;
  - its AI drawings (`DocNum` and `MountNum`) are translated back to the image's own coordinates and their `MountNum` cleared, the inverse of
    Remount's translation; the mount's own drawings stay on the mount;
  - the slot stays in the mount, empty (an unmounted item is deleted, as Remount deletes it); the mount's thumbnail is made again.
- **Split into Single Images** (the whole mount): on the image list's right-click menu on a mount row, and on the image area's right-click
  menu when the mount is shown with no slot selected. Every image of the mount, unmounted ones included, is saved as above, in slot order;
  then the mount, now empty, is deleted when it has no note and no drawings of its own (a scale value excepted), as an empty mount can be
  deleted today without a permission; otherwise it is kept, empty, and the message says why (question 6).

### 5.2 Select several images

- In the image list, **Ctrl+click** adds or removes an item and **Shift+click** selects the range in the list's order, in rows and in
  thumbnails. Every selected item gets the selected look; the last one clicked is the one shown in the image area, and every existing
  toolbar action acts on it alone, as today.
- A plain click selects one item again; changing patient or category clears the selection. Dragging a multi-selection to another category
  is not part of this package.

### 5.3 Group into a mount

- **Where:** "Group into Mount..." on the image list's right-click menu when one or more single images are selected. Enabled only when
  every selected item is a single image (ImgType Radiograph, Photo or Document with an image file: jpg, jpeg, png, bmp, gif, tif, tiff, dcm),
  not a mount, PDF, video or other file; otherwise disabled with the reason as its tooltip.
- **The window** (`FrmMountGroup`, an ordinary standalone window; mock-up in the gallery):
  - **Layout:** every mount definition (Setup > Imaging > Mounts), with its number of slots, and **Simple grid** with a Columns box (default:
    the smallest square grid, 2 images 2 x 1, 4 images 2 x 2, 6 images 3 x 2). Default: Simple grid.
  - **Order:** the selected images as thumbnails in slot order, with Up and Down, and "By teeth" / "By date". Default: when the layout's
    slots have teeth and the images have teeth, each image goes to the first empty slot whose teeth include its first tooth (an FMX filled
    from single X-rays); the rest by date taken, then the order selected.
  - **Preview** of the mount with the images in their slots.
  - **Category:** default the images' category when they share one, else the layout's default category, else the first image category.
  - **Description:** the layout's description ("Images" for a grid). **Date:** the earliest date of the images, so the mount sorts with them.
  - When there are more images than slots: "3 images will go to the mount's unmounted area" before OK (question 9).
- **What it does** on OK:
  1. Every selected document is read again; if one is gone, now in a mount, or changed since it was listed, nothing is written and the list
     refreshes ("An image was changed on another computer").
  2. The mount and its items are made: from the definition by `Mounts.CreateMountFromDef` (guides copied, as for any mount), or for a grid
     from slot sizes taken from the images (the largest image's size after rotation, longest side at most 2000, as mount coordinates).
  3. Each document gets its slot (`MountItemNum`), the mount's `DocCategory`, and the slot's teeth when it has none. Its own rotation and
     flip are kept: the definition's rotate-on-acquire and flip-on-acquire are for new X-rays and are not applied. Extra images get unmounted
     items (`ItemOrder` -1).
  4. The images' AI drawings are translated into the mount's coordinates (`MountNum` set), as Remount does; an image's own drawings
     (`DocNum` only) stay on the image and show again when it is single (the window says so when any selected image has drawings).
  5. The new mount is selected; its thumbnail is made.
- **Order of writes, so nothing is lost:** mount and items first, then each document. Interrupted half-way, every image is either single or
  in the new mount, never in neither; when a document write fails, `Apply` deletes the mount it made if no image went into it, so at worst
  an empty mount is left, which holds nothing.

### 5.4 Permissions, audit, undo and concurrency

- **Permissions** (Open Dental's own, as in the module today): Save as Single Image, Split and Group need **ImageEdit**; Group also needs
  **ImageCreate** (it makes a mount); a signed image (or a mount holding one) also needs **SignedImageEdit**, as moving it to another
  category does (24.4). Deleting the emptied mount needs none, as today for an empty mount.
- **Audit:** one ImageEdit entry per image, with its DocNum as the key and no patient name: "Image taken out of mount FMX (MountNum 812),
  slot 4, saved as a single image" / "Image placed in mount Images (MountNum 815), slot 2"; one entry for the mount made or deleted
  (ImageCreate, ImageDelete as today's "Mount Deleted" text).
- **Undo:** no Ctrl+Z (it belongs to the Enhance window's adjust history, IMG-P3c-1). The confirmation before Save and Split, the window
  before Group, and the inverse commands (Group into Mount after a split, Split after a group) undo each other without loss (question 8).
- **Concurrency:** before writing, the documents and the mount's items are read again; any difference refuses as a whole (5.3 step 1), as
  today's mount delete refuses when "This mount is currently open on another workstation". The Imaging module has no schedule-style signal;
  other workstations see the change when they next select the patient or refresh, as with every imaging change today.

## 6. Where it lives

The checklist of [where UI elements go](ui-organization.md), section 6.1:

- **Daily part's home:** the objects themselves: the blockout on the schedule (drag, resize, double-click), the image area's and the image
  list's right-click menus ("actions on the object under the mouse", 2.6), the unmounted bar beside Remount and Retake (U3). No toolbar
  button, no menu bar item.
- **Setup part:** none. Mount layouts are Setup > Imaging > Mounts, as today (U2).
- **Attention count, in-context shortcut:** none (U4, U5).
- **New module:** none (U6).
- **Names and order** (U7): "Save as Single Image", "Split into Single Images" and "Group into Mount..." at the end of their menus, after
  Open Dental's items and FB-1's Retake X-ray; "Single Image" at the end of the unmounted bar's buttons. Open Dental's "Unmount" keeps its
  name and behaviour (move to the unmounted area), so the new item is not called Unmount.
- **Hidden:** never (U8). A menu item that does not apply is disabled, with the reason; a missing permission shows the usual message.
- **Windows that open on their own:** none (U10). Group into Mount opens from its menu item.
- **Open Dental's elements** (U11 and the 2026-12-02 rule): nothing is moved, renamed or hidden. One Open Dental behaviour is replaced, at
  staff's request: a double-click on a blockout's label band (or on a blocking blockout) edits it instead of booking or refusing (3.3).
  Dragging a blockout replaces nothing: a press on a blockout today only clears the appointment selection, which it still does.

## 7. Windows, galleries and the layout grid

| Window | Change | Layout grid |
|---|---|---|
| Appointments module, `ControlApptPanel` | Blockout hit test, the ghost, the resize cursor, the hand over the label band; drawing only | The panel is a drawing surface; the ghost and cursor sizes scale with DPI |
| Appointments module, `ControlAppt` | Handlers for move, resize and double-click; the questions are message boxes | none |
| Edit Blockout (`FormScheduleBlockEdit`) | Unchanged; opened by double-click as well | unchanged |
| Imaging module, `ImageSelector` | Multi-selection look in rows and thumbnails; two right-click items | rows keep their heights and padding (UI-4c) |
| Imaging module, `ControlImageDisplay`, `UnmountedBar` | Two right-click items; one button | the bar's buttons on `UiGrid` like Remount and Retake |
| **Group into Mount** (`FrmMountGroup`, new, WPF in `WpfControlsOD/Frms`) | New window | On the layout grid ([UI-12](../port-notes/UI-12.md)): never shrinks, nothing cut at 100% or 150%, fonts and colours from `UiTheme` tokens, `GridRulesTests` and `FinalSweepTests` include it |

**Galleries**, before (main) and after, at 100% and 150%, audited and fixed before the owner sees them, then rows `G-FB-2b-1` (blockouts)
and `G-FB-2b-2` (mounts) in `approved.tsv`; screenshots with fictional data only ([docs/screenshots/README.md](../screenshots/README.md)):

- blockouts, `fb2b-appt-<state>-<before|after>-<100|150>.png`: a day with blockouts and appointments on them; the hand over a label band;
  the resize cursor; the ghost mid-drag in day view and in week view; a multi-operatory blockout mid-drag; each question (move, replace,
  appointments inside); the fresh-data refusal;
- mounts, `fb2b-img-<state>-<before|after>-<100|150>.png`: the image list with several items selected, rows and thumbnails; each new
  right-click item; the unmounted bar with Single Image; Group into Mount with a grid, with an FMX definition filled by teeth, with the
  overflow note and the drawings note; the new mount; a mount after Save as Single Image; the image list after a split.

Both features are user-facing, so each gets a how-to guide with screenshots, linked from [the how-to index](../how-to/README.md): "Move,
resize and edit blockouts" (Running the practice) and "Take images out of a mount and group images into one" (Imaging).

## 8. Code and tests

Logic stays out of the windows, so it is tested without a window or a database where it can be:

- `OpenPmsDentalBusiness/Data Interface/BlockoutMove.cs` (new, `#nullable enable`): `Plan(...)` from the original row, the grabbed
  operatory, the drop's day, time and operatory, move or resize and the increment, returning the new row or a refusal reason (pure);
  `CheckFresh`, the overlap and appointment checks, and `Apply` (update, signals for both dates, the audit text) over the existing
  methods. `ControlApptPanel` raises `BlockoutMoved` / `BlockoutResized` / `BlockoutDoubleClicked` events with the panel's facts only, as it
  does for appointments; the label band and the hit test are pure functions of the blockout's rectangle and the increment's height.
- `OpenPmsDentalBusiness/Imaging/MountRegroup.cs` (new): `PlanSingle`, `PlanSplit` and `PlanGroup` (pure: document changes, items to make
  or delete, the grid's size, the order by teeth or date, overflow, whether the emptied mount is deleted, the drawings' translation) and
  `Apply`, which reads again, compares, and writes in the order of 5.3. The drawings' translation is one function,
  `TryGetPlaceChange`, for every way an image moves; since 2026-12-23 it follows the image's crop, rotation and flip too, which the Remount
  arithmetic it began with did not ([BUGS-IMAGES](../port-notes/BUGS-IMAGES.md#findings-of-a-moved-image)).
- No change to a shared signature in CodeBase or OpenPmsDentalBusiness (only new files and method bodies), so the inner loop stays short.

**Tests** (with the suites that already cover these areas; no new test assembly):

- `M2APPTTests` (beside `BlockoutPermsTests`): snapping at 5, 10 and 15 minute increments; length kept on a move; resize to one increment and
  not below; past midnight refused; a drop on the same place writes nothing; week view day change; multi-operatory: time for all, the grabbed
  operatory replaced, a target already covered refused; the permission matrix (unflagged Edit, NS and DC need Blockouts Flagged, a
  replacement needs each overlapped one's delete permission); the label band and hit test; with the database: the row and its
  `scheduleop` rows updated, a signal for each date, the audit text, the fresh-data refusal (changed `DateTStamp`, deleted row), the
  overlap read from the database, appointments counted under an NS blockout.
- `ImagingTests`: the plans for one, a split and a group (1 to 12 images, a grid, an FMX by teeth, overflow), the drawings' round trip
  (group then split gives the same points within one pixel), eligibility (PDF, video, file and mount refused); with the database and
  synthetic files: a group then a split leaves every DocNum, FileName, file's bytes (hash), `documentadjust` row and signature check
  (`ImageStore.GetHashString`) as they were, for an 8-bit JPEG, a 16-bit TIFF and a 16-bit DICOM sample; a document changed by "another
  computer" refuses as a whole; an interruption after the mount is made leaves no image lost.
- `WindowChecksTests`: the galleries, `GridRulesTests` and `FinalSweepTests` with `FrmMountGroup`; `BrandTests` for the new texts
  ("Open PMS", never Open Dental).
- Runs: `tools\run-tests.ps1 -Mode Targeted -Include M2APPTTests,ApptTests,P262ApptTests` and `ImagingTests,ImagingCaptureTests,M2IMGTests`
  while iterating; the gate is a full build and the main suites, and `-Mode Full` because the UI changes.

## 9. Risks and the package's steps

### 9.1 Risks

- **Lost or hidden images.** Mitigated by 5's principle (no copy, no delete of a document or file), the order of writes, the re-read before
  writing, and the round-trip tests on X-ray formats. The one deletion, an emptied mount, happens only when it holds no image, note or
  drawing of its own.
- **Drawings in the wrong place** after a translation: one function, tested against where the program draws the image, in, out and from place to place; an
  image's own drawings are never translated.
- **Schedule conflicts.** A blockout dragged over others follows the existing no-overlap rule; one dragged over appointments is allowed, as
  Edit allows it, with the question of 3.1 step 7; Block Scheduling appointments left outside their blockout are named in that question.
- **A habit broken by double-click.** Booking by double-click inside an ordinary blockout keeps working outside its label band (3.3,
  question 1).
- **Accidental drags.** The 3-pixel threshold, as for appointments, and the ghost's time label; no question on the drop (owner, 2026-12-02); the audit records every move.
- **Two workstations at once.** The fresh-data checks (3.1 step 5, 5.4) refuse a stale change as a whole; schedule signals refresh the others.
- **Multi-select confusion** with toolbar actions: they act on the one item shown, as today, and the shown item is the last clicked.

### 9.2 Steps

Two packages, each with its port note in [docs/port-notes/](../port-notes/) linking this design, its own tests, a full build and the suites
passing, the gallery and the owner's approval before it is merged:

1. **FB-2b-1, blockouts:** `BlockoutMove` and its tests; the panel's hit test, ghost, resize and label band; the module's handlers and
   questions; the double-click; the gallery; the how-to; the port note.
2. **FB-2b-2, mounts:** a short check of how drawings carrying both `DocNum` and `MountNum` show today (before the translation code moves);
   `MountRegroup` and its tests; Save as Single Image, Split and the unmounted bar's button; multi-select in the image list; Group into Mount
   and its window; the gallery; the how-to; the port note.

Docs in each: [docs/README.md](../README.md) and the how-to index. The project site names scheduling and imaging only in general, so it
needs no change unless the owner wants these listed.

## 10. Questions for the owner

**Round 2 (owner, 2026-12-02):** "A blockout dragged on the schedule - approved", "Double-click zones on a blockout - approved", "Images
out of a mount - approved", "Several images selected, Group into Mount... - approved", "The Group into Mount window - approved"; on mock 2:
"no i don't need another thing to click. just drag and drop is fine", which replaces the answer to question 2 below (no question on a
move).

**Answered (owner, 2026-12-02, as cards):** double-click on a blockout's top band edits it, lower still books ("Top band edits, rest
books (Recommended)"); a drag asks "Move blockout?" ("Ask 'Move blockout?' (Recommended)"); a blockout that blocks scheduling may be
dropped over appointments after a warning ("Allow after a warning (Recommended)"); an emptied mount is deleted unless it has its own note
or drawings ("Delete unless it has notes (Recommended)"). The other questions were not asked and take their recommendations (3, 5, 7, 8,
9).

The questions as asked:

1. **Double-click inside a blockout.** Today it books an appointment there (or refuses on a blocking blockout). *Recommended:* the label band
   (top row, with the type's name) of any blockout, and the whole of a blocking (NS) blockout, open Edit Blockout; elsewhere inside an
   ordinary blockout, double-click still books. *Alternative:* the whole blockout always edits, and booking into it is by the pinboard or
   the patient's appointment list.
2. **Ask before a move?** *Recommended:* yes, "Move blockout?" as "Move Appointment?" is asked, and no question on a resize, as for
   appointments; no undo, as for appointments (the question and the audit cover it).
3. **A blockout in several operatories dropped in another operatory.** *Recommended:* the time changes in all of them; only the grabbed
   operatory moves to the target. *Alternative:* split the grabbed operatory off as a blockout of its own.
4. **A blocking (NS) blockout moved over existing appointments.** *Recommended:* allowed after one question naming how many appointments and
   their times (Edit Blockout allows it with no question today). *Alternative:* refused.
5. **DC-flagged blockouts** ("Disable cut/copy/paste"). *Recommended:* draggable, with Blockouts Flagged: Edit Blockout already lets the same
   user change their time and operatories, and a drag makes no copy. *Alternative:* not draggable, as they cannot be cut.
6. **Split into Single Images: the emptied mount.** *Recommended:* deleted when it has no note and no drawings of its own; kept, empty, with
   the reason, otherwise. *Alternative:* always kept, for staff to delete.
7. **Descriptions of images leaving a mount.** *Recommended:* an empty description becomes "mount description, slot label" (e.g. "FMX,
   #3-#5"); an existing one is kept. *Alternative:* leave it empty (the list then shows only the date).
8. **Undo for mount changes.** *Recommended:* none beyond the confirmation and the inverse commands, since Ctrl+Z already undoes the Enhance
   window's adjustments. *Alternative:* a one-step Undo item on the image area's right-click menu until the patient changes.
9. **Group into a mount with more images than slots.** *Recommended:* the extra images go to the mount's unmounted area, said before OK, and
   the default order fills slots by teeth when both have them. *Alternative:* refuse and ask for a larger layout.
