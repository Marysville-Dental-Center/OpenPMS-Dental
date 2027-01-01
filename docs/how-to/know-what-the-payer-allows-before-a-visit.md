# Know what the payer allows before a visit

Before a visit, the OpenPMS API's insurance check reads the payer's history of the patient's past services and the plan's frequency
limits, and recomputes the estimates. Open PMS then shows where a procedure is over its limit, so you can tell the patient (or the parent)
what they will owe before the visit.

## In the Appointments module

An appointment the payer's limits affect has a mark in its upper right corner, beside the view's other corner marks:

- **$**: the patient owes for a procedure over its limit. The appointment's bubble says how much and why ("Payer history: patient owes
  $508.00 (D1110 over limit: 2 per year, last 6/15/2026)"). Double-click the **$** to open the Treatment Plan module on the patient.
- **?**: the payer could not be read, or a procedure needs checking by hand (the payer names no tooth, for example). Double-click the
  appointment to open Edit Appointment.

![An appointment with the $ mark and its bubble line](../screenshots/howto-payer-history-appt-mark.png)

## In Edit Appointment

The line under **Read Payer History** says when the payer's history was read and what the patient owes, or that the check is waiting for
the payer or could not read it.

1. Open the appointment (it must be saved and scheduled).
2. Click **Read Payer History** to ask the payer again now. The line says "waiting for the payer", and changes by itself when the answer
   is in; the estimates are read again.

![Edit Appointment with Read Payer History and its line](../screenshots/howto-payer-history-appt-edit.png)

The button needs the **Insurance Verification** permission; when it is greyed, its tooltip says why.

## In the Treatment Plan module

A procedure whose insurance is $0 because of a frequency limit says why on its description: " - Frequency Limitation" (the program's own
limit), or the OpenPMS API's note in short ("Frequency limit 2 per 3 years"). Point at the description for each plan's whole note. The
reason is printed, e-mailed and signed with the plan, so the patient's estimate shows it too.

![Treatment Plan rows at $0 with their reasons](../screenshots/howto-payer-history-tp-row.png)

## Alerts

The **Alerts** window lists a visit where the patient owes ("Patient owes $508.00 at a visit: ..."): **Open** shows the Treatment Plan.
When **Enable Insurance Frequency Checking** is off (Setup > Preferences > Treat Plan - General > Frequency Limitations), an alert says so and **Open** goes to
that page.

These parts show only when the OpenPMS API offers the payer's history. Its settings are in the Workflow window, under the insurance check
([the insurance check](use-the-workflow-window.md#the-insurance-check-runs-at-the-practices-times)).

See [the design](../specs/payer-history-frequencies.md) and [the port note](../port-notes/PAYER-FREQ.md).
