# Open PMS - Dental, next version: release notes (unreleased)

Open PMS - Dental is a fork of Open Dental (c) Open Dental Software, Inc. and contributors, licensed under the GNU GPL v2. It is not affiliated with or endorsed by Open Dental Software, Inc.

This file collects the notes of the version after 0.2 until it is released; the release renames it to `v<version>.md`. The notes of
0.2 are [v0.2.md](v0.2.md).

## The CRM module

- **Each list's buttons are at the top.** In the Inbox (Needs attention and Recently closed), the contact tabs (Lead to All), Calls and
  Voicemail, the buttons that act on the selected row (Lead, Patient, Spam, Business, Open, Mark handled, Not a fit; Reopen; Open; Open
  contact, Play, Stop) sit directly above the list, under its filters. Mark handled, Add note and Not a fit open their line in the buttons'
  place, with Cancel to go back. Previous and Next stay under the list.
- **The Inbox count is up to date after every action.** The Inbox tab's count and the toolbar's **Inbox** badge are read again from the
  OpenPMS API right after anything done in the CRM (a status button, Mark handled, Not a fit, Reopen, a note on a call, a text, Add to Open
  PMS, Add a number, a change in a contact window), not only at the next refresh.
- **The CRM button is no longer covered by the signal lights.** When the CRM became available after signing in, its button on the left
  bar could sit under Op1, Op2 and the other lights until the window was resized; the lights now move down at once.

## X-rays: the sensor software's display image beside the 16-bit original

- **Work with the sensor software's own picture, keep the 16-bit original.** When the sensor's TWAIN source offers its own 8-bit display
  image of a 16-bit X-ray, Capture settings can turn it on for the device (`DisplayItem`, and a category for the 16-bit originals made with
  **New...**; both shared by every computer). Each X-ray is then stored twice: the display image in the slot, the X-ray staff work with, and
  the untouched 16-bit DICOM in its own category. Image Info leads from either to the other (**Open**), and deleting or moving either always
  takes both. Off by default: everything stays as before. Turning it on needs one Test capture
  ([how-to](../how-to/take-x-rays.md#the-16-bit-original), [design](../specs/xray-display-rendering.md)).
- The display image is checked before it is used (its layout, size, orientation, resolution and the source's metadata); one that does not
  pass is not used, and the X-ray is stored as before, with the reason in the capture log.

## Where things are (staff who used 0.2)

The program's own additions now each have one home, after Open Dental's own pattern ([where UI elements go](../specs/ui-organization.md));
nothing of Open Dental's moved.

- **Workflow** is two windows: the daily one (alerts, runs, a patient's history) is the **Workflow** button in the Manage module's Daily
  group, also opened by the toolbar's **Workflow alerts** and the Family module's right-click **Workflow history**; the setup one (jobs,
  templates, settings) is **Setup > Manage > Workflow**.
- **The toolbar's Inbox** now sits beside **Workflow alerts**, after the program links' buttons.
- **The CRM's communication settings** (the inbox's colours, lead sources, the users left out) moved from Setup > OpenPMS API > Practice
  settings to **Setup > CRM**, under the refresh settings.
- **Shown, not hidden:** on a computer with an OpenPMS API address the CRM module, Inbox, Communication, Setup > CRM, Workflow and Front Desk
  Devices are there from sign-in. Setup > OpenPMS API (Practice settings) is hidden until it has settings of its own again. When the OpenPMS API does not answer or does not offer that part, the module or
  window says why; without the permission, a click says which one is needed.
- **New Setup places:** **Setup > Manage > Inventory** (inventory tracking's setup, with the default materials of procedure codes),
  **Setup > Imaging > Camera** (this computer's camera settings, with the live picture), and the inventory **Supply Usage** report in
  **Reports > Standard** (Lists). Their old places in Supply Inventory and the camera session stay.

## Setup > Manage > Workflow

- **Always there with the OpenPMS API.** Setup > Manage > Workflow is shown on every computer with an OpenPMS API address, even before the
  workflow alerts were first checked or when the alert check is off. When the API cannot show workflow, the window says why and what to do,
  and Refresh shows the tabs once it can. The
  toolbar's Workflow alerts button is shown whenever the program checks for alerts (it says when the count is not known yet), and its first check after signing in is at once.
