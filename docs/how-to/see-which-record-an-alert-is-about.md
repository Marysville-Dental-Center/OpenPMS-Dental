# See which claim or patient an alert is about

Alerts and the Workflow window name each record the way you know it, not by its internal number: a claim by its patient, date of service,
carrier and which insurance, amount and status; a patient by name; an appointment by its patient and time.

![The Alerts window naming the claim of an unpaid claim's follow-up](../screenshots/howto-names-alerts.png)

## In the Alerts window

1. Open **Alerts** on the main window.
2. Each row says what the alert is about after its title, for example **An unpaid claim needs a follow-up: Testwell, Casey, 10/21/2026,
   Sample Mutual Dental**.
3. Click the row. Its details give each record's full name; **About:** names a record the alert's text does not, and **Numbers:** at
   the end gives the internal numbers, for support.
4. Double-click an underlined name to open it: a claim in Edit Claim, a patient in the Account module, an appointment in the Appointments
   module on its day, a procedure in the patient's Chart, a task, a payment, an ERA, or a delivery or mailing in Claims to Send. The Alerts
   window closes.

## In the Workflow window

On **Runs**, **Run items**, and a patient's **History**, the **About** column names the claim or appointment each item is about. Double-click
an item to open that record.

Names are read when the list is shown, so a renamed patient or a claim that changed status shows its current name. A record that was
deleted shows as, for example, **a deleted claim**; a record you may not open (a patient's account without the Account module, a claim's
delivery without the permission Claim Send), or one of a clinic you are restricted from, shows by its kind only, for example **the claim**.

Reference: [the design](../specs/record-names.md).
