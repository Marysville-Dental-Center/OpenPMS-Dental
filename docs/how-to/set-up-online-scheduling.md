# Set up online scheduling

Say who may book online, which visits they may book, on which days and hours, and what happens when a patient cancels. The OpenPMS API
keeps these **rule sets** and books by them for patients and staff; the program shows them and changes them in **Setup > Appointments >
Online Scheduling**.

## Before you start

- The computer has an OpenPMS API address ([set up the OpenPMS API](set-up-the-openpms-api.md)). Without one, the menu item is not shown.
  If the API does not offer the rule sets, or its scheduling part is turned off, the window says so in place of the list.
- Opening the window needs **Setup**; saving needs **Patient Services Setup** (Setup > Users and Security > Security). An upgrade gives it to every user group
  that has Setup.
- The appointment types, operatories, providers, blockout types, confirmation statuses and task lists a rule set names are the practice's
  own lists: set them up first. Hidden ones are offered only when a rule set already names them, marked "(hidden)".

![Setup > Appointments, with Online Scheduling after Appointment Types](../screenshots/howto-online-scheduling-menu.png)

## Add or change a rule set

1. Open **Setup** > **Appointments** > **Online Scheduling**. The list shows each rule set's name, whether it is enabled, its clinic (with
   clinics), who may book and its open days.

   ![Online Scheduling, the list of rule sets](../screenshots/howto-online-scheduling-list.png)

2. Click **Add**, or select a rule set and click **Edit** (or double-click it).
3. Fill in the tabs:
   - **General**: the name, **Enabled**, the clinic (with clinics), who may book (existing patients, new patients, links in messages,
     staff), the operatories that may be booked, the appointments that also block a time, and the blockouts that block a time.
   - **Visit types**: click **Add** for each appointment type offered; give it the name and description patients see (blank keeps the
     appointment type's name), who may book it, whether patients book a time, request one, or either, and, if narrower than the rule set,
     its operatories and providers. **Offered first** marks the visit offered first.
   - **Hours**: tick each open day and type its open and close times as `HH:MM` (`08:00`, `17:00`), the latest start if any, and the
     breaks as `12:00-13:00`, separated by commas.
   - **Booking**: how often times are offered and the least notice as `h:mm` (`0:30`, `24:00`), the last bookable day in days ahead
     (1 to 730), the most future appointments a patient may hold (blank for no limit), and packing.
   - **Statuses**: the confirmation status an online booking gets for each kind of booker, and the one a patient's own confirmation sets.
   - **Cancellation**: whether patients may cancel, when a cancellation is late, the late fee code (**...** picks it from the procedure
     codes) and how it is charged, and whether an on-time cancellation is recorded.
   - **Requests and waitlist**: the task list and priority for requests, the length used to check preferred times, the recall hold, the
     reasons a patient may give (each booked as a visit type), and the waitlist.
   - **Staff tasks**: which events file a task, the task list, and a task list of its own for any kind of event.
   - **Releases**: how the rule set treats [scheduling releases](release-a-planned-appointment.md): whether providers' releases are on,
     how many days a release stays open (1 to 365), what **Soon** means in days, where the task goes when a provider with no user of
     their own runs out of options, the messages and tasks (tell the patient of a staff release, tell them once when a release waits for
     their signature, a task when a release expires unbooked, open a booked release again when its visit is cancelled), and the
     **automatic releases**: rules that release routine work with no one deciding. **Add** a rule, give it a name and the procedure
     codes or ranges it covers (`D1110, D2140-D2394`), whether the patient books online or staff schedule it, the latest date in days
     (blank: the provider's, else the rule set's) and the longest visit in minutes. A rule the patient books uses the provider's defaults
     or its own times (`Mo-Fr 08:00-12:00; Sa 09:00-12:00`, blank for any time); one staff schedule has an urgency and staff's needs.
     Each provider's own defaults are set in the provider's window, one set written into every rule set that covers the provider
     ([set a provider's defaults](release-a-planned-appointment.md#set-a-providers-defaults)); a release made by hand without a latest
     date takes the provider's days too, else this tab's.
4. Click **OK**. The program checks the rows first and shows the tab with the problem. If the API refuses the rule set (for example,
   another enabled rule set already covers the same clinic and patients), its message is shown and the window stays open with what you
   typed.

If someone changed the rule set on another computer first, the save is refused and the list is read again: make the change again.

![Edit Rule Set, the General tab](../screenshots/howto-online-scheduling-general.png)

![Edit Rule Set, the Visit types tab](../screenshots/howto-online-scheduling-visit-types.png)

![Edit Rule Set, the Hours tab](../screenshots/howto-online-scheduling-hours.png)

![Edit Rule Set, the Cancellation tab](../screenshots/howto-online-scheduling-cancellation.png)

![Edit Rule Set, the Releases tab: releases on, open 60 days, Soon within 10 days, three automatic rules, the first using the provider's defaults](../screenshots/howto-online-scheduling-releases.png)

## Delete a rule set

Select it and click **Delete**. A rule set turned off (not **Enabled**) is kept but not used; delete it only when it is no longer needed.

## See also

- [The design: practice settings kept by the OpenPMS API](../specs/api-practice-settings.md), section 5.
- [Scheduling releases](../specs/scheduling-releases.md): how a provider releases a planned visit for the patient to book.
