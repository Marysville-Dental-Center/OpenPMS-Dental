# Port note: TYPED-NOTES, card numbers typed into commlogs, tasks, appointment notes, the family's financial note and accounting entries

Owner, 2026-12-24: "Yes, in all four (Recommended)" ([decision](../decisions/owner-questions.md#supplier-passwords-settings-without-effect-payment-plan-charges-labs-and-reconciles-2026-12-24)). The rule is that of payment notes
([api-ledger.md](../specs/api-ledger.md#9-bugs-found), section 9, 77 and 80): every whole card number loses all but its last four digits, and the security code beside it goes. Nothing asks and nothing tells: the text shows
that way afterwards. The OpenPMS API does the same by the same rule, as a second lock.

Owner, 2026-12-25: "Yes to all", for the memo, payee, notes and check number of an accounting entry
([decision](../decisions/owner-questions.md#card-numbers-in-accounting-entries-and-the-pictures-of-the-unfinished-saves-2026-12-25)). See [Accounting entries](#accounting-entries).

## The texts

`TypedNotes` (`OpenPmsDentalBusiness/Misc`) has one method for each kind. It is asked for every new or changed text, before the text is stored, sent to the API, kept on this computer or signed.

| Text | Method | Asked by |
|---|---|---|
| `commlog.Note`, a referral source's entries too | `OfCommlog` | `Commlogs.Insert`, `Update`; `CommlogSaves`; an entry kept on this computer (`CommlogsKept`); the Commlog window, before it signs |
| `task.Descript` and the short one, `DescriptOverride`; `tasknote.Note`; `taskattachment.Description` and `TextValue`, and the document's description that goes with it | `OfTask` | `Tasks`, `TaskNotes`, `TaskAttachments`; `TaskSaves`; Edit Attachment |
| `appointment.Note` | `OfAppointment` | `Appointments.Insert`, `Update`, `Sync`; `AppointmentEdits.Save` |
| `patientnote.FamFinancial`, `patient.FamFinUrgNote` | `OfFamily` | `PatientNotes.Update`; the Account module |
| a note on a call, a text or a contact | `OfCall` | `CommClient.CreateNote`, `UpdateNote` |
| `journalentry.Memo`, `Payee`, `Notes`, `CheckNumber` | `OfEntry`, `OfEntries` | `JournalEntries.Insert`, `Update`; `AccountingSaves.SaveTransaction`; the transaction's window, before it writes its line in the log |

- **A text that nobody changed stays**, its line ends aside: opening an old entry and saving another field of it changes nothing in the text. A changed text is masked whole.
- **A copy is a new text**: a task copied or sent to several lists, the next one of a repeating reminder, the visit made from a planned one's note, the commlog made from a deleted appointment's note, an appointment's note that
  an HL7 message brings. The source stays as it is.
- **What stays, whatever it looks like:** the member ID and group number of the patient's own plans (`InsSubs.GetNumbersOfPlans`); in the two notes of the family every member's. An ID counts by its digits, with its letters or
  without: all of them together, those of each stretch between letters (dashes and spaces aside), and each run of them. A task about an appointment is about its patient. No label exempts anything here: these notes hold no processor's numbers.
  An accounting entry is about no patient: there the practice's own numbers stay ([below](#accounting-entries)).
- **Signed commlogs:** the signature is made over the masked text, so it is valid. A signed entry that nobody changes is not touched.
- **The API may refuse a signed note** that its own filter would still change (422 `card_number`): the window shows its words and stays open.
- An entry kept on this computer as the program closes, when even the plans cannot be read any more: a member ID that looks like a card number is masked too.
- **A text that can't be read in time** for card numbers is not saved: the program says so and the window stays open ([MA-ROUTE-LEDGER](MA-ROUTE-LEDGER.md#card-data-in-notes)). It is not kept on this computer either.

## Accounting entries

- **Every way that saves one:** Edit Transaction, simple and split; the entries made for a deposit, for a payment and for its void, and those changed when a payment's amount or account changes; an account that is renamed, which writes its
  entries' splits. They all end in `JournalEntries.Insert` or `Update`, or in `AccountingSaves.SaveTransaction`, which masks before anything is sent. There is no import of entries, and a reconcile has no note.
- **What stays, whatever it looks like:** the bank account number of every account of Accounting, inactive ones too, of every clinic, and that of the practice (`PracticeBankNumber`, the one that deposits are filled with); the customer
  number of every supplier. Each counts by its digits as a member ID does. So "125000024 5555 5555 5555 4444" is known as a whole, but its last sixteen digits typed alone are not; kept as "125000024 5555555555554444" they are. A number of
  fewer than 14 digits needs no exemption: it can't be a card's.
- **As far as the program has them:** the lists in memory that come from the OpenPMS API are without the bank numbers, and none is asked for. One of 14 or more digits that passes as a card's and is typed by hand is masked then;
  a text that nobody changed stays.
- **A stored text that nobody changed stays**, compared with the stored entry; a copy, such as the "Void - ..." of a void, is a new text, and the practice's numbers stay in it too.
- **The line in the Audit Trail** quotes the payees when they changed. Each is masked by itself, the old one too, which may be from before; whether they changed is decided on the texts as they are stored.
- **After a routed save the entries have what the API stored**, so what is looked at next is what is kept.
- An entry that can't be read in time for card numbers is not saved: Edit Transaction says so and stays open.
- **Entries already stored** are not changed. They are counted first, with a read-only query of numbers only, and the owner is asked.

## What is not touched

Clinical notes; text messages, and the commlog that records one as it was sent (`CommlogOrigin.TextMessage`; edited later, it is a changed text); e-mails and statements; the family's notes when they move with a guarantor or
two families become one; Database Maintenance; earlier versions in `taskhist`, `histappointment` and `commloghist`, which keep what was. The Audit Trail quotes none of these texts: its lines on tasks, commlogs, appointments and
the patient's notes say that a text changed, not what it says.

Notes already written are not changed. They are counted first, and the owner is asked again. The count is a read-only query, made of the expression of fork step 2026122420, with numbers only.

## Read in the service

At `9cc367a98`, 2026-12-25, and what changed since at `b716e25c` (read, not run): `crates/core/src/card_numbers.rs`, `crates/core/src/typed.rs` and every place that writes one of these columns, among them the jobs, the scheduling and the patient's own pages. Both rules
were also written out in a script and given the same texts: our whole table of cases, and 200,000 random ones.

- **The same:** all cases of `tests/Shared/CardNumberCases.cs`; the kinds of notes and which of them are left alone; an unchanged text stays, line ends aside; a copy is a new text; the plans whose numbers stay, but for the two rows in
  [MA-ROUTE-TASKS](MA-ROUTE-TASKS.md#parity) (25 and 26). The service also masks what the program never writes: requests for a visit, a cancellation's reason, feedback, the insurance that a patient enters.
- **A signed commlog:** the program never sends one that the service would refuse, as it masks before it signs, but for an ID of row 26. Then the service's words are shown and the window stays open with everything in it; saved in the
  background, the title says that it was not saved. Direct there is no refusal: the text is masked, then signed.
- **Where text is added to a note** (`appendAppointmentNote`, the note of a broken appointment, an HL7 message, a longer task description) the note is a changed one and is masked whole, since `b716e25c`, as the program does it with every
  note it stores.
- **Fixed here:** a code behind an expiration with a slash (05/30), which the service took and the program did not. It holds for payment notes too, and for the fork step for
  older ones ([MA-ROUTE-LEDGER](MA-ROUTE-LEDGER.md#card-data-in-notes)).

## Tests

`TypedNotesDbTests` (`BPROCTests`): each of the program's own saves on a scratch database. In `OpenPmsApiTests`, against the stand-in: commlogs with the autosave, the kept entry and the key of the signature
(`TasksCommlogTests`), tasks with notes and attachments (`TasksEditTests`), Edit Appointment, the family's note, the notes on calls, and the refusal `card_number`. `TypedNotesSourceTests` reads the source: every
writer of these columns, every request that takes such a text, and whoever puts a text into the family's notes asks `TypedNotes`, or is in a list with the reason why not.
With `TypedNotes` returning the text as it is, all five of `TypedNotesDbTests` fail, and six tests against the stand-in that look at a saved text. The test of the signature's key was
not run that way (it was corrected afterwards); the source test holds the order there.

**Accounting entries:** two tests in `TypedNotesDbTests` (a new entry, a stored one saved again, one text changed, one added, the line in the log, the practice's numbers from each place, a copy), and in `AccountingSavesTests` the request, what
the entries have after it, the practice's numbers read as the API reads them (seven cases), and the payees of the line. `TypedNotesSourceTests` covers the entries' writers and `saveTransaction`. They were not run
without the change. Gate of 2026-12-25, a full build and 10 suites, all pass; the numbers are in [MA-ROUTE-ACCT](MA-ROUTE-ACCT.md#tests).

Gate (2026-12-24), a full build and the suites of these areas: all pass (`OpenPmsApiTests` 2543, `VendorDirectTests` 942, `UiRefreshTests` 506, `FB2Tests` 441, `BPAYTests` 254, `BPROCTests` 243, and sixteen smaller ones). `BPAYTests` did not
end in its first run (it stopped in `Routed_AVoid_NeverHasTheNumberOfItsCharge`, a void in the payment window, for a reason not found) and passed in the second.
