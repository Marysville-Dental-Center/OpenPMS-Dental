# MAY-BE-WITH-PAYER: a claim that may be with the payer is never sent again without a warning

Status (2026-12-24): built; gallery G-MAY-BE-WITH-PAYER approved by the owner ("Yes to all", 2026-12-24). The designs: [a claim's delivery in the Account](../specs/account-claim-delivery.md),
[clearinghouse automation, section G](../specs/clearinghouse-automation-program.md) and, for the program's own connections, bug 36 of
[legacy-claims-sending.md](../specs/legacy-claims-sending.md#13-bugs-found-on-the-way).

## Why

The OpenPMS API's specification was corrected (`51261e6`, `docs/reference/clearinghouse-deliveries.md`): a payer's site can take a day or more to list a claim it took. A claim that is not in the
list is therefore not known to be missing: `MayBeWithPayer` stays true, several looks are made over some days, and software never sends such a claim again. The program said otherwise:

- the Account showed **Failed: tried again automatically** while the claim was looked for, and Claims to Send said that it goes out once it is not found;
- set back to Waiting to Send, such a claim looked like any other, or like one that did not arrive (**last try failed**), and went out with no question;
- a delivery that the API before this correction marked "not with the payer" after a look without a result was offered for a retry as such.

## What it does

`OpenPmsApiClaimsToSend.IsLookedFor` and `IsPartMayBeWithPayer` decide for one part of a delivery; every place uses them. A part whose last look did not find the claim, or could not be made, counts as
one that may be with the payer whatever its `MayBeWithPayer` says; so does one that says nothing.

| The delivery | Claims to Send's Reason, the questions | The Account, Sent | The Account, Waiting to Send |
|---|---|---|---|
| looked for | This claim may already be with the payer. Don't send it again. It is being looked for on the payer's site. The next look is ... | May be with the payer: don't send it again | Waiting to Send (may be with the payer: don't send it) |
| not found at the end | This claim may already be with the payer. Not found on the payer's site in 3 days. Ask the payer before you send it again. | Failed: check with the payer before resending | Waiting to Send (check with the payer first) |
| nobody could look, or nothing is known | the same without the sentence about the looks | the same | the same |
| the payer does not have it (`MayBeWithPayer` false, no look) | as before | as before | as before |

- **Edit Claim's Delivery row** has one line, so it says the same shorter, with the API's reason behind it: "May be with the payer: don't send it again. Next look on its site: ..." and "Failed: ask the payer
  before you send it again. Not found on its site in 3 days." (or "It may already have this claim.").
- **No text sends staff to the payer's site** (since 2026-12-25; the pictures of the gallery still have the earlier words, "Look on the site or call the payer ..."): it is looked at already, and a claim that is not listed may still have
  arrived (owner, 2026-12-24). The API's alerts say to call or write to the payer.
- **The next look, not the end:** the API gives the time of the next look, not of the last one, so no end is promised.
- **The days** are counted from the part's `DateTimeSent` to the last look; without them the sentence has no number.

## Every way a claim goes again

Each warns, with **No** as the default button, or does not send at all:

| Way | How |
|---|---|
| Edit Claim: **Send**, **Resend**, Claim Status from Sent to Waiting to Send, **Send Later** | the delivery is read again, then the question |
| Edit Claim: **Send Now** | its question starts with the warning; the send that follows does not ask a second time about the same delivery |
| Edit Claim: **Print**; the claim's preview, **Print** (from Edit Claim and from Insurance Claims) | `ClaimL.ConfirmMayBeWithPayer` |
| Insurance Claims: **Send E-Claims** (selected, all, or by another clearinghouse), **Print** | the same, naming each claim by patient, date and carrier |
| The next insurance's claims, sent or printed after a payment | the same |
| Claims to Send, Failed: **Retry**, **Retry by Mail**, **Retry by Fax** | the retry's own question |
| Preauthorizations the program sends by itself | not sent; the reason is shown with the preauthorization as for any failed send |
| The API's question `may_be_with_payer` (its own lock, below) | a warning with the API's words, on the buttons too; answered with Yes without a box when staff have just confirmed all the claims it names in the same send |

- **When it cannot be checked** (the API does not answer), the question says so; a claim is not held back for ever by an API that is away.
- **What is read:** nothing for claims that never went through the API, or whose newest send went another way; up to five claims one by one, more from the API's list of failed deliveries.
- **A batch goes whole or not at all.** After **No** in Insurance Claims (Send E-Claims and Print) the claims that may be with the payer are taken out of the selection and the others stay selected, so the
  next click sends them; the question says so.
- **Received claims** are not asked about: the payer answered.
- **Questions of the API that the program does not know** have No (or Cancel) as their default button. The program's own prompts keep theirs.
- Printing a claim in Canada for the patient's own use (the CDA form) sends nothing to the payer and asks nothing.

## The API's own lock

The specification has one from `9fce35d` on; an API that serves it refuses such a claim whoever sends.

- `sendClaims` and `resendClaim` ask one question `may_be_with_payer` for the whole request. After No nothing is sent to the API again: every claim keeps its status.
- A `409` (`may_be_with_payer`, `already_sent`) of these two and of `submitClearinghouseBatch` is "not sent": the API's title is shown and no claim of the batch is marked, also when only one is refused.
- **A claim whose letter waits** (specification `4e7c43a`, 2026-12-25) answers Send with `already_sent` too. Its detail says which letter and since when, so for `already_sent` of a send, a resend and a retry the
  detail is shown under the title. Edit Claim asks before that: cancel the mailing and go on, or not. Resend and Retry by Mail go on purpose.
- For `submitClearinghouseBatch` the refusal names the deliveries (`Problem.MayBeWithPayer`), and staff are asked, with each claim's name and until when it is looked for. Yes submits the same batch with those
  deliveries in `SendAnyway`, under an idempotency key of its own; not asked again when all of them were confirmed in the same send. No sends nothing. The other way on is **Retry** in Claims to Send. When
  nobody can be asked (the program sends by itself), it is a refusal.
- `beginLegacyClaimSend` is not called yet (a later slice of [legacy-claims-sending.md](../specs/legacy-claims-sending.md)); what it answers, and what the window does then, is in that design's section 6.2.

**Read in the service** at `b716e25c`, 2026-12-25 (not run; `crates/api/src/ask_payer_first.rs`, `sent_once.rs`, `hand_on.rs`, `routes/clearinghouse_entries.rs`): what it asks, refuses and names is what the program takes:

- The question names ten claims, each with until when it is looked for, and its text fits the 1,000 characters that the program reads. Its choices are sentences, which the program shows with not sending as the default.
- A part that a stop of the service kept back goes by itself; until then the claim is `already_sent`. One that could not go for an hour fails with "send it again", as nothing of it went (`MayBeWithPayer` false).
- **New alerts:** `clearinghouse_entry_unsettled.<n>` (what became of a claim sent to a payer cannot be saved) and `claim_on_hold.<n>`; both open as the others do, on the **Claims** tab.
- `MayHaveBeenSent` is taken as the program sends it. Such a predetermination is not listed as due any more, and a new decision (No, then Yes) ends the doubt.
- A Retry or a print whose answer was lost, sent again, is answered from its record for two days, and nothing is written twice.

## The program's own connections (Legacy Open Dental claims)

LS-0 already marks a claim whose hand-over ended without an answer ([LEGACY-LS0](LEGACY-LS0.md)). One gap was left, **bug 36**: the claims were marked sent, or in doubt, only after the hand-over. If the
program, the computer or the database stopped in between, or a connection failed in a way nobody expected, the clearinghouse could have the batch while its claims waited as if they had never gone; the next
send sent them again. Now the batch is recorded as in doubt before it is handed over (`UnconfirmedSends.Record`), and the record is taken back when the outcome is known (`Remove`): sent, or certainly not
sent. For CDAnet the request's own transaction has the note while the answer is awaited.

## Tests

- `OpenPmsApiTests/MayBeWithPayerTests`: every state's words in every place, that nothing says the payer does not have the claim or that it goes by itself, the questions, small and large batches, the API
  away, the default button of the API's questions.
- `ODOPTSTests/MayBeWithPayerWindowTests`: the API's question and an unknown one with their default button; staff are not asked twice; each way of the table above asks before it sends (in the source).
- `BCLAIMTests/LegacySendDbTests`, `LegacySendCanadaTests`: during the hand-over the claim is in doubt; refused or sent, the doubt is gone.

## Gallery

G-MAY-BE-WITH-PAYER (`MayBeWithPayerGallery`, `OPMS_MAYBEPAYER_GALLERY`; Claims to Send by FitGallery's `FormClaimsHeld#retry` with `OPMS_CHRETRY_CLASS=2`): the Account, Edit Claim and Claims to Send at
100% and 150%, and the questions.

The boxes for a claim of which nobody knows whether it went ([LEGACY-LS0](LEGACY-LS0.md)): `MayBeWithPayerGallery.Gallery_NobodyKnows`, `OPMS_NOBODYKNOWS_GALLERY`, at 100% and 150%.
