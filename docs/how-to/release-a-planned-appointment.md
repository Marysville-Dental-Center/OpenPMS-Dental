# Release a planned appointment for scheduling

The provider decides how a planned visit gets scheduled: the patient books it online within the times the provider allows, or staff
schedule it, with an urgency and the provider's needs. The release is part of the planned appointment and is edited in its window.

![A planned appointment's window at its Scheduling tab: Patient books online, two option rows, the open times in the next three weeks, the earliest and latest dates, operatories, after the prep visit, and the notes](../screenshots/howto-scheduling-release.png)

## Before you start

- The computer has the OpenPMS API's address ([set up the OpenPMS API](set-up-the-openpms-api.md)); without it, nothing here is shown.
- The API offers scheduling releases. If it does not, the Scheduling tab says so and cannot be changed.
- Releasing needs the **Appointment Create** permission.

## Release a planned appointment

1. Open the planned appointment: in the Chart's **Planned Appts** tab, right-click it and choose **Scheduling...** (or double-click it and
   click the **Scheduling** tab beside **Comm Log**). For a new one, select the procedures in **Treatment Plan** and click
   **Plan + Release** under **Plan Appt**.
2. In **Scheduling**, choose **Patient books online** or **Staff schedule it**.
3. *Patient books online:* **Add** the options the patient may book in (dates, days of the week, start and end times). Set **Earliest**
   and **Latest**, the **Operatories**, and **After visit** with the days to wait if the visit must follow another one. The line under the
   options says how many open times they give in the next three weeks: if it is low, widen them. Leave the options or **Operatories**
   empty and the release takes the provider's defaults (below); with none, any time in the provider's schedule. A **Latest** left empty
   is today plus the rule set's days. Once saved, the tab shows what the release got.
4. *Staff schedule it:* choose the **Urgency** (Soon and ASAP tick the window's **ASAP** box, so the visit shows on the ASAP List) and
   the needs: parts of the day, an assistant, with the next hygiene visit, or **By** a date.
5. Type a **Note to patient** or **Note to staff** if needed, leave **Notify the patient** ticked to send the notice now, and click
   **Save**.

The **State** line then says where the release is: *Online until Apr 30*, *Waiting for signature*, *Options all taken*, *Staff - ASAP*,
*Booked Mar 12*. The Chart's **Scheduling** column shows the same line for each planned appointment.

## Change or end a release

- Change the options or notes and **Save**. When the options are all taken, add new ones, or click **Hand to staff**.
- **Withdraw** ends a release. Both take effect when the window is saved; **Cancel** leaves the release as it was.
- If the API refuses the release, a message says so: the appointment is saved, the release is not. Open the planned appointment again
  to try once more.

## Set a provider's defaults

A provider who releases much the same way each time keeps defaults: the operatories, the times (for example mornings Monday to
Thursday) and how many days out a release stays open. A release made without operatories or times takes them, and so does an
automatic release (the latest date too).

1. Open **Lists** > **Providers**, select the provider and click **Edit**. With an OpenPMS API address the window has an **Online
   Scheduling** tab.
2. The grid lists the online booking rule sets that cover the provider (with clinics: those for the provider's clinics and those for all
   clinics; "(off)" after one not enabled). Select a rule set.
3. Choose the **Operatories**, type the **Times** one per line, the days then the hours (`Mo-Th 08:00-12:00`, `Fr 08:00-11:00`; no days
   for every day; empty for any time), and the **Latest date** in days (blank: the rule set's). Do the same in another rule set if the
   provider works under it too.
4. Click **Save**. The defaults are saved first, then the provider; saving them needs **Patient Services Setup**. If the API refuses
   them, the window stays open with what you typed and nothing is saved. If someone changed the rule set on another computer meanwhile,
   the tab shows what is saved there now: make the change again.

A new provider gets defaults after it is saved once: open it again. The rule set's own release settings (how long a release stays open,
what Soon means, the messages, automatic releases) are on its **Releases** tab ([set up online scheduling](set-up-online-scheduling.md)).

![The provider's window at its Online Scheduling tab: two rule sets covering the provider, the defaults in Main office: two operatories, mornings Monday to Thursday and Friday, 30 days](../screenshots/howto-release-defaults.png)

## Follow the releases (staff)

In **Lists** > **Planned Appointment Tracker**, tick **Released**: the list keeps the planned appointments with an open release, those
whose options are all taken first, and the **Release** column gives the state, the urgency, the provider's needs and the note to staff.
Schedule a row as before; the release closes when the appointment is scheduled.

![The Planned Appointment Tracker with Released ticked: three fictional planned appointments, options all taken first](../screenshots/howto-released-tracker.png)

Reference: [Scheduling releases](../specs/scheduling-releases.md).
