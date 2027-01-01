# When a window can't show its data, or doesn't save

Open PMS gets everything from the practice's OpenPMS API server. Sometimes an answer is late or doesn't come, or somebody else has changed the same thing. The window then says so. This page says what each message means and what you do.

## The window is still empty

| It says | What it means | What you do |
|---|---|---|
| **Loading...** | The answer is on its way | Wait a moment |
| **... cannot be shown now**, with the reason, and **Open PMS keeps trying** | There is no answer. What you see is not an empty list, and not "nothing there" | Nothing. It shows by itself as soon as there is an answer. If it lasts: [the server may be away](when-the-server-is-away.md) |
| **... cannot be shown now**, and **Close this window and try again in a moment** or **Click it again** | This one doesn't try again by itself | Do what it says |
| **the older ones are still loading**, in the title of a list | The newest are there, the rest is coming | You can work with what is there. Wait before you look for an old one or use the total |

**An empty account, chart or schedule with such a message says nothing about the patient.** Look again before you say that a patient owes nothing, has no allergies or has no appointment.

## What you see is not the newest

- **What you see is as of 10:42 AM,** in a line under the menu bar: until then the screen is right. What others have changed since may be missing. The program goes on trying, and the line goes away when the screen is the newest again.
  **Refresh** in the line tries at once.
- **something changed at 10:42; Refresh shows it,** in the title of a list: somebody changed something in it since. The list stays still while you work in it. Click **Refresh** when you are ready.
- **(not up to date),** in the title of Tasks or the inbox: the last question got no answer. New entries can be missing.

## Saving was refused

| It says | What you do |
|---|---|
| **This ... was changed on another computer. Close it and open it again to see the change.** | Somebody saved the same thing after you had opened it. **Nothing of yours was saved, and nothing of theirs was overwritten.** Copy what you typed, close the window, open it again and enter it anew |
| **Someone else is saving this right now. Nothing was saved. Please try again.** | Click **Save** again. What you typed is still there |
| **The OpenPMS API is not available right now. Please try again in a minute.** | Leave the window open and click **Save** again later |
| **The OpenPMS API had an error ... tell your administrator** | Try once more. If it stays, write down the last line of the message for your administrator |

## A payment, an adjustment or a payment plan got no answer

**The server may still be finishing this save. Don't enter it again.** The server finishes it by itself, in about a minute.

- **The window is still open:** press the **same button** once more. Nothing is saved twice.
- **You have closed the window:** wait a minute, then look at the account, and in **Card Transactions** under **To settle** ([how](settle-a-card-transaction.md)). If it is in neither, nothing was saved: enter it again.
- **You enter a payment or an adjustment again and the program asks: ... got no answer at 2:15 PM. Is this the same one?**
  - **Same One: Keep One** if it is the same money. It is saved only if the first one isn't there.
  - **Another One: Save It Too** if it is really a second one of the same amount.
  - Not sure? **Cancel**, and look at the account.

**A card that was run is never run again for this.** Look in **Card Transactions** first.

The program asks only the person who entered the first one, and only until Open PMS is closed. On another computer, look at the account first.

## Nobody knows whether it was saved

**It may have been saved. Look before you save again.** The answer got lost on its way. Doing it once more could make a second message or claim. So look first:

| The message is about | Look here |
|---|---|
| A payment, an adjustment, a payment plan | Not here, but [above](#a-payment-an-adjustment-or-a-payment-plan-got-no-answer): you press the same button again |
| An e-mail or a text message | The patient's sent e-mails or text messages |
| A claim | Its history. See [a claim that may have been sent](a-claim-that-may-have-been-sent.md) |
| Statements | The Billing List |
| A run of charges or a change of fees | The list of runs, or the fee schedule |
| Something else | Open it again and see whether your change is in it |

Is it there? Then all is well. Is it missing? Then do it again.

More: [when the server is away](when-the-server-is-away.md).
