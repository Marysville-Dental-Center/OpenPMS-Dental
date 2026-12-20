# The patient number shown in place of the chart number; the claim number in Account

Package **CHART-PATNUM**. **Date:** 2026-12-19. **Status:** approved (owner, 2026-12-19, on a card: "Build it (Recommended)"); built: [port note CHART-PATNUM](../port-notes/CHART-PATNUM.md).

The request (owner, 2026-12-19, quoted exactly): "I want to use PatNum everywhere, instead of Chart number. Whenever it's showing chart
number, switch it to patient number. For claims, each unique claim has a claim number, i want that claim number to be show in the acount
module under the claim. Just like how Payment has payment number."

Asked on cards (2026-12-19): where it changes, "Everything staff see (Recommended)": the patient number wherever the program shows a
patient's ID; the chart number stays a field of the patient; imaging integrations keep sending what each one's setting says. The claim
number, "With payment numbers (Recommended)": shown when the Account preference that shows payment numbers is on.

This changes [record-names.md](record-names.md) in two places: the capture recovery lines and the camera bar showed the chart number (NAMES:
"the chart number staff use; never the internal number"); they show the patient number. And for Account, a claim's row shows its number
under the claim, with the payment numbers' setting (NAMES kept numbers to the details).

## 1. Where the chart number is shown today, and what shows instead

The patient number is the patient's own number in the database (`patient.PatNum`), the number the program already shows as "Patient
number" or "PatNum" in other places. Every row below shows it in place of the chart number; a patient with no chart number, who showed
nothing there, now shows the patient number.

| Place | Today | Now |
|---|---|---|
| Main window title, Setup > Preferences > Main Window, **Show ID in title bar** | None, PatNum, ChartNumber or Birthdate | The list: None, Patient number, Birthdate. A database set to ChartNumber shows the patient number (it reads as Patient number in the list and is saved as that the next time the page is saved). |
| Chart, **Print Progress Notes**, the heading | name - chart number | name - patient number |
| Appointments, an appointment view's elements **ChartNumber** and **ChartNumAndName** | the chart number; "NP-" and the chart number before the name | the patient number; "NP-" and the patient number before the name. The elements keep their names in Setup > Appointment Views, shown as "Patient number" and "Patient number and name". |
| Main window, **Label** menu (without custom label sheets), **Name, ChartNumber** | a label with the chart number | Not offered: **Name, PatNum** beside it already prints the patient number. A practice's own label sheets print what they were laid out with. |
| Family, **Patient Info**, the **Chart Num** row (a display field a practice may add) | the chart number, where the practice put the row | **Patient Num**, the patient number, always the first row, in bold, for every practice (owner, 2026-12-20, on the gallery: "patinet number needs to be more obvious, should be the first one, then patient last name and so on"). The Chart Num field no longer shows a row of its own. |
| Statements the program prints (the statement sheet, the Account module's statement), the account number, Setup > Preferences > Manage > billing and statements, **Account Numbers use** (PatNum or ChartNumber) | the guarantor's chart number when ChartNumber | Always the guarantor's patient number (what PatNum already prints). The setting stays for the electronic statement services (section 2) and its label says so: **E-statement account numbers** (a label of the same width). |
| Imaging, image capture recovery (CAP) | "(chart 1042, Patient)" | "(patient 7, Patient)" |
| Imaging, the camera bar | "Chart 1042" after the name | "Patient 7" after the name |

## 2. Where the chart number stays

The chart number is still a field of the patient: it is kept, edited and searched as before.

- **Edit Patient** and **Add Family**: its box, its "next chart number" and the required-field rule.
- **Select Patient**: its Chart Number search box, and its Chart Num column for a practice whose display fields include it (a column the
  practice chooses; Setup > Display Fields).
- **Imaging and other integrations**: each sends what its own setting says (most offer patient number or chart number); existing images
  stay filed under what they were sent with.
- **Claim forms**: a claim form's chart number field prints it for the payer, as the practice laid out that form.
- **Electronic statements** (the statement services the program sends statements to): their account number follows **Account Numbers use**,
  as before; a service may match the payments it takes to the account numbers it printed.
- **Message templates**: the `[ChartNumber]` replacement field gives the chart number where a template uses it.
- **The command line** `ChartNumber=` still opens the patient by chart number.

## 3. The claim number in Account

Account's grid gives a payment its number on a line of its own, "Payment Number: 123", when Setup > Preferences > Account > **Show payment
numbers in Account Module** is on (`AccountShowPaymentNums`). With the same setting on, a claim's row gets "Claim Number: 456" (`claim.ClaimNum`) on a line of
its own under the claim's text (its amount, carrier and status). The setting's label becomes **Show payment and claim numbers** (the box keeps its width; the page is the Account module's). A
preauthorization's row, a claim too, shows its number the same way.

## 4. Not changed

- Nothing in the database: no column, key or row of Open Dental's tables; no fork step. The title bar setting's stored value 2 is read as
  the patient number.
- What the program sends to other systems (integrations, claims, electronic statements).
- The internal numbers of other records stay where NAMES put them (the details and the Numbers line).

## 5. Tests and pictures

Tests (`BACCTTests` `PatientNumberShownDbTests`, `ImagingCaptureTests` `CaptureRecoveryFilerTests`): Account's claim row with the setting on
and off and the appointment elements' text, against a database; the title bar, the progress notes heading, the label menu, Family's row,
the printed statements' account number, the camera bar and the two setting labels, in their source; the capture recovery line. Gallery
(`UiRefreshTests` `PatNumShownGallery`): Family's Patient Info with the Chart Num row, Account's claim row, and the two Setup pages, before
and after, at 100% and 150%. The title bar is Windows' own and the appointment box needs a view with the element: the tests cover them.
