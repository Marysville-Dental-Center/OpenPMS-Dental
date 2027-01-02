# CARD-AFTER-SAVE: an insurer's card is charged only on a payment that is stored

**The fault.** In Edit Insurance Payment the card buttons charged the card first, and Save wrote the payment afterwards. A stored payment whose amount was changed while it is on a deposit, or whose clinic was changed with claims
attached, was refused by that save, after the charge. Pressing the card button and Save again charged it again.

**Now** (`FormClaimPayEdit.Card.cs`, `RunInsurersCard`): a payment that is stored already is saved as it is typed before the card company is asked, with Save's own checks and questions. When the save is refused, or gets no answer, no card is run,
and payment and card are as they were. After the charge only the company's answer is written, as the payment's note (`ClaimPaymentsRouted.UpdateNote`). When that fails, the answer stays in the window, and closing it asks, as before.

- **Cancel after an approved card** leaves the payment: whoever opened the window goes on with it. A payment that Finalize Payment had just made was deleted at Cancel, with the answer of the card in it.
- **Cancel after a declined card:** the payment stays as it was saved before the card. The window behind shows it anew.
- **A new payment** is not stored before its card, as before: its date, its amount and the right to enter it are checked first (`IsCardAllowed`). What Save may still ask for, such as a payment type, staff can put right in the same window, and the answer
  waits there. When the save after the charge is refused, or gets no answer, staff read how much the card was charged, with its approval, and that they press Save again: the window stays open with the answer, Save runs no card, and closing the
  window asks first, with No as the answer given by Enter. So does pressing the card button again before the payment is saved.

**Elsewhere, looked at:** patient payments and refunds (Edit Payment, every card company) don't have the fault. `startCardTransaction` checks the payment with the rules of `savePayment` before any money moves, for one on a deposit too, and the approval itself
writes the payment; a void is always recorded. An approval that the API doesn't have yet is told to it before another card is run (`FormPayment.StartCard`), so no charge waits for a Save there, and nothing more is asked.

**Test:** `BPAYTests/ClaimWindowSavesTests.InsurancePayment_ACardIsRunOnlyOnAStoredPayment` and `InsurancePayment_TheCardIsCharged_AndTheSaveFails`, with a stand-in for the card company.
