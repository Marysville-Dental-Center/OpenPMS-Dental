# Open PMS - Dental, next version: release notes (unreleased)

Open PMS - Dental is a fork of Open Dental (c) Open Dental Software, Inc. and contributors, licensed under the GNU GPL v2. It is not affiliated with or endorsed by Open Dental Software, Inc.

This file collects the notes of the version after 0.5.1 until it is released; the release renames it to `v<version>.md`. The notes of
0.5.1 are [v0.5.1.md](v0.5.1.md).

Releases are not code-signed yet: how to check this release's files is in the [code signing policy](../code-signing-policy.md), and what
the program sends, and when, in the [privacy statement](../privacy.md).

## So far

- **Print Progress Notes no longer closes the program** when the printer refuses to start a page (offline, unreachable, removed, or a
  driver that gives no page): Chart says which printer refused and what to check. Any other print or preview whose printer refuses a page
  shows a message and the program keeps running, with a crash report for support.
- **Dragging the tooth chart is smooth:** a frame shows the new size while you drag, and the module is laid out once when you let go
  (it was laid out at every step of the mouse, which lagged).
- **Chart no longer flickers** when treatment is added (procedure buttons, quick buttons, single click) or Progress Notes is refilled (its
  checkboxes, its pages): the module is drawn once, when it is ready, instead of at each step (the tooth chart was shown at its usual size
  and back).
- **The patient number in place of the chart number:** the title bar, Print Progress Notes, appointment boxes, Family's Patient Info,
  printed statements, image capture and the camera bar show the patient number where they showed the chart number; Family's Patient
  Information starts with it, in bold; the Label menu's
  "Name, ChartNumber" is gone (Name, PatNum prints the patient number). The chart number stays a field of the patient, searched and sent to
  integrations as before.
- **A claim's number in Account:** with Setup > Preferences > Account > **Show payment and claim numbers** on, a claim's row shows "Claim
  Number:" under it, as a payment shows its payment number.
- **A refused claims request says what was not valid:** when the OpenPMS API refuses a request as not valid (Edit Claim's "The request is
  not valid", and every other claims window), the message lists each field it refused, in words, and why. The log names the fields too.
- **Code groups for claims dated on the seat:** with an OpenPMS API that dates prosthetic claims on the seat, **Setup** > **Manage** >
  **Workflow**, **Settings**, shows which seat codes release which preparation codes as a line ("3 groups: Crowns, Bridges, Veneers")
  with **Edit...**, which opens the groups in a window of their own: names and code lists typed in place, codes added from **Procedure
  Codes**, and what is wrong (a name missing or used twice, a range whose ends differ in length, a preparation code in two groups) listed
  by group before anything is sent.
- **The carriers listed for claims dated on the seat** are picked in **Workflow** Setup's **Settings** too: the row shows their names with
  **Edit...**, which opens **Edit Setting** as in the other Setup windows. **Edit Setting**'s list of records has a **Filter** box above it
  (a carrier list can be long); what is checked stays checked while the filter hides it.
- **The Camera button opens quick photos:** a plain click on **Camera** in Imaging (or Ctrl+Shift+P) now starts quick photos. Setup >
  Preferences > Imaging - General, **Camera button opens**, chooses Quick photos, the last session used (as before) or a particular photo
  mount layout, for the whole practice; a selected photo mount of today with an empty slot is still continued.
- **A crown, bridge or denture claim can wait for its seat** (with the OpenPMS API serving claims, once it offers claims dated on the
  seat): Edit Claim shows what the claim waits for, with **Keep Waiting**, **Send on Prep Date** and **Date on Seat...**, and keeps the
  status the claim has (Unsent, or Hold Until Prior Received for a secondary claim behind the primary); Claims to Send lists every such
  claim under **Waiting for Seat**, each patient named as the OpenPMS API names it; New Claim opens each claim it made in turn. See
  [A crown claim waiting for the seat](../how-to/send-a-crown-claim-dated-on-the-seat.md).
- **Know what the payer allows before a visit** (with an OpenPMS API that reads the payer's history and frequency limits): the
  Appointments module marks a visit where the patient owes for a procedure over its limit ("$", double-click for the Treatment Plan) or
  one to check by hand ("?"), with a line in the bubble; a Treatment Plan row at $0 for a limit says why on its description (on printed,
  e-mailed and signed plans too), each plan's note in its tooltip; Edit Appointment has **Read Payer History** with a line saying when it
  was read and what the patient owes; the Alerts window's **Open** goes to the Treatment Plan or to Freq Limit's preferences page. See
  [Know what the payer allows before a visit](../how-to/know-what-the-payer-allows-before-a-visit.md).
- **Names in place of numbers in tasks and messages:** a task's description and notes, Edit Task, Edit Task Note and the task's history show
  the records they mention by name ("Sampleton, Alex, Patient #2", "the claim of ..."); typing in Edit Task keeps each name as one unit, and
  the task is saved with the record's number ("patient #2"), so it is named again when the record changes. The ERA windows, Edit Etrans,
  the adjustment picker, EHR measure events, the CRM's chart line, task attachments and several messages name the record in place of its
  number. The Audit Trail shows its entries as stored: new entries record a patient, a plan or another record as "patient #2",
  "plan #9" in place of a name or a bare number; earlier entries are unchanged.
- **No button alone on a toolbar row:** the CRM module's **Refresh** sits at the right end of its tab strip (and under the message while
  the CRM is not there), **Open** on the contact tabs' filter row; in a CRM contact, **Add to Open PMS...** on the Assigned to row and
  **Save note** and **Put in inbox** beside the note box; eForm Defs' **Setup** beside the description; the Setup Wizard's printer page's
  **Set Default Scanner** beside Show Select Scanner Window.

## To do before the release

- Re-render the how-to picture of **Setup** > **eForms**, **Patient App** tab (`howto-eforms-patient-app.png`, EFormsWindowGallery
  `HowToScreenshots_EForms`) on a connected desktop, so it shows the **Patient portal** rows (0.5's and 0.5.1's known limitation); the
  release renames this file without this section.
- The owner's review of gallery G-TOOLBAR-ROWS ([port note TOOLBAR-ROWS](../port-notes/TOOLBAR-ROWS.md)).
