# A payment typed before its ERA came (ERA-TYPED-BEFORE)

Staff type an insurance payment from the payer's paper, and the same payment comes as an ERA later. Status: **the first part is built, for every version of the OpenPMS API; the second needs the API that comes with Open
PMS 1.1** and its feature `TypedPayments`. Decided in [owner-questions.md](../decisions/owner-questions.md), "A payment typed from paper, and its ERA (2027-01-01)".

## What went wrong

Tried with made-up claims, in the program's own windows and against a server.

| Typed | The ERA | What happened |
|---|---|---|
| 200.00 (100.00 and 100.00) | 332.00 | The payment window proposes all of the 332.00. After Yes and Save the claim has 532.00 |
| 36.00 for the first of three procedures | 104.80 | 36.00 a second time, and 68.80 in the Total Payment row, because the other two procedures were not received: 140.80 |
| 80.00 for three procedures, with the write-offs, on a check with the ERA's number | 113.60 | The claim counts as entered and the ERA as finalized. 33.60 is on no claim, and nobody is told |
| 94.60 with the write-offs, on no check | 105.60 | Finalize Payment makes an insurance payment of 94.60 with the ERA's number, and the ERA is finalized. 11.00 is on no claim |

Auto Process posts nothing in any of these.

**Why a claim counted as entered.** A row counts as the payment of an ERA's line when it has a deductible, an allowed amount, a write-off, or just the paid amount of the line (`Hx835_Proc.HasPaymentBeenEntered`). So a typed
write-off is enough, whatever was paid. Then the check number decided alone (`EraUnlinkedPayments.IsPaymentMissing`).

## Built: what staff read

- **Before the payment window**, the question about a supplemental payment says the sums first: "200.00 stands on this claim already, and Open PMS doesn't know from which ERA. With this payment it has 532.00; the payer's
  message says 332.00." No is the default. Rows name the ERA they were entered from (`claimproc.Etrans835AttachNum`); one that names none was typed, or is older than the link, and the sentence is true for both. When every row
  names another ERA it says "from another ERA", and of both kinds how much is which. When this ERA itself was entered already, only "80.00 stands on this claim already." The program reads the rows for it, also where the API asks the question; when they can't be read, the question is as the API asks it.
- **Under the claim's line in the ERA window:** "33.60 not on this claim.", or, for a payment that can't be told to be this one, "80.00 was entered on this claim already, this payment isn't."
- **A double click on a claim that counts as entered** with money missing says the amounts before Edit Claim opens.
- **Finalize Payment** asks, beginning at No, while a claim is still to enter, or has less than the ERA pays: "1 claim is still to enter: 11.00 not on this claim. The payer's message says 105.60, the claim has 94.60. Finalize the payment
  anyway?" Of several claims only their number is said, and no difference where an earlier payment stands on the claim, which may be another ERA's. It is closed, with the reason above it, while each row that was entered is on an
  insurance payment already: another one would be empty. The amount doesn't matter: a denied claim of 0.00 can be finalized. Of an ERA that counts as finalized while something entered is on no payment, it asks as well: "This ERA
  counts as finalized, and an insurance payment for it may be there already. A new one takes what is on none yet. Finalize the payment anyway?" When a claim is still to enter too, one question says both.

**The amount** is what the ERA pays on the claim less what was typed for it, by the sums: the same sum divided otherwise among the procedures misses nothing, and neither does more than the ERA pays. What was typed counts with the
ERA's check number or in no insurance payment yet, also on another claim of the patient that the ERA does not pay. A payment typed "By Total" counts like the
others: its amount stands on a row without a procedure, and the plan's own write-offs on the procedures were enough to count as entered. In doubt the amount is smaller: nobody is to look for money that is there. After an entry from the ERA itself nothing is
said, since staff decided about each row then.

**An ERA stays open** while less was typed with its number than it pays. That holds where the program reads its own database (`EraUnlinkedPayments`). Through the OpenPMS API the status is the API's: an API without the
feature counts such an ERA as finalized, and the list of ERAs stays as that API has it. The program can't tell there which ERAs are new, and would bring back old ones that were finished long ago.

**The whole amount is there** when the claim's rows that belong to no other ERA come to what this ERA pays, or have its check number and not less: the claim counts as entered, whatever the day and the write-offs
(`EraUnlinkedPayments.IsAllThere`). It is not finalized before Finalize Payment: automatic processing enters nothing, makes
no insurance payment of it, and says why (`Hx835_Claim.IsProcessedByItsRows`). The rows are looked at claim by claim, those on a claim that was split off too: a row that
belongs to another ERA never counts. On a claim that was split off, an ERA that came later and that nobody has entered leaves a typed payment to this one, unless a part has this ERA's check number; staff are asked when they open the later
one. A claim with a row that was entered from this ERA goes by that link alone. Two things are left to a person, and the claim stays open: a payment on a check with another number than the ERA's, whatever
its amount, since two checks are two payments on paper; and a claim that is matched with another ERA of which no row is there, unless the typed payment has this ERA's check number. An ERA whose file was not complete, which its note says, is no such other
ERA while nothing was entered from it. An insurance payment on
another check doesn't finalize the ERA while its own money is on none. Before, such a claim stayed open when no write-off was typed and the amounts were divided otherwise, or when the rest was entered on the day the ERA came and its lines name no procedure number; one Yes
then entered the whole payment again. Where an API counts it as not entered, the claim's line says "105.60 stands on this claim already, as much as this payment.", and Finalize Payment doesn't call it open. A real second payment of the
same amount can still be entered: staff are asked.

**Payments typed on a claim that was split off**, where the program works on its own database; with the OpenPMS API it is the API's answer:

| | The program | The API |
|---|---|---|
| The sum counts claims that were split off in this ERA's payment window | yes | yes |
| One that was split off in Edit Claim | not in the sum: the claim stays open, and its line says what was entered on it | not in the sum: the claim stays open, to be looked at |
| What Finalize Payment takes from a claim that was split off | nothing | the rows that were entered from the ERA, not the ones that were typed |

A split takes a row with its link to the new claim, while the ERA stays matched with the old one. The row is that ERA's still, also for another ERA that is matched with the new claim alone (the match is read by the number in the link), unless
both ERAs are the same payment received twice.

On the ERA's own claim another ERA without a row there leaves the sum to a person, whether it came earlier or later. With this ERA's own check number the payment counts all the same, unless a procedure of the
claim still waits, as with a payment by total.

So with 40.00 typed on the ERA's claim and 60.00 on the one that was split off, the insurance payment has 40.00, and the ERA counts as finalized. The 60.00 is finalized in its own claim.

## With the feature `TypedPayments` of the OpenPMS API

The API then knows what stood on a claim before, and the program shows its words instead of working them out. Nothing of it is sent to an API without the feature, which would refuse it.

**The question has three answers, as buttons, and Cancel is the default** (`ClaimsApiQuestionL.AskLabels`). The program asks for them (`TakesSamePayment` in the preview, Save and Split).

| Answer | What is entered |
|---|---|
| Same payment: add what is missing | For each procedure what the ERA pays less what stands there, never below 0. A procedure that was not received yet gets its own amount |
| Another payment: add all of it | The whole payment, as Yes does |
| Cancel | Nothing |

"Same payment" is not offered where more was typed for a procedure than the ERA says: the API names the procedure, and the rest is entered in the claim.

**The payment window** says above the rows that they are only what is missing, and what stands on the claim for each. Every row that is entered is shown. When nothing is missing it has no row, says so, and Save says that the payment on the claim
is this ERA's.

**Split Claim in the payment window** is refused when a row of the claim is received and not from this ERA, with a payment or with 0.00 (`EraTypedBefore.IsReceivedOtherwise`, by the rows that the claim has then). The procedure split off would count as
entered, and the ERA's money for it stand on no claim. The window closes then without saving, since the procedure was set to 0.00 for the split; so it does when the claim's rows can't be read. A claim on which nothing is received yet, or only from this ERA, is split.

**The ERA window.** Under a claim's line stand the API's amounts. A double click opens the payment window or the claim, as the API says where the rest is entered (`EnterRestIn`). Finalize Payment is closed when the API refuses it because
everything is on a payment; about money on no claim the API asks itself, beginning at No, and the ERA stays open after it. An ERA of which everything is entered but money that is on no claim has a strip above its claims with the amount, and the
button **Mark as Finished** beside Delete. Who marked it, when and with how much stands there afterwards, and **Not Finished** takes it back.

**The list of ERAs** has the column On No Claim: the amount, "Finished", or "open the ERA" where it isn't worked out.

**Finalized ERAs with money on no claim** (feature `EnteredShort` on `/etrans835s/List`; `EnteredShort`, `FormEtrans835s.EnteredShort.cs`). ERAs that were finalized before the API kept this don't come back to the open ones by themselves.
The list has a choice for them under the filter by status, **Finalized, with money on no claim**, and it isn't there without the feature:

- The days become the last 24 months, and the ones before return with the other ERAs. Staff choose an earlier day for more. The status can't be chosen meanwhile: the API takes none with it. All other filters work.
- A row is a claim, not an ERA: what its ERAs pay, what stands on it, what is missing, and how it came about as far as the API knows. The newest ERA is at the end, as in the list. A double click opens the claim; **Open ERA** the last of its ERAs.
- Above the list stand the sums, added up over the answers as they come, and what the list can't know: money that the payer took back on paper, or that was taken back by an adjustment, stands in no ERA. A claim of which an amount can't be read is
  counted once for each answer, so of several answers the line says "up to".
- **Right as It Is** (Insurance Payment Create; asked first, beginning at No) says that nothing more is to be entered, for the amount that is shown. The claim stays listed with who and when, and isn't counted. **Count Again** takes it back. Nothing of the
  claim or its payments changes.

**A program that does not know the third answer** asks such a question as a list and sends what was chosen, with Save too. In its window a row of the claim is shown only when its status is Not Received. So the API offers the third answer only
to a program that asks for it.

## Tests

`EraTypedBeforeTests` (the cases, in the program's windows), `EraSumTableTests` (37 cases of what stands on a claim, in `tests/Shared/era-sum-table.json`, which the API goes by as well), `EraUnlinkedPaymentsDbTests`, `EraThirdAnswerTests` (through the API), `EraWindowCoverTests` (the ERA's window and the list, with a stand-in of the API), `EraListReadTests`.
