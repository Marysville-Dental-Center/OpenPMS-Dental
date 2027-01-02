# Canada's claims: the program's side (LS-7)

Status (2027-01-01): **C1 to C8 written** ([port note](../port-notes/CANADA-LS7.md)), for the version after the OpenPMS API 1.0.0; C9 is open. The owner's [decision](../decisions/owner-questions.md#the-daycare-goes-hl7-and-canadian-claims-come-2027-01-01). With an API that doesn't list `ClaimsCanada`
Open PMS does not start on a computer set to Canada. It writes the files for the networks without being certified, with the software number that the practice got from its network (section 5, 1).
This page carries out slice LS-7 of [Legacy Open Dental claims](legacy-claims-sending.md), whose sections 2.4, 6 and 7 are the design; here are the windows, the messages, what is stored before each step, and the pieces.

**Who does what.** The program builds the CDAnet message, hands it to the CDA service on the computer (a file in its folder) and reads the answer. The OpenPMS API gives the numbers, keeps the message and the answer, changes the
claim, posts the payment and makes the second claim. The program writes nothing to the database. Checked against the program after 1.0.4 and the specification with the feature `ClaimsCanada` (version 1.1.0).

## 1. Every window and path, as it is now

What the program did before; all of them refused, until this was built: the start (`ClaimsLegacySetting.GetCanadaRefusal`), each message where its transaction begins (`Etranss.SetCanadianEtransFields`), and the windows before they open (`CanadaL`). Every message goes through
`Canadian.PassToIca`: the file `input.NNN` (the last three digits of the office's sequence number), up to 120 seconds of waiting, the file `output.NNN`.

| Path | Reads | Saves, in order |
|---|---|---|
| **Edit Claim, Send:** claim (type 01), predetermination (03), second claim (07) | the claim, its procedures with labs, the patient, subscribers, plans, carriers, network, providers, clinic, teeth; for a second claim the first one's transactions and its EOB | the window's save; the request with its numbers; **the message goes**; the claim Sent; the answer and both texts; the EOB's payment, its log line; the claim's reference number; the second claim, which goes the same way |
| **Edit Claim, Reverse** (02), the same day | the claim, its transactions and the texts of their answers, for the number of the message that it reverses | the request; **the message**; the answer and both texts; the claim's reference number cleared |
| **Edit Claim, Canadian tab, attachments** (09) | as Reverse; the attachments' files | the window's save; for each message, which holds as many files as fit, the request, **the message**, the answer and both texts; one log line |
| **Edit Insurance Plan, Request** (eligibility, 08) | the window's plan, the patient, the subscriber, the provider | the plan's save; the request; **the message**; the answer and both texts; the note ("Patient is eligible.") |
| **Insurance Claims, Outstanding** (04), and the automatic fetch on the report computer | the carriers that a request went to before; for each answer the request it belongs to, by sequence number, and its claim | for each item: the request; **the message, which takes the item out of the mailbox**; the answer and both texts; whose it is; the claim's status; the EOB's payment, its log line |
| **Insurance Claims, Payment Reconciliation** (06) | the carrier, the providers | for each of up to 9 pages: the request, **the message**, the answer and both texts |
| **Insurance Claims, Summary Reconciliation** (05) | the carrier or the network, the provider | the request, **the message**, the answer and both texts |
| **The form of an answer** (`FormCCDPrint`), printed after each of the above and opened from a history | the transaction, its patient, claim, plans, procedures; the message that was sent; the newest predetermination's EOB | nothing |
| **The same form, Import again** | the claim's rows | the EOB's payment, its log line |
| **RAMQ** (Quebec), in a batch from Insurance Claims | the claims, their procedures with labs | a request with its numbers for each claim; **a file, which staff upload by hand** (an upload was never written); the text and a note. The claims stay Waiting to Send |
| **The check before a send** (`GetMissingData`), **Printed claim** | as Send | nothing |

Already through the API, without a change here: the carrier list (`importCanadianCarriers`), labs of a procedure, Edit Claim's Canadian fields (`saveClaimEdit`), the fields of carriers, plans, providers and procedure codes, Pay Labs.

## 2. Operations: there, and missing

**No new operation but one.** What is there gets Canada's fields:

| Operation | Canada needs |
|---|---|
| `beginLegacyClaimSend` | the Canadian and the RAMQ format taken (now `422` `canada_not_served`). In the answer, per claim: `OfficeSequenceNumber`, `CarrierTransCounter`, `CarrierTransCounter2`, the transaction's type and its date |
| `finishLegacyClaimSend` | `CanadianAnswer` (below), written in one transaction with the payment and the second claim. In the answer: what was posted, or why not; the second claim's number and what comes next (`Send`, `Print`, `Answered`). For RAMQ: `NotSent` with `HandedOver` `FileWritten` keeps the rows, with text and note: the next numbers are counted from them |
| `beginLegacyRequest` | six kinds: `ClaimReversal`, `CanadianAttachments` (a request for each message, which holds as many files as fit in 9,999,999 characters), `EligibilityCanada`, `OutstandingTransactions`, `PaymentReconciliation`, `SummaryReconciliation`; `CanadianNetworkNum` for a request to a whole network; the same numbers in the answer. A reversal has no sequence number of its own: it goes under the number of the message that it reverses, which the API finds, as `GetOriginalOfficeSequenceNumber` does, with its date (the same day only) |
| `finishLegacyRequest` | `CanadianAnswer`; the result `Unknown`, for an answer that did not come. In the answer: the claim that an outstanding item belongs to, what was posted |
| **`postCanadianEob`** (new, as designed) | Import again: staff post a stored EOB. No send or request is open then, so no other operation can carry it |

`CanadianAnswer`: the raw text whole; its type, status (`AckCode`), sequence number, reference number and carrier; for an EOB its lines (number, benefit, deductible and percentage of the procedure and of its two labs, note
numbers), the notes, and the procedures that the carrier added with the lines they stand for; `Embedded`, the same for an answer inside it. Which answer posts what is the API's to decide, never the program's.

**Reads are all there:** `listEtrans` (`ClaimNum`, `OfficeSequenceNumber`), `getEtransMessageText`, `getEtransEdit`, `listCanadianNetworks`, the carriers with `WithCanadianRequests`, and the readers of patients, plans, claims and procedures.

**The feature `ClaimsCanada` on `/claims`** says that the API knows Canada's rules. The start, the update and the adoption ask for it: without it a Canadian practice is refused as today, in words that name the API's version.

**Is it Canada?** The API goes by the preference `LanguageAndRegion`, the program by the computer's region. The start compares them, and when only one of them is Canada it says so and asks which is right, for the
claims would be made by one rule and sent by the other. A message to Canada's network goes only when both are.

## 3. Never twice, never lost

Three things must not happen: a claim sent twice, an answer lost, a payment posted twice. The means, for every message:

- **The journal first.** The note on the computer's disk (`LegacySendJournal`) has the request's key, its number, the file's path, size and hash and the sequence number before the file is written.
- **The answer stays until the API has it.** It goes into the journal, protected by Windows for the Windows user, and only then are `output.NNN` and `_nput.NNN` deleted. If it cannot be protected, the file stays instead.
- **A hidden birth date is read after the begin.** Some users don't see birth dates, and the API answers one for a message only once that is begun. Everything else is read and checked before. The order is then: begin, journal, birth date, the
  message's text, journal again, the file. A stop before the file means "not sent", as in the table below.
- **One telling, one posting.** The API writes an answer, its payment and the second claim in one transaction, under the send's own number. Told again, it answers what it wrote. An EOB is not posted on a claim with received rows, as
  today, so the same EOB from the mailbox, after the direct answer, is kept and not posted.
- **Late answers are read.** While a send or a request is not known, the program looks for its `output.NNN` with each heartbeat and before the next message. One with this message's sequence number, and of a type that answers it, is the result: a reversal has the number of its claim's message, and so the same file name.
- **An item from the mailbox belongs to a claim's message, never to a reversal.** Today the newest row with the number is taken, which can be the reversal's. A claim reversed meanwhile gets no payment posted: the item is kept,
  with an alert. That is the API's to do.

| The program, the computer or the API stops | Stored by then | What happens |
|---|---|---|
| before Begin is answered | journal: the key | nothing went. The same key gives the number, or the API ends the send itself |
| after Begin, before the hand-over | journal and API: the numbers, "Being sent" | nothing went: told as not sent at the next start. A file still named `tempinput.NNN` was never given to the service: also not sent |
| after the hand-over, the answer not there | journal: handed over | `output.NNN` is looked for. Found: the result. Not found: `input.NNN` is removed if it is still this message's, and the send is **not known**: a person settles it, as for every connection. Never sent again by itself |
| the answer there, not yet read | the service's file | read at the next start, as above |
| the answer read, the API away | journal: the answer | told with the next heartbeat. Staff read that the claim went and is recorded later |
| while the API writes | journal: the answer | all of it or nothing; told again |
| after that, before the print or the second claim's send | API: everything; the second claim Waiting to Send | the form is in the claim's history; the second claim is among the waiting ones and is sent from Edit Claim. The answer for it, when it came inside the first, was written with the first |

**By kind of message:**

- **Claim, predetermination, second claim:** the table. The second claim has its own Begin, so its failure cannot touch the first.
- **Reversal:** without an answer it is not known whether the claim was reversed: the claim keeps its reference number and staff read "ask the carrier". It may be asked again the same day.
- **Outstanding transactions:** the one request that can lose something at the other end, for the item leaves the mailbox when it is sent to us. The next item is asked for only once the API has this one; with the API away, none is.
  When the answer never comes, an alert says that an item may have left the mailbox of that carrier, and that Payment Reconciliation shows what was paid. An item for no claim, or from an unknown carrier, is kept, with an alert.
- **Attachments:** each message is a request of its own. When one fails, staff read which files went, and only the others go again while the claim stays open.
- **Eligibility, reconciliations:** asked again without harm.
- **RAMQ:** nothing goes by itself. The file's name is in the note before it is written; the claims are marked sent by the person who uploaded it.

## 4. The pieces

The times are this work's own, without waiting for a turn to build. They are estimates, not measured.

| # | Piece | Waits for the specification | Time |
|---|---|---|---|
| C1 | **The CDA service's folder** as a class of its own: hand over, wait (in the background, behind the usual progress window), take the answer, find a late one; no message box in it. The journal's answer, and the recovery. Bugs 46, 48, 49 | no | 1 h |
| C2 | **The messages as text:** each built from data and given numbers, saving nothing. First the bytes that today's code writes are kept as references on synthetic data, then the new code is held against them. Bugs 50, 52 | no | 1 h 15 min |
| C3 | **The answer read into its fields** (`CanadianAnswer`), with embedded ones, against the rows that `EOBImportHelper` writes | its shape | 30 min |
| C4 | **The form of an answer** through the API's readers, asked once behind the progress window | no | 45 min |
| C5 | **Sending** with Begin and Result: claim, predetermination, second claim; the states in Edit Claim and Insurance Claims. Bug 47 | yes | 45 min |
| C6 | **The requests:** reversal, attachments, eligibility, outstanding (by hand and automatic), both reconciliations. Bug 51 | yes | 1 h |
| C7 | **Import again**, and **RAMQ** | yes | 30 min |
| C8 | **The start, the update and the adoption** let Canada in when the API has the feature; texts, guide, gallery, release notes, this page | yes | 45 min |
| C9 | **Canada in the other areas,** once over each against the real service: a claim of at most seven procedures, labs on claims and in estimates, statements, Pay Labs, the carrier list | the service | 45 min |

About 7 hours; C1, C2 and C4, 3 hours, can begin now, and C3 on the shape above.

**Tests:** a service of the CDA that the tests play (a thread that answers files, as in `LegacySendCanadaTests`), stops at every row of the table in section 3, and the stand-in API; then the real service on a scratch database.
Nothing reaches a network.

**What nobody can test here:**

- that a network takes our messages and answers as the standard says. It needs the CDA's and the networks' test accounts and their certification scripts;
- the CDA service itself, when it renames files, and what it does with a message it has in hand when it is stopped;
- whether an item whose answer was lost can be asked for again from a carrier;
- RAMQ: whether its file is accepted. None ever was uploaded by the program.

## 5. Open choices

1. **May a practice send live before Open PMS is certified?** Decided (owner, 2027-01-01, [decision](../decisions/owner-questions.md#canadas-claims-go-out-without-the-certification-2027-01-01)): yes, "Write the files anyway". The CDA says that
   claims come from software that it certified ([the networks](vendor-direct/canada.md)), and Open PMS is not. Edit Clearinghouse says so, and once when the connection is switched on: "Open PMS isn't certified by the Canadian Dental Association. Ask
   your network before you send." **The software number** in each message (field A06) is no longer Open Dental's `OD1`: "The practice types it in". It is the clearinghouse's `ISA08`, three letters or digits, of the practice's row; anything else counts
   as none, and then no file is written.
2. **Who applies for certification, and when?** The publisher of Open PMS asks the Canadian Dental Association (`cdanet@cda-adc.ca`; it publishes no procedure) for CDAnet certification with a software ID of its own, the *CDAnet
   Development Tools* (the messaging simulator, network `SIM`) and vendor access to its test certificates. Claims of independent hygienists and denturists need more: a vendor certification and a CCDWS certificate from TELUS Health,
   and one from Alberta Blue Cross. *Recommended:* ask the CDA now, for it may take months; the others when a practice needs them.
3. **RAMQ's upload.** *Recommended:* stays as it is, a file for staff to upload; an upload of its own needs RAMQ's documents and an account.
4. **ITRANS 1 was retired by the CDA on June 30, 2026.** *Recommended:* the choice stays, and a send through it is refused before anything is written: "ITRANS 1 was retired. Change this clearinghouse to ITRANS 2.0."
