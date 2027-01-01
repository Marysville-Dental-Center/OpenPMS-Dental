# What is different for you

Open PMS now works through the practice's own OpenPMS API server. The windows are the ones you know. This page lists what you will notice in your daily work, by where you work. Everything else is in the [release notes](../release-notes/v1.0.md).

## For everybody

- **You sign in with your Windows account.** You no longer need a password of Open PMS ([how](sign-in.md)).
- **The first start of this version at each computer: Windows asks for an administrator.** Don't click No; call your administrator. After No nothing has changed: start Open PMS again when the administrator is there. When the window says **The update is done**, close it and start Open PMS from the desktop.
- **In most windows, when two people change the same thing, the second one is told** instead of writing over the first. Until now the last one won without a word ([what to do](when-a-window-cannot-show-its-data.md)).
- **When the server is away, nothing can be saved,** and nobody can sign in. X-rays and the time clock go on ([what works](when-the-server-is-away.md)).
- **Cancel keeps nothing** in several windows where something was kept although you had clicked it.
- **Birth dates and Social Security numbers are hidden** unless you have the permission to see them. With it, click **View**; each look is recorded.
- **"All" in a clinic box** means the clinics that you may see. What has no clinic is shown to everybody.
- **The wiki is gone.** Its pages are no longer shown, and a link to one in a task or note is plain text. If you miss a page, tell your administrator: it is still in the practice's database.
- **A window can ask for a permission** that you don't have. If your work needs it, tell your administrator.

## At the front desk

- **Search for an opening** leaves out more times that can't be used: practice holidays, and providers who are busy in another room or clinic. When you move an appointment, its own time counts as free.
- **Double booking** is checked for the provider who gets the visit, over the whole day.
- **"Arrived" in the Confirmation List** also records the time and makes the visit's note, as on the schedule.
- **A patient who has images or forms can't be deleted.** The program lists what stands in the way.
- **An e-mail with an address that is refused goes to nobody** until you have corrected it.
- **No two patients share an e-mail address** ([what to do for a family](give-each-patient-their-own-email-address.md)).

## In the chart

- **A plan that is signed at the desk becomes the active one,** and the other options are declined.
- **Set Complete in the Chart** does the same as on the schedule.
- **The perio chart** saves by itself every minute. If somebody else changed the same exam, yours is kept as a new one.
- **A form that the practice signed first** can only be signed at the kiosk, not changed.

## With money

- **A payment that got no answer:** don't enter it again. Press the same button once more: nothing is saved twice. If you closed the window and enter it again, the program asks **Is this the same one?** ([what to do](when-a-window-cannot-show-its-data.md#a-payment-an-adjustment-or-a-payment-plan-got-no-answer)).
- **A card that was approved is on the account at once,** not only when you click Save. Cancel voids it, and both stay visible.
- **A declined card leaves no payment of $0.** You find it in **Tools** > **Card Transactions**.
- **The same amount by card for the same patient twice in a day:** Edit Payment asks first.
- **You can stop waiting for a card at the terminal.** The payment goes on, and an alert says what became of it. Don't run the card again before that.
- **A void has the day of the void,** so a month that is closed stays as it is.
- **Card numbers in notes** are cut to the last four digits.
- **Reports no longer leave out what has no provider or no clinic.** Amounts without a provider or a clinic stand under "Unassigned", so some totals differ from the same report printed earlier.

## With claims and insurance

- **Estimates and what is left of the maximum** changed for some plans, because deductibles and limits were counted wrongly. The boxes and the estimates now say the same.
- **The account says whether a claim arrived:** Delivered, or Failed with what to do, in place of Sent ([what each word means](send-claims-through-the-openpms-api.md#in-the-account)).
- **A claim that may be with the payer:** the program asks before it is sent again ([what to do](a-claim-that-may-have-been-sent.md)).
- **A claim is held, with the reason,** when something is missing that the payer needs.
- **New Claims in Procedures Not Billed** also makes the secondary claim of a patient who has the primary one already.
- **An electronic EOB is finished** only when all its money is entered. Older ones can show up as open again.
- **Attaching claims to an insurance payment:** if the server refuses, the window says why.

## For whoever looks after the practice

- **The Setup menu is in groups:** 15 entries in place of 40 ([where to find what moved](../release-notes/v1.0.md#main-window-and-setup)).
- **User Query, saved queries and report files of your own** are gone. The built-in reports are there, [for any period](run-a-report-for-any-period.md).
- **Backups** are made by the server, and Open PMS [shows them](see-that-backups-are-made.md).
- **The Audit Trail** is in English on every computer and has more lines, with old and new values.
- **Deleting old Audit Trail entries** is for administrators, and the last 12 months always stay.
- [Everything for the move itself](../admin/move-to-the-openpms-api.md).
