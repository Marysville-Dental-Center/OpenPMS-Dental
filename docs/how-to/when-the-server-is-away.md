# When the server is away

Open PMS reads and saves through the practice's OpenPMS API server. When the server does not answer, the program says so. This page is for everybody: what goes on, and what has to wait.

## What to do first

1. **Don't log off and don't close Open PMS.** Your windows stay as they are, but nobody can sign in again until the server is back.
2. Tell whoever looks after the server. Is it only this one computer? Then its settings may be the reason ([for the administrator](../admin/when-a-computer-does-not-connect.md)).
3. Work on with what is below. The program notices by itself when the server is back.

![The yellow line at the top of the program: the server does not answer, and what is shown is as of the time it names](../screenshots/howto-server-away.png)

## What still works

| You need | What happens |
|---|---|
| The screen that is open | It stays as it was, and the line under the menu bar says until when it is right: **What you see is as of 10:42 AM.** Don't leave a patient's account or chart that you still need: it can't be opened again until the server is back |
| Today's schedule, phone numbers and medical alerts | [The copy of the schedule](schedule-copy.md): click **Show the Copy of** where the schedule should be. You can print it |
| An X-ray | Take it. It [waits on this computer](x-rays-that-wait-on-a-computer.md) and is filed by itself later. A new mount can't be started: take single images, and use **Group into Mount** when the server is back |
| To clock in or out | Do it as always. It waits on this computer with its time |
| Text that you have typed | It stays in its window. When you leave an account or a chart with a note that isn't saved, the program shows you the note to copy |

**A patient on the phone:** write the name, the telephone number and what they want on paper, and call back when the server is there again. No visit can be booked meanwhile, and the copy of the schedule may be behind.

## What has to wait

- **Saving.** The program says that nothing was saved. Leave the window open and press **Save** again when the server is back.
- **A payment that got no answer** may be saved all the same. Don't enter it again: [press the same button once more](when-a-window-cannot-show-its-data.md#a-payment-an-adjustment-or-a-payment-plan-got-no-answer) when the server is back.
- **Moving an appointment.** It goes back to its place. Write the change on paper.
- **Opening another patient, reports, claims, statements, e-mail.**
- **Card payments through Open PMS.** A terminal that works without Open PMS goes on: keep the slip and enter the payment later. **If a card was running when the server went away, don't run it again:** look in **Card Transactions** first, when the server is back.

## When it is back

1. The yellow line under the menu bar goes away by itself: what you see is the newest again. Press **Save** in the windows that were waiting.
2. Enter what you wrote on paper.
3. If the program says that something **may have been saved** or **may have been sent**, [look there first](when-a-window-cannot-show-its-data.md#nobody-knows-whether-it-was-saved). Do it again only if it is missing.
4. X-rays that were taken meanwhile are filed by themselves, [while the same person is signed in](x-rays-that-wait-on-a-computer.md) on the computer that took them. Stay signed in there until they are in the patient's images.
5. A punch that could not be recorded is in **Alerts**, with the person and the time, for whoever may edit all time cards.

## Only signing in doesn't work

Then the server of the Windows accounts is away, not that of Open PMS. Whoever is signed in works as always. Don't log off.

**A tip for the front desk:** one computer should be used by a person in their own Windows session. Then the copy of the schedule can also be opened there from the log-on window.

## Open PMS was closed, and the server is away

Open PMS says that the server does not answer. Click **Show the Copy of** to see [the copy of the schedule](schedule-copy.md), if this computer has one for you, or **Retry** to ask again.

More: [the design](../specs/api-reads.md#6-when-the-api-is-away).
