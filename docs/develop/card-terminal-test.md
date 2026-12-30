# Card terminals and card pages: the test with a real terminal

The program's tests ask a stand-in, never a card company. This list is what only a real terminal, a real page and a real account can show. Run it once for **each card company that the practice uses**, on the day that the server starts to run its cards, before the first patient, and again when `CardWait.cs` or the server's part for that company changes.

Design: [api-card-windows.md](../specs/api-card-windows.md). What is built: [READS-PAYMENTS, P8](../port-notes/READS-PAYMENTS.md).

**Allow an hour for the first company.** Two people make it easier: one at the computer, one at the terminal.

## What is needed

- The server with the feature `CardWaitsByServer`, and this one card company switched over there. **One company at a time:** the next one only after this list is through.
- Two computers with the program. One of them is where a payment is started, the other one is to look.
- A **test patient** with a made-up name, and a finished procedure of 20.00 on the account.
- A card of somebody who agreed to it. **Real money moves,** a few dollars, and each charge is taken back at the end. With the card company's test environment and a test card nothing moves; that is worth doing first where the company offers one, but it does not replace the real terminal.
- The card company's own web site, signed in, with its list of today's transactions. **It is the judge:** what it shows has happened, whatever the program says.
- The company's phone number, and the merchant number, on paper.
- A user with the permissions to create payments and to open Tools, Card Transactions.

**Use another amount in each step** (1.01, 1.02, 1.03 ...). The amount then names the step in every list, and the program doesn't stop you for the same amount.

## After every step

Look in three places. They must agree:

1. **The card company's list:** one transaction of this amount, approved or voided, or none.
2. **The patient's account:** one payment of this amount, or none.
3. **Tools, Card Transactions:** what became of it.

Write down the step, the time, the number that the program shows ("Card transaction OP...") and what the three say. **When they don't agree, stop** and go to "When it goes wrong".

## The setup

| | Do | Expected |
|---|---|---|
| 1 | Setup, Program Links, the card company: **Test connection** | It answers, and names the right account |
| 2 | PayConnect: **Import terminals**. Global Payments V2: select the terminal, **Test terminal** | The terminals of this clinic, each with the ID that its screen or its label shows. It answers for the terminal |

## At the terminal

For Global Payments V2 and PayConnect. Global Payments V1's terminal and X-Charge work with a program of the computer itself and are not part of this.

| | Do | Expected |
|---|---|---|
| 3 | A payment of 1.01 at the terminal. Hold the card to it | "Waiting for the customer at the terminal...", then the payment window with the amount, the note and the receipt. **Save.** One payment |
| 4 | 1.02, and **cancel on the terminal** | The program says that it was cancelled. No payment, and nothing in the company's list but a cancelled one |
| 5 | 1.03, with a card that is refused (expired, or a wrong PIN) | The company's words. No payment. The window stays, and the good card goes through |
| 6 | 1.04, tick **Save card** (where the practice saves cards) | The payment, and the card in Credit Card Manage with the right last four digits |
| 7 | 1.05, press **Stop waiting** with "Enter the payment" chosen, **then** hold the card to the terminal | Both windows close, and the program says that the server goes on. Within a minute one payment of 1.05 on the account, and an alert |
| 8 | 1.06, the same with "**Void it**" | No payment. The company's list has the charge and its void, and an alert says so |
| 9 | 1.07, press Stop waiting and cancel on the terminal | No payment |
| 10 | 1.08 on the first computer, and before the card is held to it, 1.09 to the same terminal from the second | The second is told that the terminal is in use, since when and from which computer. Nothing is sent for it |
| 11 | 1.10. While it waits, **pull the first computer's network cable**, then hold the card to the terminal. Plug it in after two minutes | One payment of 1.10, whichever way: the window goes on, or an alert says that it came late. **Never two** |
| 12 | 1.11. While it waits, start the server's service again (IT does this) | One payment, or one that Card Transactions shows as not known. Never two |
| 13 | Two terminals: 1.12 at the second one | The right terminal wakes up |

## On the card company's page

For PayConnect and for Global Payments V1 on the web.

| | Do | Expected |
|---|---|---|
| 14 | 2.01. PayConnect: choose kind, amount and "Save card", then **Open payment form** | The page appears. The choices are locked while it is open |
| 15 | Type the card, pay | The window goes on by itself. One payment |
| 16 | 2.02, and close the page without paying. Answer the question with Yes | "The page was closed, and nothing was paid on it." No payment |
| 17 | 2.02 once more, at once, and pay | It is refused, with the time when it can be tried again; or it asks first. After that time it goes through. One payment |
| 18 | 2.03 with a card that is refused, then a good one **on the same page** | One payment |
| 19 | Credit Card Manage, **Add** | The card, with the right last four digits. Nothing is charged |
| 20 | 2.04 with the card just saved | One payment, without a page at PayConnect |

## Back again

| | Do | Expected |
|---|---|---|
| 21 | Open the payment of step 3 and void it | A payment of -1.01, and the void in the company's list |
| 22 | The payment of step 15: a refund, where the company allows one on the same day; else a void | The amount back, once |
| 23 | Void all the others | The account of the test patient is at 20.00 again. The company's list of today adds up to 0.00 |
| 24 | Close the alerts | None is left that speaks of a test |

## When it goes wrong

**First of all:** nobody runs the same card for the same amount again. Look in the card company's list. It decides whether money moved.

| What you see | Do |
|---|---|
| "Nobody knows whether this card was charged" | Look in the company's list for the amount and the time. Then Tools, Card Transactions, the transaction, **Settle**: charged, with the company's number, or not charged |
| The company has the charge, and the account has no payment after two minutes | Tools, Card Transactions, the transaction: it says what is missing. **Don't enter a payment by hand** while it says that the server is putting it on the account |
| Two payments for one charge | Write down both numbers. Delete the one that has no card transaction. Then stop the test |
| The card was charged twice | Void the second at the card company or from its payment. Then stop the test |
| The terminal shows nothing | Is it on, and online? Does its ID in the setup match its screen? Try Test terminal. Then step 3 once more, with a new amount |
| The terminal stays busy after everybody has left | Cancel on the terminal. The server frees it at the latest when its time is over, about five minutes |
| The page stays white or says that it can't be opened | Is the WebView2 Runtime installed? Is the company's site blocked by a filter? |
| "The server did not answer" | Is the server's service running? The transaction goes on there: look in the company's list, and in Card Transactions when it is back |

**Going back.** When a step fails that patients would meet (3, 5, 7, 11, 15, 16, 21), or money moved twice in any step, switch this card company off again on the server. Transactions that were started before still end there. Until it works, take cards at the terminal by itself or on the company's web site, and enter the payment by hand with the company's number in the note. The other card companies are not touched.

## What to write down

The date, the version of the program and of the server, the card company, the kind of terminal, and for each step what the three places said and how many seconds it took. No card numbers, no names of a practice or a person. What differed goes into [READS-PAYMENTS, P8](../port-notes/READS-PAYMENTS.md).
